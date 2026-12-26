using AnimationEditor.App.Services;
using AnimationEditor.Core.Tokens;
using AnimationEditor.Editing;
using AnimationEditor.Views.Services;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Cli;

/// <summary>
/// The aecli commands. <see cref="RunAsync"/> returns the process exit code: 0 success, 1 the command ran and
/// found problems or failed (check errors, a failed edit, an unreadable file), 2 the command line or ops file is
/// malformed. Results go to <c>stdout</c> (text, or one JSON document with <c>--json</c>); an unreadable file goes to
/// <c>stderr</c> in text mode. Does no process-wide setup: that happens once in <c>Program.Main</c>.
/// </summary>
public static class CliApp
{
    private const string Usage = """
        usage: aecli <command> [options]
          describe <file> [--chain|--sequence|--track <glob>] [--summary] [--pixels] [--json]  chains, frames and shapes of an .achx/.achj; sequences, tracks and blocks of a .seqj; tokens of a .tokens.json and the animation files bound to it. What several frames share is one line (Walk/0-3/rect/Body)
              --pixels adds where each frame's visible pixels are drawn (offset units, Y up), with offset, scale and flips applied; with --summary, the largest visible size per chain and of all, to choose one box size
          diff <old> <new> [--chain <name|glob>] [--renamed <old name>=<new name>,...] [--json]  which fields and how many drawn pixels differ between two .achx/.achj files, or what differs between two .seqj or two .tokens.json; exit 0 either way
              two folders: every animation, sequence and token file in them, with added and removed ones and what is in a new or removed sequence or token file; exit 1 when one could not be compared
              --renamed Walk=Run  the chain Walk of <old> is Run in <new>; without it Walk counts as removed and Run as added
          check <file> [--json]                  validate an animation, sequence or token file; exit 1 on errors
          new <file> [--json]                    create an empty .achx/.achj/.seqj/.tokens.json
          refresh-tokens <file|folder> [--json]  write the current design token values into an .achx/.achj, or into every one of a folder; check says which are out of date
          convert <file> --to achj|achx [--json] write the other format next to it; never overwrites, keeps the source, warns about everything the other format does not keep
          convert <file|folder> --to achj --project <folder> [--recycle] [--json]  also point the project's sequences at the .achj; a folder converts every .achx in it
              --recycle  then move the .achx files to the Recycle Bin; without it they stay
          copy <file.seqj> --to <folder|new.seqj> [--json]  copy a sequence file and rewrite its source paths for the new folder; never overwrites
          move <file.seqj> --to <folder|new.seqj> [--json]  the same, and delete the original
          edit <file> --ops <ops.json> [--json]  apply an ordered operations file; writes nothing unless all succeed
          edit <file> --op "<op> <address> key=value ..." [--op ...] [--json]   same, inline (see --schema); --ops - reads the file from stdin
              --out <new file or folder>  write the result there and leave the original as it is; never overwrites, rewrites relative paths for the new folder
              --project <folder>  after a chain is renamed or deleted, look for the sequences it breaks in the whole project, not only beside the file; for a .tokens.json, update the animation files of the whole project
          render <file> --out <dir|picture.png> [options]    write PNGs of a sequence (--sequence <name> --at 0,2.2 [--pass <n>]) or a chain (--chain <name|glob> --frame 0,2-4|* | --at 0.3)
              --frame is zero-based; default 0, or every frame with --sheet (one image with a tile per frame or time)
              --scale <1-16>  --background transparent|black|white|gray|#RRGGBB  --bounds auto|x,y,w,h  --grid  --shapes  --sheet  [--json]
              --gif | --webp  one animated image of a whole chain, as the editor exports it, or one pass of a sequence; takes --chain or --sequence, --scale, --background
              --before <old file>  one sheet of BEFORE and AFTER pairs: every frame that differs from the old file, or every frame of --chain; --renamed as in diff
          render <folder> --before <old folder> --out <dir|picture.png>  one picture of everything that differs: a heading per file, its changed frames as BEFORE and AFTER pairs, the times of a changed sequence, and what changed in token files; --renamed as in diff
          render <file> <file> [<file> ...] --out <dir> [options]   one image of <first file>_columns.png: a column per file, a row per frame of every chain, or of --chain
              --columns  the same for one file: a column per chain (--chain <glob> for some), a row per frame
              --frame or --at pick the rows
          at <file.seqj> --time 0,4.2 [--sequence <name>] [--track <glob>] [--pass <n>] [--shapes-only] [--json]  per visible track at each time: active chain, frame, sampled offset and color, flips, the frame's events and its shapes (position, size)
          at <file.achx|.achj> --time 0,0.3 [--chain <name>] [--shapes-only] [--json]  the same for one chain (its loop, ping-pong and reverse apply). An event fires when its frame is entered; a time inside the frame lists it but does not mean it fires then
          --schema [<op|glob>,...|achj|seqj|tsx|tokens] [--json]   the edit operations and their fields: all, some, or those of one file type; "polygon" finds the ops with polygon in their name; "syntax" explains selectors and values; also written: aecli schema
          --version                              build version, source commit and build time (UTC)
          help <command|op>                      the same as aecli <command> --help
        exit codes: 0 ok, 1 problems found or edit failed, 2 usage error
        """;

