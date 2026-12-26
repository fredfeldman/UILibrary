using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

/// <summary>A dashed line across a chart, such as an alarm limit, with its name and number.</summary>
public class ChartLimit : Freezable
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(double), typeof(ChartLimit), new PropertyMetadata(double.NaN));
    public static readonly DependencyProperty NameProperty = DependencyProperty.Register(nameof(Name), typeof(string), typeof(ChartLimit), new PropertyMetadata(""));

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public string Name { get => (string)GetValue(NameProperty); set => SetValue(NameProperty, value); }

    protected override Freezable CreateInstanceCore() => new ChartLimit();
}

/// <summary>Base of the charts: one value axis, limits, and a tooltip that follows the mouse or the arrow keys.</summary>
public abstract class UiChart : UiInstrument
{
    private protected static FrameworkPropertyMetadata Meta(object? value) => new(value, FrameworkPropertyMetadataOptions.AffectsRender);

    public static readonly DependencyProperty UnitProperty = DependencyProperty.Register(nameof(Unit), typeof(string), typeof(UiChart), Meta(null));
    public static readonly DependencyProperty FormatProperty = DependencyProperty.Register(nameof(Format), typeof(string), typeof(UiChart), Meta("0.##"));
    public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(nameof(Minimum), typeof(double), typeof(UiChart), Meta(double.NaN));
    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(nameof(Maximum), typeof(double), typeof(UiChart), Meta(double.NaN));
    public static readonly DependencyProperty LimitsProperty = DependencyProperty.Register(nameof(Limits), typeof(FreezableCollection<ChartLimit>), typeof(UiChart), Meta(null));
    public static readonly DependencyProperty TipBrushProperty = DependencyProperty.Register(nameof(TipBrush), typeof(Brush), typeof(UiChart), Meta(Brushes.White));

    static UiChart() => FocusableProperty.OverrideMetadata(typeof(UiChart), new FrameworkPropertyMetadata(true));

    protected UiChart() => Limits = [];

