using System.Globalization;
using System.Text;
using System.Text.Json;
using AnimationEditor.Core.Keyframes;
using AnimationEditor.Core.Tokens;
using AnimationEditor.Core.Utilities;
using FlatRedBall2.Animation;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Editing;

/// <summary>
/// Human and machine readable dump of an animation file as stored on disk (#1811): chains, frames by
/// index with texture, length and region, and each frame's shapes. All numbers are invariant-culture.
/// </summary>
public static class AnimationDescriber
{
    public static string ToText(AnimationChainListSave doc, string path, IReadOnlyDictionary<AnimationChainSave, uint>? ownerTiles = null,
        IReadOnlyCollection<string>? only = null, bool summary = false, IReadOnlyDictionary<AnimationFrameSave, DrawnPixels>? pixels = null)
    {
        var sb = new StringBuilder();
        if (summary)
        {
            foreach (var chain in Selected(doc, only))
                sb.AppendLine(FormattableString.Invariant($"{chain.Name}  {chain.Frames.Count} frames  length {Seconds(doc, chain)}s{(chain.IsLocked ? "  locked" : "")}")
                    + (pixels is null ? "" : $"  pixels {VisibleSize.Of(chain.Frames, pixels)}"));
            if (pixels is not null)
            {
                var all = Selected(doc, only).SelectMany(c => c.Frames).ToList();
                sb.AppendLine($"all  {all.Count} frames  pixels {VisibleSize.Of(all, pixels)}");
            }
            return sb.ToString();
        }
        sb.AppendLine(FormattableString.Invariant(
            $"{Path.GetFileName(path)}  coordinates={doc.CoordinateType}  unit={doc.TimeMeasurementUnit}  chains={doc.AnimationChains.Count}"));
        if (doc.TokenFiles.Count > 0) sb.AppendLine($"token files {string.Join(" ", doc.TokenFiles.Select(t => $"{t.Alias}={t.Path}"))}");
        var tokens = Tokens(doc, path);
        foreach (var chain in Selected(doc, only))
        {
            var flags = new List<string>();
            if (chain.Loop) flags.Add("loop");
            if (chain.PingPong) flags.Add("pingpong");
            if (chain.Reverse) flags.Add("reverse");
            if (chain.IsLocked) flags.Add("locked");
            sb.AppendLine(FormattableString.Invariant(
                $"{chain.Name}  ({chain.Frames.Count} frames, length {Seconds(doc, chain)}s{(flags.Count > 0 ? ", " + string.Join(" ", flags) : "")}{(ownerTiles is not null && ownerTiles.TryGetValue(chain, out var owner) ? $", owner tile {owner}" : "")})"));
            var frames = new FrameLines(chain.Name);
            for (int i = 0; i < chain.Frames.Count; i++)
            {
                var f = chain.Frames[i];
                frames.Start(i, FormattableString.Invariant(
                    $"{f.TextureName}  length {Num(f.FrameLength)}  region {Num(f.LeftCoordinate)},{Num(f.TopCoordinate)},{Difference(f.RightCoordinate, f.LeftCoordinate)},{Difference(f.BottomCoordinate, f.TopCoordinate)}"));
                var placement = PlacementText(f);
                if (placement.Length > 0) frames.Add(placement);
                if (pixels is not null) frames.Add($"pixels {PixelsText(pixels[f])}");
                var color = ColorText(StoredColor(f));
                if (color.Length > 0) frames.Add($"color {color}");
                var frameKeys = FrameKeyframeText(chain, f);
                if (frameKeys.Length > 0) frames.Add($"keyframes {frameKeys}");
                if (tokens.Contains(f)) frames.Add($"tokens {TokenText(tokens[f])}");
                for (int e = 0; e < f.Events.Count; e++)
                    frames.Add($"  {EventText(f.Events[e])}", $"event/{e}");
                foreach (var shape in Shapes(f))
                {
                    var keys = ShapeKeyframeText(chain, shape);
                    frames.Add($"  {ShapeSummary(shape)}{(keys.Length > 0 ? "  " + keys : "")}"
                        + (tokens.Contains(shape) ? $"{Environment.NewLine}         tokens {TokenText(tokens[shape])}" : ""), $"{EditAddress.TypeName(shape)}/{shape.Name}");
                }
            }
            frames.WriteTo(sb);
        }
        return sb.ToString();
    }

