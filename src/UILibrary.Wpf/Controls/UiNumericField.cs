using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace UILibrary.Wpf.Controls;

/// <summary>
/// Numeric field. Shows a formatted value, and the plain number while editing. Typed text is committed on
/// Enter or when focus leaves; text that is not a number reverts. Up/Down step, Page Up/Down step by ten.
/// </summary>
[TemplatePart(Name = "PART_Up", Type = typeof(ButtonBase))]
[TemplatePart(Name = "PART_Down", Type = typeof(ButtonBase))]
public class UiNumericField : TextBox
{
    static UiNumericField() =>
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiNumericField), new FrameworkPropertyMetadata(typeof(UiNumericField)));

    public static readonly DependencyProperty LabelProperty = Field.LabelProperty.AddOwner(typeof(UiNumericField));
    public static readonly DependencyProperty PlaceholderProperty = Field.PlaceholderProperty.AddOwner(typeof(UiNumericField));
    public static readonly DependencyProperty HelperTextProperty = Field.HelperTextProperty.AddOwner(typeof(UiNumericField));
    public static readonly DependencyProperty ErrorTextProperty = Field.ErrorTextProperty.AddOwner(typeof(UiNumericField));
    public static readonly DependencyProperty IsRequiredProperty = Field.IsRequiredProperty.AddOwner(typeof(UiNumericField));
    public static readonly DependencyProperty IconProperty = UiIcon.GlyphProperty.AddOwner(typeof(UiNumericField));

    public string? Label { get => (string?)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public string? Placeholder { get => (string?)GetValue(PlaceholderProperty); set => SetValue(PlaceholderProperty, value); }
    public string? HelperText { get => (string?)GetValue(HelperTextProperty); set => SetValue(HelperTextProperty, value); }
    public string? ErrorText { get => (string?)GetValue(ErrorTextProperty); set => SetValue(ErrorTextProperty, value); }
    public bool IsRequired { get => (bool)GetValue(IsRequiredProperty); set => SetValue(IsRequiredProperty, value); }
    public string? Icon { get => (string?)GetValue(IconProperty); set => SetValue(IconProperty, value); }

    public static readonly DependencyProperty PrefixProperty = Field.PrefixProperty.AddOwner(typeof(UiNumericField));
    public static readonly DependencyProperty SuffixProperty = Field.SuffixProperty.AddOwner(typeof(UiNumericField));

    public string? Prefix { get => (string?)GetValue(PrefixProperty); set => SetValue(PrefixProperty, value); }
    public string? Suffix { get => (string?)GetValue(SuffixProperty); set => SetValue(SuffixProperty, value); }

    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(decimal?), typeof(UiNumericField),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged,
            (d, value) => ((UiNumericField)d).Clamp((decimal?)value)));
    public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(
        nameof(Minimum), typeof(decimal?), typeof(UiNumericField), new PropertyMetadata(null, OnRangeChanged));
    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(
        nameof(Maximum), typeof(decimal?), typeof(UiNumericField), new PropertyMetadata(null, OnRangeChanged));
    public static readonly DependencyProperty StepProperty = DependencyProperty.Register(
        nameof(Step), typeof(decimal), typeof(UiNumericField), new PropertyMetadata(1m));
    public static readonly DependencyProperty FormatProperty = DependencyProperty.Register(
        nameof(Format), typeof(string), typeof(UiNumericField),
        new PropertyMetadata(null, (d, _) => ((UiNumericField)d).UpdateText()));
    public static readonly DependencyProperty ShowSpinButtonsProperty = DependencyProperty.Register(
        nameof(ShowSpinButtons), typeof(bool), typeof(UiNumericField), new PropertyMetadata(true));
    public static readonly RoutedEvent ValueChangedEvent = EventManager.RegisterRoutedEvent(
        nameof(ValueChanged), RoutingStrategy.Bubble, typeof(RoutedPropertyChangedEventHandler<decimal?>), typeof(UiNumericField));

    public decimal? Value { get => (decimal?)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public decimal? Minimum { get => (decimal?)GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    public decimal? Maximum { get => (decimal?)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public decimal Step { get => (decimal)GetValue(StepProperty); set => SetValue(StepProperty, value); }
    /// <summary>A .NET numeric format such as "N2", "C0" or "0.0". Uses the current culture.</summary>
    public string? Format { get => (string?)GetValue(FormatProperty); set => SetValue(FormatProperty, value); }
    public bool ShowSpinButtons { get => (bool)GetValue(ShowSpinButtonsProperty); set => SetValue(ShowSpinButtonsProperty, value); }

    public event RoutedPropertyChangedEventHandler<decimal?> ValueChanged
    {
        add => AddHandler(ValueChangedEvent, value);
        remove => RemoveHandler(ValueChangedEvent, value);
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (GetTemplateChild("PART_Up") is ButtonBase up) up.Click += (_, _) => Spin(1);
        if (GetTemplateChild("PART_Down") is ButtonBase down) down.Click += (_, _) => Spin(-1);
    }

    /// <summary>Parses the typed text into <see cref="Value"/>. Invalid text is reverted.</summary>
    public void Commit()
    {
        // Untouched text must not be parsed back: the format may have rounded it.
        if (Text != DisplayText)
        {
            if (string.IsNullOrWhiteSpace(Text)) SetCurrentValue(ValueProperty, null);
            else if (TryParse(Text, out var value)) SetCurrentValue(ValueProperty, Clamp(value));
        }
        UpdateText();
    }

    internal bool IsTyping => Text != DisplayText;
    internal void Revert() => UpdateText();

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        UpdateText();
        SelectAll();
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        // Focus has already gone, so compare against the text that was being edited.
        if (Text != EditText(Value) && Text != FormattedText(Value))
        {
            if (string.IsNullOrWhiteSpace(Text)) SetCurrentValue(ValueProperty, null);
            else if (TryParse(Text, out var value)) SetCurrentValue(ValueProperty, Clamp(value));
        }
        UpdateText();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Handled) return;
        switch (e.Key)
        {
            case Key.Up: Spin(1); e.Handled = true; break;
            case Key.Down: Spin(-1); e.Handled = true; break;
            case Key.PageUp: Spin(10); e.Handled = true; break;
            case Key.PageDown: Spin(-10); e.Handled = true; break;
            case Key.Enter: Commit(); break; // not handled, so default buttons still work
            case Key.Escape when Text != DisplayText: UpdateText(); SelectAll(); e.Handled = true; break;
        }
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        // Only while focused, so scrolling a form never changes a value by accident.
        if (IsKeyboardFocused && !IsReadOnly)
        {
            Spin(Math.Sign(e.Delta));
            e.Handled = true;
        }
        base.OnMouseWheel(e);
    }

    private string DisplayText => IsKeyboardFocused ? EditText(Value) : FormattedText(Value);

    private string FormattedText(decimal? value) =>
        value?.ToString(Format ?? "0.############################", CultureInfo.CurrentCulture) ?? "";

    private static string EditText(decimal? value) =>
        value?.ToString("0.############################", CultureInfo.CurrentCulture) ?? "";

    internal static bool TryParse(string text, out decimal value) =>
        NumberText.TryParse(text, NumberStyles.Number | NumberStyles.AllowCurrencySymbol | NumberStyles.AllowParentheses,
            CultureInfo.CurrentCulture, out value);

    internal void Spin(int steps)
    {
        if (IsReadOnly || !IsEnabled) return;
        Commit();
        decimal next;
        try { next = (Value ?? Math.Max(0, Minimum ?? 0)) + (Value is null ? 0 : steps * Step); }
        catch (OverflowException) { return; }
        SetCurrentValue(ValueProperty, Clamp(next));
        CaretIndex = Text.Length;
    }

    private decimal? Clamp(decimal? value)
    {
        if (value is null) return null;
        if (Maximum is { } max && value > max) value = max;
        if (Minimum is { } min && value < min) value = min;
        return value;
    }

    private void UpdateText() => SetCurrentValue(TextProperty, DisplayText);

    private static void OnRangeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => d.CoerceValue(ValueProperty);

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var field = (UiNumericField)d;
        field.UpdateText();
        field.RaiseEvent(new RoutedPropertyChangedEventArgs<decimal?>((decimal?)e.OldValue, (decimal?)e.NewValue, ValueChangedEvent));
    }
}
