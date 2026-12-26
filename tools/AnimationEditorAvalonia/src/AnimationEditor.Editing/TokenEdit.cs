using AnimationEditor.Core.Tokens;
using AnimationEditor.Core.Utilities;
using FlatRedBall2.AnimationEditorCommon;
using TokenReference = AmberIndex.TokenReference;

namespace AnimationEditor.Editing;

/// <summary>
/// The token ops. Binding and unbinding are the Inspector token button's own commands, so the document's token file list
/// follows its references: the first binding to a file adds it, and removing the last one drops it.
/// </summary>
internal static class TokenEdit
{
    /// <param name="address">The address of <paramref name="owner"/>, for messages.</param>
    /// <param name="token">A token path in <paramref name="file"/>, or <c>Alias:Token.Path</c> of a listed file when it is null.</param>
    /// <param name="file">The token file, absolute or relative to the animation file.</param>
    public static EditResult Bind(EditSession session, string address, object owner, string property, string token, string? file)
    {
        if (LockedFail(session, owner) is { } locked) return locked;
        if (!TokenProperties.Has(owner, property)) return UnknownProperty(address, owner, property);

        var document = new TokenDocument(session.Document, session.Path);
        string path, alias;
        // Braces are how describe prints a reference to a listed file.
        if (file is not null && token.StartsWith('{') && TokenReference.TryParse(token, out var full))
            return Fail(EditErrorCode.InvalidValue, $"{token} already names its file by alias: leave out file, or write token={full.Path}.");
        if (file is not null)
        {
            path = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(session.Path) ?? string.Empty, file));
            if (!TokenFileFinder.IsTokenFile(path)) return Fail(EditErrorCode.UnsupportedFile, $"A token file's name ends in {TokenFileFinder.Extension}: {file}");
            alias = TokenBindings.AliasFor(document, path);
        }
        else
        {
            if (!TokenReference.TryParse(token.StartsWith('{') ? token : $"{{{token}}}", out var listedToken))
                return Fail(EditErrorCode.InvalidValue, $"'{token}' does not say which file it is in: write token=Alias:Token.Path for a file the animation already lists, or give file=<name>{TokenFileFinder.Extension}.");
            alias = listedToken.Alias;
            token = listedToken.Path;
            if (session.Document.TokenFiles.FirstOrDefault(f => f.Alias == alias) is not { } listed) return UnknownAlias(session.Document, alias);
            path = document.FullPathOf(listed);
        }

        TokenReference reference;
        try { reference = new TokenReference(property, alias, token); }
        catch (ArgumentException)
        {
            return Fail(EditErrorCode.InvalidValue, $"'{alias}:{token}' is not a token reference: write token=Token.Path, such as Eye.Spread, with no braces or outer spaces.");
        }

        // A file the document does not list yet is not in the session's library.
        var library = session.Commands.Tokens.Get(path) is null ? TokenLibrary.Load([path]) : session.Commands.Tokens;
        if (library.ResolveNumber(path, reference, out var error) is not { } value)
            return error!.Kind switch
            {
                TokenErrorKind.MissingFile => Fail(EditErrorCode.NotFound, $"Token file not found: {path}"),
                TokenErrorKind.MissingToken => Fail(EditErrorCode.NotFound, $"{Path.GetFileName(path)} has no token '{token}'."
                    + NameHints.For(token, library.Get(path)!.Tokens.GetTokens("number").Select(t => t.Path), "number tokens")),
                TokenErrorKind.UnreadableFile => Fail(EditErrorCode.UnsupportedFile, error.Message),
                _ => Fail(EditErrorCode.InvalidValue, error.Message),
            };

        var properties = SamePoint(owner, property);
        if (properties.All(p => TokenBindings.Find(owner, p) is { } current && current.Path == token
            && current.Alias == alias && TokenProperties.Get(owner, p) == TokenProperties.Coerce(owner, p, value)))
            return new EditResult([], [], []);

        foreach (var bound in properties) session.Commands.BindToken([owner], bound, path, token);
        // Now listed, the file loads, and the refresh writes the token's value into the field.
        if (session.Commands.Tokens.Get(path) is null) session.Commands.RefreshTokens();
        return new EditResult([address], [], []);
    }

    /// <summary>Unbinds <paramref name="property"/>, or every bound field when it is null. The numbers stay.</summary>
    public static EditResult Unbind(EditSession session, string address, object owner, string? property)
    {
        if (LockedFail(session, owner) is { } locked) return locked;
        if (property is not null && !TokenProperties.Has(owner, property) && TokenBindings.Find(owner, property) is null)
            return UnknownProperty(address, owner, property);

        var properties = property is not null
            ? SamePoint(owner, property).Where(p => TokenBindings.Find(owner, p) is not null).ToList()
            : BoundProperties(owner, _ => true);
        foreach (var bound in properties) session.Commands.UnbindToken([owner], bound);
        return new EditResult(properties.Count > 0 ? [address] : [], [], []);
    }

    /// <summary>Unbinds every field bound to the token file listed as <paramref name="alias"/>, which drops it from the list.</summary>
    public static EditResult RemoveFile(EditSession session, string alias)
    {
        var doc = session.Document;
        if (doc.TokenFiles.All(f => f.Alias != alias)) return UnknownAlias(doc, alias);

        var bound = TokenOwners.All(doc).Select(o => (o.Owner, Properties: BoundProperties(o.Owner, r => r.Alias == alias))).Where(o => o.Properties.Count > 0).ToList();
        if (bound.Select(o => LockedFail(session, o.Owner)).FirstOrDefault(f => f is not null) is { } locked) return locked;
        foreach (var (owner, properties) in bound)
            foreach (var property in properties) session.Commands.UnbindToken([owner], property);
        // A file nothing was bound to: no unbind has dropped it.
        doc.TokenFiles.RemoveAll(f => f.Alias == alias);
        return new EditResult([$"token file {alias}", .. bound.SelectMany(o => o.Properties, (o, p) => $"{EditOps.AddressOf(doc, o.Owner)} {p}")], [], []);
    }

    /// <summary>
    /// <paramref name="property"/>, and for the first point of a closed outline or its repeat at the end, that field of both: a
    /// binding on one alone would open the outline.
    /// </summary>
    private static List<string> SamePoint(object owner, string property)
    {
        if (owner is not PolygonSave polygon || !TokenProperties.TryPoint(property, out int index, out bool isX)
            || !PolygonVertices.IsClosed(polygon) || (index != 0 && index != polygon.Points.Count - 1)) return [property];
        var axis = isX ? "X" : "Y";
        return [$"Points[0].{axis}", $"Points[{polygon.Points.Count - 1}].{axis}"];
    }

    private static List<string> BoundProperties(object owner, Func<TokenReference, bool> matches) =>
        TokenBindings.ReferencesOf(owner)!.Select(text => TokenBindings.TryParse(text, out var r) && matches(r) ? r.Property! : null)
            .OfType<string>().Distinct().ToList();

    private static EditResult? LockedFail(EditSession session, object owner)
    {
        var frame = owner as AnimationFrameSave ?? session.ObjectFinder.GetAnimationFrameContaining((ShapeSave)owner)!;
        var chain = session.Document.AnimationChains.First(c => c.Frames.Contains(frame));
        return chain.IsLocked ? StructureEdit.LockedFail(chain) : null;
    }

    private static EditResult UnknownProperty(string address, object owner, string property) =>
        Fail(EditErrorCode.InvalidValue, $"'{property}' is not a field of {address} that a token can set. Use one of: {string.Join(", ", TokenProperties.Of(owner))}.");

    private static EditResult UnknownAlias(AnimationChainListSave doc, string alias) =>
        Fail(EditErrorCode.NotFound, $"No token file has the alias '{alias}'.{NameHints.For(alias, doc.TokenFiles.Select(f => f.Alias), "token files")}");

    private static EditResult Fail(EditErrorCode code, string message) => new([], [message], [], [code]);
}
