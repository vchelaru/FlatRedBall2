using Shouldly;
using Xunit;

namespace AnimationEditor.Cli.Tests;

/// <summary>Addresses split on '/', so no op may give an item a name that no later op could reach.</summary>
public class NewNameTests : InlineBatchTests
{
    [Theory]
    [InlineData("rename-chain Walk to=A/B")]
    [InlineData("rename-shape Walk/2/rect/Hitbox to=A/B")]
    [InlineData("add-chain A/B")]
    [InlineData("duplicate-chain Walk name=A/B")]
    [InlineData("import-chain Walk from=hero.achx name=A/B")]
    [InlineData("add-shape Walk/0 type=rect name=A/B")]
    public async Task NameWithASlash_IsRefused(string op) =>
        (await Fails("hero.achj", "InvalidAddress", op)).ShouldContain("cannot contain '/'");
}
