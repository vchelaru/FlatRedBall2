using AnimationEditor.Core;
using AnimationEditor.Core.CommandsAndState;
using AnimationEditor.Core.IO;
using AnimationEditor.Core.Paths;
using AnimationEditor.Core.Tokens;
using AnimationEditor.Core.Utilities;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Editing;

/// <summary>A sub-rectangle of a texture in pixels.</summary>
public readonly record struct FramePixelRegion(int X, int Y, int Width, int Height);

/// <summary>
/// Adds, removes, duplicates and reorders chains and frames (#1811). Never touches selection; each
/// change is one undo step (adding a frame with a length is two). A chain or frame in a locked chain
/// fails with <see cref="EditErrorCode.Locked"/> rather than being skipped silently.
/// <see cref="EditResult.ChangedItems"/> holds the address of the item the operation produced or removed.
/// </summary>
public static class StructureEdit
{
    /// <summary>
    /// Appends a chain named <paramref name="name"/> (trimmed). Unlike the editor's own Add Animation, which
    /// de-duplicates silently, a name another chain holds fails with <see cref="EditErrorCode.DuplicateName"/>.
    /// </summary>
    public static EditResult AddChain(IProjectManager projectManager, IAppCommands commands, string name)
    {
        name = name.Trim();
        var check = CheckNewChainName(projectManager, name);
        if (check is not null) return check;

        var chain = commands.AddAnimationChainWithName(name);
        return chain is null ? Fail(EditErrorCode.Refused, $"Could not add chain '{name}'.") : Ok(chain.Name);
    }

    public static EditResult DeleteChain(IProjectManager projectManager, IAppCommands commands, AnimationChainSave chain)
    {
        if (!Contains(projectManager, chain)) return Fail(EditErrorCode.NotFound, $"Chain '{chain.Name}' is not in the file.");
        if (chain.IsLocked) return LockedFail(chain);

        commands.DeleteAnimationChains([chain]);
        return Ok(chain.Name);
    }

    /// <summary>
    /// Inserts a copy of <paramref name="source"/> after it. <paramref name="newName"/> null picks the editor's
    /// numbered name (Walk becomes Walk2); a given name must be non-empty and unused. A <paramref name="flip"/> flips the copy's
    /// frames, offsets and shapes, and then null picks the name with its direction word swapped (WalkRight becomes WalkLeft), failing
    /// when there is not exactly one such word or the name is taken, where the editor would number it.
    /// </summary>
    public static EditResult DuplicateChain(
        IProjectManager projectManager, IAppCommands commands, AnimationChainSave source, string? newName, ChainFlip flip = ChainFlip.None)
    {
        if (!Contains(projectManager, source)) return Fail(EditErrorCode.NotFound, $"Chain '{source.Name}' is not in the file.");

        if (newName is null && flip != ChainFlip.None)
        {
            newName = ChainFlipNaming.ClearName(source.Name, flip, source.Frames);
            if (newName is null)
                return Fail(EditErrorCode.InvalidValue, $"'{source.Name}' has no single direction (Left, Right, Up, Down) for this flip to swap; name the copy with name=<new name>.");
            if (projectManager.AnimationChainListSave!.AnimationChains.Any(c => c.Name == newName))
                return Fail(EditErrorCode.DuplicateName, $"The flipped copy of '{source.Name}' would be '{newName}', which already exists; name the copy with name=<new name>.");
        }
        else if (newName is not null)
        {
            newName = newName.Trim();
            var check = CheckNewChainName(projectManager, newName);
            if (check is not null) return check;
        }

        if (flip != ChainFlip.None && BoundValueAFlipChanges(source, flip) is { } bound)
            return Fail(EditErrorCode.TokenBound, $"{EditOps.BoundTo(projectManager.AnimationChainListSave!, bound)}, and the mirrored copy needs another value. "
                + $"Unbind the field first (unbind-token {EditOps.AddressOf(projectManager.AnimationChainListSave!, bound.Owner)} property={bound.Property}), or duplicate without flip.");

        var copy = commands.DuplicateChain(source, flip, newName);
        return copy is null ? Fail(EditErrorCode.Refused, $"Could not duplicate chain '{source.Name}'.") : Ok(copy.Name);
    }

