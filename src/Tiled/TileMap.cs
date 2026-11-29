using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Reflection;
using Microsoft.Xna.Framework.Graphics;
using XnaTitleContainer = Microsoft.Xna.Framework.TitleContainer;
using MonoGame.Extended.Content;
using MonoGame.Extended.Tilemaps;
using MonoGame.Extended.Tilemaps.Rendering;
using MonoGame.Extended.Tilemaps.Tiled;
using FlatRedBall2.Collision;
using FlatRedBall2.Math;
using XnaVector2 = Microsoft.Xna.Framework.Vector2;

namespace FlatRedBall2.Tiled;

/// <summary>
/// A loaded Tiled map positioned in world space. Wraps MonoGame.Extended's tilemap parsing
/// and rendering so game code never touches those types directly.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="X"/> and <see cref="Y"/> define the <b>top-left corner</b> of the map
/// (Tiled convention, matching FRB1). The default position (0, 0) places the top-left
/// at the world origin; the map extends right (+X) and down (−Y in Y-up engine space).
/// </para>
/// <para>
/// Layers are assigned Z values automatically: 1 apart in TMX order, with the layer
/// named "GameplayLayer" at Z = 0 if it exists. This means entities at Z = 0 naturally
/// interleave at the gameplay layer without manual Z assignment.
/// </para>
/// </remarks>
public class TileMap
{
    private readonly Tilemap _tilemap;
    private readonly TilemapSpriteBatchRenderer _renderer;
    private readonly GraphicsDevice? _graphicsDevice;
    private readonly List<TileMapLayer> _layers;
    private readonly Dictionary<string, TileMapLayer> _layersByName;
    private readonly float _width;
    private readonly float _height;
    private readonly int _tileWidth;
    private readonly int _tileHeight;
    private float _x;
    private float _y;

    // Test seam — and the layer that routes TMX reads through TitleContainer instead of File.IO,
    // so the same code path works on backends without a filesystem (KNI Blazor / WASM).
    // TitleContainer.OpenStream resolves relative paths against the title location on every
    // backend: the working directory on DesktopGL, an HTTP fetch on Blazor.
    internal static Func<string, GraphicsDevice, Tilemap> TmxLoader { get; set; } = DefaultTmxLoader;

    // Cache for resource streams (textures, TSX files) keyed by resolved path.
    // Eliminates repeat HTTP fetches on WASM when the same map is loaded multiple times.
    // Each entry stores the raw bytes — TilemapFactory still creates separate Texture2D
    // instances, but the network round-trip is skipped entirely.
    private static readonly Dictionary<string, byte[]> _resourceCache = new();

    /// <summary>
    /// Clears the resource stream cache. Call on hot-reload to force fresh fetches.
    /// </summary>
    public static void InvalidateResourceCache() => _resourceCache.Clear();

    /// <summary>
    /// Parses a TMX file into a <see cref="Tilemap"/> without constructing a full
    /// <see cref="TileMap"/> (no renderer, no layers). Useful for caching the parsed
    /// result so subsequent <see cref="TileMap"/> construction skips the parse pipeline.
    /// </summary>
    public static Tilemap ParseTmx(string tmxPath, GraphicsDevice graphicsDevice) =>
        TmxLoader(tmxPath, graphicsDevice);

    private static Tilemap DefaultTmxLoader(string tmxPath, GraphicsDevice graphicsDevice)
    {
        // basePath is what the parser uses to resolve referenced TSX/PNG files. We hand it
        // the directory portion of the TMX path so child references resolve relative to the
        // TMX, matching ParseFromFile's behavior.
        string basePath = System.IO.Path.GetDirectoryName(tmxPath) ?? string.Empty;
        var parser = new TiledTmxParser(
            baseDirectory: basePath,
            resourceResolver: path => CachingResolve(path, basePath));
        using var stream = FlatRedBall2.IO.TitleContent.OpenStream(tmxPath);
        return parser.ParseFromStream(stream, graphicsDevice, basePath);
    }

    /// <summary>
    /// Wraps <see cref="ResolveTilesetRelativePaths"/> with a byte-level cache.
    /// On cache hit the HTTP round-trip is skipped; on miss the resolved stream is
    /// read into a byte array and stored for next time.
    /// </summary>
    private static System.IO.Stream CachingResolve(string path, string mapDirectory)
    {
        if (_resourceCache.TryGetValue(path, out var cached))
            return new System.IO.MemoryStream(cached, writable: false);

        var stream = ResolveTilesetRelativePaths(path, mapDirectory);

        // Only cache non-seekable streams (HTTP responses on WASM).
        // Local file streams are already fast and seekable.
        if (!stream.CanSeek)
        {
            using var ms = new System.IO.MemoryStream();
            stream.CopyTo(ms);
            stream.Dispose();
            var bytes = ms.ToArray();
            _resourceCache[path] = bytes;
            return new System.IO.MemoryStream(bytes, writable: false);
        }

        return stream;
    }

    /// <summary>
    /// Opens a file the TMX references, rewriting a <c>.tsx</c>'s image paths so they resolve
    /// against the tileset rather than against the map.
    /// </summary>
    /// <remarks>
    /// Per the TMX spec a tileset's <c>&lt;image source&gt;</c> is relative to the <c>.tsx</c>, but
    /// the parser resolves every path against one base directory — the map's. A tileset in a
    /// different folder, which is the normal way Tiled projects share one between levels, therefore
    /// looks for its image beside the map and fails.
    /// <para>The parser exposes no per-tileset base directory (its whole surface takes a single
    /// scalar), and by the time the image is loaded the tileset's own location has been discarded —
    /// the converter inlines external tilesets and keeps only the raw <c>source</c> string. So the
    /// rewrite has to happen here, while the <c>.tsx</c> is still identifiable.</para>
    /// <para>Rewritten paths stay <em>relative</em>. An absolute path would reach the resolver
    /// unprefixed and bypass <see cref="XnaTitleContainer"/>, which is the only way content loads on
    /// backends with no filesystem.</para>
    /// </remarks>
    private static System.IO.Stream ResolveTilesetRelativePaths(string path, string mapDirectory)
    {
        if (!path.EndsWith(".tsx", StringComparison.OrdinalIgnoreCase))
            return FlatRedBall2.IO.TitleContent.OpenStream(path);

        string tilesetDirectory = System.IO.Path.GetDirectoryName(path) ?? string.Empty;

        // Same folder as the map: every path already resolves, and rewriting risks changing a
        // working project's behaviour for nothing.
        if (ArePathsEquivalent(tilesetDirectory, mapDirectory))
            return FlatRedBall2.IO.TitleContent.OpenStream(path);

        string xml;
        using (var source = FlatRedBall2.IO.TitleContent.OpenStream(path))
        using (var reader = new System.IO.StreamReader(source))
        {
            xml = reader.ReadToEnd();
        }

        string rewritten = RewriteTilesetImageSources(xml, tilesetDirectory, mapDirectory);
        return new System.IO.MemoryStream(System.Text.Encoding.UTF8.GetBytes(rewritten));
    }

    /// <summary>
    /// Rewrites every <c>&lt;image source="..."&gt;</c> in a tileset from tileset-relative to
    /// map-relative.
    /// </summary>
    internal static string RewriteTilesetImageSources(
        string tilesetXml, string tilesetDirectory, string mapDirectory)
    {
        const string marker = "<image";

        var result = new System.Text.StringBuilder(tilesetXml.Length);
        int index = 0;

        while (true)
        {
            int imageStart = tilesetXml.IndexOf(marker, index, StringComparison.Ordinal);
            if (imageStart < 0)
                break;

            int sourceStart = tilesetXml.IndexOf("source=\"", imageStart, StringComparison.Ordinal);
            int elementEnd = tilesetXml.IndexOf('>', imageStart);

            // A source attribute belonging to the next element is not this one's.
            if (sourceStart < 0 || (elementEnd >= 0 && sourceStart > elementEnd))
            {
                result.Append(tilesetXml, index, imageStart + marker.Length - index);
                index = imageStart + marker.Length;
                continue;
            }

            int valueStart = sourceStart + "source=\"".Length;
            int valueEnd = tilesetXml.IndexOf('"', valueStart);

            if (valueEnd < 0)
                break;

            string original = tilesetXml.Substring(valueStart, valueEnd - valueStart);

            result.Append(tilesetXml, index, valueStart - index);
            result.Append(MakeRelativeToMap(original, tilesetDirectory, mapDirectory));
            index = valueEnd;
        }

        result.Append(tilesetXml, index, tilesetXml.Length - index);
        return result.ToString();
    }

