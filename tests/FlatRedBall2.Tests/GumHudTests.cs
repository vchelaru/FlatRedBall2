using System.Linq;
using FlatRedBall2.Math;
using FlatRedBall2.Rendering;
using FlatRedBall2.UI;
using Gum.Wireframe;
using Gum.GueDeriving;
using Shouldly;
using Xunit;
using FlatRedBall2;

namespace FlatRedBall2.Tests;

// Per-camera HUD ownership and the screen-level overlay layer.
// These tests assert the API state (parenting, draw skipping) without driving the
// MonoGame draw pipeline — that requires a GraphicsDevice, which is out of scope here.
public class GumHudTests
{
    private class TestScreen : Screen { }

    [Fact]
    public void Add_GraphicalUiElement_SingleCameraScreen_VisualParentedToCamerasZeroUiRoot()
    {
        var screen = new TestScreen();
        var visual = new ContainerRuntime();

        screen.Add(visual);

        screen.Cameras[0].UiRoot.Children.ShouldContain(visual);
    }

    [Fact]
    public void CameraAdd_TwoCameras_VisualsParentedToOwningCameraUiRoot()
    {
        var screen = new TestScreen();
        var second = new Camera();
        screen.Cameras.Add(second);
        var a = new ContainerRuntime();
        var b = new ContainerRuntime();

        screen.Cameras[0].Add(a);
        second.Add(b);

        screen.Cameras[0].UiRoot.Children.ShouldContain(a);
        screen.Cameras[0].UiRoot.Children.ShouldNotContain(b);
        second.UiRoot.Children.ShouldContain(b);
        second.UiRoot.Children.ShouldNotContain(a);
    }

    [Fact]
    public void CameraAdd_RenderableSkippedForOtherCameras()
    {
        // The owning-camera filter is what prevents Camera 0's HUD from being drawn under
        // Camera 1's transform. We assert the filter via the internal ShouldDraw check rather
        // than invoking Draw (which needs a GraphicsDevice).
        var screen = new TestScreen();
        var second = new Camera();
        screen.Cameras.Add(second);
        var a = new ContainerRuntime();
        screen.Cameras[0].Add(a);

        var renderable = screen.GumRenderables[0];

        renderable.ShouldDrawForCamera(screen.Cameras[0]).ShouldBeTrue();
        renderable.ShouldDrawForCamera(second).ShouldBeFalse();
    }

    // Issue #798: a Layer with IsScreenSpace=true gives per-camera HUD that stays confined to that
    // camera's own viewport (correct in split-screen, unlike AddOverlay) but immune to that camera's
    // Zoom (unlike plain Camera.Add, which is intentionally zoom-coupled for cinematic effects).

    [Fact]
    public void CameraAdd_ScreenSpaceLayer_VisualParentedToScreenSpaceRootNotUiRoot()
    {
        var screen = new TestScreen();
        var layer = new Layer("hud") { IsScreenSpace = true };
        var visual = new ContainerRuntime();

        screen.Cameras[0].Add(visual, layer);

        screen.Cameras[0].ScreenSpaceRoot.Children.ShouldContain(visual);
        screen.Cameras[0].UiRoot.Children.ShouldNotContain(visual);
    }

    [Fact]
    public void CameraAdd_ScreenSpaceLayer_RenderableUsesScreenSpaceBatch()
    {
        var screen = new TestScreen();
        var layer = new Layer("hud") { IsScreenSpace = true };
        var visual = new ContainerRuntime();

        screen.Cameras[0].Add(visual, layer);

        screen.GumRenderables[0].Batch.ShouldBeSameAs(GumRenderBatch.ScreenSpaceInstance);
    }

    [Fact]
    public void CameraAdd_NullLayer_RenderableUsesDefaultBatch()
    {
        var screen = new TestScreen();
        var visual = new ContainerRuntime();

        screen.Cameras[0].Add(visual);

        screen.GumRenderables[0].Batch.ShouldBeSameAs(GumRenderBatch.Instance);
    }

    [Fact]
    public void CameraRemove_ScreenSpaceVisual_UnparentsFromScreenSpaceRoot()
    {
        var screen = new TestScreen();
        var layer = new Layer("hud") { IsScreenSpace = true };
        var visual = new ContainerRuntime();
        screen.Cameras[0].Add(visual, layer);

        screen.Cameras[0].Remove(visual);

        screen.Cameras[0].ScreenSpaceRoot.Children.ShouldNotContain(visual);
    }