    // A copy keeps the bindings, so a mirrored value would be put back by the next open.
    private static KeptBoundValue? BoundValueAFlipChanges(AnimationChainSave source, ChainFlip flip)
    {
        var owners = TokenOwners.All(new AnimationChainListSave { AnimationChains = [source] }).Select(o => o.Owner);
        var mirrored = TokenOwners.All(new AnimationChainListSave { AnimationChains = [AppCommands.CloneChainWithFlip(source, flip)] }).Select(o => o.Owner);
        return owners.Zip(mirrored).SelectMany(pair => TokenProperties.Of(pair.First)
                .Where(p => TokenBindings.Find(pair.First, p) is not null && TokenProperties.Get(pair.First, p) != TokenProperties.Get(pair.Second, p))
                .Select(p => new KeptBoundValue(pair.First, p)))
            .FirstOrDefault();
    }

    /// <summary>
    /// Appends copies of the chains of the .achx/.achj <paramref name="sourcePath"/> that <paramref name="pattern"/> (a name
    /// or glob, or a comma list of them) matches, as one undo step: a glob in that file's order, a list in the order written. Textures are referenced where they are, and lengths are
    /// converted to the receiving file's unit. <paramref name="newName"/> renames a single copy. A name already in use fails
    /// the whole import. The source file is only read.
    /// </summary>
    public static EditResult ImportChains(
        IProjectManager projectManager, IAppCommands commands, string sourcePath, string pattern, string? newName)
    {
        var sourceName = Path.GetFileName(sourcePath);
        if (ReadImportSource(projectManager, sourcePath, "Chains", "use duplicate-chain to copy a chain inside one file", out var source) is { } unreadable)
            return unreadable;

        var chains = new List<AnimationChainSave>();
        // A chain's name can have a comma in it.
        foreach (var item in source.AnimationChains.Any(c => c.Name == pattern) ? [pattern] : pattern.Split(',', StringSplitOptions.TrimEntries))
        {
            if (EditSelectors.IsGlob(item))
            {
                var names = EditSelectors.ExpandChains(source, item);
                if (!names.Ok) return Fail(names.Code, $"{sourceName}: {names.Error}");
                var matches = source.AnimationChains.Where(c => names.Targets!.Contains(c.Name)).ToList();
                var twice = matches.GroupBy(c => c.Name).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
                if (twice.Count > 0)
                    return Fail(EditErrorCode.Ambiguous, $"{sourceName}: more than one chain is named {Quoted(twice)}; rename them in the editor first.");
                chains.AddRange(matches.Except(chains));
            }
            else
            {
                var chain = EditAddress.ResolveChain(source, item);
                if (!chain.Ok) return Fail(chain.Code, $"{sourceName}: {chain.Error}");
                if (!chains.Contains(chain.Value!)) chains.Add(chain.Value!);
            }
        }

        if (newName is not null)
        {
            if (chains.Count > 1)
                return Fail(EditErrorCode.InvalidValue, $"name is for a single chain, but '{pattern}' names {chains.Count} chains.");
            newName = newName.Trim();
            if (CheckNewChainName(projectManager, newName) is { } refused) return refused;
            chains[0].Name = newName;
        }

        var document = projectManager.AnimationChainListSave!;
        var taken = document.AnimationChains.Select(c => c.Name).ToHashSet();
        var clashes = chains.Where(c => taken.Contains(c.Name)).Select(c => c.Name).ToList();
        if (clashes.Count > 0)
            return Fail(EditErrorCode.DuplicateName,
                $"The file already has chains named {Quoted(clashes)}; rename them, or import one chain at a time with name=<new name>.");

        if (AdaptImported(projectManager, source, sourcePath, chains) is { } unconvertible) return unconvertible;
        var tokenFiles = TokenPaste.CarriedFiles(new TokenDocument(source, sourcePath), chains);
        if (CheckTokenAliases(projectManager, source, sourceName, tokenFiles) is { } clash) return clash;
        commands.PasteChains(chains, document.AnimationChains.Count, tokenFiles);
        return Ok([.. chains.Select(c => c.Name)]) with { Warnings = MissingTokenFiles(source, sourceName, tokenFiles) };
    }

