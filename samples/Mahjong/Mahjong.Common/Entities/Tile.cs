using FlatRedBall.Glue.StateInterpolation;
using FlatRedBall2;
using FlatRedBall2.Rendering;
using FlatRedBall2.Tweening;
using Gum.DataTypes;
using Gum.GueDeriving;
using Mahjong.Rendering;
using Microsoft.Xna.Framework;

namespace Mahjong.Entities;

/// <summary>
/// One tile on the board. Its position is the tile body's top-left corner in world space. Drawn from the
/// <see cref="TileAtlas"/> as body, face and blocked dim sprites, plus one outline rectangle over the face's
/// uncovered part (see <see cref="SetLook"/>).
/// </summary>
public class Tile : Entity
{
    private static readonly MatchAnimation.TilePose AtRest = new(0, 1, 1);

    private Tweener? _removeTween;
    private MatchAnimation.TilePose _pose = AtRest;
    // Board and outline layers while a removal has moved the tile to the removing layer.
    private (Layer? Board, Layer? Outline)? _restLayers;
    private readonly Sprite _body = new();
    private readonly Sprite _face = new();
    private readonly Sprite _dim = new();
    // The engine places the root at the tile's top-left; the rectangle sits inside it in Gum units (Y down).
    // HasEvents off: a container takes the cursor by default, and a hovered tile's outline would block its own tap.
    private readonly ContainerRuntime _outlineRoot = new() { Width = 0, Height = 0, Visible = false, HasEvents = false };
    private readonly RectangleRuntime _outline = new() { IsFilled = false };
    internal ContainerRuntime OutlineRoot => _outlineRoot;
    private Layer? _outlineLayer;
    private TileAtlas _atlas = null!;
    private int _kind;
    private TileLook _look;
    private bool _blocked;
    private OutlineBox? _box;

    /// <summary>Every sprite, for <c>Camera.SnappedSprites</c>.</summary>
    public IEnumerable<Sprite> Sprites => [_body, _face, _dim];

    /// <summary>Index into the <see cref="Logic.Board"/>. Set through <c>Create(t => t.Index = i)</c>.</summary>
    public int Index { get; set; }

    /// <summary>
    /// Layer for the selected/hinted/hovered outline, above the board. Set after <see cref="Entity.Layer"/>,
    /// which moves every visual, the outline included.
    /// </summary>
    public Layer? OutlineLayer
    {
        get => _outlineLayer;
        set
        {
            _outlineLayer = value;
            Remove(_outlineRoot);
            Add(_outlineRoot, value);
        }
    }

    public float RestX { get; set; }
    public float RestY { get; set; }

    public override void CustomInitialize()
    {
        // Z steps under 1 keep the layers between this tile and the next one in draw order.
        _body.Z = 0;
        _face.Z = 0.1f;
        _dim.Z = 0.3f;
        foreach (var sprite in Sprites)
        {
            Add(sprite);
        }
        _outline.WidthUnits = DimensionUnitType.Absolute;
        _outline.HeightUnits = DimensionUnitType.Absolute;
        _outlineRoot.Children.Add(_outline);
        Add(_outlineRoot);
    }

    /// <summary>Points the sprites at <paramref name="atlas"/>, keeping the current kind and look.</summary>
    internal void UseAtlas(TileAtlas atlas)
    {
        _atlas = atlas;
        foreach (var sprite in new[] { _body, _face, _dim }) sprite.Texture = atlas.Texture;
        ApplyPose();
        _dim.SourceRectangle = atlas.Layout.GetCell(TileAtlasLayout.DimCell);
        SetKind(_kind);
        SetLook(_look, _blocked, _box);
    }

    public void SetKind(int kind)
    {
        _kind = kind;
        _face.SourceRectangle = _atlas.Layout.GetCell(TileAtlasLayout.FaceCell(kind));
    }

