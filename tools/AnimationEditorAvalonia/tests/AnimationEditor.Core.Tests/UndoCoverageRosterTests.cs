using AnimationEditor.Core.CommandsAndState;
using AnimationEditor.Core.Keyframes;
using AnimationEditor.Core.IO;
using AnimationEditor.Core.Tokens;
using AnimationEditor.Core.Utilities;
using FlatRedBall2.Animation;
using FlatRedBall2.AnimationEditorCommon;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Xunit;

namespace AnimationEditor.Core.Tests;

/// <summary>
/// Guardrail tests for undo coverage across <see cref="IAppCommands"/>.
///
/// <para><see cref="CompleteRoster_EveryIAppCommandsMethodIsCategorized"/> uses reflection so a
/// NEW method added to <see cref="IAppCommands"/> fails the build until it is consciously
/// categorized in <see cref="Roster"/>. That is the mechanism that catches "a feature shipped
/// without an undo decision" — the failure forces the author to classify the method.</para>
///
/// <para><see cref="UndoableCommand_RoundTrips"/> then verifies, for every method categorized
/// <see cref="Category.MutatingUndoable"/>, that invoking it records an entry and that Undo/Redo
/// restore the project state exactly (compared via .achx serialization).</para>
/// </summary>
[Collection("SequentialSingletons")]
public class UndoCoverageRosterTests
{
    private enum Category
    {
        /// <summary>Mutates the project and must push an undo entry.</summary>
        MutatingUndoable,
        /// <summary>Mutates the project but is deliberately not undoable (e.g. clears the stack).</summary>
        MutatingNotUndoable,
        /// <summary>Does not mutate project state (refresh/notify only).</summary>
        NonMutating,
    }

