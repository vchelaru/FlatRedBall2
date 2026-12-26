using Shouldly;
using Xunit;

namespace AnimationEditor.Cli.Tests;

/// <summary>Ops that copy frames or chains take a list of addresses and keep its order.</summary>
public class AddressListTests : InlineBatchTests
{
    /// <summary>A chain of single-pixel-wide frames in source.achj: Down at x 0-3, Left at 10-13, "Up, back" at 20.</summary>
    public AddressListTests() => Write("source.achj", Doc(("Down", 0, 4), ("Left", 10, 4), ("Up, back", 20, 1)));

    private static string Doc(params (string Name, int X, int Count)[] chains) =>
        "{\"coordinateType\":\"Pixel\",\"timeMeasurementUnit\":\"Millisecond\",\"animationChains\":[" + string.Join(",", chains.Select(c =>
            $"{{\"name\":\"{c.Name}\",\"frames\":[{string.Join(",", Enumerable.Range(c.X, c.Count).Select(x =>
                $"{{\"textureName\":\"sheet.png\",\"frameLength\":100,\"leftCoordinate\":{x},\"rightCoordinate\":{x + 1},\"topCoordinate\":0,\"bottomCoordinate\":1}}"))}]}}")) + "]}";

    private int[] Lefts(string file, string chain) => Frames(file, chain).Select(f => (int)f.LeftCoordinate).ToArray();

    [Fact]
    public async Task ImportFrames_TakesAListInOrder_WithRepeatsAndSelectors()
    {
        var changed = await Ok("hero.achj", "add-chain Mix", "import-frames Down/2,Left/1,3,Down/2,Left/0-1 from=source.achj to=Mix");

        Lefts("hero.achj", "Mix").ShouldBe([2, 11, 13, 2, 10, 11]);
        Frames("hero.achj", "Mix").ShouldAllBe(f => f.FrameLength == 0.1f); // a frame named twice is converted once
        changed.ShouldBe(["Mix", "Mix/0", "Mix/1", "Mix/2", "Mix/3", "Mix/4", "Mix/5"]);
    }

    [Fact]
    public async Task DuplicateFrame_To_TakesAListInOrder()
    {
        await Ok("source.achj", "add-chain Mix", "duplicate-frame \"Left/1, Down/0,Left/1\" to=Mix");

        Lefts("source.achj", "Mix").ShouldBe([11, 0, 11]);
    }

    [Fact]
    public async Task DuplicateFrame_WithoutTo_PutsEachCopyAfterItsSource()
    {
        await Ok("source.achj", "duplicate-frame Down/0,Left/1,Down/2");

        Lefts("source.achj", "Down").ShouldBe([0, 0, 1, 2, 2, 3]);
        Lefts("source.achj", "Left").ShouldBe([10, 11, 11, 12, 13]);
    }

    [Theory]
    [InlineData("Left,Down", new[] { "Left", "Down" })]
    [InlineData("Left,*", new[] { "Left", "Down", "Up, back" })]
    [InlineData("\"Up, back\"", new[] { "Up, back" })]
    public async Task ImportChain_TakesAListInOrder(string list, string[] expected)
    {
        await Ok("hero.achj", $"import-chain {list} from=source.achj");

        Chains("hero.achj").Select(c => c.Name).Where(n => expected.Contains(n)).ShouldBe(expected);
    }

    [Theory]
    [InlineData("import-frames Down/0,Lef/1 from=source.achj to=Walk", "NotFound", "Lef")]
    [InlineData("import-frames Down/0,Left/9 from=source.achj to=Walk", "IndexOutOfRange", "Left")]
    [InlineData("import-chain Left,Dwn from=source.achj", "NotFound", "Dwn")]
    [InlineData("import-chain Left,Down from=source.achj name=New", "InvalidValue", "names 2 chains")]
    public async Task AWrongItem_FailsTheWholeList_AndIsNamed(string op, string code, string named) =>
        (await Fails("hero.achj", code, op)).ShouldContain(named);

    [Fact]
    public async Task Describe_GivesARectanglesFullSize()
    {
        (await Describe("hero.achj")).ShouldContain("Walk/2/rect/Hitbox  at 1,2 scale 4x6 size 8x12");
        (await Run("describe", PathOf("hero.achj"), "--json")).Out.ShouldMatch("\"scaleY\": ?6,\\s*\"width\": ?8,\\s*\"height\": ?12");
    }

    [Fact]
    public async Task Schema_ForAnimationOps_LeavesOutTheSequenceRules()
    {
        (await Run("--schema", "set-frame-*,import-frames")).Out.ShouldNotContain(Editing.SequenceOps.AddressSyntax);
        (await Run("--schema", "rename-*")).Out.ShouldContain(Editing.SequenceOps.AddressSyntax);
    }
}
