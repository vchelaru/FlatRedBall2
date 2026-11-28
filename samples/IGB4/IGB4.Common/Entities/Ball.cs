using FlatRedBall2;
using IGB4.Components;

namespace IGB4.Entities;

/// <summary>
/// Visual for a ball in the grid, in flight, or waiting in the next-ball line. The simulation owns
/// where it is; this only draws it, with the visual-only breathing scale and sparkle glints.
/// </summary>
public class Ball : Entity
{
    private const float GlintSeconds = 0.45f;
    private float _glintAge = -1f;

    internal BallGum Visual { get; private set; } = null!;

    /// <summary>Drawn radius before <see cref="Scale"/>; smaller than the collision radius so balls don't touch.</summary>
    public float VisualRadius { get; set; } = 18.6f;

    /// <summary>Visual-only scale, such as the breathing wave.</summary>
    public float Scale { get; set; } = 1f;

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
        Add(Visual);
    }

    public void StartGlint() => _glintAge = 0f;

    public override void CustomActivity(FrameTime time)
    {
        float diameter = VisualRadius * 2f * Scale;
        Visual.Visual.Width = diameter;
        Visual.Visual.Height = diameter;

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
