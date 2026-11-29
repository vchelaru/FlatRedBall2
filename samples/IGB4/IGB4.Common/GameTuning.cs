using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Xna.Framework;

namespace IGB4;

/// <summary>Designer-tunable gameplay values, read from <c>Content/igb4.tuning.json</c>.</summary>
public sealed class GameTuning
{
    public const string ContentPath = "Content/igb4.tuning.json";

    /// <summary>Fixed simulation step, so the game plays the same at any frame rate.</summary>
    public float SimulationStepSeconds { get; set; } = 1f / 60f;

    public int GridWidth { get; set; } = 12;

    /// <summary>Collision radius; half the spacing between neighboring ball centers.</summary>
    public float BallRadius { get; set; } = 20f;

    /// <summary>Drawn radius as a fraction of <see cref="BallRadius"/>, leaving a gap between balls.</summary>
    public float BallVisualScale { get; set; } = 0.93f;

    public float GlintsPerSecond { get; set; } = 3f;

    public int StartRows { get; set; } = 8;
    public int BufferRows { get; set; } = 3;
    public int ColorCount { get; set; } = 5;

    public float ShooterRadius { get; set; } = 32f;
    public float ShotSpeed { get; set; } = 900f;
    public float FireCooldownSeconds { get; set; } = 0.35f;
    public float AimClampDegrees { get; set; } = 10f;
    public float AimTurnDegreesPerSecond { get; set; } = 110f;

    /// <summary>Mouse aim sensitivity while the mouse is held in the window (desktop play).</summary>
    public float MouseAimDegreesPerPixel { get; set; } = 0.2f;
    public float AimGuideLength { get; set; } = 420f;
    public float AimGuideDotSpacing { get; set; } = 18f;
    public int NextBallCount { get; set; } = 2;
    public float NextBallSpacing { get; set; } = 35f;

    /// <summary>Drawn size of waiting balls relative to a grid ball. The loaded ball grows to full size as it slides in.</summary>
    public float NextBallScale { get; set; } = 0.75f;

    /// <summary>Vertical offset of the waiting balls from the shooter; negative is lower.</summary>
    public float NextBallOffsetY { get; set; } = -20f;

    /// <summary>A ball joining the back of the line grows from nothing to full size over this time.</summary>
    public float NextBallGrowSeconds { get; set; } = 0.2f;

    public float ScrollStartSpeed { get; set; } = 4f;
    public float ScrollRampPerSecond { get; set; } = 0.065f;
    public float ScrollMaxSpeed { get; set; } = 25f;
    public float ScrollBoostSpeed { get; set; } = 140f;
    public float ScrollBoostAcceleration { get; set; } = 220f;

    public int BallBaseValue { get; set; } = 10;

    public float PopFirstGapSeconds { get; set; } = 0.07f;
    public float PopGapShrink { get; set; } = 0.85f;
    public float PopMinGapSeconds { get; set; } = 0.012f;
    public float PopDurationSeconds { get; set; } = 0.12f;
    public float PopGrowScale { get; set; } = 0.35f;
    public int PopParticleCount { get; set; } = 7;
    public float PopParticleLifeSeconds { get; set; } = 0.35f;
    public float PopParticleSpeed { get; set; } = 140f;

    public float ScorePopupSeconds { get; set; } = 1.8f;

    /// <summary>The popup scales from <see cref="ScorePopupStartScale"/> to full size with an elastic ease-out over this time.</summary>
    public float ScorePopupScaleInSeconds { get; set; } = 1.0f;
    public float ScorePopupStartScale { get; set; } = 0.3f;

    /// <summary>The popup fades out over the last this-many seconds of its life.</summary>
    public float ScorePopupFadeSeconds { get; set; } = 0.4f;
    public float ScorePopupRise { get; set; } = 40f;

    /// <summary>Vertical gap between popups that are on screen at the same time.</summary>
    public float ScorePopupStackSpacing { get; set; } = 24f;

    public float OverlayInputDelaySeconds { get; set; } = 0.6f;

    public static GameTuning Load()
    {
        try
        {
            using var stream = TitleContainer.OpenStream(ContentPath);
            return JsonSerializer.Deserialize(stream, GameTuningJsonContext.Default.GameTuning) ?? new GameTuning();
        }
        catch (Exception exception) when (exception is IOException or JsonException)
        {
            System.Diagnostics.Debug.WriteLine($"IGB4: using default tuning, {ContentPath} failed to load: {exception.Message}");
            return new GameTuning();
        }
    }
}

[JsonSourceGenerationOptions(ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true)]
[JsonSerializable(typeof(GameTuning))]
internal partial class GameTuningJsonContext : JsonSerializerContext;