    // Every method on IAppCommands must appear here. See the class summary for why.
    private static readonly Dictionary<string, Category> Roster = new()
    {
        // Mutating, deliberately NOT undoable -------------------------------------
        [nameof(IAppCommands.OpenAchxWorkflowAsync)]              = Category.MutatingNotUndoable, // loads a file; clears the undo stack
        [nameof(IAppCommands.OpenTsxWorkflowAsync)]               = Category.MutatingNotUndoable, // loads a file; clears the undo stack
        [nameof(IAppCommands.OpenProjectWorkflowAsync)]           = Category.MutatingNotUndoable, // dispatches to one of the above
        [nameof(IAppCommands.LoadAnimationChain)]                 = Category.MutatingNotUndoable, // loads a file; clears the undo stack
        [nameof(IAppCommands.CaptureTabEditorState)]              = Category.NonMutating,
        [nameof(IAppCommands.RestoreTabSelection)]                = Category.NonMutating,
        [nameof(IAppCommands.TryActivateTabFromCache)]            = Category.MutatingNotUndoable, // swaps project model; undo restored by app layer
        [nameof(IAppCommands.ActivateTabContentAsync)]            = Category.MutatingNotUndoable, // tab switch load or cache restore
        [nameof(IAppCommands.ReloadAchxFromDisk)]                 = Category.MutatingNotUndoable, // hot-reload; clears the undo stack on success
        [nameof(IAppCommands.NewFile)]                            = Category.MutatingNotUndoable, // resets the project; clears the undo stack
        [nameof(IAppCommands.CloseProject)]                       = Category.MutatingNotUndoable, // resets the project; clears the undo stack
        [nameof(IAppCommands.SaveCurrentAnimationChainList)]      = Category.MutatingNotUndoable, // writes a file; no model change
        [nameof(IAppCommands.SaveDocument)]                       = Category.MutatingNotUndoable, // writes another document's file; no model change
        [nameof(IAppCommands.SaveRefusal)]                        = Category.NonMutating, // asks whether a save would be refused
        [nameof(IAppCommands.CutFromBackgroundTab)]               = Category.MutatingNotUndoable, // another tab's document; the entry goes into that tab's own history (CutIntoAnotherTabUndoScenarioTests)
        [nameof(IAppCommands.LastSaveStored)]                     = Category.NonMutating,
        [nameof(IAppCommands.SaveCurrentAnimationChainListAsync)] = Category.MutatingNotUndoable, // writes a file; no model change
        [nameof(IAppCommands.ExportAsync)]                        = Category.MutatingNotUndoable, // writes an export file (PixiJS json, Godot tres); no model change
        [nameof(IAppCommands.HandleApplicationClosing)]           = Category.MutatingNotUndoable, // deletes a recovery file; no model change

        // Non-mutating -----------------------------------------------------------
        [nameof(IAppCommands.RefreshTreeNode)]              = Category.NonMutating,
        [nameof(IAppCommands.GetTextureSize)]               = Category.NonMutating,
        [nameof(IAppCommands.RefreshAnimationFrameDisplay)] = Category.NonMutating,
        [nameof(IAppCommands.RefreshWireframe)]             = Category.NonMutating,
        [nameof(IAppCommands.RefreshTreeView)]              = Category.NonMutating,

        // Mutating + undoable ----------------------------------------------------
        [nameof(IAppCommands.DeleteAnimationChains)]        = Category.MutatingUndoable,
        [nameof(IAppCommands.AddAxisAlignedRectangle)]      = Category.MutatingUndoable,
        [nameof(IAppCommands.AddCircle)]                    = Category.MutatingUndoable,
        [nameof(IAppCommands.AddPolygon)]                   = Category.MutatingUndoable,
        [nameof(IAppCommands.AddShape)]                    = Category.MutatingUndoable,
        [nameof(IAppCommands.SetPolygonGeometry)]          = Category.MutatingUndoable,
        [nameof(IAppCommands.SetPolygonProps)]              = Category.MutatingUndoable,
        [nameof(IAppCommands.MovePolygonVertex)]            = Category.MutatingUndoable,
        [nameof(IAppCommands.InsertPolygonVertex)]          = Category.MutatingUndoable,
        [nameof(IAppCommands.DeletePolygonVertex)]          = Category.MutatingUndoable,
        [nameof(IAppCommands.CommitPolygonPoints)]          = Category.MutatingUndoable,
        [nameof(IAppCommands.FlipPolygonHorizontally)]      = Category.MutatingUndoable,
        [nameof(IAppCommands.FlipPolygonVertically)]        = Category.MutatingUndoable,
        [nameof(IAppCommands.MatchRectangleToFrame)]        = Category.MutatingUndoable,
        [nameof(IAppCommands.MatchCircleToFrame)]           = Category.MutatingUndoable,
        [nameof(IAppCommands.MatchRectanglesToFrames)]      = Category.MutatingUndoable,
        [nameof(IAppCommands.DeleteCircle)]                 = Category.MutatingUndoable,
        [nameof(IAppCommands.DeleteAxisAlignedRectangle)]   = Category.MutatingUndoable,
        [nameof(IAppCommands.DeleteShapes)]                 = Category.MutatingUndoable,
        [nameof(IAppCommands.DeleteFrames)]                 = Category.MutatingUndoable,
        [nameof(IAppCommands.DeleteSelection)]              = Category.MutatingUndoable,
        [nameof(IAppCommands.AddAnimationChain)]            = Category.MutatingUndoable,
        [nameof(IAppCommands.AddAnimationChainWithName)]    = Category.MutatingUndoable,
        [nameof(IAppCommands.AddNewAnimationChain)]         = Category.MutatingUndoable,
        [nameof(IAppCommands.RenameChain)]                  = Category.MutatingUndoable,
        [nameof(IAppCommands.AddFrame)]                     = Category.MutatingUndoable,
        [nameof(IAppCommands.MoveChain)]                    = Category.MutatingUndoable,
        [nameof(IAppCommands.MoveChainToIndex)]             = Category.MutatingUndoable,
        [nameof(IAppCommands.MoveChainsToIndex)]            = Category.MutatingUndoable,
        [nameof(IAppCommands.MoveChainToTop)]               = Category.MutatingUndoable,
        [nameof(IAppCommands.MoveChainToBottom)]            = Category.MutatingUndoable,
        [nameof(IAppCommands.MoveFrame)]                    = Category.MutatingUndoable,
        [nameof(IAppCommands.MoveFrameToTop)]               = Category.MutatingUndoable,
        [nameof(IAppCommands.MoveFrameToBottom)]            = Category.MutatingUndoable,
        [nameof(IAppCommands.MoveFrames)]                   = Category.MutatingUndoable,
        [nameof(IAppCommands.MoveFramesRelative)]           = Category.MutatingUndoable,
        [nameof(IAppCommands.MoveChainsRelative)]           = Category.MutatingUndoable,
        [nameof(IAppCommands.MoveShape)]                    = Category.MutatingUndoable,
        [nameof(IAppCommands.MoveShapeToTop)]               = Category.MutatingUndoable,
        [nameof(IAppCommands.MoveShapeToBottom)]            = Category.MutatingUndoable,
        [nameof(IAppCommands.MoveShapeToIndex)]             = Category.MutatingUndoable,
        [nameof(IAppCommands.HandleReorder)]                = Category.MutatingUndoable,
        [nameof(IAppCommands.SetFrameFlip)]                 = Category.MutatingUndoable,
        [nameof(IAppCommands.FlipChainHorizontally)]        = Category.MutatingUndoable,
        [nameof(IAppCommands.FlipChainVertically)]          = Category.MutatingUndoable,
        [nameof(IAppCommands.FlipChainDiagonally)]          = Category.MutatingUndoable,
        [nameof(IAppCommands.InvertFrameOrder)]             = Category.MutatingUndoable,
        [nameof(IAppCommands.SetAllFrameLengths)]           = Category.MutatingUndoable,
        [nameof(IAppCommands.DuplicateChain)]               = Category.MutatingUndoable,
        [nameof(IAppCommands.DuplicateChains)]              = Category.MutatingUndoable,
        [nameof(IAppCommands.DuplicateFrame)]               = Category.MutatingUndoable,
        [nameof(IAppCommands.DuplicateShape)]               = Category.MutatingUndoable,
        [nameof(IAppCommands.SortAnimationsAlphabetically)] = Category.MutatingUndoable,
        [nameof(IAppCommands.AdjustOffsetsJustifyBottom)]   = Category.MutatingUndoable,
        [nameof(IAppCommands.AdjustOffsetsAdjustAll)]       = Category.MutatingUndoable,
        [nameof(IAppCommands.ScaleFrameTimesProportional)]  = Category.MutatingUndoable,
        [nameof(IAppCommands.ScaleFrameTimesSetAllSame)]    = Category.MutatingUndoable,
        [nameof(IAppCommands.AddMultipleFrames)]            = Category.MutatingUndoable,
        [nameof(IAppCommands.AddFrameFromPixelBounds)]      = Category.MutatingUndoable,
        [nameof(IAppCommands.SetFrameTextureName)]          = Category.MutatingUndoable,
        [nameof(IAppCommands.SetAllFramesTextureName)]      = Category.MutatingUndoable,
        [nameof(IAppCommands.SetFrameLength)]               = Category.MutatingUndoable,
        [nameof(IAppCommands.SetFrameRelative)]             = Category.MutatingUndoable,
        [nameof(IAppCommands.SetFrameAlpha)]                = Category.MutatingUndoable,
        [nameof(IAppCommands.SetFrameScale)]                = Category.MutatingUndoable,
        [nameof(IAppCommands.SetFrameColor)]                = Category.MutatingUndoable,
        [nameof(IAppCommands.SetFrameColorOperation)]       = Category.MutatingUndoable,
        [nameof(IAppCommands.SetFrameColorValues)]          = Category.MutatingUndoable,
        [nameof(IAppCommands.ClearFrameColorValues)]       = Category.MutatingUndoable,
        [nameof(IAppCommands.SetTimeMeasurementUnit)]       = Category.MutatingUndoable,
        [nameof(IAppCommands.SetFrameKeyframe)]             = Category.MutatingUndoable,
        [nameof(IAppCommands.SetFrameKeyframeCurve)]        = Category.MutatingUndoable,
        [nameof(IAppCommands.SetShapeKeyframe)]             = Category.MutatingUndoable,
        [nameof(IAppCommands.SetShapeKeyframeCurve)]        = Category.MutatingUndoable,
        [nameof(IAppCommands.SetFramePixelRegion)]          = Category.MutatingUndoable,
        [nameof(IAppCommands.SetRectProps)]                 = Category.MutatingUndoable,
        [nameof(IAppCommands.SetCircleProps)]               = Category.MutatingUndoable,
        [nameof(IAppCommands.SetRectPropsBulk)]             = Category.MutatingUndoable,
        [nameof(IAppCommands.SetCirclePropsBulk)]           = Category.MutatingUndoable,
        [nameof(IAppCommands.SetPolygonPropsBulk)]          = Category.MutatingUndoable,
        [nameof(IAppCommands.SetShapePropsBulk)]            = Category.MutatingUndoable,
        [nameof(IAppCommands.SealPendingEdits)]             = Category.NonMutating, // resets undo-coalescing state only
        [nameof(IAppCommands.DiscardPendingEdits)]          = Category.MutatingNotUndoable, // reverts via Undo(); not itself a new undo entry
        [nameof(IAppCommands.HasSameFrameNameCollision)]    = Category.NonMutating,
        [nameof(IAppCommands.PasteChains)]                  = Category.MutatingUndoable,
        [nameof(IAppCommands.PasteFrames)]                  = Category.MutatingUndoable,
        [nameof(IAppCommands.PasteShapes)]                  = Category.MutatingUndoable,
        [nameof(IAppCommands.PasteChainsCut)]               = Category.MutatingUndoable,
        [nameof(IAppCommands.PasteFramesCut)]               = Category.MutatingUndoable,
        [nameof(IAppCommands.PasteShapesCut)]               = Category.MutatingUndoable,
        [nameof(IAppCommands.DuplicateSelection)]           = Category.MutatingUndoable,
        [nameof(IAppCommands.SetChainLocked)]               = Category.MutatingUndoable,
        [nameof(IAppCommands.SetChainsLocked)]              = Category.MutatingUndoable,
        [nameof(IAppCommands.SetChainLoop)]                 = Category.MutatingUndoable,
        [nameof(IAppCommands.SetChainsLoop)]                = Category.MutatingUndoable,
        [nameof(IAppCommands.SetChainsPingPong)]            = Category.MutatingUndoable,
        [nameof(IAppCommands.SetChainsReverse)]             = Category.MutatingUndoable,
        [nameof(IAppCommands.AddFrameEvent)]                = Category.MutatingUndoable,
        [nameof(IAppCommands.SetFrameEvent)]                = Category.MutatingUndoable,
        [nameof(IAppCommands.RemoveFrameEvent)]             = Category.MutatingUndoable,
        // Undoable (see AppCommandsSetChainTsxOwnerTileIdTests), but excluded from
        // UndoableInvocations() -- see RoundTripVerifiedElsewhere's doc comment.
        [nameof(IAppCommands.SetChainTsxOwnerTileId)]       = Category.MutatingUndoable,

        // Hot reload — mutates the project but deliberately not undoable (reloads from disk)
        [nameof(IAppCommands.WireHotReloadWatcher)]    = Category.NonMutating,
        [nameof(IAppCommands.ReloadAchxFromDisk)]      = Category.MutatingNotUndoable,
        [nameof(IAppCommands.ReloadPngFromDisk)]       = Category.NonMutating,
        [nameof(IAppCommands.SyncHotReloadWatcher)]    = Category.NonMutating,

        // Design tokens (#2255)
        [nameof(IAppCommands.RefreshTokens)]           = Category.MutatingUndoable, // a re-bake is one undo entry
        [nameof(IAppCommands.BindToken)]               = Category.MutatingUndoable,
        [nameof(IAppCommands.UnbindToken)]             = Category.MutatingUndoable,
    };