    [Fact]
    public void AddOverlay_ParentsVisualUnderOverlayRoot_WithoutPerVisualRenderable()
    {
        // Blob model (#659): AddOverlay just parents under OverlayRoot; the OverlayRoot itself is
        // registered once as a drawn overlay blob at activation, so no per-visual GumRenderable is
        // created — the whole root (and everything AddOverlay/AddToRoot put under it) draws together.
        var screen = new TestScreen();
        var visual = new ContainerRuntime();

        screen.AddOverlay(visual);

        screen.OverlayRoot.Children.ShouldContain(visual);
        screen.GumRenderables.ShouldNotContain(r => r.Visual == visual);
    }

    [Fact]
    public void Remove_VisualAddedWithAddOverlay_UnparentsFromOverlayRoot()
    {
        var screen = new TestScreen();
        var visual = new ContainerRuntime();
        screen.AddOverlay(visual);

        screen.Remove(visual);

        screen.OverlayRoot.Children.ShouldNotContain(visual);
    }

    [Fact]
    public void Remove_VisualAddedOnSecondCamera_UnparentsAndUnregisters()
    {
        var screen = new TestScreen();
        var second = new Camera();
        screen.Cameras.Add(second);
        var visual = new ContainerRuntime();
        second.Add(visual);

        screen.Remove(visual);

        second.UiRoot.Children.ShouldNotContain(visual);
        screen.GumRenderables.ShouldNotContain(r => r.Visual == visual);
    }

    [Fact]
    public void Remove_VisualAddedToEntity_Throws()
    {
        var engine = new FlatRedBallService();
        engine.Start<TestScreen>();
        engine.Update(new Microsoft.Xna.Framework.GameTime());
        var screen = (TestScreen)engine.CurrentScreen;
        var entity = new Entity();
        screen.Register(entity);
        var visual = new ContainerRuntime();
        entity.Add(visual);

        Should.Throw<System.InvalidOperationException>(() => screen.Remove(visual));
    }

    [Fact]
    public void Activation_UnifiesGumRootWithActiveScreenOverlayRoot()
    {
        // #659: element.AddToRoot() (-> GumService.Root) and screen.AddOverlay() (-> OverlayRoot)
        // must target the same container so AddToRoot content actually draws. On activation the
        // active screen's OverlayRoot becomes GumService.Root.
        var engine = new FlatRedBallService();
        engine.Start<TestScreen>();
        var screen = (TestScreen)engine.CurrentScreen;

        engine.Gum.Root.ShouldBeSameAs(screen.OverlayRoot);
    }

    // AddOverlayRoot wires up Gum Forms' global PopupRoot/ModalRoot (ComboBox dropdowns, MenuItem
    // submenus, ListBox popups) so they actually draw — see issue #656. Unlike AddOverlay, the
    // passed-in root must NOT be reparented under Screen.OverlayRoot: PopupRoot/ModalRoot are
    // independent top-level Gum roots that Gum's own Forms code expects to remain unparented.

    [Fact]
    public void AddOverlayRoot_RootRegisteredAsOverlay_NotParentedUnderOverlayRoot()
    {
        var screen = new TestScreen();
        var popupRoot = new ContainerRuntime();

        screen.AddOverlayRoot(popupRoot);

        screen.GumRenderables.ShouldContain(r => r.Visual == popupRoot);
        screen.OverlayRoot.Children.ShouldNotContain(popupRoot);
        var renderable = screen.GumRenderables.First(r => r.Visual == popupRoot);
        renderable.ShouldDrawForCamera(screen.Cameras[0]).ShouldBeFalse();
    }

    [Fact]
    public void AddOverlayRoot_RegisteredAfterOverlayRootBlob_DrawnOnTop()
    {
        // Draw order follows GumRenderables insertion order (see Screen.DrawOverlay). Under the blob
        // model the engine registers the OverlayRoot blob first, then popup roots, so popups draw
        // over overlay content. Assert the AddOverlayRoot ordering primitive the engine relies on.
        var screen = new TestScreen();
        var popupRoot = new ContainerRuntime();
        screen.AddOverlayRoot(screen.OverlayRoot);

        screen.AddOverlayRoot(popupRoot);

        var renderables = screen.GumRenderables.ToList();
        var overlayIndex = renderables.FindIndex(r => r.Visual == screen.OverlayRoot);
        var popupIndex = renderables.FindIndex(r => r.Visual == popupRoot);
        popupIndex.ShouldBeGreaterThan(overlayIndex);
    }

