using System.Globalization;
using AnimationEditor.Core.Export;
using AnimationEditor.Core.IO;
using AnimationEditor.Editing;
using AnimationEditor.Views.Export;
using AnimationEditor.Views.Services;
using FilePath = AnimationEditor.Core.Paths.FilePath;

namespace AnimationEditor.Cli;

/// <summary>What <c>aecli render</c> produced: the files written, or why not. <see cref="UsageError"/> means the command line was malformed.</summary>
internal sealed record RenderOutcome(IReadOnlyList<string> Files, IReadOnlyList<(string Code, string Message)> Errors, string? UsageError = null)
{
    public IReadOnlyList<string> Warnings { get; init; } = [];

    public bool Success => Errors.Count == 0 && UsageError is null;
}

/// <summary>Writes PNGs of a sequence at times, or of a chain at frames or times, using the editor's scene logic and frame drawing; or a whole chain as the editor's animated GIF or WebP.</summary>
internal static class RenderCommand
{
    public const int MaxScale = 16;

    /// <summary>
    /// What a still is drawn on when --background is not given: a mid-tone, so dark outlines and light art both show, and a hue
    /// apart from the greens, reds and grays of the shapes and the grid. <see cref="EditJson.RenderHelp"/> names it.
    /// </summary>
    private const uint StillBackground = 0x8094C0;