    // ── Reflection guardrails ─────────────────────────────────────────────────

    [Fact]
    public void CompleteRoster_EveryIAppCommandsMethodIsCategorized()
    {
        var missing = IAppCommandsMethodNames()
            .Where(name => !Roster.ContainsKey(name))
            .ToList();

        Assert.True(missing.Count == 0,
            "IAppCommands methods not categorized in the undo-coverage Roster — add each to " +
            "Roster with a deliberate Category: " + string.Join(", ", missing));
    }

    [Fact]
    public void CompleteRoster_HasNoStaleEntries()
    {
        var existing = IAppCommandsMethodNames().ToHashSet();
        var stale = Roster.Keys.Where(name => !existing.Contains(name)).ToList();

        Assert.True(stale.Count == 0,
            "Roster entries that no longer exist on IAppCommands: " + string.Join(", ", stale));
    }

    /// <summary>
    /// <see cref="UndoableCommand_RoundTrips"/> proves undo correctness by diffing <c>ctx.Acls</c>
    /// (the achx model) before/after/undo/redo -- meaningless for a command whose entire mutation
    /// lives in <see cref="ProjectManager"/>'s native-tsx tracking state (<see
    /// cref="ProjectManager.TrySetTsxOwnerTileId"/>'s dictionaries), which is deliberately invisible
    /// to achx serialization (issue #1182 -- that state must never leak into the shared achx/achj
    /// format). Swapping in a tsx-loaded project mid-invocation would also invalidate the harness's
    /// "one project, mutated in place" assumption that <c>before</c>/<c>afterCommand</c> diffing
    /// relies on. Each name here must have its own dedicated round-trip test elsewhere (named in the
    /// Roster comment next to it) proving Do/Undo/Redo actually round-trip real state -- this is not
    /// a way to skip verification, only to point it at the right model.
    /// </summary>
    private static readonly HashSet<string> RoundTripVerifiedElsewhere = new()
    {
        nameof(IAppCommands.SetChainTsxOwnerTileId), // AppCommandsSetChainTsxOwnerTileIdTests
        nameof(IAppCommands.RefreshTokens), // AppCommandsTokenTests: needs a token file on disk
        nameof(IAppCommands.BindToken), // AppCommandsTokenTests
        nameof(IAppCommands.UnbindToken), // AppCommandsTokenTests: needs a bound field first
    };

    [Fact]
    public void EveryUndoableMethod_HasARoundTripInvocation()
    {
        var invoked = UndoableInvocations().Select(row => (string)row[0]).ToHashSet();
        var missing = Roster
            .Where(kv => kv.Value == Category.MutatingUndoable)
            .Select(kv => kv.Key)
            .Where(name => !invoked.Contains(name) && !RoundTripVerifiedElsewhere.Contains(name))
            .ToList();

        Assert.True(missing.Count == 0,
            "MutatingUndoable methods with no round-trip invocation in UndoableInvocations(): " +
            string.Join(", ", missing));
    }

