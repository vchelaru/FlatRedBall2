using System.Globalization;
using AnimationEditor.Core;
using AnimationEditor.Core.CommandsAndState;
using AnimationEditor.Core.IO;
using AnimationEditor.Core.Paths;
using AnimationEditor.Core.Rendering;
using AnimationEditor.Core.Utilities;
using FlatRedBall2.Animation;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Editing;

/// <summary>Channels to change on a frame's color; a null channel is left as it is.</summary>
public readonly record struct FrameColorEdit(int? Red = null, int? Green = null, int? Blue = null, int? Alpha = null, ColorOperation? Operation = null);

/// <summary>Parts of a frame's pixel region to change; a null part is left as it is.</summary>
public readonly record struct FrameRegionEdit(int? X = null, int? Y = null, int? Width = null, int? Height = null);

/// <summary>
/// Sets chain flags, frame properties and the file's time unit (#1811). Never touches selection; each
/// change is one undo step. A value already in place is a successful no-op with no
/// <see cref="EditResult.ChangedItems"/>, so a no-change batch leaves the file byte-identical. Everything on a
/// locked chain except <see cref="SetChainLocked"/> fails with <see cref="EditErrorCode.Locked"/>.
/// <see cref="EditResult.ChangedItems"/> holds the address of the chain or frame that changed.
/// </summary>
public static class PropertyEdit
{
    // ---- chain flags ----

    public static EditResult SetChainLoop(IAppCommands commands, AnimationChainSave chain, bool value) =>
        SetChainFlag(chain, chain.Loop, value, () => commands.SetChainsLoop([chain], value));

    public static EditResult SetChainPingPong(IAppCommands commands, AnimationChainSave chain, bool value) =>
        SetChainFlag(chain, chain.PingPong, value, () => commands.SetChainsPingPong([chain], value));

    public static EditResult SetChainReverse(IAppCommands commands, AnimationChainSave chain, bool value) =>
        SetChainFlag(chain, chain.Reverse, value, () => commands.SetChainsReverse([chain], value));

    /// <summary>Locks or unlocks a chain. Works on a locked chain, since unlocking it is the way out.</summary>
    public static EditResult SetChainLocked(IAppCommands commands, AnimationChainSave chain, bool value)
    {
        if (chain.IsLocked == value) return Ok();
        commands.SetChainLocked(chain, value);
        return Ok(chain.Name);
    }

    private static EditResult SetChainFlag(AnimationChainSave chain, bool current, bool value, Action apply)
    {
        if (chain.IsLocked) return StructureEdit.LockedFail(chain);
        if (current == value) return Ok();
        apply();
        return Ok(chain.Name);
    }

    // ---- every frame of a chain ----

    /// <summary>
    /// Sets the sum of a chain's frame lengths (one forward pass, whatever its ping-pong flag) in the file's own time unit,
    /// keeping the ratios between frames or, with <paramref name="even"/>, giving every frame the same length. Each
    /// resulting frame length must be in <see cref="SetFrameLength"/>'s range.
    /// </summary>
    public static EditResult SetChainLength(
        IProjectManager projectManager, IAppCommands commands, AnimationChainSave chain, float length, bool even)
    {
        if (chain.IsLocked) return StructureEdit.LockedFail(chain);
        if (chain.Frames.Count == 0)
            return Fail(EditErrorCode.InvalidValue, $"Chain '{chain.Name}' has no frames, so it has no length to set.");

        float total = chain.Frames.Sum(f => f.FrameLength);
        if (!even && total <= 0)
            return Fail(EditErrorCode.InvalidValue,
                $"The frame lengths of chain '{chain.Name}' add up to 0, so there are no ratios to keep; use mode=even.");

        // The scaler runs on stand-ins first, so an out-of-range frame fails before anything changes.
        var scaled = chain.Frames.Select(f => new AnimationFrameSave { FrameLength = f.FrameLength }).ToList();
        if (even) FrameTimeScaler.ApplySetAllSame(scaled, length);
        else FrameTimeScaler.ApplyKeepProportional(scaled, length);

        var unit = FrameLengthUnit.Of(projectManager.AnimationChainListSave);
        for (int i = 0; i < scaled.Count; i++)
            if (CheckLength(unit, scaled[i].FrameLength, $"{chain.Name}/{i}") is { } bad) return bad;

        // Scaling leaves float noise, so a total this close is the same total, not an edit.
        bool unchanged = even
            ? chain.Frames.All(f => f.FrameLength == scaled[0].FrameLength)
            : Math.Abs(total - length) <= length * 1e-6f;
        if (unchanged) return Ok();

        if (even) commands.ScaleFrameTimesSetAllSame(chain, length);
        else commands.ScaleFrameTimesProportional(chain, length);
        return Ok(chain.Name);
    }

