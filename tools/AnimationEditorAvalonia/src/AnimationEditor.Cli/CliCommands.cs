using System.Globalization;
using AnimationEditor.Editing;

namespace AnimationEditor.Cli;

/// <summary>One option of a command.</summary>
/// <param name="Needs">The error when its value is missing; null for a flag, which takes none.</param>
/// <param name="ForSequence">True when only a .seqj takes it, false when a .seqj does not; null when any file does.</param>
/// <param name="WrongKind">The error when the file is of the other kind.</param>
internal sealed record CliOption(string Name, string? Needs = null, bool? ForSequence = null, string? WrongKind = null)
{
    public override string ToString() => ForSequence switch { true => $"{Name} (.seqj only)", false => $"{Name} (not .seqj)", null => Name };
}

/// <summary>A command and every option it takes. <paramref name="TakesArgument"/> is whether it takes one argument besides its name: a file, or a topic for the schema and help. Parsing and the error text both read this, so an option not listed here is refused.</summary>
internal sealed record CliCommand(string Name, bool TakesArgument, params CliOption[] Options)
{
    /// <summary>The most files the command takes.</summary>
    public int MaxFiles { get; init; } = 1;

    public CliOption? Find(string option) => Options.FirstOrDefault(o => o.Name == option);

    public string Refusal(string option) =>
        $"{Name} does not take {option}{(CliCommands.Find(option) is null ? "" : $" (run 'aecli {option}' on its own)")}; it takes {(Options.Length == 0 ? "no options" : string.Join(", ", Options.AsEnumerable()))}.";

    /// <summary>The error when <paramref name="file"/> is of the kind one of the <paramref name="given"/> options is not for, or null.</summary>
    public string? WrongKind(string file, IEnumerable<string> given)
    {
        bool isSequence = SequenceFileReader.IsSequenceFile(file);
        return Options.FirstOrDefault(o => o.ForSequence == !isSequence && given.Contains(o.Name))?.WrongKind;
    }
}

/// <summary>The commands of aecli with the options each one takes.</summary>
internal static class CliCommands
{
    private const string ChainIsNotForSequences = "--chain applies to .achx/.achj files; a .seqj takes --sequence and --track.";
    private const string SequenceAndTrackAreNotForChains = "--sequence and --track apply to .seqj files; an .achx/.achj takes --chain.";

    private static CliOption Flag(string name) => new(name);

    private static CliOption Value(string name, bool? forSequence = null, string? wrongKind = null) => new(name, $"{name} needs a value.", forSequence, wrongKind);

    private static readonly CliOption Json = Flag("--json");
    private static readonly CliOption Chain = Value("--chain", false, ChainIsNotForSequences);
    private static readonly CliOption Sequence = Value("--sequence", true, SequenceAndTrackAreNotForChains);
    private static readonly CliOption Track = Value("--track", true, SequenceAndTrackAreNotForChains);
    private static readonly CliOption Pass = Value("--pass", true, "--pass is for .seqj sequences.");

    private static readonly CliOption Project = new("--project", "--project needs a folder.", false,
        "--project finds the sequences that play an .achx/.achj; editing a .seqj breaks no other file, so leave it out.");

    private static readonly CliOption Renamed = new("--renamed", "--renamed needs <old name>=<new name>[,<old>=<new> ...].", false, "--renamed is for the chains of .achx/.achj files.");

    private const string CopyNeeds = "--to needs a folder or a new .seqj path.";

    private static readonly CliCommand[] All =
    [
        new("describe", true, Chain, Sequence, Track, Flag("--summary"), new CliOption("--pixels", null, false, "--pixels is for .achx, .achj and .tsx files."), Json),
        new("diff", true, Value("--chain"), Renamed, Json) { MaxFiles = 2 },
        new("check", true, Json),
        new("new", true, Json),
        new("refresh-tokens", true, Json),
        new("convert", true, new CliOption("--to", "--to needs achj or achx."),
            new CliOption("--project", "--project needs a folder."), Flag("--recycle"), Json),
        new("copy", true, new CliOption("--to", CopyNeeds), Json),
        new("move", true, new CliOption("--to", CopyNeeds), Json),
        new("edit", true, new CliOption("--ops", "--ops needs a file."),
            new CliOption("--op", "--op needs an operation, e.g. --op \"set-frame-offset Walk/0 x=4\"."), Value("--out"), Project, Json),
        new("render", true, Value("--out"),
            Value("--sequence", true, "--sequence is for .seqj; use --chain with an .achx/.achj."),
            Value("--chain", false, "--chain is for .achx/.achj; use --sequence with a .seqj."),
            Value("--at"), Value("--frame", false, RenderPlanner.FrameIsForChains), Pass, Value("--scale"), Value("--background"), Value("--bounds"),
            Flag("--grid"), Flag("--shapes"), Flag("--sheet"), new CliOption("--columns", null, false, "--columns is for .achx/.achj files."),
            Flag("--gif"), Flag("--webp"), Value("--before", false, "--before compares .achx/.achj files."), Renamed, Json) { MaxFiles = int.MaxValue },
        new("at", true, Value("--time"), Sequence, Track, Chain, Pass, Flag("--shapes-only"), Json),
        new("--schema", true, Json),
        new("schema", true, Json),
        new("--version", false),
        new("help", true),
    ];

    private static readonly Dictionary<string, CliCommand> ByName = All.ToDictionary(c => c.Name);

    // Whether an option takes a value is the same in every command, so a command line can be split before its command is known.
    private static readonly Dictionary<string, CliOption> OptionsByName = All.SelectMany(c => c.Options).DistinctBy(o => o.Name).ToDictionary(o => o.Name);

    public static CliCommand? Find(string name) => ByName.GetValueOrDefault(name);

    /// <summary>The option of that name in any command, or null.</summary>
    public static CliOption? FindOption(string name) => OptionsByName.GetValueOrDefault(name);

    /// <summary>The commands that are words, for a hint.</summary>
    public static IEnumerable<string> Names => All.Select(c => c.Name).Where(n => !n.StartsWith('-'));

    /// <summary>The old and new chain names of <c>--renamed</c> (none when not given), or false with the usage error.</summary>
    public static bool TryRenamed(string? text, out IReadOnlyList<(string Old, string New)> renamed, out string? error)
    {
        var pairs = (text is null ? [] : text.Split(',', StringSplitOptions.TrimEntries)).Select(p => p.Split('=', StringSplitOptions.TrimEntries)).ToList();
        renamed = [];
        if (pairs.Exists(p => p.Length != 2 || p[0].Length == 0 || p[1].Length == 0)) error = Renamed.Needs;
        else if (pairs.Select(p => p[0]).Distinct().Count() < pairs.Count || pairs.Select(p => p[1]).Distinct().Count() < pairs.Count)
            error = "--renamed names a chain twice.";
        else
        {
            renamed = pairs.Select(p => (p[0], p[1])).ToList();
            error = null;
        }
        return error is null;
    }

    /// <summary>The <c>--pass</c> value (0 when not given), or false with the usage error.</summary>
    public static bool TryPass(IReadOnlyDictionary<string, string> values, out int pass, out string? error)
    {
        pass = 0;
        error = null;
        if (!values.TryGetValue("--pass", out var text) || int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out pass)) return true;
        error = "--pass must be a whole number, 0 or more (the number of loop wraps so far).";
        return false;
    }
}
