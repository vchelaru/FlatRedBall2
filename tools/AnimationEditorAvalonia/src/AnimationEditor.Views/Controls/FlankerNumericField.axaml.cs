using System;
using System.Globalization;
using AnimationEditor.Core.Utilities;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace AnimationEditor.Views.Controls;

/// <summary>
/// Reusable "[−][value][+]" numeric field (#963): a plain Border/DockPanel/Button+TextBox, the
/// structure GridSize/Speed already got right, extracted so every consumer stops re-copying it
/// (or worse, re-templating <see cref="NumericUpDown"/>'s ButtonSpinner, which nests an extra
/// border around the flanker buttons — the mistake #957's first cut made).
/// </summary>
public partial class FlankerNumericField : UserControl
{
    public static readonly StyledProperty<decimal?> ValueProperty =
        AvaloniaProperty.Register<FlankerNumericField, decimal?>(nameof(Value));

    public decimal? Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public static readonly StyledProperty<decimal> MinimumProperty =
        AvaloniaProperty.Register<FlankerNumericField, decimal>(nameof(Minimum), decimal.MinValue);

    public decimal Minimum
    {
        get => GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public static readonly StyledProperty<decimal> MaximumProperty =
        AvaloniaProperty.Register<FlankerNumericField, decimal>(nameof(Maximum), decimal.MaxValue);

    public decimal Maximum
    {
        get => GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public static readonly StyledProperty<decimal> IncrementProperty =
        AvaloniaProperty.Register<FlankerNumericField, decimal>(nameof(Increment), 1m);

    public decimal Increment
    {
        get => GetValue(IncrementProperty);
        set => SetValue(IncrementProperty, value);
    }

    public static readonly StyledProperty<string> FormatStringProperty =
        AvaloniaProperty.Register<FlankerNumericField, string>(nameof(FormatString), "0.###");

    public string FormatString
    {
        get => GetValue(FormatStringProperty);
        set => SetValue(FormatStringProperty, value);
    }

    /// <summary>Shown in <c>ValueBox</c> when <see cref="Value"/> is null (the multi-select
    /// "mixed value" convention -- see MainWindow's SetValueOrMixed).</summary>
    public static readonly StyledProperty<string?> PlaceholderTextProperty =
        AvaloniaProperty.Register<FlankerNumericField, string?>(nameof(PlaceholderText));

    public string? PlaceholderText
    {
        get => GetValue(PlaceholderTextProperty);
        set => SetValue(PlaceholderTextProperty, value);
    }

    /// <summary>
    /// Shows the value without taking edits: the box is read-only and the -/+ buttons and wheel do nothing. A field
    /// a design token sets uses it, with <see cref="AccentBorder"/> as its border.
    /// </summary>
    public bool IsReadOnly
    {
        get => ValueBox.IsReadOnly;
        set
        {
            ValueBox.IsReadOnly = value;
            MinusBtn.IsEnabled = PlusBtn.IsEnabled = !value;
        }
    }

    /// <summary>The border to draw instead of the usual line, or null for the usual one.</summary>
    public Avalonia.Media.IBrush? AccentBorder
    {
        get => _accentBorder;
        set
        {
            _accentBorder = value;
            // Above the XAML's DynamicResource, so dropping it brings the themed line back.
            _accentBorderValue?.Dispose();
            _accentBorderValue = value is null ? null
                : RootBorder.SetValue(Border.BorderBrushProperty, value, Avalonia.Data.BindingPriority.Animation);
        }
    }

    private Avalonia.Media.IBrush? _accentBorder;
    private IDisposable? _accentBorderValue;

    /// <summary>Raised whenever <see cref="Value"/> changes -- typing+Enter/focus-loss, a +/-
    /// click, or a programmatic assignment (mirrors NumericUpDown.ValueChanged, which fires on
    /// every write regardless of origin; a caller that must ignore programmatic writes already
    /// guards with its own suppress flag around the assignment, e.g. MainWindow's
    /// _suppressPropRefresh around SetValueOrMixed).</summary>
    public event EventHandler? ValueChanged;

    /// <summary>
    /// When true the value is optional: committing a blank box, or Delete/Backspace in a box that is already blank (the
    /// only way to clear a "(mixed)" field), raises <see cref="Cleared"/> instead of restoring the old value. A blank
    /// mixed box left without Delete still changes nothing.
    /// </summary>
    public bool IsClearable { get; set; }

    /// <summary>Raised when the user clears an <see cref="IsClearable"/> field; the owner unsets the value and re-shows it.</summary>
    public event EventHandler? Cleared;

    /// <summary>Matches ThemeStyles.axaml's global <c>Button:disabled</c> Opacity so a disabled
    /// field's uniform fade (see <see cref="OnIsEnabledChanged"/>) reads the same as every other
    /// disabled control in the app.</summary>
    private const double DisabledOpacity = 0.35;

    static FlankerNumericField()
    {
        // Registered once per type (not per instance) -- AvaloniaProperty.Changed is a shared,
        // class-wide observable, so subscribing inside the instance constructor would add one
        // handler per instance created and fire N times once N instances exist.
        ValueProperty.Changed.AddClassHandler<FlankerNumericField>((c, _) => c.OnValueChanged());

        // #1274: an initializer that sets Value before FormatString would otherwise keep showing
        // the default format until the first +/- step.
        FormatStringProperty.Changed.AddClassHandler<FlankerNumericField>(
            (c, _) => c.ValueBox.Text = c.Format(c.Value));

        // #1114: dims the whole field as one unit on disable, in code rather than a
        // Selector="UserControl:disabled" style -- Avalonia type selectors match the exact type,
        // not subclasses, so that selector never matches a UserControl subclass like this one.
        IsEnabledProperty.Changed.AddClassHandler<FlankerNumericField>(
            (c, _) => c.Opacity = c.IsEnabled ? 1.0 : DisabledOpacity);
    }

    public FlankerNumericField()
    {
        InitializeComponent();

        MinusBtn.Click += (_, _) => Step(-1);
        PlusBtn.Click += (_, _) => Step(1);

        ValueBox.LostFocus += (_, _) =>
        {
            Commit();
            // Re-raise on this control so external `control.LostFocus += ...` subscribers (e.g.
            // SealOnLostFocus) keep working -- focus lands on ValueBox, not on this UserControl,
            // so its own inherited LostFocus never fires on its own. LostFocusEvent is declared as
            // RoutedEvent<FocusChangedEventArgs> (not the plain base RoutedEventArgs), so a handler
            // registered via the strongly-typed LostFocus CLR event throws InvalidCastException if
            // raised with a bare RoutedEventArgs instance.
            RaiseEvent(new FocusChangedEventArgs(LostFocusEvent));
        };
        ValueBox.AddHandler(KeyDownEvent, OnValueBoxKeyDown);
        ValueBox.AddHandler(KeyDownEvent, OnValueBoxPreviewKeyDown, RoutingStrategies.Tunnel);
    }

    // #1242: wheel steps the value like NumericUpDown's ButtonSpinner does -- only while focused,
    // so scrolling a panel past an unfocused field doesn't edit it.
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (!IsKeyboardFocusWithin || e.Delta.Y == 0 || IsReadOnly) return;

        // Focus stays in ValueBox, so typed-but-uncommitted text would otherwise be overwritten.
        Commit();
        Step(Math.Sign(e.Delta.Y));
        e.Handled = true;
    }

    // Tunnel, so it sees the key before the TextBox handles it, and the text before the key edits it.
    private void OnValueBoxPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (!IsClearable || e.Key is not (Key.Delete or Key.Back) || !string.IsNullOrEmpty(ValueBox.Text)) return;
        RaiseCleared();
        e.Handled = true;
    }