    /// <summary>
    /// Sets every frame's relative Y so the bottom of the sprite as displayed sits at y = 0; X is left alone. A frame whose region
    /// size is unknown fails rather than being skipped (the editor skips it).
    /// </summary>
    public static EditResult JustifyOffsetsBottom(IAppCommands commands, AnimationChainSave chain)
    {
        if (chain.IsLocked) return StructureEdit.LockedFail(chain);
        foreach (var frame in chain.Frames)
            if (CheckRegionSize(commands, chain, frame) is { } bad) return bad;

        var before = chain.Frames.Select(f => f.RelativeY).ToList();
        commands.AdjustOffsetsJustifyBottom(chain);
        return chain.Frames.Select(f => f.RelativeY).SequenceEqual(before) ? Ok() : Ok(chain.Name);
    }

    /// <summary>Why the pixel size of a frame's region cannot be used, or null when it can.</summary>
    internal static EditResult? CheckRegionSize(IAppCommands commands, AnimationChainSave chain, AnimationFrameSave frame)
    {
        if (FrameRegion.IsUnset(frame, commands.GetTextureSize))
            return Fail(EditErrorCode.UnsupportedFile,
                $"The size of frame {Address(chain, frame)} is unknown: it shows its whole texture, whose size could not be read "
                + $"({(string.IsNullOrEmpty(frame.TextureName) ? "no texture" : frame.TextureName)}). Use an image that exists.");
        return frame.RightCoordinate > frame.LeftCoordinate && frame.BottomCoordinate > frame.TopCoordinate
            ? null
            : Fail(EditErrorCode.InvalidValue, $"The region of frame {Address(chain, frame)} has no size; set it with set-frame-region.");
    }

    // ---- frames ----

    /// <summary>Sets one frame's length in the file's own time unit, within that unit's inspector range.</summary>
    public static EditResult SetFrameLength(
        IProjectManager projectManager, IAppCommands commands, AnimationChainSave chain, AnimationFrameSave frame, float length)
    {
        var check = CheckFrame(chain, frame);
        if (check is not null) return check;

        var unit = FrameLengthUnit.Of(projectManager.AnimationChainListSave);
        if (CheckLength(unit, length, Address(chain, frame)) is { } bad) return bad;

        if (frame.FrameLength == length) return Ok();
        commands.SetFrameLength([frame], length);
        return Ok(Address(chain, frame));
    }

    /// <summary>
    /// Sets the pixel rectangle of the texture one frame shows. The size comes from the texture,
    /// so the frame's texture must be an image that exists next to (or at the stored path of) the animation file.
    /// </summary>
    public static EditResult SetFrameRegion(
        IProjectManager projectManager, IAppCommands commands, AnimationChainSave chain, AnimationFrameSave frame, FramePixelRegion region) =>
        SetFrameRegion(projectManager, commands, chain, frame, new FrameRegionEdit(region.X, region.Y, region.Width, region.Height));

