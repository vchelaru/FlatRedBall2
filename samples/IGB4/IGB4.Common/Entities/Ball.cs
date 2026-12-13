using System.Numerics;
using FlatRedBall2;
using FlatRedBall2.Rendering;
using IGB4.Visuals;

namespace IGB4.Entities;

/// <summary>
/// Visual for a ball in the grid, in flight, or waiting in the next-ball line. The simulation owns
/// where it is; this only draws it, with visual-only sparkle glints.
/// </summary>
public class Ball : Entity
{
    private const float GlintSeconds = 0.45f;
    private const float GlintMaxSize = 22f;
    private float _glintAge = -1f;
    private Sprite _sprite = null!;
    private Sprite _glint = null!;

    /// <summary>Set through <c>Create</c>'s configure callback; read in <see cref="CustomInitialize"/>.</summary>
    public BallAtlas Atlas { get; set; } = null!;

    /// <summary>Drawn radius; smaller than the collision radius so balls don't touch.</summary>
    // Applied on set, not in CustomActivity: the screen sets this after entity activity has run, so
    // a deferred apply would draw one frame at the old size.
    public float VisualRadius
    {
        get => _visualRadius;
        set
        {
            _visualRadius = value;
            if (_sprite == null) return;
            float size = Atlas.Layout.SpriteSize(value * 2f);
            _sprite.Width = size;
            _sprite.Height = size;
        }
    }
    private float _visualRadius = 18.6f;

    /// <summary>Palette index, 0 to 4. Also picks the atlas cell.</summary>
    public int ColorIndex
    {
        get => _colorIndex;
        set
        {
            _colorIndex = value;
            _sprite.SourceRectangle = Atlas.ColorCell(value);
        }
    }
    private int _colorIndex;

    public override void CustomInitialize()
    {
        _sprite = new Sprite { Texture = Atlas.Texture, TextureScale = null };
        Add(_sprite);
        // Not pixel-snapped: hex rows sit at different sub-pixel offsets, so per-sprite rounding steps
        // each row on a different frame while the grid scrolls. Linear filtering over the atlas
        // padding draws them at their true sub-pixel position instead.
        _glint = new Sprite
        {
            Texture = Atlas.Texture,
            TextureScale = null,
            IsVisible = false,
            // Above neighboring balls: the glint pokes slightly past this ball's edge.
            Z = 0.1f,
        };
        Add(_glint);
        RefreshAtlas();
    }

    /// <summary>Re-reads cell and size after the atlas re-renders at a new scale.</summary>
    public void RefreshAtlas()
    {
        VisualRadius = _visualRadius;
        ColorIndex = _colorIndex;
        _glint.SourceRectangle = Atlas.Layout.Cell(Atlas.GlintCell);
    }

    public void StartGlint() => _glintAge = 0f;

    /// <summary>
    /// Keeps the sides of a grid ball crisp: draws its atlas cell one texel per screen pixel and
    /// shifts the drawn ball (not the entity) by under a pixel so its left edge lands on a whole
    /// screen pixel. Only for balls that never move horizontally: a moving ball snapped this way
    /// would step instead of glide. Call every frame after setting X.
    /// </summary>
    public void SnapDrawnX(Camera camera)
    {
        float pixelsPerUnitX = camera.WorldToScreen(new Vector2(1f, 0f)).X - camera.WorldToScreen(Vector2.Zero).X;
        if (pixelsPerUnitX <= 0f) return;
        // The cell was rendered at the on-screen size rounded to whole pixels; drawing it at exactly
        // that size avoids a sub-pixel stretch that softens every edge.
        float cellPixels = _sprite.SourceRectangle!.Value.Width;
        _sprite.Width = cellPixels / pixelsPerUnitX;
        _sprite.Height = cellPixels / camera.PixelsPerUnit;
        float centerPixels = camera.WorldToScreen(new Vector2(X, Y)).X;
        float offsetPixels = PixelSnap.LeftEdgeOffset(centerPixels, _sprite.Width / 2f * pixelsPerUnitX);
        _sprite.X = offsetPixels / pixelsPerUnitX;
    }

    public override void CustomActivity(FrameTime time)
    {
        if (_glintAge < 0f) return;
        _glintAge += time.DeltaSeconds;
        float t = _glintAge / GlintSeconds;
        _glint.IsVisible = t < 1f;
        if (t >= 1f)
        {
            _glintAge = -1f;
            return;
        }
        // Up and left of center, where BallGum's Sparkle sits (30% across, 26% down).
        float diameter = _visualRadius * 2f;
        _glint.X = -0.2f * diameter;
        _glint.Y = 0.24f * diameter;
        float size = Atlas.Layout.SpriteSize(GlintMaxSize * MathF.Sin(t * MathF.PI));
        _glint.Width = size;
        _glint.Height = size;
    }
}
