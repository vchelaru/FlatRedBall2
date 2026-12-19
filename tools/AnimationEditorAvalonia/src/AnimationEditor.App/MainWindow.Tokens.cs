using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AnimationEditor.App.Controls;
using AnimationEditor.Core.Tokens;
using AnimationEditor.Views.Controls;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using FlatRedBall2.AnimationEditorCommon;

namespace AnimationEditor.App;

// Design tokens in the Inspector (#2255): a token button beside every number field that a token can set, the
// read-only bound and broken looks, the "Set by" caption under a row, and the notice after a re-bake.
public partial class MainWindow
{
    /// <summary>
    /// One Inspector number field a token can set. <paramref name="Box"/> is a <see cref="NumericUpDown"/> or a
    /// <see cref="FlankerNumericField"/>; <paramref name="Row"/> is the wrapping row or label grid the caption goes under.
    /// <paramref name="HasKeyframeLook"/> fields get their read-only state from the keyframe refresh, which runs first.
    /// </summary>
    private sealed record TokenField(Control Box, string Axis, string Property, Func<IReadOnlyList<object>> Owners,
        TokenFieldButton Button, Control Row, bool HasKeyframeLook, string? Tip);

    private readonly List<TokenField> _tokenFields = new();
    private readonly Dictionary<Control, StackPanel> _tokenCaptions = new();
    private readonly Dictionary<TokenField, TokenFieldState> _tokenStates = new();

    /// <summary>Opens a token file in the OS's default app; returns an error message, or null. Tests replace it.</summary>
    internal Func<string, string?> OpenInDefaultApp { get; set; } = Services.ShellExplorer.OpenFile;

    private void WireTokenFields()
    {
        IReadOnlyList<object> Frames() => InspectorFrames();
        IReadOnlyList<object> Rects() => InspectorShapes(_selectedState.SelectedRectangles);
        IReadOnlyList<object> Circles() => InspectorShapes(_selectedState.SelectedCircles);
        IReadOnlyList<object> Polygons() => InspectorShapes(_selectedState.SelectedPolygons);
        IReadOnlyList<object> Shapes() => InspectorMixedShapes();

        AddTokenField(PropFrameLen, "Length", "FrameLength", Frames, hasKeyframeLook: false);
        AddTokenField(PropFrameOffsetX, "X", "RelativeX", Frames);
        AddTokenField(PropFrameOffsetY, "Y", "RelativeY", Frames);
        AddTokenField(PropFrameScaleX, "X", "ScaleX", Frames);
        AddTokenField(PropFrameScaleY, "Y", "ScaleY", Frames);
        AddTokenField(PropFrameColorR, "R", "Red", Frames);
        AddTokenField(PropFrameColorG, "G", "Green", Frames);
        AddTokenField(PropFrameColorB, "B", "Blue", Frames);
        AddTokenField(PropFrameColorA, "A", "Alpha", Frames);
        AddTokenField(PropRectOffsetX, "X", "X", Rects);
        AddTokenField(PropRectOffsetY, "Y", "Y", Rects);
        AddTokenField(PropRectSizeX, "Scale X", "ScaleX", Rects, tip: "Scale X: half the width");
        AddTokenField(PropRectSizeY, "Scale Y", "ScaleY", Rects, tip: "Scale Y: half the height");
        AddTokenField(PropCircleOffsetX, "X", "X", Circles);
        AddTokenField(PropCircleOffsetY, "Y", "Y", Circles);
        AddTokenField(PropCircleRadius, "Radius", "Radius", Circles);
        AddTokenField(PropPolygonOffsetX, "X", "X", Polygons);
        AddTokenField(PropPolygonOffsetY, "Y", "Y", Polygons);
        AddTokenField(PropShapesOffsetX, "X", "X", Shapes);
        AddTokenField(PropShapesOffsetY, "Y", "Y", Shapes);

        _appCommands.TokensRebaked += result =>
        {
            if (TokenRebakeNotice.Format(result) is { } notice) ShowInfo(notice);
        };
    }