    /// <summary>
    /// Inserts copies of the frames of the .achx/.achj <paramref name="sourcePath"/> that <paramref name="address"/> (a list of
    /// frame addresses and frame selectors) names, in the order written and as one block, at zero-based <paramref name="index"/> of
    /// <paramref name="to"/> (null: at the end). Textures and lengths are carried over as <see cref="ImportChains"/> does. The
    /// source file is only read.
    /// </summary>
    public static EditResult ImportFrames(
        IProjectManager projectManager, IAppCommands commands, string sourcePath, string address, AnimationChainSave to, int? index)
    {
        if (to.IsLocked) return LockedFail(to);
        var slot = index ?? to.Frames.Count;
        if (slot < 0 || slot > to.Frames.Count) return OutOfRange(slot, to.Frames.Count + 1, "frame");

        if (ReadImportSource(projectManager, sourcePath, "Frames", "use duplicate-frame with its to field to copy frames inside one file", out var source) is { } unreadable)
            return unreadable;
        var picked = SelectorExpander.ResolveFrameList(source, address);
        if (picked.Frames is null) return Fail(picked.Code, $"{Path.GetFileName(sourcePath)}: {picked.Error}");

        var frames = picked.Frames.Select(f => f.Frame).ToList();
        if (AdaptImported(projectManager, source, sourcePath, [new AnimationChainSave { Frames = frames.Distinct().ToList() }]) is { } unconvertible) return unconvertible;
        var tokenFiles = TokenPaste.CarriedFiles(new TokenDocument(source, sourcePath), frames);
        if (CheckTokenAliases(projectManager, source, Path.GetFileName(sourcePath), tokenFiles) is { } clash) return clash;
        commands.PasteFrames(to, frames, slot, tokenFiles);
        return Ok([.. Enumerable.Range(slot, frames.Count).Select(i => $"{to.Name}/{i}")])
            with { Warnings = MissingTokenFiles(source, Path.GetFileName(sourcePath), tokenFiles) };
    }

    // References to a missing file keep their alias, so a different file the receiving file lists under it would set the imported fields.
    private static EditResult? CheckTokenAliases(
        IProjectManager projectManager, AnimationChainListSave source, string sourceName, List<TokenFileSave> carried)
    {
        var target = new TokenDocument(projectManager.AnimationChainListSave!, projectManager.FileName);
        var clash = carried.FirstOrDefault(f => !File.Exists(f.Path)
            && target.Save.TokenFiles.Any(t => t.Alias == f.Alias && new FilePath(target.FullPathOf(t)) != new FilePath(f.Path)));
        return clash is null ? null : Fail(EditErrorCode.Refused,
            $"{sourceName}: token file '{source.TokenFiles.First(t => t.Alias == clash.Alias).Path}' was not found, and this file uses its alias '{clash.Alias}' for a different token file. "
            + "Restore the missing file, or unbind the fields that use it before importing.");
    }

    // The paste leaves a token file that does not exist out of the receiving file's list, so nothing later reports it.
    private static List<string> MissingTokenFiles(AnimationChainListSave source, string sourceName, List<TokenFileSave> carried) =>
        carried.Where(f => !File.Exists(f.Path))
            .Select(f => $"{sourceName}: token file '{source.TokenFiles.First(t => t.Alias == f.Alias).Path}' was not found, so the imported fields bound to it keep their stored values.")
            .ToList();