    /// <summary>
    /// The lines of a chain's frames. Frames that are the same in everything are one entry (<c>0,2</c>), and a line several entries have is
    /// written once, at the first of them, with every frame it is about: <c>Walk/0-3/rect/Body</c>, or <c>0-3: offset 0,5</c>.
    /// </summary>
    private sealed class FrameLines(string chain)
    {
        private readonly List<(string Head, List<(string Text, string? Item, int Nth)> Details, List<int> Indices)> _frames = [];

        public void Start(int index, string head) => _frames.Add((head, [], [index]));

        /// <summary>A line of the frame started last. With <paramref name="item"/>, the end of an address in the frame, that address comes before the text.</summary>
        public void Add(string text, string? item = null)
        {
            var details = _frames[^1].Details;
            // Two equal lines in one frame stay two.
            details.Add((text, item, details.Count(d => d.Text == text && d.Item == item)));
        }

        public void WriteTo(StringBuilder sb)
        {
            var entries = new List<(string Head, List<(string Text, string? Item, int Nth)> Details, List<int> Indices)>();
            foreach (var frame in _frames)
            {
                var same = entries.Find(e => e.Head == frame.Head && e.Details.SequenceEqual(frame.Details));
                if (same.Head is null) entries.Add(frame);
                else same.Indices.AddRange(frame.Indices);
            }

            var written = new HashSet<(string, string?, int)>();
            foreach (var entry in entries)
            {
                sb.AppendLine($"  {FrameRanges.Text(entry.Indices)}  {entry.Head}");
                foreach (var detail in entry.Details.Where(written.Add))
                {
                    var having = entries.Where(e => e.Details.Contains(detail)).ToList();
                    var indices = FrameRanges.Text(having.SelectMany(e => e.Indices).Order().ToList());
                    sb.AppendLine($"       {(detail.Item is { } item ? $"{chain}/{indices}/{item}" : having.Count > 1 ? $"{indices}: " : "")}{detail.Text}");
                }
            }
        }
    }

    /// <summary>The largest visible size of any of some frames, which one box for all of them has to cover, and the area they are drawn in together.</summary>
    private sealed record VisibleSize(float Width, float Height, DrawnBox? Area, int Unread, string? Problem)
    {
        public static VisibleSize Of(IEnumerable<AnimationFrameSave> frames, IReadOnlyDictionary<AnimationFrameSave, DrawnPixels> pixels)
        {
            var drawn = frames.Select(f => pixels[f]).ToList();
            var boxes = drawn.Select(d => d.Box).OfType<DrawnBox>().ToList();
            var problems = drawn.Select(d => d.Problem).OfType<string>().ToList();
            if (boxes.Count == 0) return new(0, 0, null, problems.Count, problems.FirstOrDefault());
            var (left, right, bottom, top) = (boxes.Min(b => b.Left), boxes.Max(b => b.Right), boxes.Min(b => b.Bottom), boxes.Max(b => b.Top));
            return new(boxes.Max(b => b.Right - b.Left), boxes.Max(b => b.Top - b.Bottom),
                new((left + right) / 2, (bottom + top) / 2, (right - left) / 2, (top - bottom) / 2), problems.Count, problems.FirstOrDefault());
        }

        public override string ToString() => (Area is null ? Unread > 0 ? "" : "none visible" : $"up to {Num(Width)}x{Num(Height)}, {PixelsText(new(Area))}")
            + (Unread == 0 ? "" : $"{(Area is null ? "" : "; ")}{Unread} frame(s) not read: {Problem}");

        public void WriteJson(Utf8JsonWriter w)
        {
            if (Area is { } area)
            {
                w.WriteStartObject("pixels");
                w.WriteReal("maxWidth", Width);
                w.WriteReal("maxHeight", Height);
                WriteSides(w, area);
                w.WriteEndObject();
            }
            else w.WriteNull("pixels");
            if (Problem is not null) w.WriteString("pixelsProblem", Problem);
        }
    }

    private static IEnumerable<AnimationChainSave> Selected(AnimationChainListSave doc, IReadOnlyCollection<string>? only) =>
        only is null ? doc.AnimationChains : doc.AnimationChains.Where(c => only.Contains(c.Name));