    // Puts the token button in a column after the field, in the field's own grid.
    private void AddTokenField(Control box, string axis, string property, Func<IReadOnlyList<object>> owners,
        bool hasKeyframeLook = true, string? tip = null)
    {
        var cell = (Grid)box.Parent!;
        cell.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        var button = new TokenFieldButton($"{box.Name}Token", property);
        Grid.SetColumn(button, cell.ColumnDefinitions.Count - 1);
        cell.Children.Add(button);
        if (cell.Parent is WrapPanel) cell.MinWidth += 24;

        var row = cell.Parent is WrapPanel wrap ? (Control)wrap : cell;
        var field = new TokenField(box, axis, property, owners, button, row, hasKeyframeLook, tip);
        _tokenFields.Add(field);
        button.Flyout = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedRight };
        button.MenuOpening += () => FillTokenMenu(field);
    }

    private TokenDocument? CurrentTokenDocument() =>
        _projectManager.AnimationChainListSave is { } save ? new TokenDocument(save, _projectManager.FileName) : null;

    /// <summary>Shows each token field's bound, broken or plain look and the captions; the last step of the Inspector refresh.</summary>
    private void RefreshTokenFields()
    {
        var document = CurrentTokenDocument();
        bool tokensAllowed = document is not null && !_projectManager.IsNativeTsxProject;
        var captions = new Dictionary<Control, List<(TokenField Field, TokenFieldState State)>>();
        foreach (var field in _tokenFields)
        {
            field.Button.IsVisible = tokensAllowed;
            var state = tokensAllowed ? TokenFieldState.For(document!, _appCommands.Tokens, field.Owners(), field.Property) : TokenFieldState.Unbound;
            bool wasLocked = _tokenStates.TryGetValue(field, out var previous) && previous.IsLocked;
            _tokenStates[field] = state;
            ShowTokenLook(field, state, wasLocked);
            if (!captions.TryGetValue(field.Row, out var list)) captions[field.Row] = list = new();
            if (state.IsLocked) list.Add((field, state));
        }
        foreach (var (row, bound) in captions) ShowTokenCaption(row, bound);
    }

    private void ShowTokenLook(TokenField field, TokenFieldState state, bool wasLocked)
    {
        var lead = field.Tip is null ? "" : field.Tip + "\n";
        var tip = state.IsLocked ? $"{lead}{state.Caption}{(state.Error is { } error ? $"\n{error}" : "")}" : $"{lead}Token";
        field.Button.Show(state.Status, tip);
        IBrush? accent = state.Status switch
        {
            TokenFieldStatus.Bound => BrushOf("RefPurple"),
            TokenFieldStatus.Broken => BrushOf("IconWarning"),
            _ => null,
        };
        switch (field.Box)
        {
            case NumericUpDown number:
                if (accent is null) number.ClearValue(BorderBrushProperty);
                else number.BorderBrush = accent;
                if (state.IsLocked)
                {
                    number.IsReadOnly = true;
                    number.AllowSpin = false;
                    number.Foreground = BrushOf("InkMid");
                }
                else
                {
                    number.ClearValue(ForegroundProperty);
                    // A field the keyframe refresh styles already got its editable state this pass.
                    if (wasLocked && !field.HasKeyframeLook)
                    {
                        number.IsReadOnly = false;
                        number.AllowSpin = true;
                    }
                }
                break;
            case FlankerNumericField flanker:
                flanker.IsReadOnly = state.IsLocked;
                flanker.AccentBorder = accent;
                break;
        }
    }

    // One caption per row, one line per bound field: "X  Set by {Boss:Eye.Spread}".
    private void ShowTokenCaption(Control row, List<(TokenField Field, TokenFieldState State)> bound)
    {
        if (!_tokenCaptions.TryGetValue(row, out var caption))
        {
            if (bound.Count == 0) return;
            var parent = (Panel)row.Parent!;
            // One TextBlock per line: a LineBreak inside a wrapping TextBlock never finishes headless layout.
            caption = new StackPanel
            {
                Name = $"{_tokenFields.First(f => f.Row == row).Box.Name}TokenCaption",
                Margin = new Thickness(0, -6, 0, 0), Spacing = 2,
            };
            parent.Children.Insert(parent.Children.IndexOf(row) + 1, caption);
            _tokenCaptions[row] = caption;
        }
        caption.IsVisible = bound.Count > 0;
        caption.Children.Clear();
        foreach (var (field, state) in bound)
        {
            var accent = BrushOf(state.Status == TokenFieldStatus.Broken ? "IconWarning" : "RefPurple");
            caption.Children.Add(new TextBlock
            {
                FontSize = 11, TextWrapping = TextWrapping.Wrap,
                Inlines = new InlineCollection
                {
                    new Run($"{field.Axis}  ") { FontWeight = FontWeight.SemiBold, Foreground = BrushOf("InkMid") },
                    new Run(state.Status == TokenFieldStatus.Broken ? "Missing " : "Set by ") { Foreground = BrushOf("InkMid") },
                    new Run(state.ReferenceText) { Foreground = accent },
                },
            });
        }
    }

    /// <summary>The caption text under a field's row, as the user reads it, a line per bound field; empty when nothing in the row is bound.</summary>
    internal string TokenCaptionText(Control box) =>
        _tokenFields.FirstOrDefault(f => f.Box == box) is { } field && _tokenCaptions.TryGetValue(field.Row, out var caption) && caption.IsVisible
            ? string.Join("\n", caption.Children.OfType<TextBlock>().Select(line => string.Concat(line.Inlines!.OfType<Run>().Select(run => run.Text))))
            : "";

    private IBrush BrushOf(string key) =>
        this.TryFindResource(key, ActualThemeVariant, out var value) switch
        {
            true when value is IBrush brush => brush,
            true when value is Color color => new SolidColorBrush(color),
            _ => Brushes.Gray,
        };

    private void FillTokenMenu(TokenField field)
    {
        var flyout = (MenuFlyout)field.Button.Flyout!;
        flyout.Items.Clear();
        if (CurrentTokenDocument() is not { } document) return;
        var owners = field.Owners();
        var state = TokenFieldState.For(document, _appCommands.Tokens, owners, field.Property);
        foreach (var entry in TokenPicker.Build(document, _appCommands.Tokens, state.IsMixed ? null : state.Reference))
            flyout.Items.Add(TokenMenuItem(entry, field, state));
    }

    private object TokenMenuItem(TokenPickerEntry entry, TokenField field, TokenFieldState state)
    {
        if (entry.Kind == TokenPickerKind.Separator) return new Separator();
        var item = new MenuItem { Tag = entry.Label };
        switch (entry.Kind)
        {
            case TokenPickerKind.NoToken:
                item.Header = entry.Label;
                item.ToggleType = MenuItemToggleType.Radio;
                item.IsChecked = entry.IsChecked;
                item.Click += (_, _) => { if (state.IsLocked) _appCommands.UnbindToken(field.Owners(), field.Property); };
                break;
            case TokenPickerKind.Header:
                item.Header = new TextBlock { Text = entry.Label, FontSize = 11 };
                item.IsEnabled = false;
                break;
            case TokenPickerKind.Token:
                item.Header = TokenRowHeader(entry);
                item.ToggleType = MenuItemToggleType.Radio;
                item.IsChecked = entry.IsChecked;
                item.Click += (_, _) => _appCommands.BindToken(field.Owners(), field.Property, entry.FilePath!, entry.TokenPath!);
                break;
            case TokenPickerKind.Group:
                item.Header = entry.Detail is null ? entry.Label : new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 8,
                    Children =
                    {
                        new TextBlock { Text = entry.Label, VerticalAlignment = VerticalAlignment.Center },
                        new TextBlock { Text = entry.Detail, FontSize = 11, Opacity = 0.6, VerticalAlignment = VerticalAlignment.Center },
                    },
                };
                foreach (var child in entry.Items) item.Items.Add(TokenMenuItem(child, field, state));
                break;
            case TokenPickerKind.OpenFile:
                item.Header = entry.Label;
                item.Click += (_, _) =>
                {
                    if (OpenInDefaultApp(entry.FilePath!) is { } error) ShowProblem(error);
                };
                break;
        }
        return item;
    }

    // "SpreadRight      24" over a grey "$description" line.
    private static Control TokenRowHeader(TokenPickerEntry entry)
    {
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), MinWidth = 200 };
        top.Children.Add(new TextBlock { Text = entry.Label });
        var value = new TextBlock
        {
            Text = entry.Value?.ToString("0.###", CultureInfo.InvariantCulture), Margin = new Thickness(16, 0, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        Grid.SetColumn(value, 1);
        top.Children.Add(value);
        var panel = new StackPanel { Spacing = 1, Children = { top } };
        if (entry.Detail is { } detail) panel.Children.Add(new TextBlock { Text = detail, FontSize = 11, Opacity = 0.6 });
        return panel;
    }
}
