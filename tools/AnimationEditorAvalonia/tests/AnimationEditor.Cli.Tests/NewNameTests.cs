using FlatRedBall2.AnimationEditorCommon;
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

    [Theory]
    [InlineData("import-chain * from=other.achj", "A/B", "Hit", "Chain name 'A/B'")]
    [InlineData("import-chain * from=other.achj", "Roll", "C/D", "Shape name 'C/D'")]
    [InlineData("import-frames Roll/0 from=other.achj to=Walk", "Roll", "C/D", "Shape name 'C/D'")]
    public async Task ImportedNameWithASlash_IsRefused(string op, string chain, string shape, string says)
    {
        var frame = new AnimationFrameSave { TextureName = "sheet.png", FrameLength = 0.1f, RightCoordinate = 16, BottomCoordinate = 16, ShapesSave = new ShapesSave() };
        frame.ShapesSave.Add(new AARectSave { Name = shape, ScaleX = 4, ScaleY = 4 });
        Write("other.achj", new AnimationChainListSave
        {
            CoordinateType = TextureCoordinateType.Pixel, TimeMeasurementUnit = TimeMeasurementUnit.Second,
            AnimationChains = { new AnimationChainSave { Name = chain, Frames = { frame } } },
        }.ToJsonString());

        (await Fails("hero.achj", "InvalidAddress", op)).ShouldContain($"other.achj: {says} cannot contain '/'");
    }
}