    /// <summary>Reads the file to import from, or says why it cannot be.</summary>
    /// <param name="what">What is imported, to start the message with.</param>
    /// <param name="insideOneFile">What to do instead when it is the file being edited.</param>
    private static EditResult? ReadImportSource(
        IProjectManager projectManager, string sourcePath, string what, string insideOneFile, out AnimationChainListSave source)
    {
        source = null!;
        if (Path.GetExtension(sourcePath).ToLowerInvariant() is not (".achx" or ".achj"))
            return Fail(EditErrorCode.UnsupportedFile, $"{what} can only be imported from an .achx or .achj: {sourcePath}");
        if (!File.Exists(sourcePath)) return Fail(EditErrorCode.NotFound, $"File not found: {sourcePath}");
        if (projectManager.FileName is { } current && new FilePath(sourcePath) == new FilePath(current))
            return Fail(EditErrorCode.Refused, $"{Path.GetFileName(sourcePath)} is the file being edited; {insideOneFile}.");

        var read = AnimationFileReader.Read(sourcePath);
        if (read.Document is null) return Fail(EditErrorCode.IoFailed, read.Error!);
        source = read.Document;
        return null;
    }

    /// <summary>Turns <paramref name="chains"/> of <paramref name="source"/> into the receiving file's coordinates, time unit and texture paths.</summary>
    private static EditResult? AdaptImported(
        IProjectManager projectManager, AnimationChainListSave source, string sourcePath, List<AnimationChainSave> chains)
    {
        var sourceName = Path.GetFileName(sourcePath);
        var names = chains.Select(c => RenameEdit.CheckAddressable("Chain", c.Name))
            .Concat(chains.SelectMany(c => c.Frames).SelectMany(f => f.ShapesSave?.Shapes.OfType<ShapeSave>() ?? []).Select(s => RenameEdit.CheckAddressable("Shape", s.Name)));
        if (names.FirstOrDefault(f => f is not null) is { } unreachable) return Fail(unreachable.CodeAt(0), $"{sourceName}: {unreachable.Errors[0]}");

        // Only the chains that come along need their textures to convert a UV file.
        var all = source.AnimationChains;
        source.AnimationChains = chains;
        var bound = TokenLockGuard.Capture(source, withDocument: false);
        try { AnimationFileLoader.ConvertToEditorCoordinates(source, new FilePath(sourcePath)); }
        catch (InvalidOperationException ex) { return Fail(EditErrorCode.UnsupportedFile, $"{Path.GetFileName(sourcePath)}: {ex.Message}"); }

        ClipboardPayload.Retarget(chains, Path.GetDirectoryName(sourcePath)!, FrameLengthUnit.Of(source), FrameLengthUnit.Of(projectManager.AnimationChainListSave));
        if (bound?.Restore() is [var converted, ..])
        {
            source.AnimationChains = all;
            return Fail(EditErrorCode.TokenBound, $"{sourceName}: {EditOps.BoundTo(source, converted)}, and importing it into this file would convert its units. Unbind the field first.");
        }
        var folder = Path.GetDirectoryName(projectManager.FileName) ?? string.Empty;
        foreach (var frame in chains.SelectMany(c => c.Frames))
            frame.TextureName = TexturePathHelper.NormalizeStoredTextureName(frame.TextureName, folder);
        return null;
    }

    private static string Quoted(IEnumerable<string> names) => string.Join(", ", names.Select(n => $"'{n}'"));

    /// <summary>Moves <paramref name="chain"/> so it ends up at zero-based <paramref name="index"/>.</summary>
    public static EditResult ReorderChain(
        IProjectManager projectManager, IAppCommands commands, AnimationChainSave chain, int index)
    {
        var chains = projectManager.AnimationChainListSave?.AnimationChains;
        var current = chains?.IndexOf(chain) ?? -1;
        if (chains is null || current < 0) return Fail(EditErrorCode.NotFound, $"Chain '{chain.Name}' is not in the file.");
        if (index < 0 || index >= chains.Count) return OutOfRange(index, chains.Count, "chain");

        if (index == current) return Ok();

        commands.MoveChain(chain, index - current);
        return Ok(chain.Name);
    }

