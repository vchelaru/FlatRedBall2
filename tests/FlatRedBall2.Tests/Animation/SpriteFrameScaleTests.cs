using FlatRedBall2.Animation;
using FlatRedBall2.AnimationEditorCommon;
using FlatRedBall2.Rendering;
using Shouldly;
using Xunit;

namespace FlatRedBall2.Tests.Animation;

// #2314: Sprite draws each frame's ScaleX/ScaleY (glided by the scale curve) around the frame's center.
// CPU-side only (AnimateSelf, ComputeDrawScale), so it runs without a GraphicsDevice.
public class SpriteFrameScaleTests
{
    private static Sprite Play(params AnimationFrameSave[] frames)
    {
        var save = new AnimationChainListSave();
        var chain = new AnimationChainSave { Name = "c", Loop = true };
        chain.Frames.AddRange(frames);
        save.AnimationChains.Add(chain);
        var sprite = new Sprite { TextureScale = null, Width = 32, Height = 16, AnimationChains = save.ToAnimationChainList(null!) };
        sprite.PlayAnimation("c");
        return sprite;
    }

    private static AnimationFrameSave Frame(float scaleX = 1, float scaleY = 1, string? type = null)
        => new() { FrameLength = 1f, ScaleX = scaleX, ScaleY = scaleY, ScaleInterpolation = type };

    [Fact]
    public void ComputeDrawScale_FrameScale_MultipliesSizeScale()
    {
        var sprite = Play(Frame(1.5f, 0.5f));

        // 32x16 drawn from a 16x16 source is (2, 1); the frame scales that to (3, 0.5).
        sprite.ComputeDrawScale(16, 16).ShouldBe(new Microsoft.Xna.Framework.Vector2(3f, 0.5f));
    }

    [Fact]
    public void AnimateSelf_LinearScale_GlidesBetweenFrames()
    {
        var sprite = Play(Frame(1, 1, "Linear"), Frame(3, 2));

        sprite.AnimateSelf(0.5);

        var scale = sprite.ComputeDrawScale(32, 16);
        scale.X.ShouldBe(2f, 0.001f);
        scale.Y.ShouldBe(1.5f, 0.001f);
    }

    [Fact]
    public void FrameScale_DoesNotChangeWidthOrHeight()
    {
        var sprite = Play(Frame(2, 2));

        sprite.Width.ShouldBe(32f);
        sprite.Height.ShouldBe(16f);
    }

    [Fact]
    public void ScaleGroupCleared_DrawsUnscaled()
    {
        var sprite = Play(Frame(2, 3));

        sprite.FrameControlledProperties &= ~SpriteFrameProperties.Scale;

        sprite.ComputeDrawScale(32, 16).ShouldBe(Microsoft.Xna.Framework.Vector2.One);
    }

    [Fact]
    public void NoAnimation_DrawsUnscaled()
    {
        var sprite = new Sprite { TextureScale = null, Width = 32, Height = 16 };

        sprite.ComputeDrawScale(32, 16).ShouldBe(Microsoft.Xna.Framework.Vector2.One);
    }
}
