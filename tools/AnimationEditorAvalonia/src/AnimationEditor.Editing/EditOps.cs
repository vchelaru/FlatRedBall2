using System.Globalization;
using System.Text.Json;
using AnimationEditor.Core.CommandsAndState;
using AnimationEditor.Core.IO;
using AnimationEditor.Core.Keyframes;
using AnimationEditor.Core.Rendering;
using AnimationEditor.Core.Sequences;
using AnimationEditor.Core.Utilities;
using FlatRedBall2.Animation;
using AnimationEditor.Core.Tokens;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Editing;

/// <param name="Type">JSON type of the value: "string", "integer" or "number".</param>
/// <param name="Values">The allowed values when the field is an enumeration.</param>
/// <param name="Relative">True when a number field also takes a <see cref="NumericEdit"/> text relative to the target's current value (<c>+2</c>).</param>
public sealed record OpField(string Name, string Type, bool Required, string Description, IReadOnlyList<string>? Values = null, bool Relative = false);

public sealed record OpSpec(string Name, string Description, IReadOnlyList<OpField> Fields);

/// <summary>One validated operation of an ops file, in file order.</summary>
public sealed record EditOp(int Index, OpSpec Spec, IReadOnlyDictionary<string, string> Values);

/// <summary>The ops of a file, or why the file is not a valid ops file.</summary>
public sealed record OpsParse(IReadOnlyList<EditOp>? Ops, string? Error);

/// <summary>
/// Outcome of applying an ops file. <see cref="Result"/> lists what changed and what failed;
/// <see cref="ErrorOps"/> holds, parallel to <c>Result.Errors</c>, the index of the failing op (null for
/// a failure that belongs to no single op, such as a failed final check).
/// </summary>
public sealed record EditRunResult(EditResult Result, IReadOnlyList<int?> ErrorOps)
{
    public bool Success => Result.Success;
}

/// <summary>
/// The operations an ops file can hold (#1811). An ops file is <c>{"ops":[{"op":"rename-chain",...}, ...]}</c>,
/// applied in order, so a later op addresses items by the names earlier ops gave them. Addresses are described on
/// <see cref="EditAddress"/>. <see cref="Specs"/> is the single source for validation and for <c>--schema</c>.
/// </summary>
public static class EditOps
{
    private static readonly IReadOnlyList<string> CopyValues = ["keep", "copy", "overwrite"];
    private static readonly IReadOnlyList<string> ColorOperationValues = ["multiply", "add"];
    private static readonly IReadOnlyList<string> UnitValues = ["second", "millisecond"];
    private static readonly IReadOnlyList<string> ShapeTypeValues = ["rect", "circle", "polygon"];
    private static readonly IReadOnlyList<string> ChainLengthModeValues = ["proportional", "even"];
    private static readonly IReadOnlyList<string> FrameGroupValues = ["offset", "scale", "color"];
    private static readonly IReadOnlyList<string> ShapeGroupValues = ["offset", "size", "points"];
    private static readonly IReadOnlyList<string> FlipValues = ["horizontal", "vertical", "diagonal"];
    private static readonly IReadOnlyList<string> PolygonFlipValues = ["horizontal", "vertical"];
    private static readonly IReadOnlyList<string> CurveValues =
        ["snap", "linear", "ease-in", "ease-out", "ease-in-out", "anticipate", "overshoot", "bounce"];
    private const string EventAddressDescription = "Event address: Chain/frameIndex/event/eventIndex (zero-based).";
    private const string EventSelectorDescription = "Event address or selector: Chain/frameIndex/event/eventIndex (zero-based), such as */*/event/*.";
    private const string TargetFramesDescription = "Destination frames: a frame address or frame selector (Walk/2-5, Attack*/*). Default: the source's own frame. Must be unlocked; the source's chain may be locked.";
    private const string ShapeAddressDescription = "Shape address: Chain/frameIndex/rect|circle|polygon/name.";
    /// <summary>How <c>--schema</c> explains bulk addressing; shared by the text and JSON output.</summary>
    public const string SelectorSyntax =
        "Bulk selectors: where an op takes a frame address, the index may be * (every frame), a range (Walk/2-5), "
        + "or a list of numbers and ranges (Walk/0,3,7 or Walk/0,2-3,6), and the chain may be a glob with * and ? (Walk*/0-2). "
        + "Shape addresses take the same frame selector, and the shape name may be * or a glob (Walk/*/rect/Hitbox). "
        + "Event addresses take the same frame selector, and the event index takes the same forms as a frame index (*/*/event/*, Walk/0/event/1-2). "
        + "Chain ops delete-chain, set-chain-loop, set-chain-pingpong, set-chain-reverse, set-chain-locked, set-chain-length, invert-frame-order, flip-chain and justify-offsets-bottom take a glob (Walk*, *). "
        + "Selectors work on every op that addresses a frame, event or shape except reorder-frame and reorder-shape; those, and the chain ops not listed here, take one exact address. "
        + "A selector expands when its op starts, in chain order then in the order written; delete-frame, duplicate-frame and delete-frame-event run from the highest index down so every index means the state before the op. "
        + "A selector that matches nothing is an error (NoMatch), as is any index past a chain's end. Any failing target fails the whole batch and nothing is written. "
        + "Shape and event selectors skip frames that lack the shape or event. A chain whose name really contains * or ? cannot be addressed by glob.";

    /// <summary>How <c>--schema</c> explains relative values; shared by the text and JSON output.</summary>
    public const string RelativeSyntax =
        "Relative values: a field marked relative also takes a value starting with an operator, as the Inspector does: +2, \"- 2\" (a space after the minus; -2 is absolute), *2, /2. "
        + "Each target changes from its own value, read before the op changes any target, and the result must be in the field's range or the batch fails. "
        + "In JSON a number is absolute and a string is a relative value or arithmetic (\"3+4\"). Every other number is absolute. Numbers past 1000000 either way are refused.";

    /// <summary>How <c>--schema</c> explains Tiled .tsx files; shared by the text and JSON output.</summary>
    public static string TsxNote =>
        "Tiled tilesets (.tsx): describe, check and edit open a .tsx as a native project, the way the editor does; a tileset the editor cannot open is refused with its reason. "
        + $"A tile animation stores only frame rectangles and durations, so only these ops work on a .tsx: {string.Join(", ", TsxOpPolicy.Supported)}; every other op fails with NotSupportedInTsx. "
        + "add-frame needs a region and the tileset's own image. Chains map to tiles: a chain whose frames are not whole tiles, or two chains on one owner tile, fail the batch. "
        + "Everything else in the file (wangsets, object layers, properties, other tiles) is preserved on save, and a batch that changes nothing leaves the file untouched.";

    private const string RegionDescription = "Pixel rectangle of the texture, as x,y,width,height.";