    /// <summary>Sorts the chains by name, in the order the editor's Sort Animations Alphabetically gives. The changed items are the chains that moved.</summary>
    public static EditResult SortChains(IProjectManager projectManager, IAppCommands commands)
    {
        if (projectManager.AnimationChainListSave?.AnimationChains is not { } chains) return Fail(EditErrorCode.NotFound, "No animation file is loaded.");
        var before = chains.ToList();
        commands.SortAnimationsAlphabetically();
        return Ok([.. chains.Where((c, i) => !ReferenceEquals(c, before[i])).Select(c => c.Name)]);
    }

    /// <summary>
    /// Appends a frame showing <paramref name="absoluteTexture"/>, stored relative to the .achx. The file must
    /// exist and pass <paramref name="probe"/>. Without <paramref name="region"/> the frame shows the whole texture, whose
    /// size must be readable, with a region or without. Without <paramref name="length"/> the
    /// frame gets the default length of the file's own time unit; a given length is in that unit and
    /// in <see cref="PropertyEdit.SetFrameLength"/>'s range.
    /// </summary>
    public static EditResult AddFrame(
        IProjectManager projectManager, IAppCommands commands, AnimationChainSave chain,
        string absoluteTexture, FramePixelRegion? region, float? length, ITextureProbe probe)
    {
        if (chain.IsLocked) return LockedFail(chain);
        if (FrameTextureEdit.CheckImage(absoluteTexture, probe) is { } notAnImage) return notAnImage;
        if (length is { } given && PropertyEdit.CheckLength(
                FrameLengthUnit.Of(projectManager.AnimationChainListSave), given, $"{chain.Name}/{chain.Frames.Count}") is { } bad)
            return bad;

        if (region is { } r)
        {
            var read = commands.GetTextureSize(absoluteTexture);
            if (read is null) return FrameTextureEdit.UnknownSize("A region", absoluteTexture);
            if (PropertyEdit.CheckInside(r, read.Value) is { } outside) return outside;
        }
        else if (FrameTextureEdit.CheckTexture(projectManager, commands, absoluteTexture, probe) is { } refused)
        {
            return refused;
        }

        if (region is { } added
            && TsxEdit.CheckFrameSize(projectManager, chain, new FrameRegion(added.X, added.Y, added.X + added.Width, added.Y + added.Height)) is { } otherSize)
            return otherSize;

        var folder = string.IsNullOrEmpty(projectManager.FileName) ? string.Empty : Path.GetDirectoryName(projectManager.FileName) ?? string.Empty;
        var stored = folder.Length == 0 ? absoluteTexture : TexturePathHelper.ComputeStorePath(absoluteTexture, folder);

        if (region is { } rect)
            commands.AddFrameFromPixelBounds(chain, stored, rect.X, rect.Y, rect.X + rect.Width, rect.Y + rect.Height);
        else
            commands.AddFrame(chain, stored);

        var frame = chain.Frames[^1];
        if (length is { } value) commands.SetFrameLength([frame], value);
        return Ok($"{chain.Name}/{chain.Frames.Count - 1}");
    }

