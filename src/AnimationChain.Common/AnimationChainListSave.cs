using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using FlatRedBall2.Animation;

namespace FlatRedBall2.AnimationEditorCommon;

/// <summary>
/// Undefined is treated identically to Second and exists for compatibility with .achx files
/// produced by older FlatRedBall tooling.
/// </summary>
public enum TimeMeasurementUnit
{
    /// <summary>Undefined.</summary>
    Undefined,
    /// <summary>Seconds.</summary>
    Second,
    /// <summary>Milliseconds.</summary>
    Millisecond
}
/// <summary>
/// Defines how texture coordinates are interpreted (normalized 0-1 or raw pixels).
/// </summary>
public enum TextureCoordinateType
{
    /// <summary>Coordinates are normalized (0 to 1).</summary>
    UV,
    /// <summary>Coordinates are raw pixel values.</summary>
    Pixel
}

/// <summary>
/// Deserialized representation of a .achx (XML) or .achj (JSON) animation file — the two
/// on-disk dialects of the same data model. Load with <see cref="FromFile(string)"/> /
/// <see cref="FromJsonFile(string)"/> and convert to runtime types with
/// <c>ToAnimationChainList</c> (an extension method in the <c>FlatRedBall.AnimationChain.MonoGame</c>
/// package — this type itself has no MonoGame dependency so tooling, like the
/// AnimationEditor, can reference it without pulling MonoGame in at all).
/// </summary>
public class AnimationChainListSave
{
    /// <summary>
    /// Whether texture file paths stored in frames are relative to the .achx file location.
    /// Set to <c>true</c> (the default in the .achx format) so the file is portable.
    /// </summary>
    public bool FileRelativeTextures = true;

    /// <summary>The unit of time used by frames in this list.</summary>
    public TimeMeasurementUnit TimeMeasurementUnit = TimeMeasurementUnit.Second;
    /// <summary>How texture coordinates in frames are specified.</summary>
    public TextureCoordinateType CoordinateType = TextureCoordinateType.UV;

    /// <summary>The list of animation chains.</summary>
    public List<AnimationChainSave> AnimationChains = new();

    /// <summary>Absolute path of the .achx file. Set automatically by <see cref="FromFile(string)"/>;
    /// tooling (AnimationEditor) sets this directly when the user picks a Save-As path.</summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>
    /// Path of the project (.gluj) file the .achx belongs to, relative to the .achx location.
    /// Persisted in the XML and round-tripped by tooling but ignored at runtime by the engine.
    /// </summary>
    public string? ProjectFile { get; set; }

    /// <summary>
    /// The design-token files the frames' and shapes' <c>TokenReferences</c> name, each with its alias. An FRB2
    /// extension, saved only when non-empty so files without tokens stay byte-identical.
    /// </summary>
    public List<TokenFileSave> TokenFiles = new();

    // The path an early FRB1 wrote into the file itself. Only carried, so saving a file keeps it.
    internal string? Frb1FileName;

    internal EmptyTextForms EmptyText;

    /// <summary>
    /// Loads a .achx file directly from disk via <see cref="File.OpenRead(string)"/>. Intended
    /// for tooling (file pickers in the AnimationEditor) where the caller has an absolute path
    /// and needs to bypass the <c>ContentLoader</c> stream seam. Production runtime code
    /// should call <c>ContentLoader.LoadAnimationChainList</c> or pass a <c>streamProvider</c>
    /// to the other overload.
    /// </summary>
    /// <exception cref="InvalidDataException">As <see cref="FromFile(string, Func{string, Stream})"/>.</exception>
    public static AnimationChainListSave FromFile(string path)
        => FromFile(path, File.OpenRead!);

    /// <summary>
    /// Loads a .achx (XML) or .achj (JSON) file — dialect chosen by <paramref name="filePath"/>'s
    /// extension, so callers don't need their own <c>.achj</c>-vs-<c>.achx</c> branch (#887).
    /// Production code should prefer <c>ContentLoader.LoadAnimationChainList(path)</c>, which
    /// routes the read through the service's stream seam (TitleContainer on every
    /// platform). This overload exists for tooling and tests that work without a
    /// <c>ContentLoader</c>.
    /// </summary>
    /// <param name="filePath">Path to the file, interpreted by <paramref name="streamProvider"/>.
    /// A <c>.achj</c> extension (case-insensitive) selects the JSON parser; anything else parses as XML.</param>
    /// <param name="streamProvider">Byte source. Callers must supply one — there is no default — so this
    /// method has no IL-level reference to <c>TitleContainer</c> and tools that don't ship MonoGame.Framework
    /// (e.g. AnimationEditor on Avalonia) can call it without triggering an assembly load.</param>
    /// <exception cref="InvalidDataException">The text is not XML/JSON, is not an animation file (another root element, no
    /// <c>animationChains</c> array), or holds a value that does not parse. Every reader of this type throws only this for
    /// bad content; errors opening or reading the stream come through as they are.</exception>
    public static AnimationChainListSave FromFile(string filePath, Func<string, Stream> streamProvider)
    {
        using var stream = streamProvider(filePath);
        var result = IsJsonPath(filePath) ? ReadJson(stream) : ReadXml(stream);
        result.FileName = filePath;
        return result;
    }

