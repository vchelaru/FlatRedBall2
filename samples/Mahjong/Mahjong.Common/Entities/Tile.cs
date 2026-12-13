using FlatRedBall.Glue.StateInterpolation;
using FlatRedBall2;
using FlatRedBall2.Rendering;
using FlatRedBall2.Tweening;
using Mahjong.Rendering;

namespace Mahjong.Entities;

/// <summary>
/// One tile on the board. Its position is the tile body's top-left corner in world space. Drawn as four
/// sprites from the <see cref="TileAtlas"/>, back to front: body, face, outline, blocked dim.
/// </summary>
public class Tile : Entity
{
    private Tweener? _removeTween;
    private readonly Sprite _body = new();
    private readonly Sprite _face = new();
    private readonly Sprite _highlight = new();
    private readonly Sprite _dim = new();
    private TileAtlasLayout _layout = null!;
    private int _kind;
    private TileLook _look;
    private bool _blocked;

    /// <summary>The four sprites, for <c>Camera.SnappedSprites</c>.</summary>
    public IEnumerable<Sprite> Sprites => [_body, _face, _highlight, _dim];

    /// <summary>Index into the <see cref="Logic.Board"/>. Set through <c>Create(t => t.Index = i)</c>.</summary>
    public int Index { get; set; }

    /// <summary>
    /// Layer for the selected/hinted/hovered outline, above the board so neighbors drawn later never cover it.
    /// Set after <see cref="Entity.Layer"/>, which moves every sprite, the outline included.
    /// </summary>
    public FlatRedBall2.Rendering.Layer? OutlineLayer
    {
        get => _highlight.Layer;
        set => _highlight.Layer = value;
    }

    public float RestX { get; set; }
    public float RestY { get; set; }

    public override void CustomInitialize()
    {
        // Z steps under 1 keep the four layers between this tile and the next one in draw order.
        float z = 0;
        foreach (var sprite in new[] { _body, _face, _highlight, _dim })
        {
            sprite.Z = z;
            z += 0.1f;
            Add(sprite);
        }
    }

    /// <summary>Points the sprites at <paramref name="atlas"/>, keeping the current kind and look.</summary>
    internal void UseAtlas(TileAtlas atlas)
    {
        _layout = atlas.Layout;
        var offset = atlas.SpriteOffset;
        foreach (var sprite in new[] { _body, _face, _highlight, _dim })
        {
            sprite.Texture = atlas.Texture;
            sprite.TextureScale = 1 / atlas.Layout.Scale;
            sprite.X = offset.X;
            sprite.Y = offset.Y;
        }
        _dim.SourceRectangle = _layout.GetCell(TileAtlasLayout.DimCell);
        SetKind(_kind);
        SetLook(_look, _blocked);
    }

    public void SetKind(int kind)
    {
        _kind = kind;
        _face.SourceRectangle = _layout.GetCell(TileAtlasLayout.FaceCell(kind));
    }

    public void SetLook(TileLook look, bool blocked)
    {
        (_look, _blocked) = (look, blocked);
        _body.SourceRectangle = _layout.GetCell(TileAtlasLayout.BodyCell(look));
        var highlight = TileAtlasLayout.HighlightCell(look);
        _highlight.IsVisible = highlight != null;
        if (highlight != null) _highlight.SourceRectangle = _layout.GetCell(highlight.Value);
        _dim.IsVisible = blocked;
    }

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
