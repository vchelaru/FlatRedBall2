using Shouldly;
using Xunit;

namespace AnimationEditor.Cli.Tests;

/// <summary>clear-frame-texture, on one or many frames.</summary>
public class ClearFrameTextureTests : InlineBatchTests
{
    [Theory]
    [InlineData("hero.achx")]
    [InlineData("hero.achj")]
    public async Task ManyFrames_LoseTheirTexture_AndNothingElseInTheFileChanges(string file)
    {
        var before = Raw(file).Split('\n');

        (await Ok(file, "clear-frame-texture Walk/1-2")).ShouldBe(["Walk/1", "Walk/2"]);

        Frames(file, "Walk").Select(f => f.TextureName).ShouldBe(["sheet.png", "", ""]);
        var after = Raw(file).Split('\n');
        after.Length.ShouldBe(before.Length);
        after.Where((line, i) => line != before[i]).ShouldAllBe(line => line.Contains("extureName"));
        (await Ok(file, "clear-frame-texture Walk/1-2")).ShouldBeEmpty();
    }

    [Fact]
    public async Task ALockedChainOrATileset_IsRefused()
    {
        await Fails("hero.achj", "Locked", "set-chain-locked Walk value=true", "clear-frame-texture Walk/0");
        (await Fails("tiles.tsx", "NotSupportedInTsx", "clear-frame-texture Walk/0")).ShouldContain("a frame's texture cannot change");
    }
}
