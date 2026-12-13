using System.Numerics;

namespace Mahjong.Rendering;

/// <summary>
/// The matched-pair removal, as curves over normalized time (0 = the match, 1 = the tiles are gone; the
/// burst runs past 1). Tiles grow a little (anticipation), fly toward each other with ease-in until they
/// touch, then shrink and fade while the burst flares where they meet.
/// </summary>
public static class MatchAnimation
{
    public const float AnticipationEnd = 0.15f;
    public const float MeetTime = 0.75f;
    public const float BurstEnd = MeetTime + 0.85f;
    public const float AnticipationScale = 1.1f;
    /// <summary>Tile scale when the pair meets; <see cref="MeetTarget"/> keeps them edge to edge at this size.</summary>
    public const float MeetScale = 0.9f;
    public const float EndScale = 0.45f;
    /// <summary>How far the sparkles fly from the meeting point, in tile widths.</summary>
    public const float SparkleReach = 1.1f;

    /// <param name="Travel">0 at rest, 1 at the meet target.</param>
    public readonly record struct TilePose(float Travel, float Scale, float Alpha);

    /// <param name="SparkleDistance">Fraction of <see cref="SparkleReach"/> the sparkles have flown.</param>
    public readonly record struct BurstPose(bool Visible, float GlowScale, float GlowAlpha, float SparkleDistance, float SparkleScale, float SparkleAlpha);

    public static TilePose TileAt(float t)
    {
        if (t <= AnticipationEnd)
        {
            float u = OutQuad(Phase(t, 0, AnticipationEnd));
            return new TilePose(0, Lerp(1, AnticipationScale, u), 1);
        }
        if (t <= MeetTime)
        {
            float u = Phase(t, AnticipationEnd, MeetTime);
            return new TilePose(u * u, Lerp(AnticipationScale, MeetScale, u), 1);
        }
        float f = Phase(t, MeetTime, 1);
        return new TilePose(1, Lerp(MeetScale, EndScale, OutQuad(f)), 1 - f);
    }

    public static BurstPose BurstAt(float t)
    {
        if (t <= MeetTime || t >= BurstEnd) return default;
        float u = Phase(t, MeetTime, BurstEnd);
        float fade = 1 - u;
        return new BurstPose(true,
            GlowScale: Lerp(0.3f, 1.6f, OutQuad(Math.Min(1, u * 2))),
            GlowAlpha: fade,
            SparkleDistance: OutQuad(u),
            SparkleScale: Lerp(1, 0.3f, u),
            SparkleAlpha: Math.Min(1, fade * 2));
    }

    /// <summary>
    /// Where a tile centered at <paramref name="rest"/> flies to meet its partner at <paramref name="other"/>:
    /// short of the midpoint by half its size along the line between them, so the pair ends edge to edge.
    /// Tiles already touching stay put.
    /// </summary>
    public static Vector2 MeetTarget(Vector2 rest, Vector2 other, float tileWidth, float tileHeight)
    {
        var mid = (rest + other) / 2;
        var away = rest - mid;
        float distance = away.Length();
        if (distance == 0) return rest;
        var dir = away / distance;
        // Distance from a rect's center to its edge along dir.
        float edge = Math.Min(
            dir.X == 0 ? float.MaxValue : tileWidth / 2 / Math.Abs(dir.X),
            dir.Y == 0 ? float.MaxValue : tileHeight / 2 / Math.Abs(dir.Y));
        return mid + dir * Math.Min(distance, edge * MeetScale);
    }

    private static float Phase(float t, float start, float end) => Math.Clamp((t - start) / (end - start), 0, 1);
    private static float Lerp(float a, float b, float u) => a + (b - a) * u;
    private static float OutQuad(float u) => 1 - (1 - u) * (1 - u);
}
