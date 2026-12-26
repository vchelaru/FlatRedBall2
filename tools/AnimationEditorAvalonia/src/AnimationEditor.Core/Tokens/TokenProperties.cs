using System;
using System.Collections.Generic;
using System.Globalization;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Core.Tokens;

/// <summary>
/// The number fields a token can bind, by the stored field name a reference uses: a frame's <c>FrameLength</c>, region
/// (<c>LeftCoordinate</c>…), <c>RelativeX</c>/<c>RelativeY</c>, <c>ScaleX</c>/<c>ScaleY</c> and <c>Red</c>/<c>Green</c>/<c>Blue</c>/<c>Alpha</c>; a
/// shape's <c>X</c>/<c>Y</c>, a rectangle's <c>ScaleX</c>/<c>ScaleY</c> (half sizes, as stored), a circle's
/// <c>Radius</c>, and a polygon's <c>Points[i].X</c>/<c>Points[i].Y</c>. Whole-number fields round the token.
/// </summary>
public static class TokenProperties
{
    private static readonly string[] FrameFields =
    [
        "FrameLength", "LeftCoordinate", "RightCoordinate", "TopCoordinate", "BottomCoordinate",
        "RelativeX", "RelativeY", "ScaleX", "ScaleY", "Red", "Green", "Blue", "Alpha",
    ];

    /// <summary>The bindable properties of <paramref name="owner"/> (an <see cref="AnimationFrameSave"/> or <see cref="ShapeSave"/>).</summary>
    public static IReadOnlyList<string> Of(object owner)
    {
        switch (owner)
        {
            case AnimationFrameSave: return FrameFields;
            case AARectSave: return ["X", "Y", "ScaleX", "ScaleY"];
            case CircleSave: return ["X", "Y", "Radius"];
            case PolygonSave poly:
                var list = new List<string> { "X", "Y" };
                for (int i = 0; i < poly.Points.Count; i++) { list.Add($"Points[{i}].X"); list.Add($"Points[{i}].Y"); }
                return list;
            default: return [];
        }
    }

    /// <summary>Whether <paramref name="owner"/> has a bindable <paramref name="property"/>.</summary>
    public static bool Has(object owner, string property) => Accessor(owner, property) is not null;

    /// <summary>The field's baked value; null for an unset color channel or an unknown property.</summary>
    public static double? Get(object owner, string property) => Accessor(owner, property)?.Get();

    /// <summary>
    /// Writes <paramref name="value"/> (rounded for whole-number fields). Null unsets a color channel and leaves any
    /// other field as it is, so a value read by <see cref="Get"/> can always be written back. False for an unknown property.
    /// </summary>
    public static bool Set(object owner, string property, double? value)
    {
        if (Accessor(owner, property) is not { } accessor) return false;
        accessor.Set(value is { } v && accessor.IsWhole ? Math.Round(v) : value);
        return true;
    }

    /// <summary>The value <see cref="Set"/> would store for <paramref name="value"/>.</summary>
    public static double Coerce(object owner, string property, double value) =>
        Accessor(owner, property) is { IsWhole: true } ? Math.Round(value) : (float)value;

    // Get/Set work on the stored types; Set of a whole field takes a rounded value.
    private sealed record Field(Func<double?> Get, Action<double?> Set, bool IsWhole = false);

    private static Field? Accessor(object owner, string property)
    {
        static Field F(Func<float> get, Action<float> set) => new(() => get(), v => { if (v is { } x) set((float)x); });
        static Field I(Func<int?> get, Action<int?> set) => new(() => get(), v => set(v is { } x ? (int)x : null), IsWhole: true);

        switch (owner)
        {
            case AnimationFrameSave f:
                return property switch
                {
                    "FrameLength" => F(() => f.FrameLength, v => f.FrameLength = v),
                    "LeftCoordinate" => F(() => f.LeftCoordinate, v => f.LeftCoordinate = v),
                    "RightCoordinate" => F(() => f.RightCoordinate, v => f.RightCoordinate = v),
                    "TopCoordinate" => F(() => f.TopCoordinate, v => f.TopCoordinate = v),
                    "BottomCoordinate" => F(() => f.BottomCoordinate, v => f.BottomCoordinate = v),
                    "RelativeX" => F(() => f.RelativeX, v => f.RelativeX = v),
                    "RelativeY" => F(() => f.RelativeY, v => f.RelativeY = v),
                    "ScaleX" => F(() => f.ScaleX, v => f.ScaleX = v),
                    "ScaleY" => F(() => f.ScaleY, v => f.ScaleY = v),
                    "Red" => I(() => f.Red, v => f.Red = v),
                    "Green" => I(() => f.Green, v => f.Green = v),
                    "Blue" => I(() => f.Blue, v => f.Blue = v),
                    "Alpha" => I(() => f.Alpha, v => f.Alpha = v),
                    _ => null,
                };
            case ShapeSave s when property == "X": return F(() => s.X, v => s.X = v);
            case ShapeSave s when property == "Y": return F(() => s.Y, v => s.Y = v);
            case AARectSave r when property == "ScaleX": return F(() => r.ScaleX, v => r.ScaleX = v);
            case AARectSave r when property == "ScaleY": return F(() => r.ScaleY, v => r.ScaleY = v);
            case CircleSave c when property == "Radius": return F(() => c.Radius, v => c.Radius = v);
            case PolygonSave p when TryPoint(property, out int index, out bool isX) && index < p.Points.Count:
                var point = p.Points[index];
                return isX ? F(() => point.X, v => point.X = v) : F(() => point.Y, v => point.Y = v);
            default: return null;
        }
    }

    // "Points[3].X"
    internal static bool TryPoint(string property, out int index, out bool isX)
    {
        index = -1;
        isX = property.EndsWith("].X", StringComparison.Ordinal);
        if (!property.StartsWith("Points[", StringComparison.Ordinal) || !(isX || property.EndsWith("].Y", StringComparison.Ordinal)))
            return false;
        return int.TryParse(property.AsSpan(7, property.Length - 10), NumberStyles.None, CultureInfo.InvariantCulture, out index);
    }
}
