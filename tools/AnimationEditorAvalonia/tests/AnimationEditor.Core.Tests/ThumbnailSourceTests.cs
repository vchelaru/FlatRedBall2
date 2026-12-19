using AnimationEditor.Core.Rendering;
using AnimationEditor.Core.Utilities;
using AnimationEditor.Core.ViewModels;
using FlatRedBall2.Animation;
using FlatRedBall2.AnimationEditorCommon;
using Xunit;

namespace AnimationEditor.Core.Tests;

public class ThumbnailSourceTests
{
    // ── FromChain ─────────────────────────────────────────────────────────────

    [Fact]
    public void FromChain_ChainWithNoFrames_ReturnsNull()
    {
        var chain = new AnimationChainSave { Name = "Empty" };

        Assert.Null(ThumbnailSource.FromChain(chain, FrameLengthUnit.Seconds));
    }

    [Fact]
    public void FromChain_CapturesFirstFrameTextureAndRegion()
    {
        var chain = new AnimationChainSave { Name = "Walk" };
        chain.Frames.Add(new AnimationFrameSave
        {
            TextureName     = "sheet.png",
            LeftCoordinate  = 0f,   TopCoordinate    = 0f,
            RightCoordinate = 0.5f, BottomCoordinate = 1f,
        });
        // Second frame must not influence the signature.
        chain.Frames.Add(new AnimationFrameSave { TextureName = "other.png" });

        var source = ThumbnailSource.FromChain(chain, FrameLengthUnit.Seconds);

        // An uncolored first frame resolves to all-null color channels.
        Assert.Equal(
            new ThumbnailSource("sheet.png", 0f, 0.5f, 0f, 1f, false, false, false, null, null, null, null, null, FrameScale.One),
            source);
    }

    [Fact]
    public void FromChain_FirstFrameDiagonalFlipChange_ProducesUnequalSignature()
    {
        var plain = new AnimationChainSave { Name = "A" };
        plain.Frames.Add(new AnimationFrameSave { TextureName = "sheet.png", RightCoordinate = 1f, BottomCoordinate = 1f });
        var diagonal = new AnimationChainSave { Name = "B" };
        diagonal.Frames.Add(new AnimationFrameSave { TextureName = "sheet.png", RightCoordinate = 1f, BottomCoordinate = 1f, FlipDiagonal = true });

        Assert.NotEqual(ThumbnailSource.FromChain(plain, FrameLengthUnit.Seconds), ThumbnailSource.FromChain(diagonal, FrameLengthUnit.Seconds));
    }

    [Fact]
    public void FromChain_FirstFrameColorChange_ProducesUnequalSignature()
    {
        // A color/alpha edit on the first frame must invalidate the cached chain icon so the tree
        // re-tints it. (Untinted vs Multiply-red.)
        var plain = new AnimationChainSave { Name = "Plain" };
        plain.Frames.Add(new AnimationFrameSave { TextureName = "sheet.png", RightCoordinate = 1f, BottomCoordinate = 1f });
        var tinted = new AnimationChainSave { Name = "Tinted" };
        tinted.Frames.Add(new AnimationFrameSave
        {
            TextureName = "sheet.png", RightCoordinate = 1f, BottomCoordinate = 1f,
            ColorOperation = ColorOperation.Multiply, Red = 255, Green = 0, Blue = 0,
        });

        Assert.NotEqual(ThumbnailSource.FromChain(plain, FrameLengthUnit.Seconds), ThumbnailSource.FromChain(tinted, FrameLengthUnit.Seconds));
    }

    // ── FromFrame effective (sticky) color ─────────────────────────────────────

    [Fact]
    public void FromFrame_CapturesEffectiveStickyColor_NotJustTheFramesOwnChannels()
    {
        // Frame 0 sets Multiply red; frame 1 sets nothing. Frame 1's signature must carry the
        // inherited (sticky) red so the timeline cell it tints rebuilds when frame 0's color changes.
        var frames = new System.Collections.Generic.List<AnimationFrameSave>
        {
            new() { TextureName = "sheet.png", RightCoordinate = 1f, BottomCoordinate = 1f,
                    ColorOperation = ColorOperation.Multiply, Red = 200 },
            new() { TextureName = "sheet.png", RightCoordinate = 1f, BottomCoordinate = 1f },
        };
        var colors = EffectiveFrameColor.ResolveAll(frames);

        var frame1Source = ThumbnailSource.FromFrame(frames[1], colors[1], FrameScale.One);

        Assert.Equal(200, frame1Source.Red);
        Assert.Equal(ColorOperation.Multiply, frame1Source.Operation);
    }