    // ── Round-trip correctness for every undoable command ─────────────────────

    [Theory]
    [MemberData(nameof(UndoableInvocations))]
    public async Task UndoableCommand_RoundTrips(string methodName, object invokeObj)
    {
        var invoke = (Func<TestServices, Task>)invokeObj;
        var ctx = TestHelpers.SetupFreshAcls();
        Arrange(ctx);
        string before = Serialize(ctx.Acls);

        await invoke(ctx);

        Assert.True(ctx.UndoManager.CanUndo, $"{methodName} did not record an undo entry");
        string afterCommand = Serialize(ctx.Acls);
        Assert.True(before != afterCommand,
            $"{methodName} did not change project state — the round-trip test cannot verify undo");

        ctx.UndoManager.Undo();
        Assert.Equal(before, Serialize(ctx.Acls));

        ctx.UndoManager.Redo();
        Assert.Equal(afterCommand, Serialize(ctx.Acls));
    }

    // #2255: a value bound to a design token changes only by re-baking. Every other command, its undo and its redo
    // leave it as it was, so a new command is covered by being in UndoableInvocations().
    [Theory]
    [MemberData(nameof(UndoableInvocations))]
    public async Task UndoableCommand_EveryFieldBound_LeavesBoundValuesAlone(string methodName, object invokeObj)
    {
        var invoke = (Func<TestServices, Task>)invokeObj;
        var ctx = TestHelpers.SetupFreshAcls();
        Arrange(ctx);
        var bound = BindEveryField(ctx.Acls);

        await invoke(ctx);
        AssertBoundValuesKept(bound, $"{methodName} (do)");
        if (!ctx.UndoManager.CanUndo) return;
        ctx.UndoManager.Undo();
        AssertBoundValuesKept(bound, $"{methodName} (undo)");
        ctx.UndoManager.Redo();
        AssertBoundValuesKept(bound, $"{methodName} (redo)");
    }

    private sealed record BoundField(object Owner, string Property, double? Value, int PointCount);

    private static List<BoundField> BindEveryField(AnimationChainListSave save)
    {
        save.TokenFiles.Add(new TokenFileSave { Alias = "T", Path = "T.tokens.json" });
        var bound = new List<BoundField>();
        foreach (var (owner, _) in TokenOwners.All(save).ToList())
            foreach (var property in TokenProperties.Of(owner))
            {
                TokenBindings.ReferencesOf(owner)!.Add(new AmberIndex.TokenReference(property, "T", "Any").ToString());
                bound.Add(new BoundField(owner, property, TokenProperties.Get(owner, property), (owner as PolygonSave)?.Points.Count ?? 0));
            }
        return bound;
    }

    private static void AssertBoundValuesKept(List<BoundField> bound, string step)
    {
        foreach (var field in bound)
        {
            // A vertex insert or delete renumbers the points, so Points[i] names another vertex afterwards.
            if (field.Owner is PolygonSave polygon && field.Property.StartsWith("Points[") && polygon.Points.Count != field.PointCount)
                continue;
            TokenProperties.Get(field.Owner, field.Property).ShouldBe(field.Value, $"{step} changed bound {field.Property}");
        }
    }

