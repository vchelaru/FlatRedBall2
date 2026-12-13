using System.Text.Json;

namespace Mahjong.Logic;

/// <summary>Player options from the settings panel, saved next to the level progress. Everything defaults off.</summary>
public readonly record struct GameSettings(bool ShowPairsAvailable, bool DimBlockedTiles)
{
    /// <summary>Storage key under <c>Engine.Storage</c>, beside <see cref="Levels.ProgressKey"/>.</summary>
    public const string StorageKey = "settings.json";

    public string Format() =>
        $$"""{ "showPairsAvailable": {{(ShowPairsAvailable ? "true" : "false")}}, "dimBlockedTiles": {{(DimBlockedTiles ? "true" : "false")}} }""";

    /// <summary>The saved settings; a missing or unreadable save, or a missing field, reads as off.</summary>
    public static GameSettings Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return default;
        try
        {
            using var doc = JsonDocument.Parse(json);
            bool Read(string name) => doc.RootElement.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
            return new GameSettings(Read("showPairsAvailable"), Read("dimBlockedTiles"));
        }
        catch (JsonException)
        {
            return default;
        }
    }
}
