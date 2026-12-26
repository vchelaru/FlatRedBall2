using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using AmberIndex;
using AnimationEditor.Core.Paths;
using AnimationEditor.Core.Utilities;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Core.Tokens;

/// <summary>How often a token is referenced in a document; for the picker's "Used in this file" section.</summary>
public sealed record TokenUsage(string Alias, string TokenPath, int Count);

/// <summary>
/// Binds and unbinds frame and shape fields to tokens, keeping <see cref="AnimationChainListSave.TokenFiles"/> in sync:
/// binding adds the token file under an alias (its file name, numbered on a collision: <c>Boss2</c>), and removing the
/// last reference to an alias removes the file. Neither touches the baked value; <see cref="TokenRebaker"/> writes it.
/// These mutate the model directly; the editor wraps them in an undoable command (<c>IAppCommands.BindToken</c>).
/// </summary>
public static class TokenBindings
{
    /// <summary>The reference binding <paramref name="property"/> of <paramref name="owner"/>, or null when unbound.</summary>
    public static TokenReference? Find(object owner, string property) =>
        ReferencesOf(owner)?.Select(text => TryParse(text, out var r) ? r : null)
            .FirstOrDefault(r => r?.Property == property);

    /// <summary>
    /// Reads a stored <c>Property = {Alias:Token.Path}</c>. A bare <c>{Alias:Token.Path}</c>, which AmberIndex also reads,
    /// binds no field, so it is refused: a reference this returns always has a <see cref="TokenReference.Property"/>.
    /// </summary>
    public static bool TryParse(string? text, [NotNullWhen(true)] out TokenReference? reference)
    {
        if (TokenReference.TryParse(text, out reference) && reference.Property is not null) return true;
        reference = null;
        return false;
    }

    /// <summary>
    /// Binds <paramref name="property"/> of <paramref name="owner"/> to <paramref name="tokenPath"/> in the file at
    /// <paramref name="tokenFilePath"/>, replacing any earlier binding of that property. Returns the file's alias.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="owner"/> has no bindable <paramref name="property"/>.</exception>
    public static string Bind(TokenDocument document, object owner, string property, string tokenFilePath, string tokenPath)
    {
        var save = document.Save;
        if (!TokenProperties.Has(owner, property) || ReferencesOf(owner) is not { } references)
            throw new ArgumentException($"'{property}' is not a number field of this {owner.GetType().Name} that a token can set.", nameof(property));

        var alias = AliasFor(document, tokenFilePath);
        if (!save.TokenFiles.Any(f => f.Alias == alias))
            save.TokenFiles.Add(new TokenFileSave { Alias = alias, Path = document.StorePathOf(tokenFilePath) });

        RemoveReference(references, property);
        references.Add(new TokenReference(property, alias, tokenPath).ToString());
        PruneUnusedTokenFiles(save);
        return alias;
    }

    /// <summary>Removes the binding of <paramref name="property"/>; the field keeps its baked value. False when it was unbound.</summary>
    public static bool Unbind(AnimationChainListSave save, object owner, string property)
    {
        if (ReferencesOf(owner) is not { } references || !RemoveReference(references, property)) return false;
        PruneUnusedTokenFiles(save);
        return true;
    }

    /// <summary>The alias <paramref name="tokenFilePath"/> has in the document, or the one binding it would give it.</summary>
    public static string AliasFor(TokenDocument document, string tokenFilePath)
    {
        var save = document.Save;
        var target = new FilePath(tokenFilePath);
        if (save.TokenFiles.FirstOrDefault(f => new FilePath(document.FullPathOf(f)) == target) is { } existing)
            return existing.Alias;

        var name = target.NoPath;
        if (name.EndsWith(TokenFileFinder.Extension, StringComparison.OrdinalIgnoreCase)) name = name[..^TokenFileFinder.Extension.Length];
        else name = target.NoPathNoExtension;
        // An alias ends at the reference's ':', so it can't hold one, nor a brace.
        name = new string(name.Where(c => c is not (':' or '{' or '}')).ToArray());
        if (name.Length == 0) name = "Tokens";
        return StringFunctions.MakeStringUnique(name, save.TokenFiles.Select(f => f.Alias).ToList(), 2);
    }

