using FlatRedBall2;
using IGB4.Components;

namespace IGB4.Entities;

/// <summary>
/// Visual for a ball in the grid, in flight, or waiting in the next-ball line. The simulation owns
/// where it is; this only draws it, with visual-only sparkle glints.
/// </summary>
public class Ball : Entity
{
    private const float GlintSeconds = 0.45f;
    private float _glintAge = -1f;

    internal BallGum Visual { get; private set; } = null!;

    /// <summary>Drawn radius before <see cref="Scale"/>; smaller than the collision radius so balls don't touch.</summary>
    // Applied on set, not in CustomActivity: the screen sets this after entity activity has run, so
    // a deferred apply would draw one frame at the old (or authored) size.
    public float VisualRadius
    {
        get => _visualRadius;
        set
        {
            _visualRadius = value;
            if (Visual == null) return;
            Visual.Visual.Width = value * 2f;
            Visual.Visual.Height = value * 2f;
        }
    }
    private float _visualRadius = 18.6f;

    /// <summary>Palette index, 0 to 4. Also picks the visual's color state.</summary>
    public int ColorIndex
    {
        get => _colorIndex;
        set
        {
            _colorIndex = value;
            Visual.BallColorCategoryState = (BallGum.BallColorCategory)value;
        }
    }
    private int _colorIndex;

    public override void CustomInitialize()
    {
        Visual = new BallGum();
        VisualRadius = _visualRadius;
        Add(Visual);
    }

    public void StartGlint() => _glintAge = 0f;

    public override void CustomActivity(FrameTime time)
    {
        if (_glintAge < 0f) return;
        _glintAge += time.DeltaSeconds;
        float t = _glintAge / GlintSeconds;
        Visual.Sparkle.Visible = t < 1f;
        if (t >= 1f)
        {
            _glintAge = -1f;
            return;
        }
        float size = 22f * MathF.Sin(t * MathF.PI);
        Visual.Sparkle.Width = size;
        Visual.Sparkle.Height = size;
    }
}
