namespace AnimationEditor.Editing;

/// <summary>How much of the schema a <see cref="SchemaTopic"/> covers.</summary>
public enum SchemaKind { Everything, Animation, Sequence, Tsx, TokenFile, Ops, Syntax }

/// <summary>The part of the op schema to show: everything, the ops one kind of file takes, or named ops.</summary>
public sealed record SchemaTopic(SchemaKind Kind, IReadOnlyList<OpSpec> Ops, IReadOnlyList<OpSpec> SequenceOps, IReadOnlyList<OpSpec> TokenFileOps)
{
    /// <summary>The topics <see cref="TryParse"/> reads.</summary>
    public const string Forms = "aecli schema set-rect (an op), aecli schema \"set-frame*,add-*\" (several, globs allowed), aecli schema achj|seqj|tsx|tokens (the ops of one file type), aecli schema syntax (how selectors, relative values and quoting work).";

    /// <summary>What a part of the schema says instead of repeating the syntax.</summary>
    public const string SyntaxPointer = "Selectors, relative values and quoting: aecli schema syntax.";

    /// <summary>What was looked for when no op has the name that was given; null otherwise.</summary>
    public string? Note { get; private init; }

    public static SchemaTopic Everything { get; } = new(SchemaKind.Everything, EditOps.Specs, Editing.SequenceOps.Specs, Editing.TokenFileOps.Specs);

    /// <summary>Reads a file type (<c>achj</c>, <c>.seqj</c>, or a file of it) or a comma list of op names and globs; null with <paramref name="error"/> when an item matches nothing.</summary>
    public static SchemaTopic? TryParse(string text, out string? error)
    {
        error = null;
        if (text.Equals("syntax", StringComparison.OrdinalIgnoreCase)) return new(SchemaKind.Syntax, [], [], []);
        switch (text[(text.LastIndexOf('.') + 1)..].ToLowerInvariant())
        {
            case "achx" or "achj": return new(SchemaKind.Animation, EditOps.Specs.Where(s => s.Name != "set-chain-owner-tile").ToList(), [], []);
            case "seqj": return new(SchemaKind.Sequence, [], Editing.SequenceOps.Specs, []);
            case "tsx": return new(SchemaKind.Tsx, EditOps.Specs.Where(s => TsxOpPolicy.Supported.Contains(s.Name)).ToList(), [], []);
            case "tokens" or "json": return new(SchemaKind.TokenFile, [], [], Editing.TokenFileOps.Specs);
        }

        var patterns = text.Split(',', StringSplitOptions.TrimEntries);
        OpSpec[] all = [.. Everything.Ops, .. Everything.SequenceOps, .. Everything.TokenFileOps];
        var notes = new List<string>();
        for (int i = 0; i < patterns.Length; i++)
        {
            var pattern = patterns[i];
            if (Matches(pattern)) continue;
            // A subject (polygon, keyframes) finds the ops about it.
            if (new[] { pattern, pattern.TrimEnd('s') }.Where(p => p.Length > 1).Select(p => $"*{p}*").FirstOrDefault(Matches) is { } about)
            {
                notes.Add($"No op is named '{pattern}', so these are the ones that match {about}.");
                patterns[i] = about;
                continue;
            }
            error = $"no op matches '{pattern}'.{EditOps.OpHint(pattern, all)}";
            return null;
        }
        bool Matches(string pattern) => all.Any(s => EditSelectors.GlobMatches(pattern, s.Name));
        IReadOnlyList<OpSpec> Matching(IReadOnlyList<OpSpec> specs) => specs.Where(s => patterns.Any(p => EditSelectors.GlobMatches(p, s.Name))).ToList();
        return new(SchemaKind.Ops, Matching(EditOps.Specs), Matching(Editing.SequenceOps.Specs), Matching(Editing.TokenFileOps.Specs)) { Note = notes.Count == 0 ? null : string.Join(" ", notes) };
    }
}
