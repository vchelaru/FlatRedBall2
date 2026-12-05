using System.Collections.Generic;
using AnimationEditor.Core.CommandsAndState.Commands;
using AnimationEditor.Core.Utilities;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditor.Core.Tests;

// Trimmed-atlas frame data (#2266) must survive the editor's field-by-field frame copies.
public class FrameTrimEditorTests
{
    [Fact]
    public void FrameFieldSnapshot_RestoreToFrame_RestoresTrimFields()
    {
        var frame = new AnimationFrameSave { OriginalWidth = 64, OriginalHeight = 48, TrimX = 5, TrimY = 7 };
        var snapshot = FrameFieldSnapshot.Capture(frame);
        frame.OriginalWidth = 1;
        frame.OriginalHeight = 2;
        frame.TrimX = null;
        frame.TrimY = null;

        snapshot.RestoreToFrame();

        frame.OriginalWidth.ShouldBe(64);
        frame.OriginalHeight.ShouldBe(48);
        frame.TrimX.ShouldBe(5);
        frame.TrimY.ShouldBe(7);
    }

    [Fact]
    public void FrameFieldSnapshot_TrimFieldChanges_SnapshotsDiffer()
    {
        var frame = new AnimationFrameSave { OriginalWidth = 64, OriginalHeight = 48, TrimX = 5, TrimY = 7 };
        var before = FrameFieldSnapshot.Capture(frame);

        frame.TrimY = 8;

        FrameFieldSnapshot.Capture(frame).ShouldNotBe(before);
    }

    [Fact]
    public void Dropped_TrimmedFrame_ReportsTrimUnlessFormatStoresIt()
    {
        var chain = new AnimationChainSave { Name = "Walk" };
        chain.Frames.Add(new AnimationFrameSave { OriginalWidth = 64, OriginalHeight = 48, TrimX = 5, TrimY = 7 });
        var chains = new List<AnimationChainSave> { chain };
        var none = new HashSet<AnimationFrameSave>();

        var dropped = ChainData.Dropped(chains, TimeMeasurementUnit.Second, none);
        var storedByFormat = ChainData.Dropped(chains, TimeMeasurementUnit.Second, none, ChainDataKind.Trim);

        dropped.ShouldContain(ChainDataKind.Trim);
        ChainData.Describe(dropped).ShouldContain("atlas trim");
        storedByFormat.ShouldNotContain(ChainDataKind.Trim);
    }
}