    public static IReadOnlyList<OpSpec> Specs { get; } =
    [
        new("rename-chain", "Renames a chain. The new name must be unique in the file and cannot contain '/'.",
        [
            new("chain", "string", true, "Chain name."),
            new("to", "string", true, "New chain name."),
            new("updateSequences", "boolean", false, "true to also rename it in every .seqj that plays it: those beside the file, or of the whole project with --project <folder>. A .seqj that cannot be read or written fails the batch. Default false, which only warns about them."),
        ]),
        new("rename-shape", "Renames a rect, circle or polygon, in one frame or with a selector in many. The new name must be unique in each frame and cannot contain '/'.",
        [
            new("shape", "string", true, "Shape address or selector: Chain/frameIndex/rect|circle|polygon/name, such as */*/rect/Hurt."),
            new("to", "string", true, "New shape name."),
        ]),
        new("set-frame-texture", "Points one frame at a texture file. The file must exist and be a PNG, JPEG, GIF or BMP image.",
        [
            new("frame", "string", true, "Frame address: Chain/frameIndex."),
            new("texture", "string", true, "Texture path, relative to the animation file or absolute."),
            new("copy", "string", false, CopyDescription, CopyValues),
        ]),
        new("clear-frame-texture", "Takes a frame's texture away, so it draws nothing. Its region, offset and shapes stay.",
        [
            new("frame", "string", true, "Frame address: Chain/frameIndex."),
        ]),
        new("add-chain", "Appends an empty chain. The name must be unique in the file and cannot contain '/'.",
        [
            new("name", "string", true, "New chain name."),
        ]),
        new("delete-chain", "Deletes a chain and its frames.",
        [
            new("chain", "string", true, "Chain name, or a glob (Walk*) to delete every match."),
        ]),
        new("duplicate-chain", "Inserts a copy of a chain right after it, frames and shapes included. With flip the copy is mirrored as flip-chain does, for the other facing of a walk.",
        [
            new("chain", "string", true, "Chain name."),
            new("name", "string", false, "Name of the copy, unique in the file. Default: the source name with a number added (Walk becomes Walk2). With flip the default is the source name with its direction swapped (WalkRight becomes WalkLeft); it must be given when the name does not have exactly one of Left, Right, Up and Down that the flip swaps, or the swapped name is taken."),
            new("flip", "string", false, "Flips the copy: horizontal, vertical or diagonal.", FlipValues),
        ]),
        new("import-chain", "Appends copies of chains of another .achx/.achj, at the end, in the source file's order or that of a list, with everything the chain stores (flags, lock, frames, shapes, events). Textures are referenced where they are and lengths converted to this file's unit; the source file is only read. A name this file already has fails the batch listing every clash, and nothing is written. A check error the chain has in its source (a missing texture, two shapes of one name) fails the batch like any new check error: fix the source first, or set the texture later in the batch. Not for a .tsx.",
        [
            new("chain", "string", true, "Chain name in the source file, a glob (Walk*) to import every match in that file's order, or a list of them (WalkDown,WalkLeft,Idle*) to import in the order written."),
            new("from", "string", true, "Source .achx/.achj, relative to the animation file or absolute. Not the file itself (use duplicate-chain)."),
            new("name", "string", false, "Name of the copy, unique in the file; only when chain names a single chain."),
        ]),
        new("import-frames", "Inserts copies of chosen frames of another .achx/.achj into a chain of this file, as one block in the order written, with everything the frames store (region, length, offset, flips, color, keyframes, events, shapes). Use it for part of a chain, or to build a chain out of frames of several: add-chain first, then one import-frames per piece. Textures, lengths and check errors are handled as import-chain does; the source file is only read. Not for a .tsx.",
        [
            new("frame", "string", true, "Frame address or frame selector in the source file (Walk/0, Walk/2-5, Idle*/0), or a list of them (WalkDown/0,WalkLeft/0-1). The frames land in the order written, and one written twice is copied twice."),
            new("from", "string", true, "Source .achx/.achj, relative to the animation file or absolute. Not the file itself (use duplicate-frame with to)."),
            new("to", "string", true, "Destination chain in this file, one exact name. Must be unlocked."),
            new("index", "integer", false, "Zero-based position in the destination, 0 to its frame count. Default: the end."),
        ]),
        new("reorder-chain", "Moves a chain so it ends up at the given position in the file.",
        [
            new("chain", "string", true, "Chain name."),
            new("index", "integer", true, "Final zero-based position, 0 to chain count - 1."),
        ]),
        new("sort-chains", "Sorts the file's chains by name, as the editor's Sort Animations Alphabetically does. Digits are compared as text, so Walk10 comes before Walk2.", []),
        new("add-frame", "Appends a frame to a chain. The texture must exist and be a PNG, JPEG, GIF or BMP image. Shows the whole texture unless region is given.",
        [
            new("chain", "string", true, "Chain name."),
            new("texture", "string", true, "Texture path, relative to the animation file or absolute."),
            new("region", "string", false, "Pixel rectangle of the texture to show, as x,y,width,height."),
            new("length", "number", false, "Frame length in the file's own time unit (see describe), in set-frame-length's range. Default: that unit's default length."),
            new("copy", "string", false, CopyDescription, CopyValues),
        ]),
        new("add-frames-grid", "Appends one frame per cell of a sprite sheet grid, row by row from the top-left. The texture must be an existing PNG, JPEG, GIF or BMP image and the whole grid must lie inside it. On a .tsx the cells follow the tileset's margin and spacing.",
        [
            new("chain", "string", true, "Chain name."),
            new("texture", "string", true, "Texture path, relative to the animation file or absolute."),
            new("cellWidth", "integer", true, "Cell width in pixels, greater than 0."),
            new("cellHeight", "integer", true, "Cell height in pixels, greater than 0."),
            new("columns", "integer", true, "Cells per row, greater than 0."),
            new("rows", "integer", true, "Number of rows, greater than 0."),
            new("start", "integer", false, "First cell to add, numbered row by row from 0. Default 0."),
            new("count", "integer", false, "How many cells to add from start. Default: through the last cell."),
            new("frameLength", "number", false, "Length of each frame in the file's own time unit, in set-frame-length's range. Default: that unit's default length."),
            new("copy", "string", false, CopyDescription, CopyValues),
        ]),
        new("delete-frame", "Deletes one frame.",
        [
            new("frame", "string", true, "Frame address: Chain/frameIndex."),
        ]),
        new("duplicate-frame", "Inserts a copy of a frame: texture, region, length, offset, flips, color, keyframes, events, and shapes with their geometry and keyframes. Without to and index it lands right after the source; with either, the selected frames land as one block per destination chain, in the order written. Move a frame by duplicating it and deleting the source in the same batch.",
        [
            new("frame", "string", true, "Frame address: Chain/frameIndex, a frame selector (Walk/2-5), or a list of them (WalkDown/0,WalkLeft/0-1), where one written twice is copied twice."),
            new("to", "string", false, "Destination chain, one exact name. Default: the source's own chain. Must be unlocked; the source's chain may be locked."),
            new("index", "integer", false, "Zero-based position in the destination, 0 to its frame count. Default with to: the end."),
        ]),
        new("reorder-frame", "Moves a frame so it ends up at the given position in its chain.",
        [
            new("frame", "string", true, "Frame address: Chain/frameIndex."),
            new("index", "integer", true, "Final zero-based position, 0 to frame count - 1."),
        ]),
        new("set-chain-loop", "Turns looping on or off for a chain. Fails on a locked chain.",
        [
            new("chain", "string", true, "Chain name."),
            new("value", "boolean", true, "true to loop."),
        ]),
        new("set-chain-pingpong", "Turns ping-pong playback on or off for a chain. Fails on a locked chain.",
        [
            new("chain", "string", true, "Chain name."),
            new("value", "boolean", true, "true to play forward then backward."),
        ]),
        new("set-chain-reverse", "Turns reverse playback on or off for a chain. Fails on a locked chain.",
        [
            new("chain", "string", true, "Chain name."),
            new("value", "boolean", true, "true to play backward."),
        ]),
        new("set-chain-locked", "Locks or unlocks a chain. Locked chains reject every other edit of the chain and its frames.",
        [
            new("chain", "string", true, "Chain name."),
            new("value", "boolean", true, "true to lock."),
        ]),
        new("set-chain-length", "Rescales a chain's frame lengths so they add up to length, in the file's own time unit. That is one forward pass: describe shows the played cycle in seconds, twice as long for a ping-pong chain. Every resulting frame length must be in set-frame-length's range, and proportional needs a total above 0. Fails on a locked chain or one with no frames. A .tsx stores whole milliseconds, so its frames are rounded on save.",
        [
            new("chain", "string", true, "Chain name, or a glob (Walk*)."),
            new("length", "number", true, "Sum of the frame lengths in the file's time unit.", Relative: true),
            new("mode", "string", false, "proportional (default) keeps the ratios between frames; even gives every frame length / frame count.", ChainLengthModeValues),
        ]),
        new("invert-frame-order", "Reverses the order of a chain's frames (set-chain-reverse keeps the order and plays it backward). Fails on a locked chain.",
        [
            new("chain", "string", true, "Chain name, or a glob (Walk*)."),
        ]),
        new("flip-chain", "Flips a whole chain: toggles the flip of every frame, whatever each one's own flips are, and mirrors the frames' offsets and shapes with it. Running it again undoes it. set-frame-flip sets the flags to given values instead. Fails on a locked chain.",
        [
            new("chain", "string", true, "Chain name, or a glob (Walk*)."),
            new("axis", "string", true, "horizontal swaps left and right, vertical swaps top and bottom, diagonal swaps X and Y.", FlipValues),
        ]),
        new("justify-offsets-bottom", "Sets every frame's relative Y to half its displayed height (its region width under a diagonal flip), so each frame's bottom edge is at y = 0; X is left as it is, and so are the frames' shapes. Fails on a locked chain, or when a frame's region size is unknown (whole texture, size not readable).",
        [
            new("chain", "string", true, "Chain name, or a glob (Walk*)."),
        ]),
        new("set-frame-length", "Sets one frame's length in the file's own time unit (see describe). Valid range: 0.001 to 60 seconds, or 1 to 60000 milliseconds.",
        [
            new("frame", "string", true, "Frame address: Chain/frameIndex."),
            new("length", "number", true, "New length in the file's time unit.", Relative: true),
        ]),
        new("set-frame-region", "Sets the pixel rectangle of the texture a frame shows: all of it with region, or only the parts given with x, y, width and height (x=+16 on Walk/* moves every frame one 16-pixel cell to the right). The frame's texture must exist and the rectangle must lie inside it. On a .tsx a new width or height applies to every frame of the chain, since they share one size.",
        [
            new("frame", "string", true, "Frame address: Chain/frameIndex."),
            new("region", "string", false, RegionDescription + " Not together with x, y, width or height."),
            new("x", "integer", false, "Left edge; the width stays.", Relative: true),
            new("y", "integer", false, "Top edge; the height stays.", Relative: true),
            new("width", "integer", false, "Width; the left edge stays.", Relative: true),
            new("height", "integer", false, "Height; the top edge stays.", Relative: true),
        ]),
        new("replace-region", "Moves every frame that shows one box of a texture to another box, in every chain of the file, for art that moved on its sheet or to another one. Offsets, flips and shapes stay. A note says how many frames changed in which chains. In a .tsx the new box has the size of the old one, since the frames of a chain share theirs. Fails when no frame shows the box, and when frames of several textures show it and fromTexture does not say which.",
        [
            new("from", "string", true, "Pixel rectangle the frames show now, as x,y,width,height. All four must match."),
            new("to", "string", true, "Pixel rectangle to show instead, as x,y,width,height. Must lie inside the texture."),
            new("texture", "string", false, "Texture to show it on, relative to the animation file or absolute. Default: the one each frame has."),
            new("fromTexture", "string", false, "Only frames that show this texture now, relative to the animation file or absolute."),
            new("copy", "string", false, CopyDescription, CopyValues),
        ]),
        new("fit-region-to-pixels", "Sets a frame's region to the bounds of the connected visible pixels (alpha above 0) of its texture, as the editor's Magic Wand does. Without x and y each frame starts from the visible pixel nearest the middle of its current region, and a warning says when the new region leaves out visible pixels of the old one or reaches outside it. The offset stays, and a sprite is drawn centered on it, so follow with justify-offsets-bottom to put the feet back on the ground.",
        [
            new("frame", "string", true, "Frame address: Chain/frameIndex."),
            new("x", "integer", false, "Texture pixel to start from, with y."),
            new("y", "integer", false, "Texture pixel to start from, with x."),
        ]),
        new("set-frame-offset", "Sets a frame's relative offset, which moves its sprite. Give x, y or both; an omitted axis is left as it is. The frame's shapes stay where they are, because a shape's position is relative to the entity and not to the sprite; withShapes=true moves them too.",
        [
            new("frame", "string", true, "Frame address: Chain/frameIndex."),
            new("x", "number", false, "X offset.", Relative: true),
            new("y", "number", false, "Y offset.", Relative: true),
            new("withShapes", "boolean", false, "true to move the frame's shapes by the same distance. Default false."),
        ]),
        new("set-frame-scale", "Sets a frame's sprite scale, around the frame's center (1 is unscaled; negative mirrors). Shapes are not scaled. Give x, y or both; an omitted axis is left as it is.",
        [
            new("frame", "string", true, "Frame address: Chain/frameIndex."),
            new("x", "number", false, "Horizontal scale.", Relative: true),
            new("y", "number", false, "Vertical scale.", Relative: true),
        ]),
        new("set-frame-color", "Sets a frame's color channels and operation. Give at least one; omitted ones are left as they are. A channel cannot be cleared back to inherited. A relative value on an unset channel starts from the value it inherits (255 when no earlier frame sets it, or 0 for red, green and blue in add).",
        [
            new("frame", "string", true, "Frame address: Chain/frameIndex."),
            new("red", "integer", false, "Red, -255 to 255.", Relative: true),
            new("green", "integer", false, "Green, -255 to 255.", Relative: true),
            new("blue", "integer", false, "Blue, -255 to 255.", Relative: true),
            new("alpha", "integer", false, "Alpha, 0 to 255.", Relative: true),
            new("operation", "string", false, "How red, green and blue combine with the texture.", ColorOperationValues),
        ]),
        new("set-frame-flip", "Sets a frame's flip flags to the given values (not a toggle). Give at least one; omitted ones are left as they are. A change also mirrors the frame's offset and shapes, as in the editor; a note gives the old and new offset of each frame it moves.",
        [
            new("frame", "string", true, "Frame address: Chain/frameIndex."),
            new("flipH", "boolean", false, "Flip horizontally."),
            new("flipV", "boolean", false, "Flip vertically."),
            new("flipDiagonal", "boolean", false, "Flip along the diagonal."),
        ]),
        new("add-shape", "Appends a rect, circle or polygon to a frame with the editor's default size, centred on the frame's offset. Name defaults to a unique default name; a given name must be unused by any shape of the frame.",
        [
            new("frame", "string", true, "Frame address: Chain/frameIndex."),
            new("type", "string", true, "Shape type.", ShapeTypeValues),
            new("name", "string", false, "Shape name, unique in the frame, no '/'."),
        ]),
        new("delete-shape", "Deletes one shape.",
        [
            new("shape", "string", true, ShapeAddressDescription),
        ]),
        new("duplicate-shape", "Appends a copy of a shape to its frame under a unique name (Hitbox becomes Hitbox2), or with to, to other frames under the same name. A target frame that already has that name fails the batch.",
        [
            new("shape", "string", true, "Shape address or selector: Chain/frameIndex/rect|circle|polygon/name."),
            new("to", "string", false, TargetFramesDescription),
        ]),
        new("set-rect", "Sets a rect's center and half-extents. Give at least one; omitted ones are left as they are.",
        [
            new("shape", "string", true, ShapeAddressDescription),
            new("x", "number", false, "Center X.", Relative: true),
            new("y", "number", false, "Center Y.", Relative: true),
            new("scaleX", "number", false, "Half-width, greater than 0.", Relative: true),
            new("scaleY", "number", false, "Half-height, greater than 0.", Relative: true),
        ]),
        new("match-frame-size", "Centers a rect on its frame's offset and sizes it to the frame as displayed (region width and height swapped under a diagonal flip). Fails when the region size is unknown (whole texture, size not readable).",
        [
            new("shape", "string", true, "Rect address or selector: Chain/frameIndex/rect/name."),
        ]),
        new("fit-rect-to-pixels", "Fits a rect to the frame's visible pixels (alpha above 0), where the frame is drawn when it starts: its offset, flips and scale are applied. Each frame gets its own fit, so the rect follows art that moves inside its region. The rect must exist (add-shape first, in the same batch if you like). Fails when a frame has no visible pixels or its texture cannot be read.",
        [
            new("shape", "string", true, "Rect address or selector: Chain/frameIndex/rect/name, such as Walk/*/rect/Hitbox."),
        ]),
        new("set-circle", "Sets a circle's center and radius. Give at least one; omitted ones are left as they are.",
        [
            new("shape", "string", true, ShapeAddressDescription),
            new("x", "number", false, "Center X.", Relative: true),
            new("y", "number", false, "Center Y.", Relative: true),
            new("radius", "number", false, "Radius, greater than 0.", Relative: true),
        ]),
        new("set-polygon", "Sets a polygon's origin and/or replaces its points. Give at least one; omitted ones are left as they are. The editor's closed outlines repeat the first point at the end; points are stored exactly as given.",
        [
            new("shape", "string", true, ShapeAddressDescription),
            new("x", "number", false, "Origin X.", Relative: true),
            new("y", "number", false, "Origin Y.", Relative: true),
            new("points", "points", false, "At least 3 points relative to the origin, Y+ up, as [[x,y],[x,y],...]."),
        ]),
        new("flip-polygon", "Mirrors a polygon in place, about the center of its own bounds; its origin stays. To mirror it with the sprite, flip the frame or chain.",
        [
            new("shape", "string", true, "Polygon address or selector: Chain/frameIndex/polygon/name, such as Walk/*/polygon/Hurt."),
            new("axis", "string", true, "horizontal swaps left and right, vertical swaps top and bottom.", PolygonFlipValues),
        ]),
        new("add-polygon-point", "Inserts one point into a polygon. Points are numbered from 0 as describe lists them, without the repeated point that closes an outline, which is kept closing.",
        [
            new("shape", "string", true, "Polygon address or selector: Chain/frameIndex/polygon/name, such as Walk/*/polygon/Hurt."),
            new("x", "number", true, "X, relative to the polygon's origin."),
            new("y", "number", true, "Y, relative to the polygon's origin, Y+ up."),
            new("index", "integer", false, "The new point's zero-based position; later points move up by one. Default: after the last point."),
        ]),
        new("set-polygon-point", "Moves one point of a polygon. Give x, y or both; an omitted one is left as it is. Points are numbered as for add-polygon-point.",
        [
            new("shape", "string", true, "Polygon address or selector: Chain/frameIndex/polygon/name, such as Walk/*/polygon/Hurt."),
            new("index", "integer", true, "Zero-based point."),
            new("x", "number", false, "X, relative to the polygon's origin.", Relative: true),
            new("y", "number", false, "Y, relative to the polygon's origin, Y+ up.", Relative: true),
        ]),
        new("delete-polygon-point", "Removes one point of a polygon; at least 3 must remain. Points are numbered as for add-polygon-point.",
        [
            new("shape", "string", true, "Polygon address or selector: Chain/frameIndex/polygon/name, such as Walk/*/polygon/Hurt."),
            new("index", "integer", true, "Zero-based point."),
        ]),
        new("set-shape-common", "Sets the position every shape type has (rect and circle center, polygon origin). Give at least one; omitted ones are left as they are.",
        [
            new("shape", "string", true, ShapeAddressDescription),
            new("x", "number", false, "X.", Relative: true),
            new("y", "number", false, "Y.", Relative: true),
        ]),
        new("add-frame-event", "Appends a named event to a frame. Data is an optional free-form string the game interprets.",
        [
            new("frame", "string", true, "Frame address: Chain/frameIndex."),
            new("name", "string", true, "Event name."),
            new("data", "string", false, "Optional payload."),
        ]),
        new("set-frame-event", "Changes an event's name and/or data. Give at least one; an omitted one is kept, empty data clears it.",
        [
            new("event", "string", true, EventAddressDescription),
            new("name", "string", false, "New event name."),
            new("data", "string", false, "New payload; empty clears it."),
        ]),
        new("duplicate-frame-event", "Appends a copy of an event to its frame, or with to, to other frames. A frame may hold several events of one name.",
        [
            new("event", "string", true, EventSelectorDescription),
            new("to", "string", false, TargetFramesDescription),
        ]),
        new("delete-frame-event", "Deletes an event; later events of the frame shift down by one.",
        [
            new("event", "string", true, EventSelectorDescription),
        ]),
        new("set-frame-keyframe", "Turns a frame's offset, scale or color keyframe on or off. A chain's first frame is always a keyframe. Frames that are not keyframes glide between their neighbours.",
        [
            new("frame", "string", true, "Frame address: Chain/frameIndex."),
            new("group", "string", true, "Which values glide.", FrameGroupValues),
            new("value", "boolean", true, "true for a keyframe."),
        ]),
        new("set-frame-keyframe-curve", "Sets the curve from a frame's offset, scale or color keyframe to the next one. The frame must be a keyframe of that group.",
        [
            new("frame", "string", true, "Frame address: Chain/frameIndex."),
            new("group", "string", true, "Which values glide.", FrameGroupValues),
            new("curve", "string", true, "The curve.", CurveValues),
        ]),
        new("set-shape-keyframe", "Turns a shape's offset, size or points keyframe on or off. The first shape of a run of frames holding its name is always a keyframe. Size is for rect and circle, points for polygon.",
        [
            new("shape", "string", true, ShapeAddressDescription),
            new("group", "string", true, "Which values glide.", ShapeGroupValues),
            new("value", "boolean", true, "true for a keyframe."),
        ]),
        new("set-shape-keyframe-curve", "Sets the curve from a shape's offset, size or points keyframe to the next one. The shape must be a keyframe of that group.",
        [
            new("shape", "string", true, ShapeAddressDescription),
            new("group", "string", true, "Which values glide.", ShapeGroupValues),
            new("curve", "string", true, "The curve.", CurveValues),
        ]),
        new("reorder-shape", "Moves a shape so it ends up at the given position among the shapes of its own type in the frame. Files store shapes grouped by type, so a shape never crosses types.",
        [
            new("shape", "string", true, ShapeAddressDescription),
            new("index", "integer", true, "Final zero-based position among shapes of that type, 0 to count - 1."),
        ]),
        new("clear-frame-color", "Clears color parts back to inherited from earlier frames (set-frame-color can only set). Give at least one part as true.",
        [
            new("frame", "string", true, "Frame address: Chain/frameIndex."),
            new("red", "boolean", false, "true to clear red."),
            new("green", "boolean", false, "true to clear green."),
            new("blue", "boolean", false, "true to clear blue."),
            new("alpha", "boolean", false, "true to clear alpha."),
            new("operation", "boolean", false, "true to clear the color operation."),
        ]),
        new("set-chain-owner-tile", "Native .tsx only: chooses which tile carries a chain's animation in the Tiled file. Give tile, or clear to return to the tile of the chain's first frame. A tile past the tileset or owned by another chain fails.",
        [
            new("chain", "string", true, "Chain name (a glob works with clear)."),
            new("tile", "integer", false, "Zero-based tile id."),
            new("clear", "boolean", false, "true to return to the first frame's tile."),
        ]),
        new("set-unit", "Changes the file's time unit and converts every frame length (locked chains too) so playback time is unchanged. Later ops in the batch use the new unit.",
        [
            new("unit", "string", true, "The new time unit.", UnitValues),
        ]),
        new(ConvertUv, "Converts a legacy file that stores frame regions as fractions of the texture (UV) to pixels, as the editor offers when it opens one. Such a file takes no edit without this op; the other ops of the batch then work in pixels, wherever this one stands. Every texture must exist, since its size is needed. Nothing changes in a file that already uses pixels.",
            []),
        new("bind-token", "Binds a number field to a design token: the field takes the token's value now and again whenever an edit finds the token changed, and other ops cannot change it. The first binding to a token file adds the file to the animation's list.",
        [
            new("item", "string", true, "Frame or shape address, or a selector of either."),
            new("property", "string", true, "The field, or a list of them (ScaleY,Y) that all follow the token: on a frame FrameLength, LeftCoordinate, RightCoordinate, TopCoordinate, BottomCoordinate, RelativeX, RelativeY, ScaleX, ScaleY, Red, Green, Blue or Alpha; on a shape X or Y; also ScaleX and ScaleY (rect), Radius (circle), Points[i].X and Points[i].Y (polygon)."),
            new("token", "string", true, "The number token's path in file (Eye.Spread), or Alias:Token.Path for a file the animation already lists (describe shows them)."),
            new("file", "string", false, "The .tokens.json file, relative to the animation file or absolute. Leave out with Alias:Token.Path."),
        ]),
        new("unbind-token", "Unbinds a field from its design token and keeps the number, which other ops can then change. A token file with no bindings left is dropped from the animation's list.",
        [
            new("item", "string", true, "Frame or shape address, or a selector of either."),
            new("property", "string", false, "The field, as in bind-token. Default: every bound field of the item."),
        ]),
        new("remove-token-file", "Drops a design token file from the animation's list and unbinds every field bound to it, keeping the numbers. The token file itself is not touched.",
        [
            new("alias", "string", true, "The file's alias, as describe shows it."),
        ]),
    ];