    /// <summary>
    /// Re-expresses a tileset-relative path as map-relative, staying relative throughout.
    /// </summary>
    private static string MakeRelativeToMap(
        string tilesetRelativePath, string tilesetDirectory, string mapDirectory)
    {
        // Already rooted, or a URI: leave it alone rather than mangling it.
        if (tilesetRelativePath.Length == 0 ||
            System.IO.Path.IsPathRooted(tilesetRelativePath) ||
            tilesetRelativePath.Contains("://", StringComparison.Ordinal))
        {
            return tilesetRelativePath;
        }

        var mapSegments = SplitPath(mapDirectory);
        var targetSegments = SplitPath(CombineAndNormalize(tilesetDirectory, tilesetRelativePath));

        int shared = 0;
        while (shared < mapSegments.Count && shared < targetSegments.Count &&
               string.Equals(mapSegments[shared], targetSegments[shared], StringComparison.OrdinalIgnoreCase))
        {
            shared++;
        }

        var relative = new List<string>();
        for (int i = shared; i < mapSegments.Count; i++)
            relative.Add("..");

        for (int i = shared; i < targetSegments.Count; i++)
            relative.Add(targetSegments[i]);

        return relative.Count == 0 ? tilesetRelativePath : string.Join("/", relative);
    }

    /// <summary>Collapses <c>.</c> and <c>..</c> without touching the filesystem.</summary>
    private static List<string> CombineAndNormalizeSegments(string directory, string relativePath)
    {
        var segments = SplitPath(directory);

        foreach (string segment in SplitPath(relativePath))
        {
            if (segment == ".")
                continue;

            if (segment == ".." && segments.Count > 0 && segments[^1] != "..")
                segments.RemoveAt(segments.Count - 1);
            else
                segments.Add(segment);
        }

        return segments;
    }

    private static string CombineAndNormalize(string directory, string relativePath) =>
        string.Join("/", CombineAndNormalizeSegments(directory, relativePath));

    private static List<string> SplitPath(string path)
    {
        var segments = new List<string>();

        foreach (string segment in path.Split('/', '\\'))
        {
            if (segment.Length > 0 && segment != ".")
                segments.Add(segment);
        }

        return segments;
    }

    private static bool ArePathsEquivalent(string left, string right) =>
        string.Equals(
            string.Join("/", SplitPath(left)),
            string.Join("/", SplitPath(right)),
            StringComparison.OrdinalIgnoreCase);

    // Tracked TSCs registered by GenerateCollisionFromClass / GenerateCollisionFromProperty.
    // On TryReload, each is cleared and rebuilt against the updated tilemap so cell membership
    // reflects the new tile data without the caller needing to rewire collision relationships.
    private readonly List<TrackedCollection> _trackedCollections = new();

    /// <summary>
    /// Owns lazy-spawn records produced by <see cref="CreateEntities{T}"/> when the target
    /// factory has <see cref="Factory{T}.LazySpawn"/> set to a non-<see cref="LazySpawnMode.Disabled"/>
    /// value. Tick this each frame with the camera's activation rect (or register the tilemap
    /// with a <see cref="Screen"/> via <c>Screen.Add(tileMap)</c>, which schedules the tick
    /// automatically).
    /// </summary>
    public LazySpawner LazySpawner { get; } = new LazySpawner();

    // Reused while the delta is unchanged (the usual fixed-timestep case): the MGEx renderer only
    // reads ElapsedGameTime, and GameTime is a class, so a fresh instance per frame would allocate
    // on the hot path. Rebuilt via the constructor because KNI's ElapsedGameTime setter is not public.
    private Microsoft.Xna.Framework.GameTime _animationGameTime = new();
    private float _animationDeltaSeconds = float.NaN;

