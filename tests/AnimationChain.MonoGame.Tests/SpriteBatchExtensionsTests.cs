using FlatRedBall.AnimationChain;
using FlatRedBall2.Animation;
using FlatRedBall2.AnimationEditorCommon;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace AnimationChain.MonoGame.Tests;

public class SpriteBatchExtensionsTests
{
    [Fact]
    public void ResolveBaseColor_NoColorGiven_DefaultsToWhite()
    {
        var result = SpriteBatchExtensions.ResolveBaseColor(null);

        Assert.Equal(Color.White, result);
    }

    [Fact]
    public void ResolveBaseColor_ColorGiven_ReturnsThatColorUnchanged()
    {
        var result = SpriteBatchExtensions.ResolveBaseColor(Color.Red);

        Assert.Equal(Color.Red, result);
    }

    [Fact]
    public void ResolveOrigin_NoOriginGiven_DefaultsToCenter()
    {
        var result = SpriteBatchExtensions.ResolveOrigin(null, width: 32, height: 16);

        Assert.Equal(new Vector2(16f, 8f), result);
    }

    [Fact]
    public void ResolveOrigin_OriginGiven_ReturnsThatOriginUnchanged()
    {
        var result = SpriteBatchExtensions.ResolveOrigin(Vector2.Zero, width: 32, height: 16);

        Assert.Equal(Vector2.Zero, result);
    }
}

public class SpriteBatchExtensionsFlipTests
{
    static AnimationFrame Frame(bool h = false, bool v = false, bool d = false) =>
        new() { FlipHorizontal = h, FlipVertical = v, FlipDiagonal = d };

    [Theory]
    [InlineData(false, false, SpriteEffects.None)]
    [InlineData(true, false, SpriteEffects.FlipHorizontally)]
    [InlineData(false, true, SpriteEffects.FlipVertically)]
    [InlineData(true, true, SpriteEffects.FlipHorizontally | SpriteEffects.FlipVertically)]
    public void ResolveFlipTransform_NoDiagonal_MapsFlagsToEffects(bool h, bool v, SpriteEffects expected)
    {
        var (rotation, effects) = SpriteBatchExtensions.ResolveFlipTransform(Frame(h, v));

        Assert.Equal(0f, rotation);
        Assert.Equal(expected, effects);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ResolveFlipTransform_Diagonal_RotatesNinetyDegrees(bool h, bool v)
    {
        var (rotation, _) = SpriteBatchExtensions.ResolveFlipTransform(Frame(h, v, d: true));

        Assert.Equal(MathF.PI / 2f, MathF.Abs(rotation), 5);
    }

    [Fact]
    public void ResolveFlipTransform_DiagonalOnly_IsPositiveQuarterTurnWithVerticalMirror()
    {
        // Plain transpose (x,y)->(y,x) in Y-down screen space: rotate +90 and mirror vertically.
        var (rotation, effects) = SpriteBatchExtensions.ResolveFlipTransform(Frame(d: true));

        Assert.Equal(MathF.PI / 2f, rotation, 5);
        Assert.Equal(SpriteEffects.FlipVertically, effects);
    }
}

public class SpriteBatchExtensionsFrameScaleTests
{
    static AnimationPlayer<AnimationFrame> PlayerWith(params AnimationFrame[] frames)
    {
        var chain = new AnimationChain<AnimationFrame> { Name = "A" };
        foreach (var frame in frames)
        {
            frame.SourceRectangle ??= new PixelRectangle(0, 0, 32, 16);
            if (frame.FrameLength == TimeSpan.Zero) frame.FrameLength = TimeSpan.FromSeconds(1);
            chain.Add(frame);
        }
        var list = new AnimationChainList<AnimationFrame> { chain };
        var player = new AnimationPlayer<AnimationFrame>(list);
        player.Play("A");
        return player;
    }

    [Fact]
    public void ResolveGeometry_FrameScale_MultipliesCallerScale()
    {
        var player = PlayerWith(new AnimationFrame { ScaleX = 2f, ScaleY = 0.5f });

        var geometry = SpriteBatchExtensions.ResolveGeometry(player, player.CurrentFrame!, Vector2.Zero, origin: null, scale: 3f);

        Assert.Equal(new Vector2(6f, 1.5f), geometry.Scale);
    }

    [Fact]
    public void ResolveGeometry_ScaleCurve_GlidesBetweenFrames()
    {
        var player = PlayerWith(
            new AnimationFrame { ScaleCurve = KeyframeCurve.Parse("Linear", null) },
            new AnimationFrame { ScaleX = 3f });
        player.Update(TimeSpan.FromSeconds(0.5));

        var geometry = SpriteBatchExtensions.ResolveGeometry(player, player.CurrentFrame!, Vector2.Zero, origin: null, scale: 1f);

        Assert.Equal(2f, geometry.Scale.X, 3);
        Assert.Equal(1f, geometry.Scale.Y, 3);
    }

    [Fact]
    public void ResolveGeometry_TopLeftOrigin_KeepsFrameCenterFixed()
    {
        // 32x16 frame drawn top-left at (100, 50) with caller scale 2: center sits at (132, 66).
        // Doubling the frame around its center must leave the center there, so the top-left moves out by
        // half the growth: (100 - 32, 50 - 16).
        var player = PlayerWith(new AnimationFrame { ScaleX = 2f, ScaleY = 2f });

        var geometry = SpriteBatchExtensions.ResolveGeometry(player, player.CurrentFrame!, new Vector2(100, 50), origin: Vector2.Zero, scale: 2f);

        Assert.Equal(new Vector2(68f, 34f), geometry.Position);
    }

