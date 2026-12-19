using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditorCommon.Tests;

/// <summary>
/// Frame scale keyframes (#2314): ScaleX/ScaleY, SkipScaleKeyframe and the scale curve round-trip through .achx and
/// .achj, and are omitted at their defaults (1 / snap) so files shared with Gum and FRB1 stay byte-identical.
/// <c>Fixtures/PreChangeFrameScale.*</c> were written by the writer before this change: offset and color keyframes,
/// flip, alpha and a rectangle shape (whose own ScaleX/ScaleY must not be confused with the frame's).
/// </summary>
public class FrameScaleFileFormatTests
{
    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    private static AnimationChainListSave SaveWithFrame(AnimationFrameSave frame)
    {
        var save = new AnimationChainListSave();
        var chain = new AnimationChainSave { Name = "c" };
        chain.Frames.Add(frame);
        save.AnimationChains.Add(chain);
        return save;
    }

    private static AnimationFrameSave Scaled() => new()
    {
        FrameLength = 0.1f,
        ScaleX = 1.5f,
        ScaleY = 0.25f,
        SkipScaleKeyframe = true,
        ScaleInterpolation = "Elastic",
        ScaleEasing = "In",
    };

    private static void AssertScaled(AnimationFrameSave frame)
    {
        frame.ScaleX.ShouldBe(1.5f);
        frame.ScaleY.ShouldBe(0.25f);
        frame.SkipScaleKeyframe.ShouldBeTrue();
        frame.ScaleInterpolation.ShouldBe("Elastic");
        frame.ScaleEasing.ShouldBe("In");
    }

    [Fact]
    public void Xml_RoundTrip_PreservesScaleFields()
    {
        var xml = SaveWithFrame(Scaled()).ToXmlString();

        AssertScaled(AnimationChainListSave.FromString(xml).AnimationChains[0].Frames[0]);
    }

    [Fact]
    public void Json_RoundTrip_PreservesScaleFields()
    {
        var json = SaveWithFrame(Scaled()).ToJsonString();

        AssertScaled(AnimationChainListSave.FromString(json).AnimationChains[0].Frames[0]);
    }

    [Fact]
    public void Xml_DefaultFrame_WritesNoScaleElementsAndReadsOne()
    {
        var xml = SaveWithFrame(new AnimationFrameSave { FrameLength = 0.1f }).ToXmlString();

        xml.ShouldNotContain("Scale");
        var frame = AnimationChainListSave.FromString(xml).AnimationChains[0].Frames[0];
        frame.ScaleX.ShouldBe(1f);
        frame.ScaleY.ShouldBe(1f);
    }

    [Fact]
    public void Json_DefaultFrame_WritesNoScalePropertiesAndReadsOne()
    {
        var json = SaveWithFrame(new AnimationFrameSave { FrameLength = 0.1f }).ToJsonString();

        json.ShouldNotContain("scale", Case.Insensitive);
        var frame = AnimationChainListSave.FromString(json).AnimationChains[0].Frames[0];
        frame.ScaleX.ShouldBe(1f);
        frame.ScaleY.ShouldBe(1f);
    }

    [Fact]
    public void Xml_ScaleOfZero_IsWrittenAndReadBack()
    {
        var xml = SaveWithFrame(new AnimationFrameSave { FrameLength = 0.1f, ScaleX = 0f }).ToXmlString();

        xml.ShouldContain("<ScaleX>0</ScaleX>");
        AnimationChainListSave.FromString(xml).AnimationChains[0].Frames[0].ScaleX.ShouldBe(0f);
    }

    private static AnimationChainListSave LoadPreChange(string name)
    {
        var loaded = AnimationChainListSave.FromFile(Fixture(name));
        foreach (var frame in loaded.AnimationChains[0].Frames)
        {
            frame.ScaleX.ShouldBe(1f);
            frame.ScaleY.ShouldBe(1f);
            frame.SkipScaleKeyframe.ShouldBeFalse();
            frame.ScaleInterpolation.ShouldBeNull();
        }
        return loaded;
    }

    private static string TempPath(string extension) =>
        Path.Combine(Path.GetTempPath(), "PreChangeFrameScale-" + Guid.NewGuid().ToString("N") + extension);

    [Fact]
    public void Achx_PreChangeFile_LoadsWithScaleOne_AndResavesByteIdentical()
    {
        var loaded = LoadPreChange("PreChangeFrameScale.achx");
        var resaved = TempPath(".achx");
        try
        {
            loaded.Save(resaved);

            File.ReadAllBytes(resaved).ShouldBe(File.ReadAllBytes(Fixture("PreChangeFrameScale.achx")));
        }
        finally { File.Delete(resaved); }
    }

    [Fact]
    public void Achj_PreChangeFile_LoadsWithScaleOne_AndResavesIdentical()
    {
        var loaded = LoadPreChange("PreChangeFrameScale.achj");
        var resaved = TempPath(".achj");
        try
        {
            loaded.SaveJson(resaved);

            // The JSON writer's newline follows the platform, so compare line endings normalized.
            File.ReadAllText(resaved).Replace("\r\n", "\n")
                .ShouldBe(File.ReadAllText(Fixture("PreChangeFrameScale.achj")).Replace("\r\n", "\n"));
        }
        finally { File.Delete(resaved); }
    }
}