    public static RenderOutcome Run(IReadOnlyList<string> files, IReadOnlyDictionary<string, string> values)
    {
        string file = files[0];
        bool columns = files.Count > 1 || values.ContainsKey("--columns");
        if (!values.TryGetValue("--out", out var outDir)) return Usage("render needs --out <dir>, or --out <picture.png> for one picture.");

        bool grid = values.ContainsKey("--grid"), shapes = values.ContainsKey("--shapes"), sheet = values.ContainsKey("--sheet");
        int scale = 4;
        if (values.TryGetValue("--scale", out var scaleText) && !(int.TryParse(scaleText, NumberStyles.None, CultureInfo.InvariantCulture, out scale) && scale is >= 1 and <= MaxScale))
            return Usage($"--scale must be a whole number from 1 to {MaxScale}.");

        bool gif = values.ContainsKey("--gif"), webp = values.ContainsKey("--webp");
        // An animated image is the editor's export, which is transparent; a still is there to be looked at.
        bool transparent = gif || webp;
        uint background = StillBackground;
        if (values.TryGetValue("--background", out var bg) && !TryParseBackground(bg, out transparent, out background))
            return Usage("--background must be 'transparent', a name (black, white, gray) or #RRGGBB.");

        values.TryGetValue("--before", out var before);
        if (!CliCommands.TryRenamed(values.GetValueOrDefault("--renamed"), out var renamed, out var renamedError)) return Usage(renamedError!);
        if (renamed.Count > 0 && before is null) return Usage("--renamed is for a comparison; give the old file or folder with --before.");

        StillBounds? bounds = null;
        if (values.TryGetValue("--bounds", out var boundsText) && !boundsText.Equals("auto", StringComparison.OrdinalIgnoreCase))
        {
            if (!TryParseBounds(boundsText, out var parsed)) return Usage("--bounds must be 'auto' or x,y,w,h with w and h above 0.");
            bounds = parsed;
        }
        var stillOptions = new StillRenderOptions(scale, transparent, background, grid, bounds, shapes);

        if (files.Any(Directory.Exists) || Directory.Exists(before))
        {
            if (files.Count > 1 || before is null) return Usage("a folder is drawn against its old version: render <folder> --before <old folder> --out <picture.png>.");
            if (NotForFolders.FirstOrDefault(values.ContainsKey) is { } one) return Usage($"{one} is for one file; two folders are drawn as one picture of everything that differs.");
            if (new[] { before, file }.FirstOrDefault(f => !Path.Exists(f)) is { } absent) return Failed(EditErrorCode.NotFound, $"Folder not found: {absent}");
            if (new[] { before, file }.FirstOrDefault(File.Exists) is { } single) return Usage($"{single} is a file and the other is a folder; give two files or two folders.");
            return RenderFolders(before, file, renamed, stillOptions, outDir);
        }

        if (columns && NotForColumns.FirstOrDefault(values.ContainsKey) is { } other)
            return Usage(other == "--before" ? "--before takes one file, or one folder with its old folder. To see several files side by side, give the old one as another file: render <old> <new> ... Columns do not pair renamed chains; render <new> --before <old> does."
                : $"{other} is for one file without --columns, which draws one image with a column per file or chain.");
        if (gif && webp) return Usage("give --gif or --webp, not both.");
        if (gif || webp)
        {
            if (StillOnly.FirstOrDefault(values.ContainsKey) is { } still) return Usage($"{still} is for PNGs; --gif and --webp play the whole chain or sequence.");
            var format = gif ? AnimatedImageFormat.Gif : AnimatedImageFormat.Webp;
            var options = new AnimationExportOptions(format.FrameRates[0], transparent, background, scale);
            if (SequenceFileReader.IsSequenceFile(file))
            {
                values.TryGetValue("--sequence", out var sequenceName);
                return RenderSequenceAnimated(file, sequenceName, format, options, outDir);
            }
            values.TryGetValue("--chain", out var chainName);
            return RenderAnimated(file, chainName, format, options, outDir);
        }

        if (before is not null)
        {
            if (values.ContainsKey("--at") || values.ContainsKey("--frame"))
                return Usage("--before shows every frame that differs, or every frame of --chain; leave out --at and --frame.");
            return RenderPairs(before, file, values.GetValueOrDefault("--chain"), renamed, stillOptions, outDir);
        }

        IReadOnlyList<double>? times = null;
        if (values.TryGetValue("--at", out var atText))
        {
            if (!TryParseList(atText, s => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && d >= 0 && double.IsFinite(d) ? d : null, out times))
                return Usage("--at must be a comma list of times in seconds, 0 or more (0,2.15,4.2).");
        }
        if (columns)
            return RenderColumns(files, values.GetValueOrDefault("--chain"), times, values.GetValueOrDefault("--frame"), stillOptions, outDir);

        bool isSequence = SequenceFileReader.IsSequenceFile(file);
        // A sheet with no frames named shows the whole chain, since one tile is no contact sheet.
        if (!values.TryGetValue("--frame", out var frames) && sheet && times is null && !isSequence) frames = "*";

        values.TryGetValue("--sequence", out var name);
        if (name is null) values.TryGetValue("--chain", out name);
        if (!CliCommands.TryPass(values, out int pass, out var passError)) return Usage(passError!);

        var plan = RenderPlanner.Plan(new RenderRequest(file, name, times, frames, pass), out var error, out var usage);
        if (plan is null) return usage ? Usage(error!) : Failed(RenderPlanner.CodeOf(error!), error!);
        if (!sheet && SharedFile(plan) is { } shared) return Failed(EditErrorCode.Refused, shared);
        if (TextureErrors(plan) is { Count: > 0 } textureErrors) return new RenderOutcome([], textureErrors);

        StillImages images;
        try
        {
            images = sheet
                ? StillImageRenderer.RenderSheet(plan.Frames, plan.Labels, plan.ResolveTexture, stillOptions)
                : StillImageRenderer.Render(plan.Frames, plan.ResolveTexture, stillOptions);
        }
        catch (InvalidOperationException ex)
        {
            return Failed(EditErrorCode.Unspecified, ex.Message);
        }

        IReadOnlyList<string> warnings = sheet && isSequence && times is null
            ? [.. plan.Warnings, "the sheet shows only time 0; give the times to draw with --at (0,0.5,1)."]
            : plan.Warnings;
        var named = images.Pngs.Select((png, i) => ((sheet ? plan.Name + "_sheet" : plan.Stems[i]) + ".png", png)).ToList();
        return Write(outDir, named, warnings, file);
    }

    // The options a still takes that mean nothing for a whole-chain animation.
    private static readonly string[] StillOnly = ["--frame", "--at", "--pass", "--sheet", "--shapes", "--grid", "--bounds", "--before"];

    private static readonly string[] NotForFolders = ["--chain", "--sequence", "--at", "--frame", "--pass", "--columns", "--gif", "--webp"];

    private static readonly string[] NotForColumns = ["--gif", "--webp", "--before", "--sequence", "--pass"];

