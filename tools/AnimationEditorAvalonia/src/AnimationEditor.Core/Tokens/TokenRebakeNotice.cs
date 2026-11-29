using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace AnimationEditor.Core.Tokens;

/// <summary>The info notice shown after a re-bake changed bound fields: what changed, by the Inspector's own field names.</summary>
public static class TokenRebakeNotice
{
    /// <summary>How many changes the notice lists before "and N more".</summary>
    public const int MaxLines = 5;

    /// <summary>
    /// "Token values updated:" and one line per change, <c>Walk, frame 2: Offset X 10 → 24</c>; null when nothing changed.
    /// </summary>
    public static string? Format(TokenRebakeResult result)
    {
        if (result.Changes.Count == 0) return null;
        var lines = new List<string> { result.Changes.Count == 1 ? "Token value updated:" : $"{result.Changes.Count} token values updated:" };
        foreach (var change in result.Changes.Take(MaxLines))
            lines.Add($"{change.Location}: {FieldName(change.Property)} {Number(change.OldValue)} → {Number(change.NewValue)}");
        if (result.Changes.Count > MaxLines) lines.Add($"and {result.Changes.Count - MaxLines} more");
        return string.Join('\n', lines);
    }

    /// <summary>The Inspector's name for a stored property: <c>RelativeX</c> is "Offset X", <c>ScaleX</c> is "Scale X".</summary>
    public static string FieldName(string property)
    {
        var point = Regex.Match(property, @"^Points\[(\d+)\]\.([XY])$");
        if (point.Success) return $"Vertex {int.Parse(point.Groups[1].Value, CultureInfo.InvariantCulture) + 1} {point.Groups[2].Value}";
        return property switch
        {
            "FrameLength" => "Length",
            "RelativeX" or "X" => "Offset X",
            "RelativeY" or "Y" => "Offset Y",
            "LeftCoordinate" => "Position X",
            "TopCoordinate" => "Position Y",
            "RightCoordinate" => "Right",
            "BottomCoordinate" => "Bottom",
            "ScaleX" => "Scale X",
            "ScaleY" => "Scale Y",
            "Red" => "Red",
            "Green" => "Green",
            "Blue" => "Blue",
            "Alpha" => "Alpha",
            _ => property,
        };
    }

    private static string Number(double? value) => value?.ToString("0.###", CultureInfo.InvariantCulture) ?? "unset";
}
