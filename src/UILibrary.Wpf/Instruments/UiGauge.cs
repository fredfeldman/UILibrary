using System.Globalization;
using System.Windows;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>A named part of a gauge's scale, such as "High" from 80 to 100. A value on the border belongs to the upper range.</summary>
public class InstrumentRange : Freezable
{
    public static readonly DependencyProperty FromProperty = DependencyProperty.Register(nameof(From), typeof(double), typeof(InstrumentRange), new PropertyMetadata(double.NegativeInfinity));
    public static readonly DependencyProperty ToProperty = DependencyProperty.Register(nameof(To), typeof(double), typeof(InstrumentRange), new PropertyMetadata(double.PositiveInfinity));
    public static readonly DependencyProperty ToneProperty = DependencyProperty.Register(nameof(Tone), typeof(Tone), typeof(InstrumentRange), new PropertyMetadata(Tone.Neutral));
    public static readonly DependencyProperty NameProperty = DependencyProperty.Register(nameof(Name), typeof(string), typeof(InstrumentRange), new PropertyMetadata(""));

    /// <summary>Leave out for "from the start of the scale".</summary>
    public double From { get => (double)GetValue(FromProperty); set => SetValue(FromProperty, value); }
    /// <summary>Leave out for "to the end of the scale".</summary>
    public double To { get => (double)GetValue(ToProperty); set => SetValue(ToProperty, value); }
    public Tone Tone { get => (Tone)GetValue(ToneProperty); set => SetValue(ToneProperty, value); }
    /// <summary>Shown with the value, so that color is not the only sign.</summary>
    public string Name { get => (string)GetValue(NameProperty); set => SetValue(NameProperty, value); }

    protected override Freezable CreateInstanceCore() => new InstrumentRange();
}

