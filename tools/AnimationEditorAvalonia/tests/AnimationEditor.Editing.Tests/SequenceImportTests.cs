using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditor.Editing.Tests;

// Copies out of sub/other.seqj, whose source is sub/boss.achj, into sheet.seqj one folder up.
public class SequenceImportTests : IDisposable
{
    private readonly SeqWorkspace _w = new();

    public SequenceImportTests()
    {
        Directory.CreateDirectory(Path.Combine(_w.Dir, "sub"));
        File.Copy(_w.HeroPath, Path.Combine(_w.Dir, "sub", "boss.achj"));
        File.Copy(Path.Combine(_w.Dir, "sheet.png"), Path.Combine(_w.Dir, "sub", "sheet.png"));
        SequenceChainReferenceSave Block(string source, string chain, double start) => new() { Source = source, Chain = chain, Start = start };
        new SequenceListSave
        {
            Sources = { "boss.achj", "../hero.achj" },
            Sequences =
            {
                new SequenceSave
                {
                    Name = "Attack",
                    Tracks =
                    {
                        new SequenceTrackSave { Name = "Arm", Chains = { Block("boss.achj", "Walk", 1), Block("boss.achj", "Idle", 3) } },
                        new SequenceTrackSave { Name = "Leg", Chains = { Block("../hero.achj", "Idle", 0) } },
                    },
                },
                new SequenceSave
                {
                    Name = "Combo",
                    Tracks = { new SequenceTrackSave { Name = "Hits", References = [new SequenceReferenceSave { Sequence = "Attack", Start = 2 }] } },
                },
                new SequenceSave { Name = "Rest", Tracks = { new SequenceTrackSave { Name = "Body", Chains = { Block("boss.achj", "Walk", 0) } } } },
            },
        }.Save(OtherPath);
    }

    private string OtherPath => Path.Combine(_w.Dir, "sub", "other.seqj");

    public void Dispose() => _w.Dispose();

    private EditRunResult Apply(string ops)
    {
        var other = File.ReadAllBytes(OtherPath);
        var parsed = InlineOps.Parse(ops.Split('|'), SequenceOps.Specs);
        parsed.Error.ShouldBeNull();
        var run = SequenceOps.Apply(_w.Open(), parsed.Ops!);
        File.ReadAllBytes(OtherPath).ShouldBe(other);
        return run;
    }

    private SequenceListSave Applied(string ops)
    {
        var run = Apply(ops);
        run.Success.ShouldBeTrue(string.Join("; ", run.Result.Errors));
        return SequenceListSave.FromFile(_w.SeqPath);
    }

    [Fact]
    public void ImportSequence_AppendsItAndListsItsSourcesFromThisFolder()
    {
        var run = Apply("import-sequence Attack from=sub/other.seqj");

        run.Success.ShouldBeTrue(string.Join("; ", run.Result.Errors));
        var save = SequenceListSave.FromFile(_w.SeqPath);
        save.Sequences.Select(s => s.Name).ShouldBe(["Run", "Rest", "Attack"]);
        save.Sources.ShouldBe(["hero.achj", "sub/boss.achj"]);
        save.Sequences[2].Tracks.SelectMany(t => t.Chains).Select(b => (b.Source, b.Chain, b.Start))
            .ShouldBe([("sub/boss.achj", "Walk", 1d), ("sub/boss.achj", "Idle", 3d), ("hero.achj", "Idle", 0d)]);
        run.Result.Notes.ShouldBe(["Added source sub/boss.achj."]);
    }

    [Fact]
    public void ImportSequence_Glob_BringsThePlayedSequenceWithTheOneThatPlaysIt()
    {
        var save = Applied("import-sequence ?????* from=sub/other.seqj|import-sequence Rest from=sub/other.seqj name=Nap");

        save.Sequences.Select(s => s.Name).ShouldBe(["Run", "Rest", "Attack", "Combo", "Nap"]);
        save.Sequences[3].Tracks[0].References!.Single().Sequence.ShouldBe("Attack");
    }

