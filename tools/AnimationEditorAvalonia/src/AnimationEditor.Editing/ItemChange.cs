namespace AnimationEditor.Editing;

/// <summary>A part of a sequence or token file that differs: a sequence (<c>Run</c>), a track (<c>Run/Body</c>), a block (<c>Run/Body/1</c>) or a token (<c>Body.HalfWidth</c>).</summary>
/// <param name="Address">Where it is in the new file, or was in the old one when it is gone; empty for the file itself.</param>
/// <param name="Kind"><c>sequence</c>, <c>track</c>, <c>block</c>, <c>token</c>, <c>group</c> or <c>file</c>.</param>
/// <param name="Change"><c>added</c>, <c>removed</c> or <c>changed</c>.</param>
/// <param name="Fields">What differs in it; for a block or a whole sequence that was added or removed, what it holds.</param>
public sealed record ItemChange(string Address, string Kind, string Change, IReadOnlyList<FieldChange> Fields)
{
    /// <summary>The name of the sequence it is or is in, since a name in <see cref="Address"/> can hold a slash; null for anything else.</summary>
    public string? Sequence { get; init; }

    public override string ToString()
    {
        var where = Address.Length == 0 ? "" : Address + ": ";
        if (Change == "changed") return where + string.Join("; ", Fields);
        return $"{where}{Kind} {Change}" + (Fields.Count == 0 ? "" : $" ({string.Join(" ", Fields.Select(f => $"{f.Field}={f.Before ?? f.After}"))})");
    }
}
