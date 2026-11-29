using AnimationEditor.App.Controls;
using AnimationEditor.Core.CommandsAndState;
using AnimationEditor.Core.CommandsAndState.Commands;
using AnimationEditor.App.Models;
using AnimationEditor.Core.Models;
using AnimationEditor.Core.Paths;
using AnimationEditor.Core.Rendering;
using AnimationEditor.Core.ViewModels;
using AnimationEditor.Views.Controls;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FlatRedBall2.AnimationEditorCommon;
using SkiaSharp;

namespace AnimationEditor.App.Tests.Dogfood;

/// <summary>
/// The real <see cref="MainWindow"/> on a fresh service graph, driven the way a user drives it:
/// pointer and key input into a headless window (nothing reaches the desktop), dialogs answered
/// by a script, and results read back from the tree, the controls, the undo history, the
/// notification overlay and the saved <c>.achx</c>. Projects live in a temp folder that goes
/// away on dispose; settings go to the graph's own temp root, never the developer's.
/// </summary>
internal sealed class AnimationEditorHarness : IDisposable
{
    /// <param name="settingsRoot">
    /// Where the editor's per-user settings go for this run; a second harness given the same
    /// root starts the way a restarted editor would. Defaults to a fresh temp folder.
    /// </param>
    /// <param name="recoveryFilePath">
    /// Where the crash-recovery file for an unsaved document lives; give a second harness the
    /// file a first one left behind to start the way the editor does after a crash. Defaults to
    /// a fresh temp file.
    /// </param>
    /// <param name="commandModifier">
    /// The platform command modifier the window is built with; <see cref="CommandModifier.Meta"/>
    /// runs the scenario as macOS would. Defaults to Ctrl.
    /// </param>
    public AnimationEditorHarness(string? settingsRoot = null, string? recoveryFilePath = null, CommandModifier? commandModifier = null)
    {
        Services = settingsRoot is null ? new TestServices() : new TestServices { SettingsRoot = settingsRoot };
        if (recoveryFilePath != null)
        {
            Services.IoManager.RecoveryFilePath = recoveryFilePath;
        }
        Services.ProjectManager.AnimationChainListSave = new AnimationChainListSave { CoordinateType = TextureCoordinateType.Pixel };
        Services.ProjectManager.FileName = null;
        ProjectFolder = Path.Combine(Path.GetTempPath(), "AnimationEditorDogfood", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(ProjectFolder);

        Dialogs = new ScriptedDialogs();
        Services.EditorDialogHost = Dialogs;
        Window = Services.CreateMainWindow(commandModifier: commandModifier);
        Window.Width = 1280;
        Window.Height = 800;
        Window.Show();
        Layout();

        // The window's constructor wires the production dialogs onto these seams, so the script
        // has to go on after construction or it is silently replaced.
        Services.AppCommands.ConfirmAsync = Dialogs.ConfirmAsync;
        Services.AppCommands.PromptStringAsync = Dialogs.PromptStringAsync;
        Services.AppCommands.FileDialogService = Dialogs;
        Window.ShowSaveDiscardCancelDialogAsync = Dialogs.SaveDiscardCancelAsync;
        Services.ApplicationEvents.AchxReloadedFromDisk += path => HotReloads.Add(path);
    }

    public TestServices Services { get; }

    /// <summary>
    /// Every file the hot-reload watcher reloaded from disk, in order. A reload swaps in a freshly
    /// parsed project and clears undo, so a model reference captured before it goes stale; assert
    /// this is empty when a scenario only ever edits through the editor.
    /// </summary>
    public List<string> HotReloads { get; } = new List<string>();

    public MainWindow Window { get; }

    /// <summary>The scripted dialogs; queue an answer before the gesture that opens one.</summary>
    public ScriptedDialogs Dialogs { get; }

    /// <summary>The temp folder fixture files are written to and projects are opened from.</summary>
    public string ProjectFolder { get; }

    /// <summary>The project the editor currently edits.</summary>
    public AnimationChainListSave Project =>
        Services.ProjectManager.AnimationChainListSave ?? throw new InvalidOperationException("The editor has no project.");

    public UndoManager UndoManager => Services.UndoManager;

    /// <summary>Undo history descriptions, most recent first.</summary>
    public List<string> UndoLabels => UndoManager.UndoHistory.Select(command => command.Description).ToList();

    public TreeView AnimTree => Window.AnimTree;

    /// <summary>The ANIMATIONS tree's search box. Its parts are reached through it because it has its own namescope.</summary>
    public SearchToggleBox AnimSearch => Control<SearchToggleBox>("AnimSearchBox");

    public WireframeControl Wireframe => Control<WireframeControl>("WireframeCtrl");

    public PreviewControl Preview => Control<PreviewControl>("PreviewCtrl");

    public EditorNotificationOverlay Notifications => Control<EditorNotificationOverlay>("Notifications");

    /// <summary>The PROBLEM banner's text (top-centre) while it shows, else null.</summary>
    public string? ProblemText =>
        Notifications.ErrorBanner.IsVisible ? Notifications.ErrorBannerText.Text : null;

    /// <summary>The INFO toast's text (top-right) while it shows, else null.</summary>
    public string? InfoText => Notifications.ToastPanel.IsVisible ? Notifications.ToastMessage.Text : null;

    /// <summary>The "… deleted" toast's text while it shows, else null.</summary>
    public string? DeletedToastText => Notifications.ItemDeletedToastPanel.IsVisible ? Notifications.ItemDeletedToastLabel.Text : null;

    /// <summary>The window title's file part as the title bar shows it, "" while it shows none.</summary>
    public string TitleFileName => Control<TextBlock>("TitleFileName") is { IsVisible: true, Text: { } name } ? name : "";

    public TabManager Tabs =>
        (TabManager)typeof(MainWindow).GetField("_tabManager", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(Window)!;

    /// <summary>
    /// Chain headers the tree shows after the search filter. A filtered-out row is hidden, not
    /// removed, and a selected row stays visible whatever the filter says (the row binds
    /// IsVisible to PinnedVisible || IsSelected), so Delete never acts on something unseen.
    /// </summary>
    public List<string> VisibleChainHeaders =>
        Nodes.Where(node => node.IsChainNode && (node.PinnedVisible || AnimTree.SelectedItems.Contains(node)))
            .Select(node => node.Header).ToList();

    /// <summary>Every node in the tree, depth first.</summary>
    public IEnumerable<TreeNodeVm> Nodes => Flatten(AnimTree.ItemsSource?.OfType<TreeNodeVm>() ?? Enumerable.Empty<TreeNodeVm>());

    /// <summary>
    /// The control named <paramref name="name"/>. Falls back to a visual-tree search for controls the
    /// window builds in code (the polygon vertex rows), which are not in the XAML name scope.
    /// </summary>
    public T Control<T>(string name) where T : Control =>
        Window.FindControl<T>(name)
        ?? Window.GetVisualDescendants().OfType<T>().FirstOrDefault(control => control.Name == name)
        ?? throw new InvalidOperationException($"The window has no control named {name}.");

    #region Project fixtures

    /// <summary>Writes a solid PNG into <see cref="ProjectFolder"/> and returns its path.</summary>
    public string WritePng(string name, int width, int height, SKColor? color = null)
    {
        string path = Path.Combine(ProjectFolder, name);
        using SKBitmap bitmap = new SKBitmap(width, height);
        bitmap.Erase(color ?? SKColors.CornflowerBlue);
        using SKData data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    /// <summary>Writes a transparent PNG with one opaque rectangle (x, y, width, height), for the magic wand.</summary>
    public string WritePngWithBlob(string name, int width, int height, (int X, int Y, int Width, int Height) blob)
    {
        string path = Path.Combine(ProjectFolder, name);
        using SKBitmap bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        bitmap.Erase(SKColors.Transparent);
        using (SKCanvas canvas = new SKCanvas(bitmap))
        using (SKPaint paint = new SKPaint { Color = SKColors.OrangeRed })
        {
            canvas.DrawRect(new SKRect(blob.X, blob.Y, blob.X + blob.Width, blob.Y + blob.Height), paint);
        }
        using SKData data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    /// <summary>
    /// Writes a pixel-coordinate <c>.achx</c> into <see cref="ProjectFolder"/> and returns its path.
    /// Pixel coordinates keep the real open path from asking about a UV conversion.
    /// </summary>
    public string WriteAchx(string name, params AnimationChainSave[] chains)
    {
        string path = Path.Combine(ProjectFolder, name);
        AnimationChainListSave list = new AnimationChainListSave { CoordinateType = TextureCoordinateType.Pixel };
        list.AnimationChains.AddRange(chains);
        list.Save(path);
        return path;
    }

    /// <summary>
    /// Like <see cref="WriteAchx(string, AnimationChainSave[])"/> for a file in <paramref name="unit"/>: every frame length
    /// built in seconds (as <see cref="Chain"/> does) is converted to that unit (0.1 becomes 100 for Millisecond).
    /// </summary>
    public string WriteAchx(string name, TimeMeasurementUnit unit, params AnimationChainSave[] chains)
    {
        string path = Path.Combine(ProjectFolder, name);
        AnimationChainListSave list = new AnimationChainListSave { CoordinateType = TextureCoordinateType.Pixel, TimeMeasurementUnit = unit };
        foreach (AnimationChainSave chain in chains)
        {
            foreach (AnimationFrameSave frame in chain.Frames)
            {
                if (unit == TimeMeasurementUnit.Millisecond && frame.FrameLength < 1f)
                {
                    frame.FrameLength *= 1000f;
                }
            }
        }
        list.AnimationChains.AddRange(chains);
        list.Save(path);
        return path;
    }

    /// <summary>Writes a <c>.seqj</c> holding one empty sequence per name, in order.</summary>
    public string WriteSeqj(string name, params string[] sequenceNames)
    {
        string path = Path.Combine(ProjectFolder, name);
        SequenceListSave save = new SequenceListSave();
        save.Sequences.AddRange(sequenceNames.Select(sequenceName => new SequenceSave { Name = sequenceName }));
        save.Save(path);
        return path;
    }

    /// <summary>The names the sequence tab's list shows, in order.</summary>
    public List<string> SequenceNames =>
        Control<ListBox>("SequenceList").Items.OfType<AnimationEditor.App.Models.SequenceListItem>().Select(item => item.Name).ToList();

    /// <summary>
    /// A chain whose frames are pixel rectangles (x, y, width, height) on <paramref name="texture"/>,
    /// for <see cref="WriteAchx"/>. Once opened, the editor holds the coordinates as UV (0..1) in
    /// memory and converts back to pixels when it saves.
    /// </summary>
    public static AnimationChainSave Chain(string name, string texture, params (int X, int Y, int Width, int Height)[] frames)
    {
        AnimationChainSave chain = new AnimationChainSave { Name = name };
        foreach ((int x, int y, int width, int height) in frames)
        {
            chain.Frames.Add(new AnimationFrameSave
            {
                TextureName = texture,
                FrameLength = 0.1f,
                LeftCoordinate = x,
                TopCoordinate = y,
                RightCoordinate = x + width,
                BottomCoordinate = y + height,
            });
        }
        return chain;
    }

    /// <summary>Opens <paramref name="path"/> through the editor's real load path, as File &gt; Open would.</summary>
    public async Task OpenAsync(string path)
    {
        await Window.OpenFileAsTab(path);
        Layout();
        Dialogs.ThrowIfUnanswered();
    }

    /// <summary>Opens <paramref name="folder"/> (default <see cref="ProjectFolder"/>) through File &gt; Open Project Folder… with the folder picker answered.</summary>
    public async Task OpenProjectFolderAsync(string? folder = null)
    {
        folder ??= ProjectFolder;
        Dialogs.AnswerNextFolder(folder);
        ClickMenu("MenuOpenProjectFolder");
        await WaitUntilAsync(() => Services.ProjectManager.ProjectFolderPath == folder, TimeSpan.FromSeconds(5));
        Layout();
    }

    /// <summary>Opens <paramref name="path"/> as a PNG viewer tab, as a Files panel double-click does, and waits for it to load.</summary>
    public async Task OpenPngTabAsync(string path)
    {
        Window.OpenPngAsTab(path);
        await Window.WhenPngTabLoaded();
        Layout();
    }

    /// <summary>Reads a saved project back from disk.</summary>
    public static AnimationChainListSave ReadSaved(string path) => AnimationChainListSave.FromFile(path);

    /// <summary>
    /// The loaded chain named <paramref name="name"/>. Opening a file loads fresh objects, so a
    /// fixture's own instances are not the ones the tree shows; look the loaded ones up here.
    /// </summary>
    public AnimationChainSave ChainNamed(string name) =>
        Project.AnimationChains.FirstOrDefault(chain => chain.Name == name)
        ?? throw new InvalidOperationException($"The project has no chain named {name}; it has [{string.Join(", ", Project.AnimationChains.Select(chain => chain.Name))}].");

    #endregion

    #region Tree

    public TreeNodeVm NodeFor(object data) =>
        Nodes.FirstOrDefault(node => ReferenceEquals(node.Data, data))
        ?? throw new InvalidOperationException($"The tree has no node for {Describe(data)}; it shows [{string.Join(", ", Nodes.Select(node => node.Header))}].");

    /// <summary>
    /// The realized row showing <paramref name="data"/>, scrolled into view first the way a user
    /// would scroll to it; its parents must be expanded.
    /// </summary>
    public TreeViewItem RowFor(object data)
    {
        Layout();
        TreeViewItem row = AnimTree.GetVisualDescendants().OfType<TreeViewItem>()
            .FirstOrDefault(candidate => candidate.DataContext is TreeNodeVm node && ReferenceEquals(node.Data, data))
            ?? throw new InvalidOperationException($"No tree row is realized for {Describe(data)}; expand its parent first. The tree shows [{string.Join(", ", Nodes.Select(node => node.Header))}] and {(Nodes.Any(node => ReferenceEquals(node.Data, data)) ? "has" : "has no")} node for it.");
        // TreeView.ScrollIntoView only knows its top-level items: a frame row a hundred rows down
        // a long chain stayed off screen and the click landed on nothing (the chain kept the
        // selection, so Delete removed the chain). Ask the row itself to scroll into the viewport.
        ScrollIntoView(row);
        return row;
    }

    /// <summary>
    /// Scrolls <paramref name="control"/> into its viewport and settles layout and hit-testing.
    /// The scroll offset from <see cref="Visual.BringIntoView()"/> lands during the first pass, so
    /// one <see cref="Layout"/> leaves the composition tree a tick behind: the control's bounds
    /// report the scrolled position while pointer hit-tests still see the old content there.
    /// </summary>
    public void ScrollIntoView(Control control)
    {
        control.BringIntoView();
        Layout();
        Layout();
    }

    /// <summary>
    /// The middle of the row's header label, which is inside the row's own header even when the
    /// row is expanded and its bounds span the children too.
    /// </summary>
    public Point RowHeaderPoint(object data)
    {
        TreeViewItem row = RowFor(data);
        TextBlock label = row.GetVisualDescendants().OfType<TextBlock>()
            .FirstOrDefault(block => block.Name == "RowHeaderLabel" && ReferenceEquals(block.DataContext, row.DataContext))
            ?? throw new InvalidOperationException($"The row for {Describe(data)} has no header label.");
        Point point = CenterOf(label);
        Rect viewport = new Rect(PointIn(AnimTree, 0, 0), AnimTree.Bounds.Size);
        if (!viewport.Contains(point))
        {
            throw new InvalidOperationException($"The row for {Describe(data)} is at {point}, outside the tree's viewport {viewport}; a click there would land on nothing.");
        }
        return point;
    }

    public void ClickRow(object data, RawInputModifiers modifiers = RawInputModifiers.None) => ClickAt(RowHeaderPoint(data), modifiers);

    public void DoubleClickRow(object data) => DoubleClickAt(RowHeaderPoint(data));

    public void RightClickRow(object data) => RightClickAt(RowHeaderPoint(data));

    /// <summary>Expands the row for <paramref name="data"/> by clicking its chevron.</summary>
    public void Expand(object data)
    {
        TreeViewItem row = RowFor(data);
        if (row.IsExpanded)
        {
            return;
        }
        ToggleButton? chevron = row.GetVisualDescendants().OfType<ToggleButton>()
            .FirstOrDefault(button => button.TemplatedParent == row);
        if (chevron is { IsEffectivelyVisible: true } && chevron.Bounds.Width > 0)
        {
            Click(chevron);
        }
        if (!row.IsExpanded)
        {
            throw new InvalidOperationException($"Clicking the chevron did not expand the row for {Describe(data)}.");
        }
    }

    /// <summary>The context menu the last right-click on the tree opened.</summary>
    public ContextMenu TreeMenu =>
        AnimTree.ContextMenu is { IsOpen: true } menu ? menu : throw new InvalidOperationException("The tree's context menu is not open.");

    /// <summary>Headers of the open tree context menu, top level only, separators left out.</summary>
    public List<string> TreeMenuHeaders => TreeMenu.Items.OfType<MenuItem>().Select(item => (string)item.Header!).ToList();

    /// <summary>
    /// Picks an item from the open tree context menu by its header, walking submenus for a longer
    /// <paramref name="path"/> ("Duplicate", "Flip Horizontal"); a click when the popup laid the
    /// item out, else the item's own click event.
    /// </summary>
    public void PickTreeMenuItem(params string[] path) => PickMenuItem(TreeMenu, path);

    /// <summary><see cref="PickTreeMenuItem"/> for any open context menu, e.g. the Project panel's.</summary>
    public void PickMenuItem(ContextMenu menu, params string[] path)
    {
        IEnumerable<object?> items = menu.Items;
        MenuItem? item = null;
        foreach (string header in path)
        {
            item = items.OfType<MenuItem>().FirstOrDefault(candidate => (string?)candidate.Header == header)
                ?? throw new InvalidOperationException($"The menu has no item \"{header}\"; it shows [{string.Join(", ", items.OfType<MenuItem>().Select(candidate => candidate.Header))}].");
            items = item.Items;
        }
        if (item!.IsEffectivelyVisible && item.Bounds.Width > 0)
        {
            Click(item);
        }
        else
        {
            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        }
        menu.Close();
        Layout();
    }

    /// <summary>The token button beside the Inspector number field named <paramref name="fieldName"/> (#2255).</summary>
    public TokenFieldButton TokenButton(string fieldName) =>
        ((Grid)Control<Control>(fieldName).Parent!).Children.OfType<TokenFieldButton>().Single();

    /// <summary>
    /// Clicks the token button of <paramref name="fieldName"/>, which opens its menu, and picks an item by its label,
    /// walking submenus for a longer <paramref name="path"/> ("Shubby", "Eye", "SpreadRight").
    /// </summary>
    public void PickTokenMenuItem(string fieldName, params string[] path)
    {
        TokenFieldButton button = TokenButton(fieldName);
        Click(button);
        MenuFlyout flyout = (MenuFlyout)button.Flyout!;
        IEnumerable<object?> items = flyout.Items;
        MenuItem? item = null;
        foreach (string label in path)
        {
            item = items.OfType<MenuItem>().FirstOrDefault(candidate => (string?)candidate.Tag == label)
                ?? throw new InvalidOperationException($"The token menu has no \"{label}\"; it shows [{string.Join(", ", items.OfType<MenuItem>().Select(candidate => candidate.Tag))}].");
            if (item.Items.Count > 0)
            {
                // Submenus open in their own popup, outside the window's coordinates, as a hover would open them.
                item.IsSubMenuOpen = true;
                Layout();
            }
            items = item.Items;
        }
        if (!item!.IsEnabled) throw new InvalidOperationException($"\"{item.Tag}\" is disabled.");
        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        flyout.Hide();
        Layout();
    }

    /// <summary>The labels of the token menu's top level, opened from <paramref name="fieldName"/>'s button and closed again.</summary>
    public List<string> TokenMenuLabels(string fieldName)
    {
        TokenFieldButton button = TokenButton(fieldName);
        Click(button);
        MenuFlyout flyout = (MenuFlyout)button.Flyout!;
        List<string> labels = flyout.Items.Select(item => item is MenuItem menuItem ? (string)menuItem.Tag! : "---").ToList();
        flyout.Hide();
        Layout();
        return labels;
    }

    /// <summary>A button in the row for <paramref name="data"/> by its tooltip ("Add Frame", "Lock Animation").</summary>
    public Button RowButton(object data, string tooltip)
    {
        TreeViewItem row = RowFor(data);
        return row.GetVisualDescendants().OfType<Button>()
            .FirstOrDefault(button => ToolTip.GetTip(button) as string == tooltip && ReferenceEquals(button.DataContext, row.DataContext))
            ?? throw new InvalidOperationException($"The row for {Describe(data)} has no \"{tooltip}\" button.");
    }

    /// <summary>The inline rename box in the row for <paramref name="data"/>, once it is editing.</summary>
    public TextBox InlineRenameBox(object data)
    {
        TreeViewItem row = RowFor(data);
        return row.GetVisualDescendants().OfType<TextBox>()
            .FirstOrDefault(box => ReferenceEquals(box.DataContext, row.DataContext) && box.IsEffectivelyVisible)
            ?? throw new InvalidOperationException($"The row for {Describe(data)} is not editing its name.");
    }

    /// <summary>
    /// Types <paramref name="text"/> into the one sequence list or timeline name box that is open for editing (what a menu's
    /// Rename… opens in place) and presses Enter. Fails if none is open.
    /// </summary>
    public void TypeIntoOpenSequenceRename(string text)
    {
        InlineRenameBox box = Window.GetVisualDescendants().OfType<InlineRenameBox>().SingleOrDefault(candidate => candidate.IsEditing)
            ?? throw new InvalidOperationException("No name box is open for editing.");
        TypeAndEnter(box, text);
    }

    /// <summary>Rows of the History panel, oldest first, as the panel shows them.</summary>
    public List<string> HistoryRows =>
        (Control<ItemsControl>("HistoryList").ItemsSource?.OfType<HistoryEntryVm>() ?? Enumerable.Empty<HistoryEntryVm>())
        .Select(entry => entry.Description).ToList();

    #endregion

    #region Tabs

    /// <summary>The tab strip entry labelled <paramref name="displayName"/>.</summary>
    public Border TabFor(string displayName)
    {
        Layout();
        StackPanel strip = Control<StackPanel>("TabStrip");
        return strip.Children.OfType<Border>()
            .FirstOrDefault(border => border.GetVisualDescendants().OfType<TextBlock>().Any(label => label.Text == displayName))
            ?? throw new InvalidOperationException($"No tab is labelled {displayName}; the strip shows [{string.Join(", ", TabLabels)}].");
    }

    public List<string> TabLabels =>
        Control<StackPanel>("TabStrip").Children.OfType<Border>()
            .Select(border => border.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault()?.Text ?? "")
            .ToList();

    public void ClickTab(string displayName)
    {
        ScrollIntoView(TabFor(displayName));
        Click(TabFor(displayName).GetVisualDescendants().OfType<TextBlock>().First(label => label.Text == displayName));
        // The switch keeps loading after the click returns; a slow runner otherwise reads it half done.
        if (!WaitUntil(() => Window.WhenTabSwitchSettled().IsCompleted, TimeSpan.FromSeconds(10)))
        {
            throw new InvalidOperationException($"Switching to the {displayName} tab did not finish within 10 seconds.");
        }
    }

    /// <summary>Clicks the ✕ on the tab labelled <paramref name="displayName"/>.</summary>
    public void CloseTab(string displayName)
    {
        ScrollIntoView(TabFor(displayName));
        Click(TabFor(displayName).GetVisualDescendants().OfType<Button>().First(button => button.Content as string == "✕"));
    }

    #endregion

    #region Wireframe

    /// <summary>Where <paramref name="frame"/>'s box is drawn on the wireframe, in window coordinates.</summary>
    public Rect WireframeRectOf(AnimationFrameSave frame)
    {
        Layout();
        (int width, int height) = Wireframe.BitmapSize;
        if (width <= 0 || height <= 0)
        {
            throw new InvalidOperationException("The wireframe has no texture loaded.");
        }
        (float panX, float panY, float zoom) = Wireframe.CameraState;
        (float left, float top, float right, float bottom) = CanvasTransform.TextureRectToScreen(
            frame.LeftCoordinate, frame.TopCoordinate,
            frame.RightCoordinate, frame.BottomCoordinate, panX, panY, zoom);
        Point origin = PointIn(Wireframe, 0, 0);
        return new Rect(origin.X + left, origin.Y + top, right - left, bottom - top);
    }

    /// <summary>The window point over texture pixel (<paramref name="x"/>, <paramref name="y"/>) on the wireframe.</summary>
    public Point WireframePointAt(float x, float y)
    {
        Layout();
        (float panX, float panY, float zoom) = Wireframe.CameraState;
        (float left, float top, _, _) = CanvasTransform.TextureRectToScreen(x, y, x, y, panX, panY, zoom);
        return PointIn(Wireframe, left, top);
    }

    /// <summary>
    /// Window point over entity-space (<paramref name="x"/>, <paramref name="y"/>) in the preview, Y+
    /// up, where shapes are drawn. Derived from the preview's own screen-to-world mapping so it
    /// follows pan and zoom.
    /// </summary>
    public Point PreviewPointAt(float x, float y)
    {
        Layout();
        (float originX, float originY) = Preview.ScreenToWorldForTest(0f, 0f);
        (float oneX, _) = Preview.ScreenToWorldForTest(1f, 1f);
        float zoom = 1f / (oneX - originX);
        float centerX = -originX * zoom;
        float centerY = -originY * zoom;
        float scale = Services.AppState.OffsetMultiplier * zoom;
        return PointIn(Preview, centerX + x * scale, centerY - y * scale);
    }

    /// <summary>The pixel rectangle (x, y, width, height) <paramref name="frame"/> covers on its texture.</summary>
    public (int X, int Y, int Width, int Height) PixelRectOf(AnimationFrameSave frame)
    {
        int left = (int)MathF.Round(frame.LeftCoordinate);
        int top = (int)MathF.Round(frame.TopCoordinate);
        int right = (int)MathF.Round(frame.RightCoordinate);
        int bottom = (int)MathF.Round(frame.BottomCoordinate);
        return (left, top, right - left, bottom - top);
    }

    #endregion

    #region Gestures

    /// <summary>
    /// Clicks a main-menu item by its x:Name ("MenuSave"): opens the menus above it and clicks
    /// the item where the popup laid it out, so toggling and enabling behave as for a user.
    /// </summary>
    public void ClickMenu(string name) => ClickMenu(Control<MenuItem>(name));

    /// <summary>
    /// Opens File &gt; Settings… and picks the Appearance-tab theme radio labeled <paramref name="label"/>
    /// ("Light", "Dark" or "Follow System"), then closes the dialog. Settings builds its own window
    /// rather than going through <see cref="IEditorDialogHost"/>, so it is found among the owned windows.
    /// </summary>
    public void PickSettingsTheme(string label)
    {
        ClickMenu("MenuSettings");
        Window settings = Window.OwnedWindows.Single();
        settings.GetVisualDescendants().OfType<RadioButton>().Single(radio => (string?)radio.Content == label).IsChecked = true;
        Layout();
        settings.Close();
        Layout();
    }

    /// <summary>Opens File &gt; Settings… and returns whether the theme radio labeled <paramref name="label"/> is checked, then closes the dialog.</summary>
    public bool IsSettingsThemeChecked(string label)
    {
        ClickMenu("MenuSettings");
        Window settings = Window.OwnedWindows.Single();
        bool isChecked = settings.GetVisualDescendants().OfType<RadioButton>().Single(radio => (string?)radio.Content == label).IsChecked == true;
        settings.Close();
        Layout();
        return isChecked;
    }

    /// <summary>Clicks <paramref name="item"/> the same way, for menu items built in code (recent files).</summary>
    public void ClickMenu(MenuItem item)
    {
        List<MenuItem> ancestors = new List<MenuItem>();
        for (MenuItem? parent = item.Parent as MenuItem; parent != null; parent = parent.Parent as MenuItem)
        {
            ancestors.Insert(0, parent);
        }
        foreach (MenuItem ancestor in ancestors)
        {
            if (!ancestor.IsSubMenuOpen)
            {
                Click(ancestor);
            }
            if (!ancestor.IsSubMenuOpen)
            {
                ancestor.IsSubMenuOpen = true;
                Layout();
            }
        }
        // Checked with the menus open, as a user sees it: some items refresh their enabled state when their menu opens.
        if (!item.IsEnabled)
        {
            foreach (MenuItem ancestor in ancestors)
            {
                ancestor.IsSubMenuOpen = false;
            }
            throw new InvalidOperationException($"{item.Header} is disabled.");
        }
        if (item.IsEffectivelyVisible && item.Bounds.Width > 0)
        {
            Click(item);
        }
        else
        {
            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        }
        foreach (MenuItem ancestor in ancestors)
        {
            ancestor.IsSubMenuOpen = false;
        }
        // Leave menu mode the way a click does on the desktop: while the root Menu stays open
        // it keeps the keyboard, so the next hotkey (Ctrl+Z after Save As) would be swallowed.
        (ancestors.FirstOrDefault()?.Parent as Menu)?.Close();
        Layout();
        // The tree itself is not focusable, its rows are: give the keyboard back to the selected
        // row (or the window) so the next hotkey is not swallowed by the closed popup's item.
        ListBox sequenceList = Control<ListBox>("SequenceList");
        // On a sequence tab the animation tree is hidden and cannot take the focus; the sequence list is the surface.
        Control target = (sequenceList.IsEffectivelyVisible
                ? sequenceList.ContainerFromIndex(sequenceList.SelectedIndex) as Control ?? sequenceList
                : null)
            ?? AnimTree.GetVisualDescendants().OfType<TreeViewItem>().FirstOrDefault(row => row.IsSelected)
            ?? AnimTree.GetVisualDescendants().OfType<TreeViewItem>().FirstOrDefault()
            ?? (Control)Window;
        target.Focus();
        Layout();
        if (Window.FocusManager?.GetFocusedElement() is MenuItem stuck)
        {
            throw new InvalidOperationException($"Focus is still on the menu item '{stuck.Header}' after the click; hotkeys would be swallowed.");
        }
    }

    /// <summary>
    /// Runs pending dispatcher work, lays the window out, renders a frame so hit-testing sees the
    /// new layout, and fails on an unanswered dialog.
    /// </summary>
    public void Layout()
    {
        Dispatcher.UIThread.RunJobs();
        Window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        // Pointer input is hit-tested against the composition tree, which only updates on a
        // render tick; without this a row realized since the last tick hit-tests as its ancestor.
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
        Dialogs?.ThrowIfUnanswered();
    }

    /// <summary>Fails with the banner's text when the editor showed an error.</summary>
    public void ThrowIfErrorShown()
    {
        Layout();
        if (ProblemText is { } error)
        {
            throw new InvalidOperationException("The editor showed an error: " + error);
        }
    }

    /// <summary>
    /// Lets real time pass with the dispatcher free to run, so <see cref="DispatcherTimer"/>s
    /// (preview playback, smooth zoom, toast auto-hide) tick. The synchronous <see cref="Wait"/>
    /// only pumps queued jobs: under the headless session timers fire only while the test yields.
    /// </summary>
    public async Task WaitAsync(TimeSpan duration)
    {
        System.Diagnostics.Stopwatch stopwatch = System.Diagnostics.Stopwatch.StartNew();
        while (stopwatch.Elapsed < duration)
        {
            await Task.Delay(10);
        }
        Layout();
    }

    /// <summary>Yields to the dispatcher until <paramref name="condition"/> holds or <paramref name="timeout"/> passes; timers tick meanwhile.</summary>
    public async Task<bool> WaitUntilAsync(Func<bool> condition, TimeSpan timeout)
    {
        System.Diagnostics.Stopwatch stopwatch = System.Diagnostics.Stopwatch.StartNew();
        while (!condition() && stopwatch.Elapsed < timeout)
        {
            await Task.Delay(10);
        }
        Layout();
        return condition();
    }

    /// <summary>Lets real time pass while pumping queued dispatcher work; timers do not tick, see <see cref="WaitAsync"/>.</summary>
    public void Wait(TimeSpan duration)
    {
        System.Diagnostics.Stopwatch stopwatch = System.Diagnostics.Stopwatch.StartNew();
        while (stopwatch.Elapsed < duration)
        {
            Thread.Sleep(10);
            Dispatcher.UIThread.RunJobs();
        }
        Layout();
    }

    /// <summary>Pumps the dispatcher until <paramref name="condition"/> holds or <paramref name="timeout"/> passes.</summary>
    public bool WaitUntil(Func<bool> condition, TimeSpan timeout)
    {
        System.Diagnostics.Stopwatch stopwatch = System.Diagnostics.Stopwatch.StartNew();
        while (!condition() && stopwatch.Elapsed < timeout)
        {
            Thread.Sleep(10);
            Dispatcher.UIThread.RunJobs();
        }
        Layout();
        return condition();
    }

    public Point CenterOf(Control control)
    {
        Layout();
        return control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), Window)
            ?? throw new InvalidOperationException($"{control.GetType().Name} is not in the window.");
    }

    /// <summary>A point inside <paramref name="control"/>, offset from its top-left corner.</summary>
    public Point PointIn(Control control, double x, double y)
    {
        Layout();
        return control.TranslatePoint(new Point(x, y), Window)
            ?? throw new InvalidOperationException($"{control.GetType().Name} is not in the window.");
    }

    public void Click(Control control, RawInputModifiers modifiers = RawInputModifiers.None) => ClickAt(CenterOf(control), modifiers);

    // Avalonia reads two presses within a few pixels and half a second as a double-click, and the tree takes a
    // double-click without selecting the row. Deleting a row and clicking the one that moved up into its place
    // is two presses on one spot, so a single click waits out the window instead of racing the clock.
    private const double DoubleClickWindowMilliseconds = 500;
    private const double DoubleClickSlopPixels = 4;
    private Point? _lastClickPoint;
    private readonly System.Diagnostics.Stopwatch _sinceLastClick = new System.Diagnostics.Stopwatch();

    private void OutrunDoubleClickWindow(Point point)
    {
        if (_lastClickPoint is not { } last
            || Math.Abs(last.X - point.X) > DoubleClickSlopPixels || Math.Abs(last.Y - point.Y) > DoubleClickSlopPixels)
        {
            return;
        }
        // The pointer waits outside the window: parked on a control for half a second it would raise that
        // control's tooltip, which then covers whatever the test clicks next.
        Window.MouseMove(new Point(-50, -50), RawInputModifiers.None);
        TimeSpan window = TimeSpan.FromMilliseconds(DoubleClickWindowMilliseconds + 100);
        WaitUntil(() => _sinceLastClick.Elapsed > window, window);
    }

    private void RememberClick(Point point)
    {
        _lastClickPoint = point;
        _sinceLastClick.Restart();
    }

    public void ClickAt(Point point, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        OutrunDoubleClickWindow(point);
        PressAndRelease(point, modifiers);
    }

    /// <summary>
    /// Clicks <paramref name="control"/> without waiting out the double-click window, as a user mashing a button does:
    /// the presses after the first count as part of a double-click.
    /// </summary>
    public void ClickRapidly(Control control) => PressAndRelease(CenterOf(control), RawInputModifiers.None);

    private void PressAndRelease(Point point, RawInputModifiers modifiers)
    {
        Window.MouseMove(point, modifiers);
        Window.MouseDown(point, MouseButton.Left, modifiers);
        Window.MouseUp(point, MouseButton.Left, modifiers);
        RememberClick(point);
        Layout();
    }

    /// <summary>Two clicks at <paramref name="point"/> inside the double-click window.</summary>
    public void DoubleClickAt(Point point)
    {
        Window.MouseMove(point, RawInputModifiers.None);
        Window.MouseDown(point, MouseButton.Left, RawInputModifiers.None);
        Window.MouseUp(point, MouseButton.Left, RawInputModifiers.None);
        Window.MouseDown(point, MouseButton.Left, RawInputModifiers.None);
        Window.MouseUp(point, MouseButton.Left, RawInputModifiers.None);
        RememberClick(point);
        Layout();
    }

    public void RightClick(Control control) => RightClickAt(CenterOf(control));

    public void RightClickAt(Point point)
    {
        Window.MouseMove(point, RawInputModifiers.None);
        Window.MouseDown(point, MouseButton.Right, RawInputModifiers.None);
        Window.MouseUp(point, MouseButton.Right, RawInputModifiers.None);
        Layout();
    }

    public void Hover(Point point)
    {
        Window.MouseMove(point, RawInputModifiers.None);
        Layout();
    }

    /// <summary>Presses the left button at <paramref name="from"/>, moves through a few points to <paramref name="to"/>, and releases.</summary>
    public void Drag(Point from, Point to, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        Window.MouseMove(from, modifiers);
        Window.MouseDown(from, MouseButton.Left, modifiers);
        // Work a press posts (a rename committing on the focus loss) runs before the first move, as it does on the desktop.
        Dispatcher.UIThread.RunJobs();
        for (int step = 1; step <= 4; step++)
        {
            double t = step / 4.0;
            Window.MouseMove(new Point(from.X + (to.X - from.X) * t, from.Y + (to.Y - from.Y) * t), modifiers | RawInputModifiers.LeftMouseButton);
        }
        Window.MouseUp(to, MouseButton.Left, modifiers);
        Layout();
    }

    /// <summary>Presses at <paramref name="from"/> and moves to <paramref name="to"/>, leaving the button down. Finish with <see cref="DragMove"/> and <see cref="DragRelease"/>.</summary>
    public void DragHold(Point from, Point to, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        Window.MouseMove(from, modifiers);
        Window.MouseDown(from, MouseButton.Left, modifiers);
        Dispatcher.UIThread.RunJobs();
        for (int step = 1; step <= 4; step++)
        {
            double t = step / 4.0;
            Window.MouseMove(new Point(from.X + (to.X - from.X) * t, from.Y + (to.Y - from.Y) * t), modifiers | RawInputModifiers.LeftMouseButton);
        }
        Layout();
    }

    /// <summary>Presses the middle button at <paramref name="from"/> and moves to <paramref name="to"/>, leaving it down. Finish with <see cref="MiddleDragMove"/> and <see cref="MiddleRelease"/>.</summary>
    public void MiddleDragHold(Point from, Point to)
    {
        Window.MouseMove(from, RawInputModifiers.None);
        Window.MouseDown(from, MouseButton.Middle, RawInputModifiers.None);
        for (int step = 1; step <= 4; step++)
        {
            double t = step / 4.0;
            Window.MouseMove(new Point(from.X + (to.X - from.X) * t, from.Y + (to.Y - from.Y) * t), RawInputModifiers.MiddleMouseButton);
        }
        Layout();
    }

    /// <summary>Moves the held middle button to <paramref name="to"/>.</summary>
    public void MiddleDragMove(Point to)
    {
        Window.MouseMove(to, RawInputModifiers.MiddleMouseButton);
        Layout();
    }

    /// <summary>Releases the middle button at <paramref name="to"/>.</summary>
    public void MiddleRelease(Point to)
    {
        Window.MouseUp(to, MouseButton.Middle, RawInputModifiers.None);
        Layout();
    }

    /// <summary>Presses the middle button at <paramref name="from"/>, moves through a few points to <paramref name="to"/>, and releases.</summary>
    public void MiddleDrag(Point from, Point to)
    {
        MiddleDragHold(from, to);
        MiddleRelease(to);
    }

    /// <summary>Moves the held button to <paramref name="to"/>.</summary>
    public void DragMove(Point to, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        Window.MouseMove(to, modifiers | RawInputModifiers.LeftMouseButton);
        Layout();
    }

    /// <summary>Releases the held button at <paramref name="to"/>.</summary>
    public void DragRelease(Point to, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        Window.MouseUp(to, MouseButton.Left, modifiers);
        Layout();
    }

    public void Wheel(Point point, double delta, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        Window.MouseMove(point, modifiers);
        Window.MouseWheel(point, new Vector(0, delta), modifiers);
        Layout();
    }

    /// <summary>A wheel event with a horizontal component too, as a touchpad's two-finger scroll sends.</summary>
    public void Scroll(Point point, Vector delta, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        Window.MouseMove(point, modifiers);
        Window.MouseWheel(point, delta, modifiers);
        Layout();
    }

    public void Press(Key key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        Window.KeyPress(key, modifiers, PhysicalKey.None, null);
        Window.KeyRelease(key, modifiers, PhysicalKey.None, null);
        Layout();
    }

    /// <summary>Holds <paramref name="key"/> down so it repeats <paramref name="repeats"/> times, then releases it, as a held arrow key does.</summary>
    public void HoldKey(Key key, int repeats, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        for (int repeat = 0; repeat < repeats; repeat++)
        {
            Window.KeyPress(key, modifiers, PhysicalKey.None, null);
        }
        Window.KeyRelease(key, modifiers, PhysicalKey.None, null);
        Layout();
    }

    /// <summary>Types <paramref name="text"/> into whatever has keyboard focus.</summary>
    public void Type(string text)
    {
        Window.KeyTextInput(text);
        Layout();
    }

    /// <summary>Focuses <paramref name="box"/>, replaces its text by typing, and presses
    /// <paramref name="commitKey"/> (Enter, or Tab to leave the box).</summary>
    public void TypeAndEnter(TextBox box, string text, Key commitKey = Key.Enter, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        box.Focus();
        Layout();
        box.SelectAll();
        Window.KeyTextInput(text);
        Press(commitKey, modifiers);
    }

    /// <summary>
    /// Types a value into the inspector's <see cref="NumericUpDown"/> named <paramref name="name"/>
    /// ("PropFramePositionX") and commits with Enter, which also seals the coalesced undo entry so the next
    /// value typed is its own step. Focus stays in the box, as it does for a user.
    /// </summary>
    public void TypeNumber(string name, string text, Key commitKey = Key.Enter, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        NumericUpDown input = Control<NumericUpDown>(name);
        if (!input.IsEffectivelyVisible)
        {
            throw new InvalidOperationException($"{name} is not visible; the inspector shows another kind of item.");
        }
        TextBox box = input.GetVisualDescendants().OfType<TextBox>().First();
        TypeAndEnter(box, text, commitKey, modifiers);
    }

    /// <summary>
    /// Scrolls the combo box named <paramref name="name"/> into view, opens it with a click, and clicks its item whose
    /// content is <paramref name="item"/>. The dropdown is its own popup top level, so the item
    /// click goes to that popup rather than the window.
    /// </summary>
    public void PickComboItem(string name, string item) => PickComboItem(Control<ComboBox>(name), item);

    /// <summary>As <see cref="PickComboItem(string, string)"/> for a combo box inside a control with its own name scope, found by the caller.</summary>
    public void PickComboItem(ComboBox combo, string item)
    {
        string name = combo.Name ?? combo.GetType().Name;
        // The inspector scrolls; a user scrolls a field into view before clicking it.
        combo.BringIntoView();
        Layout();
        Click(combo);
        if (!combo.IsDropDownOpen)
        {
            throw new InvalidOperationException($"Clicking {name} did not open its dropdown.");
        }
        ComboBoxItem container = combo.GetRealizedContainers().OfType<ComboBoxItem>()
            .FirstOrDefault(candidate => candidate.Content as string == item)
            ?? throw new InvalidOperationException($"{name} has no item \"{item}\"; it shows [{string.Join(", ", combo.Items.OfType<ComboBoxItem>().Select(candidate => candidate.Content))}].");
        TopLevel popup = TopLevel.GetTopLevel(container)
            ?? throw new InvalidOperationException($"The \"{item}\" item is not in a top level.");
        Point point = container.TranslatePoint(new Point(container.Bounds.Width / 2, container.Bounds.Height / 2), popup)
            ?? throw new InvalidOperationException($"The \"{item}\" item is not in its popup.");
        popup.MouseMove(point, RawInputModifiers.None);
        popup.MouseDown(point, MouseButton.Left, RawInputModifiers.None);
        popup.MouseUp(point, MouseButton.Left, RawInputModifiers.None);
        Layout();
    }

    /// <summary>Types into the text box named <paramref name="name"/> ("PropTextureName") and presses Enter.</summary>
    public void TypeText(string name, string text)
    {
        TypeAndEnter(Control<TextBox>(name), text);
    }

    /// <summary>Types into the flanker numeric field named <paramref name="name"/> ("PropFrameLen", "SpeedInput") and presses Enter.</summary>
    public void TypeFlanker(string name, string text, Key commitKey = Key.Enter, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        FlankerNumericField field = Control<FlankerNumericField>(name);
        if (!field.IsEffectivelyVisible)
        {
            throw new InvalidOperationException($"{name} is not visible; another sidebar tab or item kind is showing.");
        }
        TextBox box = field.GetVisualDescendants().OfType<TextBox>().First();
        TypeAndEnter(box, text, commitKey, modifiers);
    }

    #endregion

    private static IEnumerable<TreeNodeVm> Flatten(IEnumerable<TreeNodeVm> nodes)
    {
        foreach (TreeNodeVm node in nodes)
        {
            yield return node;
            foreach (TreeNodeVm child in Flatten(node.Children))
            {
                yield return child;
            }
        }
    }

    private static string Describe(object data) => data switch
    {
        AnimationChainSave chain => $"chain {chain.Name}",
        AnimationFrameSave frame => $"frame {frame.TextureName} at {frame.LeftCoordinate},{frame.TopCoordinate}",
        AARectSave rect => $"rectangle {rect.Name}",
        CircleSave circle => $"circle {circle.Name}",
        _ => data.GetType().Name,
    };

    public void Dispose()
    {
        try
        {
            Preview.StopPlayback();
        }
        catch
        {
            // The control may already be gone.
        }
        // Not Window.Close(): a scenario may end on a failed .seqj save on purpose, and the window would ask what to do.
        Window.CloseWithoutPrompt();
        Dispatcher.UIThread.RunJobs();
        try
        {
            Directory.Delete(ProjectFolder, recursive: true);
        }
        catch
        {
            // A file watcher may still hold the folder; temp is cleaned up later.
        }
    }
}
