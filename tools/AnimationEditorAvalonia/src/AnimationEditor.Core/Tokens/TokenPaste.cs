using System;
using System.Collections.Generic;
using System.Linq;
using AmberIndex;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Core.Tokens;

/// <summary>
/// Keeps token references working across a copy and paste. A reference names its file by an alias of the document it
/// was made in, so a copy carries each referenced alias with its file's full path (<see cref="CarriedFiles"/>), and a
/// paste maps them onto the target's own aliases (<see cref="MapInto"/>).
/// </summary>
public static class TokenPaste
{
    /// <summary>
    /// The token files of <paramref name="source"/> that <paramref name="items"/> (chains, frames or shapes) reference,
    /// with full paths. An alias the source does not define is left out; its references stay broken.
    /// </summary>
    public static List<TokenFileSave> CarriedFiles(TokenDocument source, IEnumerable<object> items)
    {
        var aliases = AliasesIn(items);
        return source.Save.TokenFiles
            .Where(f => aliases.Contains(f.Alias))
            .Select(f => new TokenFileSave { Alias = f.Alias, Path = source.FullPathOf(f) })
            .ToList();
    }

    /// <summary>
    /// Rewrites the references of <paramref name="items"/> to the aliases <paramref name="target"/> has, or will have,
    /// for the <paramref name="carried"/> files, and returns the entries the target must add: an existing alias of the
    /// same file is reused, another file gets a new alias (<see cref="TokenBindings.AliasFor"/>). A carried file that
    /// no longer exists is skipped, so its references stay as they are. Changes neither <paramref name="target"/> nor
    /// the carried entries.
    /// </summary>
    public static List<TokenFileSave> MapInto(
        TokenDocument target, IEnumerable<object> items, IReadOnlyList<TokenFileSave> carried, Func<string, bool> fileExists)
    {
        // AliasFor numbers against the document's list, so the new entries go into a scratch copy of it as they are made.
        var scratch = target with { Save = new AnimationChainListSave() };
        scratch.Save.TokenFiles.AddRange(target.Save.TokenFiles);
        var added = new List<TokenFileSave>();
        var aliases = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in carried)
        {
            if (aliases.ContainsKey(file.Alias) || !fileExists(file.Path)) continue;
            var alias = TokenBindings.AliasFor(scratch, file.Path);
            if (!scratch.Save.TokenFiles.Any(f => f.Alias == alias))
            {
                var entry = new TokenFileSave { Alias = alias, Path = scratch.StorePathOf(file.Path) };
                scratch.Save.TokenFiles.Add(entry);
                added.Add(entry);
            }
            aliases[file.Alias] = alias;
        }

        foreach (var references in OwnersIn(items).Select(TokenBindings.ReferencesOf).OfType<List<string>>())
            for (int i = 0; i < references.Count; i++)
                if (TokenBindings.TryParse(references[i], out var reference)
                    && aliases.TryGetValue(reference.Alias, out var alias) && alias != reference.Alias)
                    references[i] = new TokenReference(reference.Property, alias, reference.Path).ToString();
        return added;
    }

    private static HashSet<string> AliasesIn(IEnumerable<object> items) =>
        OwnersIn(items).SelectMany(o => TokenBindings.ReferencesOf(o) ?? [])
            .Select(text => TokenBindings.TryParse(text, out var r) ? r.Alias : null)
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);

    // Every frame and shape in the items, a chain's included.
    private static IEnumerable<object> OwnersIn(IEnumerable<object> items)
    {
        foreach (var item in items)
            switch (item)
            {
                case AnimationChainSave chain:
                    foreach (var owner in OwnersIn(chain.Frames)) yield return owner;
                    break;
                case AnimationFrameSave frame:
                    yield return frame;
                    foreach (var shape in frame.ShapesSave?.Shapes.OfType<ShapeSave>() ?? []) yield return shape;
                    break;
                case ShapeSave shape:
                    yield return shape;
                    break;
            }
    }
}
