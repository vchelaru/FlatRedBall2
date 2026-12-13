using FlatRedBall.Glue.StateInterpolation;
using FlatRedBall2;
using FlatRedBall2.Tweening;
using Mahjong.Components;

namespace Mahjong.Entities;

/// <summary>One tile on the board. Its position is the tile body's top-left corner in world space.</summary>
public class Tile : Entity
{
    private Tweener? _removeTween;

    internal TileGum Visual { get; } = new();

    /// <summary>Index into the <see cref="Logic.Board"/>. Set through <c>Create(t => t.Index = i)</c>.</summary>
    public int Index { get; set; }

    public float RestX { get; set; }
    public float RestY { get; set; }

    public override void CustomInitialize() => Add(Visual);

    public void Shake(Tuning tuning) =>
        this.Bump(v => X = v, RestX, tuning.ShakeAmplitude, TimeSpan.FromSeconds(tuning.ShakeSeconds));

    public void PlayRemove(Tuning tuning)
    {
        _removeTween = this.Tween(v => Y = v, RestY, RestY + tuning.MatchLift, TimeSpan.FromSeconds(tuning.MatchSeconds));
        _removeTween.Ended += () => IsVisible = false;
    }

    /// <summary>Shows the tile at rest again, cancelling a removal still in flight (undo).</summary>
    public void Restore()
    {
        _removeTween?.Stop();
        _removeTween = null;
        X = RestX;
        Y = RestY;
        IsVisible = true;
    }
}
