namespace AnimationEditor.Editing;

/// <summary>How much of the schema a <see cref="SchemaTopic"/> covers.</summary>
public enum SchemaKind { Everything, Animation, Sequence, Tsx, TokenFile, Ops }

/// <summary>The part of the op schema to show: everything, the ops one kind of file takes, or named ops.</summary>
public sealed record SchemaTopic(SchemaKind Kind, IReadOnlyList<OpSpec> Ops, IReadOnlyList<OpSpec> SequenceOps, IReadOnlyList<OpSpec> TokenFileOps)
{
    /// <summary>The topics <see cref="TryParse"/> reads.</summary>
    public const string Forms = "aecli schema set-rect (an op), aecli schema \"set-frame*,add-*\" (several, globs allowed), aecli schema achj|seqj|tsx|tokens (the ops of one file type).";

    public static SchemaTopic Everything { get; } = new(SchemaKind.Everything, EditOps.Specs, Editing.SequenceOps.Specs, Editing.TokenFileOps.Specs);

    public bool HasRelative => Ops.Concat(SequenceOps).Any(o => o.Fields.Any(f => f.Relative));

    /// <summary>Reads a file type (<c>achj</c>, <c>.seqj</c>, or a file of it) or a comma list of op names and globs; null with <paramref name="error"/> when an item matches nothing.</summary>
    public static SchemaTopic? TryParse(string text, out string? error)
    {
        error = null;
        switch (text[(text.LastIndexOf('.') + 1)..].ToLowerInvariant())
        {
            case "achx" or "achj": return new(SchemaKind.Animation, EditOps.Specs.Where(s => s.Name != "set-chain-owner-tile").ToList(), [], []);
            case "seqj": return new(SchemaKind.Sequence, [], Editing.SequenceOps.Specs, []);
            case "tsx": return new(SchemaKind.Tsx, EditOps.Specs.Where(s => TsxOpPolicy.Supported.Contains(s.Name)).ToList(), [], []);
            case "tokens" or "json": return new(SchemaKind.TokenFile, [], [], Editing.TokenFileOps.Specs);
        }

        var patterns = text.Split(',', StringSplitOptions.TrimEntries);
        OpSpec[] all = [.. Everything.Ops, .. Everything.SequenceOps, .. Everything.TokenFileOps];
        foreach (var pattern in patterns)
            if (!all.Any(s => EditSelectors.GlobMatches(pattern, s.Name)))
            {
                error = $"no op matches '{pattern}'.{EditOps.OpHint(pattern, all)}";
                return null;
            }
        IReadOnlyList<OpSpec> Matching(IReadOnlyList<OpSpec> specs) => specs.Where(s => patterns.Any(p => EditSelectors.GlobMatches(p, s.Name))).ToList();
        return new(SchemaKind.Ops, Matching(EditOps.Specs), Matching(Editing.SequenceOps.Specs), Matching(Editing.TokenFileOps.Specs));
    }
}