    // One image with a column per file, or per chain of the only file, and a row per frame or time.
    private static RenderOutcome RenderColumns(IReadOnlyList<string> files, string? chain, IReadOnlyList<double>? times, string? frames, StillRenderOptions options, string outDir)
    {
        if (RenderPlanner.PlanColumns(files, chain, times, frames, out var error, out var usage) is not { } columns)
            return usage ? Usage(error!) : Failed(RenderPlanner.CodeOf(error!), error!);
        var plan = columns.Plan;
        if (TextureErrors(plan) is { Count: > 0 } textureErrors) return new RenderOutcome([], textureErrors);
        try
        {
            var image = StillImageRenderer.RenderColumns(plan.Frames, columns.Titles, plan.Labels, plan.ResolveTexture, options);
            return Write(outDir, [(plan.Name + "_columns.png", image.Pngs[0])], plan.Warnings, [.. files]);
        }
        catch (InvalidOperationException ex)
        {
            return Failed(EditErrorCode.Unspecified, ex.Message);
        }
    }

    // One sheet of BEFORE and AFTER tiles, a pair for each frame that differs, or for each frame of the chains asked for.
    private static RenderOutcome RenderPairs(string before, string after, string? chain, IReadOnlyList<(string Old, string New)> renamed, StillRenderOptions options, string outDir)
    {
        if (FileComparison.LoadRenamed(before, after, chain, "render --before", renamed, out var error) is not { } comparison) return Failed(RenderPlanner.CodeOf(error!), error!);
        var pairs = comparison.Frames.Where(f => chain is not null || f.Differs).ToList();
        if (pairs.Count == 0) return new RenderOutcome([], []) { Warnings = [.. comparison.Renames, .. comparison.MovedTextures, .. comparison.Warnings, chain is null ? "no frame differs, so nothing was drawn." : "the chains asked for have no frames, so nothing was drawn."] };

        var plan = new RenderPlan(RenderPlanner.FileName(Path.GetFileNameWithoutExtension(after)), [],
            pairs.SelectMany(p => new[] { p.BeforeLabel, p.AfterLabel }).ToList(), pairs.SelectMany(p => new[] { p.Before, p.After }).ToList(), comparison.ResolveTexture, []);
        if (TextureErrors(plan) is { Count: > 0 } textureErrors) return new RenderOutcome([], textureErrors);
        try
        {
            var sheet = StillImageRenderer.RenderSheet(plan.Frames, plan.Labels, plan.ResolveTexture, options, group: 2);
            return Write(outDir, [(plan.Name + "_before_after.png", sheet.Pngs[0])], [.. comparison.Renames, .. comparison.MovedTextures, .. comparison.Warnings], before, after);
        }
        catch (InvalidOperationException ex)
        {
            return Failed(EditErrorCode.Unspecified, ex.Message);
        }
    }

