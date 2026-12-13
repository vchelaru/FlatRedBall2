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
        // Atlas cells match the on-screen ball size, so whole-pixel placement keeps them as sharp as the render.
        Engine.CurrentScreen.Camera.SnappedSprites.Add(_sprite);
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