    public static IEnumerable<object[]> UndoableInvocations()
    {
        yield return Row(nameof(IAppCommands.DeleteAnimationChains),
            ctx => Sync(() => ctx.AppCommands.DeleteAnimationChains(new() { Alpha(ctx) })));
        yield return Row(nameof(IAppCommands.AddAxisAlignedRectangle),
            ctx => Sync(() => ctx.AppCommands.AddAxisAlignedRectangle(Zebra(ctx).Frames[1])));
        yield return Row(nameof(IAppCommands.AddCircle),
            ctx => Sync(() => ctx.AppCommands.AddCircle(Zebra(ctx).Frames[1])));
        yield return Row(nameof(IAppCommands.AddPolygon),
            ctx => Sync(() => ctx.AppCommands.AddPolygon(Zebra(ctx).Frames[1])));
        yield return Row(nameof(IAppCommands.AddShape),
            ctx => Sync(() => ctx.AppCommands.AddShape(Zebra(ctx).Frames[1],
                NewShapeDefaults.Circle(Zebra(ctx).Frames[1], "Added"))));
        yield return Row(nameof(IAppCommands.SetPolygonGeometry),
            ctx => Sync(() => ctx.AppCommands.SetPolygonGeometry(Polygon(ctx), 3f, 4f,
                new[] { new Vector2Save { X = 0, Y = 0 }, new Vector2Save { X = 9, Y = 0 }, new Vector2Save { X = 9, Y = 9 } })));
        yield return Row(nameof(IAppCommands.SetPolygonProps),
            ctx => Sync(() => ctx.AppCommands.SetPolygonProps(Zebra(ctx).Frames[0], Polygon(ctx), "Renamed", 3f, 4f)));
        yield return Row(nameof(IAppCommands.MovePolygonVertex),
            ctx => Sync(() => ctx.AppCommands.MovePolygonVertex(Polygon(ctx), 0, -9f, -9f)));
        yield return Row(nameof(IAppCommands.InsertPolygonVertex),
            ctx => Sync(() => ctx.AppCommands.InsertPolygonVertex(Polygon(ctx), 1, 0f, -6f)));
        yield return Row(nameof(IAppCommands.DeletePolygonVertex),
            ctx => Sync(() => ctx.AppCommands.DeletePolygonVertex(Polygon(ctx), 1)));
        yield return Row(nameof(IAppCommands.FlipPolygonHorizontally),
            ctx => Sync(() => ctx.AppCommands.FlipPolygonHorizontally(Polygon(ctx))));
        yield return Row(nameof(IAppCommands.FlipPolygonVertically),
            ctx => Sync(() => ctx.AppCommands.FlipPolygonVertically(Polygon(ctx))));
        yield return Row(nameof(IAppCommands.CommitPolygonPoints),
            ctx => Sync(() =>
            {
                var polygon = Polygon(ctx);
                var before = AnimationEditor.Core.Utilities.PolygonVertices.CopyPoints(polygon);
                AnimationEditor.Core.Utilities.PolygonVertices.Set(polygon, 2, 7f, 7f);
                ctx.AppCommands.CommitPolygonPoints(polygon, before, PolygonVertexEdit.Move(2));
            }));
        yield return Row(nameof(IAppCommands.MatchRectangleToFrame),
            ctx => Sync(() => ctx.AppCommands.MatchRectangleToFrame(Rect(ctx), Zebra(ctx).Frames[0])));
        yield return Row(nameof(IAppCommands.MatchCircleToFrame),
            ctx => Sync(() => ctx.AppCommands.MatchCircleToFrame(Circle(ctx), Zebra(ctx).Frames[0])));
        yield return Row(nameof(IAppCommands.MatchRectanglesToFrames),
            ctx => Sync(() => ctx.AppCommands.MatchRectanglesToFrames(new() { Rect(ctx) })));
        yield return Row(nameof(IAppCommands.DeleteCircle),
            ctx => Sync(() => ctx.AppCommands.DeleteCircle(Circle(ctx), Zebra(ctx).Frames[0])));
        yield return Row(nameof(IAppCommands.DeleteAxisAlignedRectangle),
            ctx => Sync(() => ctx.AppCommands.DeleteAxisAlignedRectangle(Rect(ctx), Zebra(ctx).Frames[0])));
        yield return Row(nameof(IAppCommands.DeleteShapes),
            ctx => Sync(() => ctx.AppCommands.DeleteShapes(new object[] { Rect(ctx), Circle(ctx), Polygon(ctx) })));
        yield return Row(nameof(IAppCommands.DeleteFrames),
            ctx => Sync(() => ctx.AppCommands.DeleteFrames(new() { Zebra(ctx).Frames[1] })));
        yield return Row(nameof(IAppCommands.DeleteSelection),
            ctx => Sync(() => ctx.AppCommands.DeleteSelection(new[] { Alpha(ctx) }, new[] { Zebra(ctx).Frames[1] }, new object[0])));
        yield return Row(nameof(IAppCommands.AddAnimationChain),
            ctx => ctx.AppCommands.AddAnimationChain());
        yield return Row(nameof(IAppCommands.AddAnimationChainWithName),
            ctx => Sync(() => ctx.AppCommands.AddAnimationChainWithName("Brand New")));
        yield return Row(nameof(IAppCommands.AddNewAnimationChain),
            ctx => Sync(() => ctx.AppCommands.AddNewAnimationChain()));
        yield return Row(nameof(IAppCommands.RenameChain),
            ctx => Sync(() => ctx.AppCommands.RenameChain(Zebra(ctx), "Renamed")));
        yield return Row(nameof(IAppCommands.AddFrame),
            ctx => Sync(() => ctx.AppCommands.AddFrame(Zebra(ctx))));
        yield return Row(nameof(IAppCommands.MoveChain),
            ctx => Sync(() => ctx.AppCommands.MoveChain(Zebra(ctx), +1)));
        yield return Row(nameof(IAppCommands.MoveChainToIndex),
            // Drag Alpha (index 1) to the front of the two-chain list.
            ctx => Sync(() => ctx.AppCommands.MoveChainToIndex(Alpha(ctx), 0)));
        yield return Row(nameof(IAppCommands.MoveChainsToIndex),
            // Multi-chain drag: drag Alpha (index 1) to the front of the two-chain list.
            ctx => Sync(() => ctx.AppCommands.MoveChainsToIndex(new[] { Alpha(ctx) }, 0)));
        yield return Row(nameof(IAppCommands.MoveChainToTop),
            ctx => Sync(() => ctx.AppCommands.MoveChainToTop(Alpha(ctx))));
        yield return Row(nameof(IAppCommands.MoveChainToBottom),
            ctx => Sync(() => ctx.AppCommands.MoveChainToBottom(Zebra(ctx))));
        yield return Row(nameof(IAppCommands.MoveFrame),
            ctx => Sync(() => ctx.AppCommands.MoveFrame(Zebra(ctx).Frames[0], Zebra(ctx), +1)));
        yield return Row(nameof(IAppCommands.MoveFrameToTop),
            ctx => Sync(() => ctx.AppCommands.MoveFrameToTop(Zebra(ctx).Frames[2], Zebra(ctx))));
        yield return Row(nameof(IAppCommands.MoveFrameToBottom),
            ctx => Sync(() => ctx.AppCommands.MoveFrameToBottom(Zebra(ctx).Frames[0], Zebra(ctx))));
        yield return Row(nameof(IAppCommands.MoveFrames),
            // Within-chain drag move: frame 0 → end of Zebra (3 frames) reorders to 1,2,0.
            ctx => Sync(() => ctx.AppCommands.MoveFrames(
                new[] { Zebra(ctx).Frames[0] }, Zebra(ctx), Zebra(ctx), insertIndex: 3)));
        yield return Row(nameof(IAppCommands.MoveFramesRelative),
            // Rigid multi-frame shift: frames 0 and 1 of Zebra (3 frames) move down → 2,0,1.
            ctx => Sync(() => ctx.AppCommands.MoveFramesRelative(
                new[] { Zebra(ctx).Frames[0], Zebra(ctx).Frames[1] }, Zebra(ctx), +1)));
        yield return Row(nameof(IAppCommands.MoveChainsRelative),
            // Rigid chain-group shift: Zebra (index 0) moves down past Alpha.
            ctx => Sync(() => ctx.AppCommands.MoveChainsRelative(new[] { Zebra(ctx) }, +1)));
        yield return Row(nameof(IAppCommands.MoveShape),
            ctx => Sync(() => ctx.AppCommands.MoveShape(Rect(ctx), Zebra(ctx).Frames[0], +1)));
        yield return Row(nameof(IAppCommands.MoveShapeToTop),
            // The .achx format serializes shapes in FRB1's per-type lists, so the round-trip oracle
            // only sees order changes *within* a type — cross-type position is not persisted (a V2
            // unified-order format would change this). Move the *second* circle so the circles list
            // actually reorders; moving the first circle would be a no-op in the serialized output.
            ctx => Sync(() => ctx.AppCommands.MoveShapeToTop(SecondCircle(ctx), Zebra(ctx).Frames[0])));
        yield return Row(nameof(IAppCommands.MoveShapeToBottom),
            ctx => Sync(() => ctx.AppCommands.MoveShapeToBottom(Rect(ctx), Zebra(ctx).Frames[0]))); // Rect is not already last
        yield return Row(nameof(IAppCommands.MoveShapeToIndex),
            // Second circle to the first circle's slot, so the circles list actually reorders.
            ctx => Sync(() => ctx.AppCommands.MoveShapeToIndex(SecondCircle(ctx), Zebra(ctx).Frames[0],
                Zebra(ctx).Frames[0].ShapesSave!.IndexOf(Circle(ctx)))));
        yield return Row(nameof(IAppCommands.HandleReorder),
            ctx => Sync(() => ctx.AppCommands.HandleReorder(+1))); // selection is set up by Arrange
        yield return Row(nameof(IAppCommands.SetFrameFlip),
            ctx => Sync(() => ctx.AppCommands.SetFrameFlip(
                new[] { Zebra(ctx).Frames[0] }, flipHorizontal: true, flipVertical: null)));
        yield return Row(nameof(IAppCommands.FlipChainHorizontally),
            ctx => Sync(() => ctx.AppCommands.FlipChainHorizontally(Zebra(ctx))));
        yield return Row(nameof(IAppCommands.FlipChainVertically),
            ctx => Sync(() => ctx.AppCommands.FlipChainVertically(Zebra(ctx))));
        yield return Row(nameof(IAppCommands.FlipChainDiagonally),
            ctx => Sync(() => ctx.AppCommands.FlipChainDiagonally(Zebra(ctx))));
        yield return Row(nameof(IAppCommands.InvertFrameOrder),
            ctx => Sync(() => ctx.AppCommands.InvertFrameOrder(Zebra(ctx))));
        yield return Row(nameof(IAppCommands.SetAllFrameLengths),
            ctx => Sync(() => ctx.AppCommands.SetAllFrameLengths(Zebra(ctx), 0.5f)));
        yield return Row(nameof(IAppCommands.DuplicateChain),
            ctx => Sync(() => ctx.AppCommands.DuplicateChain(Zebra(ctx))));
        yield return Row(nameof(IAppCommands.DuplicateChains),
            ctx => Sync(() => ctx.AppCommands.DuplicateChains(new[] { Zebra(ctx) })));
        yield return Row(nameof(IAppCommands.DuplicateFrame),
            ctx => Sync(() => ctx.AppCommands.DuplicateFrame(Zebra(ctx).Frames[0], Zebra(ctx))));
        yield return Row(nameof(IAppCommands.DuplicateShape),
            ctx => Sync(() => ctx.AppCommands.DuplicateShape(Rect(ctx))));
        yield return Row(nameof(IAppCommands.SortAnimationsAlphabetically),
            ctx => Sync(() => ctx.AppCommands.SortAnimationsAlphabetically())); // Zebra,Alpha -> Alpha,Zebra
        yield return Row(nameof(IAppCommands.AdjustOffsetsJustifyBottom),
            ctx => Sync(() => ctx.AppCommands.AdjustOffsetsJustifyBottom(Zebra(ctx))));
        yield return Row(nameof(IAppCommands.AdjustOffsetsAdjustAll),
            ctx => Sync(() => ctx.AppCommands.AdjustOffsetsAdjustAll(Zebra(ctx), 5f, 5f, relative: true)));
        yield return Row(nameof(IAppCommands.ScaleFrameTimesProportional),
            ctx => Sync(() => ctx.AppCommands.ScaleFrameTimesProportional(Zebra(ctx), 3f)));
        yield return Row(nameof(IAppCommands.ScaleFrameTimesSetAllSame),
            ctx => Sync(() => ctx.AppCommands.ScaleFrameTimesSetAllSame(Zebra(ctx), 3f)));
        yield return Row(nameof(IAppCommands.AddMultipleFrames),
            ctx => Sync(() => ctx.AppCommands.AddMultipleFrames(Zebra(ctx), 2, incrementUV: false)));
        yield return Row(nameof(IAppCommands.AddFrameFromPixelBounds),
            ctx => Sync(() => ctx.AppCommands.AddFrameFromPixelBounds(Zebra(ctx), "sheet.png", 0, 0, 8, 8)));
        yield return Row(nameof(IAppCommands.AddFrameFromPixelBounds),
            ctx => Sync(() => ctx.AppCommands.AddFrameFromPixelBounds(ctx.ProjectManager.AnimationChainListSave!.AnimationChains, "sheet.png", 0, 0, 8, 8)));
        yield return Row(nameof(IAppCommands.SetFrameTextureName),
            ctx => Sync(() => ctx.AppCommands.SetFrameTextureName(Zebra(ctx).Frames[0], "set.png")));
        yield return Row(nameof(IAppCommands.SetAllFramesTextureName),
            ctx => Sync(() => ctx.AppCommands.SetAllFramesTextureName(Zebra(ctx), "bulk.png")));
        yield return Row(nameof(IAppCommands.SetFrameLength),
            ctx => Sync(() => ctx.AppCommands.SetFrameLength(new[] { Zebra(ctx).Frames[0] }, 0.99f)));
        yield return Row(nameof(IAppCommands.SetFrameRelative),
            ctx => Sync(() => ctx.AppCommands.SetFrameRelative(new[] { Zebra(ctx).Frames[0] }, 99f, 88f)));
        yield return Row(nameof(IAppCommands.SetFrameScale),
            ctx => Sync(() => ctx.AppCommands.SetFrameScale(new[] { Zebra(ctx).Frames[0] }, 2m, 3m)));
        yield return Row(nameof(IAppCommands.SetFrameAlpha),
            ctx => Sync(() => ctx.AppCommands.SetFrameAlpha(new[] { Zebra(ctx).Frames[0] }, 128)));
        yield return Row(nameof(IAppCommands.SetFrameColor),
            ctx => Sync(() => ctx.AppCommands.SetFrameColor(new[] { Zebra(ctx).Frames[0] }, 255, 200, 128)));
        yield return Row(nameof(IAppCommands.SetFrameColorOperation),
            ctx => Sync(() => ctx.AppCommands.SetFrameColorOperation(new[] { Zebra(ctx).Frames[0] }, ColorOperation.Add)));
        yield return Row(nameof(IAppCommands.SetFrameColorValues),
            ctx => Sync(() => ctx.AppCommands.SetFrameColorValues(new[] { Zebra(ctx).Frames[0] }, 255, 200, 128, 100, ColorOperation.Add)));
        yield return Row(nameof(IAppCommands.ClearFrameColorValues),
            ctx => Sync(() => ctx.AppCommands.ClearFrameColorValues(new[] { Zebra(ctx).Frames[2] }, false, true, false, false, false)));
        yield return Row(nameof(IAppCommands.SetTimeMeasurementUnit),
            ctx => Sync(() => ctx.AppCommands.SetTimeMeasurementUnit(TimeMeasurementUnit.Millisecond)));
        yield return Row(nameof(IAppCommands.SetFrameKeyframe),
            ctx => Sync(() => ctx.AppCommands.SetFrameKeyframe(new[] { Zebra(ctx).Frames[1] }, KeyframeGroup.Offset, false)));
        yield return Row(nameof(IAppCommands.SetFrameKeyframeCurve),
            ctx => Sync(() => ctx.AppCommands.SetFrameKeyframeCurve(new[] { Zebra(ctx).Frames[1] }, KeyframeGroup.Color, KeyframeCurveChoice.Bounce)));
        yield return Row(nameof(IAppCommands.SetShapeKeyframe),
            ctx => Sync(() => ctx.AppCommands.SetShapeKeyframe(new[] { SameNamedRectInFrame1(ctx) }, ShapeKeyframeGroup.Offset, false)));
        yield return Row(nameof(IAppCommands.SetShapeKeyframeCurve),
            ctx => Sync(() => ctx.AppCommands.SetShapeKeyframeCurve(new[] { Rect(ctx) }, ShapeKeyframeGroup.Size, KeyframeCurveChoice.Bounce)));
        yield return Row(nameof(IAppCommands.SetFramePixelRegion),
            ctx => Sync(() => ctx.AppCommands.SetFramePixelRegion(new[] { Zebra(ctx).Frames[0] }, 4, 8, 12, 16)));
        yield return Row(nameof(IAppCommands.SetRectProps),
            ctx => Sync(() => ctx.AppCommands.SetRectProps(Zebra(ctx).Frames[0], Rect(ctx), "Renamed", 5f, 6f, 7f, 8f)));
        yield return Row(nameof(IAppCommands.SetCircleProps),
            ctx => Sync(() => ctx.AppCommands.SetCircleProps(Zebra(ctx).Frames[0], Circle(ctx), "Renamed", 5f, 6f, 9f)));
        yield return Row(nameof(IAppCommands.SetRectPropsBulk),
            ctx => Sync(() => ctx.AppCommands.SetRectPropsBulk(new[] { Rect(ctx), SecondRect(ctx) }, null, null, null, 20f, 20f)));
        yield return Row(nameof(IAppCommands.SetShapePropsBulk),
            ctx => Sync(() => ctx.AppCommands.SetShapePropsBulk(new ShapeSave[] { Rect(ctx), Circle(ctx) }, null, 9f, null)));
        yield return Row(nameof(IAppCommands.SetPolygonPropsBulk),
            ctx => Sync(() => ctx.AppCommands.SetPolygonPropsBulk(new[] { Polygon(ctx) }, null, 9f, null)));
        yield return Row(nameof(IAppCommands.SetCirclePropsBulk),
            ctx => Sync(() => ctx.AppCommands.SetCirclePropsBulk(new[] { Circle(ctx), SecondCircle(ctx) }, null, null, null, 20f)));
        yield return Row(nameof(IAppCommands.PasteChains),
            ctx => Sync(() => ctx.AppCommands.PasteChains(
                new List<AnimationChainSave> { new() { Name = "Pasted" } })));
        yield return Row(nameof(IAppCommands.PasteFrames),
            ctx => Sync(() => ctx.AppCommands.PasteFrames(Zebra(ctx),
                new List<AnimationFrameSave> { new() { ShapesSave = new ShapesSave() } })));
        yield return Row(nameof(IAppCommands.PasteShapes),
            ctx => Sync(() => ctx.AppCommands.PasteShapes(
                Zebra(ctx).Frames[1],
                new List<object> { new AARectSave { Name = "P1" }, new CircleSave { Name = "C1" }, Polygon(ctx) })));
        yield return Row(nameof(IAppCommands.PasteChainsCut),
            ctx => Sync(() =>
            {
                var source = Zebra(ctx);
                int index = ctx.Acls.AnimationChains.IndexOf(source);
                ctx.AppCommands.PasteChainsCut(
                    new List<AnimationChainSave> { source },
                    insertIndex: index > 0 ? 0 : 2);
            }));
        yield return Row(nameof(IAppCommands.PasteFramesCut),
            ctx => Sync(() =>
            {
                var chain = Zebra(ctx);
                var source = chain.Frames[1];
                ctx.AppCommands.PasteFramesCut(
                    chain,
                    new List<AnimationFrameSave> { source },
                    insertIndex: 0);
            }));
        yield return Row(nameof(IAppCommands.PasteShapesCut),
            ctx => Sync(() =>
            {
                var chain = Zebra(ctx);
                var source = Rect(ctx);
                var frame = chain.Frames.Single(f => f.ShapesSave?.Shapes.Contains(source) == true);
                ctx.AppCommands.PasteShapesCut(
                    chain.Frames.First(f => f != frame),
                    new List<object> { source });
            }));
        yield return Row(nameof(IAppCommands.DuplicateSelection),
            ctx => Sync(() => ctx.AppCommands.DuplicateSelection(new CopySelectionPayload
            {
                Kind = CopySelectionKind.Frame,
                Frames = new List<AnimationFrameSave> { Zebra(ctx).Frames[1] },
            })));
        yield return Row(nameof(IAppCommands.SetChainLocked),
            ctx => Sync(() => ctx.AppCommands.SetChainLocked(Zebra(ctx), true)));
        yield return Row(nameof(IAppCommands.SetChainsLocked),
            ctx => Sync(() => ctx.AppCommands.SetChainsLocked(new[] { Zebra(ctx) }, true)));
        yield return Row(nameof(IAppCommands.SetChainLoop),
            ctx => Sync(() => ctx.AppCommands.SetChainLoop(Zebra(ctx), false)));
        yield return Row(nameof(IAppCommands.SetChainsLoop),
            ctx => Sync(() => ctx.AppCommands.SetChainsLoop(new[] { Zebra(ctx), Alpha(ctx) }, false)));
        yield return Row(nameof(IAppCommands.SetChainsPingPong),
            ctx => Sync(() => ctx.AppCommands.SetChainsPingPong(new[] { Zebra(ctx), Alpha(ctx) }, true)));
        yield return Row(nameof(IAppCommands.SetChainsReverse),
            ctx => Sync(() => ctx.AppCommands.SetChainsReverse(new[] { Zebra(ctx) }, true)));
        yield return Row(nameof(IAppCommands.AddFrameEvent),
            ctx => Sync(() => ctx.AppCommands.AddFrameEvent(Zebra(ctx).Frames[0], "Added")));
        yield return Row(nameof(IAppCommands.SetFrameEvent),
            ctx => Sync(() => ctx.AppCommands.SetFrameEvent(Zebra(ctx).Frames[1], 0, "Renamed", "payload")));
        yield return Row(nameof(IAppCommands.RemoveFrameEvent),
            ctx => Sync(() => ctx.AppCommands.RemoveFrameEvent(Zebra(ctx).Frames[1], 0)));
    }

