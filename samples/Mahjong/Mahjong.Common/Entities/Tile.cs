using FlatRedBall.Glue.StateInterpolation;
using FlatRedBall2;
using FlatRedBall2.Rendering;
using FlatRedBall2.Tweening;
using Mahjong.Rendering;
using Microsoft.Xna.Framework;

namespace Mahjong.Entities;

/// <summary>
/// One tile on the board. Its position is the tile body's top-left corner in world space. Drawn from the
/// <see cref="TileAtlas"/> as body, face and blocked dim sprites, plus an outline traced around the tile's
/// visible part from pieces of the atlas highlight cell (see <see cref="SetLook"/>).
/// </summary>
public class Tile : Entity
{
    // Enough for a tile rect cut by a few neighbors: up to 12 edges and the 4 rounded corners.
    private const int OutlinePieceCount = 16;

    private static readonly MatchAnimation.TilePose AtRest = new(0, 1, 1);

    private Tweener? _removeTween;
    private MatchAnimation.TilePose _pose = AtRest;
    // Board and outline layers while a removal has moved the tile to the removing layer.
    private (Layer? Board, Layer? Outline)? _restLayers;
    private readonly Sprite _body = new();
    private readonly Sprite _face = new();
    private readonly Sprite _dim = new();
    private readonly Sprite[] _outline = Enumerable.Range(0, OutlinePieceCount).Select(_ => new Sprite()).ToArray();
    private TileAtlas _atlas = null!;
    private int _kind;
    private TileLook _look;
    private bool _blocked;
    private IReadOnlyList<OutlineEdge> _edges = [];

    /// <summary>Every sprite, for <c>Camera.SnappedSprites</c>.</summary>
    public IEnumerable<Sprite> Sprites => _outline.Prepend(_dim).Prepend(_face).Prepend(_body);

    /// <summary>Index into the <see cref="Logic.Board"/>. Set through <c>Create(t => t.Index = i)</c>.</summary>
    public int Index { get; set; }

    /// <summary>
    /// Layer for the selected/hinted/hovered outline, above the board so it draws over neighbors. Set after
    /// <see cref="Entity.Layer"/>, which moves every sprite, the outline included.
    /// </summary>
    public Layer? OutlineLayer
    {
        get => _outline[0].Layer;
        set { foreach (var piece in _outline) piece.Layer = value; }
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
        foreach (var piece in _outline) piece.Z = 0.2f;
    }

    /// <summary>Points the sprites at <paramref name="atlas"/>, keeping the current kind and look.</summary>
    internal void UseAtlas(TileAtlas atlas)
    {
        _atlas = atlas;
        foreach (var sprite in new[] { _body, _face, _dim }) sprite.Texture = atlas.Texture;
        ApplyPose();
        foreach (var piece in _outline)
        {
            piece.Texture = atlas.Texture;
            piece.TextureScale = null;
        }
        _dim.SourceRectangle = atlas.Layout.GetCell(TileAtlasLayout.DimCell);
        SetKind(_kind);
        SetLook(_look, _blocked, _edges);
    }

    public void SetKind(int kind)
    {
        _kind = kind;
        _face.SourceRectangle = _atlas.Layout.GetCell(TileAtlasLayout.FaceCell(kind));
    }

    /// <param name="edges">
    /// The outline of the tile's visible part (<see cref="VisibleOutline"/>) in tile-local units: origin at the
    /// tile's top-left, Y up. Only drawn when <paramref name="look"/> has an outline.
    /// </param>
    public void SetLook(TileLook look, bool blocked, IReadOnlyList<OutlineEdge> edges)
    {
        (_look, _blocked, _edges) = (look, blocked, edges);
        _body.SourceRectangle = _atlas.Layout.GetCell(TileAtlasLayout.BodyCell(look));
        _dim.IsVisible = blocked;
        var cell = TileAtlasLayout.HighlightCell(look);
        int used = cell == null ? 0 : PlaceOutline(_atlas.Layout.GetCell(cell.Value), edges);
        for (int i = used; i < _outline.Length; i++) _outline[i].IsVisible = false;
    }

    // Lays the outline pieces along the edges: each straight edge stretches a thin slice of the highlight cell's
    // matching side; each tile corner still visible gets that corner of the cell, keeping it rounded.
    private int PlaceOutline(Rectangle cell, IReadOnlyList<OutlineEdge> edges)
    {
        float w = _atlas.TileWidth, h = _atlas.TileVisualHeight, r = _atlas.OutlineCornerRadius, s = _atlas.Layout.Scale;
        // Tile-local point (Y up from the top-left) to texture pixels inside the cell.
        int Px(float x) => cell.X + (int)MathF.Round((TileAtlas.PadLeft + x) * s);
        int Py(float y) => cell.Y + (int)MathF.Round((TileAtlas.PadTop - y) * s);
        int used = 0;
        void Piece(float left, float top, float width, float height, Rectangle source)
        {
            if (used == _outline.Length || width <= 0 || height <= 0) return;
            var p = _outline[used++];
            p.SourceRectangle = source;
            p.Width = width;
            p.Height = height;
            p.X = left + width / 2;
            p.Y = top - height / 2;
            p.IsVisible = true;
        }

        (float X, float Y)[] corners = [(0, 0), (w, 0), (0, -h), (w, -h)];
        var kept = corners.Where(c => edges.Any(e => (e.X1 == c.X && e.Y1 == c.Y) || (e.X2 == c.X && e.Y2 == c.Y))).ToList();
        foreach (var (cx, cy) in kept)
        {
            float left = cx == 0 ? 0 : w - r, top = cy == 0 ? 0 : -h + r;
            Piece(left, top, r, r, new Rectangle(Px(left), Py(top), Px(left + r) - Px(left), Py(top - r) - Py(top)));
        }
        bool IsKept(float x, float y) => kept.Contains((x, y));

        int midX = Px(w / 2), midY = Py(-h / 2);
        foreach (var e in edges)
        {
            if (e.IsHorizontal)
            {
                float x1 = e.X1 + (IsKept(e.X1, e.Y1) ? r : 0), x2 = e.X2 - (IsKept(e.X2, e.Y2) ? r : 0);
                // Inside below the edge (a top edge) samples the cell's top side, inside above its bottom side.
                float sideTop = e.Inside == OutlineSide.Down ? 0 : -h + r;
                float top = e.Inside == OutlineSide.Down ? e.Y1 : e.Y1 + r;
                Piece(x1, top, x2 - x1, r, new Rectangle(midX, Py(sideTop), 1, Py(sideTop - r) - Py(sideTop)));
            }
            else
            {
                float y1 = e.Y1 + (IsKept(e.X1, e.Y1) ? r : 0), y2 = e.Y2 - (IsKept(e.X2, e.Y2) ? r : 0);
                float sideLeft = e.Inside == OutlineSide.Right ? 0 : w - r;
                float left = e.Inside == OutlineSide.Right ? e.X1 : e.X1 - r;
                Piece(left, y2, r, y2 - y1, new Rectangle(Px(sideLeft), midY, Px(sideLeft + r) - Px(sideLeft), 1));
            }
        }
        return used;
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
        foreach (var piece in _outline) piece.IsVisible = false;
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