    /// <param name="box">
    /// Where the outline goes (<see cref="OutlineBox"/>) in tile-local units: origin at the tile's top-left, Y up.
    /// Only drawn when <paramref name="look"/> has an outline.
    /// </param>
    public void SetLook(TileLook look, bool blocked, OutlineBox? box)
    {
        (_look, _blocked, _box) = (look, blocked, box);
        _body.SourceRectangle = _atlas.Layout.GetCell(TileAtlasLayout.BodyCell(look));
        _dim.IsVisible = blocked;
        var style = _atlas.OutlineStyle(look);
        _outlineRoot.Visible = style != null && box != null;
        if (style is not var (color, width) || box is not { } b) return;
        _outline.StrokeColor = color;
        _outline.StrokeWidth = width;
        var r = b.Rect;
        (_outline.X, _outline.Y, _outline.Width, _outline.Height) = (r.Left, -r.Top, r.Right - r.Left, r.Top - r.Bottom);
        float radius = _atlas.OutlineCornerRadius;
        _outline.CornerRadius = radius;
        _outline.CustomRadiusTopLeft = b.TopLeft ? radius : 0;
        _outline.CustomRadiusTopRight = b.TopRight ? radius : 0;
        _outline.CustomRadiusBottomRight = b.BottomRight ? radius : 0;
        _outline.CustomRadiusBottomLeft = b.BottomLeft ? radius : 0;
    }

    public void Shake(Tuning tuning) =>
        this.Bump(v => X = v, RestX, tuning.ShakeAmplitude, TimeSpan.FromSeconds(tuning.ShakeSeconds));

    /// <summary>
    /// Plays the <see cref="MatchAnimation"/> removal on <paramref name="layer"/>, which must draw above the
    /// outline layer so no highlight shows over the vanishing tile. <paramref name="meetOffset"/> is how far
    /// the tile flies (world units), from <see cref="MatchAnimation.MeetTarget"/>.
    /// </summary>
    public void PlayRemove(float seconds, Layer layer, System.Numerics.Vector2 meetOffset)
    {
        _restLayers ??= (Layer, OutlineLayer);
        _outlineRoot.Visible = false;
        Layer = layer;
        _removeTween = this.Tween(t =>
        {
            _pose = MatchAnimation.TileAt(t);
            X = RestX + meetOffset.X * _pose.Travel;
            Y = RestY + meetOffset.Y * _pose.Travel;
            ApplyPose();
        }, 0f, 1f, TimeSpan.FromSeconds(seconds));
        _removeTween.Ended += () => IsVisible = false;
    }

    /// <summary>Shows the tile at rest again, cancelling a removal still in flight (undo).</summary>
    public void Restore()
    {
        _removeTween?.Stop();
        _removeTween = null;
        if (_restLayers is var (layer, outlineLayer))
        {
            Layer = layer;
            OutlineLayer = outlineLayer;
            _restLayers = null;
        }
        _pose = AtRest;
        ApplyPose();
        X = RestX;
        Y = RestY;
        IsVisible = true;
    }

    /// <summary>Brightness tint of the body and face (1 = none); lower layers are darker so height reads at a glance.</summary>
    public float Shade
    {
        set
        {
            byte v = (byte)MathF.Round(Math.Clamp(value, 0, 1) * 255);
            _body.Color = _face.Color = new Color(v, v, v);
        }
    }

    // Scales the body, face and dim about the tile's center and fades them together.
    private void ApplyPose()
    {
        if (_atlas == null) return;
        var offset = _atlas.SpriteOffset;
        float cx = _atlas.TileWidth / 2, cy = -_atlas.TileVisualHeight / 2, s = _pose.Scale;
        foreach (var sprite in new[] { _body, _face, _dim })
        {
            sprite.TextureScale = s / _atlas.Layout.Scale;
            sprite.X = cx + (offset.X - cx) * s;
            sprite.Y = cy + (offset.Y - cy) * s;
            sprite.Alpha = _pose.Alpha;
        }
    }
}
