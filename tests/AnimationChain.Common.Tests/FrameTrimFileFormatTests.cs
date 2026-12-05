using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditorCommon.Tests;

/// <summary>
/// Trimmed-atlas frame data (#2266): OriginalWidth/OriginalHeight/TrimX/TrimY round-trip through .achx and .achj,
/// and are omitted when null so existing files stay byte-identical.
/// </summary>
public class FrameTrimFileFormatTests
{
    private static AnimationChainListSave SaveWithFrame(AnimationFrameSave frame)
    {
        var save = new AnimationChainListSave();
        var chain = new AnimationChainSave { Name = "c" };
        chain.Frames.Add(frame);
        save.AnimationChains.Add(chain);
        return save;
    }

    private static AnimationFrameSave Trimmed() => new()
    {
        FrameLength = 0.1f,
        OriginalWidth = 64,
        OriginalHeight = 48,
        TrimX = 5,
        TrimY = 7,
    };

    private static void AssertTrimmed(AnimationFrameSave frame)
    {
        frame.OriginalWidth.ShouldBe(64);
        frame.OriginalHeight.ShouldBe(48);
        frame.TrimX.ShouldBe(5);
        frame.TrimY.ShouldBe(7);
    }

    [Fact]
    public void Xml_RoundTrip_PreservesTrimFields()
    {
        var xml = SaveWithFrame(Trimmed()).ToXmlString();

        AssertTrimmed(AnimationChainListSave.FromString(xml).AnimationChains[0].Frames[0]);
    }

    [Fact]
    public void Json_RoundTrip_PreservesTrimFields()
    {
        var json = SaveWithFrame(Trimmed()).ToJsonString();

        AssertTrimmed(AnimationChainListSave.FromString(json).AnimationChains[0].Frames[0]);
    }

    [Fact]
    public void Xml_UntrimmedFrame_WritesNoTrimElementsAndReadsNull()
    {
        var xml = SaveWithFrame(new AnimationFrameSave { FrameLength = 0.1f }).ToXmlString();

        xml.ShouldNotContain("OriginalWidth");
        xml.ShouldNotContain("OriginalHeight");
        xml.ShouldNotContain("TrimX");
        xml.ShouldNotContain("TrimY");
        var frame = AnimationChainListSave.FromString(xml).AnimationChains[0].Frames[0];
        frame.OriginalWidth.ShouldBeNull();
        frame.TrimX.ShouldBeNull();
    }

    [Fact]
    public void Json_UntrimmedFrame_WritesNoTrimPropertiesAndReadsNull()
    {
        var json = SaveWithFrame(new AnimationFrameSave { FrameLength = 0.1f }).ToJsonString();

        json.ShouldNotContain("originalWidth");
        json.ShouldNotContain("originalHeight");
        json.ShouldNotContain("trimX");
        json.ShouldNotContain("trimY");
        var frame = AnimationChainListSave.FromString(json).AnimationChains[0].Frames[0];
        frame.OriginalHeight.ShouldBeNull();
        frame.TrimY.ShouldBeNull();
    }
}
