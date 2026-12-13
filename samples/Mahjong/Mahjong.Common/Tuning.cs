using System.Text.Json;
using System.Text.Json.Serialization;
using FlatRedBall2.IO;
using Color = Microsoft.Xna.Framework.Color;

namespace Mahjong;

/// <summary>Values the human tunes in <c>Content/Data/tuning.json</c>. See that file for units.</summary>
public sealed class Tuning
{
    public const string Path = "Content/Data/tuning.json";

    public float TileWidth { get; set; } = 100;
    public float TileHeight { get; set; } = 120;
    public float TileGap { get; set; } = 2;
    public float LayerOffsetXRatio { get; set; } = -0.0588f;
    public float LayerOffsetYRatio { get; set; } = 0.147f;
    public float BoardOffsetY { get; set; }
    public int BlockedDimAlpha { get; set; } = 64;
    public string IconColor { get; set; } = "#3D6B4F";
    public float MatchSeconds { get; set; } = 0.18f;
    public float MatchLift { get; set; } = 24;
    public float ShakeSeconds { get; set; } = 0.3f;
    public float ShakeAmplitude { get; set; } = 8;
    public float MessageSeconds { get; set; } = 2;

    public float LayerOffsetX => LayerOffsetXRatio * TileWidth;
    public float LayerOffsetY => LayerOffsetYRatio * TileWidth;
    public Color IconColorValue => ParseHex(IconColor);

    public static Tuning Load()
    {
        using var reader = new StreamReader(TitleContent.OpenStream(Path));
        return JsonSerializer.Deserialize(reader.ReadToEnd(), TuningJsonContext.Default.Tuning) ?? new Tuning();
    }

    /// <summary>Parses <c>#RRGGBB</c>.</summary>
    public static Color ParseHex(string hex)
    {
        var h = hex.TrimStart('#');
        return new Color(Convert.ToByte(h[..2], 16), Convert.ToByte(h[2..4], 16), Convert.ToByte(h[4..6], 16));
    }
}

// Source-generated: reflection serialization is disabled on WebAssembly.
[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true)]
[JsonSerializable(typeof(Tuning))]
internal partial class TuningJsonContext : JsonSerializerContext;