    /// <summary>
    /// Sets parts of the pixel rectangle one frame shows: x and y move it and keep its size, width and height keep its top-left
    /// corner. The resulting rectangle must lie inside the texture. In a .tsx a new size applies to every frame of the chain,
    /// since they share one, and every frame that changed is in <see cref="EditResult.ChangedItems"/>.
    /// </summary>
    public static EditResult SetFrameRegion(
        IProjectManager projectManager, IAppCommands commands, AnimationChainSave chain, AnimationFrameSave frame, FrameRegionEdit edit)
    {
        var check = CheckFrame(chain, frame);
        if (check is not null) return check;
        if (edit == default) return Fail(EditErrorCode.InvalidValue, "A region edit needs x, y, width, height or several of them.");

        if (FrameTextureEdit.FindTexture(projectManager, Address(chain, frame), frame, out var absolute) is { } missing) return missing;

        var size = commands.GetTextureSize(absolute);
        if (size is null) return FrameTextureEdit.UnknownSize("A region", absolute);

        var region = new FramePixelRegion(
            edit.X ?? FrameDisplayValues.GetPixelX(frame), edit.Y ?? FrameDisplayValues.GetPixelY(frame),
            edit.Width ?? FrameDisplayValues.GetPixelWidth(frame), edit.Height ?? FrameDisplayValues.GetPixelHeight(frame));
        if (CheckInside(region, size.Value) is { } outside) return outside;

        var before = chain.Frames.Select(Coordinates).ToList();
        commands.SetFramePixelRegion([frame], Whole(edit.X), Whole(edit.Y), Whole(edit.Width), Whole(edit.Height));
        return Ok([.. chain.Frames.Where((f, i) => Coordinates(f) != before[i]).Select(f => Address(chain, f))]);

        static NumericEdit? Whole(int? value) => value is { } v ? (NumericEdit)v : null;
    }

    /// <summary>
    /// The frames whose pixel rectangle is <paramref name="region"/>, or why there are none to pick: no frame shows it, or frames of
    /// several textures do and <paramref name="texture"/> (relative to <paramref name="folder"/> or absolute; null for any) does not say which.
    /// </summary>
    internal static (IReadOnlyList<FrameRef>? Frames, EditResult? Error) FramesShowing(
        AnimationChainListSave doc, string folder, FramePixelRegion region, string? texture)
    {
        string? wanted = texture is null ? null : TexturePathHelper.ResolveDisplayPath(texture, folder);
        var shown = doc.AnimationChains.SelectMany(c => c.Frames, (chain, frame) => new FrameRef(chain, frame))
            .Where(f => !string.IsNullOrEmpty(f.Frame.TextureName))
            .Select(f => (Ref: f, Path: new FilePath(TexturePathHelper.ResolveDisplayPath(f.Frame.TextureName, folder)), Box: Box(f.Frame)))
            .Where(f => wanted is null || f.Path == new FilePath(wanted)).ToList();
        var matches = shown.Where(f => f.Box == region).ToList();
        if (matches.Count == 0)
        {
            var boxes = shown.Select(f => f.Box).Distinct().ToList();
            var known = boxes.Count == 0 ? texture is null ? "No frame of the file has a texture." : "No frame shows that texture."
                : $"The boxes shown are {string.Join("; ", boxes.Take(8).Select(BoxText))}{(boxes.Count > 8 ? $" and {boxes.Count - 8} more, which aecli describe lists" : "")}.";
            return (null, Fail(EditErrorCode.NoMatch, $"No frame shows the box {BoxText(region)}{(texture is null ? "" : $" of '{texture}'")}. {known}"));
        }

        var textures = matches.GroupBy(f => f.Path).Select(g => g.First().Ref.Frame.TextureName).ToList();
        return textures.Count > 1
            ? (null, Fail(EditErrorCode.Ambiguous, $"Frames of {textures.Count} textures show the box {BoxText(region)}: {string.Join(", ", textures)}. Give fromTexture=<one of them>, and one op for each to move."))
            : (matches.Select(f => f.Ref).ToList(), null);
    }

