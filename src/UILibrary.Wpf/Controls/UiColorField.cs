using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace UILibrary.Wpf.Controls;

/// <summary>
/// Field for a color. Takes a hex code or a color name, and has a drop-down with swatches and sliders. Text that is
/// no color goes back to the last value. Colors are always opaque.
/// </summary>
[TemplatePart(Name = "PART_Text", Type = typeof(TextBox))]
[TemplatePart(Name = "PART_Palette", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_Hue", Type = typeof(RangeBase))]
[TemplatePart(Name = "PART_Saturation", Type = typeof(RangeBase))]
[TemplatePart(Name = "PART_Brightness", Type = typeof(RangeBase))]
public class UiColorField : UiDropDownField
{
    private TextBox? _text;
    private RangeBase? _hue, _saturation, _brightness;
    private bool _updating;

    static UiColorField()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiColorField), new FrameworkPropertyMetadata(typeof(UiColorField)));
        FocusableProperty.OverrideMetadata(typeof(UiColorField), new FrameworkPropertyMetadata(false)); // the text box is
    }

    /// <summary>Greys, then eight hues in a strong, a middle and a light tint.</summary>
    public static IReadOnlyList<Color> DefaultPalette { get; } =
    [
        .. new[] { 0.0, 0.2, 0.35, 0.5, 0.65, 0.8, 0.92, 1.0 }.Select(v => FromHsv(0, 0, v)),
        .. from tint in new[] { (S: 0.9, V: 0.6), (S: 0.75, V: 0.88), (S: 0.35, V: 0.97) }
           from hue in new[] { 2.0, 28, 48, 130, 178, 212, 262, 326 }
           select FromHsv(hue, tint.S, tint.V),
    ];

    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(Color?), typeof(UiColorField), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            (d, _) => ((UiColorField)d).Update(), (_, value) => value is Color c ? Color.FromRgb(c.R, c.G, c.B) : null));
    public static readonly DependencyProperty PaletteProperty = DependencyProperty.Register(
        nameof(Palette), typeof(IEnumerable<Color>), typeof(UiColorField), new PropertyMetadata(DefaultPalette));
    private static readonly DependencyPropertyKey SwatchKey = DependencyProperty.RegisterReadOnly(
        nameof(Swatch), typeof(Brush), typeof(UiColorField), new PropertyMetadata(null));
    public static readonly DependencyProperty SwatchProperty = SwatchKey.DependencyProperty;

    public Color? Value { get => (Color?)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    /// <summary>The swatches in the drop-down.</summary>
    public IEnumerable<Color> Palette { get => (IEnumerable<Color>)GetValue(PaletteProperty); set => SetValue(PaletteProperty, value); }
    /// <summary>The value as a brush, null without a value.</summary>
    public Brush? Swatch => (Brush?)GetValue(SwatchProperty);

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _text = GetTemplateChild("PART_Text") as TextBox;
        if (_text is not null)
        {
            _text.LostKeyboardFocus += (_, _) => Commit();
            _text.KeyDown += (_, e) => { if (e.Key == Key.Enter) Commit(); }; // not handled, so default buttons still work
        }
        (GetTemplateChild("PART_Palette") as FrameworkElement)?.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((_, e) =>
        {
            if ((e.OriginalSource as FrameworkElement)?.DataContext is not Color color) return;
            SetCurrentValue(ValueProperty, color);
            Open(false);
        }));
        _hue = Attach("PART_Hue");
        _saturation = Attach("PART_Saturation");
        _brightness = Attach("PART_Brightness");
        Update();
    }

    /// <summary>Takes the typed text as the value.</summary>
    public void Commit()
    {
        if (_text is null || _text.Text == TextOf(Value)) return;
        if (string.IsNullOrWhiteSpace(_text.Text)) SetCurrentValue(ValueProperty, null);
        else if (TryParse(_text.Text, out var color)) SetCurrentValue(ValueProperty, color);
        _text.Text = TextOf(Value);
    }

    private protected override void FocusEditor() => _text?.Focus();

    internal static bool TryParse(string text, out Color color)
    {
        color = default;
        text = text.Trim();
        if (Regex.IsMatch(text, "^#?([0-9a-fA-F]{3}|[0-9a-fA-F]{6})$")) text = "#" + text.TrimStart('#');
        else if (!Regex.IsMatch(text, "^[a-zA-Z]+$")) return false; // the converter also reads other notations, some of which load files
        try { color = (Color)ColorConverter.ConvertFromString(text); }
        catch (FormatException) { return false; }
        return color.A == 255;
    }

    /// <summary>Hue in degrees, saturation and brightness from 0 to 1.</summary>
    internal static Color FromHsv(double hue, double saturation, double value)
    {
        byte Part(double offset)
        {
            var k = (offset + hue / 60) % 6;
            return (byte)Math.Round(255 * (value - value * saturation * Math.Max(0, Math.Min(1, Math.Min(k, 4 - k)))));
        }
        return Color.FromRgb(Part(5), Part(3), Part(1));
    }

    internal static (double Hue, double Saturation, double Value) ToHsv(Color color)
    {
        double r = color.R / 255d, g = color.G / 255d, b = color.B / 255d;
        var max = Math.Max(r, Math.Max(g, b));
        var span = max - Math.Min(r, Math.Min(g, b));
        var hue = span == 0 ? 0 : max == r ? (g - b) / span : max == g ? (b - r) / span + 2 : (r - g) / span + 4;
        return ((hue * 60 + 360) % 360, max == 0 ? 0 : span / max, max);
    }

    internal static Brush BrushOf(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static string TextOf(Color? value) => value is { } c ? $"#{c.R:X2}{c.G:X2}{c.B:X2}" : "";

    private RangeBase? Attach(string part)
    {
        if (GetTemplateChild(part) is not RangeBase slider) return null;
        slider.ValueChanged += (_, _) =>
        {
            if (_updating || _hue is null || _saturation is null || _brightness is null) return;
            _updating = true; // the sliders stay: a grey has no hue to go back to
            try { SetCurrentValue(ValueProperty, FromHsv(_hue.Value, _saturation.Value / 100, _brightness.Value / 100)); }
            finally { _updating = false; }
        };
        return slider;
    }

    private void Update()
    {
        SetValue(SwatchKey, Value is { } color ? BrushOf(color) : null);
        if (_text is not null) _text.Text = TextOf(Value);
        if (_updating || Value is not { } value || _hue is null || _saturation is null || _brightness is null) return;
        _updating = true;
        try
        {
            var hsv = ToHsv(value);
            if (hsv.Saturation > 0) _hue.Value = hsv.Hue;
            (_saturation.Value, _brightness.Value) = (hsv.Saturation * 100, hsv.Value * 100);
        }
        finally { _updating = false; }
    }
}

internal sealed class ColorToBrushConverter : IValueConverter
{
    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is Color color ? UiColorField.BrushOf(color) : null;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