    /// <summary>Removes the token files no reference names. Returns how many were removed.</summary>
    public static int PruneUnusedTokenFiles(AnimationChainListSave save)
    {
        var used = AllReferences(save).Select(r => r.Alias).ToHashSet(StringComparer.Ordinal);
        return save.TokenFiles.RemoveAll(f => !used.Contains(f.Alias));
    }

    /// <summary>Each referenced token with its reference count, most used first, then in first-use order.</summary>
    public static IReadOnlyList<TokenUsage> Usage(AnimationChainListSave save) =>
        AllReferences(save)
            .GroupBy(r => (r.Alias, r.Path))
            .Select((g, order) => (Usage: new TokenUsage(g.Key.Alias, g.Key.Path, g.Count()), Order: order))
            .OrderByDescending(x => x.Usage.Count).ThenBy(x => x.Order)
            .Select(x => x.Usage)
            .ToList();

    /// <summary>
    /// The polygon's references once a point is inserted at, or removed from, <paramref name="index"/>: a binding stays with its
    /// point, and one of a removed point is dropped. A closed outline's repeated last point belongs to the first one, so an edit
    /// at index 0, which gives it another position, leaves its bindings to the point that was first.
    /// </summary>
    public static List<string> AfterPointEdit(PolygonSave polygon, int index, bool inserted)
    {
        int closing = index == 0 && PolygonVertices.IsClosed(polygon) ? polygon.Points.Count - 1 : -1;
        var result = new List<string>();
        foreach (var text in polygon.TokenReferences)
        {
            if (!TryParse(text, out var r) || !TokenProperties.TryPoint(r.Property!, out int point, out bool isX) || point < index)
                result.Add(text);
            else if (point == closing ? inserted && Find(polygon, $"Points[0].{(isX ? "X" : "Y")}") is null : inserted || point != index)
                result.Add(new TokenReference($"Points[{(point == closing ? 1 : inserted ? point + 1 : point - 1)}].{(isX ? "X" : "Y")}", r.Alias, r.Path).ToString());
        }
        return result;
    }

    /// <summary>The <c>TokenReferences</c> list of a frame or shape; null for anything else.</summary>
    public static List<string>? ReferencesOf(object owner) => owner switch
    {
        AnimationFrameSave frame => frame.TokenReferences,
        ShapeSave shape => shape.TokenReferences,
        _ => null,
    };

    private static IEnumerable<TokenReference> AllReferences(AnimationChainListSave save) =>
        TokenOwners.All(save).SelectMany(o => ReferencesOf(o.Owner)!)
            .Select(text => TryParse(text, out var r) ? r : null)
            .OfType<TokenReference>();

    private static bool RemoveReference(List<string> references, string property) =>
        references.RemoveAll(text => TryParse(text, out var r) && r.Property == property) > 0;
}

/// <summary>Every frame and shape of a document that can hold token references, with a location for messages.</summary>
public static class TokenOwners
{
    /// <summary>Frames in order, each followed by its shapes.</summary>
    public static IEnumerable<(object Owner, string Location)> All(AnimationChainListSave save)
    {
        foreach (var chain in save.AnimationChains)
            for (int i = 0; i < chain.Frames.Count; i++)
            {
                var frame = chain.Frames[i];
                var location = $"{chain.Name}, frame {i + 1}";
                yield return (frame, location);
                if (frame.ShapesSave is null) continue;
                foreach (var shape in frame.ShapesSave.Shapes.OfType<ShapeSave>())
                    yield return (shape, $"{location}, shape '{shape.Name}'");
            }
    }

    /// <summary>Where <paramref name="owner"/> is in <paramref name="save"/>, or empty when it is not there.</summary>
    public static string Locate(AnimationChainListSave save, object owner) =>
        All(save).FirstOrDefault(o => ReferenceEquals(o.Owner, owner)).Location ?? "";
}