    [Fact]
    public void ResolveGeometry_CenterOrigin_PositionUnaffectedByFrameScale()
    {
        var player = PlayerWith(new AnimationFrame { ScaleX = 2f, ScaleY = 2f, RelativeX = 5 });

        var geometry = SpriteBatchExtensions.ResolveGeometry(player, player.CurrentFrame!, new Vector2(100, 50), origin: null, scale: 1f);

        Assert.Equal(new Vector2(105f, 50f), geometry.Position);
    }

    [Fact]
    public void ResolveGeometry_DiagonalFlipTopLeftOrigin_KeepsFrameCenterFixed()
    {
        // Diagonal flip turns the quad +90 degrees about the origin, so the 32x16 frame's center sits at
        // (100, 50) + R90(16, 8) = (92, 66). At frame scale 2 that offset doubles to R90(32, 16) = (-16, 32),
        // so the draw position must move to (108, 34) to keep the center at (92, 66).
        var player = PlayerWith(new AnimationFrame { ScaleX = 2f, ScaleY = 2f, FlipDiagonal = true });

        var geometry = SpriteBatchExtensions.ResolveGeometry(player, player.CurrentFrame!, new Vector2(100, 50), origin: Vector2.Zero, scale: 1f);

        Assert.Equal(108f, geometry.Position.X, 3);
        Assert.Equal(34f, geometry.Position.Y, 3);
    }
}

public class SpriteBatchExtensionsOffsetTests
{
    // The AnimationEditor bakes flips into the stored offset, so flip flags must not change its direction.
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ResolveGeometry_PositiveRelativeY_MovesUpRegardlessOfFlips(bool flipVertical, bool flipDiagonal)
    {
        var frame = new AnimationFrame
        {
            RelativeX = 3f,
            RelativeY = 5f,
            FlipVertical = flipVertical,
            FlipDiagonal = flipDiagonal,
            SourceRectangle = new PixelRectangle(0, 0, 32, 16),
            FrameLength = TimeSpan.FromSeconds(1),
        };
        var chain = new AnimationChain<AnimationFrame> { Name = "A" };
        chain.Add(frame);
        var player = new AnimationPlayer<AnimationFrame>(new AnimationChainList<AnimationFrame> { chain });
        player.Play("A");

        var geometry = SpriteBatchExtensions.ResolveGeometry(player, frame, new Vector2(100, 50), origin: null, scale: 2f);

        Assert.Equal(new Vector2(106f, 40f), geometry.Position);
    }
}

public class SpriteBatchExtensionsGlideTests
{
    static AnimationPlayer<AnimationFrame> PlayerWith(params AnimationFrame[] frames)
    {
        var chain = new AnimationChain<AnimationFrame> { Name = "A" };
        foreach (var frame in frames)
        {
            frame.SourceRectangle ??= new PixelRectangle(0, 0, 32, 16);
            frame.FrameLength = TimeSpan.FromSeconds(1);
            chain.Add(frame);
        }
        var player = new AnimationPlayer<AnimationFrame>(new AnimationChainList<AnimationFrame> { chain });
        player.Play("A");
        player.Update(TimeSpan.FromSeconds(0.5));
        return player;
    }

    static KeyframeCurve Linear => KeyframeCurve.Parse("Linear", null);

    [Fact]
    public void ResolveGeometry_OffsetCurve_GlidesBetweenFrames()
    {
        var player = PlayerWith(
            new AnimationFrame { OffsetCurve = Linear },
            new AnimationFrame { RelativeX = 10f, RelativeY = -20f });

        var geometry = SpriteBatchExtensions.ResolveGeometry(player, player.CurrentFrame!, new Vector2(100, 50), origin: null, scale: 2f);

        // Halfway to (10, -20) is (5, -10); at scale 2 that is 10 right and, since offsets are Y up, 20 down.
        Assert.Equal(110f, geometry.Position.X, 3);
        Assert.Equal(70f, geometry.Position.Y, 3);
    }

    [Fact]
    public void ResolveColor_MultiplyColorCurve_GlidesBetweenFrames()
    {
        var player = PlayerWith(
            new AnimationFrame { ColorOperation = ColorOperation.Multiply, Red = 255, Green = 255, Blue = 255, Alpha = 255, ColorCurve = Linear },
            new AnimationFrame { ColorOperation = ColorOperation.Multiply, Red = 55, Green = 255, Blue = 255, Alpha = 55 });

        var result = SpriteBatchExtensions.ResolveColor(player, player.CurrentFrame!, color: null);

        Assert.Equal(155, result.R);
        Assert.Equal(155, result.A);
    }

    [Fact]
    public void ResolveAddOffset_AddColorCurve_GlidesBetweenFrames()
    {
        var player = PlayerWith(
            new AnimationFrame { ColorOperation = ColorOperation.Add, Red = 0, Green = 0, Blue = 0, ColorCurve = Linear },
            new AnimationFrame { ColorOperation = ColorOperation.Add, Red = 102, Green = 0, Blue = 0 });

        var offset = SpriteBatchExtensions.ResolveAddOffset(player);

        Assert.Equal(51f / 255f, offset.X, 3);
    }
}
