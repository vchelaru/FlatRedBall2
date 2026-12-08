using System.IO;
using System.Linq;
using AnimationEditor.Core.Tokens;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditor.Core.Tests.Tokens;

public class TokenBindingTests
{
    private const string AchxPath = @"C:\proj\Anim\a.achx";

    private static (TokenDocument Doc, AnimationFrameSave Frame, CircleSave Circle) Document()
    {
        var circle = new CircleSave { Name = "Eye" };
        var frame = new AnimationFrameSave { ShapesSave = new ShapesSave() };
        frame.ShapesSave.Add(circle);
        var chain = new AnimationChainSave { Name = "Walk" };
        chain.Frames.Add(frame);
        var save = new AnimationChainListSave();
        save.AnimationChains.Add(chain);
        return (new TokenDocument(save, AchxPath), frame, circle);
    }

    [Fact]
    public void TryParse_GumStyleText_ReadsPropertyAliasAndPath()
    {
        TokenBindings.TryParse("RelativeX = {Boss:Shubby.Eye.SpreadRight}", out var reference).ShouldBeTrue();

        reference.Property.ShouldBe("RelativeX");
        reference.Alias.ShouldBe("Boss");
        reference.Path.ShouldBe("Shubby.Eye.SpreadRight");
        reference.ToString().ShouldBe("RelativeX = {Boss:Shubby.Eye.SpreadRight}");
    }

    [Fact]
    public void TryParse_BareReference_IsRefusedAndBindsNothing()
    {
        var (_, frame, _) = Document();
        frame.TokenReferences.Add("{Boss:Eye.Spread}");

        TokenBindings.TryParse("{Boss:Eye.Spread}", out _).ShouldBeFalse();
        TokenLocks.IsBound(frame, "RelativeX").ShouldBeFalse();
    }

    [Fact]
    public void Bind_NewFile_AddsRelativeFileWithFileNameAliasAndReference()
    {
        var (doc, frame, _) = Document();

        var alias = TokenBindings.Bind(doc, frame, "RelativeX", @"C:\proj\Boss.tokens.json", "Eye.SpreadRight");

        alias.ShouldBe("Boss");
        doc.Save.TokenFiles.Single().Path.ShouldBe("../Boss.tokens.json");
        frame.TokenReferences.ShouldBe(["RelativeX = {Boss:Eye.SpreadRight}"]);
    }

    [Fact]
    public void Bind_SameFileTwice_ReusesItsAlias()
    {
        var (doc, frame, circle) = Document();
        TokenBindings.Bind(doc, frame, "RelativeX", @"C:\proj\Boss.tokens.json", "Eye.SpreadRight");

        TokenBindings.Bind(doc, circle, "Radius", @"C:\proj\Boss.tokens.json", "Eye.Size");

        doc.Save.TokenFiles.Count.ShouldBe(1);
        circle.TokenReferences.ShouldBe(["Radius = {Boss:Eye.Size}"]);
    }

    [Fact]
    public void Bind_OtherFileWithSameName_GetsNumberedAlias()
    {
        var (doc, frame, circle) = Document();
        TokenBindings.Bind(doc, frame, "RelativeX", @"C:\proj\Boss.tokens.json", "Eye.SpreadRight");

        var alias = TokenBindings.Bind(doc, circle, "Radius", @"C:\proj\Other\Boss.tokens.json", "Eye.Size");

        alias.ShouldBe("Boss2");
        doc.Save.TokenFiles.Select(f => f.Alias).ShouldBe(["Boss", "Boss2"]);
    }

    [Fact]
    public void Bind_PropertyAlreadyBound_ReplacesTheReference()
    {
        var (doc, frame, _) = Document();
        TokenBindings.Bind(doc, frame, "RelativeX", @"C:\proj\Boss.tokens.json", "Eye.SpreadRight");

        TokenBindings.Bind(doc, frame, "RelativeX", @"C:\proj\Boss.tokens.json", "Eye.SpreadLeft");

        frame.TokenReferences.ShouldBe(["RelativeX = {Boss:Eye.SpreadLeft}"]);
    }

    [Fact]
    public void Unbind_LastReferenceToAlias_RemovesTheFileAndKeepsTheBakedValue()
    {
        var (doc, frame, circle) = Document();
        frame.RelativeX = 24;
        TokenBindings.Bind(doc, frame, "RelativeX", @"C:\proj\Boss.tokens.json", "Eye.SpreadRight");
        TokenBindings.Bind(doc, circle, "Radius", @"C:\proj\Fx.tokens.json", "Glow");

        TokenBindings.Unbind(doc.Save, frame, "RelativeX").ShouldBeTrue();

        frame.TokenReferences.ShouldBeEmpty();
        frame.RelativeX.ShouldBe(24);
        doc.Save.TokenFiles.Select(f => f.Alias).ShouldBe(["Fx"]);
    }

    [Fact]
    public void Bind_UnknownProperty_Throws()
    {
        var (doc, _, circle) = Document();

        Should.Throw<System.ArgumentException>(() =>
            TokenBindings.Bind(doc, circle, "ScaleX", @"C:\proj\Boss.tokens.json", "Eye.Size"));
    }

    [Fact]
    public void Usage_SeveralReferences_MostUsedFirst()
    {
        var (doc, frame, circle) = Document();
        TokenBindings.Bind(doc, frame, "RelativeX", @"C:\proj\Boss.tokens.json", "Eye.Size");
        TokenBindings.Bind(doc, frame, "RelativeY", @"C:\proj\Boss.tokens.json", "Eye.Lift");
        TokenBindings.Bind(doc, circle, "Radius", @"C:\proj\Boss.tokens.json", "Eye.Size");

        var usage = TokenBindings.Usage(doc.Save);

        usage.Select(u => (u.Alias, u.TokenPath, u.Count)).ShouldBe([("Boss", "Eye.Size", 2), ("Boss", "Eye.Lift", 1)]);
    }
}