    /// <param name="recycle">Moves a file to the Recycle Bin and returns why it failed, or null; the system's by default.</param>
    public static async Task<int> RunAsync(
        string[] args, TextWriter stdout, TextWriter stderr, TextReader? stdin = null, Func<string, string?>? recycle = null)
    {
        var cli = new Invocation(stdout, stderr, stdin ?? TextReader.Null) { Json = args.Contains("--json") };
        if (args.Length == 0) return cli.Usage("no command given.", showUsage: true);
        if (args[0] is "-h" or "--help") args = ["help", .. args.Skip(1)];
        // Help on a command wins over whatever else is on its line, since a line someone needs help with is often wrong.
        else if (args.Any(a => a is "-h" or "--help") && CliCommands.Find(args[0]) is not null) args = ["help", args[0]];

        var parsed = Arguments.Parse(args);
        if (parsed.Error is not null) return cli.Usage(parsed.Error);
        var command = parsed.Command!;
        cli.Json = parsed.Has("--json");

        if (command.Name == "help") return cli.Help(parsed.File);
        if (command.Name is "--schema" or "schema") return cli.Schema(parsed.File);
        if (command.Name == "--version")
        {
            stdout.WriteLine(BuildInfo.Describe());
            return 0;
        }

        if (parsed.File is not { Length: > 0 } file) return cli.Usage($"{command.Name} needs a file.");
        if (command.Name == "diff" && parsed.Others is not [{ Length: > 0 }]) return cli.Usage($"{command.Name} needs two files or two folders: the old one, then the new one.");
        if (command.WrongKind(file, parsed.Values.Keys) is { } wrongKind) return cli.Usage(wrongKind);
        if (parsed.Value("--project") == "") return cli.Usage(CliCommands.FindOption("--project")!.Needs!);
        if (parsed.Value("--project") is { } project && !Directory.Exists(project))
            return cli.Usage($"--project needs an existing folder; there is none at {Path.GetFullPath(project)}.");

        switch (command.Name)
        {
            case "describe": return cli.Describe(file, parsed.Values);
            case "diff": return cli.Diff(file, parsed.Others[0], parsed.Value("--chain"), parsed.Value("--renamed"));
            case "check": return cli.Check(file);
            case "new": return cli.New(file);
            case "refresh-tokens": return await cli.RefreshTokensAsync(file);
            case "edit":
                var opsFile = parsed.Value("--ops");
                if (opsFile is null && parsed.InlineOps.Count == 0) return cli.Usage("edit needs --ops <ops.json|-> or --op \"<op> <address> key=value ...\".");
                if (opsFile is not null && parsed.InlineOps.Count > 0) return cli.Usage("edit takes --ops or --op, not both.");
                if (parsed.Has("--project") && Path.GetExtension(file).Equals(".tsx", StringComparison.OrdinalIgnoreCase))
                    return cli.Usage("--project finds the sequences that play a file, and none can play a .tsx, so leave it out.");
                if (parsed.Has("--out") && TokenFileFinder.IsTokenFile(file))
                    return cli.Usage("--out is not for a token file: the animation files stay bound to the original, so the new numbers would reach none of them. Leave out --out, or copy the file and bind fields to the copy with bind-token.");
                if (parsed.Value("--out") == "") return cli.Usage("--out needs a new file or a folder.");
                if (parsed.Has("--out") && parsed.Has("--project"))
                    return cli.Usage("--project finds the sequences an edit breaks; with --out the original keeps its chains and breaks none, so leave out --project.");
                return await cli.EditAsync(file, opsFile, parsed.InlineOps, parsed.Value("--project"), parsed.Value("--out"));
            case "convert":
                if (parsed.Value("--to") is not ("achj" or "achx")) return cli.Usage("convert needs --to achj or --to achx.");
                if (parsed.Value("--to") == "achx" && (parsed.Has("--project") || parsed.Has("--recycle") || Directory.Exists(file)))
                    return cli.Usage("a folder, --project and --recycle work with --to achj only; give one .achj file and --to achx.");
                if (parsed.Has("--recycle") && !parsed.Has("--project"))
                    return cli.Usage("--recycle needs --project <folder>, so the sequences that play the file are updated before it goes.");
                if (Directory.Exists(file) && !parsed.Has("--project"))
                    return cli.Usage("converting a folder needs --project <folder>, the project's folder, to update the sequences that play the files.");
                return parsed.Value("--project") is { } root
                    ? cli.ConvertProject(file, root, parsed.Has("--recycle") ? recycle ?? RecycleUnattended : null)
                    : cli.Convert(file, parsed.Value("--to")!);
            case "copy" or "move":
                return parsed.Value("--to") is { Length: > 0 } to ? cli.CopySequenceFile(file, to, move: command.Name == "move") : cli.Usage($"{command.Name} needs --to <folder or new .seqj>.");
            case "render": return cli.Render([file, .. parsed.Others], parsed.Values);
            case "at": return cli.At(file, parsed.Values);
            default: throw new InvalidOperationException($"'{command.Name}' is in CliCommands but has no handler.");
        }
    }