    /// <summary>
    /// Makes every one of <paramref name="frames"/> show <paramref name="region"/>, of <paramref name="texture"/> when given (absolute)
    /// and otherwise of its own. A note says how many frames changed in which chains.
    /// </summary>
    internal static EditResult ReplaceRegion(
        IProjectManager projectManager, IAppCommands commands, IReadOnlyList<FrameRef> frames, FramePixelRegion region, string? texture, ITextureProbe probe)
    {
        var changed = new List<string>();
        foreach (var (chain, frame) in frames)
        {
            if (CheckFrame(chain, frame) is { } refused) return refused;
            var before = frame.TextureName;
            if (texture is not null && FrameTextureEdit.SetResolved(projectManager, commands, [frame], texture, probe) is { Success: false } unusable) return unusable;
            var moved = SetFrameRegion(projectManager, commands, chain, frame, region);
            if (!moved.Success) return moved;
            changed.AddRange(moved.ChangedItems);
            if (frame.TextureName != before) changed.Add(Address(chain, frame));
        }
        changed = changed.Distinct().ToList();
        if (changed.Count == 0) return Ok();

        var counts = changed.GroupBy(a => a[..a.LastIndexOf('/')]).Select(g => $"{g.Key} ({g.Count()})");
        return Ok([.. changed]) with { Notes = [$"{changed.Count} frame(s) now show {BoxText(region)}: {string.Join(", ", counts)}."] };
    }

    private static FramePixelRegion Box(AnimationFrameSave frame) => new(
        FrameDisplayValues.GetPixelX(frame), FrameDisplayValues.GetPixelY(frame), FrameDisplayValues.GetPixelWidth(frame), FrameDisplayValues.GetPixelHeight(frame));

    private static string BoxText(FramePixelRegion r) => $"{r.X},{r.Y},{r.Width},{r.Height}";

    /// <summary>Takes a frame's texture away, keeping its region for the next one. No change when it has none.</summary>
    public static EditResult ClearFrameTexture(IAppCommands commands, AnimationChainSave chain, AnimationFrameSave frame)
    {
        var check = CheckFrame(chain, frame);
        if (check is not null) return check;
        if (string.IsNullOrEmpty(frame.TextureName)) return Ok();

        commands.SetFrameTextureName(frame, string.Empty);
        return Ok(Address(chain, frame));
    }

    /// <summary>
    /// Sets a frame's region to the bounds of the connected visible pixels at <paramref name="point"/> of its texture, as the
    /// editor's Magic Wand does (<see cref="FloodFillBoundsCalculator"/>). A null point starts from the visible pixel nearest the
    /// middle of the frame's current region; what the new region then leaves out of the old one, or takes in from outside it, is a warning.
    /// </summary>
    public static EditResult FitRegionToPixels(
        IProjectManager projectManager, IAppCommands commands, AnimationChainSave chain, AnimationFrameSave frame, (int X, int Y)? point, ITexturePixels pixels)
    {
        var check = CheckFrame(chain, frame);
        if (check is not null) return check;
        var address = Address(chain, frame);
        if (FrameTextureEdit.FindTexture(projectManager, address, frame, out var texture) is { } missing) return missing;
        if (pixels.ReadVisible(texture) is not { } image)
            return Fail(EditErrorCode.TextureUndecodable, $"Texture '{frame.TextureName}' could not be read as an image.");

        int left = FrameDisplayValues.GetPixelX(frame), top = FrameDisplayValues.GetPixelY(frame);
        var old = new PixelBounds(left, top, left + FrameDisplayValues.GetPixelWidth(frame), top + FrameDisplayValues.GetPixelHeight(frame));
        var whole = new PixelBounds(0, 0, image.Width, image.Height);
        (int X, int Y) start;
        if (point is { } given)
        {
            if (given.X < 0 || given.Y < 0 || given.X >= image.Width || given.Y >= image.Height)
                return Fail(EditErrorCode.InvalidValue, $"The pixel {given.X},{given.Y} is not in the {image.Width}x{image.Height} texture '{frame.TextureName}'.");
            if (!image.IsVisible(given.X, given.Y))
                return Fail(EditErrorCode.InvalidValue, $"The pixel {given.X},{given.Y} of '{frame.TextureName}' is transparent"
                    + (NearestVisible(image, whole, given.X, given.Y) is { } near ? $"; the nearest visible one is x={near.X} y={near.Y}." : ", as is the whole texture."));
            start = given;
        }
        else if (NearestVisible(image, old, (old.Left + old.Right - 1) / 2f, (old.Top + old.Bottom - 1) / 2f) is { } nearest)
            start = nearest;
        else
            return Fail(EditErrorCode.InvalidValue,
                $"Frame {address} has no visible pixels in its region {Text(old)}; give the x and y of a pixel of the sprite.");

        FloodFillBoundsCalculator.TryGetBounds(start.X, start.Y, image.Width, image.Height, image.IsVisible,
            out int minX, out int minY, out int maxX, out int maxY);
        var found = new PixelBounds(minX, minY, maxX, maxY);
        var result = SetFrameRegion(projectManager, commands, chain, frame, new FramePixelRegion(minX, minY, maxX - minX, maxY - minY));
        if (!result.Success || point is not null) return result;

        var notes = new List<string>();
        if (AnyVisibleOutside(image, old, found))
            notes.Add($"{address}: the old region {Text(old)} also has visible pixels outside the new one, {Text(found)}. For a sprite in several pieces set the region yourself (set-frame-region).");
        if (found.Left < old.Left || found.Top < old.Top || found.Right > old.Right || found.Bottom > old.Bottom)
            notes.Add($"{address}: the art goes on outside the old region {Text(old)}, so the new one is {Text(found)}. If it touches another sprite, set the region yourself (set-frame-region).");
        return result with { Warnings = notes };

        static string Text(PixelBounds b) => $"{b.Left},{b.Top},{b.Right - b.Left},{b.Bottom - b.Top}";
    }

