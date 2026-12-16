using Gum.Wireframe;
using Mahjong.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using RenderingLibrary;
using RenderingLibrary.Graphics;

namespace Mahjong.Rendering;

/// <summary>
/// Renders the <see cref="TileGum"/> component once per face, body state, outline and the blocked dim into
/// one texture, so the board draws as plain sprites instead of thousands of Gum shapes a frame. Whatever
/// <see cref="TileFaces"/> and the Gum component draw is what lands in the atlas. Kept across screen
/// restarts; <see cref="Invalidate"/> forces a rebuild (content edits).
/// </summary>
internal sealed class TileAtlas
{
    // Room around the tile body for TileGum's drop shadow (offset 6,14, blur 10 in the Gum component).
    public const float PadLeft = 16, PadTop = 16, PadRight = 28, PadBottom = 36;
    // The XNA API exposes no device max texture size, so this is hard-coded. 4096 keeps the atlas 1:1 at max zoom
    // (2048 held tiles near 120 px, so max zoom upscaled them about 2x). WebGL2 promises only 2048, but
    // effectively every WebGL2 device reports at least 4096.
    private const int MaxTextureSize = 4096;

    private static TileAtlas? _cached;

    /// <summary>Atlas builds so far and their total time, for <see cref="Diagnostics.PerfScript"/>.</summary>
    public static int BakeCount { get; private set; }
    public static double BakeMilliseconds { get; private set; }

    private readonly (float Width, float Height, float Depth, int DimAlpha, float Scale) _key;

    public RenderTarget2D Texture { get; }
    public TileAtlasLayout Layout { get; }

    /// <summary>The tile visual's full height: the face plus the side band showing below it.</summary>
    public float TileVisualHeight { get; }

    public float TileWidth { get; }

    /// <summary>The face (top surface) size: the tile minus <see cref="Depth"/> each way; the slab behind it is the same size.</summary>
    public float FaceWidth { get; }
    public float FaceHeight { get; }

    /// <summary>How far the slab sits right of and below the face: the thickness shown on the right and bottom sides.</summary>
    public float Depth { get; }

    /// <summary>Corner radius of TileGum's Highlight outline, scaled to this tile.</summary>
    public float OutlineCornerRadius { get; }

    private readonly Dictionary<TileLook, (Color Color, float Width)> _outlineStyles = new();

    /// <summary>TileGum's Highlight stroke for <paramref name="look"/>, or null when the look has no outline.</summary>
    public (Color Color, float Width)? OutlineStyle(TileLook look) =>
        _outlineStyles.TryGetValue(look, out var style) ? style : null;

