using System.Text.Json;

namespace Mahjong.Logic;

/// <summary>
/// The level order (easy to hard) and the saved progress format. After the last level, play wraps to the first.
/// </summary>
public static class Levels
{
    /// <summary>Storage key for the saved level, under <c>Engine.Storage</c>.</summary>
    public const string ProgressKey = "progress.json";

    private static readonly string[] Files =
    [
        "1-pyramid", "2-diamond", "3-towers", "4-ring", "5-bridge", "6-towers-h",
    ];

    public static int Count => Files.Length;

    /// <summary>Content path of a level's layout file; <paramref name="level"/> is 0-based.</summary>
    public static string LayoutPath(int level) => $"Content/Data/Levels/{Files[level]}.layout.json";

    public static int Next(int level) => (level + 1) % Count;

    public static string FormatProgress(int level) => $$"""{ "level": {{level}} }""";

    /// <summary>The saved 0-based level, or 0 when the save is missing, unreadable or out of range.</summary>
    public static int ParseProgress(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return 0;
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty("level", out var level) && level.TryGetInt32(out int value)
                && value >= 0 && value < Count ? value : 0;
        }
        catch (JsonException)
        {
            return 0;
        }
    }
}
