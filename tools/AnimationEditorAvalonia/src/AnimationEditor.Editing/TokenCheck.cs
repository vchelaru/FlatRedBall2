using System.Globalization;
using AnimationEditor.Core.Tokens;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Editing;

/// <summary>
/// Where the numbers stored in an animation file are not those of the design tokens they are bound to. The editor writes the
/// tokens' values when it opens the file; a game plays the stored ones.
/// </summary>
public static class TokenCheck
{
    private const int MaxListed = 3;

    /// <summary>
    /// The warnings <c>stale-token</c> (fields that differ from their token) and <c>broken-token</c> (fields whose token cannot be
    /// read), each at most once, for the <paramref name="doc"/> that <paramref name="path"/> holds.
    /// </summary>
    public static IReadOnlyList<CheckIssue> Run(AnimationChainListSave doc, string path)
    {
        var plan = Plan(doc, path);
        var issues = new List<CheckIssue>();
        if (plan.Changes.Count > 0)
            issues.Add(new(CheckSeverity.Warning, "stale-token",
                $"{plan.Changes.Count} field(s) differ from their tokens, and a game uses the stored numbers: "
                + Listed(plan.Changes, c => $"{EditOps.AddressOf(doc, c.Owner)} {c.Property} is {Num(c.OldValue)}, {c.Reference.ReferenceText} is {Num(c.NewValue)}")
                + $". Update them with 'aecli refresh-tokens {Path.GetFileName(path)}'."));
        if (plan.Errors.Count > 0) issues.Add(new(CheckSeverity.Warning, "broken-token", BrokenText(doc, plan.Errors)));
        return issues;
    }

    /// <summary>The warnings of an animation file, or of every source of a <c>.seqj</c>; none for a file that cannot be read.</summary>
    public static IReadOnlyList<string> Warnings(string file)
    {
        if (!SequenceFileReader.IsSequenceFile(file))
            return AnimationFileReader.Read(file).Document is { } doc ? Run(doc, file).Select(i => i.Message).ToList() : [];
        return SequenceFileReader.Read(file).Document is { } save ? OfSources(save, new SequenceSources(save, file)).Select(i => i.Message).ToList() : [];
    }

    /// <summary>The issues of every source of <paramref name="save"/>, each naming its source.</summary>
    internal static IEnumerable<CheckIssue> OfSources(SequenceListSave save, SequenceSources sources) =>
        from source in save.Sources
        let chains = sources.Chains(source)
        where chains is not null
        from issue in Run(chains, sources.FullPath(source))
        select issue with { Message = $"Source '{source}': {issue.Message}" };

    /// <summary>What bringing the file up to date would change, from the token files as they are on disk.</summary>
    internal static TokenRebakeResult Plan(AnimationChainListSave doc, string path)
    {
        var document = new TokenDocument(doc, Path.GetFullPath(path));
        return TokenRebaker.Plan(document, TokenLibrary.Load(TokenFileFinder.FindListed(document)));
    }

    internal static string BrokenText(AnimationChainListSave doc, IReadOnlyList<ResolvedTokenReference> broken) =>
        $"{broken.Count} field(s) keep their stored numbers because their token cannot be read: "
        + Listed(broken, r => $"{EditOps.AddressOf(doc, r.Owner)} {r.Reference?.Property ?? r.Text}: {r.Error!.Message.TrimEnd('.')}") + ".";

    private static string Listed<T>(IReadOnlyList<T> items, Func<T, string> text) =>
        string.Join("; ", items.Take(MaxListed).Select(text)) + (items.Count > MaxListed ? $"; and {items.Count - MaxListed} more" : "");

    private static string Num(double? value) => value is { } v ? ((float)v).ToString(CultureInfo.InvariantCulture) : "not set";
}