    private TileAtlas(GraphicsDevice device, float width, float height, float depth, int dimAlpha, float scale)
    {
        _key = (width, height, depth, dimAlpha, scale);
        var tile = new TileGum();
        // TileGum's corner radii, face highlight and drop shadow are authored for its default width; scale them to
        // this tile so every level's tiles have the same proportions. Outline stroke widths stay as authored, so
        // selection reads at any tile size.
        float k = width / tile.Width;
        foreach (var part in new[] { tile.Face, tile.Band, tile.Highlight, tile.Dim, tile.FaceHighlight })
            part.CornerRadius *= k;
        tile.FaceHighlight.X *= k;
        tile.FaceHighlight.Y *= k;
        tile.FaceHighlight.Height *= k;
        tile.Band.DropshadowOffsetX *= k;
        tile.Band.DropshadowOffsetY *= k;
        tile.Band.DropshadowBlur *= k;
        tile.Width = width;
        tile.Height = height;
        // One solid block: the face and everything drawn on it fill the tile minus the depth, and the slab is the
        // same size shifted right and down by the depth, so the sides show only on the right and bottom.
        float faceHighlightInset = (tile.FaceHighlight.Width - tile.Face.Width) * k;
        foreach (var part in new GraphicalUiElement[] { tile.Face, tile.FaceArt, tile.Highlight, tile.Dim, tile.Band })
        {
            part.Width = -depth;
            part.Height = -depth;
        }
        tile.FaceHighlight.Width = faceHighlightInset - depth;
        tile.Band.X = depth;
        tile.Band.Y = depth;
        TileVisualHeight = height;
        TileWidth = width;
        FaceWidth = width - depth;
        FaceHeight = height - depth;
        Depth = depth;
        OutlineCornerRadius = tile.Highlight.CornerRadius;
        Layout = CreateLayout(width, height, scale);
        Texture = new RenderTarget2D(device, Layout.TextureWidth, Layout.TextureHeight, mipMap: false,
            SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        Bake(device, tile, dimAlpha);
    }

    /// <summary>The cell grid for a tile of <paramref name="width"/> by <paramref name="height"/> world units plus its shadow room.</summary>
    public static TileAtlasLayout CreateLayout(float width, float height, float scale) =>
        new(width + PadLeft + PadRight, height + PadTop + PadBottom, scale, MaxTextureSize);

    /// <param name="scale">
    /// Texture pixels per world unit: the camera's pixels per unit, so sprites drawn pixel-snapped sample the
    /// atlas 1:1 and match what Gum would draw directly. Shrinks if the cells would not fit the texture.
    /// </param>
    /// <param name="depth">The block's side thickness; matches the board's layer lift so stacked tiles line up.</param>
    public static TileAtlas GetOrCreate(GraphicsDevice device, float width, float height, float depth, int dimAlpha, float scale)
    {
        if (_cached != null && _cached._key == (width, height, depth, dimAlpha, scale) && !_cached.Texture.IsContentLost)
            return _cached;
        _cached?.Texture.Dispose();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        _cached = new TileAtlas(device, width, height, depth, dimAlpha, scale);
        BakeCount++;
        BakeMilliseconds += watch.Elapsed.TotalMilliseconds;
        return _cached;
    }

    public static void Invalidate()
    {
        _cached?.Texture.Dispose();
        _cached = null;
    }

    /// <summary>Sprite offset from the tile's top-left corner (world units, Y up) to the cell center.</summary>
    public System.Numerics.Vector2 SpriteOffset => new(
        Layout.CellPixelWidth / 2f / Layout.Scale - PadLeft,
        -(Layout.CellPixelHeight / 2f / Layout.Scale - PadTop));

    private void Bake(GraphicsDevice device, TileGum tile, int dimAlpha)
    {
        var camera = SystemManagers.Default.Renderer.Camera;
        var (oldX, oldY, oldZoom) = (camera.X, camera.Y, camera.Zoom);
        var batch = new GumBatch();
        device.SetRenderTarget(Texture);
        device.Clear(Color.Transparent);
        camera.X = 0;
        camera.Y = 0;
        // Gum units are world units, so the camera zoom is the atlas scale; text rasterizes at that size.
        camera.Zoom = Layout.Scale;
        try
        {
            // The faces are drawn twice. The first pass rasterizes every glyph at this scale; KernSmith grows its
            // glyph page by reading the old page back with Texture2D.GetData; KNI WebGL's GetData binds a temporary framebuffer
            // and deletes it, leaving the canvas bound while the device still reports the atlas as its target, so later draws
            // of that bake missed the atlas. The second pass finds every glyph cached and draws cleanly.
            DrawFaces(batch, tile);
            device.SetRenderTarget(null);
            device.SetRenderTarget(Texture);
            device.Clear(Color.Transparent);
            DrawFaces(batch, tile);
            foreach (var look in new[] { TileLook.None, TileLook.Selected, TileLook.Hovered })
            {
                Show(tile, look, body: true);
                Draw(batch, tile, TileAtlasLayout.BodyCell(look));
            }
            foreach (var look in new[] { TileLook.Selected, TileLook.Hinted, TileLook.Hovered })
            {
                Show(tile, look);
                _outlineStyles[look] = (tile.Highlight.StrokeColor, tile.Highlight.StrokeWidth);
            }
            Show(tile, TileLook.None, dim: true);
            tile.Dim.FillAlpha = dimAlpha;
            Draw(batch, tile, TileAtlasLayout.DimCell);
        }
        finally
        {
            device.SetRenderTarget(null);
            (camera.X, camera.Y, camera.Zoom) = (oldX, oldY, oldZoom);
        }
    }

    private void DrawFaces(GumBatch batch, TileGum tile)
    {
        for (int kind = 0; kind < Logic.TileKinds.Count; kind++)
        {
            Show(tile, TileLook.None, faceArt: true);
            TileFaces.Apply(tile, kind, Layout.Scale);
            Draw(batch, tile, TileAtlasLayout.FaceCell(kind));
        }
    }

    private static void Show(TileGum tile, TileLook look, bool body = false, bool faceArt = false, bool dim = false)
    {
        // The state sets the face gradient and the outline; visibility below picks the layer being baked.
        tile.SelectionState = look switch
        {
            TileLook.Selected => TileGum.Selection.Selected,
            TileLook.Hinted => TileGum.Selection.Hinted,
            TileLook.Hovered => TileGum.Selection.Hovered,
            _ => TileGum.Selection.None,
        };
        tile.Band.Visible = body;
        tile.Body.Visible = body;
        tile.Face.Visible = body;
        tile.FaceHighlight.Visible = body;
        tile.FaceArt.Visible = faceArt;
        tile.Highlight.Visible = false;
        tile.Dim.Visible = dim;
    }

    private void Draw(GumBatch batch, TileGum tile, int cell)
    {
        var rect = Layout.GetCell(cell);
        tile.Visual.X = rect.X / Layout.Scale + PadLeft;
        tile.Visual.Y = rect.Y / Layout.Scale + PadTop;
        batch.Begin();
        batch.Draw(tile.Visual);
        batch.End();
    }
}
