using AmberIndex;

namespace AnimationEditor.Core.Tokens;

/// <summary>What is wrong with a token reference.</summary>
public enum TokenErrorKind
{
    /// <summary>The reference text is not <c>Property = {Alias:Path}</c>; a bare <c>{Alias:Path}</c> binds no field.</summary>
    MalformedReference,
    /// <summary>The reference names a property its frame or shape does not have.</summary>
    UnknownProperty,
    /// <summary>The reference names an alias the .achx's token file list does not have.</summary>
    MissingAlias,
    /// <summary>The token file does not exist.</summary>
    MissingFile,
    /// <summary>The token file can't be read, or is not DTCG JSON.</summary>
    UnreadableFile,
    /// <summary>No token at that path.</summary>
    MissingToken,
    /// <summary>The token is broken, such as an alias to a missing token or a circular alias; the message says why.</summary>
    TokenInError,
    /// <summary>The token resolves, but not to a <c>number</c>. v1 binds only numbers.</summary>
    NotANumber,
}

/// <summary>A problem with a token reference, with a message fit to show the user.</summary>
public sealed record TokenError(TokenErrorKind Kind, string Message)
{
    /// <summary>The editor's kind for an AmberIndex resolution failure.</summary>
    public static TokenErrorKind KindOf(TokenReferenceErrorKind kind) => kind switch
    {
        TokenReferenceErrorKind.UnknownAlias => TokenErrorKind.MissingAlias,
        TokenReferenceErrorKind.MissingFile => TokenErrorKind.MissingFile,
        TokenReferenceErrorKind.UnreadableFile => TokenErrorKind.UnreadableFile,
        TokenReferenceErrorKind.MissingToken => TokenErrorKind.MissingToken,
        TokenReferenceErrorKind.TokenInError => TokenErrorKind.TokenInError,
        TokenReferenceErrorKind.WrongType => TokenErrorKind.NotANumber,
        _ => TokenErrorKind.TokenInError,
    };
}