    // One picture with a section for each file of the folders that differs, in the order diff lists them.
    private static RenderOutcome RenderFolders(string before, string after, IReadOnlyList<(string Old, string New)> renamed, StillRenderOptions options, string outDir)
    {
        if (FolderComparison.Load(before, after, renamed, out var error) is not { } folders) return Failed(EditErrorCode.NotFound, error!);
        var errors = new List<(string Code, string Message)>();
        var warnings = new List<string>();
        var sections = new List<StillSection>();
        foreach (var entry in folders.Entries.Where(e => e.Change != "same"))
        {
            var part = FolderSections.Of(entry);
            var section = part.Section;
            if (section.Frames.Count > 0 && TextureErrors(new RenderPlan("", [], [], section.Frames, section.ResolveTexture, [])) is { Count: > 0 } textureErrors)
            {
                section = section with { Frames = [], Labels = [], Lines = [.. section.Lines, .. textureErrors.Select(e => $"not drawn: {e.Message}")] };
                // Frames that have no texture are nothing wrong; a texture that is missing is.
                errors.AddRange(textureErrors.Where(e => e.Code != nameof(EditErrorCode.Unspecified)).Select(e => (e.Code, $"{entry.File}: {e.Message}")));
            }
            if (part.Error is { } failure) errors.Add((RenderPlanner.CodeOf(failure).ToString(), $"{entry.File}: {failure}"));
            sections.Add(section);
            warnings.AddRange((entry.Comparison?.Warnings ?? []).Concat(entry.After is null || ItemComparison.IsTokenFile(entry.File) ? [] : TokenCheck.Warnings(entry.After)).Select(w => $"{entry.File}: {w}"));
        }
        if (sections.Count == 0) return new RenderOutcome([], []) { Warnings = ["no file differs, so nothing was drawn."] };
        try
        {
            var picture = StillImageRenderer.RenderSections(sections, options);
            var name = RenderPlanner.FileName(Path.GetFileName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(after)))) + "_before_after.png";
            var written = Write(outDir, [(name, picture.Pngs[0])], warnings, folders.Entries.SelectMany(e => new[] { e.Before, e.After }).OfType<string>().ToArray());
            return written with { Errors = [.. written.Errors, .. errors] };
        }
        catch (InvalidOperationException ex)
        {
            return Failed(EditErrorCode.Unspecified, ex.Message);
        }
    }

    // The editor's Export as GIF/WebP at the format's default frame rate (its dialog's first choice), one file named after the chain.
    private static RenderOutcome RenderAnimated(string file, string? chainName, AnimatedImageFormat format, AnimationExportOptions options, string outDir)
    {
        if (RenderPlanner.PlanAnimation(file, chainName, out var error, out var usage) is not var (source, plan))
            return usage ? Usage(error!) : Failed(RenderPlanner.CodeOf(error!), error!);
        if (TextureErrors(plan) is { Count: > 0 } textureErrors) return new RenderOutcome([], textureErrors);

        return Encode(() => AnimatedImageRenderers.Render(format, [source], plan.ResolveTexture, 1f, options), plan.Name + "." + format.Extension, outDir, file);
    }

    // One pass of the sequence, each image frame composed as render --at composes that time, at the format's default frame rate.
    private static RenderOutcome RenderSequenceAnimated(string file, string? sequenceName, AnimatedImageFormat format, AnimationExportOptions options, string outDir)
    {
        if (RenderPlanner.PlanSequenceAnimation(file, sequenceName, format, options.FrameRate, out var error, out var usage) is not { } plan)
            return usage ? Usage(error!) : Failed(RenderPlanner.CodeOf(error!), error!);
        if (TextureErrors(plan) is { Count: > 0 } textureErrors) return new RenderOutcome([], textureErrors);

        return Encode(() => AnimatedImageRenderers.Render(format, plan.Frames, plan.ResolveTexture, 1f, options), plan.Stems[0] + "." + format.Extension, outDir, file);
    }

    private static RenderOutcome Encode(Func<byte[]> render, string fileName, string outDir, string file)
    {
        byte[] image;
        try
        {
            image = render();
        }
        catch (InvalidOperationException ex)
        {
            return Failed(EditErrorCode.Unspecified, ex.Message);
        }
        return Write(outDir, [(fileName, image)], [], file);
    }

    private static readonly string[] PictureExtensions = [".png", ".gif", ".webp", ".jpg", ".jpeg", ".bmp"];

    // Every texture of the file, or of the files a sequence file plays.
    private static IEnumerable<string> ArtOf(string file) => SequenceFileReader.IsSequenceFile(file)
        // A source that is a sequence file itself, which the editor refuses, plays nothing, and may be this file.
        ? (SequenceFileReader.Read(file).Document?.Sources ?? []).Where(source => !SequenceFileReader.IsSequenceFile(source)).SelectMany(source => ArtOf(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file))!, source)))
        : (AnimationFileReader.Read(file).Document?.AnimationChains ?? []).SelectMany(c => c.Frames).Select(f => RenderPlanner.TextureOf(file, f)).OfType<string>();

    /// <param name="outDir">The folder, or for a single picture its file.</param>
    /// <param name="drawn">The files the pictures are of, whose own art is never replaced.</param>
    private static RenderOutcome Write(string outDir, IReadOnlyList<(string Name, byte[] Bytes)> images, IReadOnlyList<string> warnings, params string[] drawn)
    {
        var extension = Path.GetExtension(outDir).ToLowerInvariant();
        if (PictureExtensions.Contains(extension) && !Directory.Exists(outDir))
        {
            var kind = Path.GetExtension(images[0].Name);
            if (images.Count > 1) return Usage($"--out {outDir} is one picture, and this draws {images.Count}; add --sheet for one picture, or give --out a folder.");
            if (extension != kind) return Usage($"--out {outDir} is a {extension}, and this draws a {kind}; give it that extension, or give --out a folder.");
            images = [(Path.GetFileName(outDir), images[0].Bytes)];
            outDir = Path.GetDirectoryName(Path.GetFullPath(outDir))!;
        }
        try
        {
            var files = images.Select(i => Path.GetFullPath(Path.Combine(outDir, i.Name))).ToList();
            var replaced = files.Where(File.Exists).Select(f => Path.GetFileName(f)).ToList();
            if (replaced.Count > 0 && drawn.SelectMany(ArtOf).Select(p => new FilePath(p)).ToHashSet() is var art && files.Find(f => art.Contains(new FilePath(f))) is { } own)
                return Failed(EditErrorCode.Refused, $"{own} is art of the file being drawn, so it was not replaced. Give --out another name or folder.");
            Directory.CreateDirectory(outDir);
            foreach (var (path, image) in files.Zip(images)) File.WriteAllBytes(path, image.Bytes);
            return new RenderOutcome(files, []) { Warnings = replaced.Count == 0 ? warnings : [.. warnings, $"replaced {string.Join(", ", replaced)} (already there). To keep both, give another --out."] };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Failed(EditErrorCode.Unspecified, $"Could not write to {outDir}: {ex.Message}");
        }
    }

    // The renderer leaves out a frame whose texture it cannot load, so what it would leave out is refused here.
    private static IReadOnlyList<(string Code, string Message)> TextureErrors(RenderPlan plan)
    {
        var errors = new List<(string, string)>();
        var layers = plan.Frames.SelectMany(f => f.Layers).ToList();
        foreach (var layer in layers.DistinctBy(l => plan.ResolveTexture(l.Frame), StringComparer.OrdinalIgnoreCase))
        {
            if (plan.ResolveTexture(layer.Frame) is not { } path) continue;
            string where = $"(frame {layer.Chain.Name}/{layer.Chain.Frames.IndexOf(layer.Frame)})", name = layer.Frame.TextureName;
            if (TextureProblem(path, name) is not var (code, problem)) continue;
            errors.Add((code.ToString(), problem.EndsWith('.') ? problem : $"{problem} {where}."));
        }
        if (errors.Count == 0 && layers.All(l => plan.ResolveTexture(l.Frame) is null))
            errors.Add((nameof(EditErrorCode.Unspecified), "Nothing to draw: the frames shown have no texture."));
        return errors;
    }

    /// <summary>Why the texture at <paramref name="path"/> cannot be drawn, or null when it can. A sentence when it needs no more said.</summary>
    internal static (EditErrorCode Code, string Message)? TextureProblem(string path, string name) =>
        !File.Exists(path) ? (EditErrorCode.TextureNotFound, $"Texture '{name}' not found")
        : SkiaFileDecoder.ReadSize(path) is not var (width, height) ? (EditErrorCode.TextureUndecodable, $"Texture '{name}' could not be read as an image")
        : ImageSizeLimit.Exceeds(width, height) ? (EditErrorCode.TextureUndecodable, ImageSizeLimit.Describe(name, width, height))
        : null;

    // Chain names that differ only by case, or by characters a file name cannot hold, would overwrite each other's image.
    private static string? SharedFile(RenderPlan plan)
    {
        var clash = plan.Stems.Zip(plan.Labels).GroupBy(p => p.First, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(g => g.Select(p => p.Second).Distinct().Count() > 1);
        return clash is null ? null
            : $"{string.Join(" and ", clash.Select(p => $"'{p.Second}'").Distinct())} would both be written to {clash.Key}.png. Use --sheet, or render each chain into its own --out folder.";
    }

    private static RenderOutcome Usage(string message) => new([], [], message);

    private static RenderOutcome Failed(EditErrorCode code, string message) => new([], [(code.ToString(), message)]);

    private static bool TryParseList<T>(string text, Func<string, T?> parse, out IReadOnlyList<T>? result) where T : struct
    {
        var list = new List<T>();
        foreach (var part in text.Split(',', StringSplitOptions.TrimEntries))
        {
            if (parse(part) is not { } value) { result = null; return false; }
            list.Add(value);
        }
        result = list;
        return list.Count > 0;
    }

    private static bool TryParseBackground(string text, out bool transparent, out uint argb)
    {
        transparent = false;
        argb = 0;
        switch (text.ToLowerInvariant())
        {
            case "transparent": transparent = true; return true;
            case "black": return true;
            case "white": argb = 0xFFFFFF; return true;
            case "gray": case "grey": argb = 0x808080; return true;
        }
        return text.Length == 7 && text[0] == '#' && uint.TryParse(text.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out argb);
    }

    private static bool TryParseBounds(string text, out StillBounds bounds)
    {
        bounds = default;
        var parts = text.Split(',', StringSplitOptions.TrimEntries);
        if (parts.Length != 4) return false;
        var n = new float[4];
        for (int i = 0; i < 4; i++)
            if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out n[i]) || !float.IsFinite(n[i])) return false;
        if (n[2] <= 0 || n[3] <= 0) return false;
        bounds = new StillBounds(n[0], n[1], n[2], n[3]);
        return true;
    }
}
