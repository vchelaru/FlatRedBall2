using FlatRedBall2;
using FlatRedBall2.Rendering;
using IGB4.Visuals;

namespace IGB4.Entities;

/// <summary>A small ball-colored dot thrown out by a <see cref="PopEffect"/>; shrinks and fades, then destroys itself.</summary>
public class PopParticle : Entity
{
    private Sprite _sprite = null!;
    private float _age;

    public int ColorIndex { get; set; }
    public BallAtlas Atlas { get; set; } = null!;
    public float Lifetime { get; set; } = 0.35f;
    public float Size { get; set; } = 7f;

    public override void CustomInitialize()
    {
        _sprite = new Sprite { Texture = Atlas.Texture, TextureScale = null };
        Add(_sprite);
        Drag = 3f;
        RefreshAtlas();
    }

    public override void CustomActivity(FrameTime time)
    {
        _age += time.DeltaSeconds;
        if (_age >= Lifetime)
        {
            Destroy();
            return;
        }
        UpdateVisual();
    }

    /// <summary>Re-reads cell and size after the atlas re-renders at a new scale.</summary>
    public void RefreshAtlas()
    {
        _sprite.SourceRectangle = Atlas.ColorCell(ColorIndex);
        UpdateVisual();
    }

    private void UpdateVisual()
    {
        float remaining = 1f - _age / Lifetime;
        float size = Atlas.Layout.SpriteSize(Size * remaining);
        _sprite.Width = size;
        _sprite.Height = size;
        _sprite.Alpha = remaining;
    }
}
