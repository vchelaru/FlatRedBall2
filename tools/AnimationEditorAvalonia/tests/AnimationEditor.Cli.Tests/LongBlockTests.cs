using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditor.Cli.Tests;

/// <summary>The long-block warning: a block that follows its chain's length, on a chain that holds one frame very long.</summary>
public class LongBlockTests : InlineBatchTests
{
    public LongBlockTests() => new SequenceListSave { Sources = { "hero.achj" }, Sequences = { new SequenceSave { Name = "Run", Tracks = { new SequenceTrackSave { Name = "Body" } } } } }.Save(PathOf("run.seqj"));

    // Longer than the ops and the editor let a frame be, as a file written by hand can be.
    private void SetLength(int frame, float length, TimeMeasurementUnit unit = TimeMeasurementUnit.Second)
    {
        var save = AnimationChainListSave.FromJsonFile(PathOf("hero.achj"));
        save.TimeMeasurementUnit = unit;
        foreach (var f in save.AnimationChains[0].Frames) f.FrameLength = 0;
        save.AnimationChains[0].Frames[frame].FrameLength = length;
        save.SaveJson(PathOf("hero.achj"));
    }

    private async Task<string> Check() => (await Run("check", PathOf("run.seqj"))).Out;

    [Fact]
    public async Task AddBlock_AndCheck_NameTheBlockTheFrameAndTheLength()
    {
        SetLength(2, 9999);

        var warning = (await Warnings("run.seqj", "add-block Run/Body chain=Walk")).ShouldHaveSingleItem();

        warning.ShouldStartWith("Run/Body/0 lasts 9999");
        warning.ShouldContain("frame Walk/2 is 9999 seconds long");
        warning.ShouldContain("length=");
        (await Check()).ShouldContain($"warning[long-block]: {warning}");
        // Only the new one is told again.
        (await Warnings("run.seqj", "add-block Run/Body chain=Walk")).ShouldHaveSingleItem().ShouldStartWith("Run/Body/1 lasts ");
        (await Warnings("run.seqj", "set-block-length Run/Body/* length=0.4")).ShouldNotContain(w => w.Contains("lasts"));
        (await Check()).ShouldNotContain("long-block");
    }

    [Theory]
    [InlineData(TimeMeasurementUnit.Second, 60f, false)]
    [InlineData(TimeMeasurementUnit.Second, 60.5f, true)]
    [InlineData(TimeMeasurementUnit.Millisecond, 60000f, false)]
    [InlineData(TimeMeasurementUnit.Millisecond, 60500f, true)]
    public async Task TheLimit_IsAFrameOfAMinute_InAnyUnit(TimeMeasurementUnit unit, float length, bool warns)
    {
        SetLength(0, length, unit);

        (await Warnings("run.seqj", "add-block Run/Body chain=Walk")).Length.ShouldBe(warns ? 1 : 0);
    }

    [Fact]
    public async Task ABlockTheNextOneCutsShort_IsOnlyCutShort()
    {
        SetLength(2, 9999);
        await Ok("run.seqj", "add-block Run/Body chain=Walk", "add-block Run/Body chain=Idle start=1");

        var check = await Check();

        check.ShouldContain("cut-short");
        check.ShouldNotContain("long-block");
    }
}
