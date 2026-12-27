using System.Globalization;
using System.Windows;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>The values of a <see cref="VibrationTrend"/> over the zones from good to damage, with the repairs, and where the vibration goes.</summary>
public class UiVibrationTrend : UiChart
{
    public static readonly DependencyProperty TrendProperty = DependencyProperty.Register(nameof(Trend), typeof(VibrationTrend), typeof(UiVibrationTrend),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((UiVibrationTrend)d).Listen((VibrationTrend?)e.OldValue, (VibrationTrend?)e.NewValue)));
    public static readonly DependencyProperty UnitsProperty = DependencyProperty.Register(nameof(Units), typeof(ChartUnits), typeof(UiVibrationTrend),
        new FrameworkPropertyMetadata(ChartUnits.Metric, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiVibrationTrend)d).Refresh()));

    private (DateTime From, DateTime To) _time;
    private int? _pointer;
    private string _description;

    public UiVibrationTrend() => _description = Description;

    public VibrationTrend? Trend { get => (VibrationTrend?)GetValue(TrendProperty); set => SetValue(TrendProperty, value); }
    /// <summary>mm/s, or in/s. Both are effective values (RMS).</summary>
    public ChartUnits Units { get => (ChartUnits)GetValue(UnitsProperty); set => SetValue(UnitsProperty, value); }

    public IReadOnlyList<InstrumentFinding> Findings { get; private set; } = [];

    protected override Size NaturalSize => new(520, 300);
    private protected override bool IsPointing => _pointer is not null;
    internal int? Pointed => _pointer;
    private protected override double ShownFactor => VibrationTrend.UnitOf(Units).Factor;
    private protected override string? ShownUnit => VibrationTrend.UnitOf(Units).Unit;

    // Weak, because a trend lives longer than the page that shows it.
    private void Listen(VibrationTrend? before, VibrationTrend? now)
    {
        if (before is not null) WeakEventManager<VibrationTrend, EventArgs>.RemoveHandler(before, nameof(VibrationTrend.Changed), OnChanged);
        if (now is not null) WeakEventManager<VibrationTrend, EventArgs>.AddHandler(now, nameof(VibrationTrend.Changed), OnChanged);
        _pointer = null;
        Refresh();
    }

    private void OnChanged(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        Findings = Trend?.Check(Units) ?? [];
        var old = _description;
        _description = Description;
        RaiseDescriptionChanged(old);
        InvalidateVisual();
    }

    private string Value(double value) => VibrationTrend.ValueText(value, Units);

    private static (Tone Tone, string Text) ZoneText(char zone) => zone switch
    {
        'A' => (Tone.Success, UiTexts.Get("Zone A, like new")), 'B' => (Tone.Success, UiTexts.Get("Zone B, good to run")), 'C' => (Tone.Warning, UiTexts.Get("Zone C, not for long")), _ => (Tone.Danger, UiTexts.Get("Zone D, damage")),
    };

    public override string Description => Trend is not { Values.Count: > 0 } trend ? UiTexts.Get("No data")
        : $"{Value(trend.Values[^1].Value)}, {ZoneText(trend.Zones.ZoneOf(trend.Values[^1].Value)).Text}" + string.Concat(Findings.Select(f => ". " + f.Text));

    protected override void Draw(DrawingContext context, Size size)
    {
        Plot = Rect.Empty;
        var title = Text($"{(string.IsNullOrEmpty(Label) ? Trend?.Name : Label)}, {ShownUnit} RMS".TrimStart(',', ' '), FontSize, Foreground, bold: true, maxWidth: size.Width);
        context.DrawText(title, default);
        var top = title.Height + 6;
        if (Trend is not { Values.Count: > 0 } trend)
        {
            DrawNothing(context, size, top);
            return;
        }
        var line = Text("0", SmallSize, Foreground).Height;
        var last = trend.Values[^1];
        var (tone, zone) = ZoneText(trend.Zones.ZoneOf(last.Value));
        DrawState(context, tone, $"{Value(last.Value)}, {zone}", new Point(0, top), size.Width);
        top += line + 4;
        var bottom = size.Height;
        foreach (var finding in Findings.Take(Math.Max((int)((size.Height - top - 110) / (line + 4)), 0)).Reverse())
        {
            bottom -= line + 4;
            DrawState(context, finding.Tone, finding.Text, new Point(0, bottom + 2), size.Width);
        }

        var zones = trend.Zones;
        var reached = new[] { zones.Acceptable, zones.Poor }.Select(trend.Reaches).OfType<DateTime>().ToArray();
        var from = trend.Values[0].Time;
        var length = last.Time - from;
        if (length < TimeSpan.FromDays(1)) length = TimeSpan.FromDays(1);
        // As far as the next end, but the time that was keeps the most of the room.
        var ahead = reached.Length == 0 ? TimeSpan.Zero : reached.Select(r => r - last.Time).Where(r => r <= length * 0.6).DefaultIfEmpty(length * 0.3).Max() * 1.08;
        _time = (from, from + length + ahead);
        if (!DrawAxes(context, new Size(size.Width, bottom), top, 0, Math.Max(trend.Values.Max(v => v.Value), zones.Poor * 1.15))) { Plot = Rect.Empty; return; }
        DrawTimeAxis(context, _time.From, _time.To);

        // The zones, with their names at the right.
        (char Zone, double From, double To, Brush? Brush, double Strength)[] bands =
        [
            ('A', 0, zones.Good, SuccessBrush, 0.2), ('B', zones.Good, zones.Acceptable, SuccessBrush, 0.08), ('C', zones.Acceptable, zones.Poor, WarningBrush, 0.16), ('D', zones.Poor, double.PositiveInfinity, DangerBrush, 0.18),
        ];
        foreach (var band in bands)
        {
            double low = Math.Clamp(Y(band.From), Plot.Top, Plot.Bottom), high = double.IsFinite(band.To) ? Math.Clamp(Y(band.To), Plot.Top, Plot.Bottom) : Plot.Top;
            if (low - high < 1) continue;
            context.PushOpacity(band.Strength);
            context.DrawRectangle(band.Brush, null, new Rect(Plot.Left, high, Plot.Width, low - high));
            context.Pop();
            context.DrawLine(new Pen(LineBrush, 1), new Point(Plot.Left, Math.Round(high) + 0.5), new Point(Plot.Right, Math.Round(high) + 0.5));
            var name = Text(band.Zone.ToString(), SmallSize, Foreground, bold: true);
            if (low - high >= name.Height) context.DrawText(name, new Point(Plot.Right - name.Width - 5, (low + high - name.Height) / 2));
        }
        foreach (var (time, text) in trend.Repairs.Where(r => r.Time >= _time.From && r.Time <= _time.To))
        {
            var x = Math.Round(X(time)) + 0.5;
            context.DrawLine(new Pen(Foreground, 1) { DashStyle = new DashStyle([3, 3], 0) }, new Point(x, Plot.Top), new Point(x, Plot.Bottom));
            var name = Text(text, SmallSize, Foreground, maxWidth: Math.Max(Plot.Width / 3, 20));
            context.DrawText(name, new Point(x + 5 + name.Width <= Plot.Right - 16 ? x + 5 : x - 5 - name.Width, Plot.Top + 2));
        }

        context.PushClip(new RectangleGeometry(Rect.Inflate(Plot, 0, 1)));
        // A repair cuts the line.
        var pen = new Pen(AccentBrush, 2) { LineJoin = PenLineJoin.Round };
        var part = new List<TrendPoint>();
        for (var i = 0; i < trend.Values.Count; i++)
        {
            if (part.Count > 0 && trend.Repairs.Any(r => r.Time > part[^1].Time && r.Time <= trend.Values[i].Time)) Finish();
            part.Add(trend.Values[i]);
        }
        Finish();
        if (Plot.Width / trend.Values.Count > 7)
            foreach (var value in trend.Values) context.DrawEllipse(AccentBrush, null, new Point(X(value.Time), Y(value.Value)), 2.5, 2.5);
        if (reached.Length > 0 && trend.Line is { } direction)
            context.DrawLine(new Pen(Foreground, 2) { DashStyle = new DashStyle([2, 2], 0), DashCap = PenLineCap.Flat }, new Point(X(last.Time), Y(direction.Value)), new Point(X(_time.To), Y(direction.Value + direction.PerDay * (_time.To - last.Time).TotalDays)));
        context.Pop();
        context.DrawEllipse(BrushFor(tone), new Pen(Background, 2), new Point(X(last.Time), Y(last.Value)), 5, 5);
        DrawLimitLines(context);
        DrawLimitNames(context, []);

        if (_pointer is not { } index || index >= trend.Values.Count) return;
        var pointed = trend.Values[index];
        var at = X(pointed.Time);
        context.DrawLine(new Pen(LineBrush, 1), new Point(at, Plot.Top), new Point(at, Plot.Bottom));
        DrawTip(context, new Point(at, Plot.Top), pointed.Time.ToString("g", CultureInfo.CurrentCulture), [(AccentBrush, UiTexts.Get("Vibration"), Value(pointed.Value)), (null, UiTexts.Get("Zone"), trend.Zones.ZoneOf(pointed.Value).ToString())]);

        void Finish()
        {
            if (part.Count > 0) context.DrawGeometry(null, pen, TrendLines.Build(part, X, (t, v) => new Point(X(t), Y(v))));
            part.Clear();
        }
    }

    private double X(DateTime time) => Plot.Left + (time - _time.From) / (_time.To - _time.From) * Plot.Width;

    private protected override void PointAt(Point at)
    {
        if (Plot.IsEmpty || Trend is not { Values.Count: > 0 } trend) return;
        var near = Enumerable.Range(0, trend.Values.Count).MinBy(i => Math.Abs(X(trend.Values[i].Time) - at.X));
        SetPointer(Math.Abs(X(trend.Values[near].Time) - at.X) < 24 ? near : null);
    }

    private protected override void MovePointer(int steps)
    {
        if (Trend is { Values.Count: > 0 } trend) SetPointer(_pointer is { } p ? Math.Clamp(p + steps, 0, trend.Values.Count - 1) : trend.Values.Count - 1);
    }

    private protected override void ClearPointer() => SetPointer(null);

    private void SetPointer(int? index)
    {
        if (_pointer == index) return;
        _pointer = index;
        InvalidateVisual();
    }
}
