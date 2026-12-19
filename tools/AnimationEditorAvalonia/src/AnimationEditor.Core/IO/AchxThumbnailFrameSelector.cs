using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.Core.IO;

/// <summary>
/// Picks the chain a project-tree thumbnail (issue #839) is rendered from: the first chain that actually has frames (its
/// first frame is drawn). A chain can be empty (just created, or all frames deleted), so this does not simply take
/// <c>AnimationChains[0]</c>.
/// </summary>
public static class AchxThumbnailFrameSelector
{
    public static AnimationChainSave? SelectFirstChain(AnimationChainListSave acls)
    {
        foreach (var chain in acls.AnimationChains)
            if (chain.Frames.Count > 0)
                return chain;
        return null;
    }
}