    /// <summary>
    /// Appends a frame for each cell of a sprite sheet grid (#1811), row by row from the top-left, starting at
    /// cell <paramref name="start"/> and taking <paramref name="count"/> cells (null: to the end of the grid). Cells are
    /// <paramref name="cellWidth"/> by <paramref name="cellHeight"/> pixels, on a .tsx spaced by the tileset's margin and
    /// spacing; the whole grid must lie inside the texture. Everything is validated before the first frame is added. Each frame goes through
    /// <see cref="AddFrame"/>, so the texture checks, stored path and length rules are the same.
    /// </summary>
    public static EditResult AddFramesGrid(
        IProjectManager projectManager, IAppCommands commands, AnimationChainSave chain, string absoluteTexture,
        int cellWidth, int cellHeight, int columns, int rows, int start, int? count, float? frameLength, ITextureProbe probe)
    {
        if (chain.IsLocked) return LockedFail(chain);
        if (cellWidth <= 0 || cellHeight <= 0 || columns <= 0 || rows <= 0)
            return Fail(EditErrorCode.InvalidValue, "cellWidth, cellHeight, columns and rows must all be greater than zero.");
        if (FrameTextureEdit.CheckImage(absoluteTexture, probe) is { } notAnImage) return notAnImage;

        var size = commands.GetTextureSize(absoluteTexture);
        if (size is null) return FrameTextureEdit.UnknownSize("A grid", absoluteTexture);
        // A .tsx's cells follow the tileset's margin and spacing; any other sheet's touch, starting at 0.
        var (margin, spacing) = projectManager.TsxTileGrid is { } grid ? (grid.Margin, grid.Spacing) : (0, 0);
        long strideX = (long)cellWidth + spacing, strideY = (long)cellHeight + spacing;
        if (margin + columns * strideX - spacing > size.Value.Width || margin + rows * strideY - spacing > size.Value.Height)
            return Fail(EditErrorCode.InvalidValue,
                $"A {columns}x{rows} grid of {cellWidth}x{cellHeight} cells{(margin > 0 || spacing > 0 ? $" (margin {margin}, spacing {spacing})" : "")} does not fit the {size.Value.Width}x{size.Value.Height} texture.");

        var cells = columns * rows;
        if (start < 0 || start >= cells)
            return Fail(EditErrorCode.IndexOutOfRange, $"start {start} is out of range: the grid has {cells} cell(s), numbered 0 to {cells - 1} row by row.");
        var take = count ?? cells - start;
        if (take <= 0 || start + take > cells)
            return Fail(EditErrorCode.IndexOutOfRange, $"count {take} does not fit: {cells - start} cell(s) remain from start {start}.");

        var firstNew = chain.Frames.Count;
        for (int cell = start; cell < start + take; cell++)
        {
            var region = new FramePixelRegion((int)(margin + cell % columns * strideX), (int)(margin + cell / columns * strideY), cellWidth, cellHeight);
            var added = AddFrame(projectManager, commands, chain, absoluteTexture, region, frameLength, probe);
            if (!added.Success) return added;
        }
        return Ok($"{chain.Name}/{firstNew}-{chain.Frames.Count - 1}");
    }

    public static EditResult DeleteFrame(IAppCommands commands, AnimationChainSave chain, AnimationFrameSave frame)
    {
        var index = chain.Frames.IndexOf(frame);
        if (index < 0) return Fail(EditErrorCode.NotFound, $"The frame is not in chain '{chain.Name}'.");
        if (chain.IsLocked) return LockedFail(chain);

        commands.DeleteFrames([frame]);
        return Ok($"{chain.Name}/{index}");
    }

    /// <summary>Inserts a copy of <paramref name="frame"/> right after it.</summary>
    public static EditResult DuplicateFrame(IAppCommands commands, AnimationChainSave chain, AnimationFrameSave frame)
    {
        var index = chain.Frames.IndexOf(frame);
        if (index < 0) return Fail(EditErrorCode.NotFound, $"The frame is not in chain '{chain.Name}'.");
        if (chain.IsLocked) return LockedFail(chain);

        var copy = commands.DuplicateFrame(frame, chain);
        return copy is null
            ? Fail(EditErrorCode.Refused, $"Could not duplicate frame {index} of '{chain.Name}'.")
            : Ok($"{chain.Name}/{chain.Frames.IndexOf(copy)}");
    }

    /// <summary>
    /// Inserts copies of <paramref name="sources"/>, in order and as one block, at zero-based <paramref name="index"/> of
    /// <paramref name="to"/> (null: at the end). A null <paramref name="to"/> is each source's own chain. Only the
    /// destination must be unlocked.
    /// </summary>
    public static EditResult DuplicateFramesTo(
        IProjectManager projectManager, IAppCommands commands, IReadOnlyList<FrameRef> sources, AnimationChainSave? to, int? index)
    {
        var changed = new List<string>();
        foreach (var block in sources.GroupBy(s => to ?? s.Chain))
        {
            var chain = block.Key;
            if (chain.IsLocked) return LockedFail(chain);
            var slot = index ?? chain.Frames.Count;
            if (slot < 0 || slot > chain.Frames.Count) return OutOfRange(slot, chain.Frames.Count + 1, "frame");

            if (TsxEdit.CheckFrameSize(projectManager, chain, block.Select(s => s.Frame)) is { } otherSize) return otherSize;

            commands.PasteFrames(chain, block.Select(s => s.Frame).ToList(), slot);
            changed.AddRange(Enumerable.Range(slot, block.Count()).Select(i => $"{chain.Name}/{i}"));
        }
        return Ok([.. changed]);
    }

