using System.Collections.Generic;
using System.Linq;
using AmberIndex;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Core.Tokens;

/// <summary>How an Inspector number field relates to tokens.</summary>
public enum TokenFieldStatus
{
    /// <summary>A plain number, editable as before.</summary>
    Unbound,
    /// <summary>Set by a token: read-only, showing the baked value.</summary>
    Bound,
    /// <summary>Bound to a token that does not resolve: read-only, keeping the last baked value.</summary>
    Broken,
}

/// <summary>
/// The token state of one Inspector field over the selected owners. <see cref="Reference"/> is the binding shown in the
/// caption; null when <see cref="IsMixed"/> (the selection disagrees, or only some of it is bound).
/// </summary>
public sealed record TokenFieldState(TokenFieldStatus Status, TokenReference? Reference, bool IsMixed, string? Error)
{
    /// <summary>An unbound field.</summary>
    public static TokenFieldState Unbound { get; } = new(TokenFieldStatus.Unbound, null, false, null);

    /// <summary>Whether the field is read-only because a token sets it.</summary>
    public bool IsLocked => Status != TokenFieldStatus.Unbound;

    /// <summary>The caption under the field's row, after its axis label: <c>Set by {Boss:Eye.Spread}</c>, or null when unbound.</summary>
    public string? Caption => Status switch
    {
        TokenFieldStatus.Bound => $"Set by {ReferenceText}",
        TokenFieldStatus.Broken => $"Missing {ReferenceText}",
        _ => null,
    };

    /// <summary>The <c>{Alias:Token.Path}</c> part of <see cref="Caption"/>, or "(mixed)".</summary>
    public string ReferenceText => Reference?.ReferenceText ?? "(mixed)";

    /// <summary>
    /// The state of <paramref name="property"/> over <paramref name="owners"/>. Any broken binding makes the field
    /// broken; any binding makes it bound, since an edit from the field would reach the bound owners too.
    /// </summary>
    public static TokenFieldState For(TokenDocument document, TokenLibrary library, IReadOnlyList<object> owners, string property)
    {
        var resolved = owners
            .Select(owner => TokenResolver.ResolveOwner(document, library, owner).FirstOrDefault(r => r.Reference?.Property == property))
            .ToList();
        var bound = resolved.OfType<ResolvedTokenReference>().ToList();
        if (bound.Count == 0) return Unbound;

        bool mixed = bound.Count < owners.Count || bound.Select(r => r.Text).Distinct().Count() > 1;
        var broken = bound.FirstOrDefault(r => r.Error is not null);
        var shown = broken ?? bound[0];
        return new TokenFieldState(broken is null ? TokenFieldStatus.Bound : TokenFieldStatus.Broken,
            mixed ? null : shown.Reference, mixed, broken?.Error?.Message);
    }
}

/// <summary>
/// What a canvas gesture may change on a bound owner: a bound value is locked, so its handle is hidden and a drag moves
/// only the free axes. A broken binding locks too.
/// </summary>
public static class TokenLocks
{
    /// <summary>Whether <paramref name="property"/> of <paramref name="owner"/> is bound, resolved or not.</summary>
    public static bool IsBound(object owner, string property) => TokenBindings.Find(owner, property) is not null;

    /// <summary>A frame's <c>RelativeX</c>/<c>RelativeY</c> or a shape's <c>X</c>/<c>Y</c>: what a move drag writes.</summary>
    public static (bool X, bool Y) Offset(object owner) => owner switch
    {
        AnimationFrameSave frame => (IsBound(frame, "RelativeX"), IsBound(frame, "RelativeY")),
        ShapeSave shape => (IsBound(shape, "X"), IsBound(shape, "Y")),
        _ => (false, false),
    };

    /// <summary>A rectangle resize keeps the opposite edge, so it writes the center and the half size of its axis.</summary>
    public static (bool X, bool Y) RectResize(AARectSave rect) =>
        (IsBound(rect, "X") || IsBound(rect, "ScaleX"), IsBound(rect, "Y") || IsBound(rect, "ScaleY"));

    /// <summary>A circle resize keeps the center and writes only the radius.</summary>
    public static bool Radius(CircleSave circle) => IsBound(circle, "Radius");

    /// <summary>The axes of vertex <paramref name="index"/> of <paramref name="polygon"/>.</summary>
    public static (bool X, bool Y) Point(PolygonSave polygon, int index) =>
        (IsBound(polygon, $"Points[{index}].X"), IsBound(polygon, $"Points[{index}].Y"));

    /// <summary>The region edges of a frame. Moving the region writes both edges of an axis.</summary>
    public static (bool Left, bool Top, bool Right, bool Bottom) RegionEdges(AnimationFrameSave frame) =>
        (IsBound(frame, "LeftCoordinate"), IsBound(frame, "TopCoordinate"), IsBound(frame, "RightCoordinate"), IsBound(frame, "BottomCoordinate"));
}