    [Fact]
    public void ImportSequence_PlaysOneThisFileLacks_SaysWhichToImportFirst()
    {
        var before = _w.Bytes;

        var run = Apply("import-sequence Combo from=sub/other.seqj");

        run.Result.Errors.Single().ShouldEndWith("""Import it first: import-sequence "Attack" from="sub/other.seqj".""");
        _w.Bytes.ShouldBe(before);
    }

    [Fact]
    public void ImportSequence_PlaysADifferentOneOfThatName_Warns()
    {
        var run = Apply("add-sequence Attack|import-sequence Combo from=sub/other.seqj");

        run.Result.Warnings.ShouldContain("The copy plays 'Attack' of this file, which is not the same as 'Attack' in other.seqj.");
    }

    [Theory]
    [InlineData("import-sequence Rest from=sub/other.seqj", "import one sequence at a time with name=")]
    [InlineData("import-sequence * from=sub/other.seqj name=X", "name is for a single sequence")]
    [InlineData("import-sequence Run from=sheet.seqj", "use duplicate-sequence")]
    [InlineData("import-sequence Run from=sub/gone.seqj", "File not found")]
    [InlineData("import-sequence Run from=sub/broken.seqj", "Could not open broken.seqj")]
    [InlineData("import-sequence *R* from=sub/spaced.seqj", "import one sequence at a time with name=")]
    [InlineData("import-track */* from=sub/spaced.seqj to=Run", "import one track at a time with name=")]
    [InlineData("import-sequence Run from=hero.achj", "from must be a .seqj file")]
    [InlineData("import-track Rest/Body from=sub/other.seqj to=Run", "import one track at a time with name=")]
    [InlineData("import-track */* from=sub/other.seqj to=Run", "import from one sequence at a time")]
    [InlineData("import-block Attack/*/0 from=sub/other.seqj to=Run/Body", "import from one track at a time")]
    [InlineData("import-block Combo/Hits/0 from=sub/other.seqj to=Run/Body", "add-block with sequence")]
    public void Import_Refused_SaysWhatToDoAndWritesNothing(string op, string message)
    {
        File.WriteAllText(Path.Combine(_w.Dir, "sub", "broken.seqj"), "{ \"version\": 1,");
        // Hand-written names with outer spaces, which a copy loses.
        new SequenceListSave { Sequences = { new SequenceSave { Name = " Run ", Tracks = { new SequenceTrackSave { Name = " Body " } } } } }
            .Save(Path.Combine(_w.Dir, "sub", "spaced.seqj"));
        var before = _w.Bytes;

        var run = Apply(op);

        run.Success.ShouldBeFalse();
        run.Result.Errors.Single().ShouldContain(message);
        _w.Bytes.ShouldBe(before);
    }

    [Fact]
    public void ImportTrack_LandsAtTheIndexInFileOrder()
    {
        var save = Applied("import-track Attack/* from=sub/other.seqj to=Run index=1");

        save.Sequences[0].Tracks.Select(t => t.Name).ShouldBe(["Body", "Arm", "Leg", "Shadow"]);
        save.Sequences[0].Tracks[1].Chains[0].Source.ShouldBe("sub/boss.achj");
    }

    [Theory]
    [InlineData("", 1, 3)]
    [InlineData(" start=5", 5, 7)]
    public void ImportBlock_AppendsToTheTrackKeepingTheDistances(string start, double first, double second)
    {
        var save = Applied("import-block Attack/Arm/* from=sub/other.seqj to=Run/Shadow" + start);

        save.Sequences[0].Tracks.Select(t => t.Name).ShouldBe(["Body", "Shadow"]);
        save.Sequences[0].Tracks[1].Chains.Select(b => (b.Chain, b.Start)).ShouldBe([("Idle", 0d), ("Walk", first), ("Idle", second)]);
    }

    [Fact]
    public void SortSequences_OrdersByName()
    {
        Applied("sort-sequences").Sequences.Select(s => s.Name).ShouldBe(["Rest", "Run"]);
    }

    [Theory]
    [InlineData("hero.achj", 1, "villain.achj,hero.achj")]
    [InlineData("villain.achj", 0, "villain.achj,hero.achj")]
    public void ReorderSource_EndsAtTheIndex(string source, int index, string expected)
    {
        Applied($"add-source villain.achj|reorder-source {source} index={index}").Sources.ShouldBe(expected.Split(','));
    }
}