    // Engine-created Gum roots (Camera.UiRoot, Screen.OverlayRoot) are full-canvas-sized
    // ContainerRuntimes. ContainerRuntime's ctor sets HasEvents=true, which means the
    // cursor's hit-test treats the root itself as the target and steals clicks away from
    // any authored UI underneath. The roots are an implementation detail — they should be
    // input-transparent so children opt into events normally.

    [Fact]
    public void CameraUiRoot_HasEventsIsFalse_SoCursorPassesThroughToChildren()
    {
        var screen = new TestScreen();
        var uiRoot = (InteractiveGue)screen.Cameras[0].UiRoot;
        uiRoot.HasEvents.ShouldBeFalse();
    }

    [Fact]
    public void OverlayRoot_HasEventsIsFalse_SoCursorPassesThroughToChildren()
    {
        var screen = new TestScreen();
        var overlayRoot = (InteractiveGue)screen.OverlayRoot;
        overlayRoot.HasEvents.ShouldBeFalse();
    }

    // Setting Entity.IsVisible = false should hide every renderable the entity owns, including
    // entity-attached Gum visuals — matching how it hides Sprites and Shapes. The render loop
    // skips any IAttachable whose Parent.IsAbsoluteVisible is false, so verify the Gum
    // renderable's Parent points back to the entity (so that gate fires).

    [Fact]
    public void EntityAttachedGumVisual_RenderableParentedToEntity_HiddenWhenEntityIsInvisible()
    {
        var engine = new FlatRedBallService();
        engine.Start<TestScreen>();
        engine.Update(new Microsoft.Xna.Framework.GameTime());
        var screen = (TestScreen)engine.CurrentScreen;
        var entity = new Entity();
        screen.Register(entity);
        var visual = new ContainerRuntime();
        entity.Add(visual);

        entity.IsVisible = false;

        var renderable = (IAttachable)screen.GumRenderables[0];
        var parent = renderable.Parent;
        parent.ShouldBe(entity);
        parent!.IsAbsoluteVisible.ShouldBeFalse();
    }

    // EntityVisualsRoot is the screen-level root that entity-attached Gum visuals are parented
    // under — the missing piece that makes them reachable from Gum's update tree (cursor input,
    // animation tick, hot-reload). Without parenting, Gum has no way to walk to them.

    [Fact]
    public void EntityAdd_GraphicalUiElement_VisualParentedToEntityVisualsRoot()
    {
        var engine = new FlatRedBallService();
        engine.Start<TestScreen>();
        engine.Update(new Microsoft.Xna.Framework.GameTime());
        var screen = (TestScreen)engine.CurrentScreen;
        var entity = new Entity();
        screen.Register(entity);
        var visual = new ContainerRuntime();

        entity.Add(visual);

        screen.EntityVisualsRoot.Children.ShouldContain(visual);
    }

    [Fact]
    public void EntityRemove_GraphicalUiElement_VisualUnparentedFromEntityVisualsRoot()
    {
        var engine = new FlatRedBallService();
        engine.Start<TestScreen>();
        engine.Update(new Microsoft.Xna.Framework.GameTime());
        var screen = (TestScreen)engine.CurrentScreen;
        var entity = new Entity();
        screen.Register(entity);
        var visual = new ContainerRuntime();
        entity.Add(visual);

        entity.Remove(visual);

        screen.EntityVisualsRoot.Children.ShouldNotContain(visual);
    }

    [Fact]
    public void EntityDestroy_UnparentsAllGumVisualsFromEntityVisualsRoot()
    {
        var engine = new FlatRedBallService();
        engine.Start<TestScreen>();
        engine.Update(new Microsoft.Xna.Framework.GameTime());
        var screen = (TestScreen)engine.CurrentScreen;
        var entity = new Entity();
        screen.Register(entity);
        var a = new ContainerRuntime();
        var b = new ContainerRuntime();
        entity.Add(a);
        entity.Add(b);

        entity.Destroy();

        screen.EntityVisualsRoot.Children.ShouldNotContain(a);
        screen.EntityVisualsRoot.Children.ShouldNotContain(b);
    }

    // Issue #1499: an entity-attached Gum visual rotates with its entity, like Sprites and shapes.
    // Gum's Rotation is degrees, counter-clockwise-positive — the same sign as Entity.Rotation.