    private const string CopyDescription =
        "What to do when the texture is outside the animation file's folder: keep references it in place (default), copy copies it next to the file, overwrite copies over a different same-named file.";

    /// <summary>The op that lets a legacy UV file be opened; pass <see cref="EditSession.OpenAsync"/> whether a batch has it.</summary>
    public const string ConvertUv = "convert-uv-to-pixels";

    /// <summary>A minimal valid one-line ops file, shown first in <c>--schema</c> and in the wrong-shape error.</summary>
    public const string ExampleFile = "{\"ops\":[{\"op\":\"rename-chain\",\"chain\":\"Walk\",\"to\":\"Run\"}]}";

    /// <summary>Validates the text of an ops file: JSON shape, known ops, known fields, field types. Nothing is applied.</summary>
    public static OpsParse Parse(string json) => Parse(json, Specs);

    /// <summary>Validates an ops file against <paramref name="specs"/>, so the same parser serves every file kind.</summary>
    public static OpsParse Parse(string json, IReadOnlyList<OpSpec> specs)
    {
        JsonDocument doc;
        try { doc = JsonDocument.Parse(json); }
        catch (JsonException ex) { return Bad($"The ops file is not valid JSON: {ex.Message}"); }

        using (doc)
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("ops", out var array)
                || array.ValueKind != JsonValueKind.Array)
                return Bad($"The ops file must be an object with an \"ops\" array, not a bare array. Example: {ExampleFile}");