    /// <summary>The visible pixel of <paramref name="area"/> nearest to a point, the first in reading order of several; null when there is none.</summary>
    private static (int X, int Y)? NearestVisible(VisiblePixels image, PixelBounds area, float x, float y)
    {
        (int X, int Y)? nearest = null;
        var least = float.MaxValue;
        for (int py = Math.Max(area.Top, 0); py < Math.Min(area.Bottom, image.Height); py++)
            for (int px = Math.Max(area.Left, 0); px < Math.Min(area.Right, image.Width); px++)
            {
                var distance = (px - x) * (px - x) + (py - y) * (py - y);
                if (distance >= least || !image.IsVisible(px, py)) continue;
                least = distance;
                nearest = (px, py);
            }
        return nearest;
    }

    private static bool AnyVisibleOutside(VisiblePixels image, PixelBounds area, PixelBounds excluded)
    {
        for (int y = Math.Max(area.Top, 0); y < Math.Min(area.Bottom, image.Height); y++)
            for (int x = Math.Max(area.Left, 0); x < Math.Min(area.Right, image.Width); x++)
                if ((x < excluded.Left || x >= excluded.Right || y < excluded.Top || y >= excluded.Bottom) && image.IsVisible(x, y)) return true;
        return false;
    }

    /// <summary>Why a region does not fit a texture of <paramref name="size"/>, with the values that would; null when it fits.</summary>
    internal static EditResult? CheckInside(FramePixelRegion region, (int Width, int Height) size)
    {
        var (w, h) = size;
        if (region.X >= 0 && region.Y >= 0 && region.Width > 0 && region.Height > 0 && region.X <= w - region.Width && region.Y <= h - region.Height)
            return null;
        var allowed = region.Width > 0 && region.Height > 0 && region.Width <= w && region.Height <= h
            ? $"At that size x can be 0 to {w - region.Width} and y 0 to {h - region.Height}."
            : $"The width can be 1 to {w} and the height 1 to {h}.";
        return Fail(EditErrorCode.InvalidValue,
            $"The region {region.X},{region.Y},{region.Width},{region.Height} is not inside the {w}x{h} texture. {allowed}");
    }

