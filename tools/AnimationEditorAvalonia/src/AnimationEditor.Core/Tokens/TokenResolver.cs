using System.Collections.Generic;
using System.Linq;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Core.Tokens;

/// <summary>
/// One stored token reference, resolved. <see cref="Reference"/> is null when the text does not parse. A broken one
/// (<see cref="Error"/> set) leaves the field at its last baked value.
/// </summary>
/// <param name="Location">Where the owner is, e.g. <c>Walk, frame 2, shape 'Eye'</c>.</param>
/// <param name="Text">The stored reference text.</param>
/// <param name="Value">The token's value as the field would store it (rounded for whole-number fields).</param>
public sealed record ResolvedTokenReference(object Owner, string Location, string Text, TokenReference? Reference, double? Value, TokenError? Error);

/// <summary>Resolves a document's token references against a <see cref="TokenLibrary"/>.</summary>
public static class TokenResolver
{
    /// <summary>Every reference of every frame and shape, in document order.</summary>
    public static IReadOnlyList<ResolvedTokenReference> ResolveAll(TokenDocument document, TokenLibrary library) =>
        TokenOwners.All(document.Save).SelectMany(o => ResolveOwner(document, library, o.Owner, o.Location)).ToList();

    /// <summary>The references of one frame or shape: what the Inspector shows as bound, with value or error.</summary>
    public static IReadOnlyList<ResolvedTokenReference> ResolveOwner(TokenDocument document, TokenLibrary library, object owner) =>
        ResolveOwner(document, library, owner, TokenOwners.Locate(document.Save, owner));

    private static IReadOnlyList<ResolvedTokenReference> ResolveOwner(TokenDocument document, TokenLibrary library, object owner, string location) =>
        (TokenBindings.ReferencesOf(owner) ?? []).Select(text => Resolve(document, library, owner, location, text)).ToList();

    private static ResolvedTokenReference Resolve(TokenDocument document, TokenLibrary library, object owner, string location, string text)
    {
        ResolvedTokenReference Broken(TokenReference? reference, TokenErrorKind kind, string message) =>
            new(owner, location, text, reference, null, new TokenError(kind, message));

        if (!TokenReference.TryParse(text, out var reference))
            return Broken(null, TokenErrorKind.MalformedReference, $"'{text}' is not 'Property = {{Alias:Token.Path}}'.");
        if (!TokenProperties.Has(owner, reference.Property))
            return Broken(reference, TokenErrorKind.UnknownProperty, $"'{reference.Property}' is not a field a token can set here.");
        if (document.Save.TokenFiles.FirstOrDefault(f => f.Alias == reference.Alias) is not { } tokenFile)
            return Broken(reference, TokenErrorKind.MissingAlias, $"No token file has the alias '{reference.Alias}'.");
        if (library.Get(document.FullPathOf(tokenFile), out var fileError) is not { } file)
            return new(owner, location, text, reference, null, fileError);

        var resolution = file.Resolve(reference.TokenPath);
        if (resolution.Error is { } error)
            return new(owner, location, text, reference, null, error);
        return new(owner, location, text, reference, TokenProperties.Coerce(owner, reference.Property, resolution.Number!.Value), null);
    }
}

/// <summary>A bound field whose baked value was rewritten to its token's.</summary>
public sealed record TokenRebakeChange(object Owner, string Location, string Property, TokenReference Reference, double? OldValue, double NewValue)
{
    /// <summary>Writes <see cref="NewValue"/>.</summary>
    public void Apply() => TokenProperties.Set(Owner, Property, NewValue);

    /// <summary>Writes <see cref="OldValue"/> back (for undo). An unset color channel is set to null again.</summary>
    public void Revert() => TokenProperties.Set(Owner, Property, OldValue);
}

/// <summary>What a re-bake changed and which references are broken (their fields keep the last baked value).</summary>
public sealed record TokenRebakeResult(IReadOnlyList<TokenRebakeChange> Changes, IReadOnlyList<ResolvedTokenReference> Errors);

/// <summary>Brings every bound field's baked value in line with its token.</summary>
public static class TokenRebaker
{
    /// <summary>The changes a re-bake would make, without making them.</summary>
    public static TokenRebakeResult Plan(TokenDocument document, TokenLibrary library)
    {
        var changes = new List<TokenRebakeChange>();
        var errors = new List<ResolvedTokenReference>();
        foreach (var resolved in TokenResolver.ResolveAll(document, library))
        {
            if (resolved.Error is not null) { errors.Add(resolved); continue; }
            var property = resolved.Reference!.Property;
            var current = TokenProperties.Get(resolved.Owner, property);
            if (current != resolved.Value)
                changes.Add(new TokenRebakeChange(resolved.Owner, resolved.Location, property, resolved.Reference, current, resolved.Value!.Value));
        }
        return new TokenRebakeResult(changes, errors);
    }

    /// <summary>Plans and applies a re-bake.</summary>
    public static TokenRebakeResult Rebake(TokenDocument document, TokenLibrary library)
    {
        var result = Plan(document, library);
        foreach (var change in result.Changes) change.Apply();
        return result;
    }
}
