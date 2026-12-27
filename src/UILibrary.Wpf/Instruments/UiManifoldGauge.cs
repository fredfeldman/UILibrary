using System.Globalization;
using System.Windows;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>What the numbers of a pressure count from.</summary>
public enum PressureReference
{
    /// <summary>From the pressure of the air, as service gauges show it.</summary>
    Gauge,
    /// <summary>From nothing.</summary>
    Absolute,
}

/// <summary>
/// The two gauges of a refrigeration technician: the pressures of both sides with the temperature that belongs to each, superheat and subcooling.
/// What it gets is in °C and in bar absolute, as everywhere in this library.
/// </summary>
public class UiManifoldGauge : UiInstrument
{
    private const double Start = 135, Sweep = 270;

    private static DependencyProperty Add<T>(string name, T value, ValidateValueCallback? check = null) => DependencyProperty.Register(name, typeof(T), typeof(UiManifoldGauge),
        new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiManifoldGauge)d).Work()), check);
    public static readonly DependencyProperty RefrigerantProperty = Add<Refrigerant?>(nameof(Refrigerant), null);
    public static readonly DependencyProperty LowPressureProperty = Add(nameof(LowPressure), double.NaN);
    public static readonly DependencyProperty HighPressureProperty = Add(nameof(HighPressure), double.NaN);
    public static readonly DependencyProperty SuctionTemperatureProperty = Add(nameof(SuctionTemperature), double.NaN);
    public static readonly DependencyProperty LiquidTemperatureProperty = Add(nameof(LiquidTemperature), double.NaN);
    public static readonly DependencyProperty LowMaximumProperty = Add(nameof(LowMaximum), double.NaN);
    public static readonly DependencyProperty HighMaximumProperty = Add(nameof(HighMaximum), double.NaN);
    public static readonly DependencyProperty SuperheatFromProperty = Add(nameof(SuperheatFrom), double.NaN);
    public static readonly DependencyProperty SuperheatToProperty = Add(nameof(SuperheatTo), double.NaN);
    public static readonly DependencyProperty SubcoolingFromProperty = Add(nameof(SubcoolingFrom), double.NaN);
    public static readonly DependencyProperty SubcoolingToProperty = Add(nameof(SubcoolingTo), double.NaN);
    public static readonly DependencyProperty ReferenceProperty = Add(nameof(Reference), PressureReference.Gauge);
    public static readonly DependencyProperty AirPressureProperty = Add(nameof(AirPressure), MoistAir.SeaLevel, v => (double)v is >= 0.4 and <= 1.2);
    public static readonly DependencyProperty UnitsProperty = Add(nameof(Units), ChartUnits.Metric);

    private string _description;

    public UiManifoldGauge() => _description = Description;

    /// <summary>In XAML its name is enough: <c>Refrigerant="R134a"</c>.</summary>
    public Refrigerant? Refrigerant { get => (Refrigerant?)GetValue(RefrigerantProperty); set => SetValue(RefrigerantProperty, value); }
    /// <summary>On the suction side, in bar absolute.</summary>
    public double LowPressure { get => (double)GetValue(LowPressureProperty); set => SetValue(LowPressureProperty, value); }
    /// <summary>On the liquid or discharge side, in bar absolute.</summary>
    public double HighPressure { get => (double)GetValue(HighPressureProperty); set => SetValue(HighPressureProperty, value); }
    /// <summary>Of the suction line, in °C.</summary>
    public double SuctionTemperature { get => (double)GetValue(SuctionTemperatureProperty); set => SetValue(SuctionTemperatureProperty, value); }
    /// <summary>Of the liquid line, in °C.</summary>
    public double LiquidTemperature { get => (double)GetValue(LiquidTemperatureProperty); set => SetValue(LiquidTemperatureProperty, value); }
    /// <summary>The end of the low scale, in bar absolute. NaN, the default, follows the refrigerant.</summary>
    public double LowMaximum { get => (double)GetValue(LowMaximumProperty); set => SetValue(LowMaximumProperty, value); }
    /// <summary>The end of the high scale, in bar absolute. NaN, the default, follows the refrigerant.</summary>
    public double HighMaximum { get => (double)GetValue(HighMaximumProperty); set => SetValue(HighMaximumProperty, value); }
    /// <summary>The least superheat that is wanted, in kelvin. NaN, the default, warns only when there is none.</summary>
    public double SuperheatFrom { get => (double)GetValue(SuperheatFromProperty); set => SetValue(SuperheatFromProperty, value); }
    public double SuperheatTo { get => (double)GetValue(SuperheatToProperty); set => SetValue(SuperheatToProperty, value); }
    /// <summary>The least subcooling that is wanted, in kelvin. NaN, the default, warns only when there is none.</summary>
    public double SubcoolingFrom { get => (double)GetValue(SubcoolingFromProperty); set => SetValue(SubcoolingFromProperty, value); }
    public double SubcoolingTo { get => (double)GetValue(SubcoolingToProperty); set => SetValue(SubcoolingToProperty, value); }
    /// <summary>What the shown pressures count from. The properties are absolute all the same.</summary>
    public PressureReference Reference { get => (PressureReference)GetValue(ReferenceProperty); set => SetValue(ReferenceProperty, value); }
    /// <summary>The pressure of the air, in bar, for <see cref="PressureReference.Gauge"/>. That of sea level by default; <see cref="MoistAir.PressureAt"/> has that of other heights.</summary>
    public double AirPressure { get => (double)GetValue(AirPressureProperty); set => SetValue(AirPressureProperty, value); }
    public ChartUnits Units { get => (ChartUnits)GetValue(UnitsProperty); set => SetValue(UnitsProperty, value); }

    /// <summary>The dew temperature of the low side, in °C.</summary>
    public double EvaporatingTemperature => Refrigerant?.DewTemperature(LowPressure) ?? double.NaN;
    /// <summary>The bubble temperature of the high side, in °C, from which subcooling counts. NaN above the critical pressure.</summary>
    public double CondensingTemperature => Refrigerant?.BubbleTemperature(HighPressure) ?? double.NaN;
    /// <summary>In kelvin.</summary>
    public double Superheat => SuctionTemperature - EvaporatingTemperature;
    /// <summary>In kelvin.</summary>
    public double Subcooling => CondensingTemperature - LiquidTemperature;
    /// <summary>The high pressure divided by the low one, both absolute.</summary>
    public double PressureRatio => LowPressure > 0 && HighPressure > 0 ? HighPressure / LowPressure : double.NaN;

    /// <summary>What is worth a look, the worst first.</summary>
    public IReadOnlyList<InstrumentFinding> Findings { get; private set; } = [];

    protected override Size NaturalSize => new(460, 340);

    private UnitTexts Texts => UnitTexts.Of(Units);
    private double Zero => Reference == PressureReference.Gauge ? AirPressure : 0;
    private string PressureUnit => (Units, Reference) switch
    {
        (ChartUnits.UnitedStates, PressureReference.Gauge) => "psig", (ChartUnits.UnitedStates, _) => "psia", (_, PressureReference.Gauge) => "bar(g)", _ => "bar(a)",
    };
    private string PressureNumber(double bar)
    {
        var shown = (bar - Zero) * Texts.PressureFactor;
        return double.IsFinite(shown) ? (Math.Abs(shown) < 0.005 ? 0 : shown).ToString(Units == ChartUnits.UnitedStates ? "0.0" : "0.00", CultureInfo.CurrentCulture) : "–";
    }
    private string Degree(double celsius) => double.IsFinite(celsius) ? Texts.DegreeText(celsius) : "–";
    private string Difference(double kelvin) => double.IsFinite(kelvin) ? Texts.DifferenceText(kelvin) : "–";

    private void Work()
    {
        Findings = [.. Look().OrderByDescending(f => f.Tone)];
        var old = _description;
        _description = Description;
        RaiseDescriptionChanged(old);
    }

    private IEnumerable<InstrumentFinding> Look()
    {
        if (Refrigerant is not { } refrigerant) yield break;
        // While it stands still both sides are the same, and superheat and subcooling mean nothing.
        if (HighPressure < LowPressure * 1.03)
        {
            yield return HighPressure < LowPressure * 0.97 ? new(Tone.Warning, UiTexts.Get("The low side has the higher pressure. The hoses may be the wrong way round"))
                : new(Tone.Neutral, UiTexts.Get("Both sides have the same pressure: it stands still"));
            yield break;
        }
        if (Superheat <= 0) yield return new(Tone.Danger, UiTexts.Fill($"No superheat ({Difference(Superheat)}): liquid may reach the compressor"));
        else if (Superheat < SuperheatFrom) yield return new(Tone.Warning, UiTexts.Fill($"Superheat too low: {Difference(Superheat)}"));
        else if (Superheat > SuperheatTo) yield return new(Tone.Warning, UiTexts.Fill($"Superheat too high: {Difference(Superheat)}"));
        if (Subcooling <= 0) yield return new(Tone.Warning, UiTexts.Fill($"No subcooling ({Difference(Subcooling)}): there may be gas in the liquid line"));
        else if (Subcooling < SubcoolingFrom) yield return new(Tone.Warning, UiTexts.Fill($"Subcooling too low: {Difference(Subcooling)}"));
        else if (Subcooling > SubcoolingTo) yield return new(Tone.Warning, UiTexts.Fill($"Subcooling too high: {Difference(Subcooling)}"));
        if (HighPressure > refrigerant.CriticalPressure) yield return new(Tone.Neutral, UiTexts.Get("Above the critical pressure: it does not condense, and has no subcooling"));
    }

    public override string Description
    {
        get
        {
            if (Refrigerant is not { } refrigerant) return UiTexts.Get("No refrigerant");
            string Side(double pressure, double temperature) => double.IsFinite(pressure) ? $"{PressureNumber(pressure)} {PressureUnit}" + (double.IsFinite(temperature) ? $", {Degree(temperature)}" : "") : UiTexts.Get("No signal");
            var words = $"{refrigerant.Name}. {UiTexts.Get("Low side")}: {Side(LowPressure, EvaporatingTemperature)}. {UiTexts.Get("High side")}: {Side(HighPressure, CondensingTemperature)}";
            if (double.IsFinite(Superheat)) words += $". {UiTexts.Get("Superheat")} {Difference(Superheat)}";
            if (double.IsFinite(Subcooling)) words += $". {UiTexts.Get("Subcooling")} {Difference(Subcooling)}";
            return words + string.Concat(Findings.Select(f => ". " + f.Text));
        }
    }

    /// <summary>The ends of a scale as they are shown. The usual pressures of a refrigerant are on it, and what is measured too.</summary>
    internal (double Min, double Max) ScaleOf(bool isLow)
    {
        var (wanted, pressure) = isLow ? (LowMaximum, LowPressure) : (HighMaximum, HighPressure);
        if (!(wanted > 0)) wanted = Refrigerant is not { } r ? 10 : Math.Max(Usual(r, isLow), double.IsFinite(pressure) ? pressure : 0);
        var factor = Texts.PressureFactor;
        var min = Reference == PressureReference.Gauge && LowPressure < AirPressure && isLow ? -AirPressure * factor : 0;
        var max = Math.Max((wanted - Zero) * factor, factor);
        return (min, Scale.Round(0, max, 6).Max);

        static double Usual(Refrigerant r, bool isLow)
        {
            // CO2 runs above its critical point on warm days.
            if (!isLow && r.CriticalTemperature < 60) return Math.Min(r.CriticalPressure * 1.7, r.HighestPressure);
            var pressure = isLow ? r.DewPressure(15) : r.BubblePressure(65);
            return double.IsFinite(pressure) ? pressure : r.CriticalPressure;
        }
    }

    protected override void Draw(DrawingContext context, Size size)
    {
        double top = 0;
        var line = Text("0", SmallSize, SecondaryBrush).Height;
        var name = Refrigerant?.Name ?? UiTexts.Get("No refrigerant");
        var right = Text(name, FontSize, Foreground, bold: true, maxWidth: size.Width);
        context.DrawText(right, new Point(size.Width - right.Width, 0));
        if (!string.IsNullOrEmpty(Label)) context.DrawText(Text(Label, FontSize, Foreground, bold: true, maxWidth: size.Width - right.Width - 12), default);
        top = right.Height + 6;

        var count = Math.Min(Findings.Count, 2);
        for (var i = 0; i < count; i++)
        {
            var words = i == count - 1 && count < Findings.Count ? Findings[i].Text + UiTexts.Fill($", and {Findings.Count - i - 1} more") : Findings[i].Text;
            DrawState(context, Findings[i].Tone, words, new Point(0, size.Height - (count - i) * (line + 4) + 2), size.Width);
        }
        var bottom = size.Height - count * (line + 4) - (count > 0 ? 4 : 0);

        // The numbers below the gauges, as many as there is room for.
        (string Name, string Value)[] cells =
        [
            (UiTexts.Get("Superheat"), Difference(Superheat)), (UiTexts.Get("Subcooling"), Difference(Subcooling)),
            (UiTexts.Get("Suction line"), Degree(SuctionTemperature)), (UiTexts.Get("Liquid line"), Degree(LiquidTemperature)),
            (UiTexts.Get("Pressure ratio"), double.IsFinite(PressureRatio) ? PressureRatio.ToString("0.0", CultureInfo.CurrentCulture) : "–"),
        ];
        var fit = Math.Clamp((int)(size.Width / 88), 1, cells.Length);
        var numbers = bottom - top > 150 ? line + Text("0", FontSize * 1.2, Foreground, true).Height + 6 : 0;
        if (numbers > 0)
            for (var i = 0; i < fit; i++)
            {
                var width = size.Width / fit;
                context.DrawText(Text(cells[i].Name, SmallSize, SecondaryBrush, maxWidth: width - 6), new Point(i * width, bottom - numbers + 4));
                context.DrawText(Text(cells[i].Value, FontSize * 1.2, Foreground, bold: true, maxWidth: width - 6), new Point(i * width, bottom - numbers + 4 + line));
            }
        var room = new Rect(0, top, size.Width, Math.Max(bottom - numbers - top, 0));
        var gap = 12.0;
        var half = (room.Width - gap) / 2;
        DrawGauge(context, new Rect(room.X, room.Y, Math.Max(half, 0), room.Height), true, line);
        DrawGauge(context, new Rect(room.X + half + gap, room.Y, Math.Max(half, 0), room.Height), false, line);
    }

    private void DrawGauge(DrawingContext context, Rect room, bool isLow, double line)
    {
        // The open part of the dial is below, so that the circle may go past the lower edge a little.
        var radius = Math.Min(room.Width / 2, room.Height / 1.86) - 1;
        if (radius < 34) return;
        var center = new Point(room.X + room.Width / 2, room.Y + radius + 1);
        var brush = TryFindResource("Ui.Brush.Series." + (isLow ? 1 : 2)) as Brush ?? AccentBrush;
        var (pressure, temperature) = isLow ? (LowPressure, EvaporatingTemperature) : (HighPressure, CondensingTemperature);
        var (min, max) = ScaleOf(isLow);
        var shown = (pressure - Zero) * Texts.PressureFactor;
        double Part(double value) => Math.Clamp((value - min) / (max - min), 0, 1);

        Arc(radius - 2, 0, 1, 4, brush);
        if (radius >= 60)
        {
            var step = Scale.Step(max - min, 6);
            foreach (var tick in Scale.Ticks(min, max, 6))
            {
                context.DrawLine(new Pen(LineBrush, 1), At(radius - 5, Part(tick)), At(radius - 11, Part(tick)));
                Number(Scale.Text(tick, step), radius - 14, Part(tick), SecondaryBrush);
            }
        }
        // The temperatures of the refrigerant inside, as on a real one.
        if (Refrigerant is { } refrigerant && radius >= 85)
        {
            var ring = radius * 0.6;
            Arc(ring, 0, 1, 1, LineBrush);
            double PartOf(double celsius) => ((isLow ? refrigerant.DewPressure(celsius) : refrigerant.BubblePressure(celsius)) - Zero) * Texts.PressureFactor;
            var last = double.NegativeInfinity;
            for (var degree = -120.0; degree <= 400; degree += Units == ChartUnits.UnitedStates ? 20 : 10)
            {
                var at = PartOf(Texts.Celsius(degree));
                if (!(at >= min && at <= max)) continue;
                context.DrawLine(new Pen(LineBrush, 1), At(ring, Part(at)), At(ring - 4, Part(at)));
                // Low temperatures are close together: those without room get no number.
                if ((Part(at) - last) * Sweep * Math.PI / 180 * (ring - 14) < 22) continue;
                last = Part(at);
                Number(degree.ToString("0", CultureInfo.CurrentCulture), ring - 6, last, SecondaryBrush);
            }
        }
        if (double.IsFinite(pressure))
        {
            var isOff = shown < min || shown > max;
            var needle = new Pen(isOff ? SecondaryBrush : Foreground, 2.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            context.DrawLine(needle, At(radius * 0.32, Part(shown)), At(radius - 8, Part(shown)));
        }

        var value = Text(double.IsFinite(pressure) ? PressureNumber(pressure) : UiTexts.Get("No signal"), Math.Max(radius * (double.IsFinite(pressure) ? 0.19 : 0.12), SmallSize), Foreground, bold: true, maxWidth: radius * 1.3);
        var y = center.Y + radius * 0.4;
        Middle(value, y);
        Middle(Text(PressureUnit + (double.IsFinite(temperature) ? "  " + Degree(temperature) : ""), SmallSize, SecondaryBrush, maxWidth: radius * 1.3), y + value.Height);
        Middle(Text(isLow ? UiTexts.Get("Low side") : UiTexts.Get("High side"), SmallSize, Foreground, maxWidth: radius * 0.62), center.Y - line / 2);

        void Middle(FormattedText text, double y) => context.DrawText(text, new Point(center.X - text.Width / 2, y));

        void Number(string words, double r, double part, Brush? ink)
        {
            var text = Text(words, SmallSize - 1, ink);
            var at = At(r - Math.Max(text.Width, text.Height) / 2, part);
            context.DrawText(text, new Point(at.X - text.Width / 2, at.Y - text.Height / 2));
        }

        Point At(double r, double part)
        {
            var angle = (Start + Sweep * part) * Math.PI / 180;
            return new Point(center.X + r * Math.Cos(angle), center.Y + r * Math.Sin(angle));
        }

        void Arc(double r, double from, double to, double width, Brush? ink)
        {
            var geometry = new StreamGeometry();
            using (var g = geometry.Open())
            {
                g.BeginFigure(At(r, from), false, false);
                g.ArcTo(At(r, to), new Size(r, r), 0, (to - from) * Sweep > 180, SweepDirection.Clockwise, true, false);
            }
            context.DrawGeometry(null, new Pen(ink, width), geometry);
        }
    }
}