    public string? Unit { get => (string?)GetValue(UnitProperty); set => SetValue(UnitProperty, value); }
    public string Format { get => (string)GetValue(FormatProperty); set => SetValue(FormatProperty, value); }
    /// <summary>Lower end of the axis. NaN, the default, fits it to the data.</summary>
    public double Minimum { get => (double)GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    /// <summary>Upper end of the axis. NaN, the default, fits it to the data.</summary>
    public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public FreezableCollection<ChartLimit> Limits { get => (FreezableCollection<ChartLimit>)GetValue(LimitsProperty); set => SetValue(LimitsProperty, value); }
    /// <summary>Background of the tooltip.</summary>
    public Brush? TipBrush { get => (Brush?)GetValue(TipBrushProperty); set => SetValue(TipBrushProperty, value); }

    protected override Size NaturalSize => new(420, 240);

    /// <summary>The drawing area inside the axes, as last drawn.</summary>
    internal Rect Plot { get; private protected set; }
    internal (double Min, double Max) Axis { get; private protected set; } = (0, 1);

    /// <summary>On a logarithmic axis equal distances are equal factors. It has no zero, so what is not above zero is left out.</summary>
    private protected virtual bool HasLogAxis => false;

    internal double Y(double value) => Plot.Bottom - Scale.Part(value, Axis.Min, Axis.Max, HasLogAxis) * Plot.Height;

    /// <summary>What the numbers of the axis are, times the value. The value stays as the app gave it.</summary>
    private protected virtual double ShownFactor => 1;
    private protected virtual string? ShownUnit => Unit;

    internal string ValueText(double value) => double.IsFinite(value) ? $"{(value * ShownFactor).ToString(Format, CultureInfo.CurrentCulture)} {ShownUnit}".Trim() : UiTexts.Get("No signal");

    internal Brush SeriesBrush(int slot) => TryFindResource("Ui.Brush.Series." + (slot + 1)) as Brush ?? AccentBrush ?? Brushes.SteelBlue;

    /// <summary>The upper end of the axis when it is not a round number that fits the data.</summary>
    private protected virtual double FixedMaximum => Maximum;

    /// <summary>The room to the left of the plot, for charts that line up with others.</summary>
    private protected virtual double AlignLeft(double needed) => needed;

    private IEnumerable<ChartLimit> ShownLimits => (Limits ?? []).Where(l => double.IsFinite(l.Value) && (!HasLogAxis || l.Value > 0));

    /// <summary>Draws title, grid and value axis from <paramref name="top"/> down, and sets <see cref="Plot"/>.</summary>
    private protected bool DrawAxes(DrawingContext context, Size size, double top, double min, double max)
    {
        foreach (var limit in ShownLimits) (min, max) = (Math.Min(min, limit.Value), Math.Max(max, limit.Value));
        if (!double.IsFinite(min) || !double.IsFinite(max) || HasLogAxis && min <= 0) (min, max) = HasLogAxis ? (1, 10) : (0, 1);
        var line = Text("0", SmallSize, SecondaryBrush).Height;
        var height = size.Height - top - line - 8 - line / 2;
        if (height < 20) return false;
        var count = Math.Clamp((int)(height / 40), 2, 8);
        var factor = ShownFactor;
        (min, max) = Ends(min * factor, max * factor, Minimum * factor, FixedMaximum * factor, count, HasLogAxis);
        Axis = (min / factor, max / factor);
        var ticks = TicksOf(min, max, count, HasLogAxis).Select(t => (t.Value, Text: Text(t.Text, SmallSize, SecondaryBrush))).ToArray();
        var left = AlignLeft(Math.Ceiling(ticks.Select(t => t.Text.Width).DefaultIfEmpty().Max()) + 8);
        if (size.Width - left - 8 < 20) return false;
        Plot = new Rect(left, top + line / 2, size.Width - left - 8, height);
        foreach (var (value, text) in ticks)
        {
            var y = Math.Round(Y(value / factor)) + 0.5;
            DrawGridLine(context, new Point(Plot.Left, y), new Point(Plot.Right, y), text.Width > 0);
            context.DrawText(text, new Point(left - 8 - text.Width, y - text.Height / 2));
        }
        return true;
    }

    private static (double Min, double Max) Ends(double min, double max, double fixedMin, double fixedMax, int count, bool isLog)
    {
        (min, max) = isLog ? Scale.RoundLog(min, max) : Scale.Round(min, max, count);
        if (double.IsFinite(fixedMin) && (!isLog || fixedMin > 0)) min = fixedMin;
        if (double.IsFinite(fixedMax) && (!isLog || fixedMax > 0)) max = fixedMax;
        return max > min ? (min, max) : (min, isLog ? min * 10 : min + 1);
    }

    /// <summary>The lines of the grid. Those between the numbers of a logarithmic axis have no text.</summary>
    private static IEnumerable<(double Value, string Text)> TicksOf(double min, double max, int count, bool isLog)
    {
        if (isLog) return Scale.LogTicks(min, max, count).Select(t => (t.Value, t.HasText ? Scale.LogText(t.Value) : ""));
        var step = Scale.Step(max - min, count);
        return Scale.Ticks(min, max, count).Select(t => (t, Scale.Text(t, step)));
    }

    private void DrawGridLine(DrawingContext context, Point from, Point to, bool hasText)
    {
        if (!hasText) context.PushOpacity(0.5);
        context.DrawLine(new Pen(TrackBrush, 1), from, to);
        if (!hasText) context.Pop();
    }

    /// <summary>Draws the grid and the numbers of an axis below <see cref="Plot"/>, and gives its ends. An end that is not NaN is used as it is. The numbers are the values times the factor, plus the offset.</summary>
    private protected (double Min, double Max) DrawXAxis(DrawingContext context, Size size, double min, double max, double fixedMin, double fixedMax, bool isLog, double factor = 1, double offset = 0)
    {
        var count = Math.Clamp((int)(Plot.Width / 70), 2, 10);
        double Shown(double value) => value * factor + offset;
        (min, max) = Ends(Shown(min), Shown(max), Shown(fixedMin), Shown(fixedMax), count, isLog);
        var right = double.NegativeInfinity;
        foreach (var (tick, words) in TicksOf(min, max, count, isLog))
        {
            var x = Math.Round(Plot.Left + Scale.Part(tick, min, max, isLog) * Plot.Width) + 0.5;
            DrawGridLine(context, new Point(x, Plot.Top), new Point(x, Plot.Bottom), words.Length > 0);
            var text = Text(words, SmallSize, SecondaryBrush);
            var left = Math.Clamp(x - text.Width / 2, 0, Math.Max(size.Width - text.Width, 0));
            if (words.Length == 0 || left < right + 6) continue;
            context.DrawText(text, new Point(left, Plot.Bottom + 6));
            right = left + text.Width;
        }
        context.DrawLine(new Pen(LineBrush, 1), new Point(Plot.Left, Math.Round(Plot.Bottom) + 0.5), new Point(Plot.Right, Math.Round(Plot.Bottom) + 0.5));
        return ((min - offset) / factor, (max - offset) / factor);
    }

    /// <summary>Says that there is nothing to show.</summary>
    private protected void DrawNothing(DrawingContext context, Size size, double top, string? words = null)
    {
        var empty = Text(words ?? UiTexts.Get("No data"), FontSize, SecondaryBrush, maxWidth: size.Width);
        context.DrawText(empty, new Point((size.Width - empty.Width) / 2, (size.Height + top - empty.Height) / 2));
    }

    private protected double DrawTitle(DrawingContext context, Size size)
    {
        var title = string.Join(", ", new[] { Label, ShownUnit }.Where(t => !string.IsNullOrEmpty(t)));
        if (title.Length == 0) return 0;
        var text = Text(title, FontSize, Foreground, bold: true, maxWidth: size.Width);
        context.DrawText(text, default);
        return text.Height + 6;
    }

    private protected void DrawLimitLines(DrawingContext context)
    {
        foreach (var limit in ShownLimits.Where(l => l.Value >= Axis.Min && l.Value <= Axis.Max))
        {
            var y = Math.Round(Y(limit.Value)) + 0.5;
            context.DrawLine(new Pen(SecondaryBrush, 1.5) { DashStyle = new DashStyle([4, 2.7], 0), DashCap = PenLineCap.Flat }, new Point(Plot.Left, y), new Point(Plot.Right, y));
        }
    }

    private protected double DrawLegend(DrawingContext context, Size size, double top, IEnumerable<(string Name, Brush Brush)> names)
    {
        double x = 0, line = 0;
        foreach (var (name, brush) in names)
        {
            var text = Text(name, SmallSize, SecondaryBrush, maxWidth: Math.Max(size.Width - 20, 1));
            line = text.Height + 4;
            if (x > 0 && x + 20 + text.Width > size.Width) (x, top) = (0, top + line);
            context.DrawLine(new Pen(brush, 2), new Point(x, top + text.Height / 2), new Point(x + 14, top + text.Height / 2));
            context.DrawText(text, new Point(x + 20, top));
            x += 20 + text.Width + 16;
        }
        return top + line + 2;
    }

    /// <summary>The times below <see cref="Plot"/>.</summary>
    private protected void DrawTimeAxis(DrawingContext context, DateTime from, DateTime to)
    {
        context.DrawLine(new Pen(LineBrush, 1), new Point(Plot.Left, Math.Round(Plot.Bottom) + 0.5), new Point(Plot.Right, Math.Round(Plot.Bottom) + 0.5));
        var step = TrendLines.Step(to - from, (int)(Plot.Width / 80));
        var format = step < TimeSpan.FromMinutes(1) ? "T" : step < TimeSpan.FromDays(1) ? "t" : "d";
        var right = double.NegativeInfinity;
        foreach (var time in TrendLines.Marks(from, to, step))
        {
            var text = Text(time.ToString(format, CultureInfo.CurrentCulture), SmallSize, SecondaryBrush);
            var x = Math.Clamp(Plot.Left + (time - from) / (to - from) * Plot.Width - text.Width / 2, 0, Math.Max(0, RenderSize.Width - text.Width));
            if (x < right + 8) continue;
            context.DrawText(text, new Point(x, Plot.Bottom + 6));
            right = x + text.Width;
        }
    }

    // Beside the line where no data is, or else at its start, over the data.
    private protected void DrawLimitNames(DrawingContext context, IReadOnlyList<Rect> data)
    {
        LimitNames.Clear();
        foreach (var limit in ShownLimits.Where(l => l.Value >= Axis.Min && l.Value <= Axis.Max))
        {
            var text = Text($"{limit.Name} {ValueText(limit.Value)}".Trim(), SmallSize, Foreground, maxWidth: Plot.Width);
            double line = Y(limit.Value), above = line - text.Height - 3, below = line + 3;
            var rows = new[] { above, below }.Where(y => y >= Plot.Top && y + text.Height <= Plot.Bottom).DefaultIfEmpty(below).ToArray();
            var room = Math.Max(Plot.Width - text.Width - 8, 0);
            var places = rows.SelectMany(y => Enumerable.Range(0, 21).Select(i => new Rect(Plot.Left + 4 + room * i / 20, y, text.Width, text.Height)));
            var taken = data.Concat(LimitNames).ToArray();
            var place = places.Where(p => !taken.Any(Rect.Inflate(p, 3, 0).IntersectsWith)).DefaultIfEmpty(new Rect(Plot.Left + 4, rows[0], text.Width, text.Height)).First();
            LimitNames.Add(place);
            context.DrawText(text, place.TopLeft);
        }
    }

    /// <summary>The color of a value between the ends of <see cref="Axis"/>.</summary>
    private protected Color ColorOf(ColorScale colors, double value)
    {
        var part = Axis.Max > Axis.Min ? Math.Clamp((value - Axis.Min) / (Axis.Max - Axis.Min), 0, 1) : 0.5;
        var color = ColorTable.Of(colors)[(int)Math.Round(part * 255)];
        return Color.FromRgb((byte)(color >> 16), (byte)(color >> 8), (byte)color);
    }

    private string EndText(double end) => end.ToString(Format, CultureInfo.CurrentCulture);

    /// <summary>The room that <see cref="DrawStrip"/> needs to the right of the plot.</summary>
    private protected double StripWidth => 12 + 14 + 6 + Math.Max(Text(EndText(Axis.Max), SmallSize, SecondaryBrush).Width, Text(EndText(Axis.Min), SmallSize, SecondaryBrush).Width);

    /// <summary>What the colors stand for, to the right of the plot.</summary>
    private protected void DrawStrip(DrawingContext context, ColorScale colors)
    {
        var strip = new Rect(Plot.Right + 12, Plot.Top, 14, Plot.Height);
        var stops = new GradientStopCollection(Enumerable.Range(0, 17).Select(i => new GradientStop(ColorOf(colors, Axis.Max - (Axis.Max - Axis.Min) * i / 16), i / 16.0)));
        context.DrawRectangle(new LinearGradientBrush(stops, 90), new Pen(LineBrush, 1), strip);
        var low = Text(EndText(Axis.Min), SmallSize, SecondaryBrush);
        context.DrawText(Text(EndText(Axis.Max), SmallSize, SecondaryBrush), new Point(strip.Right + 6, strip.Top));
        if (strip.Height > 2.5 * low.Height) context.DrawText(low, new Point(strip.Right + 6, strip.Bottom - low.Height));
    }

    internal List<Rect> LimitNames { get; } = [];

    /// <summary>A box beside the point: a heading, then rows with an optional color key.</summary>
    private protected void DrawTip(DrawingContext context, Point at, string heading, IReadOnlyList<(Brush? Key, string Name, string Value)> rows)
    {
        var title = Text(heading, SmallSize, SecondaryBrush);
        var texts = rows.Select(r => (r.Key, Name: Text(r.Name, SmallSize, SecondaryBrush, maxWidth: 160), Value: Text(r.Value, SmallSize, Foreground, bold: true))).ToArray();
        var key = rows.Any(r => r.Key is not null) ? 18 : 0;
        var names = texts.Select(t => t.Name.Width).DefaultIfEmpty().Max();
        var width = Math.Max(title.Width, key + names + (names > 0 ? 12 : 0) + texts.Select(t => t.Value.Width).DefaultIfEmpty().Max()) + 20;
        var line = title.Height + 3;
        var box = new Rect(at.X + 12, Plot.Top + 4, width, line * (rows.Count + 1) + 13);
        if (box.Right > RenderSize.Width) box.X = Math.Max(0, at.X - 12 - width);
        context.DrawRoundedRectangle(TipBrush, new Pen(LineBrush, 1), box, 5, 5);
        context.DrawText(title, new Point(box.X + 10, box.Y + 7));
        for (var i = 0; i < texts.Length; i++)
        {
            var y = box.Y + 8 + line * (i + 1);
            if (texts[i].Key is { } brush) context.DrawLine(new Pen(brush, 2), new Point(box.X + 10, y + line / 2 - 1), new Point(box.X + 22, y + line / 2 - 1));
            context.DrawText(texts[i].Name, new Point(box.X + 10 + key, y));
            context.DrawText(texts[i].Value, new Point(box.Right - 10 - texts[i].Value.Width, y));
        }
    }

    private protected abstract void PointAt(Point at);
    private protected abstract void MovePointer(int steps);
    private protected abstract void ClearPointer();
    /// <summary>Closes the tooltip.</summary>
    internal void HidePointer() => ClearPointer();

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var at = e.GetPosition(this);
        if (at.X >= Plot.Left - 8 && at.X <= Plot.Right + 8 && at.Y >= Plot.Top - 8) PointAt(at); else ClearPointer();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        ClearPointer();
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        ClearPointer();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled) return;
        if (e.Key is Key.Left or Key.Right) MovePointer(e.Key == Key.Left ? -1 : 1);
        else if (e.Key == Key.Escape && IsPointing) ClearPointer();
        else return;
        e.Handled = true;
    }

    private protected abstract bool IsPointing { get; }
}
