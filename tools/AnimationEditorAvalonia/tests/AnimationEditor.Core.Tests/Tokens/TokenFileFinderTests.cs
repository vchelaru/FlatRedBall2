using System.IO;
using AnimationEditor.Core.Tokens;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditor.Core.Tests.Tokens;

public class TokenFileFinderTests : System.IDisposable
{
    private readonly TestHelpers.TempDir _dir = new();

    public void Dispose() => _dir.Dispose();

    private string Touch(string relative)
    {
        // The literals use \ for readability; the folders are real, so they take the host separator.
        var path = Native(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "{}");
        return path;
    }

    private TokenDocument SaveAt(string relative) =>
        new(new AnimationChainListSave(), Native(relative));

    private string Native(string relative) => Path.Combine(_dir.Path, relative.Replace('\\', Path.DirectorySeparatorChar));

    [Fact]
    public void Find_ProjectRoot_ScansRecursivelySkippingBinObj()
    {
        var deep = Touch(@"Art\Boss\Boss.tokens.json");
        Touch(@"bin\Debug\Boss.tokens.json");
        Touch(@"Art\notes.json");

        var found = TokenFileFinder.Find(_dir.Path, SaveAt(@"Anim\a.achx"));

        found.ShouldBe([Path.GetFullPath(deep)], ignoreOrder: true);
    }

    [Fact]
    public void Find_NoProjectRoot_ScansOnlyTheAchxFolderItself()
    {
        var beside = Touch(@"Anim\Ui.tokens.json");
        Touch(@"Anim\Sub\Deeper.tokens.json");

        var found = TokenFileFinder.Find(null, SaveAt(@"Anim\a.achx"));

        found.ShouldBe([Path.GetFullPath(beside)]);
    }

    [Fact]
    public void Find_ReferencedTokenFile_ScansItsFolder()
    {
        var referenced = Touch(@"Shared\Boss.tokens.json");
        var sibling = Touch(@"Shared\Fx.tokens.json");
        var save = SaveAt(@"Anim\a.achx");
        save.Save.TokenFiles.Add(new TokenFileSave { Alias = "Boss", Path = "../Shared/Boss.tokens.json" });

        var found = TokenFileFinder.Find(null, save);

        found.ShouldBe([Path.GetFullPath(referenced), Path.GetFullPath(sibling)], ignoreOrder: true);
    }

    [Fact]
    public void Find_ProjectFile_ScansItsFolderRecursively()
    {
        // ProjectFile is the .gluj the .achx belongs to; its folder acts as a project root.
        var deep = Touch(@"Game\Content\Tokens\Boss.tokens.json");
        Touch(@"Game\Game.gluj");
        var save = SaveAt(@"Game\Content\Anim\a.achx");
        save.Save.ProjectFile = "../../Game.gluj";

        var found = TokenFileFinder.Find(null, save);

        found.ShouldBe([Path.GetFullPath(deep)]);
    }
}