/// <summary>Base of the instruments that show one value on a scale. <see cref="double.NaN"/> means no signal.</summary>
public abstract class UiGauge : UiInstrument
{
    private static FrameworkPropertyMetadata Meta(object? value) =>
        new(value, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiGauge)d).Update());

    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(double), typeof(UiGauge), Meta(double.NaN));
    public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(nameof(Minimum), typeof(double), typeof(UiGauge), Meta(0.0), IsFinite);
    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(nameof(Maximum), typeof(double), typeof(UiGauge), Meta(100.0), IsFinite);
    public static readonly DependencyProperty SetpointProperty = DependencyProperty.Register(nameof(Setpoint), typeof(double), typeof(UiGauge), Meta(double.NaN));
    public static readonly DependencyProperty UnitProperty = DependencyProperty.Register(nameof(Unit), typeof(string), typeof(UiGauge), Meta(null));
    public static readonly DependencyProperty FormatProperty = DependencyProperty.Register(nameof(Format), typeof(string), typeof(UiGauge), Meta("0.#"));
    public static readonly DependencyProperty RangesProperty = DependencyProperty.Register(nameof(Ranges), typeof(FreezableCollection<InstrumentRange>), typeof(UiGauge), Meta(null));

    private static readonly DependencyPropertyKey ToneKey = DependencyProperty.RegisterReadOnly(nameof(Tone), typeof(Tone), typeof(UiGauge), new PropertyMetadata(Tone.Neutral));
    private static readonly DependencyPropertyKey StateTextKey = DependencyProperty.RegisterReadOnly(nameof(StateText), typeof(string), typeof(UiGauge), new PropertyMetadata(UiTexts.Get("No signal")));
    public static readonly DependencyProperty ToneProperty = ToneKey.DependencyProperty;
    public static readonly DependencyProperty StateTextProperty = StateTextKey.DependencyProperty;

    private string _description = "";

    protected UiGauge()
    {
        Ranges = [];
        _description = Description;
    }

    private static bool IsFinite(object value) => double.IsFinite((double)value);

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public double Minimum { get => (double)GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    /// <summary>The wanted value, marked on the scale. NaN for none.</summary>
    public double Setpoint { get => (double)GetValue(SetpointProperty); set => SetValue(SetpointProperty, value); }
    public string? Unit { get => (string?)GetValue(UnitProperty); set => SetValue(UnitProperty, value); }
    /// <summary>.NET number format of the value.</summary>
    public string Format { get => (string)GetValue(FormatProperty); set => SetValue(FormatProperty, value); }
    /// <summary>Where ranges overlap, the last one counts.</summary>
    public FreezableCollection<InstrumentRange> Ranges { get => (FreezableCollection<InstrumentRange>)GetValue(RangesProperty); set => SetValue(RangesProperty, value); }

    /// <summary>The tone of the range the value is in.</summary>
    public Tone Tone => (Tone)GetValue(ToneProperty);
    /// <summary>The range's name, "Over range", "Under range", "No signal", or empty.</summary>
    public string StateText => (string)GetValue(StateTextProperty);

    public bool HasSignal => double.IsFinite(Value);
    public string ValueText => HasSignal ? Value.ToString(Format, CultureInfo.CurrentCulture) : "—";

    public override string Description => HasSignal
        ? $"{ValueText} {Unit}".Trim() + (StateText.Length > 0 ? ", " + StateText : "")
        : StateText;

    /// <summary>Called after the value, scale or ranges changed.</summary>
    protected virtual void Update()
    {
        var range = HasSignal ? RangeAt(Value) : null;
        SetValue(ToneKey, range?.Tone ?? Tone.Neutral);
        SetValue(StateTextKey, !HasSignal ? UiTexts.Get("No signal") : Value > Maximum ? Join(UiTexts.Get("Over range")) : Value < Minimum ? Join(UiTexts.Get("Under range")) : range?.Name ?? "");
        var old = _description;
        _description = Description;
        RaiseDescriptionChanged(old);

        string Join(string text) => range is { Name.Length: > 0 } ? $"{range.Name}, {char.ToLowerInvariant(text[0])}{text[1..]}" : text;
    }

    internal virtual InstrumentRange? RangeAt(double value)
    {
        if (Ranges is null) return null;
        value = Math.Clamp(value, Math.Min(Minimum, Maximum), Math.Max(Minimum, Maximum));
        return Ranges.LastOrDefault(r => r.From <= value && value < r.To) ?? Ranges.LastOrDefault(r => r.From <= value && value <= r.To);
    }

    /// <summary>The place on the scale, 0 to 1.</summary>
    internal double Fraction(double value) =>
        double.IsNaN(value) || !(Maximum > Minimum) ? 0 : Math.Clamp((value - Minimum) / (Maximum - Minimum), 0, 1);

    internal IEnumerable<(double From, double To, Tone Tone)> RangeFractions() =>
        (Ranges ?? []).Select(r => (Fraction(r.From), Fraction(r.To), r.Tone)).Where(r => r.Item2 > r.Item1);

    /// <summary>The value's fill: the range's tone, or the accent outside any range.</summary>
    internal Brush? ValueBrush => Tone == Tone.Neutral ? AccentBrush : BrushFor(Tone);

    /// <summary>Draws "72.4 °C", the unit smaller, and returns the width. A null context only measures.</summary>
    internal double DrawValue(DrawingContext? context, Point left, double size, double maxWidth)
    {
        var value = Text(ValueText, size, Foreground, bold: true);
        var unit = Text(HasSignal ? Unit ?? "" : "", Math.Max(size * 0.5, SmallSize), SecondaryBrush);
        var gap = unit.Width > 0 ? size * 0.15 : 0;
        var width = value.Width + gap + unit.Width;
        if (width > maxWidth && size > 9) return DrawValue(context, new Point(left.X, left.Y + size * 0.06), size * 0.9, maxWidth);
        context?.DrawText(value, left);
        context?.DrawText(unit, new Point(left.X + value.Width + gap, left.Y + value.Baseline - unit.Baseline));
        return width;
    }
}
