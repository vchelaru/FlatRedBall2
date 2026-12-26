using System.Collections.Concurrent;
using AnimationEditor.Core.IO;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditor.Cli.Tests;

/// <summary>An edit reads the files its document names and never searches the project folder for others.</summary>
public class ProjectSearchTests : InlineBatchTests
{
    private const string Token = """{ "Eye": { "Spread": { "$type": "number", "$value": 24 } } }""";

    /// <summary>A project with files in subfolders, and an animation in it that names the project file.</summary>
    private void WriteProject(bool bound)
    {
        foreach (var folder in new[] { "game/Content/Art", "game/Content/Anim", "game/.git/objects", "game/Shared" }) Directory.CreateDirectory(PathOf(folder));
        // Not XML, as a .gluj is not, which is when the editor lists every PNG of the project.
        Write("game/Game.gluj", "{}");
        Write("game/Content/Art/Unused.tokens.json", Token);
        Write("game/Shared/Boss.tokens.json", Token);
        File.Copy(PathOf("sheet.png"), PathOf("game/Content/Anim/sheet.png"));

        var frame = new AnimationFrameSave { TextureName = "sheet.png", FrameLength = 0.1f, RightCoordinate = 16, BottomCoordinate = 16, RelativeX = 10 };
        var save = new AnimationChainListSave { CoordinateType = TextureCoordinateType.Pixel, ProjectFile = "../../Game.gluj" };
        save.AnimationChains.Add(new AnimationChainSave { Name = "Walk", Frames = { frame } });
        if (bound)
        {
            frame.TokenReferences.Add("RelativeX = {Boss:Eye.Spread}");
            save.TokenFiles.Add(new TokenFileSave { Alias = "Boss", Path = "../../Shared/Boss.tokens.json" });
        }
        save.Save(PathOf("game/Content/Anim/a.achx"));
    }

    private async Task<int> FoldersListedBy(Func<Task> run)
    {
        var listed = new ConcurrentBag<string>();
        // Tests of other classes run at the same time; only this one's folder counts.
        void Count(string folder) { if (Path.GetFullPath(folder).StartsWith(Path.GetFullPath(PathOf(".")), StringComparison.OrdinalIgnoreCase)) listed.Add(folder); }
        FolderWalk.FolderListed += Count;
        try { await run(); }
        finally { FolderWalk.FolderListed -= Count; }
        return listed.Count;
    }

    [Fact]
    public async Task Edit_WithoutTokens_ListsNoFolders()
    {
        WriteProject(bound: false);

        (await FoldersListedBy(() => Ok("game/Content/Anim/a.achx", "set-frame-length Walk/0 length=0.2"))).ShouldBe(0);
    }

    // --project is a folder to look in when a chain goes away, so an edit that keeps every chain looks nowhere.
    [Theory]
    [InlineData("set-frame-length Walk/0 length=0.2", false)]
    [InlineData("rename-chain Walk to=Run", true)]
    public async Task Edit_WithProject_ListsFoldersOnlyWhenAChainGoesAway(string op, bool lists)
    {
        WriteProject(bound: false);

        int listed = await FoldersListedBy(async () =>
        {
            var output = new StringWriter();
            string[] args = ["edit", PathOf("game/Content/Anim/a.achx"), "--op", op, "--project", PathOf("game")];
            (await CliApp.RunAsync(args, output, output)).ShouldBe(0, output.ToString());
        });

        (listed > 0).ShouldBe(lists);
    }

    [Fact]
    public async Task Edit_WithABoundField_ReadsTheListedTokenFileWithoutSearching()
    {
        WriteProject(bound: true);

        (await FoldersListedBy(() => Ok("game/Content/Anim/a.achx", "set-frame-length Walk/0 length=0.2"))).ShouldBe(0);

        Frames("game/Content/Anim/a.achx", "Walk")[0].RelativeX.ShouldBe(24);
    }
}