            var ops = new List<EditOp>();
            int index = 0;
            foreach (var element in array.EnumerateArray())
            {
                (EditOp? Op, string? Error) parsed;
                // Valid JSON can still escape half a surrogate pair, which no string holds.
                try { parsed = ParseOp(index, element, specs); }
                catch (InvalidOperationException ex) { return Bad($"op {index}: {ex.Message}"); }
                if (parsed.Error is not null) return Bad(parsed.Error);
                ops.Add(parsed.Op!);
                index++;
            }
            return new OpsParse(ops, null);
        }
    }

    private static (EditOp? Op, string? Error) ParseOp(int index, JsonElement element, IReadOnlyList<OpSpec> specs)
    {
        string At(string message) => $"op {index}: {message}";

        if (element.ValueKind != JsonValueKind.Object) return (null, At("must be an object."));
        if (!element.TryGetProperty("op", out var nameElement) || nameElement.ValueKind != JsonValueKind.String)
            return (null, At("needs a string \"op\" field."));

        var name = nameElement.GetString()!;
        var spec = specs.FirstOrDefault(s => s.Name == name);
        if (spec is null)
            return (null, At($"unknown op '{name}'." + OpHint(name, specs)));

        var values = new Dictionary<string, string>();
        foreach (var property in element.EnumerateObject())
        {
            if (property.Name == "op") continue;
            var field = spec.Fields.FirstOrDefault(f => f.Name == property.Name);
            if (field is null) return (null, At($"'{name}' has no field '{property.Name}'." + NameHints.For(property.Name, spec.Fields.Select(f => f.Name), "fields")));
            var typed = ReadValue(field, property.Value);
            if (typed is null)
                return (null, At($"field '{field.Name}' of '{name}' must be {FieldTypeText(field, property.Value)}."));
            var value = typed;
            if (field.Values is not null && !field.Values.Contains(value))
                return (null, At($"field '{field.Name}' of '{name}' must be one of {string.Join("|", field.Values)}, not '{value}'."));
            values[field.Name] = value;
        }

        var missing = spec.Fields.FirstOrDefault(f => f.Required && !values.ContainsKey(f.Name));
        if (missing is not null) return (null, At($"'{name}' needs the field '{missing.Name}'."));

        return (new EditOp(index, spec, values), null);
    }

    /// <summary>The field's value as text (numbers in invariant culture), or null when the JSON type does not match the field.</summary>
    private static string? ReadValue(OpField field, JsonElement value)
    {
        switch (field.Type)
        {
            case "integer" or "number" when value.ValueKind == JsonValueKind.String:
                return field.Relative ? ReadNumberText(field, value.GetString()!) : null;
            case "integer":
                return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var i)
                    ? i.ToString(CultureInfo.InvariantCulture) : null;
            case "boolean":
                return value.ValueKind is JsonValueKind.True or JsonValueKind.False
                    ? (value.GetBoolean() ? "true" : "false") : null;
            case "number":
                return value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var d) && double.IsFinite(d)
                    ? d.ToString("R", CultureInfo.InvariantCulture) : null;
            case "points":
                return ReadPoints(value);
            default:
                return value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        }
    }

    /// <summary>A relative value as typed, or an absolute one evaluated; null when <paramref name="text"/> is neither.</summary>
    private static string? ReadNumberText(OpField field, string text)
    {
        if (!NumericEdit.TryParse(text, out var edit)) return null;
        if (edit.IsRelative) return text;
        var value = edit.Apply(0m);
        if (field.Type == "integer" && (value != decimal.Truncate(value) || value is < int.MinValue or > int.MaxValue)) return null;
        return value.ToString(field.Type == "integer" ? "0" : null, CultureInfo.InvariantCulture);
    }

    /// <summary>A JSON array of [x, y] number pairs as "x,y;x,y;..." (invariant culture), or null when it is not one.</summary>
    private static string? ReadPoints(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Array) return null;
        var parts = new List<string>();
        foreach (var pair in value.EnumerateArray())
        {
            if (pair.ValueKind != JsonValueKind.Array || pair.GetArrayLength() != 2) return null;
            var coords = new List<string>();
            foreach (var n in pair.EnumerateArray())
            {
                if (n.ValueKind != JsonValueKind.Number || !n.TryGetDouble(out var d) || !double.IsFinite(d)) return null;
                coords.Add(d.ToString("R", CultureInfo.InvariantCulture));
            }
            parts.Add($"{coords[0]},{coords[1]}");
        }
        return string.Join(";", parts);
    }

    private static string FieldTypeText(OpField field, JsonElement value)
    {
        var relative = value.ValueKind == JsonValueKind.String && NumericEdit.TryParse(value.GetString(), out var edit) && edit.IsRelative;
        var a = field.Type == "integer" ? "an" : "a";
        return field.Type switch
        {
            "integer" or "number" when field.Relative => $"{a} {field.Type}, or a relative value such as +2",
            "integer" or "number" when relative => $"an absolute {field.Type}; '{value.GetString()}' is relative",
            "points" => "a list of absolute [x, y] number pairs, as [[x,y],[x,y],...]",
            _ => $"{a} {field.Type}",
        };
    }

    /// <summary>The nearest op name, or the whole list when nothing is close.</summary>
    internal static string OpHint(string name, IReadOnlyList<OpSpec> specs)
    {
        var hint = NameHints.For(name, specs.Select(s => s.Name), "ops");
        return hint.Contains("Did you mean") ? hint : $" Known ops: {string.Join(", ", specs.Select(s => s.Name))}.";
    }

    private static OpsParse Bad(string error) => new(null, error);

    /// <summary>
    /// Applies <paramref name="ops"/> to <paramref name="session"/>'s document in order and, only if every op
    /// succeeded and no check error code has more errors than before, saves once. Otherwise nothing is written, and a texture an op
    /// already copied is put back as it was. An empty or no-change batch writes nothing either unless a bound token's value changed, so the file stays byte-identical.
    /// </summary>
    /// <param name="pixels">Decodes the textures; without it the ops that set a texture or read pixels fail.</param>
    /// <param name="projectFolder">Where to look for the sequences that play a renamed or deleted chain; without it, only beside the file.</param>
    public static async Task<EditRunResult> ApplyAsync(
        EditSession session, IReadOnlyList<EditOp> ops, ITexturePixels? pixels = null, string? projectFolder = null)
    {
        EditRunResult run;
        try
        {
            run = await ApplyAllAsync(session, ops, pixels, projectFolder);
        }
        catch
        {
            session.Rollback.Restore();
            throw;
        }
        var notRestored = session.Rollback.Restore();
        return notRestored.Count == 0 ? run : run with { Result = run.Result with { Warnings = [.. run.Result.Warnings, .. notRestored] } };
    }

    private static async Task<EditRunResult> ApplyAllAsync(
        EditSession session, IReadOnlyList<EditOp> ops, ITexturePixels? pixels, string? projectFolder)
    {
        var before = CheckReport.Run(session.Document, session.Path);
        // Opening gave bound fields their tokens' new values, so the document differs from the file before any op.
        var changed = session.Rebaked.Select(c => AddressOf(session.Document, c.Owner)).ToList();
        var warnings = new List<string>();
        var notes = new List<string>();
        if (!before.Ok)
            warnings.Add($"The file already had {before.Errors.Count()} check error(s) before the edit.");
        var tokens = new TokenDocument(session.Document, session.Path);
        foreach (var file in session.Document.TokenFiles)
            if (!File.Exists(tokens.FullPathOf(file)))
                warnings.Add($"Token file '{file.Path}' was not found, so the fields bound to it keep their stored values.");

        var tsxBefore = session.IsNativeTsx ? TsxOpPolicy.Take(session) : null;
        // No sequence can play a .tsx, and none plays a new file.
        var chainsBefore = session.IsNativeTsx || session.OutPath is not null ? null : BrokenSequenceBlocks.ChainsAtRisk(session.Document, ops);
        var sequenceFiles = new Lazy<SequenceFiles>(() => new SequenceFiles(session.Path, projectFolder));
        var renames = new ChainRenames(session.Document.AnimationChains);

        // The editor's commands put a token-bound value back after changing it, which is not what the op was asked for.
        var kept = new List<KeptBoundValue>();
        session.Undo.BoundValuesKept += kept.AddRange;

        foreach (var op in ops)
        {
            // No file or animation name can hold one, and the path functions throw on it.
            if (op.Values.FirstOrDefault(v => v.Value.Contains('\0')).Key is { } field)
                return FailedOp(warnings, op, "", Fail($"{field} cannot contain a null character.", EditErrorCode.InvalidValue));

            var refused = TsxOpPolicy.Check(session, op);
            if (refused is not null)
                return new EditRunResult(
                    new EditResult([], [$"op {op.Index} ({op.Spec.Name}): {refused.Errors[0]}"], warnings, refused.ErrorCodes),
                    [op.Index]);

            // The sequences play the original, which keeps its names.
            if (session.OutPath is not null && op.Spec.Name == "rename-chain" && OptionalFlag(op, "updateSequences") == true)
                return FailedOp(warnings, op, "", Fail("updateSequences and --out do not go together: the .seqj files play the original, which keeps the old name. "
                    + "Leave out updateSequences to rename only in the new file, or leave out --out to rename in the original and its .seqj files.", EditErrorCode.InvalidValue));

            var expansion = SelectorExpander.Expand(session.Document, op);
            if (expansion.Ops is null)
                return new EditRunResult(
                    new EditResult([], [$"op {op.Index} ({op.Spec.Name}): {expansion.Error}"], warnings, [expansion.Code]),
                    [op.Index]);

            EditRunResult TargetFailed(EditResult result, string? target) =>
                FailedOp(warnings, op, target is null ? "" : $"target {target}: ", result);

            // Every target first: changing one can change what a later one inherits.
            var targets = new List<ExpandedOp>();
            foreach (var target in expansion.Ops)
            {
                var resolved = NumberFields.ResolveRelative(target.Op, field => CurrentValue(session.Document, target.Op, field));
                if (resolved.Error is not null) return TargetFailed(resolved.Error, target.Target);
                targets.Add(target with { Op = resolved.Op });
            }

            foreach (var target in targets)
            {
                var result = await ApplyOneAsync(session, target.Op, pixels);
                if (!result.Success) return TargetFailed(result, target.Target);
                changed.AddRange(result.ChangedItems);
                warnings.AddRange(result.Warnings);
                notes.AddRange(result.Notes);
                if (kept.Count > 0) return TargetFailed(BoundValueFail(session, kept[0]), target.Target);
                if (op.Spec.Name == "rename-chain" && OptionalFlag(op, "updateSequences") == true)
                    renames.Add(session.Document.AnimationChains.First(chain => chain.Name == op.Values["to"].Trim()));
            }
        }

        var after = CheckReport.Run(session.Document, session.Path);
        var added = CheckReport.NewErrors(before, after);
        if (added.Count > 0)
            return new EditRunResult(
                new EditResult([], added.Select(i => $"The edit would raise the count of check errors [{i.Code}]: {i.Message}").ToList(), warnings,
                added.Select(_ => EditErrorCode.WouldBreakFile).ToList()),
                added.Select(_ => (int?)null).ToList());

        if (tsxBefore is not null && TsxOpPolicy.CheckWritable(session, tsxBefore) is { } unwritable)
            return new EditRunResult(
                new EditResult([], unwritable.Errors, warnings, unwritable.ErrorCodes),
                unwritable.Errors.Select(_ => (int?)null).ToList());

        if (changed.Count == 0 && session.OutPath is null)
            return new EditRunResult(new EditResult([], [], warnings), []);

        var renamed = renames.Changed;
        if (renamed.Count > 0)
        {
            var updated = SequenceChainRenameEdit.Run(sequenceFiles.Value, session.Path, renamed, session.Rollback);
            if (!updated.Success)
                return new EditRunResult(updated with { Warnings = warnings }, updated.Errors.Select(_ => (int?)null).ToList());
            changed.AddRange(updated.ChangedItems);
            notes.AddRange([.. updated.Notes, sequenceFiles.Value.Note(unreadable: 0)]);
        }

        var save = session.Save();
        if (!save.Success)
            return new EditRunResult(new EditResult([], save.Errors, warnings, save.ErrorCodes), save.Errors.Select(_ => (int?)null).ToList());
        session.Rollback.Forget();
        notes.AddRange(save.Notes);

        // A .tsx save leaves out what a tileset cannot hold (a chain with no frames), so the document says nothing about the saved file.
        if (!session.IsNativeTsx) warnings.AddRange(CheckReport.RaisedWarnings(before, after));
        if (chainsBefore is not null)
        {
            // An updated block may play a chain that a later op of the batch deleted or renamed.
            var (broken, looked) = BrokenSequenceBlocks.Find(session.Document, session.Path, chainsBefore.Concat(renamed.Values), sequenceFiles);
            warnings.AddRange(broken);
            notes.AddRange(looked.Except(notes));
        }
        return new EditRunResult(new EditResult(changed.Distinct().ToList(), [], warnings.Concat(save.Warnings).ToList()) { Notes = notes }, []);
    }

    /// <summary><c>Walk/0 RelativeX is bound to the token {Boss:Eye.Spread}</c>.</summary>
    internal static string BoundTo(AnimationChainListSave doc, KeptBoundValue kept)
    {
        return $"{AddressOf(doc, kept.Owner)} {kept.Property} is bound to the token {TokenBindings.Find(kept.Owner, kept.Property)!.ReferenceText}";
    }

    /// <summary>The address of a frame or shape of <paramref name="doc"/>.</summary>
    internal static string AddressOf(AnimationChainListSave doc, object owner)
    {
        var (chain, frame) = doc.AnimationChains.SelectMany(c => c.Frames, (c, f) => (c, f))
            .First(x => ReferenceEquals(x.f, owner) || x.f.ShapesSave?.Shapes.Contains(owner) == true);
        return $"{chain.Name}/{chain.Frames.IndexOf(frame)}" + (owner is ShapeSave shape ? $"/{EditAddress.TypeName(shape)}/{shape.Name}" : "");
    }

    private static EditResult BoundValueFail(EditSession session, KeptBoundValue kept)
    {
        var doc = session.Document;
        var token = TokenBindings.Find(kept.Owner, kept.Property)!;
        var file = doc.TokenFiles.FirstOrDefault(f => f.Alias == token.Alias)?.Path ?? $"the token file '{token.Alias}'";
        return Fail($"{BoundTo(doc, kept)}, so this op cannot change it. "
            + $"Change {token.Path} in {file} with that file's set-token, or unbind the field with unbind-token.", EditErrorCode.TokenBound);
    }

    /// <summary>The run's result when an op failed: each error prefixed with the op and <paramref name="where"/>.</summary>
    internal static EditRunResult FailedOp(List<string> warnings, EditOp op, string where, EditResult result)
    {
        var errors = result.Errors.Select(e => $"op {op.Index} ({op.Spec.Name}): {where}{e}").ToList();
        return new EditRunResult(new EditResult([], errors, warnings, result.ErrorCodes), errors.Select(_ => (int?)op.Index).ToList());
    }

    /// <summary>What a relative value of <paramref name="field"/> starts from, or why the op's target cannot be resolved.</summary>
    private static (decimal Value, EditResult? Error) CurrentValue(AnimationChainListSave doc, EditOp op, OpField field)
    {
        decimal value = 0;
        EditResult Take(float current)
        {
            value = NumericEdit.ToDecimal(current);
            return new EditResult([], [], []);
        }

        EditResult Color(AnimationChainSave chain, AnimationFrameSave frame)
        {
            var inherited = EffectiveFrameColor.Resolve(chain.Frames, chain.Frames.IndexOf(frame));
            int unset = EffectiveFrameColor.ChannelDefault(inherited.Operation);
            return field.Name switch
            {
                "red" => Take(frame.Red ?? inherited.Red ?? unset),
                "green" => Take(frame.Green ?? inherited.Green ?? unset),
                "blue" => Take(frame.Blue ?? inherited.Blue ?? unset),
                _ => Take(frame.Alpha ?? inherited.Alpha ?? 255),
            };
        }

        var found = op.Spec.Name switch
        {
            "set-chain-length" => WithChain(doc, op, chain => Take(chain.Frames.Sum(f => f.FrameLength))),
            "set-frame-length" => WithFrame(doc, op, (_, frame) => Take(frame.FrameLength)),
            "set-frame-region" => WithFrame(doc, op, (_, frame) => Take(field.Name switch
            {
                "x" => FrameDisplayValues.GetPixelX(frame),
                "y" => FrameDisplayValues.GetPixelY(frame),
                "width" => FrameDisplayValues.GetPixelWidth(frame),
                _ => FrameDisplayValues.GetPixelHeight(frame),
            })),
            "set-frame-offset" => WithFrame(doc, op, (_, frame) => Take(field.Name == "x" ? frame.RelativeX : frame.RelativeY)),
            "set-frame-scale" => WithFrame(doc, op, (_, frame) => Take(field.Name == "x" ? frame.ScaleX : frame.ScaleY)),
            "set-frame-color" => WithFrame(doc, op, Color),
            "set-polygon-point" => WithShape<PolygonSave>(doc, op, "polygon", polygon =>
            {
                int index = Integer(op, "index")!.Value;
                if (ShapeEdit.CheckPoint(polygon, index) is { } bad) return bad;
                return Take(field.Name == "x" ? polygon.Points[index].X : polygon.Points[index].Y);
            }),
            _ => field.Name switch
            {
                "x" => WithShape<ShapeSave>(doc, op, "shape", shape => Take(shape.X)),
                "y" => WithShape<ShapeSave>(doc, op, "shape", shape => Take(shape.Y)),
                "scaleX" => WithShape<AARectSave>(doc, op, "rect", rect => Take(rect.ScaleX)),
                "scaleY" => WithShape<AARectSave>(doc, op, "rect", rect => Take(rect.ScaleY)),
                "radius" => WithShape<CircleSave>(doc, op, "circle", circle => Take(circle.Radius)),
                _ => throw new InvalidOperationException($"No current value for '{field.Name}' of '{op.Spec.Name}'."),
            },
        };
        return (value, found.Success ? null : found);
    }

    private static Task<EditResult> ApplyOneAsync(EditSession session, EditOp op, ITexturePixels? pixels)
    {
        var doc = session.Document;
        switch (op.Spec.Name)
        {
            case "rename-chain":
            {
                var chain = EditAddress.ResolveChain(doc, op.Values["chain"]);
                return Task.FromResult(chain.Ok
                    ? RenameEdit.CheckAddressable("Chain", op.Values["to"]) ?? RenameEdit.RenameChain(session.ProjectManager, session.Commands, chain.Value!, op.Values["to"])
                    : Fail(chain.Error!, chain.Code));
            }
            case "rename-shape":
            {
                var shape = EditAddress.ResolveShape(doc, op.Values["shape"]);
                return Task.FromResult(shape.Ok
                    ? RenameEdit.CheckAddressable("Shape", op.Values["to"]) ?? RenameEdit.RenameShape(session.Commands, session.ObjectFinder, shape.Value!, op.Values["to"])
                    : Fail(shape.Error!, shape.Code));
            }
            case "set-frame-texture":
                return Task.FromResult(pixels is null ? NoPixels : SetFrameTexture(session, op, pixels));
            case "clear-frame-texture":
                return Task.FromResult(WithFrame(doc, op, (chain, frame) => PropertyEdit.ClearFrameTexture(session.Commands, chain, frame)));
            case "add-chain":
                return Task.FromResult(StructureEdit.AddChain(session.ProjectManager, session.Commands, op.Values["name"]));
            case "delete-chain":
                return Task.FromResult(WithChain(doc, op, c => StructureEdit.DeleteChain(session.ProjectManager, session.Commands, c)));
            case "duplicate-chain":
                return Task.FromResult(WithChain(doc, op, c =>
                    StructureEdit.DuplicateChain(session.ProjectManager, session.Commands, c, op.Values.GetValueOrDefault("name"), Axis(op, "flip"))));
            case "import-chain":
                return Task.FromResult(StructureEdit.ImportChains(
                    session.ProjectManager, session.Commands,
                    Path.GetFullPath(Path.Combine(Path.GetDirectoryName(session.Path) ?? string.Empty, op.Values["from"])),
                    op.Values["chain"], op.Values.GetValueOrDefault("name")));
            case "import-frames":
                return Task.FromResult(WithNamedChain(doc, op, "to", to => StructureEdit.ImportFrames(
                    session.ProjectManager, session.Commands,
                    Path.GetFullPath(Path.Combine(Path.GetDirectoryName(session.Path) ?? string.Empty, op.Values["from"])),
                    op.Values["frame"], to, Integer(op, "index"))));
            case "reorder-chain":
                return Task.FromResult(WithChain(doc, op, c =>
                    StructureEdit.ReorderChain(session.ProjectManager, session.Commands, c, int.Parse(op.Values["index"], CultureInfo.InvariantCulture))));
            case "sort-chains":
                return Task.FromResult(StructureEdit.SortChains(session.ProjectManager, session.Commands));
            case "add-frame":
                return Task.FromResult(pixels is null ? NoPixels : AddFrame(session, op, pixels));
            case "add-frames-grid":
                return Task.FromResult(pixels is null ? NoPixels : AddFramesGrid(session, op, pixels));
            case "delete-frame":
                return Task.FromResult(WithFrame(doc, op, (chain, frame) => StructureEdit.DeleteFrame(session.Commands, chain, frame)));
            case "duplicate-frame" when op.Values.ContainsKey("to") || op.Values.ContainsKey("index"):
                return Task.FromResult(DuplicateFramesTo(session, op));
            case "duplicate-frame":
                return Task.FromResult(WithFrame(doc, op, (chain, frame) => StructureEdit.DuplicateFrame(session.Commands, chain, frame)));
            case "reorder-frame":
                return Task.FromResult(WithFrame(doc, op, (chain, frame) =>
                    StructureEdit.ReorderFrame(session.Commands, chain, frame, int.Parse(op.Values["index"], CultureInfo.InvariantCulture))));
            case "set-chain-loop":
                return Task.FromResult(WithChain(doc, op, c => PropertyEdit.SetChainLoop(session.Commands, c, Flag(op, "value"))));
            case "set-chain-pingpong":
                return Task.FromResult(WithChain(doc, op, c => PropertyEdit.SetChainPingPong(session.Commands, c, Flag(op, "value"))));
            case "set-chain-reverse":
                return Task.FromResult(WithChain(doc, op, c => PropertyEdit.SetChainReverse(session.Commands, c, Flag(op, "value"))));
            case "set-chain-locked":
                return Task.FromResult(WithChain(doc, op, c => PropertyEdit.SetChainLocked(session.Commands, c, Flag(op, "value"))));
            case "set-chain-length":
                return Task.FromResult(WithChain(doc, op, c => PropertyEdit.SetChainLength(
                    session.ProjectManager, session.Commands, c, Number(op, "length")!.Value, op.Values.GetValueOrDefault("mode") == "even")));
            case "invert-frame-order":
                return Task.FromResult(WithChain(doc, op, c => StructureEdit.InvertFrameOrder(session.Commands, c)));
            case "flip-chain":
                return Task.FromResult(WithChain(doc, op, c => StructureEdit.FlipChain(session.Commands, c, Axis(op, "axis"))));
            case "justify-offsets-bottom":
                return Task.FromResult(WithChain(doc, op, c => PropertyEdit.JustifyOffsetsBottom(session.Commands, c)));
            case "set-frame-length":
                return Task.FromResult(WithFrame(doc, op, (chain, frame) =>
                    PropertyEdit.SetFrameLength(session.ProjectManager, session.Commands, chain, frame, Number(op, "length")!.Value)));
            case "set-frame-region":
                return Task.FromResult(SetFrameRegion(session, op));
            case "replace-region":
                return Task.FromResult(pixels is null ? NoPixels : ReplaceRegion(session, op, pixels));
            case "fit-region-to-pixels":
                return Task.FromResult(FitRegionToPixels(session, op, pixels));
            case "set-frame-offset":
                return Task.FromResult(WithFrame(doc, op, (chain, frame) =>
                    PropertyEdit.SetFrameOffset(session.Commands, chain, frame, Number(op, "x"), Number(op, "y"), OptionalFlag(op, "withShapes") == true)));
            case "set-frame-scale":
                return Task.FromResult(WithFrame(doc, op, (chain, frame) =>
                    PropertyEdit.SetFrameScale(session.Commands, chain, frame, Number(op, "x"), Number(op, "y"))));
            case "set-frame-color":
                return Task.FromResult(WithFrame(doc, op, (chain, frame) => PropertyEdit.SetFrameColor(session.Commands, chain, frame,
                    new FrameColorEdit(Integer(op, "red"), Integer(op, "green"), Integer(op, "blue"), Integer(op, "alpha"),
                        op.Values.GetValueOrDefault("operation") switch { "multiply" => ColorOperation.Multiply, "add" => ColorOperation.Add, _ => null }))));
            case "set-frame-flip":
                return Task.FromResult(WithFrame(doc, op, (chain, frame) =>
                    PropertyEdit.SetFrameFlip(session.Commands, chain, frame, OptionalFlag(op, "flipH"), OptionalFlag(op, "flipV"), OptionalFlag(op, "flipDiagonal"))));
            case "add-shape":
                return Task.FromResult(WithFrame(doc, op, (_, frame) =>
                    ShapeEdit.AddShape(session.Commands, session.ObjectFinder, frame, op.Values["type"], op.Values.GetValueOrDefault("name"))));
            case "delete-shape":
                return Task.FromResult(WithShape<ShapeSave>(doc, op, "shape", shape => ShapeEdit.DeleteShape(session.Commands, session.ObjectFinder, shape)));
            case "duplicate-shape" when op.Values.ContainsKey("to"):
                return Task.FromResult(WithShape<ShapeSave>(doc, op, "shape", shape =>
                    WithTargetFrames(doc, op, targets => ShapeEdit.DuplicateShapeTo(session.Commands, shape, targets!))));
            case "duplicate-shape":
                return Task.FromResult(WithShape<ShapeSave>(doc, op, "shape", shape => ShapeEdit.DuplicateShape(session.Commands, session.ObjectFinder, shape)));
            case "set-rect":
                return Task.FromResult(WithShape<AARectSave>(doc, op, "rect", rect =>
                    ShapeEdit.SetRect(session.Commands, session.ObjectFinder, rect, Number(op, "x"), Number(op, "y"), Number(op, "scaleX"), Number(op, "scaleY"))));
            case "match-frame-size":
                return Task.FromResult(WithShape<AARectSave>(doc, op, "rect", rect =>
                    ShapeEdit.MatchFrameSize(session.Commands, session.ObjectFinder, rect)));
            case "fit-rect-to-pixels":
                return Task.FromResult(WithShape<AARectSave>(doc, op, "rect", rect => pixels is null
                    ? NoPixels
                    : ShapeEdit.FitRectToPixels(session.ProjectManager, session.Commands, session.ObjectFinder, rect, pixels)));
            case "set-circle":
                return Task.FromResult(WithShape<CircleSave>(doc, op, "circle", circle =>
                    ShapeEdit.SetCircle(session.Commands, session.ObjectFinder, circle, Number(op, "x"), Number(op, "y"), Number(op, "radius"))));
            case "set-polygon":
                return Task.FromResult(WithShape<PolygonSave>(doc, op, "polygon", polygon =>
                {
                    var bound = TokenProperties.Of(polygon).Where(p => TokenBindings.Find(polygon, p) is not null)
                        .Select(p => (Property: p, Value: TokenProperties.Get(polygon, p))).ToList();
                    var result = ShapeEdit.SetPolygon(session.Commands, session.ObjectFinder, polygon, Number(op, "x"), Number(op, "y"), Points(op));
                    // The editor's guard leaves a new number of points alone, but the next re-bake would move the bound one back.
                    return result.Success && bound.FirstOrDefault(b => TokenProperties.Get(polygon, b.Property) != b.Value).Property is { } property
                        ? BoundValueFail(session, new KeptBoundValue(polygon, property))
                        : result;
                }));
            case "flip-polygon":
                return Task.FromResult(WithShape<PolygonSave>(doc, op, "polygon", polygon =>
                    ShapeEdit.FlipPolygon(session.Commands, session.ObjectFinder, polygon, op.Values["axis"] == "horizontal")));
            case "add-polygon-point":
                return Task.FromResult(WithShape<PolygonSave>(doc, op, "polygon", polygon => ShapeEdit.AddPolygonPoint(
                    session.Commands, session.ObjectFinder, polygon, Number(op, "x")!.Value, Number(op, "y")!.Value, Integer(op, "index"))));
            case "set-polygon-point":
                return Task.FromResult(WithShape<PolygonSave>(doc, op, "polygon", polygon => ShapeEdit.SetPolygonPoint(
                    session.Commands, session.ObjectFinder, polygon, Integer(op, "index")!.Value, Number(op, "x"), Number(op, "y"))));
            case "delete-polygon-point":
                return Task.FromResult(WithShape<PolygonSave>(doc, op, "polygon", polygon =>
                    ShapeEdit.DeletePolygonPoint(session.Commands, session.ObjectFinder, polygon, Integer(op, "index")!.Value)));
            case "set-shape-common":
                return Task.FromResult(WithShape<ShapeSave>(doc, op, "shape", shape =>
                    ShapeEdit.SetCommon(session.Commands, session.ObjectFinder, shape, Number(op, "x"), Number(op, "y"))));
            case "add-frame-event":
                return Task.FromResult(WithFrame(doc, op, (chain, frame) =>
                    FrameDetailEdit.AddFrameEvent(session.Commands, chain, frame, op.Values["name"], op.Values.GetValueOrDefault("data"))));
            case "set-frame-event":
                return Task.FromResult(WithEvent(doc, op, e => FrameDetailEdit.SetFrameEvent(
                    session.Commands, e.Chain, e.Frame, e.Index, op.Values.GetValueOrDefault("name"), op.Values.GetValueOrDefault("data"))));
            case "duplicate-frame-event":
                return Task.FromResult(WithEvent(doc, op, e =>
                    WithTargetFrames(doc, op, targets => FrameDetailEdit.DuplicateFrameEvent(session.Commands, e, targets))));
            case "delete-frame-event":
                return Task.FromResult(WithEvent(doc, op, e => FrameDetailEdit.DeleteFrameEvent(session.Commands, e.Chain, e.Frame, e.Index)));
            case "set-frame-keyframe":
                return Task.FromResult(WithFrame(doc, op, (chain, frame) => FrameDetailEdit.SetFrameKeyframe(
                    session.Commands, chain, frame, FrameGroup(op), Flag(op, "value"))));
            case "set-frame-keyframe-curve":
                return Task.FromResult(WithFrame(doc, op, (chain, frame) => FrameDetailEdit.SetFrameKeyframeCurve(
                    session.Commands, chain, frame, FrameGroup(op), Curve(op))));
            case "set-shape-keyframe":
                return Task.FromResult(WithShape<ShapeSave>(doc, op, "shape", shape => FrameDetailEdit.SetShapeKeyframe(
                    session.Commands, session.ObjectFinder, shape, ShapeGroup(op), Flag(op, "value"))));
            case "set-shape-keyframe-curve":
                return Task.FromResult(WithShape<ShapeSave>(doc, op, "shape", shape => FrameDetailEdit.SetShapeKeyframeCurve(
                    session.Commands, session.ObjectFinder, shape, ShapeGroup(op), Curve(op))));
            case "reorder-shape":
                return Task.FromResult(WithShape<ShapeSave>(doc, op, "shape", shape => FrameDetailEdit.ReorderShape(
                    session.Commands, session.ObjectFinder, shape, int.Parse(op.Values["index"], CultureInfo.InvariantCulture))));
            case "clear-frame-color":
                return Task.FromResult(WithFrame(doc, op, (chain, frame) => FrameDetailEdit.ClearFrameColor(
                    session.Commands, chain, frame,
                    new FrameColorClear(OptionalFlag(op, "red") == true, OptionalFlag(op, "green") == true, OptionalFlag(op, "blue") == true,
                        OptionalFlag(op, "alpha") == true, OptionalFlag(op, "operation") == true))));
            case "set-chain-owner-tile":
                return Task.FromResult(WithChain(doc, op, c => SetOwnerTile(session, op, c)));
            case ConvertUv:
                return Task.FromResult(new EditResult(session.ConvertedFromUv ? ["regions"] : [], [], []));
            case "set-unit":
                return Task.FromResult(PropertyEdit.SetTimeUnit(session.ProjectManager, session.Commands,
                    op.Values["unit"] == "millisecond" ? TimeMeasurementUnit.Millisecond : TimeMeasurementUnit.Second));
            case "bind-token":
                return Task.FromResult(WithItem(doc, op, item => op.Values["property"].Split(',', StringSplitOptions.TrimEntries)
                    .Select(property => TokenEdit.Bind(session, op.Values["item"], item, property, op.Values["token"], op.Values.GetValueOrDefault("file")))
                    .Aggregate((all, one) => !all.Success ? all : !one.Success ? one : all.ChangedItems.Count > 0 ? all : one)));
            case "unbind-token":
                return Task.FromResult(WithItem(doc, op, item => TokenEdit.Unbind(session, op.Values["item"], item, op.Values.GetValueOrDefault("property"))));
            case "remove-token-file":
                return Task.FromResult(TokenEdit.RemoveFile(session, op.Values["alias"]));
            default:
                return Task.FromResult(Fail($"Unhandled op '{op.Spec.Name}'.", EditErrorCode.InvalidValue));
        }
    }

    private static EditResult SetOwnerTile(EditSession session, EditOp op, AnimationChainSave chain)
    {
        var hasTile = op.Values.ContainsKey("tile");
        var clear = OptionalFlag(op, "clear") == true;
        if (hasTile == clear)
            return Fail("set-chain-owner-tile needs exactly one of tile and clear.", EditErrorCode.InvalidValue);
        if (hasTile && Integer(op, "tile")!.Value < 0)
            return Fail("The tile id cannot be negative.", EditErrorCode.InvalidValue);

        return hasTile
            ? TsxEdit.SetChainOwnerTile(session.ProjectManager, session.Commands, chain, (uint)Integer(op, "tile")!.Value)
            : TsxEdit.ClearChainOwnerTile(session.ProjectManager, session.Commands, chain);
    }

    private static EditResult SetFrameTexture(EditSession session, EditOp op, ITextureProbe probe) => WithFrame(session.Document, op, (chain, frame) =>
    {
        // Before the texture is resolved, since that may copy the file.
        if (chain.IsLocked) return StructureEdit.LockedFail(chain);

        var resolved = ResolveTexture(session, op);
        return resolved.AbsolutePath is null
            ? resolved.Result
            : FrameTextureEdit.SetResolved(session.ProjectManager, session.Commands, [frame], resolved.AbsolutePath, probe);
    });

    /// <summary>The op's texture as an absolute path inside the project, after applying its <c>copy</c> choice.</summary>
    private static TextureResolveResult ResolveTexture(EditSession session, EditOp op)
    {
        var folder = Path.GetDirectoryName(session.Path) ?? string.Empty;
        var absolute = TexturePathHelper.ResolveDisplayPath(op.Values["texture"], folder);
        if (!File.Exists(absolute))
            return new TextureResolveResult(null, Fail($"Could not load image: {absolute}", EditErrorCode.TextureNotFound));

        var choice = (op.Values.GetValueOrDefault("copy") ?? "keep") switch
        {
            "copy" => TextureCopyChoice.Copy,
            "overwrite" => TextureCopyChoice.Overwrite,
            _ => TextureCopyChoice.KeepInPlace,
        };
        try
        {
            // Copied now, since this op and later ones read the copy's size; a failed batch undoes it.
            if (FrameTextureEdit.Resolved(session.ProjectManager, absolute, out var plan) is { } done) return done;
            if (choice is not TextureCopyChoice.KeepInPlace) session.Rollback.Remember(plan!.DestinationPath);
            return FrameTextureEdit.ApplyChoice(plan!, choice);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new TextureResolveResult(null, Fail($"Could not copy: {ex.Message}", EditErrorCode.TextureCopyFailed));
        }
    }

    private static EditResult AddFrame(EditSession session, EditOp op, ITextureProbe probe)
    {
        var chain = EditAddress.ResolveChain(session.Document, op.Values["chain"]);
        if (!chain.Ok) return Fail(chain.Error!, chain.Code);

        FramePixelRegion? region = null;
        if (op.Values.TryGetValue("region", out var text))
        {
            var parsed = ParseRegion(text);
            if (parsed.Region is null) return Fail(parsed.Error!, EditErrorCode.InvalidValue);
            region = parsed.Region;
        }

        float? length = op.Values.TryGetValue("length", out var lengthText)
            ? float.Parse(lengthText, CultureInfo.InvariantCulture)
            : null;

        var resolved = ResolveTexture(session, op);
        if (resolved.AbsolutePath is null) return resolved.Result;

        return StructureEdit.AddFrame(
            session.ProjectManager, session.Commands, chain.Value!, resolved.AbsolutePath, region, length, probe);
    }

    private static EditResult AddFramesGrid(EditSession session, EditOp op, ITextureProbe probe)
    {
        var chain = EditAddress.ResolveChain(session.Document, op.Values["chain"]);
        if (!chain.Ok) return Fail(chain.Error!, chain.Code);

        var resolved = ResolveTexture(session, op);
        if (resolved.AbsolutePath is null) return resolved.Result;

        return StructureEdit.AddFramesGrid(
            session.ProjectManager, session.Commands, chain.Value!, resolved.AbsolutePath,
            Integer(op, "cellWidth")!.Value, Integer(op, "cellHeight")!.Value, Integer(op, "columns")!.Value, Integer(op, "rows")!.Value,
            Integer(op, "start") ?? 0, Integer(op, "count"), Number(op, "frameLength"), probe);
    }

    private static EditResult DuplicateFramesTo(EditSession session, EditOp op)
    {
        var sources = SelectorExpander.ResolveFrameList(session.Document, op.Values["frame"]);
        if (sources.Frames is null) return Fail(sources.Error!, sources.Code);

        AnimationChainSave? to = null;
        if (op.Values.TryGetValue("to", out var name))
        {
            var chain = EditAddress.ResolveChain(session.Document, name);
            if (!chain.Ok) return Fail(chain.Error!, chain.Code);
            to = chain.Value;
        }
        return StructureEdit.DuplicateFramesTo(session.ProjectManager, session.Commands, sources.Frames, to, Integer(op, "index"));
    }

    /// <summary>Runs <paramref name="apply"/> with the frames the op's <c>to</c> names, or null when it has none.</summary>
    private static EditResult WithTargetFrames(AnimationChainListSave doc, EditOp op, Func<IReadOnlyList<FrameRef>?, EditResult> apply)
    {
        if (!op.Values.TryGetValue("to", out var address)) return apply(null);
        var targets = SelectorExpander.ResolveFrames(doc, address);
        return targets.Frames is null ? Fail(targets.Error!, targets.Code) : apply(targets.Frames);
    }

    private static EditResult SetFrameRegion(EditSession session, EditOp op)
    {
        var edit = new FrameRegionEdit(Integer(op, "x"), Integer(op, "y"), Integer(op, "width"), Integer(op, "height"));
        if (op.Values.TryGetValue("region", out var text))
        {
            if (edit != default)
                return Fail("Give either region or x, y, width and height, not both.", EditErrorCode.InvalidValue);
            var parsed = ParseRegion(text);
            if (parsed.Region is not { } r) return Fail(parsed.Error!, EditErrorCode.InvalidValue);
            edit = new FrameRegionEdit(r.X, r.Y, r.Width, r.Height);
        }
        return WithFrame(session.Document, op, (chain, frame) =>
            PropertyEdit.SetFrameRegion(session.ProjectManager, session.Commands, chain, frame, edit));
    }

    private static EditResult ReplaceRegion(EditSession session, EditOp op, ITextureProbe probe)
    {
        var (from, badFrom) = ParseRegion(op.Values["from"]);
        if (from is null) return Fail(badFrom!, EditErrorCode.InvalidValue);
        var (to, badTo) = ParseRegion(op.Values["to"]);
        if (to is null) return Fail(badTo!, EditErrorCode.InvalidValue);

        var folder = Path.GetDirectoryName(session.Path) ?? string.Empty;
        var found = PropertyEdit.FramesShowing(session.Document, folder, from.Value, op.Values.GetValueOrDefault("fromTexture"));
        if (found.Frames is null) return found.Error!;
        if (session.IsNativeTsx && (to.Value.Width, to.Value.Height) != (from.Value.Width, from.Value.Height))
            return Fail($"The frames of a chain in a .tsx share one size, so replace-region cannot change it. Give to a box of {from.Value.Width}x{from.Value.Height}, "
                + $"or resize a whole chain with set-frame-region {FramePair.AddressOf(found.Frames[0])} region={op.Values["to"]}.", EditErrorCode.NotSupportedInTsx);

        string? texture = null;
        if (op.Values.ContainsKey("texture"))
        {
            // Before the texture is resolved, since that may copy the file.
            if (found.Frames.FirstOrDefault(f => f.Chain.IsLocked) is { } locked) return StructureEdit.LockedFail(locked.Chain);
            var resolved = ResolveTexture(session, op);
            if (resolved.AbsolutePath is null) return resolved.Result;
            texture = resolved.AbsolutePath;
        }
        return PropertyEdit.ReplaceRegion(session.ProjectManager, session.Commands, found.Frames, to.Value, texture, probe);
    }

    private static readonly EditResult NoPixels = Fail("Reading a texture is not available here.", EditErrorCode.Refused);

    private static EditResult FitRegionToPixels(EditSession session, EditOp op, ITexturePixels? pixels)
    {
        if (pixels is null) return NoPixels;
        var (x, y) = (Integer(op, "x"), Integer(op, "y"));
        if (x is null != y is null) return Fail("Give both x and y, or neither to start from the middle of each frame.", EditErrorCode.InvalidValue);
        return WithFrame(session.Document, op, (chain, frame) => PropertyEdit.FitRegionToPixels(
            session.ProjectManager, session.Commands, chain, frame, x is { } px && y is { } py ? (px, py) : null, pixels));
    }

    private static (FramePixelRegion? Region, string? Error) ParseRegion(string text)
    {
        var parts = text.Split(',');
        if (parts.Length != 4 || !parts.All(p => int.TryParse(p.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out _) && !p.Trim().StartsWith('+')))
            return (null, $"The region '{text}' must be four whole pixel numbers: x,y,width,height, all absolute. To change or shift one of them, use its own field on set-frame-region (x=+16).");
        var n = parts.Select(p => int.Parse(p.Trim(), CultureInfo.InvariantCulture)).ToArray();
        return (new FramePixelRegion(n[0], n[1], n[2], n[3]), null);
    }

    private static ChainFlip Axis(EditOp op, string field) => op.Values.GetValueOrDefault(field) switch
    {
        "horizontal" => ChainFlip.Horizontal,
        "vertical" => ChainFlip.Vertical,
        "diagonal" => ChainFlip.Diagonal,
        _ => ChainFlip.None,
    };

    private static bool Flag(EditOp op, string field) => op.Values[field] == "true";

    private static bool? OptionalFlag(EditOp op, string field) => op.Values.TryGetValue(field, out var v) ? v == "true" : null;

    private static float? Number(EditOp op, string field) =>
        op.Values.TryGetValue(field, out var v) ? float.Parse(v, CultureInfo.InvariantCulture) : null;

    private static int? Integer(EditOp op, string field) =>
        op.Values.TryGetValue(field, out var v) ? int.Parse(v, CultureInfo.InvariantCulture) : null;

    private static IReadOnlyList<(float X, float Y)>? Points(EditOp op) =>
        op.Values.TryGetValue("points", out var text)
            ? text.Length == 0
                ? []
                : text.Split(';').Select(pair =>
                {
                    var xy = pair.Split(',');
                    return (float.Parse(xy[0], CultureInfo.InvariantCulture), float.Parse(xy[1], CultureInfo.InvariantCulture));
                }).ToList()
            : null;

    /// <summary>Resolves the op's shape address and checks it is a <typeparamref name="T"/> (<paramref name="typeWord"/> names it in the message).</summary>
    private static EditResult WithShape<T>(AnimationChainListSave doc, EditOp op, string typeWord, Func<T, EditResult> apply)
        where T : ShapeSave
    {
        var shape = EditAddress.ResolveShape(doc, op.Values["shape"]);
        if (!shape.Ok) return Fail(shape.Error!, shape.Code);
        return shape.Value is T typed
            ? apply(typed)
            : Fail($"'{op.Values["shape"]}' is a {EditAddress.TypeName(shape.Value!)}, but {op.Spec.Name} needs a {typeWord}.", EditErrorCode.WrongShapeType);
    }

    /// <summary>Applies to the frame or shape the op's <c>item</c> addresses.</summary>
    private static EditResult WithItem(AnimationChainListSave doc, EditOp op, Func<object, EditResult> apply)
    {
        var address = op.Values["item"];
        if (EditSelectors.IsShapeAddress(address))
        {
            var shape = EditAddress.ResolveShape(doc, address);
            return shape.Ok ? apply(shape.Value!) : Fail(shape.Error!, shape.Code);
        }
        var frame = EditAddress.ResolveFrame(doc, address);
        return frame.Ok ? apply(frame.Value!) : Fail(frame.Error!, frame.Code);
    }

    private static KeyframeCurveChoice Curve(EditOp op) => op.Values["curve"] switch
    {
        "snap" => KeyframeCurveChoice.Snap,
        "linear" => KeyframeCurveChoice.Linear,
        "ease-in" => KeyframeCurveChoice.EaseIn,
        "ease-out" => KeyframeCurveChoice.EaseOut,
        "ease-in-out" => KeyframeCurveChoice.EaseInOut,
        "anticipate" => KeyframeCurveChoice.Anticipate,
        "overshoot" => KeyframeCurveChoice.Overshoot,
        _ => KeyframeCurveChoice.Bounce,
    };

    private static KeyframeGroup FrameGroup(EditOp op) => op.Values["group"] switch
    {
        "offset" => KeyframeGroup.Offset,
        "scale" => KeyframeGroup.Scale,
        _ => KeyframeGroup.Color,
    };

    private static ShapeKeyframeGroup ShapeGroup(EditOp op) => op.Values["group"] switch
    {
        "offset" => ShapeKeyframeGroup.Offset,
        "size" => ShapeKeyframeGroup.Size,
        _ => ShapeKeyframeGroup.Points,
    };

    private static EditResult WithEvent(AnimationChainListSave doc, EditOp op, Func<FrameEventRef, EditResult> apply)
    {
        var e = EditAddress.ResolveEvent(doc, op.Values["event"]);
        return e.Ok ? apply(e.Value!) : Fail(e.Error!, e.Code);
    }

    private static EditResult WithChain(AnimationChainListSave doc, EditOp op, Func<AnimationChainSave, EditResult> apply) =>
        WithNamedChain(doc, op, "chain", apply);

    private static EditResult WithNamedChain(AnimationChainListSave doc, EditOp op, string field, Func<AnimationChainSave, EditResult> apply)
    {
        var chain = EditAddress.ResolveChain(doc, op.Values[field]);
        return chain.Ok ? apply(chain.Value!) : Fail(chain.Error!, chain.Code);
    }

    private static EditResult WithFrame(AnimationChainListSave doc, EditOp op, Func<AnimationChainSave, AnimationFrameSave, EditResult> apply)
    {
        var frame = EditAddress.ResolveFrame(doc, op.Values["frame"]);
        if (!frame.Ok) return Fail(frame.Error!, frame.Code);
        var chain = EditAddress.ResolveChain(doc, op.Values["frame"].Split('/')[0]);
        return chain.Ok ? apply(chain.Value!, frame.Value!) : Fail(chain.Error!, chain.Code);
    }

    private static EditResult Fail(string message, EditErrorCode code = EditErrorCode.Unspecified) =>
        new([], [message], [], [code]);
}
