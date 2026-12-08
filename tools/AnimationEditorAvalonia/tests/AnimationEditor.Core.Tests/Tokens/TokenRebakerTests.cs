using System.Collections.Generic;
using System.Linq;
using AnimationEditor.Core.Tokens;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditor.Core.Tests.Tokens;

public class TokenRebakerTests
{
    private const string TokenPath = @"C:\proj\Boss.tokens.json";

    private static TokenLibrary Library(string json) =>
        TokenLibrary.FromText([(TokenPath, json)]);

    private static (TokenDocument Doc, AnimationFrameSave Frame, PolygonSave Poly) Document()
    {
        var poly = new PolygonSave { Name = "Hit", Points = { new Vector2Save(), new Vector2Save() } };
        var frame = new AnimationFrameSave { ShapesSave = new ShapesSave() };
        frame.ShapesSave.Add(poly);
        var chain = new AnimationChainSave { Name = "Walk" };
        chain.Frames.Add(frame);
        var save = new AnimationChainListSave();
        save.AnimationChains.Add(chain);
        save.TokenFiles.Add(new TokenFileSave { Alias = "Boss", Path = "Boss.tokens.json" });
        return (new TokenDocument(save, @"C:\proj\a.achx"), frame, poly);
    }

    [Fact]
    public void Rebake_ValueDisagrees_WritesItAndReportsTheChange()
    {
        var (doc, frame, poly) = Document();
        frame.RelativeX = 10;
        frame.TokenReferences.Add("RelativeX = {Boss:Eye.Spread}");
        poly.TokenReferences.Add("Points[1].Y = {Boss:Eye.Spread}");

        var result = TokenRebaker.Rebake(doc, Library("""{ "Eye": { "Spread": { "$type": "number", "$value": 24 } } }"""));

        frame.RelativeX.ShouldBe(24);
        poly.Points[1].Y.ShouldBe(24);
        var change = result.Changes[0];
        (change.Property, change.OldValue, change.NewValue).ShouldBe(("RelativeX", 10d, 24d));
        change.Location.ShouldBe("Walk, frame 1");
        result.Changes[1].Location.ShouldBe("Walk, frame 1, shape 'Hit'");
    }

    [Fact]
    public void Rebake_ValueAgrees_ReportsNoChange()
    {
        var (doc, frame, _) = Document();
        frame.RelativeX = 24;
        frame.TokenReferences.Add("RelativeX = {Boss:Eye.Spread}");

        var result = TokenRebaker.Rebake(doc, Library("""{ "Eye": { "Spread": { "$type": "number", "$value": 24 } } }"""));

        result.Changes.ShouldBeEmpty();
        result.Errors.ShouldBeEmpty();
    }

    [Fact]
    public void Rebake_IntField_RoundsTheToken()
    {
        var (doc, frame, _) = Document();
        frame.TokenReferences.Add("Red = {Boss:Tint}");

        TokenRebaker.Rebake(doc, Library("""{ "Tint": { "$type": "number", "$value": 99.6 } }"""));

        frame.Red.ShouldBe(100);
    }

    [Fact]
    public void Rebake_ChangeReverted_RestoresTheOldValue()
    {
        var (doc, frame, _) = Document();
        frame.RelativeX = 10;
        frame.TokenReferences.Add("RelativeX = {Boss:Eye.Spread}");
        var result = TokenRebaker.Rebake(doc, Library("""{ "Eye": { "Spread": { "$type": "number", "$value": 24 } } }"""));

        result.Changes.Single().Revert();

        frame.RelativeX.ShouldBe(10);
    }

    [Fact]
    public void Resolve_BrokenReferences_ReportEachErrorAndKeepTheBakedValue()
    {
        var (doc, frame, poly) = Document();
        frame.RelativeX = 7;
        frame.TokenReferences.AddRange([
            "RelativeX = {Boss:Gone}",
            "RelativeY = {Nope:Eye.Spread}",
            "Red = {Boss:Loop}",
            "Blue = {Boss:Tint}",
            "Bogus = {Boss:Eye.Spread}",
            "not a reference",
            "{Boss:Eye.Spread}",
        ]);
        doc.Save.TokenFiles.Add(new TokenFileSave { Alias = "Lost", Path = "Lost.tokens.json" });
        poly.TokenReferences.Add("X = {Lost:A}");
        var library = Library("""
            {
              "$type": "number",
              "Eye": { "Spread": { "$value": 24 } },
              "Loop": { "$value": "{Loop2}" }, "Loop2": { "$value": "{Loop}" },
              "Tint": { "$type": "color", "$value": "#ff0000" }
            }
            """);

        var result = TokenRebaker.Rebake(doc, library);

        frame.RelativeX.ShouldBe(7);
        result.Errors.Select(e => e.Error!.Kind).ShouldBe(new List<TokenErrorKind>
        {
            TokenErrorKind.MissingToken, TokenErrorKind.MissingAlias, TokenErrorKind.TokenInError,
            TokenErrorKind.NotANumber, TokenErrorKind.UnknownProperty, TokenErrorKind.MalformedReference,
            TokenErrorKind.MalformedReference, TokenErrorKind.MissingFile,
        });
    }

    [Fact]
    public void Rebake_MalformedJson_ReportsUnreadableFileAndKeepsTheBakedValue()
    {
        var (doc, frame, _) = Document();
        frame.RelativeX = 7;
        frame.TokenReferences.Add("RelativeX = {Boss:Eye.Spread}");

        var result = TokenRebaker.Rebake(doc, Library("""{ "Eye": { "Spread": """));

        frame.RelativeX.ShouldBe(7);
        result.Errors.ShouldHaveSingleItem().Error!.Kind.ShouldBe(TokenErrorKind.UnreadableFile);
    }

    [Fact]
    public void Rebake_FileGoneSinceFound_ReportsMissingFileWithTheDocumentsAlias()
    {
        var (doc, frame, _) = Document();
        doc.Save.TokenFiles[0].Alias = "Enemy";
        frame.TokenReferences.Add("RelativeX = {Enemy:Eye.Spread}");

        var result = TokenRebaker.Rebake(doc, TokenLibrary.FromText([(TokenPath, null)]));

        var error = result.Errors.ShouldHaveSingleItem().Error!;
        error.Kind.ShouldBe(TokenErrorKind.MissingFile);
        error.Message.ShouldContain("{Enemy:Eye.Spread}");
        error.Message.ShouldNotContain("{Boss:");
    }

    [Fact]
    public void Rebake_StoredPathDiffersInCase_StillFindsTheFile()
    {
        var (doc, frame, _) = Document();
        doc.Save.TokenFiles[0].Path = "BOSS.TOKENS.JSON";
        frame.TokenReferences.Add("RelativeX = {Boss:Eye.Spread}");

        TokenRebaker.Rebake(doc, Library("""{ "Eye": { "Spread": { "$type": "number", "$value": 24 } } }"""));

        frame.RelativeX.ShouldBe(24);
    }

    [Fact]
    public void ResolveOwner_BoundProperty_ReportsValueForTheInspector()
    {
        var (doc, frame, _) = Document();
        frame.TokenReferences.Add("RelativeX = {Boss:Eye.Spread}");

        var bound = TokenResolver.ResolveOwner(doc, Library("""{ "Eye": { "Spread": { "$type": "number", "$value": 24 } } }"""), frame)
            .Single();

        bound.Reference!.Property.ShouldBe("RelativeX");
        bound.Value.ShouldBe(24);
        bound.Error.ShouldBeNull();
    }
}