    /// <summary>
    /// Sets a frame's relative offset; a null axis is left as it is, and at least one must be given. Shapes are placed relative to
    /// the entity, not the sprite, so they stay put (as in the editor) unless <paramref name="withShapes"/> moves them by the same distance.
    /// </summary>
    public static EditResult SetFrameOffset(
        IAppCommands commands, AnimationChainSave chain, AnimationFrameSave frame, float? x, float? y, bool withShapes = false)
    {
        var check = CheckFrame(chain, frame);
        if (check is not null) return check;
        if (x is null && y is null) return Fail(EditErrorCode.InvalidValue, "An offset needs x, y or both.");
        if ((x is { } nx && !NumberFields.InRange(nx)) || (y is { } ny && !NumberFields.InRange(ny)))
            return Fail(EditErrorCode.InvalidValue, $"An offset is out of range: valid values are {NumberFields.RangeText}.");

        var before = (frame.RelativeX, frame.RelativeY);
        commands.SetFrameRelative([frame], Edit(x), Edit(y));
        if ((frame.RelativeX, frame.RelativeY) == before) return Ok();

        var changed = new List<string> { Address(chain, frame) };
        var shapes = frame.ShapesSave?.Shapes.OfType<ShapeSave>().ToList() ?? [];
        if (withShapes && shapes.Count > 0)
        {
            commands.SetShapePropsBulk(shapes, null, MoveBy(before.RelativeX, frame.RelativeX), MoveBy(before.RelativeY, frame.RelativeY));
            changed.AddRange(shapes.Select(s => ShapeEdit.Address(chain, frame, EditAddress.TypeName(s), s.Name)));
        }
        return Ok([.. changed]);
    }

    /// <summary>Sets a frame's scale (around its center); a null axis is left as it is, and at least one must be given.</summary>
    public static EditResult SetFrameScale(IAppCommands commands, AnimationChainSave chain, AnimationFrameSave frame, float? x, float? y)
    {
        var check = CheckFrame(chain, frame);
        if (check is not null) return check;
        if (x is null && y is null) return Fail(EditErrorCode.InvalidValue, "A scale needs x, y or both.");
        if ((x is { } nx && !NumberFields.InRange(nx)) || (y is { } ny && !NumberFields.InRange(ny)))
            return Fail(EditErrorCode.InvalidValue, $"A scale is out of range: valid values are {NumberFields.RangeText}.");

        var before = (frame.ScaleX, frame.ScaleY);
        commands.SetFrameScale([frame], Edit(x), Edit(y));
        return (frame.ScaleX, frame.ScaleY) == before ? Ok() : Ok(Address(chain, frame));
    }

    /// <summary>Sets color channels (R/G/B -255..255, alpha 0..255) and/or the color operation; unset parts are left alone.</summary>
    public static EditResult SetFrameColor(IAppCommands commands, AnimationChainSave chain, AnimationFrameSave frame, FrameColorEdit edit)
    {
        var check = CheckFrame(chain, frame);
        if (check is not null) return check;
        if (edit == default) return Fail(EditErrorCode.InvalidValue, "A color edit needs red, green, blue, alpha or operation.");

        foreach (var (name, value) in new[] { ("red", edit.Red), ("green", edit.Green), ("blue", edit.Blue) })
            if (value is < -255 or > 255)
                return Fail(EditErrorCode.InvalidValue, $"The {name} channel {value} is out of range: valid values are -255 to 255.");
        if (edit.Alpha is < 0 or > 255)
            return Fail(EditErrorCode.InvalidValue, $"The alpha channel {edit.Alpha} is out of range: valid values are 0 to 255.");

        var before = (frame.Red, frame.Green, frame.Blue, frame.Alpha, frame.ColorOperation);
        commands.SetFrameColorValues([frame], edit.Red, edit.Green, edit.Blue, edit.Alpha, edit.Operation);
        return (frame.Red, frame.Green, frame.Blue, frame.Alpha, frame.ColorOperation) == before ? Ok() : Ok(Address(chain, frame));
    }

