using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AnimationEditor.Core.Tokens;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditor.Core.Tests.Tokens;

[Collection("SequentialSingletons")]
public class AppCommandsTokenTests : IDisposable
{
    private readonly TestHelpers.TempDir _dir = new();
    private readonly TestServices _ctx = TestHelpers.SetupFreshAcls();

    public void Dispose() => _dir.Dispose();

    private string TokenFile => Path.Combine(_dir.Path, "Boss.tokens.json");

    private void WriteToken(double spread) =>
        File.WriteAllText(TokenFile, $$"""{ "Eye": { "Spread": { "$type": "number", "$value": {{spread}} } } }""");

    // An .achx beside Boss.tokens.json whose first frame's RelativeX is bound to Eye.Spread, baked as bakedX.
    private string WriteAchx(float bakedX)
    {
        var path = Path.Combine(_dir.Path, "a.achx");
        var frame = new AnimationFrameSave { FrameLength = 0.1f, RelativeX = bakedX, TokenReferences = { "RelativeX = {Boss:Eye.Spread}" } };
        var chain = new AnimationChainSave { Name = "Walk" };
        chain.Frames.Add(frame);
        var save = new AnimationChainListSave { CoordinateType = TextureCoordinateType.Pixel };
        save.AnimationChains.Add(chain);
        save.TokenFiles.Add(new TokenFileSave { Alias = "Boss", Path = "Boss.tokens.json" });
        save.Save(path);
        return path;
    }

    private AnimationFrameSave Frame => _ctx.ProjectManager.AnimationChainListSave!.AnimationChains[0].Frames[0];

    [Fact]
    public void LoadAnimationChain_TokenDisagrees_RebakesAsOneUndoableEdit()
    {
        WriteToken(24);
        var path = WriteAchx(bakedX: 10);
        var rebakes = new List<TokenRebakeResult>();
        _ctx.AppCommands.TokensRebaked += rebakes.Add;

        _ctx.AppCommands.LoadAnimationChain(path);

        Frame.RelativeX.ShouldBe(24);
        rebakes.ShouldHaveSingleItem().Changes.ShouldHaveSingleItem().OldValue.ShouldBe(10);
        _ctx.UndoManager.UndoHistory.ShouldHaveSingleItem().Description.ShouldBe("Update Token Values");
        _ctx.UndoManager.Undo();
        Frame.RelativeX.ShouldBe(10);
    }

    [Fact]
    public void LoadAnimationChain_TokenAgrees_LeavesNoUndoEntry()
    {
        WriteToken(24);
        var path = WriteAchx(bakedX: 24);

        _ctx.AppCommands.LoadAnimationChain(path);

        _ctx.UndoManager.CanUndo.ShouldBeFalse();
        _ctx.AppCommands.Tokens.Files.ShouldHaveSingleItem().Tokens.GetTokens("number").Single().Path.ShouldBe("Eye.Spread");
    }

    [Fact]
    public void SourceChangedOnDisk_TokenFileEdited_Rebakes()
    {
        var spy = new AppCommandsHotReloadTests.SpyHotReloadWatcher();
        _ctx.AppCommands.HotReloadWatcher = spy;
        _ctx.AppCommands.WireHotReloadWatcher();
        WriteToken(24);
        _ctx.AppCommands.LoadAnimationChain(WriteAchx(bakedX: 24));
        spy.LastSourcePaths.ShouldBe([Path.GetFullPath(TokenFile)]);

        WriteToken(30);
        spy.RaiseSourceChanged(TokenFile);

        Frame.RelativeX.ShouldBe(30);
    }

