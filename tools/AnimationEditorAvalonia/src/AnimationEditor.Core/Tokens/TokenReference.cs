using System.Diagnostics.CodeAnalysis;

namespace AnimationEditor.Core.Tokens;

/// <summary>
/// One entry of a frame's or shape's <c>TokenReferences</c>: <c>Property = {Alias:Token.Path}</c>, Gum-style. The braces
/// leave room for expressions later without a format change.
/// </summary>
public sealed record TokenReference(string Property, string Alias, string TokenPath)
{
    /// <summary>Reads <c>Property = {Alias:Token.Path}</c>; whitespace around the parts is allowed.</summary>
    public static bool TryParse(string? text, [NotNullWhen(true)] out TokenReference? reference)
    {
        reference = null;
        if (text is null) return false;
        int equals = text.IndexOf('=');
        if (equals < 0) return false;
        var property = text[..equals].Trim();
        var value = text[(equals + 1)..].Trim();
        if (property.Length == 0 || value.Length < 4 || value[0] != '{' || value[^1] != '}') return false;
        var inner = value[1..^1];
        int colon = inner.IndexOf(':');
        if (colon <= 0 || colon == inner.Length - 1) return false;
        var alias = inner[..colon].Trim();
        var path = inner[(colon + 1)..].Trim();
        if (alias.Length == 0 || path.Length == 0 || path.Contains('{') || path.Contains('}')) return false;
        reference = new TokenReference(property, alias, path);
        return true;
    }

    /// <summary>The stored form, <c>Property = {Alias:Token.Path}</c>.</summary>
    public override string ToString() => $"{Property} = {{{Alias}:{TokenPath}}}";

    /// <summary>The part the Inspector caption shows, <c>{Alias:Token.Path}</c>.</summary>
    public string TokenText => $"{{{Alias}:{TokenPath}}}";
}
