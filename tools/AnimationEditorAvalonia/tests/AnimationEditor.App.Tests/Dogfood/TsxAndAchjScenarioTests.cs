using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditor.App.Tests.Dogfood;

/// <summary>
/// The other document kinds: a Tiled .tsx opened natively (grid locked on, no shapes, flips,
/// offsets or colour, one footprint per chain, durations written back to the tileset) and the
/// .achj JSON format through the ordinary flows; plus the timeline strip's playhead.
/// </summary>
public class TsxAndAchjScenarioTests
{
    private const string TsxXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <tileset version="1.10" tiledversion="1.12.2" name="Heroes" tilewidth="16" tileheight="16" tilecount="16" columns="4">
         <image source="Heroes.png" width="64" height="64"/>
         <tile id="0">
          <animation>
           <frame tileid="0" duration="200"/>
           <frame tileid="1" duration="200"/>
          </animation>
         </tile>
        </tileset>
        """;

    private static async Task<AnimationChainSave> OpenTsxAsync(AnimationEditorHarness editor)
    {
        editor.WritePng("Heroes.png", 64, 64);
        string tsx = Path.Combine(editor.ProjectFolder, "Heroes.tsx");
        File.WriteAllText(tsx, TsxXml);
        await editor.OpenAsync(tsx);
        editor.Services.ProjectManager.IsNativeTsxProject.ShouldBeTrue();
        return editor.Project.AnimationChains.Single();
    }

    [AvaloniaFact]
    public async Task Achj_OpensAndAutoSavesAsJson_WithShapesAndColour()
    {
        using AnimationEditorHarness editor = new AnimationEditorHarness();
        editor.WritePng("sheet.png", 64, 64);
        string path = Path.Combine(editor.ProjectFolder, "hero.achj");
        AnimationChainListSave fixture = new AnimationChainListSave { CoordinateType = TextureCoordinateType.Pixel };
        fixture.AnimationChains.Add(AnimationEditorHarness.Chain("Walk", "sheet.png", (0, 0, 16, 16)));
        fixture.SaveJson(path);
        await editor.OpenAsync(path);
        AnimationChainSave walk = editor.ChainNamed("Walk");
        editor.Expand(walk);
        editor.RightClickRow(walk.Frames[0]);
        editor.PickTreeMenuItem("Add AxisAlignedRectangle");
        editor.ClickRow(walk.Frames[0]);
        editor.TypeNumber("PropFrameColorR", "77");

        editor.Press(Key.S, RawInputModifiers.Control);

        File.ReadAllText(path).TrimStart().ShouldStartWith("{", customMessage: "an .achj stays JSON");
        AnimationChainListSave saved = AnimationChainListSave.FromFile(path);
        saved.AnimationChains.Single().Frames.Single().ShapesSave!.AARectSaves.Count().ShouldBe(1);
        saved.AnimationChains.Single().Frames.Single().Red.ShouldBe(77);
        saved.AnimationChains.Single().Frames.Single().LeftCoordinate.ShouldBe(0f);
        saved.AnimationChains.Single().Frames.Single().RightCoordinate.ShouldBe(16f);
    }

    [AvaloniaFact]
    public async Task SaveAs_FromAchxToAchj_WritesJson_AndLaterEditsGoThere()
    {
        using AnimationEditorHarness editor = new AnimationEditorHarness();
        editor.WritePng("sheet.png", 64, 64);
        string achx = editor.WriteAchx("hero.achx", AnimationEditorHarness.Chain("Walk", "sheet.png", (0, 0, 16, 16)));
        await editor.OpenAsync(achx);
        string achj = Path.Combine(editor.ProjectFolder, "hero.achj");

        editor.Dialogs.AnswerNextSaveFile(achj);
        editor.ClickMenu("MenuSaveAs");
        editor.Wait(TimeSpan.FromMilliseconds(100));
        editor.Click(editor.RowButton(editor.ChainNamed("Walk"), "Add Frame"));

        File.ReadAllText(achj).TrimStart().ShouldStartWith("{");
        AnimationChainListSave.FromFile(achj).AnimationChains.Single().Frames.Count.ShouldBe(2);
        AnimationChainListSave.FromFile(achx).AnimationChains.Single().Frames.Count.ShouldBe(1, "the old file is left alone");
        editor.Tabs.ActiveTab!.Path.FullPath.ShouldEndWith("hero.achj");
    }

    [AvaloniaFact]
    public async Task TimelineStrip_ScrubbingMovesThePlayheadFrame()
    {
        using AnimationEditorHarness editor = new AnimationEditorHarness();
        editor.WritePng("sheet.png", 64, 64);
        string path = editor.WriteAchx("hero.achx", AnimationEditorHarness.Chain("Walk", "sheet.png", (0, 0, 16, 16), (16, 0, 16, 16), (32, 0, 16, 16)));
        await editor.OpenAsync(path);
        editor.ClickRow(editor.ChainNamed("Walk"));
        if (editor.Preview.IsPlaying)
        {
            editor.Press(Key.Space);
        }
        Border surface = editor.Control<Border>("TimelineScrubSurface");
        ItemsControl strip = editor.Control<ItemsControl>("TimelineStrip");
        List<AnimationEditor.Core.ViewModels.TimelineFrameVm> frames = strip.ItemsSource!.Cast<AnimationEditor.Core.ViewModels.TimelineFrameVm>().ToList();
        frames.Count.ShouldBe(3);

        editor.ClickAt(editor.PointIn(surface, surface.Bounds.Width * 0.95, surface.Bounds.Height / 2));
        frames.Select(frame => frame.IsCurrent).ShouldBe(new[] { false, false, true });

        editor.ClickAt(editor.PointIn(surface, surface.Bounds.Width * 0.02, surface.Bounds.Height / 2));
        frames.Select(frame => frame.IsCurrent).ShouldBe(new[] { true, false, false });
        editor.Preview.Playback.CurrentFrameIndex.ShouldBe(0);
    }

    [AvaloniaFact]
    public async Task Tsx_ContextMenus_OfferNoFlipsShapesOrOffsets()
    {
        using AnimationEditorHarness editor = new AnimationEditorHarness();
        AnimationChainSave chain = await OpenTsxAsync(editor);

        editor.RightClickRow(chain);
        List<string> chainMenu = editor.TreeMenuHeaders;
        editor.PickTreeMenuItem("Add Frame");
        chainMenu.ShouldNotContain("Flip Horizontally");
        chainMenu.ShouldNotContain("Adjust Offsets…");
        chainMenu.ShouldContain("Duplicate");
        chain.Frames.Count.ShouldBe(3);

        editor.Expand(chain);
        editor.RightClickRow(chain.Frames[0]);
        List<string> frameMenu = editor.TreeMenuHeaders;
        editor.PickTreeMenuItem("Delete Frame");
        frameMenu.ShouldNotContain("Add AxisAlignedRectangle");
        frameMenu.ShouldNotContain("Add Circle");
        chain.Frames.Count.ShouldBe(2);
    }

    private static AnimationChainSave AddAnimationFromButton(AnimationEditorHarness editor)
    {
        editor.Click(editor.Control<Button>("AddChainBtn"));
        editor.Press(Key.Enter);
        return editor.Project.AnimationChains.Last();
    }

    [AvaloniaFact]
    public async Task Tsx_EmptyAnimation_ShowsUnsavedWarning_UntilItGetsAFrame()
    {
        using AnimationEditorHarness editor = new AnimationEditorHarness();
        AnimationChainSave existing = await OpenTsxAsync(editor);
        editor.NodeFor(existing).HasEmptyAnimationWarning.ShouldBeFalse();

        AnimationChainSave empty = AddAnimationFromButton(editor);
        editor.NodeFor(empty).HasEmptyAnimationWarning.ShouldBeTrue("a tsx stores an animation on a tile, so a frameless one is lost on reopen");
        editor.NodeFor(existing).HasEmptyAnimationWarning.ShouldBeFalse();

        editor.Click(editor.RowButton(empty, "Add Frame"));
        editor.NodeFor(empty).HasEmptyAnimationWarning.ShouldBeFalse();
    }

    [AvaloniaFact]
    public async Task Achx_EmptyAnimation_ShowsNoUnsavedWarning()
    {
        using AnimationEditorHarness editor = new AnimationEditorHarness();
        editor.WritePng("sheet.png", 64, 64);
        string path = editor.WriteAchx("hero.achx", AnimationEditorHarness.Chain("Walk", "sheet.png", (0, 0, 16, 16)));
        await editor.OpenAsync(path);

        AnimationChainSave empty = AddAnimationFromButton(editor);

        editor.NodeFor(empty).HasEmptyAnimationWarning.ShouldBeFalse("an achx saves frameless chains fine");
    }

    [AvaloniaFact]
    public async Task Tsx_DeletingTheChain_ThenUndo_RoundTripsThroughTheTileset()
    {
        using AnimationEditorHarness editor = new AnimationEditorHarness();
        AnimationChainSave chain = await OpenTsxAsync(editor);
        string tsx = Path.Combine(editor.ProjectFolder, "Heroes.tsx");
        editor.ClickRow(chain);

        editor.Press(Key.Delete);
        editor.Project.AnimationChains.ShouldBeEmpty();
        File.ReadAllText(tsx).ShouldNotContain("<animation>", customMessage: "the tileset no longer carries the animation");

        editor.Press(Key.Z, RawInputModifiers.Control);
        editor.Project.AnimationChains.Count.ShouldBe(1);
        File.ReadAllText(tsx).ShouldContain("<animation>");
        editor.ThrowIfErrorShown();
    }

    private static void CutAndPaste(AnimationEditorHarness editor, object cut, string toTab, Func<object> target)
    {
        editor.ClickRow(cut);
        editor.Press(Key.X, RawInputModifiers.Control);
        editor.Wait(TimeSpan.FromMilliseconds(100));
        editor.ClickTab(toTab);
        editor.ClickRow(target());
        editor.Press(Key.V, RawInputModifiers.Control);
        editor.Wait(TimeSpan.FromMilliseconds(200));
    }

    private static AnimationChainSave WalkWithAShape(string shapeName, params (int X, int Y, int Width, int Height)[] frames)
    {
        AnimationChainSave chain = AnimationEditorHarness.Chain("Walk", "Heroes.png", frames);
        chain.Frames[0].ShapesSave = new ShapesSave();
        chain.Frames[0].ShapesSave!.Add(new AARectSave { Name = shapeName, ScaleX = 4, ScaleY = 4 });
        return chain;
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Tsx_CutIntoAnAchxTab_KeepsTheTilesetATileset(bool cutFrame)
    {
        using AnimationEditorHarness editor = new AnimationEditorHarness();
        AnimationChainSave chain = await OpenTsxAsync(editor);
        string tsx = Path.Combine(editor.ProjectFolder, "Heroes.tsx");
        string achx = editor.WriteAchx("hero.achx", AnimationEditorHarness.Chain("Walk", "Heroes.png", (0, 0, 16, 16)));
        await editor.OpenAsync(achx);
        editor.ClickTab("Heroes.tsx");
        editor.Expand(chain);

        CutAndPaste(editor, cutFrame ? chain.Frames[1] : chain, "hero.achx", () => editor.ChainNamed("Walk"));

        editor.ThrowIfErrorShown();
        string saved = File.ReadAllText(tsx);
        saved.ShouldContain("<tileset");
        saved.ShouldNotContain("AnimationChainArraySave");
        saved.Contains("<frame tileid=\"0\"").ShouldBe(cutFrame, "only what was cut leaves the tileset");
        saved.ShouldNotContain("<frame tileid=\"1\"");
        AnimationEditorHarness.ReadSaved(achx).AnimationChains.Sum(c => c.Frames.Count).ShouldBe(cutFrame ? 2 : 3);
    }

    [AvaloniaFact]
    public async Task Tsx_PastingAShapeCutFromAnAchx_LeavesTheShapeInTheAchx()
    {
        using AnimationEditorHarness editor = new AnimationEditorHarness();
        AnimationChainSave tsxChain = await OpenTsxAsync(editor);
        editor.Expand(tsxChain);
        string achx = editor.WriteAchx("hero.achx", WalkWithAShape("Hit", (0, 0, 16, 16)));
        await editor.OpenAsync(achx);
        AnimationChainSave walk = editor.ChainNamed("Walk");
        editor.Expand(walk);
        editor.Expand(walk.Frames[0]);

        CutAndPaste(editor, walk.Frames[0].ShapesSave!.Shapes[0], "Heroes.tsx", () => tsxChain.Frames[0]);

        AnimationEditorHarness.ReadSaved(achx).AnimationChains.Single().Frames.Single()
            .ShapesSave!.AARectSaves.Single().Name.ShouldBe("Hit");
        editor.Services.PendingCutState.IsActive.ShouldBeTrue("the cut can still be pasted where it fits");
    }

    [AvaloniaFact]
    public async Task Tsx_PastingAChainWithAShapeCutFromAnAchx_SaysTheShapeWasNotSaved()
    {
        using AnimationEditorHarness editor = new AnimationEditorHarness();
        AnimationChainSave tsxChain = await OpenTsxAsync(editor);
        string achx = editor.WriteAchx("hero.achx", WalkWithAShape("Hit", (32, 32, 16, 16)));
        await editor.OpenAsync(achx);

        CutAndPaste(editor, editor.ChainNamed("Walk"), "Heroes.tsx", () => tsxChain);

        File.ReadAllText(Path.Combine(editor.ProjectFolder, "Heroes.tsx")).ShouldContain("<tile id=\"10\">");
        editor.ProblemText.ShouldNotBeNull().ShouldContain("collision shape");
    }

    public static TheoryData<string, Action<AnimationChainSave>, bool> WhatATsxCannotStore => new()
    {
        { "other texture", chain => chain.Frames[0].TextureName = "other.png", false },
        { "another sheet of the same name", chain => chain.Frames[0].TextureName = "sub/Heroes.png", false },
        { "off the tile grid", chain => chain.Frames[0].LeftCoordinate += 1, false },
        { "a tile another animation owns", chain => (chain.Frames[0].LeftCoordinate, chain.Frames[0].RightCoordinate,
            chain.Frames[0].TopCoordinate, chain.Frames[0].BottomCoordinate) = (0, 16, 0, 16), false },
        { "no frames", chain => chain.Frames.Clear(), false },
        { "a length that rounds to 0 ms", chain => chain.Frames[0].FrameLength = 0.0004f, true },
        { "keyframe", chain => chain.Frames[0].OffsetInterpolation = "Linear", true },
        { "flip", chain => chain.Frames[0].FlipHorizontal = true, true },
        { "color", chain => chain.Frames[0].Red = 77, true },
        { "event", chain => chain.Frames[0].Events.Add(new FlatRedBall2.Animation.AnimationFrameEvent { Name = "Footstep" }), true },
        { "shape", chain => (chain.Frames[0].ShapesSave = new ShapesSave()).Add(new AARectSave { Name = "Hit", ScaleX = 4, ScaleY = 4 }), true },
    };

    [AvaloniaTheory]
    [MemberData(nameof(WhatATsxCannotStore))]
    public async Task Tsx_PastingACutChainItCannotStoreInFull_LeavesTheChainInItsFile(
        string _, Action<AnimationChainSave> edit, bool tilesAreWritten)
    {
        using AnimationEditorHarness editor = new AnimationEditorHarness();
        AnimationChainSave tsxChain = await OpenTsxAsync(editor);
        string tsx = Path.Combine(editor.ProjectFolder, "Heroes.tsx");
        editor.WritePng("other.png", 64, 64);
        Directory.CreateDirectory(Path.Combine(editor.ProjectFolder, "sub"));
        editor.WritePng("sub/Heroes.png", 64, 64);
        AnimationChainSave walk = AnimationEditorHarness.Chain("Walk", "Heroes.png", (32, 32, 16, 16));
        edit(walk);
        string achx = editor.WriteAchx("hero.achx", walk);
        string achxBefore = File.ReadAllText(achx);
        await editor.OpenAsync(achx);

        CutAndPaste(editor, editor.ChainNamed("Walk"), "Heroes.tsx", () => tsxChain);

        editor.Project.AnimationChains.Count.ShouldBe(2, "it was pasted");
        File.ReadAllText(tsx).Contains("<tile id=\"10\">").ShouldBe(tilesAreWritten);
        File.ReadAllText(achx).ShouldBe(achxBefore);
        if (walk.Frames.Count > 0)
            editor.ProblemText.ShouldNotBeNull().ShouldContain("Saved Heroes.tsx, but not every change applied");
        editor.ClickTab("hero.achx");
        editor.ChainNamed("Walk").ShouldNotBeNull();
    }

    [AvaloniaFact]
    public async Task Tsx_PastingACutFrameItCannotStore_LeavesTheFrameInItsFile()
    {
        using AnimationEditorHarness editor = new AnimationEditorHarness();
        AnimationChainSave tsxChain = await OpenTsxAsync(editor);
        editor.WritePng("other.png", 64, 64);
        string achx = editor.WriteAchx("hero.achx", AnimationEditorHarness.Chain("Walk", "other.png", (0, 0, 16, 16)));
        await editor.OpenAsync(achx);
        AnimationChainSave walk = editor.ChainNamed("Walk");
        editor.Expand(walk);

        CutAndPaste(editor, walk.Frames[0], "Heroes.tsx", () => tsxChain);

        tsxChain.Frames.Count.ShouldBe(3);
        AnimationEditorHarness.ReadSaved(achx).AnimationChains.Single().Frames.Count.ShouldBe(1);
    }

    [AvaloniaFact]
    public async Task Tsx_PastingACutChainItStoresInFull_MovesIt_EvenWhenAnotherAnimationIsNotSaved()
    {
        using AnimationEditorHarness editor = new AnimationEditorHarness();
        AnimationChainSave tsxChain = await OpenTsxAsync(editor);
        tsxChain.Loop = false;
        string achx = editor.WriteAchx("hero.achx", AnimationEditorHarness.Chain("Walk", "Heroes.png", (32, 32, 16, 16)));
        await editor.OpenAsync(achx);

        CutAndPaste(editor, editor.ChainNamed("Walk"), "Heroes.tsx", () => tsxChain);

        File.ReadAllText(Path.Combine(editor.ProjectFolder, "Heroes.tsx")).ShouldContain("<tile id=\"10\">");
        AnimationEditorHarness.ReadSaved(achx).AnimationChains.ShouldBeEmpty();
    }

    [AvaloniaFact]
    public async Task Tsx_WarningFromTheSaveOfABackgroundTab_NamesTheTileset()
    {
        using AnimationEditorHarness editor = new AnimationEditorHarness();
        AnimationChainSave tsxChain = await OpenTsxAsync(editor);
        tsxChain.Loop = false;
        string achx = editor.WriteAchx("hero.achx", AnimationEditorHarness.Chain("Walk", "Heroes.png", (0, 0, 16, 16)));
        await editor.OpenAsync(achx);
        editor.ClickTab("Heroes.tsx");
        editor.Expand(tsxChain);

        CutAndPaste(editor, tsxChain.Frames[1], "hero.achx", () => editor.ChainNamed("Walk"));

        editor.ProblemText.ShouldNotBeNull().ShouldContain("Saved Heroes.tsx, but not every change applied");
    }

    [AvaloniaFact]
    public async Task Tsx_FrameLengthEdit_WritesTheDurationBackInMilliseconds()
    {
        using AnimationEditorHarness editor = new AnimationEditorHarness();
        AnimationChainSave chain = await OpenTsxAsync(editor);
        chain.Frames[0].FrameLength.ShouldBe(0.2f);
        editor.Expand(chain);
        editor.ClickRow(chain.Frames[0]);

        editor.TypeFlanker("PropFrameLen", "0.25");

        chain.Frames[0].FrameLength.ShouldBe(0.25f);
        File.ReadAllText(Path.Combine(editor.ProjectFolder, "Heroes.tsx")).ShouldContain("duration=\"250\"");
    }

    [AvaloniaFact]
    public async Task Tsx_WithWangsets_OpensAndKeepsThemWhenAnAnimationIsEdited()
    {
        using AnimationEditorHarness editor = new AnimationEditorHarness();
        editor.WritePng("Heroes.png", 64, 64);
        string tsx = Path.Combine(editor.ProjectFolder, "Heroes.tsx");
        string wangsets =
            " <wangsets>\n" +
            "  <wangset name=\"CollisionSet\" type=\"mixed\" tile=\"-1\">\n" +
            "   <wangcolor name=\"SolidCollision\" color=\"#ff0000\" tile=\"-1\" probability=\"1\"/>\n" +
            "   <wangtile tileid=\"0\" wangid=\"1,1,1,1,1,1,1,1\"/>\n" +
            "  </wangset>\n" +
            " </wangsets>\n";
        File.WriteAllText(tsx, TsxXml.ReplaceLineEndings("\n").Replace("</tileset>", wangsets + "</tileset>"));

        await editor.OpenAsync(tsx);
        editor.Services.ProjectManager.IsNativeTsxProject.ShouldBeTrue();
        AnimationChainSave chain = editor.Project.AnimationChains.Single();
        editor.Expand(chain);
        editor.ClickRow(chain.Frames[0]);
        editor.TypeFlanker("PropFrameLen", "0.25");

        string saved = File.ReadAllText(tsx);
        saved.ShouldContain("duration=\"250\"");
        saved.ShouldContain(wangsets.TrimEnd('\n'));
    }

    [AvaloniaFact]
    public async Task Tsx_GridCannotBeTurnedOff_AndInspectorHidesAchxOnlySections()
    {
        using AnimationEditorHarness editor = new AnimationEditorHarness();
        AnimationChainSave chain = await OpenTsxAsync(editor);
        editor.ClickRow(chain);
        ToggleButton grid = editor.Control<ToggleButton>("SnapToGridCheck");
        grid.IsChecked.ShouldBe(true);

        editor.Click(grid);

        grid.IsChecked.ShouldBe(true, "a tileset's grid is its tile size and cannot be turned off");
        editor.Control<Control>("PropChainTsxOwnerSection").IsVisible.ShouldBeTrue();
        editor.Control<CheckBox>("PropChainLoop").IsEnabled.ShouldBeFalse();
        editor.Control<CheckBox>("PropChainPingPong").IsEnabled.ShouldBeFalse();
        editor.Control<ToggleButton>("ReverseToggle").IsEnabled.ShouldBeFalse();
        editor.Expand(chain);
        editor.ClickRow(chain.Frames[0]);
        editor.Control<Control>("PropTransformSection").IsVisible.ShouldBeFalse();
        editor.Control<Control>("PropColorSection").IsVisible.ShouldBeFalse();
        editor.PixelRectOf(chain.Frames[0]).ShouldBe((0, 0, 16, 16));
        editor.PixelRectOf(chain.Frames[1]).ShouldBe((16, 0, 16, 16));
    }

    [AvaloniaFact]
    public async Task Tsx_ResizingOneFrame_GivesEveryFrameOfTheChainTheSameFootprint()
    {
        using AnimationEditorHarness editor = new AnimationEditorHarness();
        AnimationChainSave chain = await OpenTsxAsync(editor);
        editor.Expand(chain);
        editor.ClickRow(chain.Frames[0]);

        editor.TypeNumber("PropFrameSizeW", "32");

        editor.PixelRectOf(chain.Frames[0]).Width.ShouldBe(32);
        editor.PixelRectOf(chain.Frames[1]).Width.ShouldBe(32, "a tileset animation has one footprint for all its frames");
        editor.Press(Key.Z, RawInputModifiers.Control);
        editor.PixelRectOf(chain.Frames[1]).Width.ShouldBe(16, "and one undo restores all of them");
    }

    [AvaloniaFact]
    public async Task Tsx_TypingAFreeOwnerTile_MovesTheAnimationToThatTile()
    {
        using AnimationEditorHarness editor = new AnimationEditorHarness();
        AnimationChainSave chain = await OpenTsxAsync(editor);
        editor.ClickRow(chain);
        editor.Services.ProjectManager.GetTsxOwnerTileId(chain).ShouldBe(0u);

        editor.TypeNumber("PropChainPlacedTile", "5");

        editor.Control<Control>("PropChainTsxOwnerError").IsVisible.ShouldBeFalse();
        editor.Services.ProjectManager.GetTsxOwnerTileId(chain).ShouldBe(5u);
        File.ReadAllText(Path.Combine(editor.ProjectFolder, "Heroes.tsx")).ShouldContain("<tile id=\"5\">");
        editor.Press(Key.Z, RawInputModifiers.Control);
        editor.Services.ProjectManager.GetTsxOwnerTileId(chain).ShouldBe(0u);
    }
}