    /// <summary>Sets absolute flip flags; a null flag is left as it is, and at least one must be given.</summary>
    public static EditResult SetFrameFlip(
        IAppCommands commands, AnimationChainSave chain, AnimationFrameSave frame, bool? flipH, bool? flipV, bool? flipDiagonal)
    {
        var check = CheckFrame(chain, frame);
        if (check is not null) return check;
        if (flipH is null && flipV is null && flipDiagonal is null)
            return Fail(EditErrorCode.InvalidValue, "A flip edit needs flipH, flipV, flipDiagonal or several of them.");

        var before = (frame.FlipHorizontal, frame.FlipVertical, frame.FlipDiagonal);
        var offset = (X: frame.RelativeX, Y: frame.RelativeY);
        commands.SetFrameFlip([frame], flipH, flipV, flipDiagonal);
        if ((frame.FlipHorizontal, frame.FlipVertical, frame.FlipDiagonal) == before) return Ok();
        // Plus zero, so a mirrored 0 does not read -0.
        static string Text(float x, float y) => $"{AnimationDescriber.Num(x + 0f)},{AnimationDescriber.Num(y + 0f)}";
        return Ok(Address(chain, frame)) with
        {
            Notes = offset == (frame.RelativeX, frame.RelativeY) ? []
                : [$"{Address(chain, frame)}: the flip mirrored its offset {Text(offset.X, offset.Y)} -> {Text(frame.RelativeX, frame.RelativeY)}."],
        };
    }

    // ---- file ----

    /// <summary>
    /// Changes the file's time unit to second or millisecond and converts every frame length so playback time is
    /// unchanged. Locked chains are converted too: a file with mixed units would play wrong. A file with an undefined
    /// unit is read as seconds, so setting <c>second</c> only records the unit.
    /// </summary>
    public static EditResult SetTimeUnit(IProjectManager projectManager, IAppCommands commands, TimeMeasurementUnit unit)
    {
        if (unit == TimeMeasurementUnit.Undefined)
            return Fail(EditErrorCode.InvalidValue, "The time unit must be second or millisecond.");
        if (projectManager.AnimationChainListSave is not { } list)
            return Fail(EditErrorCode.NotFound, "No animation file is loaded.");
        if (list.TimeMeasurementUnit == unit) return Ok();

        commands.SetTimeMeasurementUnit(unit);
        return Ok("time unit");
    }

    // ---- helpers ----

    /// <summary>The relative edit from one value to another, or null when they are the same.</summary>
    private static NumericEdit? MoveBy(float from, float to) =>
        from != to && NumericEdit.TryParse("+" + (NumericEdit.ToDecimal(to) - NumericEdit.ToDecimal(from)).ToString(CultureInfo.InvariantCulture), out var edit) ? edit : null;

    private static NumericEdit? Edit(float? value) => value is { } v ? (NumericEdit)v : null;

    /// <summary>Why a frame length, in the file's unit, is outside the Inspector's range; null when it is inside.</summary>
    internal static EditResult? CheckLength(FrameLengthUnit unit, float length, string address) =>
        // Scaling can land a hair outside a limit (9 x 0.1 scaled to 0.009), which is not an out-of-range length.
        !float.IsFinite(length) || length < (float)unit.Minimum * (1 - 1e-6f) || length > (float)unit.Maximum * (1 + 1e-6f)
            ? Fail(EditErrorCode.InvalidValue,
                $"A frame length of {length.ToString(CultureInfo.InvariantCulture)} for {address} is out of range: valid lengths are " +
                $"{unit.Minimum.ToString(CultureInfo.InvariantCulture)} to {unit.Maximum.ToString(CultureInfo.InvariantCulture)} {unit.Name}.")
            : null;

    private static EditResult? CheckFrame(AnimationChainSave chain, AnimationFrameSave frame)
    {
        if (!chain.Frames.Contains(frame)) return Fail(EditErrorCode.NotFound, $"The frame is not in chain '{chain.Name}'.");
        return chain.IsLocked ? StructureEdit.LockedFail(chain) : null;
    }

    private static (float, float, float, float) Coordinates(AnimationFrameSave frame) =>
        (frame.LeftCoordinate, frame.RightCoordinate, frame.TopCoordinate, frame.BottomCoordinate);

    private static string Address(AnimationChainSave chain, AnimationFrameSave frame) => $"{chain.Name}/{chain.Frames.IndexOf(frame)}";

    private static EditResult Ok(params string[] changed) => new(changed, [], []);

    private static EditResult Fail(EditErrorCode code, string message) => new([], [message], [], [code]);
}
