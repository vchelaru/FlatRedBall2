using System.IO;
using System.Linq;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditorCommon.Tests;

/// <summary>
/// Design-token bindings (#2255): the chain list's token files and each frame's and shape's references round-trip
/// through .achx and .achj, and a document without them writes nothing new.
/// </summary>
public class TokenReferenceFileFormatTests
{
    private static AnimationChainListSave SaveWithTokens()
    {
        var circle = new CircleSave { Name = "Eye", TokenReferences = { "Radius = {Boss:Eye.Size}" } };
        var shapes = new ShapesSave();
        shapes.Add(circle);
        var frame = new AnimationFrameSave
        {
            FrameLength = 0.1f,
            RelativeX = 24,
            TokenReferences = { "RelativeX = {Boss:Shubby.Eye.SpreadRight}" },
            ShapesSave = shapes,
        };
        var chain = new AnimationChainSave { Name = "c" };
        chain.Frames.Add(frame);
        var save = new AnimationChainListSave();
        save.AnimationChains.Add(chain);
        save.TokenFiles.Add(new TokenFileSave { Alias = "Boss", Path = "../../Boss.tokens.json" });
        return save;
    }

    private static void AssertPreserved(AnimationChainListSave save)
    {
        save.TokenFiles.Count.ShouldBe(1);
        save.TokenFiles[0].Alias.ShouldBe("Boss");
        save.TokenFiles[0].Path.ShouldBe("../../Boss.tokens.json");
        var frame = save.AnimationChains[0].Frames[0];
        frame.TokenReferences.ShouldBe(["RelativeX = {Boss:Shubby.Eye.SpreadRight}"]);
        frame.ShapesSave!.CircleSaves.Single().TokenReferences.ShouldBe(["Radius = {Boss:Eye.Size}"]);
    }

    [Fact]
    public void ToXmlString_WithTokens_RoundTrips()
    {
        var xml = SaveWithTokens().ToXmlString();

        AssertPreserved(AnimationChainListSave.FromString(xml));
    }

    [Fact]
    public void ToJsonString_WithTokens_RoundTrips()
    {
        var json = SaveWithTokens().ToJsonString();

        AssertPreserved(AnimationChainListSave.FromString(json));
    }

    [Fact]
    public void ToXmlString_WithTokens_UsesGumStyleElements()
    {
        var xml = SaveWithTokens().ToXmlString();

        xml.ShouldContain("<TokenFile Alias=\"Boss\">../../Boss.tokens.json</TokenFile>");
        xml.ShouldContain("<TokenReferences>");
        xml.ShouldContain("<string>RelativeX = {Boss:Shubby.Eye.SpreadRight}</string>");
    }

    [Fact]
    public void ToJsonString_WithTokens_UsesCamelCaseProperties()
    {
        var json = SaveWithTokens().ToJsonString();

        json.ShouldContain("\"tokenFiles\"");
        json.ShouldContain("\"alias\": \"Boss\"");
        json.ShouldContain("\"tokenReferences\"");
    }

    [Fact]
    public void Save_FileWithoutTokens_IsByteIdentical()
    {
        // A FRB1-shaped file with a shape: re-saving it must not add token elements.
        const string original =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n" +
            "<AnimationChainArraySave xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\">\r\n" +
            "  <FileRelativeTextures>true</FileRelativeTextures>\r\n" +
            "  <TimeMeasurementUnit>Second</TimeMeasurementUnit>\r\n" +
            "  <CoordinateType>Pixel</CoordinateType>\r\n" +
            "  <AnimationChain>\r\n" +
            "    <Name>c</Name>\r\n" +
            "    <Frame>\r\n" +
            "      <TextureName>a.png</TextureName>\r\n" +
            "      <FrameLength>0.1</FrameLength>\r\n" +
            "      <LeftCoordinate>0</LeftCoordinate>\r\n" +
            "      <RightCoordinate>16</RightCoordinate>\r\n" +
            "      <TopCoordinate>0</TopCoordinate>\r\n" +
            "      <BottomCoordinate>16</BottomCoordinate>\r\n" +
            "    </Frame>\r\n" +
            "  </AnimationChain>\r\n" +
            "</AnimationChainArraySave>";
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".achx");
        File.WriteAllText(path, original);
        try
        {
            AnimationChainListSave.FromFile(path).Save(path);

            File.ReadAllText(path).ShouldBe(original);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ToJsonString_NoTokens_WritesNoTokenProperties()
    {
        var save = SaveWithTokens();
        save.TokenFiles.Clear();
        save.AnimationChains[0].Frames[0].TokenReferences.Clear();
        save.AnimationChains[0].Frames[0].ShapesSave!.CircleSaves.Single().TokenReferences.Clear();

        save.ToJsonString().ShouldNotContain("token");
        save.ToXmlString().ShouldNotContain("Token");
    }

    [Fact]
    public void Clone_Shape_CopiesTokenReferencesIndependently()
    {
        var circle = new CircleSave { TokenReferences = { "Radius = {Boss:Eye.Size}" } };

        var copy = circle.Clone();
        copy.TokenReferences.Add("X = {Boss:Eye.X}");

        circle.TokenReferences.Count.ShouldBe(1);
    }
}
