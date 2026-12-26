using System.Globalization;
using System.Text.Json;

namespace AnimationEditor.Editing;

/// <summary>Compact JSON renderings of results, shared by every command that has a <c>--json</c> mode.</summary>
public static class EditJson
{
    /// <summary>Renders what <paramref name="write"/> writes as one compact JSON document.</summary>
    public static string Render(Action<Utf8JsonWriter> write)
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream))
            write(w);
        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>Writes a number a file holds or that is made from one; a JSON number cannot be NaN or infinite, so those are strings ("NaN", "Infinity", "-Infinity").</summary>
    internal static void WriteReal(this Utf8JsonWriter w, string name, float value)
    {
        w.WritePropertyName(name);
        w.WriteRealValue(value);
    }

    /// <inheritdoc cref="WriteReal(Utf8JsonWriter, string, float)"/>
    internal static void WriteReal(this Utf8JsonWriter w, string name, double value)
    {
        w.WritePropertyName(name);
        if (double.IsFinite(value)) w.WriteNumberValue(value);
        else w.WriteStringValue(value.ToString(CultureInfo.InvariantCulture));
    }

    /// <inheritdoc cref="WriteReal(Utf8JsonWriter, string, float)"/>
    internal static void WriteRealValue(this Utf8JsonWriter w, float value)
    {
        if (float.IsFinite(value)) w.WriteNumberValue(value);
        else w.WriteStringValue(value.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// <c>{"success","changed":[],"sequence"?,"errors":[{"op"?,"code","message"}],"warnings":[],"notes"?:[]}</c>. <paramref name="errorOps"/>
    /// is parallel to the errors and may be null.
    /// </summary>
    public static void WriteResult(Utf8JsonWriter w, EditResult result, IReadOnlyList<int?>? errorOps = null)
    {
        w.WriteStartObject();
        w.WriteBoolean("success", result.Success);
        w.WriteStartArray("changed");
        foreach (var c in result.ChangedItems) w.WriteStringValue(c);
        w.WriteEndArray();
        if (result.Sequence is not null) w.WriteString("sequence", result.Sequence);
        w.WriteStartArray("errors");
        for (int i = 0; i < result.Errors.Count; i++)
        {
            w.WriteStartObject();
            if (errorOps is not null && i < errorOps.Count && errorOps[i] is int op) w.WriteNumber("op", op);
            w.WriteString("code", result.CodeAt(i).ToString());
            w.WriteString("message", result.Errors[i]);
            w.WriteEndObject();
        }
        w.WriteEndArray();
        w.WriteStartArray("warnings");
        foreach (var warning in result.Warnings) w.WriteStringValue(warning);
        w.WriteEndArray();
        if (result.Notes.Count > 0)
        {
            w.WriteStartArray("notes");
            foreach (var note in result.Notes) w.WriteStringValue(note);
            w.WriteEndArray();
        }
        w.WriteEndObject();
    }

    /// <summary>A <c>warnings</c> array in the open object, when there are any.</summary>
    internal static void WriteWarnings(this Utf8JsonWriter w, IReadOnlyList<string>? warnings)
    {
        if (warnings is not { Count: > 0 }) return;
        w.WriteStartArray("warnings");
        foreach (var warning in warnings) w.WriteStringValue(warning);
        w.WriteEndArray();
    }

    public static void WriteCheck(Utf8JsonWriter w, CheckReport report)
    {
        w.WriteStartObject();
        w.WriteBoolean("ok", report.Ok);
        w.WriteStartArray("issues");
        foreach (var issue in report.Issues)
        {
            w.WriteStartObject();
            w.WriteString("severity", issue.Severity == CheckSeverity.Error ? "error" : "warning");
            w.WriteString("code", issue.Code);
            w.WriteString("message", issue.Message);
            w.WriteEndObject();
        }
        w.WriteEndArray();
        w.WriteEndObject();
    }

    public static void WriteSchema(Utf8JsonWriter w) => WriteSchema(w, SchemaTopic.Everything);

    /// <summary>The schema, or only what <paramref name="topic"/> covers: a list of ops holds just those ops, and the syntax is a topic of its own.</summary>
    public static void WriteSchema(Utf8JsonWriter w, SchemaTopic topic)
    {
        if (topic.Kind != SchemaKind.Everything)
        {
            w.WriteStartObject();
            if (topic.Note is not null) w.WriteString("note", topic.Note);
            if (topic.Kind == SchemaKind.Syntax)
            {
                w.WriteString("inline", InlineOps.Syntax);
                w.WriteString("relative", EditOps.RelativeSyntax);
                w.WriteString("selectors", EditOps.SelectorSyntax);
                w.WriteString("sequenceSelectors", SequenceOps.AddressSyntax);
                w.WriteString("tokenFiles", TokenFileOps.Syntax);
                w.WriteEndObject();
                return;
            }
            w.WriteString("syntax", SchemaTopic.SyntaxPointer);
            if (topic.Kind == SchemaKind.Tsx) w.WriteString("tsx", EditOps.TsxNote);
            WriteSpecs(w, "ops", topic.Ops);
            WriteSpecs(w, "sequenceOps", topic.SequenceOps);
            if (topic.TokenFileOps.Count > 0) w.WriteString("tokenFiles", TokenFileOps.Syntax);
            WriteSpecs(w, "tokenFileOps", topic.TokenFileOps);
            w.WriteEndObject();
            return;
        }
        w.WriteStartObject();
        w.WriteString("format", "{\"ops\":[{\"op\":\"<name>\", ...fields}, ...]}");
        w.WriteString("inline", InlineOps.Syntax);
        w.WriteString("relative", EditOps.RelativeSyntax);
        w.WriteString("selectors", EditOps.SelectorSyntax);
        w.WriteString("tsx", EditOps.TsxNote);
        w.WriteStartArray("errorCodes");
        foreach (var code in Enum.GetNames<EditErrorCode>()) w.WriteStringValue(code);
        w.WriteEndArray();
        WriteSpecs(w, "ops", topic.Ops);
        w.WriteString("render", RenderHelp);
        w.WriteString("at", AtHelp);
        w.WriteString("sequenceSelectors", SequenceOps.AddressSyntax);
        WriteSpecs(w, "sequenceOps", topic.SequenceOps);
        w.WriteString("tokenFiles", TokenFileOps.Syntax);
        WriteSpecs(w, "tokenFileOps", topic.TokenFileOps);
        w.WriteEndObject();
    }

    private static void WriteSpecs(Utf8JsonWriter w, string name, IReadOnlyList<OpSpec> specs)
    {
        w.WriteStartArray(name);
        foreach (var spec in specs) WriteSpec(w, spec);
        w.WriteEndArray();
    }

    private static void WriteSpec(Utf8JsonWriter w, OpSpec spec)
    {
        w.WriteStartObject();
        w.WriteString("op", spec.Name);
        w.WriteString("description", spec.Description);
        w.WriteString("inline", InlineOps.Form(spec));
        w.WriteStartArray("fields");
        foreach (var f in spec.Fields)
        {
            w.WriteStartObject();
            w.WriteString("name", f.Name);
            w.WriteString("type", f.Type);
            if (f.Relative) w.WriteBoolean("relative", true);
            w.WriteBoolean("required", f.Required);
            w.WriteString("description", f.Description);
            if (f.Values is not null)
            {
                w.WriteStartArray("values");
                foreach (var v in f.Values) w.WriteStringValue(v);
                w.WriteEndArray();
            }
            w.WriteEndObject();
        }
        w.WriteEndArray();
        w.WriteEndObject();
    }

    /// <summary>The <c>render</c> command is not an op, so the schema describes it in prose.</summary>
    public const string RenderHelp =
        "render <file> --out <dir>: writes PNGs, no editor window (--out review.png names a single picture; a picture that was there is replaced, with a warning). .seqj: --sequence <name> --at 0,2.2,4.2 (seconds); one PNG per time, named <sequence>_<time>.png; --pass <n> renders after n loop wraps (continuous tracks carry their phase), named ..._pass<n>.png. " +
        ".achx/.achj: --chain <name or glob> (Idle* draws every match on one canvas size) with --frame (named <chain>_frame<N>.png) or --at (named <chain>_<time>.png). " +
        "--frame takes zero-based indexes as a frame address does: a number, a list, a range or all of them (0 | 0,2 | 1-3 | *); default 0, or every frame with --sheet. --sequence/--chain may be left out when the file has only one. " +
        "Options: --scale <1-16> (default 4), --background transparent|black|white|gray|#RRGGBB (default #8094C0, which shows both dark outlines and light art; --gif and --webp default to transparent), " +
        "--bounds auto|x,y,w,h (auto fits every sprite of every image so frames line up; x,y is the lower-left corner in offset units, Y up), --grid (origin axes and a 16-unit grid), --shapes (draw the shapes, with their names at the right of the art), --sheet (one <name>_sheet.png with every image as a labelled tile; <name> is the file's when several chains are drawn), --before <old file> (one <file>_before_after.png with a BEFORE and an AFTER tile for every frame that differs, or for every frame of --chain; not with --at or --frame; --renamed Walk=Run names a renamed chain; two folders make one picture with a heading for every file that differs). " +
        "Several files, or one file with --columns, make one <first file>_columns.png: a column per file (per chain with --columns), titled, and a row per frame (of --chain, or every chain; --frame or --at pick the rows). Every cell is drawn as in the game, cropped the same, and many rows continue in a block at the right. " +
        "Prints each written path; --json gives {success, files:[...], errors:[{code,message}], warnings}. Exit codes as the other commands; an unknown name carries a Did-you-mean.";

    /// <summary>The <c>at</c> command is not an op either.</summary>
    public const string AtHelp =
        "at <file.seqj> --time 0,2.15,4.2 [--sequence <name>] [--track <glob>] [--pass <n>] [--shapes-only]: what a sequence shows at each time (seconds), without the editor: per visible track (front first) the active chain, frame index, sprite offset and color glided by the keyframe curves (color only when set), the frame's flip flags and events, " +
        "and that frame's shapes with offset and size glided by the keyframe curves (rect scaleX/scaleY, circle radius, polygon points). Tracks hidden at that time are left out; --track keeps tracks whose name matches a name or glob (as describe --track; no match is exit 1 with a Did-you-mean) and --shapes-only drops tracks whose active frame has no shapes; --pass <n> is the moment after n loop wraps, as render --pass. " +
        "at <file.achx|.achj> --time 0,0.3 [--chain <name>] [--shapes-only]: the same for one chain, with its loop, ping-pong and reverse as render --at plays them. " +
        "An event fires when its frame is entered; a time inside the frame lists it but does not mean it fires at that instant. " +
        "--json gives {success, warnings (when a stored number differs from its design token), sequence | chain, pass (when above 0), times:[{time, message (only when past the end of a looping sequence), sprites:[{track, trackName (sequences only), chain, frame, offsetX, offsetY, flipHorizontal, flipVertical, flipDiagonal, color:{red, green, blue, alpha, operation}, events:[{name, data}], shapes:[{type, name, x, y, scaleX, scaleY | radius | points}]}]}]}. " +
        "--sequence or --chain may be left out when the file has only one; an unknown name fails with exit 1 and a Did-you-mean; a bad --time is exit 2.";

    /// <summary>What <c>aecli edit --help</c> adds to the usage lines.</summary>
    public static string EditHelp =>
        $"Ops of .achx/.achj/.tsx: {string.Join(", ", EditOps.Specs.Select(s => s.Name))}." + Environment.NewLine +
        $"Ops of .seqj: {string.Join(", ", SequenceOps.Specs.Select(s => s.Name))}." + Environment.NewLine +
        $"Ops of .tokens.json: {string.Join(", ", TokenFileOps.Specs.Select(s => s.Name))}." + Environment.NewLine +
        "Fields of an op: " + SchemaTopic.Forms;

    public static string SchemaText() => SchemaText(SchemaTopic.Everything);

    /// <inheritdoc cref="WriteSchema(Utf8JsonWriter, SchemaTopic)"/>
    public static string SchemaText(SchemaTopic topic)
    {
        var sb = new System.Text.StringBuilder();
        if (topic.Kind != SchemaKind.Everything)
        {
            if (topic.Kind == SchemaKind.Syntax)
            {
                foreach (var part in new[] { InlineOps.Syntax, EditOps.RelativeSyntax, EditOps.SelectorSyntax, SequenceOps.AddressSyntax, TokenFileOps.Syntax }) sb.AppendLine(part);
                return sb.ToString();
            }
            if (topic.Note is not null) sb.AppendLine(topic.Note);
            if (topic.Kind != SchemaKind.Ops) AppendOpNames(sb, "Ops", [.. topic.Ops, .. topic.SequenceOps, .. topic.TokenFileOps]);
            AppendSpecs(sb, topic.Ops);
            AppendSpecs(sb, topic.SequenceOps);
            AppendSpecs(sb, topic.TokenFileOps);
            sb.AppendLine();
            sb.AppendLine(SchemaTopic.SyntaxPointer);
            if (topic.TokenFileOps.Count > 0) sb.AppendLine(TokenFileOps.Syntax);
            if (topic.Kind == SchemaKind.Tsx) sb.AppendLine(EditOps.TsxNote);
            return sb.ToString();
        }
        sb.AppendLine("Example ops file: " + EditOps.ExampleFile);
        sb.AppendLine("This is long. For part of it: " + SchemaTopic.Forms);
        AppendOpNames(sb, "Ops for .achx/.achj", EditOps.Specs);
        AppendOpNames(sb, "Ops for .seqj", SequenceOps.Specs);
        AppendOpNames(sb, "Ops for .tokens.json", TokenFileOps.Specs);
        sb.AppendLine("Animation files (.achx/.achj). Ops file: {\"ops\":[{\"op\":\"<name>\", ...fields}, ...]}, applied in order.");
        sb.AppendLine("Addresses: chain Walk, frame Walk/2 (zero-based), shape Walk/2/rect/Hitbox (rect|circle|polygon).");
        sb.AppendLine(InlineOps.Syntax);
        sb.AppendLine(EditOps.RelativeSyntax);
        sb.AppendLine(EditOps.SelectorSyntax);
        sb.AppendLine(EditOps.TsxNote);
        sb.AppendLine("Error codes (--json errors[].code): " + string.Join(", ", Enum.GetNames<EditErrorCode>()) + ".");
        AppendSpecs(sb, EditOps.Specs);
        sb.AppendLine();
        sb.AppendLine("Sequence files (.seqj) take these ops instead; the file extension picks the set.");
        sb.AppendLine(SequenceOps.AddressSyntax);
        AppendSpecs(sb, SequenceOps.Specs);
        sb.AppendLine();
        sb.AppendLine(TokenFileOps.Syntax);
        AppendSpecs(sb, TokenFileOps.Specs);
        sb.AppendLine();
        sb.AppendLine(RenderHelp);
        sb.AppendLine(AtHelp);
        return sb.ToString();
    }

    private static void AppendOpNames(System.Text.StringBuilder sb, string title, IReadOnlyList<OpSpec> specs) =>
        sb.AppendLine($"{title}: {string.Join(", ", specs.Select(s => s.Name))}.");

    private static void AppendSpecs(System.Text.StringBuilder sb, IReadOnlyList<OpSpec> specs)
    {
        foreach (var spec in specs)
        {
            sb.AppendLine();
            sb.AppendLine($"{spec.Name}: {spec.Description}");
            sb.AppendLine($"  inline: {InlineOps.Form(spec)}");
            foreach (var f in spec.Fields)
            {
                var values = f.Values is null ? "" : $" [{string.Join("|", f.Values)}]";
                sb.AppendLine($"  {f.Name}  {f.Type}{(f.Relative ? " or relative" : "")}{values}  {(f.Required ? "required" : "optional")}  {f.Description}");
            }
        }
    }
}