    // ── Fixture ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Builds a standard two-chain project: "Zebra" (3 distinguishable frames, with a
    /// rectangle and circle on frame 0) and "Alpha" (1 frame). Selection points at Zebra
    /// and its first frame. Chain names are deliberately out of alphabetical order so
    /// SortAnimationsAlphabetically actually reorders.
    /// </summary>
    private static void Arrange(TestServices ctx)
    {
        var zebra = new AnimationChainSave { Name = "Zebra" };
        for (int i = 0; i < 3; i++)
        {
            zebra.Frames.Add(new AnimationFrameSave
            {
                TextureName      = "sheet.png",
                FrameLength      = 0.1f * (i + 1),
                LeftCoordinate   = 0.25f,
                RightCoordinate  = 0.5f,
                TopCoordinate    = 0.25f,
                BottomCoordinate = 0.5f,
                RelativeX        = 10f + i,
                RelativeY        = 20f + i,
                ShapesSave       = new ShapesSave(),
            });
        }
        zebra.Frames[0].ShapesSave!.Add(
            new AARectSave { Name = "Rect", X = 0f, Y = 0f, ScaleX = 4f, ScaleY = 4f });
        zebra.Frames[0].ShapesSave!.Add(
            new AARectSave { Name = "Rect2", X = 8f, Y = 8f, ScaleX = 2f, ScaleY = 2f });
        zebra.Frames[0].ShapesSave!.Add(new AARectSave { Name = "Slider", X = 1f, ScaleX = 3f, ScaleY = 3f });
        zebra.Frames[1].ShapesSave!.Add(new AARectSave { Name = "Slider", X = 5f, ScaleX = 3f, ScaleY = 3f });
        zebra.Frames[0].ShapesSave!.Add(
            new CircleSave { Name = "Circle", X = 0f, Y = 0f, Radius = 4f });
        zebra.Frames[0].ShapesSave!.Add(
            new CircleSave { Name = "Circle2", X = 8f, Y = 8f, Radius = 2f });
        var polygon = new PolygonSave { Name = "Polygon", X = 1f, Y = 2f };
        foreach (var (x, y) in new[] { (-4f, -4f), (4f, -4f), (4f, 4f), (-4f, 4f), (-4f, -4f) })
            polygon.Points.Add(new Vector2Save { X = x, Y = y });
        zebra.Frames[0].ShapesSave!.Add(polygon);
        zebra.Frames[1].Events.Add(new AnimationFrameEvent { Name = "Step" });
        zebra.Frames[2].Green = 40;

        var alpha = new AnimationChainSave { Name = "Alpha" };
        alpha.Frames.Add(new AnimationFrameSave
        {
            TextureName      = "sheet.png",
            FrameLength      = 0.1f,
            LeftCoordinate   = 0.1f,
            RightCoordinate  = 0.2f,
            TopCoordinate    = 0.1f,
            BottomCoordinate = 0.2f,
            ShapesSave       = new ShapesSave(),
        });

        ctx.Acls.AnimationChains.Add(zebra);
        ctx.Acls.AnimationChains.Add(alpha);
        ctx.SelectedState.SelectedChain = zebra;
        ctx.SelectedState.SelectedFrame = zebra.Frames[0];
    }

