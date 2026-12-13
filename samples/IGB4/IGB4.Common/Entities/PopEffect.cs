using FlatRedBall2;
using FlatRedBall2.Rendering;
using IGB4.Visuals;

namespace IGB4.Entities;

/// <summary>
/// Visual-only stand-in for a removed ball: waits <see cref="Delay"/>, bursts particles, then grows
/// and fades out. Has no collision; the real ball is already gone from the grid.
/// </summary>
public class PopEffect : Entity
{
    private Sprite _sprite = null!;
    private float _elapsed;
    private bool _burst;
    private float _scale = 1f;

    public float Delay { get; set; }
    public float Radius { get; set; } = 20f;
    public int ColorIndex { get; set; }
    public BallAtlas Atlas { get; set; } = null!;
    public GameTuning Tuning { get; set; } = new();

    public override void CustomInitialize()
    {
        _sprite = new Sprite { Texture = Atlas.Texture, TextureScale = null };
        Add(_sprite);
        RefreshAtlas();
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
        _sprite.Alpha = 1f - t;
    }

    /// <summary>Re-reads cell and size after the atlas re-renders at a new scale.</summary>
    public void RefreshAtlas()
    {
        _sprite.SourceRectangle = Atlas.ColorCell(ColorIndex);
        SetScale(_scale);
    }

    private void SetScale(float scale)
    {
        _scale = scale;
        float size = Atlas.Layout.SpriteSize(Radius * 2f * scale);
        _sprite.Width = size;
        _sprite.Height = size;
    }

    private void SpawnParticles()
    {
        var factory = Engine.GetFactory<PopParticle>();
        for (int i = 0; i < Tuning.PopParticleCount; i++)
        {
            var particle = factory.Create(p =>
            {
                p.ColorIndex = ColorIndex;
                p.Atlas = Atlas;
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
