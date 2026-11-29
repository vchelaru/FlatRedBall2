using System.Linq;
using AnimationEditor.Core.Tokens;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditor.Core.Tests.Tokens;

public class TokenFieldStateTests
{
    private const string BossPath = @"C:\proj\Boss.tokens.json";

    private static (TokenDocument Doc, AnimationFrameSave Frame, TokenLibrary Library) Document()
    {
        var frame = new AnimationFrameSave();
        var chain = new AnimationChainSave { Name = "Walk" };
        chain.Frames.Add(frame);
        var save = new AnimationChainListSave();
        save.AnimationChains.Add(chain);
        var library = TokenLibrary.FromFiles([DesignTokenFile.Parse("""{ "Eye": { "Spread": { "$type": "number", "$value": 24 } } }""", BossPath)]);
        return (new TokenDocument(save, @"C:\proj\a.achx"), frame, library);
    }

    [Fact]
    public void For_BoundToAToken_IsLockedWithSetByCaption()
    {
        var (doc, frame, library) = Document();
        TokenBindings.Bind(doc, frame, "RelativeX", BossPath, "Eye.Spread");

        var state = TokenFieldState.For(doc, library, [frame], "RelativeX");

        state.Status.ShouldBe(TokenFieldStatus.Bound);
        state.Caption.ShouldBe("Set by {Boss:Eye.Spread}");
        TokenFieldState.For(doc, library, [frame], "RelativeY").IsLocked.ShouldBeFalse();
    }

    [Fact]
    public void For_MissingToken_IsBrokenWithMissingCaption()
    {
        var (doc, frame, library) = Document();
        TokenBindings.Bind(doc, frame, "RelativeX", BossPath, "Eye.Gone");

        var state = TokenFieldState.For(doc, library, [frame], "RelativeX");

        state.Status.ShouldBe(TokenFieldStatus.Broken);
        state.Caption.ShouldBe("Missing {Boss:Eye.Gone}");
    }

    [Fact]
    public void For_OnlySomeOwnersBound_IsLockedAndMixed()
    {
        var (doc, frame, library) = Document();
        var other = new AnimationFrameSave();
        doc.Save.AnimationChains[0].Frames.Add(other);
        TokenBindings.Bind(doc, frame, "RelativeX", BossPath, "Eye.Spread");

        var state = TokenFieldState.For(doc, library, [frame, other], "RelativeX");

        state.IsLocked.ShouldBeTrue();
        state.Caption.ShouldBe("Set by (mixed)");
    }

    [Fact]
    public void RectResize_ScaleXBound_LocksTheHorizontalAxisOnly()
    {
        var rect = new AARectSave { TokenReferences = { "ScaleX = {Boss:Eye.Spread}" } };

        TokenLocks.RectResize(rect).ShouldBe((true, false));
    }
}
