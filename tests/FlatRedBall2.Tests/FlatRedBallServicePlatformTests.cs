using Shouldly;
using Xunit;

namespace FlatRedBall2.Tests;

// Platform decisions are made from what the host is (browser or not), never from which graphics
// backend the engine was compiled against.
public class FlatRedBallServicePlatformTests
{
    [Theory]
    [InlineData("/Content/a.gumx", "Content/a.gumx")]
    [InlineData("//Content\\a.gumx", "Content\\a.gumx")]
    [InlineData("Content/a.gumx", "Content/a.gumx")]
    public void ToTitleContainerPath_LeadingSeparators_AreStripped(string path, string expected)
    {
        FlatRedBallService.ToTitleContainerPath(path).ShouldBe(expected);
    }

    [Fact]
    public void ConfigureStorage_BrowserHostWithoutFactory_StaysInMemoryAndNotPersistent()
    {
        var engine = new FlatRedBallService { IsBrowserHost = true };

        engine.ConfigureStorage(new EngineInitSettings { StorageName = "my-game" });

        engine.Storage.IsPersistent.ShouldBeFalse();
    }

    // A .gumpkg bundle hands misses to the hook that was installed before it, and throws when there
    // is none, so on desktop a loose file next to a bundle (an icon outside the Gum project) needs a
    // disk reader installed up front.
    [Fact]
    public void GumFileReader_DesktopHost_ReadsAbsolutePathFromDisk()
    {
        var path = System.IO.Path.GetTempFileName();
        try
        {
            System.IO.File.WriteAllText(path, "svg");

            var reader = FlatRedBallService.GumFileReader(isBrowserHost: false);

            reader.ShouldNotBeNull();
            using var stream = reader(path);
            new System.IO.StreamReader(stream).ReadToEnd().ShouldBe("svg");
        }
        finally
        {
            System.IO.File.Delete(path);
        }
    }
}