    public static void WriteJson(Utf8JsonWriter w, AnimationChainListSave doc, string path, IReadOnlyDictionary<AnimationChainSave, uint>? ownerTiles = null,
        IReadOnlyCollection<string>? only = null, bool summary = false, IReadOnlyDictionary<AnimationFrameSave, DrawnPixels>? pixels = null, IReadOnlyList<string>? warnings = null)
    {
        w.WriteStartObject();
        w.WriteWarnings(warnings);
        w.WriteString("file", Path.GetFileName(path));
        w.WriteString("coordinateType", doc.CoordinateType.ToString());
        w.WriteString("unit", doc.TimeMeasurementUnit.ToString());
        if (doc.TokenFiles.Count > 0)
        {
            w.WriteStartArray("tokenFiles");
            foreach (var file in doc.TokenFiles)
            {
                w.WriteStartObject();
                w.WriteString("alias", file.Alias);
                w.WriteString("path", file.Path);
                w.WriteEndObject();
            }
            w.WriteEndArray();
        }
        var tokens = Tokens(doc, path);
        if (summary && pixels is not null) VisibleSize.Of(Selected(doc, only).SelectMany(c => c.Frames), pixels).WriteJson(w);
        w.WriteStartArray("chains");
        foreach (var chain in Selected(doc, only))
        {
            w.WriteStartObject();
            w.WriteString("name", chain.Name);
            if (summary)
            {
                w.WriteNumber("frames", chain.Frames.Count);
                w.WriteReal("length", Seconds(doc, chain));
                w.WriteBoolean("locked", chain.IsLocked);
                if (pixels is not null) VisibleSize.Of(chain.Frames, pixels).WriteJson(w);
                w.WriteEndObject();
                continue;
            }
            w.WriteBoolean("loop", chain.Loop);
            w.WriteBoolean("pingPong", chain.PingPong);
            w.WriteBoolean("reverse", chain.Reverse);
            w.WriteBoolean("locked", chain.IsLocked);
            w.WriteReal("length", Seconds(doc, chain));
            if (ownerTiles is not null && ownerTiles.TryGetValue(chain, out var ownerTile)) w.WriteNumber("ownerTile", ownerTile);
            w.WriteStartArray("frames");
            for (int i = 0; i < chain.Frames.Count; i++)
            {
                var f = chain.Frames[i];
                w.WriteStartObject();
                w.WriteNumber("index", i);
                w.WriteString("texture", f.TextureName);
                w.WriteReal("length", f.FrameLength);
                w.WriteStartObject("region");
                w.WriteReal("x", f.LeftCoordinate);
                w.WriteReal("y", f.TopCoordinate);
                w.WriteReal("width", f.RightCoordinate - f.LeftCoordinate);
                w.WriteReal("height", f.BottomCoordinate - f.TopCoordinate);
                w.WriteEndObject();
                w.WriteStartObject("offset");
                w.WriteReal("x", PlainZero(f.RelativeX));
                w.WriteReal("y", PlainZero(f.RelativeY));
                w.WriteEndObject();
                w.WriteStartObject("scale");
                w.WriteReal("x", PlainZero(f.ScaleX));
                w.WriteReal("y", PlainZero(f.ScaleY));
                w.WriteEndObject();
                WriteFlips(w, f.FlipHorizontal, f.FlipVertical, f.FlipDiagonal);
                if (pixels is not null) WritePixels(w, pixels[f]);
                WriteColor(w, StoredColor(f));
                WriteTokens(w, tokens[f]);
                w.WriteStartObject("keyframes");
                WriteKeyframe(w, "offset", KeyframeInspectorState.IsEffectivelyKeyframe(KeyframeGroup.Offset, f, chain), f.OffsetInterpolation, f.OffsetEasing);
                WriteKeyframe(w, "scale", KeyframeInspectorState.IsEffectivelyKeyframe(KeyframeGroup.Scale, f, chain), f.ScaleInterpolation, f.ScaleEasing);
                WriteKeyframe(w, "color", KeyframeInspectorState.IsEffectivelyKeyframe(KeyframeGroup.Color, f, chain), f.ColorInterpolation, f.ColorEasing);
                w.WriteEndObject();
                w.WriteStartArray("events");
                for (int e = 0; e < f.Events.Count; e++)
                {
                    w.WriteStartObject();
                    w.WriteString("address", $"{chain.Name}/{i}/event/{e}");
                    WriteEventBody(w, f.Events[e]);
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                w.WriteStartArray("shapes");
                foreach (var shape in Shapes(f))
                {
                    w.WriteStartObject();
                    w.WriteString("address", $"{chain.Name}/{i}/{EditAddress.TypeName(shape)}/{shape.Name}");
                    w.WriteString("type", EditAddress.TypeName(shape));
                    w.WriteString("name", shape.Name);
                    w.WriteReal("x", PlainZero(shape.X));
                    w.WriteReal("y", PlainZero(shape.Y));
                    switch (shape)
                    {
                        case AARectSave r: w.WriteReal("scaleX", r.ScaleX); w.WriteReal("scaleY", r.ScaleY); w.WriteReal("width", r.ScaleX * 2); w.WriteReal("height", r.ScaleY * 2); break;
                        case CircleSave c: w.WriteReal("radius", c.Radius); break;
                        case PolygonSave p:
                            w.WriteStartArray("points");
                            foreach (var point in p.Points)
                            {
                                w.WriteStartArray();
                                w.WriteRealValue(PlainZero(point.X));
                                w.WriteRealValue(PlainZero(point.Y));
                                w.WriteEndArray();
                            }
                            w.WriteEndArray();
                            break;
                    }
                    WriteTokens(w, tokens[shape]);
                    w.WriteStartObject("keyframes");
                    foreach (var group in new[] { ShapeKeyframeGroup.Offset, ShapeKeyframeGroup.Size, ShapeKeyframeGroup.Points })
                    {
                        if (!KeyframeInspectorState.HasGroup(group, shape)) continue;
                        var (type, easing) = Stored(shape, group);
                        WriteKeyframe(w, group.ToString().ToLowerInvariant(),
                            KeyframeInspectorState.IsEffectivelyKeyframe(group, shape, chain), type, easing);
                    }
                    w.WriteEndObject();
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        w.WriteEndArray();
        w.WriteEndObject();
    }

    /// <summary>Each frame's and shape's bindings, resolved against the listed token files as they are now.</summary>
    private static ILookup<object, ResolvedTokenReference> Tokens(AnimationChainListSave doc, string path)
    {
        var document = new TokenDocument(doc, Path.GetFullPath(path));
        var library = TokenLibrary.Load(doc.TokenFiles.Select(document.FullPathOf));
        return TokenResolver.ResolveAll(document, library).ToLookup(r => r.Owner, ReferenceEqualityComparer.Instance);
    }

    /// <summary>The token's own value, which differs from the stored number until an edit applies it: <c>RelativeX={Boss:Eye.Spread} 24</c>.</summary>
    private static string TokenText(IEnumerable<ResolvedTokenReference> references) => string.Join("  ", references.Select(r =>
        $"{(r.Reference is { } token ? $"{token.Property}={token.ReferenceText}" : r.Text)} {(r.Value is { } value ? Num((float)value) : $"(error: {r.Error!.Message})")}"));

    private static void WriteTokens(Utf8JsonWriter w, IEnumerable<ResolvedTokenReference> references)
    {
        if (!references.Any()) return;
        w.WriteStartArray("tokens");
        foreach (var r in references)
        {
            w.WriteStartObject();
            if (r.Reference is { } token) w.WriteString("property", token.Property);
            w.WriteString("token", r.Reference?.ReferenceText ?? r.Text);
            if (r.Value is { } value) w.WriteReal("value", value);
            else w.WriteString("error", r.Error!.Message);
            w.WriteEndObject();
        }
        w.WriteEndArray();
    }

    // Where the visible pixels are drawn, so motion that is in the art shows as numbers.
    private static string PixelsText(DrawnPixels pixels) => pixels switch
    {
        { Problem: { } problem } => $"not read: {problem}",
        { Box: { } b } => $"x {Num(PlainZero(b.Left))} to {Num(PlainZero(b.Right))}, y {Num(PlainZero(b.Bottom))} to {Num(PlainZero(b.Top))}",
        _ => "none visible",
    };

    private static void WritePixels(Utf8JsonWriter w, DrawnPixels pixels)
    {
        if (pixels.Box is { } box)
        {
            w.WriteStartObject("pixels");
            WriteSides(w, box);
            w.WriteEndObject();
        }
        else w.WriteNull("pixels");
        if (pixels.Problem is not null) w.WriteString("pixelsProblem", pixels.Problem);
    }

    private static void WriteSides(Utf8JsonWriter w, DrawnBox box)
    {
        w.WriteReal("left", PlainZero(box.Left));
        w.WriteReal("right", PlainZero(box.Right));
        w.WriteReal("bottom", PlainZero(box.Bottom));
        w.WriteReal("top", PlainZero(box.Top));
    }

    private static void WriteKeyframe(Utf8JsonWriter w, string name, bool isKeyframe, string? interpolation, string? easing)
    {
        w.WriteStartObject(name);
        w.WriteBoolean("keyframe", isKeyframe);
        if (interpolation is not null) w.WriteString("interpolation", interpolation);
        if (easing is not null) w.WriteString("easing", easing);
        w.WriteEndObject();
    }

    private static (string? Type, string? Easing) Stored(ShapeSave shape, ShapeKeyframeGroup group) => group switch
    {
        ShapeKeyframeGroup.Offset => (shape.OffsetInterpolation, shape.OffsetEasing),
        ShapeKeyframeGroup.Size => shape is SizedShapeSave s ? (s.SizeInterpolation, s.SizeEasing) : (null, null),
        _ => shape is PolygonSave p ? (p.PointsInterpolation, p.PointsEasing) : (null, null),
    };

    /// <summary>Offset, scale and flip flags, each only when non-default (<c>offset 3,-2.5  scale 2,1  flip H D</c>).</summary>
    private static string PlacementText(AnimationFrameSave f)
    {
        var parts = new List<string>();
        if (f.RelativeX != 0 || f.RelativeY != 0) parts.Add(FormattableString.Invariant($"offset {Num(f.RelativeX)},{Num(f.RelativeY)}"));
        if (f.ScaleX != 1 || f.ScaleY != 1) parts.Add(FormattableString.Invariant($"scale {Num(f.ScaleX)},{Num(f.ScaleY)}"));
        var flips = FlipText(f.FlipHorizontal, f.FlipVertical, f.FlipDiagonal);
        if (flips.Length > 0) parts.Add(flips);
        return string.Join("  ", parts);
    }

    /// <summary><c>flip H D</c>, or empty when no flag is set.</summary>
    internal static string FlipText(bool horizontal, bool vertical, bool diagonal)
    {
        var flips = new List<string>();
        if (horizontal) flips.Add("H");
        if (vertical) flips.Add("V");
        if (diagonal) flips.Add("D");
        return flips.Count > 0 ? "flip " + string.Join(" ", flips) : "";
    }

    internal static void WriteFlips(Utf8JsonWriter w, bool horizontal, bool vertical, bool diagonal)
    {
        w.WriteBoolean("flipHorizontal", horizontal);
        w.WriteBoolean("flipVertical", vertical);
        w.WriteBoolean("flipDiagonal", diagonal);
    }

    // Only the color parts the frame itself sets; parts it leaves out inherit from earlier frames.
    private static ResolvedFrameColor StoredColor(AnimationFrameSave f) => new(f.Red, f.Green, f.Blue, f.Alpha, f.ColorOperation);

    /// <summary>The parts that are set, or empty.</summary>
    internal static string ColorText(ResolvedFrameColor c)
    {
        var parts = new List<string>();
        if (c.Red is { } r) parts.Add($"red={r}");
        if (c.Green is { } g) parts.Add($"green={g}");
        if (c.Blue is { } b) parts.Add($"blue={b}");
        if (c.Alpha is { } a) parts.Add($"alpha={a}");
        if (c.Operation is { } op) parts.Add($"operation={op}");
        return string.Join(" ", parts);
    }

    /// <summary>A <c>color</c> object holding the parts that are set; writes nothing when none is.</summary>
    internal static void WriteColor(Utf8JsonWriter w, ResolvedFrameColor c)
    {
        if (c == default) return;
        w.WriteStartObject("color");
        if (c.Red is { } r) w.WriteNumber("red", r);
        if (c.Green is { } g) w.WriteNumber("green", g);
        if (c.Blue is { } b) w.WriteNumber("blue", b);
        if (c.Alpha is { } a) w.WriteNumber("alpha", a);
        if (c.Operation is { } op) w.WriteString("operation", op.ToString());
        w.WriteEndObject();
    }

    internal static string EventText(AnimationFrameEvent e) => e.Name + (e.Data is { } data ? "  data " + data : "");

    /// <summary>The event's properties, inside an object the caller opened.</summary>
    internal static void WriteEventBody(Utf8JsonWriter w, AnimationFrameEvent e)
    {
        w.WriteString("name", e.Name);
        if (e.Data is { } data) w.WriteString("data", data);
    }

    /// <summary>Only what differs from the default: a keyframe turned off (<c>offset=skip</c>) or a stored curve (<c>offset-curve=Quadratic/In</c>).</summary>
    private static string FrameKeyframeText(AnimationChainSave chain, AnimationFrameSave f)
    {
        var parts = new List<string>();
        Add(parts, "offset", KeyframeInspectorState.IsEffectivelyKeyframe(KeyframeGroup.Offset, f, chain), f.OffsetInterpolation, f.OffsetEasing);
        Add(parts, "scale", KeyframeInspectorState.IsEffectivelyKeyframe(KeyframeGroup.Scale, f, chain), f.ScaleInterpolation, f.ScaleEasing);
        Add(parts, "color", KeyframeInspectorState.IsEffectivelyKeyframe(KeyframeGroup.Color, f, chain), f.ColorInterpolation, f.ColorEasing);
        return string.Join(" ", parts);
    }

    private static string ShapeKeyframeText(AnimationChainSave chain, ShapeSave shape)
    {
        var parts = new List<string>();
        foreach (var group in new[] { ShapeKeyframeGroup.Offset, ShapeKeyframeGroup.Size, ShapeKeyframeGroup.Points })
        {
            if (!KeyframeInspectorState.HasGroup(group, shape)) continue;
            var (type, easing) = Stored(shape, group);
            Add(parts, group.ToString().ToLowerInvariant(), KeyframeInspectorState.IsEffectivelyKeyframe(group, shape, chain), type, easing);
        }
        return string.Join(" ", parts);
    }

    private static void Add(List<string> parts, string group, bool isKeyframe, string? type, string? easing)
    {
        if (!isKeyframe) parts.Add($"{group}=skip");
        if (type is not null) parts.Add($"{group}-curve={type}{(easing is not null ? "/" + easing : "")}");
    }

    private static IEnumerable<ShapeSave> Shapes(AnimationFrameSave frame) =>
        frame.ShapesSave?.Shapes.OfType<ShapeSave>() ?? [];

    private static string ShapeSummary(ShapeSave shape) => shape switch
    {
        AARectSave r => FormattableString.Invariant($"at {Num(r.X)},{Num(r.Y)} scale {Num(r.ScaleX)}x{Num(r.ScaleY)} size {Difference(r.ScaleX, -r.ScaleX)}x{Difference(r.ScaleY, -r.ScaleY)}"),
        CircleSave c => FormattableString.Invariant($"at {Num(c.X)},{Num(c.Y)} radius {Num(c.Radius)}"),
        PolygonSave p => FormattableString.Invariant($"at {Num(p.X)},{Num(p.Y)} points {string.Join(" ", p.Points.Select(pt => $"{Num(pt.X)},{Num(pt.Y)}"))}"),
        _ => string.Empty,
    };

    // One cycle in seconds whatever the file's unit, as it plays (ping-pong doubles it).
    private static double Seconds(AnimationChainListSave doc, AnimationChainSave chain) => Math.Round(AnimationEditor.Core.Rendering.ChainClock.TotalLength(chain, AnimationEditor.Core.Utilities.FrameLengthUnit.Of(doc)), 6);

    // The number as the file writes it, so two values that differ never print the same.
    internal static string Num(float v)
    {
        var text = v.ToString("R", CultureInfo.InvariantCulture);
        if (text.Contains('E') && decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var plain) && plain != 0)
            text = plain.ToString(CultureInfo.InvariantCulture);
        return PlainZero(text);
    }

    // Subtracted as decimals, since the difference of two floats has digits neither of them has.
    private static string Difference(float end, float start)
    {
        try { return (NumericEdit.ToDecimal(end) - NumericEdit.ToDecimal(start)).ToString("0.############", CultureInfo.InvariantCulture); }
        catch (OverflowException) { return Num(end - start); }
    }

    /// <summary>Negative zero, stored by a flip of 0 or left by rounding, prints as 0.</summary>
    internal static string PlainZero(string number) => number == "-0" ? "0" : number;

    internal static float PlainZero(float v) => v == 0 ? 0 : v;
}