    // The system answers a file in use with a dialog, which nobody is there to close.
    private static string? RecycleUnattended(string path)
    {
        try
        {
            using var free = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.None);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ex.Message;
        }
        return RecycleBin.Delete(path);
    }

    // Values holds every option given except --op, which repeats (InlineOps); a flag's value is "".
    private sealed record Arguments(CliCommand? Command, string? File, IReadOnlyDictionary<string, string> Values, IReadOnlyList<string> InlineOps, string? Error)
    {
        /// <summary>The files after the first, of a command that takes several.</summary>
        public IReadOnlyList<string> Others { get; private init; } = [];

        public bool Has(string option) => Values.ContainsKey(option);

        public string? Value(string option) => Values.GetValueOrDefault(option);

        public static Arguments Parse(string[] args)
        {
            string? name = null, file = null;
            var others = new List<string>();
            var values = new Dictionary<string, string>();
            var inline = new List<string>();
            // Every option in order, and beside each the value it took. Two string lists because a struct list costs startup (JIT).
            var given = new List<string>();
            var taken = new List<string>();
            for (int i = 0; i < args.Length; i++)
            {
                var a = args[i];
                if (!a.StartsWith("--", StringComparison.Ordinal) || (name is null && CliCommands.Find(a) is not null))
                {
                    if (name is null) name = a;
                    else if (file is null && CliCommands.Find(name) is not { TakesArgument: false }) file = a;
                    else if (file is not null && CliCommands.Find(name) is { } several && others.Count + 1 < several.MaxFiles) others.Add(a);
                    else return Bad(Refused() ?? $"unexpected argument '{a}'.");
                    continue;
                }

                string? joined = null;
                if (a.IndexOf('=') is var equals and > 0) (a, joined) = (a[..equals], a[(equals + 1)..]);
                if (name is null && joined is not null && CliCommands.Find(a) is not null) return Bad($"{a} takes no equals sign; write {a} {joined}.");
                var option = CliCommands.FindOption(a);
                bool needsValue = option?.Needs is not null, missing = needsValue && (joined is null ? i + 1 >= args.Length : joined.Length == 0);
                string value = !needsValue || missing ? "" : joined ?? args[++i];
                given.Add(a);
                taken.Add(joined is null ? value : ""); // a joined value cannot be the next option
                if (option is null) return Bad(Refused() ?? $"unknown option '{a}'.");
                if (missing) return Bad(Refused() ?? option.Needs!);
                if (joined is not null && !needsValue) return Bad(Refused() ?? $"{a} takes no value; write {a} on its own.");
                if (a == "--op") inline.Add(value);
                else values[a] = value;
            }

            if (name is null) return Bad("no command given.");
            if (Refused() is { } refused) return Bad(refused);
            return new Arguments(CliCommands.Find(name), file, values, inline, null) { Others = others };

            // The first error the command itself explains: there is no such command, an option it does not take, one of its
            // options taken as the value of another, or an option given twice.
            string? Refused()
            {
                if (name is null) return null;
                if (CliCommands.Find(name) is not { } command) return $"unknown command '{name}'.{NameHints.For(name, CliCommands.Names, "commands")}";
                if (given.FirstOrDefault(g => command.Find(g) is null) is { } extra) return command.Refusal(extra);
                if (taken.FindIndex(t => command.Find(t) is not null) is var i and >= 0)
                    return $"{command.Find(given[i])!.Needs} {taken[i]} is an option, not its value.";
                return given.FirstOrDefault(g => g != "--op" && given.IndexOf(g) != given.LastIndexOf(g)) is { } twice ? $"{twice} is given twice." : null;
            }

            static Arguments Bad(string error) => new(null, null, new Dictionary<string, string>(), [], error);
        }
    }

    private sealed class Invocation(TextWriter stdout, TextWriter stderr, TextReader stdin)
    {
        public bool Json { get; set; }

        public int Usage(string message, bool showUsage = false)
        {
            if (Json)
            {
                stdout.WriteLine(EditJson.Render(w => EditJson.WriteResult(
                    w, new EditResult([], [message], [], [EditErrorCode.UsageError]))));
                return 2;
            }

            stderr.WriteLine($"aecli: {message}");
            stderr.WriteLine(showUsage ? CliApp.Usage : "Run 'aecli help' for usage.");
            return 2;
        }

        public int Schema(string? topicText)
        {
            string? error = null;
            // Before the ops, since a word can be part of an op's name too (at, copy).
            if (topicText is not null && CliCommands.Find(topicText) is not null) return Usage($"'{topicText}' is a command, not an op; run 'aecli {topicText} --help'.");
            var topic = topicText is null ? SchemaTopic.Everything : SchemaTopic.TryParse(topicText, out error);
            if (topic is null)
                return Usage(error!);
            stdout.WriteLine(Json ? EditJson.Render(w => EditJson.WriteSchema(w, topic)) : EditJson.SchemaText(topic));
            return 0;
        }

        public int Help(string? topic)
        {
            if (topic is null)
            {
                stdout.WriteLine(CliApp.Usage);
                return 0;
            }
            if (CliCommands.Find(topic) is not { } command) return Schema(topic);

            // The command's lines in the usage: each one that starts with its name, and the deeper-indented ones that continue it.
            string listed = command.Name == "schema" ? "--schema" : command.Name;
            bool inCommand = false;
            foreach (var line in CliApp.Usage.ReplaceLineEndings("\n").Split('\n'))
            {
                if (!line.StartsWith("      ", StringComparison.Ordinal)) inCommand = line.StartsWith($"  {listed} ", StringComparison.Ordinal);
                if (inCommand) stdout.WriteLine(line);
            }
            if (command.Name == "render") stdout.WriteLine(EditJson.RenderHelp);
            if (command.Name == "at") stdout.WriteLine(EditJson.AtHelp);
            if (command.Name == "edit") stdout.WriteLine(EditJson.EditHelp);
            return 0;
        }

        public int Describe(string file, IReadOnlyDictionary<string, string> values)
        {
            string? chain = values.GetValueOrDefault("--chain"), sequence = values.GetValueOrDefault("--sequence"), track = values.GetValueOrDefault("--track");
            bool summary = values.ContainsKey("--summary");

            if (SequenceFileReader.IsSequenceFile(file))
            {
                var seq = SequenceFileReader.Read(file);
                if (seq.Document is null) return Failed(seq.Error!);

                IReadOnlyCollection<string>? sequences = null;
                if (sequence is not null)
                {
                    var expanded = SequenceSelectors.ExpandSequences(seq.Document, sequence);
                    if (!expanded.Ok)
                        return Failed(expanded.Error! + (expanded.Code == EditErrorCode.NoMatch ? NameHints.For(sequence, seq.Document.Sequences.Select(s => s.Name), "sequences") : ""));
                    sequences = expanded.Targets!.ToList();
                }
                var filter = new SequenceDescriber.Filter(sequences, track, summary);
                if (SequenceDescriber.CheckTrackFilter(seq.Document, filter) is { } trackError) return Failed(trackError);

                var stale = StaleTokens(file);
                stdout.Write(Json
                    ? EditJson.Render(w => SequenceDescriber.WriteJson(w, seq.Document, file, filter, stale)) + Environment.NewLine
                    : SequenceDescriber.ToText(seq.Document, file, filter));
                return 0;
            }
            if (TokenFileFinder.IsTokenFile(file))
            {
                if (values.Keys.FirstOrDefault(option => option != "--json") is { } unfit) return Usage($"{unfit} is not for a .tokens.json, which is always shown whole; leave it out.");
                if (TokenFileReport.Read(file, out var tokenError, out var tokenCode) is not { } tokens) return Failed(tokenError!, tokenCode);
                if (!Json)
                    foreach (var issue in tokens.Check.Issues) stdout.WriteLine($"{(issue.Severity == CheckSeverity.Error ? "error" : "warning")}: {issue.Message}");
                stdout.Write(Json ? EditJson.Render(tokens.WriteJson) + Environment.NewLine : tokens.ToText());
                return 0;
            }

            var read = AnimationFileReader.Read(file);
            if (read.Document is null) return Failed(read.Error!, read.Code);

            IReadOnlyCollection<string>? only = null;
            if (chain is not null)
            {
                var expanded = EditSelectors.ExpandChains(read.Document, chain);
                if (!expanded.Ok)
                    return Failed(expanded.Error! + (expanded.Code == EditErrorCode.NoMatch ? NameHints.For(chain, read.Document.AnimationChains.Select(c => c.Name), "chains") : ""));
                only = expanded.Targets!.ToList();
            }

            IReadOnlyDictionary<AnimationFrameSave, DrawnPixels>? pixels = null;
            if (values.ContainsKey("--pixels"))
            {
                using var reader = new SkiaTexturePixels();
                pixels = DrawnPixels.Read(read.Document, file, reader);
            }

            var warnings = StaleTokens(file);
            stdout.Write(Json
                ? EditJson.Render(w => AnimationDescriber.WriteJson(w, read.Document, file, read.OwnerTiles, only, summary, pixels, warnings)) + Environment.NewLine
                : AnimationDescriber.ToText(read.Document, file, read.OwnerTiles, only, summary, pixels));
            return 0;
        }

        /// <summary>What is wrong with the file's token values, printed above a text report.</summary>
        private IReadOnlyList<string> StaleTokens(string file)
        {
            var warnings = TokenCheck.Warnings(file);
            if (!Json)
                foreach (var warning in warnings) stdout.WriteLine($"warning: {warning}");
            return warnings;
        }

        public int Diff(string before, string after, string? chain, string? renamedText)
        {
            static string KindOf(string path) => Directory.Exists(path) ? "folder" : SequenceFileReader.IsSequenceFile(path) ? ".seqj" : ItemComparison.IsTokenFile(path) ? ".tokens.json" : "";
            var (kind, other) = (KindOf(before), KindOf(after));
            // A name without an extension was meant as a folder.
            foreach (var path in new[] { before, after })
                if (!Path.Exists(path) && (kind == "folder" || other == "folder" || !Path.HasExtension(path))) return Failed($"Folder not found: {path}", EditErrorCode.NotFound);
            if (kind != other && (kind == "folder" || other == "folder"))
                return Usage($"{(kind == "folder" ? before : after)} is a folder and {(kind == "folder" ? after : before)} is not; give two files or two folders.");
            if (kind != other) return Usage($"a {(kind.Length > 0 ? kind : other)} can only be compared with another {(kind.Length > 0 ? kind : other)}.");
            if (chain is not null && kind.Length > 0) return Usage($"--chain is for two .achx/.achj files; leave it out for {(kind == "folder" ? "folders" : kind + " files")}.");
            if (renamedText is not null && kind is not ("" or "folder")) return Usage($"{CliCommands.FindOption("--renamed")!.WrongKind}");
            if (!CliCommands.TryRenamed(renamedText, out var renamed, out var renamedError)) return Usage(renamedError!);

            string? error = null;
            IComparison? comparison = kind switch
            {
                "folder" => FolderComparison.Load(before, after, renamed, out error),
                ".seqj" => ItemComparison.LoadSequences(before, after, out error),
                ".tokens.json" => ItemComparison.LoadTokens(before, after, out error),
                _ => FileComparison.LoadRenamed(before, after, chain, "diff", renamed, out error),
            };
            if (comparison is null) return Failed(error!, RenderPlanner.CodeOf(error!));
            if (Json) stdout.WriteLine(EditJson.Render(comparison.WriteJson));
            else comparison.WriteText(stdout);
            return comparison is FolderComparison { Failed: true } ? 1 : 0;
        }

        public int Check(string file)
        {
            CheckReport report;
            if (SequenceFileReader.IsSequenceFile(file))
            {
                var seq = SequenceFileReader.Read(file);
                if (seq.Document is null) return Failed(seq.Error!);
                report = SequenceCheck.Run(seq.Document, file);
            }
            else if (TokenFileFinder.IsTokenFile(file))
            {
                if (TokenFileReport.Read(file, out var tokenError, out var tokenCode) is not { } tokens) return Failed(tokenError!, tokenCode);
                report = tokens.Check;
            }
            else
            {
                var read = AnimationFileReader.Read(file);
                if (read.Document is null) return Failed(read.Error!, read.Code);
                report = CheckReport.Run(read.Document, file);
                if (read.Issues is { Count: > 0 })
                    report = new CheckReport([.. report.Issues, .. read.Issues]);
            }
            if (Json)
            {
                stdout.WriteLine(EditJson.Render(w => EditJson.WriteCheck(w, report)));
            }
            else
            {
                foreach (var issue in report.Issues)
                    stdout.WriteLine($"{(issue.Severity == CheckSeverity.Error ? "error" : "warning")}[{issue.Code}]: {issue.Message}");
                stdout.WriteLine(report.Ok
                    ? $"ok: {Path.GetFileName(file)} has no errors ({report.Warnings.Count()} warning(s))."
                    : $"{report.Errors.Count()} error(s), {report.Warnings.Count()} warning(s) in {Path.GetFileName(file)}.");
            }
            return report.Ok ? 0 : 1;
        }

        public int New(string file)
        {
            var result = SequenceFileReader.IsSequenceFile(file) ? NewFileEdit.CreateSequenceFile(file)
                : TokenFileFinder.IsTokenFile(file) ? NewFileEdit.CreateTokenFile(file)
                : NewFileEdit.CreateAnimationFile(file);
            return Report(result, null, $"Created {file}" + (result.Sequence is null ? "" : $" with sequence '{result.Sequence}'"));
        }

        public async Task<int> RefreshTokensAsync(string path)
        {
            var result = await TokenRefresh.RunAsync(path);
            return Report(result, null, result.ChangedItems.Count > 0 ? $"Updated {result.ChangedItems.Count} file(s)."
                : result.Warnings.Count > 0 ? "Nothing was updated; see the warnings."
                : "No changes; no stored number differs from its token.");
        }

        public int Render(IReadOnlyList<string> files, IReadOnlyDictionary<string, string> values)
        {
            var outcome = RenderCommand.Run(files, values);
            if (outcome.UsageError is not null) return Usage(outcome.UsageError);
            if (outcome.Success) outcome = outcome with { Warnings = [.. outcome.Warnings, .. files.SelectMany(TokenCheck.Warnings)] };
            if (Json)
            {
                stdout.WriteLine(EditJson.Render(w =>
                {
                    w.WriteStartObject();
                    w.WriteBoolean("success", outcome.Success);
                    w.WriteStartArray("files");
                    foreach (var f in outcome.Files) w.WriteStringValue(f);
                    w.WriteEndArray();
                    w.WriteStartArray("errors");
                    foreach (var (code, message) in outcome.Errors)
                    {
                        w.WriteStartObject();
                        w.WriteString("code", code);
                        w.WriteString("message", message);
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                    w.WriteStartArray("warnings");
                    foreach (var warning in outcome.Warnings) w.WriteStringValue(warning);
                    w.WriteEndArray();
                    w.WriteEndObject();
                }));
            }
            else
            {
                foreach (var f in outcome.Files) stdout.WriteLine(f); // stdout holds only paths, so a script can read it
                foreach (var warning in outcome.Warnings) stderr.WriteLine($"aecli: {warning}");
                foreach (var (_, message) in outcome.Errors) stderr.WriteLine($"aecli: {message}");
            }
            return outcome.Success ? 0 : 1;
        }

        public int At(string file, IReadOnlyDictionary<string, string> values)
        {
            bool isSequence = SequenceFileReader.IsSequenceFile(file);
            if (!isSequence && Path.GetExtension(file).ToLowerInvariant() is not (".achx" or ".achj"))
                return Usage("at needs a .seqj, .achx or .achj file.");
            if (!values.TryGetValue("--time", out var timeText)) return Usage("at needs --time <seconds>[,<seconds>...].");
            var times = new List<double>();
            foreach (var part in timeText.Split(',', StringSplitOptions.TrimEntries))
            {
                if (!double.TryParse(part, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var t) || t < 0 || !double.IsFinite(t))
                    return Usage("--time must be a comma list of times in seconds, 0 or more (0,2.15,4.2).");
                times.Add(t);
            }
            values.TryGetValue("--sequence", out var sequence);
            values.TryGetValue("--track", out var track);
            values.TryGetValue("--chain", out var chain);
            bool shapesOnly = values.ContainsKey("--shapes-only");
            if (!CliCommands.TryPass(values, out int pass, out var error)) return Usage(error!);

            bool usage;
            var report = isSequence
                ? AtReport.BuildSequence(file, sequence, times, pass, track, shapesOnly, out error, out usage)
                : AtReport.BuildChain(file, chain, times, shapesOnly, out error, out usage);
            if (report is null) return usage ? Usage(error!) : Failed(error!, RenderPlanner.CodeOf(error!));
            var warnings = StaleTokens(file);
            stdout.Write(Json ? EditJson.Render(w => AtReport.WriteJson(w, report, warnings)) + Environment.NewLine : AtReport.ToText(report));
            return 0;
        }

        public int Convert(string file, string to)
        {
            var result = FileConvertEdit.Convert(file, to);
            return Report(result, null, $"Created {result.ChangedItems.FirstOrDefault()}");
        }

        public int CopySequenceFile(string file, string to, bool move)
        {
            var result = SequenceFileEdit.CopyTo(file, to, move);
            return Report(result, null, result.Success ? $"{(move ? "Moved" : "Copied")} {Path.GetFileName(file)} to {result.ChangedItems[0]}." : null);
        }

        public int ConvertProject(string path, string project, Func<string, string?>? recycle)
        {
            var result = ProjectConvertEdit.ToAchj(path, project, recycle);
            int converted = result.ChangedItems.Count(item => item.EndsWith(".achj", StringComparison.OrdinalIgnoreCase));
            return Report(result, null, converted == 0
                ? "No changes; nothing was converted."
                : $"Converted {converted} file(s) to .achj and updated {result.ChangedItems.Count - converted} sequence file(s).");
        }

        public async Task<int> EditAsync(string file, string? opsFile, IReadOnlyList<string> inlineOps, string? project, string? outTo)
        {
            bool sequence = SequenceFileReader.IsSequenceFile(file);
            bool tokenFile = TokenFileFinder.IsTokenFile(file);
            var specs = sequence ? SequenceOps.Specs : tokenFile ? TokenFileOps.Specs : EditOps.Specs;

            OpsParse parsed;
            if (inlineOps.Count > 0)
                parsed = InlineOps.Parse(inlineOps, specs);
            else
            {
                string text;
                try { text = opsFile == "-" ? stdin.ReadToEnd() : File.ReadAllText(opsFile!); }
                catch (Exception ex) { return Usage($"cannot read the ops {(opsFile == "-" ? "from stdin" : $"file {opsFile}")}: {ex.Message}"); }
                parsed = EditOps.Parse(text, specs);
            }
            if (parsed.Ops is null) return Usage(parsed.Error!);

            if (tokenFile)
            {
                var tokens = await TokenFileOps.ApplyAsync(file, parsed.Ops, project);
                return Report(tokens.Result, tokens.ErrorOps, tokens.Result.ChangedItems.Count > 0 ? $"Applied {parsed.Ops.Count} op(s) to {Path.GetFileName(file)}."
                    : tokens.Result.Warnings.Count > 0 ? "Nothing was changed; see the warnings."
                    : $"No changes; {Path.GetFileName(file)} and the files bound to it are left as they were.");
            }

            string? outPath = null;
            if (outTo is not null && File.Exists(file))
            {
                (outPath, var refused) = NewFileSave.Resolve(file, outTo, "--out");
                if (refused is not null) return Report(refused, null, null);
            }

            if (sequence)
                return EditSequence(file, parsed.Ops, outPath);

            var open = await EditSession.OpenAsync(file, parsed.Ops.Any(op => op.Spec.Name == EditOps.ConvertUv), outPath);
            if (open.Session is null) return Report(open.Result, null, null);

            using var pixels = new SkiaTexturePixels();
            var run = await EditOps.ApplyAsync(open.Session, parsed.Ops, pixels, project);
            return Report(run.Result, run.ErrorOps, Applied(file, outPath, parsed.Ops.Count, run.Result));
        }

        private static string Applied(string file, string? outPath, int ops, EditResult result)
        {
            string name = Path.GetFileName(file);
            bool same = result.ChangedItems.Count == 0;
            if (outPath is not null) return $"{(same ? "No changes; saved a copy" : $"Applied {ops} op(s) and saved")} to {outPath}. {name} left as it was.";
            return same ? $"No changes; {name} left as it was." : $"Applied {ops} op(s) and saved {name}.";
        }

        private int EditSequence(string file, IReadOnlyList<EditOp> ops, string? outPath)
        {
            var open = SequenceSession.Open(file, outPath);
            if (open.Session is null) return Report(open.Result, null, null);

            var run = SequenceOps.Apply(open.Session, ops);
            var warnings = open.Result.Warnings.Concat(run.Result.Warnings).ToList();
            var result = run.Result with { Warnings = warnings };
            return Report(result, run.ErrorOps, Applied(file, outPath, ops.Count, result));
        }

        private int Report(EditResult result, IReadOnlyList<int?>? errorOps, string? successText)
        {
            if (Json)
            {
                stdout.WriteLine(EditJson.Render(w => EditJson.WriteResult(w, result, errorOps)));
            }
            else
            {
                foreach (var error in result.Errors) stdout.WriteLine($"error: {error}");
                foreach (var warning in result.Warnings) stdout.WriteLine($"warning: {warning}");
                foreach (var note in result.Notes) stdout.WriteLine($"note: {note}");
                if (result.Success && successText is not null) stdout.WriteLine(successText);
            }
            return result.Success ? 0 : 1;
        }

        private int Failed(string message, EditErrorCode code = EditErrorCode.Unspecified)
        {
            if (Json)
                stdout.WriteLine(EditJson.Render(w => EditJson.WriteResult(w, new EditResult([], [message], [], [code]))));
            else
                stderr.WriteLine($"aecli: {message}");
            return 1;
        }
    }
}
