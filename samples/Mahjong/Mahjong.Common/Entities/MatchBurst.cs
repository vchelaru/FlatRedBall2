using FlatRedBall2;
using FlatRedBall2.Math;
using FlatRedBall2.Rendering;
using FlatRedBall2.Tweening;
using Mahjong.Rendering;
using Microsoft.Xna.Framework;

namespace Mahjong.Entities;

/// <summary>
/// The flare where a matched pair meets: a soft glow and a ring of sparkles. Plays <see cref="MatchAnimation.BurstAt"/>
/// on the same timeline as the tiles (it stays hidden until they meet), then destroys itself.
/// </summary>
public class MatchBurst : Entity
{
    private const int SparkleCount = 8;
    private static readonly Color GlowColor = new(255, 236, 170);
    private static readonly Color SparkleColor = new(255, 200, 70);

    private readonly Sprite _glow = new();
    private readonly Sprite[] _sparkles = Enumerable.Range(0, SparkleCount).Select(_ => new Sprite()).ToArray();
    private float _tileWidth;

    public override void CustomInitialize()
    {
        var texture = SparkleTexture.Get(Engine.GraphicsDevice);
        _glow.SourceRectangle = SparkleTexture.GlowCell;
        _glow.Color = GlowColor;
        foreach (var star in _sparkles)
        {
            star.SourceRectangle = SparkleTexture.StarCell;
            star.Color = SparkleColor;
        }
        foreach (var sprite in _sparkles.Prepend(_glow))
        {
            sprite.Texture = texture;
            sprite.TextureScale = null;
            sprite.IsVisible = false;
            Add(sprite);
        }
        _glow.Z = 0;
        foreach (var star in _sparkles) star.Z = 0.1f;
    }

    /// <param name="seconds">Real length of normalized time 1 (the tiles' removal).</param>
    public void Play(float tileWidth, float seconds)
    {
        _tileWidth = tileWidth;
        var tween = this.Tween(Apply, 0f, MatchAnimation.BurstEnd, TimeSpan.FromSeconds(seconds * MatchAnimation.BurstEnd));
        tween.Ended += Destroy;
    }

    private void Apply(float t)
    {
        var pose = MatchAnimation.BurstAt(t);
        foreach (var sprite in _sparkles.Prepend(_glow)) sprite.IsVisible = pose.Visible;
        if (!pose.Visible) return;

        _glow.Width = _glow.Height = _tileWidth * 1.8f * pose.GlowScale;
        _glow.Alpha = pose.GlowAlpha;
        float reach = _tileWidth * MatchAnimation.SparkleReach * pose.SparkleDistance;
        for (int i = 0; i < _sparkles.Length; i++)
        {
            var star = _sparkles[i];
            // Alternate long and short rays so the ring doesn't look stamped.
            float angle = MathF.Tau * i / _sparkles.Length + 0.3f;
            float r = reach * (i % 2 == 0 ? 1f : 0.65f);
            star.X = MathF.Cos(angle) * r;
            star.Y = MathF.Sin(angle) * r;
            star.Width = star.Height = _tileWidth * (i % 2 == 0 ? 0.8f : 0.55f) * pose.SparkleScale;
            star.Rotation = Angle.FromRadians(t * 2);
            star.Alpha = pose.SparkleAlpha;
        }
    }
}