    [Fact]
    public void EntityAttachedGumVisual_ApplyParentRotation_VisualRotationMatchesEntityAbsoluteRotation()
    {
        var engine = new FlatRedBallService();
        engine.Start<TestScreen>();
        engine.Update(new Microsoft.Xna.Framework.GameTime());
        var screen = (TestScreen)engine.CurrentScreen;
        var parent = new Entity();
        var child = new Entity { Parent = parent };
        screen.Register(parent);
        screen.Register(child);
        var visual = new ContainerRuntime();
        child.Add(visual);
        parent.Rotation = Angle.FromDegrees(30f);
        child.Rotation = Angle.FromDegrees(15f);

        screen.GumRenderables[0].ApplyParentRotation();

        visual.Rotation.ShouldBe(45f, 0.001f);
    }

    [Fact]
    public void EntityVisualsRoot_HasEventsIsFalse_SoCursorPassesThroughToChildren()
    {
        // Same rationale as Camera.UiRoot and OverlayRoot: a full-canvas root with
        // HasEvents=true would steal cursor hit-tests from its children. The root is
        // engine bookkeeping; only the children should receive events.
        var screen = new TestScreen();
        var entityVisualsRoot = (InteractiveGue)screen.EntityVisualsRoot;
        entityVisualsRoot.HasEvents.ShouldBeFalse();
    }

    // Issue #1500: entity visuals are positioned in canvas units (Camera.WorldToCanvas), and the
    // visible canvas is OrthogonalWidth / Zoom wide — wider than the root's back-buffer-pixel size
    // once zoomed out. Gum only descends into a child while the cursor is inside the parent's
    // bounds, so a Forms control past the root's edge stopped receiving clicks.

    [Fact]
    public void EntityVisualsRoot_ChildBeyondRootBounds_CursorOverChildIsDetected()
    {
        var screen = new TestScreen();
        screen.AttachManagers(new FixedCameraManagers());
        var root = (InteractiveGue)screen.EntityVisualsRoot;
        root.Width = 100;
        root.Height = 100;
        var child = new ContainerRuntime { X = 500, Y = 10, Width = 100, Height = 40 };
        root.Children.Add(child);
        var frbCursor = new FlatRedBall2.Input.Cursor();
        var cursor = new FlatRedBall2.Automation.AutomationGumCursor(frbCursor);
        frbCursor.Inject(550, 30, primary: false, secondary: false);
        frbCursor.Update(System.TimeSpan.Zero);
        cursor.Activity(0);

        root.HasCursorOver(cursor).ShouldBeTrue();
        child.HasCursorOver(cursor).ShouldBeTrue();
    }

    [Fact]
    public void EntityVisualsRoot_CursorOverNothing_IsNotDetected()
    {
        var screen = new TestScreen();
        screen.AttachManagers(new FixedCameraManagers());
        var root = (InteractiveGue)screen.EntityVisualsRoot;
        root.Width = 100;
        root.Height = 100;
        root.Children.Add(new ContainerRuntime { X = 500, Y = 10, Width = 100, Height = 40 });
        var frbCursor = new FlatRedBall2.Input.Cursor();
        var cursor = new FlatRedBall2.Automation.AutomationGumCursor(frbCursor);
        frbCursor.Inject(300, 30, primary: false, secondary: false);
        frbCursor.Update(System.TimeSpan.Zero);
        cursor.Activity(0);

        root.HasCursorOver(cursor).ShouldBeFalse();
    }

    // Issue #824: OverlayRoot/PopupRoot/ModalRoot are registered as overlay renderables for every
    // screen regardless of whether the game ever populates them. DrawOverlay used to Begin() every
    // registered overlay unconditionally, including empty ones — and since the overlay pass always
    // runs last each frame, an empty overlay's fixed 1:1 Begin() permanently clobbered the correct
    // zoom that the preceding per-camera pass had set on Gum's shared cursor-hit-test camera.
    // HasOverlayContent is the guard that lets DrawOverlay skip empty overlay roots.

    [Fact]
    public void HasOverlayContent_NoChildren_ReturnsFalse()
    {
        var screen = new TestScreen();
        var emptyRoot = new ContainerRuntime();
        screen.AddOverlayRoot(emptyRoot);
        var renderable = screen.GumRenderables.First(r => r.Visual == emptyRoot);

        Screen.HasOverlayContent(renderable).ShouldBeFalse();
    }

    [Fact]
    public void HasOverlayContent_HasChildren_ReturnsTrue()
    {
        var screen = new TestScreen();
        var root = new ContainerRuntime();
        root.Children.Add(new ContainerRuntime());
        screen.AddOverlayRoot(root);
        var renderable = screen.GumRenderables.First(r => r.Visual == root);

        Screen.HasOverlayContent(renderable).ShouldBeTrue();
    }

}
