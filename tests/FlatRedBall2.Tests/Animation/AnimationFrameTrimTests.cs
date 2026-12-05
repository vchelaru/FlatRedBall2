using FlatRedBall2.Animation;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace FlatRedBall2.Tests.Animation;

// Trimmed-atlas frame data (#2266) carried from AnimationFrameSave onto the runtime AnimationFrame. Data only: nothing draws with it yet.
public class AnimationFrameTrimTests
{
    private static AnimationChainListSave SaveWithFrame(AnimationFrameSave frame)
    {
        var save = new AnimationChainListSave();
        var chain = new AnimationChainSave { Name = "Walk" };
        chain.Frames.Add(frame);
        save.AnimationChains.Add(chain);
        return save;
    }

    [Fact]
    public void ToAnimationChainList_TrimmedFrame_CopiesTrimFieldsToRuntimeFrame()
    {
        var save = SaveWithFrame(new AnimationFrameSave
        {
            FrameLength = 0.1f, OriginalWidth = 64, OriginalHeight = 48, TrimX = 5, TrimY = 7,
        });

        var frame = save.ToAnimationChainList(null!)[0][0];

        frame.OriginalWidth.ShouldBe(64);
        frame.OriginalHeight.ShouldBe(48);
        frame.TrimX.ShouldBe(5);
        frame.TrimY.ShouldBe(7);
    }

    [Fact]
    public void ToAnimationChainList_UntrimmedFrame_LeavesTrimFieldsNull()
    {
        var save = SaveWithFrame(new AnimationFrameSave { FrameLength = 0.1f });

        var frame = save.ToAnimationChainList(null!)[0][0];

        frame.OriginalWidth.ShouldBeNull();
        frame.OriginalHeight.ShouldBeNull();
        frame.TrimX.ShouldBeNull();
        frame.TrimY.ShouldBeNull();
    }
}
