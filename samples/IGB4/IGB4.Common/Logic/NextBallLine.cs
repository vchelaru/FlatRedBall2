namespace IGB4.Logic;

/// <summary>Sizing for the next-ball line: waiting balls draw smaller, the loaded ball full size.</summary>
public static class NextBallLine
{
    /// <summary>
    /// Scale of the ball at <paramref name="index"/> in the queue while it slides one slot forward
    /// (<paramref name="slide"/> 0 to 1). Index 0 is the ball sliding into the shooter, so it grows.
    /// </summary>
    public static float ScaleAt(int index, float slide, float waitingScale)
    {
        float from = waitingScale;
        float to = index == 0 ? 1f : waitingScale;
        return from + (to - from) * slide;
    }

    /// <summary>Scale multiplier for a ball that just joined the line: 0 at <paramref name="age"/> 0, cubic ease-out to 1.</summary>
    public static float GrowIn(float age, float growSeconds)
    {
        if (growSeconds <= 0f) return 1f;
        float u = System.Math.Clamp(age / growSeconds, 0f, 1f);
        float remaining = 1f - u;
        return 1f - remaining * remaining * remaining;
    }
}

/// <summary>Score popup opacity: fully opaque until the last <c>fadeSeconds</c> of its life.</summary>
public static class PopupFade
{
    public static float Alpha(float age, float lifetime, float fadeSeconds)
    {
        float fadeStart = lifetime - fadeSeconds;
        if (age <= fadeStart || fadeSeconds <= 0f) return age < lifetime ? 1f : 0f;
        float u = System.Math.Clamp((age - fadeStart) / fadeSeconds, 0f, 1f);
        return 1f - u * u;
    }
}
