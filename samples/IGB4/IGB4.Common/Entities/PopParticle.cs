using FlatRedBall2;
using IGB4.Components;

namespace IGB4.Entities;

/// <summary>A small ball-colored dot thrown out by a <see cref="PopEffect"/>; shrinks and fades, then destroys itself.</summary>
public class PopParticle : Entity
{
    private BallGum _visual = null!;
    private float _age;

    public int ColorIndex { get; set; }
    public float Lifetime { get; set; } = 0.35f;
    public float Size { get; set; } = 7f;

    public override void CustomInitialize()
    {
        _visual = new BallGum { BallColorCategoryState = (BallGum.BallColorCategory)ColorIndex };
        Add(_visual);
        Drag = 3f;
        UpdateVisual();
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

    private void UpdateVisual()
    {
        float remaining = 1f - _age / Lifetime;
        _visual.Visual.Width = Size * remaining;
        _visual.Visual.Height = Size * remaining;
        _visual.SetOpacity(remaining);
    }
}
