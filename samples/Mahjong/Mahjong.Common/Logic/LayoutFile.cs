using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mahjong.Logic;

public sealed record Layout(string Name, IReadOnlyList<TilePosition> Positions);

/// <summary>Reads layout JSON: <c>{ "name": "...", "tiles": [ { "x": 0, "y": 0, "layer": 0 }, ... ] }</c>.</summary>
public static class LayoutFile
{
    public static Layout Parse(string json)
    {
        var dto = JsonSerializer.Deserialize(json, LayoutJsonContext.Default.LayoutDto)
            ?? throw new InvalidDataException("Layout JSON is empty.");
        return new Layout(dto.Name, dto.Tiles.Select(t => new TilePosition(t.X, t.Y, t.Layer)).ToList());
    }
}

internal sealed class LayoutDto
{
    public string Name { get; set; } = "";
    public List<TileDto> Tiles { get; set; } = [];
}

internal sealed class TileDto
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Layer { get; set; }
}

// Source-generated: reflection serialization is disabled on WebAssembly.
[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true)]
[JsonSerializable(typeof(LayoutDto))]
internal partial class LayoutJsonContext : JsonSerializerContext;