    /// <summary>Moves <paramref name="frame"/> so it ends up at zero-based <paramref name="index"/> of its chain.</summary>
    public static EditResult ReorderFrame(IAppCommands commands, AnimationChainSave chain, AnimationFrameSave frame, int index)
    {
        var current = chain.Frames.IndexOf(frame);
        if (current < 0) return Fail(EditErrorCode.NotFound, $"The frame is not in chain '{chain.Name}'.");
        if (chain.IsLocked) return LockedFail(chain);
        if (index < 0 || index >= chain.Frames.Count) return OutOfRange(index, chain.Frames.Count, "frame");

        if (index == current) return Ok();

        commands.MoveFrame(frame, chain, index - current);
        return Ok($"{chain.Name}/{index}");
    }

    /// <summary>Reverses a chain's frames. A chain of one frame or none is unchanged.</summary>
    public static EditResult InvertFrameOrder(IAppCommands commands, AnimationChainSave chain)
    {
        if (chain.IsLocked) return LockedFail(chain);
        if (chain.Frames.Count < 2) return Ok();

        commands.InvertFrameOrder(chain);
        return Ok(chain.Name);
    }

    /// <summary>
    /// Toggles a flip on every frame, whatever each frame's own flips are, and mirrors the offsets and shapes with it. A chain with
    /// no frames is unchanged.
    /// </summary>
    public static EditResult FlipChain(IAppCommands commands, AnimationChainSave chain, ChainFlip flip)
    {
        if (chain.IsLocked) return LockedFail(chain);
        if (chain.Frames.Count == 0) return Ok();

        if (flip.HasFlag(ChainFlip.Horizontal)) commands.FlipChainHorizontally(chain);
        if (flip.HasFlag(ChainFlip.Vertical)) commands.FlipChainVertically(chain);
        if (flip.HasFlag(ChainFlip.Diagonal)) commands.FlipChainDiagonally(chain);
        return Ok(chain.Name);
    }

    private static EditResult? CheckNewChainName(IProjectManager projectManager, string name)
    {
        if (name.Length == 0) return Fail(EditErrorCode.EmptyName, "Chain name cannot be empty.");
        if (name.Contains('/')) return Fail(EditErrorCode.InvalidAddress, $"Chain name '{name}' cannot contain '/'.");
        if (StorableText.Problem(name) is { } problem) return Fail(EditErrorCode.InvalidValue, problem);
        if (projectManager.AnimationChainListSave?.AnimationChains.Any(c => c.Name == name) == true)
            return Fail(EditErrorCode.DuplicateName, $"A chain named '{name}' already exists.");
        return null;
    }

    private static bool Contains(IProjectManager projectManager, AnimationChainSave chain) =>
        projectManager.AnimationChainListSave?.AnimationChains.Contains(chain) == true;

    private static EditResult OutOfRange(int index, int count, string what) =>
        Fail(EditErrorCode.IndexOutOfRange, $"The {what} index {index} is out of range: valid indexes are 0 to {count - 1}.");

    internal static EditResult LockedFail(AnimationChainSave chain) =>
        Fail(EditErrorCode.Locked, $"Chain '{chain.Name}' is locked; unlock it first (set-chain-locked).");

    private static EditResult Ok(params string[] changed) => new(changed, [], []);

    private static EditResult Fail(EditErrorCode code, string message) => new([], [message], [], [code]);
}