    [Theory]
    [InlineData("""{ "Eye": { "Spread": { "$type": "number", "$value": "{Eye.Gone}" } } }""", TokenErrorKind.TokenInError)]
    [InlineData("""{ "Eye": { "Spread": """, TokenErrorKind.UnreadableFile)]
    public void SourceChangedOnDisk_TokenNowBroken_ReportsTheErrorAndKeepsTheBakedValue(string brokenJson, TokenErrorKind expected)
    {
        var spy = new AppCommandsHotReloadTests.SpyHotReloadWatcher();
        _ctx.AppCommands.HotReloadWatcher = spy;
        _ctx.AppCommands.WireHotReloadWatcher();
        WriteToken(24);
        _ctx.AppCommands.LoadAnimationChain(WriteAchx(bakedX: 24));

        File.WriteAllText(TokenFile, brokenJson);
        spy.RaiseSourceChanged(TokenFile);

        Frame.RelativeX.ShouldBe(24);
        var document = new TokenDocument(_ctx.ProjectManager.AnimationChainListSave!, _ctx.ProjectManager.FileName);
        TokenFieldState.For(document, _ctx.AppCommands.Tokens, [Frame], "RelativeX").Status.ShouldBe(TokenFieldStatus.Broken);
        TokenResolver.ResolveAll(document, _ctx.AppCommands.Tokens).ShouldHaveSingleItem().Error!.Kind.ShouldBe(expected);
    }

    [Fact]
    public void BindToken_ThenUndo_RestoresUnboundValueAndFileList()
    {
        WriteToken(24);
        var path = Path.Combine(_dir.Path, "b.achx");
        var save = new AnimationChainListSave { CoordinateType = TextureCoordinateType.Pixel };
        save.AnimationChains.Add(new AnimationChainSave { Name = "Walk", Frames = { new AnimationFrameSave { FrameLength = 0.1f, RelativeX = 3 } } });
        save.Save(path);
        _ctx.AppCommands.LoadAnimationChain(path);

        _ctx.AppCommands.BindToken([Frame], "RelativeX", TokenFile, "Eye.Spread");

        Frame.RelativeX.ShouldBe(24);
        Frame.TokenReferences.ShouldBe(["RelativeX = {Boss:Eye.Spread}"]);
        _ctx.ProjectManager.AnimationChainListSave!.TokenFiles.Single().Path.ShouldBe("Boss.tokens.json");

        _ctx.UndoManager.Undo();

        Frame.RelativeX.ShouldBe(3);
        Frame.TokenReferences.ShouldBeEmpty();
        _ctx.ProjectManager.AnimationChainListSave!.TokenFiles.ShouldBeEmpty();
    }

    [Fact]
    public void UnbindToken_LastReference_KeepsValueAndDropsTheFile()
    {
        WriteToken(24);
        _ctx.AppCommands.LoadAnimationChain(WriteAchx(bakedX: 24));

        _ctx.AppCommands.UnbindToken([Frame], "RelativeX");

        Frame.RelativeX.ShouldBe(24);
        Frame.TokenReferences.ShouldBeEmpty();
        _ctx.ProjectManager.AnimationChainListSave!.TokenFiles.ShouldBeEmpty();
        _ctx.UndoManager.UndoHistory.ShouldHaveSingleItem().Description.ShouldBe("Unbind Token");
        _ctx.UndoManager.Undo();
        Frame.TokenReferences.ShouldBe(["RelativeX = {Boss:Eye.Spread}"]);
        _ctx.ProjectManager.AnimationChainListSave!.TokenFiles.ShouldHaveSingleItem();
    }

    [Fact]
    public void SetFrameFlip_OffsetXBound_FlipsButKeepsTheOffset()
    {
        WriteToken(24);
        _ctx.AppCommands.LoadAnimationChain(WriteAchx(bakedX: 24));
        Frame.RelativeY = 5;

        _ctx.AppCommands.SetFrameFlip([Frame], flipHorizontal: true, flipVertical: true);

        Frame.FlipHorizontal.ShouldBeTrue();
        Frame.RelativeX.ShouldBe(24);
        Frame.RelativeY.ShouldBe(-5);
        AnimationChainListSave.FromFile(Path.Combine(_dir.Path, "a.achx")).AnimationChains[0].Frames[0].RelativeX.ShouldBe(24);
        _ctx.UndoManager.Undo();
        Frame.FlipHorizontal.ShouldBeFalse();
        Frame.RelativeX.ShouldBe(24);
        Frame.RelativeY.ShouldBe(5);
    }

