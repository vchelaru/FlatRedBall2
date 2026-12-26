using AnimationEditor.Core.IO;
using Shouldly;
using System;
using System.IO;
using System.Linq;
using Xunit;

namespace AnimationEditor.Core.Tests;

public sealed class ProjectFileSearchTests : IDisposable
{
    private readonly TestHelpers.TempDir _dir = new();

    public void Dispose() => _dir.Dispose();

    // Some people keep their settings in a repository that is the whole user folder.
    [Fact]
    public void Under_FileInTheUserFoldersCheckout_SearchesOnlyItsOwnFolder()
    {
        string home = Path.Combine(_dir.Path, "home");
        foreach (var folder in new[] { "home/.git", "home/a/sub", "home/b", "game" }) Directory.CreateDirectory(Path.Combine(_dir.Path, folder));
        foreach (var file in new[] { "home/a/1.seqj", "home/a/sub/2.seqj", "home/b/3.seqj" }) File.WriteAllText(Path.Combine(_dir.Path, file), "");

        var search = ProjectFileSearch.Under(Path.Combine(_dir.Path, "game"), AchxFolderScanner.IsSequencePath,
            around: [Path.Combine(home, "a", "hero.achx")], userFolder: home);

        search.Files.Select(Path.GetFileName).ShouldBe(["1.seqj"]);
    }

    [Fact]
    public void IsWholeDrive_IsOnlyTheRoot()
    {
        string root = Path.GetPathRoot(_dir.Path)!;

        ProjectFileSearch.IsWholeDrive(root).ShouldBeTrue();
        ProjectFileSearch.IsWholeDrive(_dir.Path).ShouldBeFalse();
    }
}