    private void OnValueBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        Commit();
        e.Handled = true;
    }

    private void OnValueChanged()
    {
        ValueBox.Text = Format(Value);
        ValueChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Step(int direction)
    {
        decimal current = Value ?? Minimum;
        Value = Math.Clamp(current + direction * Increment, Minimum, Maximum);
    }

    private void Commit()
    {
        // The box may show fewer digits than Value has, so leaving it untouched must not parse the text back.
        if (!HasTypedText) return;

        if (Value is null)
        {
            // Mixed multi-selection (#1325): a relative edit goes to the owner to apply per item;
            // an absolute one sets the value; anything else leaves the field mixed.
            if (NumericEdit.TryParse(ValueBox.Text, out NumericEdit edit))
            {
                if (edit.IsRelative)
                {
                    ValueBox.Text = string.Empty;
                    RaiseEvent(new NumericEditCommittedEventArgs(edit));
                }
                else
                {
                    Value = Math.Clamp(edit.Apply(0m), Minimum, Maximum);
                }
            }
            else
            {
                ValueBox.Text = string.Empty;
            }
            return;
        }

        if (IsClearable && string.IsNullOrWhiteSpace(ValueBox.Text))
        {
            RaiseCleared();
            return;
        }

        decimal fallback = Value.Value;
        decimal parsed = NumericToolbarInput.ParseClamp(ValueBox.Text, Minimum, Maximum, fallback);

        // Value's setter only raises OnValueChanged (which reformats ValueBox.Text) when the
        // parsed value actually differs -- reformat explicitly here too so typed text
        // (e.g. "0.1500" parsing to the already-current 0.15) always snaps back to FormatString.
        if (Value == parsed)
            ValueBox.Text = Format(parsed);
        else
            Value = parsed;
    }

    // The owner re-shows the unset value from the handler; reformat too in case it equals the old Value (no change event).
    private void RaiseCleared()
    {
        Cleared?.Invoke(this, EventArgs.Empty);
        ValueBox.Text = Format(Value);
    }

    /// <summary>Whether the box holds text that was typed but not committed.</summary>
    public bool HasTypedText => (ValueBox.Text ?? string.Empty) != Format(Value);

    /// <summary>The text in the box, committed or not.</summary>
    public string TypedText => ValueBox.Text ?? string.Empty;

    /// <summary>Puts the box back to <see cref="Value"/>, dropping text that was typed but not committed.</summary>
    public void DiscardTypedText() => ValueBox.Text = Format(Value);

    /// <summary>Commits <paramref name="text"/> as if it had been typed and Enter pressed.</summary>
    public void CommitText(string text)
    {
        ValueBox.Text = text;
        Commit();
    }

    private string Format(decimal? value) =>
        value?.ToString(FormatString, CultureInfo.InvariantCulture) ?? string.Empty;
}
