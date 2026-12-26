using System.Collections.Generic;
using System.Linq;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Core.Tokens;

/// <summary>A bound field a command changed and that was written back.</summary>
public sealed record KeptBoundValue(object Owner, string Property);

/// <summary>
/// The bound values of a document before an edit, so the edit can be undone where it touched one: a bound value
/// changes only through binding or re-baking. <c>UndoManager</c> wraps every other command's do, undo and redo in one.
/// </summary>
public sealed class TokenLockGuard
{
    private sealed record Bound(object Owner, string Property, double? Value, int PointCount);

    private readonly AnimationChainListSave _save;
    private readonly List<Bound> _bound;
    private readonly string? _document;

    private TokenLockGuard(AnimationChainListSave save, List<Bound> bound, string? document)
    {
        _save = save;
        _bound = bound;
        _document = document;
    }

    /// <summary>
    /// The bound values of <paramref name="save"/>, or null when nothing is bound. With <paramref name="withDocument"/>,
    /// also the whole document, for <see cref="DocumentUnchanged"/>.
    /// </summary>
    public static TokenLockGuard? Capture(AnimationChainListSave save, bool withDocument)
    {
        var bound = new List<Bound>();
        foreach (var (owner, _) in TokenOwners.All(save))
            foreach (var text in TokenBindings.ReferencesOf(owner)!)
                if (TokenBindings.TryParse(text, out var reference) && reference.Property is { } property && TokenProperties.Has(owner, property))
                    bound.Add(new Bound(owner, property, TokenProperties.Get(owner, property), PointCount(owner)));
        return bound.Count == 0 ? null : new TokenLockGuard(save, bound, withDocument ? save.ToXmlString() : null);
    }

    /// <summary>
    /// Writes back every bound value that changed and returns the fields it wrote to. A polygon whose point count
    /// changed keeps its new points: <c>Points[i]</c> names another vertex once one is inserted or deleted.
    /// </summary>
    public IReadOnlyList<KeptBoundValue> Restore()
    {
        var restored = new List<KeptBoundValue>();
        foreach (var field in _bound)
        {
            if (field.Property.StartsWith("Points[") && PointCount(field.Owner) != field.PointCount) continue;
            if (TokenProperties.Get(field.Owner, field.Property) == field.Value) continue;
            TokenProperties.Set(field.Owner, field.Property, field.Value);
            restored.Add(new KeptBoundValue(field.Owner, field.Property));
        }
        return restored;
    }

    /// <summary>Whether the document is as it was at <see cref="Capture"/>. Needs a capture with the document.</summary>
    public bool DocumentUnchanged => _document is not null && _save.ToXmlString() == _document;

    private static int PointCount(object owner) => (owner as PolygonSave)?.Points.Count ?? 0;
}