    [Fact]
    public void SetFrameRelative_OnlyBoundValues_LeavesNoUndoEntry()
    {
        WriteToken(24);
        _ctx.AppCommands.LoadAnimationChain(WriteAchx(bakedX: 24));

        _ctx.AppCommands.SetFrameRelative([Frame], 99f, null);

        Frame.RelativeX.ShouldBe(24);
        _ctx.UndoManager.CanUndo.ShouldBeFalse();
    }

    // A frame copied from another .achx whose alias Boss names Boss.tokens.json.
    private TokenFileSave[] CopiedFrom(out AnimationFrameSave frame, string alias = "Boss")
    {
        frame = new AnimationFrameSave { FrameLength = 0.1f, RelativeX = 24, TokenReferences = { $"RelativeX = {{{alias}:Eye.Spread}}" } };
        return [new TokenFileSave { Alias = alias, Path = TokenFile }];
    }

    [Fact]
    public void PasteFrames_TokenFileNewToTheTarget_AddsItInTheSameUndoEntry()
    {
        WriteToken(24);
        var target = Path.Combine(_dir.Path, "Sub", "b.achx");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var save = new AnimationChainListSave { CoordinateType = TextureCoordinateType.Pixel };
        save.AnimationChains.Add(new AnimationChainSave { Name = "Run" });
        save.Save(target);
        _ctx.AppCommands.LoadAnimationChain(target);
        var chain = _ctx.ProjectManager.AnimationChainListSave!.AnimationChains[0];
        var tokenFiles = CopiedFrom(out var copied);

        _ctx.AppCommands.PasteFrames(chain, [copied], null, tokenFiles);

        var files = _ctx.ProjectManager.AnimationChainListSave!.TokenFiles;
        files.Select(f => (f.Alias, f.Path)).ShouldBe([("Boss", "../Boss.tokens.json")]);
        chain.Frames.ShouldHaveSingleItem().TokenReferences.ShouldBe(["RelativeX = {Boss:Eye.Spread}"]);
        _ctx.UndoManager.UndoHistory.ShouldHaveSingleItem();
        _ctx.UndoManager.Undo();
        files.ShouldBeEmpty();
        chain.Frames.ShouldBeEmpty();
    }

    [Fact]
    public void PasteFrames_SameTokenFileUnderAnotherAlias_UsesTheTargetAlias()
    {
        WriteToken(24);
        _ctx.AppCommands.LoadAnimationChain(WriteAchx(bakedX: 24));
        var tokenFiles = CopiedFrom(out var copied, alias: "Enemy");

        _ctx.AppCommands.PasteFrames(_ctx.ProjectManager.AnimationChainListSave!.AnimationChains[0], [copied], null, tokenFiles);

        _ctx.ProjectManager.AnimationChainListSave!.TokenFiles.ShouldHaveSingleItem().Alias.ShouldBe("Boss");
        _ctx.ProjectManager.AnimationChainListSave!.AnimationChains[0].Frames[1].TokenReferences
            .ShouldBe(["RelativeX = {Boss:Eye.Spread}"]);
    }

    [Fact]
    public async Task SaveAs_AnotherFolder_RebasesTheTokenFilePath()
    {
        WriteToken(24);
        _ctx.AppCommands.LoadAnimationChain(WriteAchx(bakedX: 24));
        var target = Path.Combine(_dir.Path, "Sub", "a.achx");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        _ctx.AppCommands.FileDialogService = new StubFileDialogService(target);

        await _ctx.AppCommands.SaveCurrentAnimationChainListAsync();

        AnimationChainListSave.FromFile(target).TokenFiles.Single().Path.ShouldBe("../Boss.tokens.json");
    }
}