    /// <summary>True when <paramref name="path"/> has a .achj (JSON) extension; false for .achx or anything else.</summary>
    private static bool IsJsonPath(string path) =>
        path.EndsWith(".achj", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Parses a .achx (XML) or .achj (JSON) stream — dialect chosen by content-sniffing the first
    /// non-whitespace character (<c>{</c> for JSON, anything else for XML), for callers with text
    /// but no path to branch on (e.g. clipboard payloads). Same trick as
    /// <c>FlatRedBall2.AnimationChain.MonoGame</c>'s <c>FromDetectedStream</c>/<c>LooksLikeJson</c>.
    /// <see cref="FileName"/> is set to <see cref="string.Empty"/>; if <see cref="FileRelativeTextures"/>
    /// is <c>true</c>, texture paths in the file are passed through as-is with no directory prefix
    /// prepended. The caller retains ownership of <paramref name="stream"/> and is responsible for disposing it.
    /// </summary>
    /// <exception cref="InvalidDataException">As <see cref="FromFile(string, Func{string, Stream})"/>.</exception>
    public static AnimationChainListSave FromStream(Stream stream)
    {
        string text;
        using (var reader = new StreamReader(stream, leaveOpen: true))
            text = reader.ReadToEnd();
        return FromString(text);
    }

    /// <summary>
    /// Parses a .achx (XML) or .achj (JSON) in-memory string — dialect chosen by content-sniffing,
    /// same as <see cref="FromStream(Stream)"/>. <see cref="FileName"/> is set to
    /// <see cref="string.Empty"/>; if <see cref="FileRelativeTextures"/> is <c>true</c>, texture
    /// paths in the file are passed through as-is with no directory prefix prepended.
    /// </summary>
    /// <exception cref="InvalidDataException">As <see cref="FromFile(string, Func{string, Stream})"/>.</exception>
    public static AnimationChainListSave FromString(string text)
        => LooksLikeJson(text) ? FromJsonString(text) : FromXmlString(text);

    private static AnimationChainListSave FromXmlString(string xml)
    {
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xml));
        return ReadXml(stream);
    }

    // A leading UTF-8 BOM (0xEF 0xBB 0xBF) decodes to the single char U+FEFF. StreamReader/
    // File.ReadAllText strip it automatically, but content already decoded via
    // Encoding.UTF8.GetString on raw bytes keeps it — and char.IsWhiteSpace matches U+FEFF as false,
    // so a plain TrimStart() leaves it in place and hides the '{'/'<' this check looks for.
    // Strip it explicitly so BOM-prefixed text still sniffs correctly.
    private static bool LooksLikeJson(string text)
    {
        var trimmed = text.AsSpan().TrimStart('\uFEFF').TrimStart();
        return trimmed.Length > 0 && trimmed[0] == '{';
    }

    /// <summary>
    /// Loads a .achj file directly from disk via <see cref="File.OpenRead(string)"/>. JSON
    /// counterpart of <see cref="FromFile(string)"/>.
    /// </summary>
    /// <exception cref="InvalidDataException">As <see cref="FromFile(string, Func{string, Stream})"/>.</exception>
    public static AnimationChainListSave FromJsonFile(string path)
        => FromJsonFile(path, File.OpenRead!);

    /// <summary>
    /// Loads a .achj file via manual JSON parsing (AOT-safe). JSON counterpart of
    /// <see cref="FromFile(string, Func{string, Stream})"/> — see that overload for why
    /// <paramref name="streamProvider"/> has no default.
    /// </summary>
    /// <exception cref="InvalidDataException">As <see cref="FromFile(string, Func{string, Stream})"/>.</exception>
    public static AnimationChainListSave FromJsonFile(string filePath, Func<string, Stream> streamProvider)
    {
        using var stream = streamProvider(filePath);
        var result = ReadJson(stream);
        result.FileName = filePath;
        return result;
    }

    /// <summary>Parses .achj JSON from an already-open <paramref name="stream"/>, same contract as <see cref="FromStream(Stream)"/>.</summary>
    /// <exception cref="InvalidDataException">As <see cref="FromFile(string, Func{string, Stream})"/>.</exception>
    public static AnimationChainListSave FromJsonStream(Stream stream)
        => ReadJson(stream);

    /// <summary>Parses .achj JSON from an in-memory string, same contract as <see cref="FromString(string)"/>.</summary>
    /// <exception cref="InvalidDataException">As <see cref="FromFile(string, Func{string, Stream})"/>.</exception>
    public static AnimationChainListSave FromJsonString(string json)
        => ParseJson(() => JsonNode.Parse(StripLeadingBom(json)));

    // Unlike JsonNode.Parse(Stream) (which treats a UTF-8 BOM as transport-level framing and
    // skips it automatically), JsonNode.Parse(string) re-encodes the string to UTF-8 bytes and
    // feeds them to Utf8JsonReader, which rejects a leading BOM byte sequence as invalid JSON.
    // A leading U+FEFF char reaches this method whenever the caller decoded raw bytes without
    // going through StreamReader/File.ReadAllText (both of which already strip it) — e.g.
    // Encoding.UTF8.GetString, or FromString's content-sniffing dispatch. Strip it before parsing.
    private static string StripLeadingBom(string text) =>
        text.Length > 0 && text[0] == '\uFEFF' ? text.Substring(1) : text;

    private static AnimationChainListSave ReadXml(Stream stream)
    {
        try
        {
            return ParseXml(XDocument.Load(stream, LoadOptions.SetLineInfo));
        }
        catch (XmlException ex)
        {
            throw new InvalidDataException(ex.Message, ex);
        }
    }

    private static AnimationChainListSave ReadJson(Stream stream) => ParseJson(() => JsonNode.Parse(stream));

    private static AnimationChainListSave ParseXml(XDocument doc)
    {
        var root = doc.Root!;
        if (root.Name != "AnimationChainArraySave")
            throw new InvalidDataException($"This is not an animation file: its root element is <{root.Name.LocalName}>"
                + (root.Name.Namespace == XNamespace.None ? "" : $" in namespace '{root.Name.NamespaceName}'")
                + ", and an .achx has <AnimationChainArraySave> in no namespace.");
        var result = new AnimationChainListSave();

        var frt = root.Element("FileRelativeTextures");
        if (frt != null)
            result.FileRelativeTextures = ParseBool(frt);

        var tmu = root.Element("TimeMeasurementUnit");
        if (tmu != null)
            result.TimeMeasurementUnit = ParseEnum<TimeMeasurementUnit>(tmu.Value, "TimeMeasurementUnit", XmlContext(tmu, null));

        var ct = root.Element("CoordinateType");
        if (ct != null)
            result.CoordinateType = ParseEnum<TextureCoordinateType>(ct.Value, "CoordinateType", XmlContext(ct, null));

        foreach (var chainEl in root.Elements("AnimationChain"))
        {
            var chain = new AnimationChainSave
            {
                IsLocked = BoolEl(chainEl, "Locked"),
                Loop = BoolEl(chainEl, "Loop", true),
                PingPong = BoolEl(chainEl, "PingPong"),
                Reverse = BoolEl(chainEl, "Reverse"),
            };
            chain.Name = chain.EmptyText.Read(chainEl, "Name");
            chain.ColorKey = chain.EmptyText.ReadOptional(chainEl, "ColorKey");
            chain.ParentFile = chain.EmptyText.ReadOptional(chainEl, "ParentFile");

            foreach (var frameEl in chainEl.Elements("Frame"))
                chain.Frames.Add(ParseFrame(frameEl, $"Animation '{chain.Name}', frame {chain.Frames.Count + 1}"));

            result.AnimationChains.Add(chain);
        }

        result.Frb1FileName = result.EmptyText.ReadOptional(root, "FileName");
        result.ProjectFile = result.EmptyText.ReadOptional(root, "ProjectFile");

        if (root.Element("TokenFiles") is { } tokenFilesEl)
            foreach (var fileEl in tokenFilesEl.Elements("TokenFile"))
                result.TokenFiles.Add(new TokenFileSave { Alias = (string?)fileEl.Attribute("Alias") ?? string.Empty, Path = fileEl.Value });

        return result;
    }

    /// <summary>
    /// Writes this save to a .achx file using FRB1's XML element dialect — root
    /// <c>&lt;AnimationChainArraySave&gt;</c>, shape wrapper <c>&lt;ShapeCollectionSave&gt;</c>,
    /// rectangle list <c>&lt;AxisAlignedRectangleSaves&gt;</c>/<c>&lt;AxisAlignedRectangleSave&gt;</c>.
    /// Element names diverge from the C# type names (which stay terse, e.g. <see cref="AARectSave"/>)
    /// so existing .achx files in the wild keep their byte shape.
    /// </summary>
    /// <remarks>
    /// Output is byte-faithful to FRB1: no UTF-8 BOM, CRLF newlines (a file already at <paramref name="path"/> keeps
    /// its own line ending and final newline), floats written as the shortest
    /// round-trippable decimal (the "R" format, matching FRB1's XmlConvert output), shapes in
    /// FRB1's typed lists, and per-shape Z/Alpha/Red/Green/Blue preserved verbatim (see
    /// <see cref="Frb1ShapeData"/>). Opening and re-saving an unedited file is a no-op diff.
    /// Frame defaults are omitted to keep diffs small: <c>FlipHorizontal</c>/<c>FlipVertical</c>/
    /// <c>FlipDiagonal</c> are written only when <c>true</c>; <c>RelativeX</c>/<c>RelativeY</c> only when non-zero; <c>ScaleX</c>/<c>ScaleY</c> only when not 1.
    /// The <c>&lt;ShapeCollectionSave&gt;</c> wrapper is written only when a frame's
    /// <see cref="AnimationFrameSave.ShapesSave"/> is non-null, mirroring whether the source frame
    /// had one (some FRB1 files omit it for shapeless frames, others write an empty one).
    /// Frame <see cref="AnimationFrameSave.Events"/> (an FRB2 extension) are written last in the frame as
    /// <c>&lt;Events&gt;&lt;Event&gt;&lt;Name/&gt;&lt;Data/&gt;&lt;/Event&gt;&lt;/Events&gt;</c>, only when the frame has any;
    /// <c>Data</c> is omitted when <c>null</c>.
    /// FRB1 fields FRB2 does not model (a file's FileName, a chain's ColorKey and ParentFile, a shape's Parent, a polygon's RotationZ, cubes and spheres)
    /// are carried as read, and text that reads as empty keeps its form: left out, self-closed or an empty pair of tags.
    /// </remarks>
    public void Save(string path)
    {
        AtomicFile.WriteKeepingLineEndings(path, Save);
    }

    /// <summary>
    /// Writes this save using the same FRB1-faithful dialect as <see cref="Save(string)"/>, to an
    /// already-open stream instead of a local path. For callers with no real filesystem to write
    /// to (e.g. the browser build writing to an <c>IStorageFile</c>'s stream) -- the caller owns
    /// <paramref name="stream"/> and is responsible for disposing it; this method does not close it.
    /// </summary>
    public void Save(Stream stream)
    {
        // FRB1 writes UTF-8 without a BOM; XDocument.Save(stream) would emit one, diffing every
        // file. Use an explicit BOM-less encoding. Indent/newlines match FRB1 (2 spaces, CRLF).
        var settings = new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            Indent = true,
            IndentChars = "  ",
            // FRB1 .achx is CRLF. XmlWriter's default newline is platform-dependent (LF on
            // Linux/CI), which would diff every line off-Windows — pin it so output is byte-stable.
            NewLineChars = "\r\n",
        };
        using var writer = XmlWriter.Create(stream, settings);
        ToXDocument().Save(writer);
    }

    /// <summary>
    /// Async-safe counterpart to <see cref="Save(Stream)"/> for destination streams that only
    /// support async writes -- e.g. Avalonia's browser <c>IStorageFile.OpenWriteAsync()</c> stream,
    /// backed by the File System Access API. <see cref="XmlWriter"/> writes synchronously, so
    /// handing it such a stream directly throws from inside <c>XmlWriter.Dispose()</c>; on WASM
    /// that takes down the whole runtime instead of raising a catchable exception. This method
    /// serializes to an in-memory buffer first (where synchronous writes are always safe), then
    /// copies the result to <paramref name="stream"/> asynchronously.
    /// </summary>
    public async Task SaveAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        using var buffer = new MemoryStream();
        Save(buffer);
        // MemoryStream.CopyToAsync(stream) would defeat the point of this method: it has a
        // synchronous fast path that calls stream.Write(...) directly since the source is
        // already fully in memory. Call stream.WriteAsync explicitly so an async-only
        // destination (e.g. the browser's WriteableStream) is never handed a sync write.
        await stream.WriteAsync(buffer.GetBuffer().AsMemory(0, (int)buffer.Length), cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Serializes this save to a .achx XML string using the same dialect as <see cref="Save(string)"/>.
    /// Lets the AnimationEditor clipboard share one serializer with file I/O, so copy/paste of
    /// frames and chains round-trips per-frame shapes exactly as the on-disk format does. Pair
    /// with <see cref="FromString"/> to read it back.
    /// </summary>
    public string ToXmlString() => ToXDocument().ToString();

    /// <summary>
    /// Writes this save as a .achj file. JSON counterpart of <see cref="Save(string)"/>. Unlike
    /// the XML dialect, .achj has no legacy byte-format to match, so property names are camelCase
    /// and optional/default fields are omitted the same way the XML writer omits them (small diffs).
    /// A file already at <paramref name="path"/> keeps its line ending and final newline.
    /// </summary>
    public void SaveJson(string path)
    {
        AtomicFile.WriteKeepingLineEndings(path, SaveJson);
    }

    /// <summary>
    /// Writes this save as indented .achj JSON to an already-open stream. JSON counterpart of
    /// <see cref="Save(Stream)"/> — the caller owns <paramref name="stream"/> and is responsible
    /// for disposing it; this method does not close it.
    /// </summary>
    public void SaveJson(Stream stream)
    {
        using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        ToJsonNode().WriteTo(writer);
    }

    /// <summary>Async-safe counterpart to <see cref="SaveJson(Stream)"/>, same contract as <see cref="SaveAsync(Stream, CancellationToken)"/>.</summary>
    public async Task SaveJsonAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        using var buffer = new MemoryStream();
        SaveJson(buffer);
        await stream.WriteAsync(buffer.GetBuffer().AsMemory(0, (int)buffer.Length), cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Serializes this save to a .achj JSON string. JSON counterpart of <see cref="ToXmlString"/>.</summary>
    public string ToJsonString() => ToJsonNode().ToJsonString(new JsonSerializerOptions { WriteIndented = true });

    private JsonObject ToJsonNode()
    {
        var root = new JsonObject
        {
            ["fileRelativeTextures"] = FileRelativeTextures,
            ["timeMeasurementUnit"] = TimeMeasurementUnit.ToString(),
            ["coordinateType"] = CoordinateType.ToString(),
        };

        var chainsArray = new JsonArray();
        foreach (var chain in AnimationChains)
        {
            var framesArray = new JsonArray();
            foreach (var frame in chain.Frames)
                framesArray.Add((JsonNode)WriteFrameJson(frame));

            var chainObj = new JsonObject
            {
                ["name"] = chain.Name,
                ["frames"] = framesArray,
            };
            if (chain.IsLocked)
                chainObj["locked"] = true;
            if (!chain.Loop)
                chainObj["loop"] = false;
            if (chain.PingPong)
                chainObj["pingPong"] = true;
            if (chain.Reverse)
                chainObj["reverse"] = true;
            chainsArray.Add((JsonNode)chainObj);
        }
        root["animationChains"] = chainsArray;

        if (ProjectFile != null)
            root["projectFile"] = ProjectFile;

        if (TokenFiles.Count > 0)
        {
            var tokenFiles = new JsonArray();
            foreach (var file in TokenFiles)
                tokenFiles.Add((JsonNode)new JsonObject { ["alias"] = file.Alias, ["path"] = file.Path });
            root["tokenFiles"] = tokenFiles;
        }

        return root;
    }

    private static JsonObject WriteFrameJson(AnimationFrameSave frame)
    {
        var obj = new JsonObject
        {
            ["textureName"] = frame.TextureName,
            ["frameLength"] = frame.FrameLength,
            ["leftCoordinate"] = frame.LeftCoordinate,
            ["rightCoordinate"] = frame.RightCoordinate,
            ["topCoordinate"] = frame.TopCoordinate,
            ["bottomCoordinate"] = frame.BottomCoordinate,
        };
        if (frame.FlipHorizontal) obj["flipHorizontal"] = true;
        if (frame.FlipVertical) obj["flipVertical"] = true;
        if (frame.FlipDiagonal) obj["flipDiagonal"] = true;
        if (frame.RelativeX != 0f) obj["relativeX"] = frame.RelativeX;
        if (frame.RelativeY != 0f) obj["relativeY"] = frame.RelativeY;
        if (frame.ScaleX != 1f) obj["scaleX"] = frame.ScaleX;
        if (frame.ScaleY != 1f) obj["scaleY"] = frame.ScaleY;
        if (frame.OriginalWidth.HasValue) obj["originalWidth"] = frame.OriginalWidth.Value;
        if (frame.OriginalHeight.HasValue) obj["originalHeight"] = frame.OriginalHeight.Value;
        if (frame.TrimX.HasValue) obj["trimX"] = frame.TrimX.Value;
        if (frame.TrimY.HasValue) obj["trimY"] = frame.TrimY.Value;
        if (frame.Red.HasValue) obj["red"] = frame.Red.Value;
        if (frame.Green.HasValue) obj["green"] = frame.Green.Value;
        if (frame.Blue.HasValue) obj["blue"] = frame.Blue.Value;
        if (frame.Alpha.HasValue) obj["alpha"] = frame.Alpha.Value;
        if (frame.ColorOperation.HasValue) obj["colorOperation"] = frame.ColorOperation.Value.ToString();
        if (frame.SkipOffsetKeyframe) obj["skipOffsetKeyframe"] = true;
        if (frame.SkipColorKeyframe) obj["skipColorKeyframe"] = true;
        if (frame.OffsetInterpolation != null) obj["offsetInterpolation"] = frame.OffsetInterpolation;
        if (frame.OffsetEasing != null) obj["offsetEasing"] = frame.OffsetEasing;
        if (frame.ColorInterpolation != null) obj["colorInterpolation"] = frame.ColorInterpolation;
        if (frame.ColorEasing != null) obj["colorEasing"] = frame.ColorEasing;
        if (frame.SkipScaleKeyframe) obj["skipScaleKeyframe"] = true;
        if (frame.ScaleInterpolation != null) obj["scaleInterpolation"] = frame.ScaleInterpolation;
        if (frame.ScaleEasing != null) obj["scaleEasing"] = frame.ScaleEasing;
        if (frame.ShapesSave is { } shapes) obj["shapes"] = WriteShapesJson(shapes);
        if (frame.Events.Count > 0)
        {
            var eventsArray = new JsonArray();
            foreach (var frameEvent in frame.Events)
            {
                var eventObj = new JsonObject { ["name"] = frameEvent.Name };
                if (frameEvent.Data != null) eventObj["data"] = frameEvent.Data;
                eventsArray.Add((JsonNode)eventObj);
            }
            obj["events"] = eventsArray;
        }
        WriteTokenReferencesJson(obj, frame.TokenReferences);
        return obj;
    }

    private static JsonObject WriteShapesJson(ShapesSave shapes)
    {
        var rectsArray = new JsonArray();
        foreach (var r in shapes.AARectSaves)
        {
            var rectObj = new JsonObject
            {
                ["name"] = r.Name, ["x"] = r.X, ["y"] = r.Y, ["scaleX"] = r.ScaleX, ["scaleY"] = r.ScaleY,
                ["z"] = r.Z, ["alpha"] = r.Alpha, ["red"] = r.Red, ["green"] = r.Green, ["blue"] = r.Blue,
            };
            WriteShapeKeyframesJson(rectObj, r);
            rectsArray.Add((JsonNode)rectObj);
        }

        var circlesArray = new JsonArray();
        foreach (var c in shapes.CircleSaves)
        {
            var circleObj = new JsonObject
            {
                ["name"] = c.Name, ["x"] = c.X, ["y"] = c.Y, ["radius"] = c.Radius,
                ["z"] = c.Z, ["alpha"] = c.Alpha, ["red"] = c.Red, ["green"] = c.Green, ["blue"] = c.Blue,
            };
            WriteShapeKeyframesJson(circleObj, c);
            circlesArray.Add((JsonNode)circleObj);
        }

        var polysArray = new JsonArray();
        foreach (var p in shapes.PolygonSaves)
        {
            var pointsArray = new JsonArray();
            foreach (var v in p.Points)
                pointsArray.Add((JsonNode)new JsonObject { ["x"] = v.X, ["y"] = v.Y });

            var polyObj = new JsonObject
            {
                ["name"] = p.Name, ["x"] = p.X, ["y"] = p.Y,
                ["z"] = p.Z, ["alpha"] = p.Alpha, ["red"] = p.Red, ["green"] = p.Green, ["blue"] = p.Blue,
                ["points"] = pointsArray,
            };
            WriteShapeKeyframesJson(polyObj, p);
            polysArray.Add((JsonNode)polyObj);
        }

        return new JsonObject
        {
            ["rectangles"] = rectsArray,
            ["circles"] = circlesArray,
            ["polygons"] = polysArray,
        };
    }

    private XDocument ToXDocument()
    {
        var root = new XElement("AnimationChainArraySave",
            new XAttribute(XNamespace.Xmlns + "xsi", "http://www.w3.org/2001/XMLSchema-instance"),
            new XAttribute(XNamespace.Xmlns + "xsd", "http://www.w3.org/2001/XMLSchema"),
            new XElement("FileRelativeTextures", FileRelativeTextures ? "true" : "false"),
            new XElement("TimeMeasurementUnit", TimeMeasurementUnit.ToString()),
            new XElement("CoordinateType", CoordinateType.ToString()));

        foreach (var chain in AnimationChains)
        {
            var chainEl = new XElement("AnimationChain",
                chain.EmptyText.Write("Name", chain.Name),
                chain.EmptyText.Write("ColorKey", chain.ColorKey),
                chain.EmptyText.Write("ParentFile", chain.ParentFile));
            // Tooling-only, written only when true so an unlocked/legacy chain round-trips
            // byte-identical (same convention as the frame writer's optional fields below).
            if (chain.IsLocked)
                chainEl.Add(new XElement("Locked", "true"));
            // Loop defaults to true, so only write it when false -- an omitted element on load
            // resolves back to true, keeping every pre-existing .achx a no-op diff.
            if (!chain.Loop)
                chainEl.Add(new XElement("Loop", "false"));
            // PingPong and Reverse (#1538) default to false and are written only when true, for the same reason.
            if (chain.PingPong)
                chainEl.Add(new XElement("PingPong", "true"));
            if (chain.Reverse)
                chainEl.Add(new XElement("Reverse", "true"));
            foreach (var frame in chain.Frames)
                chainEl.Add(WriteFrame(frame));
            root.Add(chainEl);
        }

        root.Add(EmptyText.Write("FileName", Frb1FileName));
        root.Add(EmptyText.Write("ProjectFile", ProjectFile));

        // Design tokens (#2255), an FRB2 extension: written last and only when present, so files without tokens stay
        // byte-identical, and FRB1's XmlSerializer skips the unknown element.
        if (TokenFiles.Count > 0)
            root.Add(new XElement("TokenFiles", TokenFiles.Select(file =>
                new XElement("TokenFile", new XAttribute("Alias", file.Alias), file.Path))));

        ThrowIfUnstorable(root);
        return new XDocument(new XDeclaration("1.0", "utf-8", null), root);
    }

    // XmlWriter's own refusal names neither the text nor where it is.
    private static void ThrowIfUnstorable(XElement root)
    {
        foreach (var element in root.Descendants().Where(e => !e.HasElements))
        {
            if (StorableText.Problem(element.Value) is not { } problem) continue;
            var chain = element.Ancestors("AnimationChain").FirstOrDefault();
            var where = chain is null || element.Parent == chain ? "" : $"Animation \"{(string?)chain.Element("Name")}\": ";
            throw new InvalidDataException(where + problem);
        }
    }

    private static XElement WriteFrame(AnimationFrameSave frame)
    {
        var el = new XElement("Frame");
        // Match FRB1's element order — FlipHorizontal appears before TextureName when set.
        // FlipDiagonal has no FRB1 precedent (new in FRB2); placed after FlipVertical since it's
        // part of the same flip-flag group.
        if (frame.FlipHorizontal) el.Add(new XElement("FlipHorizontal", "true"));
        if (frame.FlipVertical) el.Add(new XElement("FlipVertical", "true"));
        if (frame.FlipDiagonal) el.Add(new XElement("FlipDiagonal", "true"));
        el.Add(frame.EmptyText.Write("TextureName", frame.TextureName));
        el.Add(new XElement("FrameLength", FloatStr(frame.FrameLength)));
        el.Add(new XElement("LeftCoordinate", FloatStr(frame.LeftCoordinate)));
        el.Add(new XElement("RightCoordinate", FloatStr(frame.RightCoordinate)));
        el.Add(new XElement("TopCoordinate", FloatStr(frame.TopCoordinate)));
        el.Add(new XElement("BottomCoordinate", FloatStr(frame.BottomCoordinate)));
        if (frame.RelativeX != 0f) el.Add(new XElement("RelativeX", FloatStr(frame.RelativeX)));
        if (frame.RelativeY != 0f) el.Add(new XElement("RelativeY", FloatStr(frame.RelativeY)));
        // Frame scale (#2314), an FRB2 extension: written only when not 1, so existing files stay byte-identical.
        if (frame.ScaleX != 1f) el.Add(new XElement("ScaleX", FloatStr(frame.ScaleX)));
        if (frame.ScaleY != 1f) el.Add(new XElement("ScaleY", FloatStr(frame.ScaleY)));

        // Trimmed-atlas data (#2266), an FRB2 extension: written only when set, so existing files stay byte-identical.
        if (frame.OriginalWidth.HasValue) el.Add(new XElement("OriginalWidth", frame.OriginalWidth.Value));
        if (frame.OriginalHeight.HasValue) el.Add(new XElement("OriginalHeight", frame.OriginalHeight.Value));
        if (frame.TrimX.HasValue) el.Add(new XElement("TrimX", frame.TrimX.Value));
        if (frame.TrimY.HasValue) el.Add(new XElement("TrimY", frame.TrimY.Value));

        // Per-frame color/alpha channels are game-consumed and optional: write each only when set
        // so frames without color stay byte-identical.
        if (frame.Red.HasValue) el.Add(new XElement("Red", frame.Red.Value));
        if (frame.Green.HasValue) el.Add(new XElement("Green", frame.Green.Value));
        if (frame.Blue.HasValue) el.Add(new XElement("Blue", frame.Blue.Value));
        if (frame.Alpha.HasValue) el.Add(new XElement("Alpha", frame.Alpha.Value));
        if (frame.ColorOperation.HasValue) el.Add(new XElement("ColorOperation", frame.ColorOperation.Value.ToString()));

        // Keyframe interpolation (#1478), an FRB2 extension: written only when set, so existing files
        // stay byte-identical, and FRB1's XmlSerializer skips the unknown elements. Curve names are
        // written back exactly as read, including ones this version does not understand.
        if (frame.SkipOffsetKeyframe) el.Add(new XElement("SkipOffsetKeyframe", "true"));
        if (frame.SkipColorKeyframe) el.Add(new XElement("SkipColorKeyframe", "true"));
        el.Add(frame.EmptyText.Write("OffsetInterpolation", frame.OffsetInterpolation));
        el.Add(frame.EmptyText.Write("OffsetEasing", frame.OffsetEasing));
        el.Add(frame.EmptyText.Write("ColorInterpolation", frame.ColorInterpolation));
        el.Add(frame.EmptyText.Write("ColorEasing", frame.ColorEasing));
        if (frame.SkipScaleKeyframe) el.Add(new XElement("SkipScaleKeyframe", "true"));
        el.Add(frame.EmptyText.Write("ScaleInterpolation", frame.ScaleInterpolation));
        el.Add(frame.EmptyText.Write("ScaleEasing", frame.ScaleEasing));

        // Preserve wrapper presence so every FRB1 file round-trips byte-identical: the loader sets
        // ShapesSave non-null iff the frame had a <ShapeCollectionSave> element. Some FRB1 files
        // omit it for shapeless frames (-> null here), others write an empty one (-> non-null,
        // zero shapes). Mirror whichever the source used instead of injecting or dropping it.
        if (frame.ShapesSave is { } shapes)
            el.Add(WriteShapes(shapes));

        // FRB2 extension with no FRB1 precedent: written last, and only when present, so frames
        // without events stay byte-identical and FRB1's XmlSerializer skips it as an unknown element.
        if (frame.Events.Count > 0)
        {
            var eventsEl = new XElement("Events");
            foreach (var frameEvent in frame.Events)
            {
                eventsEl.Add(new XElement("Event",
                    frameEvent.EmptyText.Write("Name", frameEvent.Name),
                    frameEvent.EmptyText.Write("Data", frameEvent.Data)));
            }
            el.Add(eventsEl);
        }
        el.Add(WriteTokenReferences(frame.TokenReferences));
        return el;
    }

    // Design tokens (#2255), an FRB2 extension: Gum's <VariableReferences> shape, written only when present.
    private static XElement? WriteTokenReferences(List<string> references) =>
        references.Count == 0 ? null : new XElement("TokenReferences", references.Select(r => new XElement("string", r)));

    private static void ReadTokenReferences(XElement parent, List<string> target)
    {
        if (parent.Element("TokenReferences") is { } el)
            target.AddRange(el.Elements("string").Select(s => s.Value));
    }

    private static void WriteTokenReferencesJson(JsonObject obj, List<string> references)
    {
        if (references.Count == 0) return;
        var array = new JsonArray();
        foreach (var reference in references) array.Add((JsonNode?)reference);
        obj["tokenReferences"] = array;
    }

    private static void ReadTokenReferencesJson(JsonObject obj, List<string> target)
    {
        if (obj["tokenReferences"] is not { } node) return;
        var array = node as JsonArray ?? throw Wrong(node, "an array");
        foreach (var item in array)
            target.Add(item is JsonValue value && value.TryGetValue<string>(out var text) ? text : throw Wrong(item ?? array, "an array of strings"));
    }

    private static XElement WriteShapes(ShapesSave shapes)
    {
        // FRB1 groups shapes into typed lists (not one ordered list), in this exact element
        // order: rectangles, cubes, polygons, circles, spheres. Cubes and spheres are FRB1-era
        // 3D placeholders FRB2 does not model — carried as read, and empty elements otherwise.
        var rectsEl = new XElement("AxisAlignedRectangleSaves");
        foreach (var r in shapes.AARectSaves)
            rectsEl.Add(new XElement("AxisAlignedRectangleSave",
                new XElement("X", FloatStr(r.X)),
                new XElement("Y", FloatStr(r.Y)),
                new XElement("Z", FloatStr(r.Z)),
                new XElement("ScaleX", FloatStr(r.ScaleX)),
                new XElement("ScaleY", FloatStr(r.ScaleY)),
                r.EmptyText.Write("Name", r.Name),
                r.EmptyText.Write("Parent", r.Parent),
                WriteColor(r), WriteShapeKeyframes(r), WriteTokenReferences(r.TokenReferences)));

        var polysEl = new XElement("PolygonSaves");
        foreach (var p in shapes.PolygonSaves)
        {
            var pointsEl = new XElement("Points");
            foreach (var v in p.Points)
                pointsEl.Add(new XElement("Point",
                    new XElement("X", FloatStr(v.X)),
                    new XElement("Y", FloatStr(v.Y))));
            var nameEl = p.EmptyText.Write("Name", p.Name);
            polysEl.Add(new XElement("PolygonSave",
                p.NameAfterPoints ? null : nameEl,
                new XElement("X", FloatStr(p.X)),
                new XElement("Y", FloatStr(p.Y)),
                new XElement("Z", FloatStr(p.Z)),
                p.EmptyText.Write("RotationZ", p.RotationZ),
                pointsEl,
                p.NameAfterPoints ? nameEl : null,
                WriteColor(p), WriteShapeKeyframes(p), WriteTokenReferences(p.TokenReferences)));
        }

        var circlesEl = new XElement("CircleSaves");
        foreach (var c in shapes.CircleSaves)
            circlesEl.Add(new XElement("CircleSave",
                new XElement("X", FloatStr(c.X)),
                new XElement("Y", FloatStr(c.Y)),
                new XElement("Z", FloatStr(c.Z)),
                new XElement("Radius", FloatStr(c.Radius)),
                c.EmptyText.Write("Name", c.Name),
                c.EmptyText.Write("Parent", c.Parent),
                WriteColor(c), WriteShapeKeyframes(c), WriteTokenReferences(c.TokenReferences)));

        return new XElement("ShapeCollectionSave",
            rectsEl,
            new XElement(shapes.CubeSaves ?? new XElement("AxisAlignedCubeSaves")),
            polysEl,
            circlesEl,
            new XElement(shapes.SphereSaves ?? new XElement("SphereSaves")));
    }

    // Shape keyframe interpolation (#1478), an FRB2 extension: written only when set, so existing files stay
    // byte-identical, and FRB1's XmlSerializer skips the unknown elements. Curve names are written back exactly
    // as read, including ones this version does not understand.
    private static IEnumerable<XElement> WriteShapeKeyframes(ShapeSave shape)
    {
        if (shape.SkipOffsetKeyframe) yield return new XElement("SkipOffsetKeyframe", "true");
        if (shape.EmptyText.Write("OffsetInterpolation", shape.OffsetInterpolation) is { } elOffsetInterpolation) yield return elOffsetInterpolation;
        if (shape.EmptyText.Write("OffsetEasing", shape.OffsetEasing) is { } elOffsetEasing) yield return elOffsetEasing;
        if (shape is PolygonSave poly)
        {
            if (poly.SkipPointsKeyframe) yield return new XElement("SkipPointsKeyframe", "true");
            if (poly.EmptyText.Write("PointsInterpolation", poly.PointsInterpolation) is { } elPointsInterpolation) yield return elPointsInterpolation;
            if (poly.EmptyText.Write("PointsEasing", poly.PointsEasing) is { } elPointsEasing) yield return elPointsEasing;
            yield break;
        }
        if (shape is not SizedShapeSave sized) yield break;
        if (sized.SkipSizeKeyframe) yield return new XElement("SkipSizeKeyframe", "true");
        if (sized.EmptyText.Write("SizeInterpolation", sized.SizeInterpolation) is { } elSizeInterpolation) yield return elSizeInterpolation;
        if (sized.EmptyText.Write("SizeEasing", sized.SizeEasing) is { } elSizeEasing) yield return elSizeEasing;
    }

    private static void ReadShapeFields(XElement el, ShapeSave target)
    {
        target.Name = target.EmptyText.Read(el, "Name");
        ReadTokenReferences(el, target.TokenReferences);
        target.SkipOffsetKeyframe = BoolEl(el, "SkipOffsetKeyframe");
        target.OffsetInterpolation = target.EmptyText.ReadOptional(el, "OffsetInterpolation");
        target.OffsetEasing = target.EmptyText.ReadOptional(el, "OffsetEasing");
        if (target is PolygonSave poly)
        {
            poly.RotationZ = poly.EmptyText.ReadOptional(el, "RotationZ");
            poly.NameAfterPoints = el.Element("Name")?.ElementsBeforeSelf("Points").Any() == true;
            poly.SkipPointsKeyframe = BoolEl(el, "SkipPointsKeyframe");
            poly.PointsInterpolation = poly.EmptyText.ReadOptional(el, "PointsInterpolation");
            poly.PointsEasing = poly.EmptyText.ReadOptional(el, "PointsEasing");
            return;
        }
        if (target is not SizedShapeSave sized) return;
        sized.Parent = sized.EmptyText.ReadOptional(el, "Parent");
        sized.SkipSizeKeyframe = BoolEl(el, "SkipSizeKeyframe");
        sized.SizeInterpolation = sized.EmptyText.ReadOptional(el, "SizeInterpolation");
        sized.SizeEasing = sized.EmptyText.ReadOptional(el, "SizeEasing");
    }

    private static void WriteShapeKeyframesJson(JsonObject obj, ShapeSave shape)
    {
        WriteTokenReferencesJson(obj, shape.TokenReferences);
        if (shape.SkipOffsetKeyframe) obj["skipOffsetKeyframe"] = true;
        if (shape.OffsetInterpolation != null) obj["offsetInterpolation"] = shape.OffsetInterpolation;
        if (shape.OffsetEasing != null) obj["offsetEasing"] = shape.OffsetEasing;
        if (shape is PolygonSave poly)
        {
            if (poly.SkipPointsKeyframe) obj["skipPointsKeyframe"] = true;
            if (poly.PointsInterpolation != null) obj["pointsInterpolation"] = poly.PointsInterpolation;
            if (poly.PointsEasing != null) obj["pointsEasing"] = poly.PointsEasing;
            return;
        }
        if (shape is not SizedShapeSave sized) return;
        if (sized.SkipSizeKeyframe) obj["skipSizeKeyframe"] = true;
        if (sized.SizeInterpolation != null) obj["sizeInterpolation"] = sized.SizeInterpolation;
        if (sized.SizeEasing != null) obj["sizeEasing"] = sized.SizeEasing;
    }

    private static void ReadShapeKeyframesJson(JsonObject el, ShapeSave target)
    {
        ReadTokenReferencesJson(el, target.TokenReferences);
        target.SkipOffsetKeyframe = BoolProp(el, "skipOffsetKeyframe");
        target.OffsetInterpolation = StringProp(el, "offsetInterpolation");
        target.OffsetEasing = StringProp(el, "offsetEasing");
        if (target is PolygonSave poly)
        {
            poly.SkipPointsKeyframe = BoolProp(el, "skipPointsKeyframe");
            poly.PointsInterpolation = StringProp(el, "pointsInterpolation");
            poly.PointsEasing = StringProp(el, "pointsEasing");
            return;
        }
        if (target is not SizedShapeSave sized) return;
        sized.SkipSizeKeyframe = BoolProp(el, "skipSizeKeyframe");
        sized.SizeInterpolation = StringProp(el, "sizeInterpolation");
        sized.SizeEasing = StringProp(el, "sizeEasing");
    }

    // Alpha/Red/Green/Blue trail each FRB1 shape in this order; preserved verbatim for round-trip.
    private static object[] WriteColor(Frb1ShapeData s) =>
    [
        new XElement("Alpha", FloatStr(s.Alpha)),
        new XElement("Red", FloatStr(s.Red)),
        new XElement("Green", FloatStr(s.Green)),
        new XElement("Blue", FloatStr(s.Blue)),
    ];

    // Reproduces FRB1's float text: the shortest decimal string that round-trips to the same
    // IEEE-754 value. FRB1's XmlSerializer wrote this via .NET Framework's XmlConvert.ToString,
    // and modern .NET's "R" format produces the identical shortest form (e.g. -25.635418,
    // -5.0416665), so re-saving an unedited legacy file is a no-op diff (issue #503). The old
    // G7-then-G9 approach drifted ~45% of coordinates (-5.0416665 -> -5.04166651) because G7
    // rarely round-trips and G9 over-pads to a fixed 9 significant digits.
    private static string FloatStr(float value)
        => value.ToString("R", CultureInfo.InvariantCulture);

    private static AnimationFrameSave ParseFrame(XElement el, string location)
    {
        var frame = new AnimationFrameSave();
        frame.TextureName = frame.EmptyText.Read(el, "TextureName");
        frame.FrameLength = FloatEl(el, "FrameLength");
        frame.LeftCoordinate = FloatEl(el, "LeftCoordinate");
        frame.RightCoordinate = FloatEl(el, "RightCoordinate", 1f);
        frame.TopCoordinate = FloatEl(el, "TopCoordinate");
        frame.BottomCoordinate = FloatEl(el, "BottomCoordinate", 1f);
        frame.FlipHorizontal = BoolEl(el, "FlipHorizontal");
        frame.FlipVertical = BoolEl(el, "FlipVertical");
        frame.FlipDiagonal = BoolEl(el, "FlipDiagonal");
        frame.RelativeX = FloatEl(el, "RelativeX");
        frame.RelativeY = FloatEl(el, "RelativeY");
        frame.ScaleX = FloatEl(el, "ScaleX", 1f);
        frame.ScaleY = FloatEl(el, "ScaleY", 1f);
        frame.OriginalWidth = IntElNullable(el, "OriginalWidth");
        frame.OriginalHeight = IntElNullable(el, "OriginalHeight");
        frame.TrimX = IntElNullable(el, "TrimX");
        frame.TrimY = IntElNullable(el, "TrimY");
        frame.Red = IntElNullable(el, "Red");
        frame.Green = IntElNullable(el, "Green");
        frame.Blue = IntElNullable(el, "Blue");
        frame.Alpha = IntElNullable(el, "Alpha");
        frame.ColorOperation = ColorOperationEl(el, "ColorOperation", location);
        frame.SkipOffsetKeyframe = BoolEl(el, "SkipOffsetKeyframe");
        frame.SkipColorKeyframe = BoolEl(el, "SkipColorKeyframe");
        frame.OffsetInterpolation = frame.EmptyText.ReadOptional(el, "OffsetInterpolation");
        frame.OffsetEasing = frame.EmptyText.ReadOptional(el, "OffsetEasing");
        frame.ColorInterpolation = frame.EmptyText.ReadOptional(el, "ColorInterpolation");
        frame.ColorEasing = frame.EmptyText.ReadOptional(el, "ColorEasing");
        frame.SkipScaleKeyframe = BoolEl(el, "SkipScaleKeyframe");
        frame.ScaleInterpolation = frame.EmptyText.ReadOptional(el, "ScaleInterpolation");
        frame.ScaleEasing = frame.EmptyText.ReadOptional(el, "ScaleEasing");
        // Frame <Name>/<HasCustomName> in legacy .achx are intentionally ignored: a frame's
        // identity is its index, so the editor always shows a positional "Frame N" label.

        // Shape wrapper is always <ShapeCollectionSave>; ParseShapes accepts both this
        // project's typed-list dialect and AnimationChain.MonoGame's nested <Shapes> dialect.
        var shapesEl = el.Element("ShapeCollectionSave");
        if (shapesEl != null)
            frame.ShapesSave = ParseShapes(shapesEl);

        var eventsEl = el.Element("Events");
        if (eventsEl != null)
            foreach (var eventEl in eventsEl.Elements("Event"))
            {
                var frameEvent = new AnimationFrameEvent();
                frameEvent.Name = frameEvent.EmptyText.Read(eventEl, "Name");
                frameEvent.Data = frameEvent.EmptyText.ReadOptional(eventEl, "Data");
                frame.Events.Add(frameEvent);
            }
        ReadTokenReferences(el, frame.TokenReferences);

        return frame;
    }

    private static ShapesSave ParseShapes(XElement el)
    {
        var shapes = new ShapesSave();

        // Some tooling (AnimationChain.MonoGame) nests shapes one level deeper, as untyped
        // children of a <Shapes> wrapper, instead of this dialect's typed-list containers below.
        // Accept both so a .achx saved by that tooling doesn't silently lose its shapes when
        // read here (#535 follow-up). Never written by this project's own Save/WriteShapes.
        var nestedShapesEl = el.Element("Shapes");
        if (nestedShapesEl != null)
            return ParseNestedShapesDialect(nestedShapesEl);

        shapes.CubeSaves = CarriedEl(el, "AxisAlignedCubeSaves");
        shapes.SphereSaves = CarriedEl(el, "SphereSaves");

        // FRB1 dialect: separate typed containers. Read in write order (rects, polygons, circles)
        // so the round-trip is stable; WriteShapes re-groups by type regardless of list order.
        var rectsEl = el.Element("AxisAlignedRectangleSaves");
        if (rectsEl != null)
        {
            foreach (var r in rectsEl.Elements("AxisAlignedRectangleSave"))
            {
                var rect = new AARectSave
                {
                    X = FloatEl(r, "X"),
                    Y = FloatEl(r, "Y"),
                    ScaleX = FloatEl(r, "ScaleX", 16f),
                    ScaleY = FloatEl(r, "ScaleY", 16f),
                };
                ReadColor(r, rect);
                ReadShapeFields(r, rect);
                shapes.Add(rect);
            }
        }

        var polysEl = el.Element("PolygonSaves");
        if (polysEl != null)
        {
            foreach (var p in polysEl.Elements("PolygonSave"))
            {
                var poly = new PolygonSave
                {
                    X = FloatEl(p, "X"),
                    Y = FloatEl(p, "Y"),
                };
                var pointsEl = p.Element("Points");
                if (pointsEl != null)
                {
                    foreach (var v in pointsEl.Elements("Point"))
                        poly.Points.Add(new Vector2Save { X = FloatEl(v, "X"), Y = FloatEl(v, "Y") });
                }
                ReadColor(p, poly);
                ReadShapeFields(p, poly);
                shapes.Add(poly);
            }
        }

        var circlesEl = el.Element("CircleSaves");
        if (circlesEl != null)
        {
            foreach (var c in circlesEl.Elements("CircleSave"))
            {
                var circle = new CircleSave
                {
                    X = FloatEl(c, "X"),
                    Y = FloatEl(c, "Y"),
                    Radius = FloatEl(c, "Radius", 16f),
                };
                ReadColor(c, circle);
                ReadShapeFields(c, circle);
                shapes.Add(circle);
            }
        }

        return shapes;
    }

    // Nested dialect: untyped shape elements directly under a <Shapes> wrapper (as opposed to
    // this dialect's typed-list containers), used by AnimationChain.MonoGame. Per-shape
    // Z/Alpha/Red/Green/Blue are absent in that dialect's output; ReadColor falls back to FRB1
    // defaults in that case, same as for any legacy file missing those elements.
    private static ShapesSave ParseNestedShapesDialect(XElement nestedShapesEl)
    {
        var shapes = new ShapesSave();

        foreach (var child in nestedShapesEl.Elements())
        {
            switch (child.Name.LocalName)
            {
                case "AxisAlignedRectangleSave":
                    var rect = new AARectSave
                    {
                        X = FloatEl(child, "X"),
                        Y = FloatEl(child, "Y"),
                        ScaleX = FloatEl(child, "ScaleX", 16f),
                        ScaleY = FloatEl(child, "ScaleY", 16f),
                    };
                    ReadColor(child, rect);
                    ReadShapeFields(child, rect);
                    shapes.Add(rect);
                    break;
                case "CircleSave":
                    var circle = new CircleSave
                    {
                        X = FloatEl(child, "X"),
                        Y = FloatEl(child, "Y"),
                        Radius = FloatEl(child, "Radius", 16f),
                    };
                    ReadColor(child, circle);
                    ReadShapeFields(child, circle);
                    shapes.Add(circle);
                    break;
                case "PolygonSave":
                    var poly = new PolygonSave
                    {
                        X = FloatEl(child, "X"),
                        Y = FloatEl(child, "Y"),
                    };
                    var pointsEl = child.Element("Points");
                    if (pointsEl != null)
                        foreach (var v in pointsEl.Elements("Vector2Save"))
                            poly.Points.Add(new Vector2Save { X = FloatEl(v, "X"), Y = FloatEl(v, "Y") });
                    ReadColor(child, poly);
                    ReadShapeFields(child, poly);
                    shapes.Add(poly);
                    break;
            }
        }

        // Saving rewrites this dialect into FRB1's, so there is no form or order of it to keep.
        foreach (var shape in shapes.Shapes.OfType<ShapeSave>()) shape.EmptyText = default;
        foreach (var poly in shapes.PolygonSaves) poly.NameAfterPoints = false;

        return shapes;
    }

    // Reads FRB1's per-shape Z/Alpha/Red/Green/Blue, falling back to FRB1 defaults when absent.
    private static void ReadColor(XElement el, Frb1ShapeData target)
    {
        target.Z = FloatEl(el, "Z");
        target.Alpha = FloatEl(el, "Alpha", 1f);
        target.Red = FloatEl(el, "Red", 1f);
        target.Green = FloatEl(el, "Green", 1f);
        target.Blue = FloatEl(el, "Blue", 1f);
    }

    /// <summary>
    /// Whether <paramref name="element"/> of an .achx is one of the FRB1 fields this type only carries (see the remarks of
    /// <see cref="Save(string)"/>): read and written back as they are, with no place in an .achj. For the AnimationEditor's
    /// conversions; reading and writing do not use it.
    /// </summary>
    internal static bool IsOnlyCarried(XElement element) => (element.Parent?.Name.LocalName, element.Name.LocalName) switch
    {
        ("AnimationChainArraySave", "FileName") => true,
        ("AnimationChain", "ColorKey" or "ParentFile") => true,
        ("AxisAlignedRectangleSave" or "CircleSave", "Parent") => true,
        ("PolygonSave", "RotationZ") => true,
        ("ShapeCollectionSave", "AxisAlignedCubeSaves" or "SphereSaves") => true,
        _ => false,
    };

    // A copy, so it does not keep the whole document it was read from.
    private static XElement? CarriedEl(XElement parent, string name) =>
        parent.Element(name) is { HasElements: true } el ? new XElement(el) : null;

    private static float FloatEl(XElement parent, string name, float defaultValue = 0f)
    {
        var el = parent.Element(name);
        if (el == null) return defaultValue;
        return float.TryParse(el.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : throw Wrong(el, "a number");
    }

    private static bool BoolEl(XElement parent, string name, bool defaultValue = false)
    {
        var el = parent.Element(name);
        return el != null ? ParseBool(el) : defaultValue;
    }

    private static int? IntElNullable(XElement parent, string name)
    {
        var el = parent.Element(name);
        if (el == null) return null;
        return int.TryParse(el.Value, CultureInfo.InvariantCulture, out var value) ? value : throw Wrong(el, "a whole number");
    }

    private static bool ParseBool(XElement el) =>
        bool.TryParse(el.Value, out var value) ? value : throw Wrong(el, "true or false");

    private static InvalidDataException Wrong(XElement el, string expected)
    {
        var context = XmlContext(el, null);
        return new InvalidDataException($"{(context == null ? "" : context + ": ")}{el.Name.LocalName} '{el.Value}' must be {expected}.");
    }

    private static ColorOperation? ColorOperationEl(XElement parent, string name, string location)
    {
        var el = parent.Element(name);
        return el != null ? ParseEnum<ColorOperation>(el.Value, name, XmlContext(el, location)) : null;
    }

    // Prefixes the element's line number when the document was loaded with SetLineInfo.
    private static string? XmlContext(XElement el, string? location)
    {
        var info = (IXmlLineInfo)el;
        if (!info.HasLineInfo()) return location;
        return location == null ? $"Line {info.LineNumber}" : $"Line {info.LineNumber}: {location}";
    }

    // Enum.TryParse accepts exactly what Enum.Parse accepts (names, numbers), so valid files read
    // the same as before; only the failure message changes (#1548).
    private static TEnum ParseEnum<TEnum>(string value, string propertyName, string? location) where TEnum : struct, Enum
    {
        if (Enum.TryParse<TEnum>(value, out var result))
            return result;

        var names = Enum.GetNames<TEnum>();
        var expected = names.Length == 1
            ? names[0]
            : string.Join(", ", names, 0, names.Length - 1) + " or " + names[^1];
        var prefix = location == null ? string.Empty : location + ": ";
        throw new InvalidDataException($"{prefix}{propertyName} '{value}' isn't valid (expected {expected}).");
    }

    private static AnimationChainListSave ParseJson(Func<JsonNode?> read)
    {
        JsonNode? root;
        try
        {
            root = read();
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException(ex.Message, ex);
        }

        try
        {
            return ParseJson(root as JsonObject ?? throw new InvalidDataException("This is not an animation file: an .achj holds a JSON object."));
        }
        // A JsonObject throws these only when it is read: a repeated property, and a string that is not valid UTF-16.
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            throw new InvalidDataException(ex.Message, ex);
        }
    }

    private static AnimationChainListSave ParseJson(JsonObject root)
    {
        var result = new AnimationChainListSave
        {
            FileRelativeTextures = BoolProp(root, "fileRelativeTextures", true),
        };

        if (StringProp(root, "timeMeasurementUnit") is { } tmu)
            result.TimeMeasurementUnit = ParseEnum<TimeMeasurementUnit>(tmu, "TimeMeasurementUnit", null);

        if (StringProp(root, "coordinateType") is { } ct)
            result.CoordinateType = ParseEnum<TextureCoordinateType>(ct, "CoordinateType", null);

        // Every .achj has the array, so a file without it is some other JSON, and opening it as empty would lose it on save.
        if (root["animationChains"] is null)
            throw new InvalidDataException("This is not an animation file: it has no \"animationChains\" array.");

        foreach (var chainObj in ObjectsProp(root, "animationChains"))
        {
            var chain = new AnimationChainSave
            {
                Name = StringProp(chainObj, "name") ?? string.Empty,
                IsLocked = BoolProp(chainObj, "locked"),
                Loop = BoolProp(chainObj, "loop", true),
                PingPong = BoolProp(chainObj, "pingPong"),
                Reverse = BoolProp(chainObj, "reverse"),
            };

            foreach (var frameObj in ObjectsProp(chainObj, "frames"))
                chain.Frames.Add(ParseFrameJson(frameObj, $"Animation '{chain.Name}', frame {chain.Frames.Count + 1}"));

            result.AnimationChains.Add(chain);
        }

        result.ProjectFile = StringProp(root, "projectFile");

        foreach (var fileObj in ObjectsProp(root, "tokenFiles"))
            result.TokenFiles.Add(new TokenFileSave
            {
                Alias = StringProp(fileObj, "alias") ?? string.Empty,
                Path = StringProp(fileObj, "path") ?? string.Empty,
            });

        return result;
    }

    private static AnimationFrameSave ParseFrameJson(JsonObject el, string location)
    {
        var frame = new AnimationFrameSave
        {
            TextureName = StringProp(el, "textureName") ?? string.Empty,
            FrameLength = FloatProp(el, "frameLength"),
            LeftCoordinate = FloatProp(el, "leftCoordinate"),
            RightCoordinate = FloatProp(el, "rightCoordinate", 1f),
            TopCoordinate = FloatProp(el, "topCoordinate"),
            BottomCoordinate = FloatProp(el, "bottomCoordinate", 1f),
            FlipHorizontal = BoolProp(el, "flipHorizontal"),
            FlipVertical = BoolProp(el, "flipVertical"),
            FlipDiagonal = BoolProp(el, "flipDiagonal"),
            RelativeX = FloatProp(el, "relativeX"),
            RelativeY = FloatProp(el, "relativeY"),
            ScaleX = FloatProp(el, "scaleX", 1f),
            ScaleY = FloatProp(el, "scaleY", 1f),
            OriginalWidth = IntPropNullable(el, "originalWidth"),
            OriginalHeight = IntPropNullable(el, "originalHeight"),
            TrimX = IntPropNullable(el, "trimX"),
            TrimY = IntPropNullable(el, "trimY"),
            Red = IntPropNullable(el, "red"),
            Green = IntPropNullable(el, "green"),
            Blue = IntPropNullable(el, "blue"),
            Alpha = IntPropNullable(el, "alpha"),
            ColorOperation = ColorOperationProp(el, "colorOperation", location),
            SkipOffsetKeyframe = BoolProp(el, "skipOffsetKeyframe"),
            SkipColorKeyframe = BoolProp(el, "skipColorKeyframe"),
            OffsetInterpolation = StringProp(el, "offsetInterpolation"),
            OffsetEasing = StringProp(el, "offsetEasing"),
            ColorInterpolation = StringProp(el, "colorInterpolation"),
            ColorEasing = StringProp(el, "colorEasing"),
            SkipScaleKeyframe = BoolProp(el, "skipScaleKeyframe"),
            ScaleInterpolation = StringProp(el, "scaleInterpolation"),
            ScaleEasing = StringProp(el, "scaleEasing"),
        };

        if (el["shapes"] is { } shapes)
            frame.ShapesSave = ParseShapesJson(shapes as JsonObject ?? throw Wrong(shapes, "an object"));

        foreach (var eventObj in ObjectsProp(el, "events", skipNulls: true))
            frame.Events.Add(new AnimationFrameEvent
            {
                Name = StringProp(eventObj, "name") ?? string.Empty,
                Data = StringProp(eventObj, "data"),
            });
        ReadTokenReferencesJson(el, frame.TokenReferences);

        return frame;
    }

    private static ShapesSave ParseShapesJson(JsonObject el)
    {
        var shapes = new ShapesSave();

        foreach (var r in ObjectsProp(el, "rectangles"))
        {
            var rect = new AARectSave
            {
                Name = StringProp(r, "name") ?? string.Empty,
                X = FloatProp(r, "x"),
                Y = FloatProp(r, "y"),
                ScaleX = FloatProp(r, "scaleX", 16f),
                ScaleY = FloatProp(r, "scaleY", 16f),
            };
            ReadColorJson(r, rect);
            ReadShapeKeyframesJson(r, rect);
            shapes.Add(rect);
        }

        foreach (var c in ObjectsProp(el, "circles"))
        {
            var circle = new CircleSave
            {
                Name = StringProp(c, "name") ?? string.Empty,
                X = FloatProp(c, "x"),
                Y = FloatProp(c, "y"),
                Radius = FloatProp(c, "radius", 16f),
            };
            ReadColorJson(c, circle);
            ReadShapeKeyframesJson(c, circle);
            shapes.Add(circle);
        }

        foreach (var p in ObjectsProp(el, "polygons"))
        {
            var poly = new PolygonSave
            {
                Name = StringProp(p, "name") ?? string.Empty,
                X = FloatProp(p, "x"),
                Y = FloatProp(p, "y"),
            };
            foreach (var pt in ObjectsProp(p, "points"))
                poly.Points.Add(new Vector2Save { X = FloatProp(pt, "x"), Y = FloatProp(pt, "y") });
            ReadColorJson(p, poly);
            ReadShapeKeyframesJson(p, poly);
            shapes.Add(poly);
        }

        return shapes;
    }

    // JSON counterpart of ReadColor: reads per-shape Z/Alpha/Red/Green/Blue, falling back to
    // FRB1 defaults when absent.
    private static void ReadColorJson(JsonObject el, Frb1ShapeData target)
    {
        target.Z = FloatProp(el, "z");
        target.Alpha = FloatProp(el, "alpha", 1f);
        target.Red = FloatProp(el, "red", 1f);
        target.Green = FloatProp(el, "green", 1f);
        target.Blue = FloatProp(el, "blue", 1f);
    }

    private static float FloatProp(JsonObject parent, string name, float defaultValue = 0f) =>
        TryProp(parent, name, "a number", out float value) ? value : defaultValue;

    private static bool BoolProp(JsonObject parent, string name, bool defaultValue = false) =>
        TryProp(parent, name, "true or false", out bool value) ? value : defaultValue;

    private static string? StringProp(JsonObject parent, string name) =>
        TryProp(parent, name, "a string", out string value) ? value : null;

    private static int? IntPropNullable(JsonObject parent, string name) =>
        TryProp(parent, name, "a whole number", out int value) ? value : null;

    private static ColorOperation? ColorOperationProp(JsonObject parent, string name, string location) =>
        StringProp(parent, name) is { } value ? ParseEnum<ColorOperation>(value, "ColorOperation", location) : null;

    // False for an absent property or JSON null; any other kind than the expected one is refused.
    private static bool TryProp<T>(JsonObject parent, string name, string expected, out T value) where T : notnull
    {
        value = default!;
        if (parent[name] is not { } node) return false;
        if (node is JsonValue json && json.TryGetValue<T>(out var read))
        {
            value = read;
            return true;
        }
        throw Wrong(node, expected);
    }

    // The objects of an array property; none for an absent property or JSON null.
    private static IEnumerable<JsonObject> ObjectsProp(JsonObject parent, string name, bool skipNulls = false)
    {
        if (parent[name] is not { } node) yield break;
        var array = node as JsonArray ?? throw Wrong(node, "an array");
        for (int i = 0; i < array.Count; i++)
            if (array[i] is not null || !skipNulls)
                yield return array[i] as JsonObject ?? throw new InvalidDataException($"{PathOf(array)}[{i}] must be an object.");
    }

    private static InvalidDataException Wrong(JsonNode node, string expected) => new($"{PathOf(node)} must be {expected}.");

    // GetPath starts at the root, as "$."
    private static string PathOf(JsonNode node) => node.GetPath()[2..];
}
