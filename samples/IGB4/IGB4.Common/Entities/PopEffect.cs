using FlatRedBall2;
using IGB4.Components;

namespace IGB4.Entities;

/// <summary>
/// Visual-only stand-in for a removed ball: waits <see cref="Delay"/>, bursts particles, then grows
/// and fades out. Has no collision; the real ball is already gone from the grid.
/// </summary>
public class PopEffect : Entity
{
    private BallGum _visual = null!;
    private float _elapsed;
    private bool _burst;

    public float Delay { get; set; }
    public float Radius { get; set; } = 20f;
    public int ColorIndex { get; set; }
    public GameTuning Tuning { get; set; } = new();

    public override void CustomInitialize()
    {
        _visual = new BallGum { BallColorCategoryState = (BallGum.BallColorCategory)ColorIndex };
        Add(_visual);
        SetScale(1f);
    }

    public override void CustomActivity(FrameTime time)
    {
        _elapsed += time.DeltaSeconds;
        float t = (_elapsed - Delay) / Tuning.PopDurationSeconds;
        if (t < 0f) return;

        if (!_burst)
        {
            _burst = true;
            SpawnParticles();
        }

        if (t >= 1f)
        {
            Destroy();
            return;
        }

        SetScale(1f + Tuning.PopGrowScale * t);
        _visual.SetOpacity((1f - t));
    }

    private void SetScale(float scale)
    {
        _visual.Visual.Width = Radius * 2f * scale;
        _visual.Visual.Height = Radius * 2f * scale;
    }

    private void SpawnParticles()
    {
        var factory = Engine.GetFactory<PopParticle>();
        for (int i = 0; i < Tuning.PopParticleCount; i++)
        {
            var particle = factory.Create(p =>
            {
                p.ColorIndex = ColorIndex;
                p.Lifetime = Tuning.PopParticleLifeSeconds;
                p.Size = Radius * 0.35f;
            });
            particle.X = X;
            particle.Y = Y;
            var velocity = Engine.Random.RadialVector2(Tuning.PopParticleSpeed * 0.6f, Tuning.PopParticleSpeed);
            particle.VelocityX = velocity.X;
            particle.VelocityY = velocity.Y;
        }
    }
}
