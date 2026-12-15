using System.Text.Json;
using System.Text.Json.Serialization;
using FlatRedBall2.IO;

namespace Mahjong;

/// <summary>Values the human tunes in <c>Content/Data/tuning.json</c>. See that file for units.</summary>
public sealed class Tuning
{
    public const string Path = "Content/Data/tuning.json";

    public float BoardWidth { get; set; } = 660;
    public float BoardMaxHeight { get; set; } = 900;
    public float TileAspect { get; set; } = 1.12f;
    public float TileGap { get; set; }
    public float LayerLiftRatio { get; set; } = 0.12f;
    public float LayerShadeStep { get; set; } = 0.05f;
    public float BoardOffsetY { get; set; }
    public int BlockedDimAlpha { get; set; } = 64;
    public float MatchSeconds { get; set; } = 0.42f;
    public float ShakeSeconds { get; set; } = 0.3f;
    public float ShakeAmplitude { get; set; } = 8;
    public float MessageSeconds { get; set; } = 2;
    public Rendering.HudInsets PortraitHud { get; set; } = new(0, 165, 0, 215);
    public Rendering.HudInsets LandscapeHud { get; set; } = new(133, 130, 133, 0);
    public float ReadableTilePoints { get; set; } = 30;
    public float BoardMargin { get; set; } = 30;
    public float MaxZoomTilePoints { get; set; } = 240;
    public float StartZoomTilePoints { get; set; } = 52;
    public float WheelZoomStep { get; set; } = 1.15f;
    public float TapSlopPoints { get; set; } = 10;


    public static Tuning Load()
    {
        using var reader = new StreamReader(TitleContent.OpenStream(Path));
        return JsonSerializer.Deserialize(reader.ReadToEnd(), TuningJsonContext.Default.Tuning) ?? new Tuning();
    }
}

// Source-generated: reflection serialization is disabled on WebAssembly.
[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true)]
[JsonSerializable(typeof(Tuning))]
internal partial class TuningJsonContext : JsonSerializerContext;