    private static AnimationChainSave Zebra(TestServices ctx) => ctx.Acls.AnimationChains[0];
    private static AnimationChainSave Alpha(TestServices ctx) => ctx.Acls.AnimationChains[1];
    private static AARectSave Rect(TestServices ctx) => Zebra(ctx).Frames[0].ShapesSave!.AARectSaves.First();
    // "Slider" appears in frames 0 and 1, so the frame 1 one is not the first of its run and can toggle.
    private static AARectSave SameNamedRectInFrame1(TestServices ctx) =>
        Zebra(ctx).Frames[1].ShapesSave!.AARectSaves.Single(r => r.Name == "Slider");
    private static AARectSave SecondRect(TestServices ctx) => Zebra(ctx).Frames[0].ShapesSave!.AARectSaves.ElementAt(1);
    private static CircleSave Circle(TestServices ctx) => Zebra(ctx).Frames[0].ShapesSave!.CircleSaves.First();
    private static CircleSave SecondCircle(TestServices ctx) => Zebra(ctx).Frames[0].ShapesSave!.CircleSaves.ElementAt(1);
    private static PolygonSave Polygon(TestServices ctx) => Zebra(ctx).Frames[0].ShapesSave!.PolygonSaves.First();

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static IEnumerable<string> IAppCommandsMethodNames() =>
        typeof(IAppCommands).GetMethods()
            .Where(m => !m.IsSpecialName) // exclude property/event accessors
            .Select(m => m.Name)
            .Distinct();

    /// <summary>Serializes the project to .achx text — the comparison key for round-trip checks.</summary>
    private static string Serialize(AnimationChainListSave acls)
    {
        using var dir = new TestHelpers.TempDir();
        var path = Path.Combine(dir.Path, "state.achx");
        acls.Save(path);
        return File.ReadAllText(path);
    }

    private static object[] Row(string methodName, Func<TestServices, Task> invoke) =>
        new object[] { methodName, invoke };

    /// <summary>Adapts a synchronous command call to the <see cref="Task"/>-returning invoke shape.</summary>
    private static Task Sync(Action call)
    {
        call();
        return Task.CompletedTask;
    }
}