    /// <summary>
    /// Advances Tiled tile animations (<c>.tsx</c> frame sequences) by <paramref name="deltaSeconds"/>.
    /// <see cref="Screen"/> calls this each unpaused frame with the TimeScale-scaled delta for every
    /// map registered via <c>Screen.Add(TileMap)</c>; game code does not call it.
    /// </summary>
    internal void AdvanceAnimations(float deltaSeconds)
    {
        if (_renderer == null) return;
        if (deltaSeconds != _animationDeltaSeconds)
        {
            _animationDeltaSeconds = deltaSeconds;
            _animationGameTime = new Microsoft.Xna.Framework.GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(deltaSeconds));
        }
        _renderer.Update(_animationGameTime);
    }

    // Animation state lives on the shared tile data, so two TileMaps over one parsed Tilemap
    // (e.g. via ParseTmx caching) must be advanced once between them, not once each.
    internal bool SharesTilemapWith(TileMap other) => _tilemap != null && ReferenceEquals(_tilemap, other._tilemap);

    private readonly record struct TrackedCollection(
        Func<TilemapTileData, bool> Predicate,
        Func<TilemapObject, bool>? ObjectPredicate,
        string? LayerName,
        TileShapes Collection);

    /// <summary>
    /// Loads a TMX file and positions the map in world space.
    /// </summary>
    /// <param name="tmxPath">Path to the .tmx file (e.g., "Content/Tiled/Level1.tmx").</param>
    /// <param name="graphicsDevice">The graphics device — pass <c>Engine.GraphicsDevice</c>.</param>
    /// <param name="x">Left edge of the map in world space. Default 0.</param>
    /// <param name="y">Top edge of the map in world space (Tiled convention). Default 0.</param>
    public TileMap(string tmxPath, GraphicsDevice graphicsDevice, float x = 0f, float y = 0f)
    {
        _graphicsDevice = graphicsDevice;
        _tilemap = TmxLoader(tmxPath, graphicsDevice);

        _width = _tilemap.Width * _tilemap.TileWidth;
        _height = _tilemap.Height * _tilemap.TileHeight;
        _tileWidth = _tilemap.TileWidth;
        _tileHeight = _tilemap.TileHeight;

        _renderer = new TilemapSpriteBatchRenderer();
        _renderer.LoadTilemap(_tilemap);

        _layers = new List<TileMapLayer>();
        _layersByName = new Dictionary<string, TileMapLayer>(StringComparer.OrdinalIgnoreCase);

        foreach (var layer in _tilemap.Layers)
        {
            if (layer is TilemapTileLayer tileLayer)
            {
                var renderable = new TileMapLayerRenderable(_renderer, tileLayer);
                var mapLayer = new TileMapLayer(tileLayer.Name, renderable, tileLayer, _tilemap.Tilesets);
                _layers.Add(mapLayer);
                _layersByName[tileLayer.Name] = mapLayer;
            }
        }

        AssignDefaultZ();

        // Set position after layers are created so propagation works.
        _x = x;
        _y = y;
        PropagatePosition();
    }

    /// <summary>
    /// Creates a TileMap from an already-parsed <see cref="Tilemap"/>, skipping the
    /// TMX parse pipeline entirely. Use with <see cref="ParseTmx"/> to cache and reuse
    /// parsed maps across screen loads.
    /// </summary>
    public TileMap(Tilemap tilemap, GraphicsDevice graphicsDevice, float x = 0f, float y = 0f)
    {
        _graphicsDevice = graphicsDevice;
        _tilemap = tilemap;

        _width = _tilemap.Width * _tilemap.TileWidth;
        _height = _tilemap.Height * _tilemap.TileHeight;
        _tileWidth = _tilemap.TileWidth;
        _tileHeight = _tilemap.TileHeight;

        _renderer = new TilemapSpriteBatchRenderer();
        _renderer.LoadTilemap(_tilemap);

        _layers = new List<TileMapLayer>();
        _layersByName = new Dictionary<string, TileMapLayer>(StringComparer.OrdinalIgnoreCase);

        foreach (var layer in _tilemap.Layers)
        {
            if (layer is TilemapTileLayer tileLayer)
            {
                var renderable = new TileMapLayerRenderable(_renderer, tileLayer);
                var mapLayer = new TileMapLayer(tileLayer.Name, renderable, tileLayer, _tilemap.Tilesets);
                _layers.Add(mapLayer);
                _layersByName[tileLayer.Name] = mapLayer;
            }
        }

        AssignDefaultZ();

        // Set position after layers are created so propagation works.
        _x = x;
        _y = y;
        PropagatePosition();
    }

    /// <summary>
    /// Internal constructor for unit testing — creates a TileMap without loading a TMX file or
    /// needing a <see cref="GraphicsDevice"/>. Pass a hand-built <see cref="Tilemap"/> from MonoGame.Extended.
    /// The renderer is created (it loads headless) so animation ticking is testable, but layers
    /// get no <see cref="TileMapLayerRenderable"/>.
    /// </summary>
    internal TileMap(Tilemap tilemap, float x = 0f, float y = 0f)
    {
        _tilemap = tilemap;
        _renderer = new TilemapSpriteBatchRenderer();
        _renderer.LoadTilemap(_tilemap);
        _graphicsDevice = null;
        _width = _tilemap.Width * _tilemap.TileWidth;
        _height = _tilemap.Height * _tilemap.TileHeight;
        _tileWidth = _tilemap.TileWidth;
        _tileHeight = _tilemap.TileHeight;

        _layers = new List<TileMapLayer>();
        _layersByName = new Dictionary<string, TileMapLayer>(StringComparer.OrdinalIgnoreCase);

        foreach (var layer in _tilemap.Layers)
        {
            if (layer is TilemapTileLayer tileLayer)
            {
                var mapLayer = new TileMapLayer(tileLayer.Name, tileLayer, _tilemap.Tilesets);
                _layers.Add(mapLayer);
                _layersByName[tileLayer.Name] = mapLayer;
            }
        }

        AssignDefaultZ();
        _x = x;
        _y = y;
        PropagatePosition();
    }

    /// <summary>
    /// Legacy internal constructor used by older tests that don't need a real
    /// <see cref="Tilemap"/>. Kept for backward compatibility with TileMapTests.
    /// </summary>
    internal TileMap(float width, float height, int tileWidth, int tileHeight,
        List<TileMapLayer> layers, float x = 0f, float y = 0f)
    {
        _tilemap = null!;
        _renderer = null!;
        _graphicsDevice = null;
        _width = width;
        _height = height;
        _tileWidth = tileWidth;
        _tileHeight = tileHeight;
        _layers = layers;
        _layersByName = new Dictionary<string, TileMapLayer>(StringComparer.OrdinalIgnoreCase);
        foreach (var layer in layers)
            _layersByName[layer.Name] = layer;

        AssignDefaultZ();
        _x = x;
        _y = y;
        PropagatePosition();
    }

    /// <summary>
    /// Left edge of the map in world space. Setting this repositions all layers and every
    /// <see cref="TileShapes"/> generated from this map (see <see cref="GenerateCollisionFromClass(string, string?)"/>).
    /// </summary>
    public float X
    {
        get => _x;
        set
        {
            float delta = value - _x;
            _x = value;
            PropagatePosition();
            ShiftGeneratedShapes(delta, 0f);
        }
    }

    /// <summary>
    /// Top edge of the map in world space (Tiled convention — the map extends downward
    /// into negative Y). Setting this repositions all layers and every <see cref="TileShapes"/>
    /// generated from this map.
    /// </summary>
    public float Y
    {
        get => _y;
        set
        {
            float delta = value - _y;
            _y = value;
            PropagatePosition();
            ShiftGeneratedShapes(0f, delta);
        }
    }

    /// <summary>
    /// Map width in world units. For orthogonal maps this is tile columns × tile width; for
    /// isometric/staggered/hexagonal maps it comes from MonoGame.Extended's
    /// <see cref="Tilemap.WorldBounds"/>, which accounts for the diamond/staggered footprint.
    /// </summary>
    public float Width => _tilemap?.WorldBounds.Width ?? _width;

    /// <summary>Map height in world units. See <see cref="Width"/> for orientation handling.</summary>
    public float Height => _tilemap?.WorldBounds.Height ?? _height;

    /// <summary>
    /// The map's Tiled orientation (Orthogonal, Isometric, Staggered, or Hexagonal). Determines
    /// how <see cref="GetCellWorldPosition"/> and <see cref="GetCellAt"/> convert between tile
    /// and world coordinates. Maps constructed without a loaded TMX (test-only constructors)
    /// report <see cref="TilemapOrientation.Orthogonal"/>.
    /// </summary>
    public TilemapOrientation Orientation => _tilemap?.Orientation ?? TilemapOrientation.Orthogonal;

    /// <summary>Width of a single tile in world units.</summary>
    public int TileWidth => _tileWidth;

    /// <summary>Height of a single tile in world units.</summary>
    public int TileHeight => _tileHeight;

    /// <summary>
    /// Returns the world-space position of the tile at (<paramref name="col"/>, <paramref name="row"/>),
    /// using Tiled's row convention — row 0 is the top row, increasing row moves downward
    /// (decreasing world Y). No bounds check — callers may pass coordinates outside the map.
    /// </summary>
    /// <remarks>
    /// Returns the tile's center — useful for procedurally spawning entities at specific tile
    /// coordinates. <see cref="Tilemap.TileToWorldPosition"/> (used for every orientation once a
    /// TMX is loaded) returns the top-left corner of the tile's <see cref="TileWidth"/> ×
    /// <see cref="TileHeight"/> bounding box — the same anchor MonoGame.Extended's renderer
    /// draws each tile's quad from, for orthogonal <b>and</b> isometric/staggered/hexagonal maps
    /// alike — so this method adds the half-tile offset to reach the center in every case.
    /// </remarks>
    public Vector2 GetCellWorldPosition(int col, int row)
    {
        if (_tilemap == null)
        {
            return new Vector2(
                _x + col * _tileWidth + _tileWidth / 2f,
                _y - row * _tileHeight - _tileHeight / 2f);
        }

        var mg = _tilemap.TileToWorldPosition(col, row);
        return new Vector2(
            _x + mg.X + _tileWidth / 2f,
            _y - mg.Y - _tileHeight / 2f);
    }

    /// <summary>
    /// Returns the (col, row) of the tile containing <paramref name="worldPoint"/> —
    /// the inverse of <see cref="GetCellWorldPosition"/>. Uses Tiled's row convention
    /// (row 0 is the top row; increasing row moves downward / decreasing world Y).
    /// No bounds check — callers may receive indices outside the map.
    /// </summary>
    /// <remarks>
    /// For orthogonal maps this floors toward negative infinity, so points left of or above the
    /// map origin yield negative indices rather than truncating toward zero. For
    /// isometric/staggered/hexagonal maps this delegates to MonoGame.Extended's
    /// <see cref="Tilemap.WorldToTilePosition"/> (after undoing the half-tile centering applied
    /// by <see cref="GetCellWorldPosition"/>), which truncates toward zero instead — and, for
    /// isometric maps with an odd <see cref="TileWidth"/> or <see cref="TileHeight"/>, halves
    /// tile dimensions with float division where <see cref="Tilemap.TileToWorldPosition"/> used
    /// integer division, an inconsistency in MonoGame.Extended 6.0.0 that can round-trip a cell
    /// to a neighboring one. Even tile dimensions are unaffected.
    /// </remarks>
    public (int col, int row) GetCellAt(Vector2 worldPoint)
    {
        if (Orientation == TilemapOrientation.Orthogonal)
        {
            return (
                (int)MathF.Floor((worldPoint.X - _x) / _tileWidth),
                (int)MathF.Floor((_y - worldPoint.Y) / _tileHeight));
        }

        var local = new XnaVector2(
            worldPoint.X - _x - _tileWidth / 2f,
            _y - worldPoint.Y - _tileHeight / 2f);
        var tile = _tilemap!.WorldToTilePosition(local);
        return (tile.X, tile.Y);
    }

    /// <summary>
    /// Returns a <see cref="BoundsRectangle"/> suitable for
    /// <see cref="Entities.CameraControllingEntity.Map"/>.
    /// Computed from the current <see cref="X"/>, <see cref="Y"/>,
    /// <see cref="Width"/>, and <see cref="Height"/>.
    /// </summary>
    public BoundsRectangle Bounds => new(
        X + Width / 2f,
        Y - Height / 2f,
        Width,
        Height);

    /// <summary>All tile layers in TMX order.</summary>
    public IReadOnlyList<TileMapLayer> Layers => _layers;

    /// <summary>
    /// Gets a layer by name (case-insensitive).
    /// </summary>
    /// <exception cref="KeyNotFoundException">No tile layer with that name exists.</exception>
    public TileMapLayer GetLayer(string name) => _layersByName[name];

    /// <summary>
    /// Tries to get a layer by name (case-insensitive).
    /// </summary>
    public bool TryGetLayer(string name, out TileMapLayer layer) =>
        _layersByName.TryGetValue(name, out layer!);

    /// <summary>
    /// Returns a snapshot of every object on the object layer named <paramref name="layerName"/>
    /// (case-insensitive) — position, size, class, tile global ID, and properties — for reading
    /// Tiled object data directly instead of going through <see cref="CreateEntities{T}"/>
    /// (spawns entities) or <see cref="GenerateCollisionFromClass(string, string?)"/> (builds collision).
    /// </summary>
    /// <remarks>
    /// Rectangle objects, tile-insert objects, polygon objects (as <see cref="ObjectLayerEntry.Points"/>),
    /// and other simple (unsized) object types are all included. Object rotation is ignored —
    /// <see cref="ObjectLayerEntry"/> always describes the object's unrotated placement; use
    /// <see cref="GenerateCollisionFromClass(string, string?)"/> or <see cref="GenerateCollisionFromProperty(string, string?)"/>
    /// instead if you need rotation-aware collision shapes.
    /// </remarks>
    /// <param name="layerName">The object layer's name (case-insensitive).</param>
    /// <returns>
    /// One entry per supported object, in the layer's authoring order. Empty if the layer
    /// doesn't exist or has no supported objects.
    /// </returns>
    public IReadOnlyList<ObjectLayerEntry> GetObjectLayerData(string layerName)
    {
        var entries = new List<ObjectLayerEntry>();
        if (_tilemap == null)
            return entries;

        foreach (var layer in _tilemap.Layers)
        {
            if (layer is not TilemapObjectLayer objectLayer ||
                !string.Equals(objectLayer.Name, layerName, StringComparison.OrdinalIgnoreCase))
                continue;

            foreach (var obj in objectLayer.Objects)
            {
                switch (obj)
                {
                    case TilemapPolygonObject polyObj:
                        entries.Add(BuildPolygonObjectEntry(polyObj));
                        break;
                    case TilemapTileObject tileObj:
                        entries.Add(BuildTileObjectEntry(tileObj));
                        break;
                    case TilemapRectangleObject rectObj:
                        entries.Add(BuildRectangleObjectEntry(rectObj));
                        break;
                    default:
                        entries.Add(BuildPlainObjectEntry(obj));
                        break;
                }
            }
            break; // layer names are unique in Tiled
        }

        return entries;
    }

    private ObjectLayerEntry BuildTileObjectEntry(TilemapTileObject tileObj)
    {
        // Tile-insert objects anchor at the bottom-left corner (Y-down) — flip to the
        // top-left-anchored convention every other entry from this method uses.
        float worldX = _x + tileObj.Position.X;
        float worldY = _y - tileObj.Position.Y + tileObj.Size.Y;

        var classProps = tileObj.Tile.GetTileData(_tilemap!.Tilesets)?.Properties;
        var merged = BuildMergedPropertySnapshot(classProps, tileObj.Properties);

        return new ObjectLayerEntry(
            worldX, worldY, tileObj.Size.X, tileObj.Size.Y,
            tileObj.Class ?? string.Empty, tileObj.Tile.GlobalId, StringifyProperties(merged));
    }

    private ObjectLayerEntry BuildRectangleObjectEntry(TilemapRectangleObject rectObj)
    {
        float worldX = _x + rectObj.Position.X;
        float worldY = _y - rectObj.Position.Y;

        var merged = BuildMergedPropertySnapshot(classProps: null, rectObj.Properties);

        return new ObjectLayerEntry(
            worldX, worldY, rectObj.Size.X, rectObj.Size.Y,
            rectObj.Class ?? string.Empty, GlobalId: 0, StringifyProperties(merged));
    }

    private ObjectLayerEntry BuildPolygonObjectEntry(TilemapPolygonObject polyObj)
    {
        var merged = BuildMergedPropertySnapshot(classProps: null, polyObj.Properties);

        Vector2[]? worldPoints = null;
        if (polyObj.Points != null)
        {
            worldPoints = new Vector2[polyObj.Points.Length];
            for (int i = 0; i < polyObj.Points.Length; i++)
            {
                var p = polyObj.Points[i];
                worldPoints[i] = new Vector2(
                    _x + polyObj.Position.X + p.X,
                    _y - (polyObj.Position.Y + p.Y));
            }
        }

        return new ObjectLayerEntry(
            _x + polyObj.Position.X, _y - polyObj.Position.Y, 0f, 0f,
            polyObj.Class ?? string.Empty, GlobalId: 0, StringifyProperties(merged), worldPoints);
    }

    private ObjectLayerEntry BuildPlainObjectEntry(TilemapObject obj)
    {
        float worldX = _x + obj.Position.X;
        float worldY = _y - obj.Position.Y;

        var merged = BuildMergedPropertySnapshot(classProps: null, obj.Properties);

        return new ObjectLayerEntry(
            worldX, worldY, 0f, 0f, obj.Class ?? string.Empty, GlobalId: 0, StringifyProperties(merged));
    }

    private static Dictionary<string, string> StringifyProperties(Dictionary<string, TilemapPropertyValue> merged)
    {
        var result = new Dictionary<string, string>(merged.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in merged)
        {
            var s = ToTiledString(value);
            if (s != null)
                result[key] = s;
        }
        return result;
    }

    /// <summary>
    /// Formats a property value the way Tiled writes it in the TMX (<c>true</c>, <c>1.5</c>,
    /// <c>#aarrggbb</c>, object ID). <see cref="TilemapPropertyValue.AsString"/> throws for every
    /// type except <see cref="TilemapPropertyType.String"/>, so never call it without a type check.
    /// </summary>
    private static string? ToTiledString(TilemapPropertyValue value)
    {
        var invariant = System.Globalization.CultureInfo.InvariantCulture;
        switch (value.Type)
        {
            case TilemapPropertyType.String: return value.AsString();
            case TilemapPropertyType.Int: return value.AsInt().ToString(invariant);
            case TilemapPropertyType.Float: return value.AsFloat().ToString(invariant);
            case TilemapPropertyType.Bool: return value.AsBool() ? "true" : "false";
            case TilemapPropertyType.File: return value.AsFile();
            case TilemapPropertyType.Object: return value.AsObject().ToString(invariant);
            case TilemapPropertyType.Color:
                var c = value.AsColor();
                return $"#{c.A:x2}{c.R:x2}{c.G:x2}{c.B:x2}";
            default: return null;
        }
    }

    /// <summary>
    /// Generates a <see cref="TileShapes"/> from tiles whose
    /// <see cref="TilemapTileData.Class"/> matches <paramref name="className"/>. Also matches
    /// rectangle and polygon objects on any object layer whose own <see cref="TilemapObject.Class"/>
    /// matches — but only when <paramref name="layerName"/> is <c>null</c> (see below).
    /// </summary>
    /// <param name="className">The tile/object class to match (case-insensitive).</param>
    /// <param name="layerName">
    /// If specified, restricts the search to a single <b>tile</b> layer by name — object layers
    /// are not matched in this mode. If <c>null</c> (default), scans all tile layers plus all
    /// object layers.
    /// </param>
    /// <remarks>
    /// The returned collection is tracked by this map: later changes to <see cref="X"/>,
    /// <see cref="Y"/>, or <see cref="CenterOn"/> shift its shapes by the same amount, and
    /// <see cref="TryReloadFrom"/> rebuilds it in place at the map's current position.
    /// </remarks>
    /// <exception cref="NotSupportedException">
    /// <see cref="Orientation"/> is not <see cref="TilemapOrientation.Orthogonal"/> — the
    /// underlying <see cref="TileShapes"/> broad-phase grid has no diamond/staggered cell
    /// representation. Use <see cref="GetCellAt"/> for point-in-tile queries instead, or place
    /// collision objects on an object layer in Tiled.
    /// </exception>
    public TileShapes GenerateCollisionFromClass(string className, string? layerName = null)
    {
        var tsc = new TileShapes { Name = className };
        GenerateCollisionFromClass(tsc, className, layerName);
        return tsc;
    }

    /// <summary>
    /// Same matching as <see cref="GenerateCollisionFromClass(string, string?)"/>, but fills a
    /// <see cref="TileShapes"/> you already own instead of creating one. Use it to swap maps without
    /// touching collision relationships: keep one <see cref="TileShapes"/>, call
    /// <see cref="TileShapes.Clear"/>, then fill it from the new map. Relationships on it keep their
    /// handlers and response. Filling adds to whatever <paramref name="target"/> already holds, so
    /// calling it once per layer stacks several layers into one collection.
    /// </summary>
    /// <param name="target">
    /// If empty, its origin and <see cref="TileShapes.GridSize"/> are set from this map. If it already
    /// holds shapes, its grid must already match this map (see the exception below) and only shapes
    /// it does not already contain are added. Its other settings (color, layer, visibility) are kept.
    /// Call <see cref="TileShapes.Clear"/> to start over.
    /// </param>
    /// <param name="className">The tile/object class to match (case-insensitive).</param>
    /// <param name="layerName">See <see cref="GenerateCollisionFromClass(string, string?)"/>.</param>
    /// <remarks>
    /// <paramref name="target"/> follows this map's <see cref="X"/>/<see cref="Y"/> from now on and
    /// stops following whichever map filled it before. Filling the same collection again from this
    /// map replaces the earlier registration instead of adding a second one. One-shot passes you ran
    /// on the previous contents (such as assigning surrounded tiles) are not repeated; rerun them
    /// after each fill.
    /// <para>
    /// <b>Hot reload limitation:</b> <see cref="TryReloadFrom"/> rebuilds <paramref name="target"/>
    /// from the <i>last</i> fill only. Earlier fills into the same collection (other layers) are not
    /// replayed, so after a reload the collection holds just the last fill's shapes.
    /// </para>
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="target"/> already holds shapes and its tile size or origin does not match this
    /// map (for example it was filled from a different map, or moved by hand). Call
    /// <see cref="TileShapes.Clear"/> first.
    /// </exception>
    /// <exception cref="NotSupportedException">The map is not orthogonal; see <see cref="GenerateCollisionFromClass(string, string?)"/>.</exception>
    public void GenerateCollisionFromClass(TileShapes target, string className, string? layerName = null)
    {
        Func<TilemapTileData, bool> predicate = td =>
            string.Equals(td.Class, className, StringComparison.OrdinalIgnoreCase);
        Func<TilemapObject, bool>? objectPredicate = layerName == null
            ? obj => string.Equals(obj.Class, className, StringComparison.OrdinalIgnoreCase)
            : null;
        FillAndTrack(target, predicate, objectPredicate, layerName);
    }

    /// <summary>
    /// Generates a <see cref="TileShapes"/> from tiles that have a custom
    /// property named <paramref name="propertyName"/>. Also matches rectangle and polygon
    /// objects on any object layer with a matching property — but only when
    /// <paramref name="layerName"/> is <c>null</c> (see below).
    /// </summary>
    /// <param name="propertyName">The custom property to match (presence only, value ignored).</param>
    /// <param name="layerName">
    /// If specified, restricts the search to a single <b>tile</b> layer by name — object layers
    /// are not matched in this mode. If <c>null</c> (default), scans all tile layers plus all
    /// object layers.
    /// </param>
    /// <remarks>
    /// The returned collection is tracked by this map: later changes to <see cref="X"/>,
    /// <see cref="Y"/>, or <see cref="CenterOn"/> shift its shapes by the same amount, and
    /// <see cref="TryReloadFrom"/> rebuilds it in place at the map's current position.
    /// </remarks>
    /// <exception cref="NotSupportedException">
    /// <see cref="Orientation"/> is not <see cref="TilemapOrientation.Orthogonal"/> — the
    /// underlying <see cref="TileShapes"/> broad-phase grid has no diamond/staggered cell
    /// representation. Use <see cref="GetCellAt"/> for point-in-tile queries instead, or place
    /// collision objects on an object layer in Tiled.
    /// </exception>
    public TileShapes GenerateCollisionFromProperty(string propertyName, string? layerName = null)
    {
        var tsc = new TileShapes();
        GenerateCollisionFromProperty(tsc, propertyName, layerName);
        return tsc;
    }

    /// <summary>
    /// Same matching as <see cref="GenerateCollisionFromProperty(string, string?)"/>, but fills an
    /// <see cref="TileShapes"/> you already own, adding to whatever it holds. See
    /// <see cref="GenerateCollisionFromClass(TileShapes, string, string?)"/> for the map-swap and
    /// layer-stacking patterns, tracking, the hot-reload limitation (a reload rebuilds from the last
    /// fill only), and exceptions.
    /// </summary>
    public void GenerateCollisionFromProperty(TileShapes target, string propertyName, string? layerName = null)
    {
        Func<TilemapTileData, bool> predicate = td =>
            td.Properties.TryGetValue(propertyName, out _);
        Func<TilemapObject, bool>? objectPredicate = layerName == null
            ? obj => obj.Properties.TryGetValue(propertyName, out _)
            : null;
        FillAndTrack(target, predicate, objectPredicate, layerName);
    }

    private void FillAndTrack(
        TileShapes target,
        Func<TilemapTileData, bool> predicate,
        Func<TilemapObject, bool>? objectPredicate,
        string? layerName)
    {
        TileMapCollisions.FillInto(
            _tilemap,
            layerName != null ? GetInternalLayer(layerName) : null,
            predicate, objectPredicate, _x, _y, target);

        // One TileShapes follows one map: a previous map must not keep shifting or reloading
        // shapes that now belong to this one, and refilling from this map must not double-track.
        // Only the last fill is kept as the reload recipe (earlier fills are not replayed).
        if (target._generatedBy != null && target._generatedBy.TryGetTarget(out var previous))
            previous.Untrack(target);
        Untrack(target);
        _trackedCollections.Add(new TrackedCollection(predicate, objectPredicate, layerName, target));
        target._generatedBy = new WeakReference<TileMap>(this);
    }

    private void Untrack(TileShapes target)
    {
        for (int i = _trackedCollections.Count - 1; i >= 0; i--)
        {
            if (ReferenceEquals(_trackedCollections[i].Collection, target))
                _trackedCollections.RemoveAt(i);
        }
    }

    /// <summary>
    /// Repositions the map so its center aligns with the given world-space point.
    /// </summary>
    public void CenterOn(float worldX, float worldY)
    {
        X = worldX - Width / 2f;
        Y = worldY + Height / 2f;
    }

    /// <summary>
    /// Creates entities from tiles whose class matches <paramref name="className"/>. Scans
    /// both object layers (for precisely-placed markers) and regular tile layers (for
    /// painted grid cells). Both sources feed into the same factory call.
    /// </summary>
    /// <remarks>
    /// <para>
    /// On object layers every Tiled shape can act as a spawn marker: tile-insert objects,
    /// rectangles, ellipses, and shapes with no usable extent such as points, polygons, and
    /// polylines. Tile-insert objects anchor at their bottom-left corner; rectangle and ellipse
    /// objects anchor at their top-left corner. A text object's bounding box is not treated as
    /// extent — like a point, it spawns at its position. Non-tile objects have no tileset tile
    /// behind them — their class must be set on the object itself, only instance-level properties
    /// apply, and a declared <c>TiledGid</c> entity property receives 0.
    /// </para>
    /// <para>
    /// Object rotation is honored. <paramref name="origin"/> picks a point on the marker's own
    /// body and that point rotates with it, around the object's stored <c>(x,y)</c> — Tiled's
    /// pivot is the position, <b>not</b> the bounding-box center, so a rotated marker's center can
    /// land well away from where the unrotated box sat. This matches
    /// <see cref="GenerateCollisionFromClass(string, string?)"/>, so an entity and a collision shape built from the
    /// same rotated object agree. Shapes with no extent are unaffected — rotation has nothing to
    /// swing. Contrast with <see cref="GetObjectLayerData"/>, which reports unrotated placements.
    /// </para>
    /// <para>
    /// Tiled custom properties are automatically applied to matching public instance properties
    /// on the entity via reflection (case-insensitive name match). Supported property types:
    /// <c>string</c>, <c>int</c>, <c>float</c>, <c>bool</c>. A <c>string</c> property accepts any
    /// Tiled type in its TMX text form, and a <c>float</c> accepts a Tiled <c>int</c>. A Tiled
    /// property whose name matches an entity property that can't take its value — any other type
    /// mismatch, or an entity property of an unsupported type — throws
    /// <see cref="InvalidOperationException"/> naming the Tiled source, the property, and both
    /// types. Tiled properties with no matching entity property are ignored. Two Tiled property
    /// sources are merged: class-level properties (defined once on the tile's type in the tileset, apply to
    /// every tile of that type) and instance-level properties (set on an individual object-layer
    /// tile-object). When both set the same key, the instance-level value wins. Painted tile-layer
    /// cells only have class-level properties — Tiled has no per-cell instance property mechanism
    /// for painted tiles.
    /// </para>
    /// <para>
    /// If the entity declares a public settable <c>TiledGid</c> property of type <c>int</c>,
    /// <c>uint</c>, <c>long</c>, or <c>ulong</c>, it is populated with the spawning tile's Tiled
    /// global ID (GID). This is opt-in — entities that don't declare the property are unaffected.
    /// A <c>TiledGid</c> property of any other type throws <see cref="InvalidOperationException"/>.
    /// </para>
    /// <para>
    /// If the factory has <see cref="Factory{T}.IsSolidGrid"/> set, the whole scan is wrapped
    /// in a single grid batch so reposition-direction adjacency is recomputed once at the end.
    /// </para>
    /// </remarks>
    /// <param name="className">
    /// The tile class to match (case-insensitive). For tile-insert objects this is checked on
    /// the object first, then on the tile definition in the tileset; for every other object
    /// shape only the object's own Class is checked.
    /// </param>
    /// <param name="factory">The factory to create entities with.</param>
    /// <param name="origin">
    /// Which point on the tile becomes the entity's position. Default is <see cref="Origin.Center"/>.
    /// </param>
    /// <param name="removeSourceTiles">
    /// When <c>true</c> (default), each matched source is consumed — the painted cell is set
    /// to empty and the matched object is removed from its object layer — so one Tiled source
    /// produces exactly one runtime object. Without it a visible tile double-draws under the
    /// spawned entity, and a rectangle or polygon is also picked up as a collision shape by
    /// <see cref="GenerateCollisionFromClass(string, string?)"/>. That method consumes nothing, so when the same
    /// class feeds both, call <c>CreateEntities</c> <b>first</b> — generating collision first
    /// builds the shape before the removal happens, leaving you with both. In-memory only; the
    /// on-disk TMX is never modified and a fresh load re-applies the removal. Pass <c>false</c>
    /// to keep the source (e.g., the tile is both a spawn marker and intentional background art).
    /// </param>
    /// <param name="configure">
    /// Optional callback invoked on each spawned entity after position assignment and Tiled
    /// custom-property reflection have run. Use this to wire references the entity needs at
    /// runtime (collision collections, target references, etc.). With
    /// <see cref="Factory{T}.LazySpawn"/> set, the callback is replayed each time the placement
    /// spawns (deferred to camera-reaches-rect; replayed again per re-spawn in
    /// <see cref="LazySpawnMode.Reloadable"/>) — so each fresh instance gets fresh wiring.
    /// </param>
    /// <returns>
    /// In eager mode (<see cref="Factory{T}.LazySpawn"/> is <see cref="LazySpawnMode.Disabled"/>),
    /// the entities created during this call. In lazy mode the list is empty — entities don't
    /// exist yet. Iterate <see cref="Factory{T}.Instances"/> on the factory to find live
    /// instances at any later moment.
    /// </returns>
    public IReadOnlyList<T> CreateEntities<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(
        string className,
        Factory<T> factory,
        Origin origin = Origin.Center,
        bool removeSourceTiles = true,
        Action<T>? configure = null)
        where T : Entity, new()
    {
        if (_tilemap == null)
            throw new InvalidOperationException("CreateEntities requires a loaded TMX file.");

        var created = new List<T>();
        var entityProps = BuildPropertyMap<T>();

        // Batch grid updates across the whole scan when the factory is an IsSolidGrid — a row of
        // painted bricks should recompute SolidSides once at the end, not per-tile.
        IDisposable? batch = factory.IsSolidGrid ? factory.BeginGridBatch() : null;

        foreach (var layer in _tilemap.Layers)
        {
            switch (layer)
            {
                case TilemapObjectLayer objectLayer:
                    ScanObjectLayer(objectLayer, className, origin, factory, entityProps, created, removeSourceTiles, configure);
                    break;
                case TilemapTileLayer tileLayer:
                    ScanTileLayer(tileLayer, className, origin, factory, entityProps, created, removeSourceTiles, configure);
                    break;
            }
        }

        batch?.Dispose();
        return created;
    }

    private void ScanObjectLayer<T>(
        TilemapObjectLayer objectLayer,
        string className,
        Origin origin,
        Factory<T> factory,
        Dictionary<string, PropertyInfo> entityProps,
        List<T> created,
        bool removeSourceTiles,
        Action<T>? configure) where T : Entity, new()
    {
        // Collect matches first so we can mutate the layer's object list after iteration.
        List<TilemapObject>? toRemove = null;
        bool lazy = factory.LazySpawn != LazySpawnMode.Disabled;

        foreach (var obj in objectLayer.Objects)
        {
            if (!TryResolveSpawn(obj, className, origin,
                    out var worldX, out var worldY, out var mergedProps, out var gid))
                continue;

            var source = new SpawnSource(className, objectLayer.Name, obj, Col: 0, Row: 0);

            if (lazy)
            {
                LazySpawner.Add(factory, worldX, worldY, applyAfterInit: e =>
                {
                    ApplyProperties(e, mergedProps, gid, entityProps, source);
                    configure?.Invoke(e);
                });
            }
            else
            {
                var entity = factory.CreatePlaced(worldX, worldY, e =>
                {
                    ApplyProperties(e, mergedProps, gid, entityProps, source);
                    configure?.Invoke(e);
                });
                created.Add(entity);
            }

            if (removeSourceTiles)
                (toRemove ??= new List<TilemapObject>()).Add(obj);
        }

        if (toRemove != null)
            foreach (var obj in toRemove)
                objectLayer.RemoveObject(obj);
    }

    /// <summary>
    /// Resolves an object-layer entry into an entity spawn point. Handles every Tiled shape:
    /// tile-insert objects (bottom-left anchor + tileset class/property merge), rectangle and
    /// ellipse objects (top-left anchor), and unsized shapes — point, polygon, polyline, text,
    /// plain — whose position is the spawn point itself. Non-tile objects have no tileset tile
    /// behind them, so only instance-level properties apply and <c>TiledGid</c> resolves to 0.
    /// Returns <c>false</c> when the object doesn't match <paramref name="className"/>. The
    /// returned property bag is a self-contained snapshot (never the live TilemapProperties),
    /// safe to close over for lazy-spawn replay after the source objects are removed.
    /// </summary>
    private bool TryResolveSpawn(
        TilemapObject obj,
        string className,
        Origin origin,
        out float worldX,
        out float worldY,
        [MaybeNullWhen(false)] out Dictionary<string, TilemapPropertyValue> mergedProps,
        out int gid)
    {
        switch (obj)
        {
            case TilemapTileObject tileObj when MatchesClass(tileObj, className):
            {
                (worldX, worldY) = ResolveSpawnPoint(
                    tileObj.Position, tileObj.Size, tileObj.Rotation, origin, bottomLeftAnchored: true);

                // Class-level properties come from the placed tile's definition in the tileset.
                var classProps = tileObj.Tile.GetTileData(_tilemap!.Tilesets)?.Properties;
                mergedProps = BuildMergedPropertySnapshot(classProps, tileObj.Properties);
                gid = tileObj.Tile.GlobalId;
                return true;
            }

            case TilemapRectangleObject rectObj when MatchesClassName(rectObj.Class, className):
            {
                (worldX, worldY) = ResolveSpawnPoint(
                    rectObj.Position, rectObj.Size, rectObj.Rotation, origin, bottomLeftAnchored: false);
                mergedProps = BuildMergedPropertySnapshot(classProps: null, rectObj.Properties);
                gid = 0;
                return true;
            }

            case TilemapEllipseObject ellipseObj when MatchesClassName(ellipseObj.Class, className):
            {
                // An ellipse's Position is its bounding rect's top-left, same anchor as a rect.
                (worldX, worldY) = ResolveSpawnPoint(
                    ellipseObj.Position, ellipseObj.Size, ellipseObj.Rotation, origin, bottomLeftAnchored: false);
                mergedProps = BuildMergedPropertySnapshot(classProps: null, ellipseObj.Properties);
                gid = 0;
                return true;
            }

            default:
            {
                // Unsized shapes — point, polygon, polyline, text, plain. With zero extent every
                // Origin lands on the position, and rotation has no lever arm to swing.
                if (!MatchesClassName(obj.Class, className))
                    break;

                (worldX, worldY) = ResolveSpawnPoint(
                    obj.Position, XnaVector2.Zero, obj.Rotation, origin, bottomLeftAnchored: false);
                mergedProps = BuildMergedPropertySnapshot(classProps: null, obj.Properties);
                gid = 0;
                return true;
            }
        }

        worldX = 0f;
        worldY = 0f;
        mergedProps = null;
        gid = 0;
        return false;
    }

    /// <summary>
    /// Converts a Tiled object's placement into the world-space point an entity spawns at.
    /// <paramref name="origin"/> picks a point on the object's own unrotated body; that point is
    /// then rotated around the object's position — Tiled's pivot is the stored <c>(x,y)</c>,
    /// <b>not</b> the bounding-box center — and flipped from Tiled's Y-down space into Y-up world
    /// space with the map's own offset folded in. Matches the pivot convention
    /// <see cref="TileMapCollisions"/> uses, so an entity and a collision shape generated from the
    /// same rotated marker land in the same place. Pass <c>bottomLeftAnchored: true</c> for
    /// tile-insert objects, whose position is their bottom-left corner so the body extends to
    /// negative local Y; rectangles, ellipses, and unsized shapes anchor at their top-left.
    /// </summary>
    private (float x, float y) ResolveSpawnPoint(
        XnaVector2 position, XnaVector2 size, float rotation, Origin origin, bool bottomLeftAnchored)
    {
        float w = size.X;
        float h = size.Y;

        // Offset from the pivot to the requested origin, in the object's own Y-down local space.
        (float offsetX, float offsetY) = origin switch
        {
            Origin.Center => (w / 2f, h / 2f),
            Origin.TopCenter => (w / 2f, 0f),
            Origin.BottomCenter => (w / 2f, h),
            Origin.TopLeft => (0f, 0f),
            Origin.TopRight => (w, 0f),
            Origin.BottomLeft => (0f, h),
            Origin.BottomRight => (w, h),
            _ => (w / 2f, h / 2f),
        };
        if (bottomLeftAnchored)
            offsetY -= h;

        var (rotatedX, rotatedY) = TileMapCollisions.RotateAroundOrigin(offsetX, offsetY, rotation);
        return (_x + position.X + rotatedX, _y - (position.Y + rotatedY));
    }

    private void ScanTileLayer<T>(
        TilemapTileLayer tileLayer,
        string className,
        Origin origin,
        Factory<T> factory,
        Dictionary<string, PropertyInfo> entityProps,
        List<T> created,
        bool removeSourceTiles,
        Action<T>? configure) where T : Entity, new()
    {
        int tw = _tileWidth;
        int th = _tileHeight;
        bool lazy = factory.LazySpawn != LazySpawnMode.Disabled;

        for (int row = 0; row < tileLayer.Height; row++)
        {
            for (int col = 0; col < tileLayer.Width; col++)
            {
                var tileNullable = tileLayer.GetTile(col, row);
                if (!tileNullable.HasValue || tileNullable.Value.GlobalId == 0)
                    continue;

                var tileData = tileNullable.Value.GetTileData(_tilemap.Tilesets);
                if (tileData == null ||
                    !string.Equals(tileData.Class, className, StringComparison.OrdinalIgnoreCase))
                    continue;

                var center = GetCellWorldPosition(col, row);
                var (worldX, worldY) = OriginOffsetFromCenter(center.X, center.Y, tw, th, origin);

                // Painted cells have no per-instance property bag (Tiled doesn't support them),
                // so only the tile's class-level properties are in play here.
                var mergedProps = BuildMergedPropertySnapshot(tileData.Properties, instanceProps: null);
                int gid = tileNullable.Value.GlobalId;
                var source = new SpawnSource(className, tileLayer.Name, Object: null, col, row);

                if (lazy)
                {
                    LazySpawner.Add(factory, worldX, worldY, applyAfterInit: e =>
                    {
                        ApplyProperties(e, mergedProps, gid, entityProps, source);
                        configure?.Invoke(e);
                    });
                }
                else
                {
                    var entity = factory.CreatePlaced(worldX, worldY, e =>
                    {
                        ApplyProperties(e, mergedProps, gid, entityProps, source);
                        configure?.Invoke(e);
                    });
                    created.Add(entity);
                }

                if (removeSourceTiles)
                    tileLayer.SetTile(col, row, null);
            }
        }
    }

    /// <summary>
    /// Merges class-level tile properties (from the tile's type in the tileset) with
    /// instance-level properties (set on an individual object-layer tile-object), instance
    /// values winning on key collisions. Keys are compared case-insensitively — Tiled authors
    /// freely mix <c>pos</c> and <c>Pos</c>, and <see cref="ApplyProperties{T}"/> looks entries
    /// up by C# property name. Returns a plain snapshot dictionary — not a live view —
    /// so it's safe to close over for lazy-spawn replay after the source objects are mutated.
    /// </summary>
    private static Dictionary<string, TilemapPropertyValue> BuildMergedPropertySnapshot(
        TilemapProperties? classProps, TilemapProperties? instanceProps)
    {
        var merged = new Dictionary<string, TilemapPropertyValue>(StringComparer.OrdinalIgnoreCase);
        if (classProps != null)
            foreach (var kvp in classProps)
                merged[kvp.Key] = kvp.Value;
        if (instanceProps != null)
            foreach (var kvp in instanceProps)
                merged[kvp.Key] = kvp.Value;
        return merged;
    }

    /// <summary>
    /// Where a spawn came from, kept only so a property-conversion error can name the Tiled source.
    /// <see cref="Object"/> is null for a painted tile-layer cell, which is identified by
    /// <see cref="Col"/>/<see cref="Row"/> instead.
    /// </summary>
    private readonly record struct SpawnSource(
        string ClassName, string LayerName, TilemapObject? Object, int Col, int Row)
    {
        public string Describe()
        {
            if (Object == null)
                return $"Painted tile at column {Col}, row {Row} on layer '{LayerName}' (class '{ClassName}')";
            var name = string.IsNullOrEmpty(Object.Name) ? "<unnamed>" : $"'{Object.Name}'";
            return $"Tiled object {name} (id {Object.Id}, class '{ClassName}') on layer '{LayerName}'";
        }
    }

    private static void ApplyProperties<T>(
        T entity,
        Dictionary<string, TilemapPropertyValue> mergedProps,
        int gid,
        Dictionary<string, PropertyInfo> entityProps,
        SpawnSource source) where T : Entity
    {
        foreach (var (name, propInfo) in entityProps)
        {
            var memberType = propInfo.PropertyType;

            // TiledGid is a synthetic entry, not a real Tiled property — opt-in purely by
            // declaring a public settable TiledGid property on the entity. GID is always a
            // non-negative Int32, so int/uint/long/ulong are all safe widening conversions.
            // short/ushort/byte are deliberately not supported — they can silently truncate.
            if (string.Equals(name, "TiledGid", StringComparison.OrdinalIgnoreCase))
            {
                if (memberType == typeof(int))
                    propInfo.SetValue(entity, gid);
                else if (memberType == typeof(uint))
                    propInfo.SetValue(entity, (uint)gid);
                else if (memberType == typeof(long))
                    propInfo.SetValue(entity, (long)gid);
                else if (memberType == typeof(ulong))
                    propInfo.SetValue(entity, (ulong)gid);
                else
                    throw new InvalidOperationException(
                        $"{typeof(T).Name}.{propInfo.Name} is {memberType.Name}, but a TiledGid property " +
                        "must be int, uint, long, or ulong. Change its type, or rename it if it isn't " +
                        "meant to receive the spawning tile's GID.");
                continue;
            }

            if (!mergedProps.TryGetValue(name, out var tiledValue))
                continue;

            // Each As*() accessor throws unless the Tiled type matches exactly, so dispatch on
            // both types. A string property takes any Tiled value; float widens from int; any
            // other combination throws rather than silently leaving the entity at its default.
            var tiledType = tiledValue.Type;
            object? converted = memberType switch
            {
                Type t when t == typeof(string) => ToTiledString(tiledValue),
                Type t when t == typeof(int) && tiledType == TilemapPropertyType.Int => tiledValue.AsInt(),
                Type t when t == typeof(float) && tiledType == TilemapPropertyType.Float => tiledValue.AsFloat(),
                Type t when t == typeof(float) && tiledType == TilemapPropertyType.Int => (float)tiledValue.AsInt(),
                Type t when t == typeof(bool) && tiledType == TilemapPropertyType.Bool => tiledValue.AsBool(),
                _ => null,
            };
            if (converted == null)
                throw new InvalidOperationException(
                    BuildPropertyMismatchMessage(source, name, tiledType, typeof(T), propInfo));
            propInfo.SetValue(entity, converted);
        }
    }

    private static string BuildPropertyMismatchMessage(
        SpawnSource source, string tiledName, TilemapPropertyType tiledType, Type entityType, PropertyInfo member)
    {
        var tiledTypeName = tiledType.ToString().ToLowerInvariant();
        var memberType = member.PropertyType;
        // The Tiled types each supported member accepts; null means the member type isn't supported.
        string? acceptedTiledTypes =
            memberType == typeof(int) ? "int" :
            memberType == typeof(float) ? "float or int" :
            memberType == typeof(bool) ? "bool" :
            null;

        var fix = acceptedTiledTypes != null
            ? $"Change the property's type in Tiled to {acceptedTiledTypes}, or change " +
              $"{entityType.Name}.{member.Name} to a type that accepts a Tiled {tiledTypeName} " +
              "(string accepts any Tiled type)."
            : $"{memberType.Name} is not a supported property type; change {entityType.Name}.{member.Name} " +
              "to string, int, float, or bool, or rename the member or the Tiled property so they no longer match.";

        return $"{source.Describe()} has custom property '{tiledName}' of Tiled type {tiledTypeName}, " +
               $"which cannot be assigned to {entityType.Name}.{member.Name} ({memberType.Name}). {fix}";
    }

    private static (float x, float y) OriginOffsetFromCenter(float cx, float cy, float w, float h, Origin origin)
    {
        return origin switch
        {
            Origin.Center => (cx, cy),
            Origin.BottomCenter => (cx, cy - h / 2f),
            Origin.TopCenter => (cx, cy + h / 2f),
            Origin.BottomLeft => (cx - w / 2f, cy - h / 2f),
            Origin.TopLeft => (cx - w / 2f, cy + h / 2f),
            Origin.BottomRight => (cx + w / 2f, cy - h / 2f),
            Origin.TopRight => (cx + w / 2f, cy + h / 2f),
            _ => (cx, cy),
        };
    }

    private bool MatchesClass(TilemapTileObject tileObj, string className)
    {
        // Check the object's own Class first (inherits from tile class in Tiled).
        if (!string.IsNullOrEmpty(tileObj.Class))
            return MatchesClassName(tileObj.Class, className);

        // Fall back to the tile definition's Class in the tileset.
        var tileData = tileObj.Tile.GetTileData(_tilemap!.Tilesets);
        return tileData != null && MatchesClassName(tileData.Class, className);
    }

    private static bool MatchesClassName(string? objectClass, string className)
    {
        return !string.IsNullOrEmpty(objectClass) &&
               string.Equals(objectClass, className, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The class-level Tiled properties of the painted tile at (<paramref name="col"/>,
    /// <paramref name="row"/>), if any tile layer there has a tile whose tileset Class matches
    /// <paramref name="className"/>. Used by Glue's tile-typed entity spawning
    /// (<see cref="Glue.GlueTileBuilder"/>), which locates spawn points via
    /// <see cref="GenerateCollisionFromClass(string, string?)"/> rather than <see cref="CreateEntities{T}"/> and so
    /// needs this separately. Painted tiles carry no per-instance property bag, so only the
    /// tileset's own class-level properties apply — the same limit <see cref="CreateEntities{T}"/>
    /// documents for painted cells.
    /// </summary>
    /// <remarks>
    /// <paramref name="col"/>/<paramref name="row"/> use <see cref="TileShapes"/>' own cell
    /// numbering (row 0 at the map's <b>bottom</b>, matching <see cref="TileShapes.GetTileAtCell"/>
    /// and what <see cref="GenerateCollisionFromClass(string, string?)"/> returns) — <b>not</b>
    /// <see cref="GetCellAt"/>'s Tiled-native convention (row 0 at the top). The two disagree
    /// because <c>TileMapCollisions</c> flips the row when building a <see cref="TileShapes"/> to
    /// go from Tiled's Y-down layer data to this engine's Y-up world space; this method un-flips it
    /// before indexing the raw layer.
    /// <para>
    /// Values keep their native CLR type (<c>string</c>/<c>int</c>/<c>float</c>/<c>bool</c>) rather
    /// than being stringified as <see cref="GetObjectLayerData"/>'s <c>Properties</c> are. Color,
    /// file, and object-reference properties are omitted; nothing in this codebase applies them to
    /// a spawned entity.
    /// </para>
    /// </remarks>
    internal IReadOnlyDictionary<string, object>? GetPaintedTileClassProperties(
        int col, int row, string className)
    {
        if (_tilemap == null)
            return null;

        foreach (var layer in _tilemap.Layers)
        {
            if (layer is not TilemapTileLayer tileLayer ||
                col < 0 || row < 0 || col >= tileLayer.Width || row >= tileLayer.Height)
                continue;

            int tiledRow = tileLayer.Height - 1 - row;
            var tileNullable = tileLayer.GetTile(col, tiledRow);
            if (!tileNullable.HasValue || tileNullable.Value.GlobalId == 0)
                continue;

            var tileData = tileNullable.Value.GetTileData(_tilemap.Tilesets);
            if (tileData == null || !MatchesClassName(tileData.Class, className))
                continue;

            var merged = BuildMergedPropertySnapshot(tileData.Properties, instanceProps: null);
            var result = new Dictionary<string, object>(merged.Count, StringComparer.OrdinalIgnoreCase);

            foreach (var (key, value) in merged)
            {
                object? converted = value.Type switch
                {
                    TilemapPropertyType.String => value.AsString(),
                    TilemapPropertyType.Int => value.AsInt(),
                    TilemapPropertyType.Float => value.AsFloat(),
                    TilemapPropertyType.Bool => value.AsBool(),
                    _ => null,
                };

                if (converted != null)
                    result[key] = converted;
            }

            return result;
        }

        return null;
    }

    private static Dictionary<string, PropertyInfo> BuildPropertyMap<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>()
    {
        var map = new Dictionary<string, PropertyInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var prop in typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (prop.CanWrite)
                map[prop.Name] = prop;
        }
        return map;
    }

    /// <summary>
    /// Re-parses <paramref name="tmxPath"/> and applies tile-data changes in place.
    /// Returns <c>true</c> if applied; <c>false</c> if the new TMX differs structurally
    /// (map dimensions, layer set, tilesets, or object layers) — in which case the caller
    /// should fall back to <c>RestartScreen(RestartMode.HotReload)</c>.
    /// </summary>
    /// <remarks>
    /// In-place reload preserves all entity state, camera position, and live
    /// <see cref="TileShapes"/> references — collision relationships keep working
    /// without reattachment. Rebuilt shapes land at the map's current position, so reloading a
    /// moved map keeps its collision aligned with its layers. Hand-authored mutations made directly to a generated
    /// <see cref="TileShapes"/> after <see cref="GenerateCollisionFromClass(string, string?)"/>
    /// (e.g. extra <c>AddPolygonTileAtCell</c> calls) are wiped: the engine rebuilds each
    /// tracked collection from the new tile data. Put augmentations in
    /// <c>CustomInitialize</c> if you need them to survive a full restart.
    /// A collection filled more than once (see <see cref="GenerateCollisionFromClass(TileShapes, string, string?)"/>)
    /// is rebuilt from its last fill only; earlier fills into it are not replayed.
    /// </remarks>
    public bool TryReloadFrom(string tmxPath)
    {
        if (_graphicsDevice == null)
            throw new InvalidOperationException(
                "TryReloadFrom requires the TileMap to have been constructed with a GraphicsDevice.");

        var newTilemap = TmxLoader(tmxPath, _graphicsDevice);
        return TryReload(newTilemap);
    }

    /// <summary>
    /// Test seam for <see cref="TryReloadFrom"/>. Applies tile-data changes from
    /// <paramref name="newTilemap"/> onto this map's existing layers, returning <c>false</c>
    /// if the structures differ.
    /// </summary>
    internal bool TryReload(Tilemap newTilemap)
    {
        if (!IsStructurallyCompatible(_tilemap, newTilemap))
            return false;

        // Per-cell SetTile on the live TilemapTileLayer instances. The renderer holds the same
        // layer references so it sees the new tile data automatically (we still rebuild its
        // vertex cache below).
        for (int li = 0; li < _tilemap.Layers.Count; li++)
        {
            if (_tilemap.Layers[li] is not TilemapTileLayer oldLayer) continue;
            var newLayer = (TilemapTileLayer)newTilemap.Layers[li];

            for (int row = 0; row < oldLayer.Height; row++)
            {
                for (int col = 0; col < oldLayer.Width; col++)
                {
                    var oldTile = oldLayer.GetTile(col, row);
                    var newTile = newLayer.GetTile(col, row);
                    if (!TilesEqual(oldTile, newTile))
                        oldLayer.SetTile(col, row, newTile);
                }
            }
        }

        // Rebuild every tracked TSC against the now-updated _tilemap.
        foreach (var tracked in _trackedCollections)
        {
            tracked.Collection.Clear();
            if (tracked.LayerName != null)
                TileMapCollisions.RegenerateInto(
                    _tilemap, GetInternalLayer(tracked.LayerName), tracked.Predicate, tracked.Collection);
            else
                TileMapCollisions.RegenerateInto(
                    _tilemap, tracked.Predicate, tracked.ObjectPredicate!, tracked.Collection);
        }

        // Refresh the renderer's vertex cache so the visual update is visible next frame.
        // No-op in unit tests where _renderer is null.
        _renderer?.LoadTilemap(_tilemap);

        return true;
    }

    private static bool TilesEqual(TilemapTile? a, TilemapTile? b)
    {
        if (!a.HasValue && !b.HasValue) return true;
        if (a.HasValue != b.HasValue) return false;
        return a!.Value.GlobalId == b!.Value.GlobalId &&
               a.Value.FlipFlags == b.Value.FlipFlags;
    }

    private static bool IsStructurallyCompatible(Tilemap oldMap, Tilemap newMap)
    {
        // A reload that changes orientation must force a full restart rather than an in-place
        // reload: RegenerateInto has no NotSupportedException guard (only the public
        // TileMapCollisions.GenerateFrom* entry points do), so silently reloading an
        // orthogonal-tracked TileShapes against newly-isometric tile data would regenerate
        // silently-wrong axis-aligned rectangles instead of failing loudly.
        if (oldMap.Orientation != newMap.Orientation) return false;

        if (oldMap.Width != newMap.Width) return false;
        if (oldMap.Height != newMap.Height) return false;
        if (oldMap.TileWidth != newMap.TileWidth) return false;
        if (oldMap.TileHeight != newMap.TileHeight) return false;

        if (oldMap.Layers.Count != newMap.Layers.Count) return false;
        for (int i = 0; i < oldMap.Layers.Count; i++)
        {
            var a = oldMap.Layers[i];
            var b = newMap.Layers[i];
            if (a.GetType() != b.GetType()) return false;
            if (!string.Equals(a.Name, b.Name, StringComparison.Ordinal)) return false;

            if (a is TilemapTileLayer atl && b is TilemapTileLayer btl)
            {
                if (atl.Width != btl.Width || atl.Height != btl.Height) return false;
            }
            else if (a is TilemapObjectLayer aol && b is TilemapObjectLayer bol)
            {
                // Conservative: any object-count difference forces restart. v1 doesn't
                // do per-object equality — if you move a spawn marker the screen restarts.
                if (aol.Objects.Count != bol.Objects.Count) return false;
            }
        }

        if (oldMap.Tilesets.Count != newMap.Tilesets.Count) return false;
        for (int i = 0; i < oldMap.Tilesets.Count; i++)
        {
            var a = oldMap.Tilesets[i];
            var b = newMap.Tilesets[i];
            if (a.FirstGlobalId != b.FirstGlobalId) return false;
            if (a.TileCount != b.TileCount) return false;
            if (!string.Equals(a.Name, b.Name, StringComparison.Ordinal)) return false;
        }

        return true;
    }

    private TilemapTileLayer GetInternalLayer(string name)
    {
        foreach (var layer in _tilemap.Layers)
        {
            if (layer is TilemapTileLayer tileLayer &&
                string.Equals(tileLayer.Name, name, StringComparison.OrdinalIgnoreCase))
                return tileLayer;
        }

        throw new KeyNotFoundException($"No tile layer named '{name}' exists in this map.");
    }

    private void AssignDefaultZ()
    {
        int gameplayIndex = -1;

        for (int i = 0; i < _layers.Count; i++)
        {
            if (string.Equals(_layers[i].Name, "GameplayLayer", StringComparison.OrdinalIgnoreCase))
            {
                gameplayIndex = i;
                break;
            }
        }

        float offset = gameplayIndex >= 0 ? -gameplayIndex : 0f;

        for (int i = 0; i < _layers.Count; i++)
            _layers[i].Z = i + offset;
    }

    // Generated TileShapes move by the same delta as the map instead of being re-pinned to it, so
    // a game's own offset on a TileShapes (shapes.X += 5) survives map moves. Nothing runs unless
    // the position actually changes; setting X/Y on TileShapes shifts its tiles in place, which
    // keeps cell lookups (broad phase) consistent because they derive from the same X/Y.
    private void ShiftGeneratedShapes(float dx, float dy)
    {
        if (dx == 0f && dy == 0f) return;
        foreach (var tracked in _trackedCollections)
        {
            tracked.Collection.X += dx;
            tracked.Collection.Y += dy;
        }
    }

    private void PropagatePosition()
    {
        foreach (var layer in _layers)
        {
            if (layer.Renderable == null) continue;
            layer.Renderable.X = _x;
            layer.Renderable.Y = _y;
        }
    }
}
