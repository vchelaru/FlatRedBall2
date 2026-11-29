namespace FlatRedBall2.AnimationEditorCommon;

/// <summary>
/// A design-token file (<c>*.tokens.json</c>, DTCG format) that the references of an <see cref="AnimationChainListSave"/>
/// name through <see cref="Alias"/>: <c>{Alias:Group.Token}</c>. Written in .achx as
/// <c>&lt;TokenFile Alias="Boss"&gt;../Boss.tokens.json&lt;/TokenFile&gt;</c>.
/// </summary>
public class TokenFileSave
{
    /// <summary>The name references use for this file. Unique within the list.</summary>
    public string Alias = string.Empty;

    /// <summary>Path of the token file, relative to the .achx/.achj.</summary>
    public string Path = string.Empty;
}
