using System.Collections.Generic;
using System.Linq;
using AnimationEditor.Core.Tokens;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditor.Core.Tests.Tokens;

public class TokenPasteTests
{
    private static TokenDocument Document(string path, params (string Alias, string Path)[] files)
    {
        var save = new AnimationChainListSave();
        save.TokenFiles.AddRange(files.Select(f => new TokenFileSave { Alias = f.Alias, Path = f.Path }));
        return new TokenDocument(save, path);
    }

    private static AnimationFrameSave Frame(params string[] references)
    {
        var frame = new AnimationFrameSave();
        frame.TokenReferences.AddRange(references);
        return frame;
    }

    [Fact]
    public void CarriedFiles_ReferencedAliasesOnly_WithFullPaths()
    {
        var source = Document(@"C:\proj\a.achx", ("Boss", "Boss.tokens.json"), ("Unused", "Other.tokens.json"));
        var shape = new CircleSave { Name = "Eye", TokenReferences = { "Radius = {Boss:Eye.Size}" } };
        var frame = new AnimationFrameSave { ShapesSave = new ShapesSave() };
        frame.ShapesSave.Add(shape);

        var carried = TokenPaste.CarriedFiles(source, [frame]);

        carried.Select(f => (f.Alias, f.Path)).ShouldBe([("Boss", "C:/proj/Boss.tokens.json")]);
    }

    [Fact]
    public void MapInto_TargetHasTheFileUnderAnotherAlias_ReusesIt()
    {
        var target = Document(@"C:\proj\b.achx", ("Enemy", "Boss.tokens.json"));
        var frame = Frame("RelativeX = {Boss:Eye.Spread}");

        var added = TokenPaste.MapInto(target, [frame], [new TokenFileSave { Alias = "Boss", Path = @"C:\proj\Boss.tokens.json" }], _ => true);

        added.ShouldBeEmpty();
        frame.TokenReferences.ShouldBe(["RelativeX = {Enemy:Eye.Spread}"]);
    }

    [Fact]
    public void MapInto_AliasTakenByAnotherFile_AddsTheFileUnderANumberedAlias()
    {
        var target = Document(@"C:\proj\sub\b.achx", ("Boss", "Mine.tokens.json"));
        var frame = Frame("RelativeX = {Boss:Eye.Spread}");

        var added = TokenPaste.MapInto(target, [frame], [new TokenFileSave { Alias = "Boss", Path = @"C:\proj\Boss.tokens.json" }], _ => true);

        added.Select(f => (f.Alias, f.Path)).ShouldBe([("Boss2", "../Boss.tokens.json")]);
        frame.TokenReferences.ShouldBe(["RelativeX = {Boss2:Eye.Spread}"]);
        target.Save.TokenFiles.ShouldHaveSingleItem();
    }

    [Fact]
    public void MapInto_SourceFileGone_KeepsTheReference()
    {
        var target = Document(@"C:\proj\b.achx");
        var frame = Frame("RelativeX = {Boss:Eye.Spread}");

        var added = TokenPaste.MapInto(target, [frame], [new TokenFileSave { Alias = "Boss", Path = @"C:\proj\Boss.tokens.json" }], _ => false);

        added.ShouldBeEmpty();
        frame.TokenReferences.ShouldBe(["RelativeX = {Boss:Eye.Spread}"]);
    }
}