    [Fact]
    public void FromChain_DifferentFirstFrameTexture_ProducesUnequalSignature()
    {
        var red = new AnimationChainSave { Name = "Red" };
        red.Frames.Add(new AnimationFrameSave { TextureName = "red.png" });
        var blue = new AnimationChainSave { Name = "Blue" };
        blue.Frames.Add(new AnimationFrameSave { TextureName = "blue.png" });

        Assert.NotEqual(ThumbnailSource.FromChain(red, FrameLengthUnit.Seconds), ThumbnailSource.FromChain(blue, FrameLengthUnit.Seconds));
    }

    [Fact]
    public void FromChain_SameTextureDifferentRegion_ProducesUnequalSignature()
    {
        // Two frames on the same sheet but different UV regions — a region edit on the
        // first frame must be detected as a change.
        var leftHalf = new AnimationChainSave { Name = "Left" };
        leftHalf.Frames.Add(new AnimationFrameSave
        {
            TextureName = "sheet.png", RightCoordinate = 0.5f, BottomCoordinate = 1f,
        });
        var rightHalf = new AnimationChainSave { Name = "Right" };
        rightHalf.Frames.Add(new AnimationFrameSave
        {
            TextureName = "sheet.png", LeftCoordinate = 0.5f, RightCoordinate = 1f, BottomCoordinate = 1f,
        });

        Assert.NotEqual(ThumbnailSource.FromChain(leftHalf, FrameLengthUnit.Seconds), ThumbnailSource.FromChain(rightHalf, FrameLengthUnit.Seconds));
    }

    [Fact]
    public void FromChain_FlipHorizontalChange_ProducesUnequalSignature()
    {
        // A flip toggle on the first frame must invalidate the cached chain icon.
        var normal = new AnimationChainSave { Name = "Normal" };
        normal.Frames.Add(new AnimationFrameSave
        {
            TextureName = "sheet.png", RightCoordinate = 1f, BottomCoordinate = 1f, FlipHorizontal = false,
        });
        var flipped = new AnimationChainSave { Name = "Flipped" };
        flipped.Frames.Add(new AnimationFrameSave
        {
            TextureName = "sheet.png", RightCoordinate = 1f, BottomCoordinate = 1f, FlipHorizontal = true,
        });

        Assert.NotEqual(ThumbnailSource.FromChain(normal, FrameLengthUnit.Seconds), ThumbnailSource.FromChain(flipped, FrameLengthUnit.Seconds));
    }

    [Fact]
    public void FromChain_FlipVerticalChange_ProducesUnequalSignature()
    {
        // A vertical flip toggle on the first frame must also invalidate the cached chain icon.
        var normal = new AnimationChainSave { Name = "Normal" };
        normal.Frames.Add(new AnimationFrameSave
        {
            TextureName = "sheet.png", RightCoordinate = 1f, BottomCoordinate = 1f, FlipVertical = false,
        });
        var flipped = new AnimationChainSave { Name = "Flipped" };
        flipped.Frames.Add(new AnimationFrameSave
        {
            TextureName = "sheet.png", RightCoordinate = 1f, BottomCoordinate = 1f, FlipVertical = true,
        });

        Assert.NotEqual(ThumbnailSource.FromChain(normal, FrameLengthUnit.Seconds), ThumbnailSource.FromChain(flipped, FrameLengthUnit.Seconds));
    }

    [Fact]
    public void FromChain_FirstFrameScale_IsTheSampledScale()
    {
        var chain = new AnimationChainSave { Name = "Squash" };
        chain.Frames.Add(new AnimationFrameSave { TextureName = "sheet.png", RightCoordinate = 1f, BottomCoordinate = 1f, ScaleX = 1.5f, ScaleY = 0.6f });

        var source = ThumbnailSource.FromChain(chain, FrameLengthUnit.Seconds);

        Assert.Equal(new FrameScale(1.5f, 0.6f), source!.Value.Scale);
    }
}
