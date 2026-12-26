using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

/// <summary>Lines over time, for live or recorded values that share one unit. Up to eight series.</summary>
public class UiTrendChart : UiTimeChart
{
    public const int MaxSeries = 8;

    private readonly TrendSeriesCollection _series;
    private readonly List<Rect> _drawn = []; // boxes around the line pieces of the last drawing
    private DateTime? _pointer;

    // Another newest reading moves the time of all charts that share it.
    public UiTrendChart() => _series = new TrendSeriesCollection(MaxSeries, () => { if (TimeView is { } view) view.Redraw(); else InvalidateVisual(); });

    public ObservableCollection<TrendSeries> Series => _series;

    internal override (DateTime From, DateTime To)? OwnData => Series.Where(s => s.Count > 0).ToArray() is { Length: > 0 } filled ? (filled.Min(s => s[0].Time), filled.Max(s => s[^1].Time)) : null;

    internal int SlotOf(TrendSeries series) => _series.SlotOf(series);
    internal DateTime? Pointer => TimeView is { } view ? view.Pointer : _pointer;
    private protected override bool IsPointing => Pointer is not null;

    public override string Description
    {
        get
        {
            var latest = Series.Where(s => s.Count > 0).Select(s => $"{s.Name} {ValueText(s[^1].Value)}").ToArray();
            return latest.Length == 0 ? UiTexts.Get("No data") : string.Join(", ", latest) + LookingBack;
        }
    }

    protected override void Draw(DrawingContext context, Size size)
    {
        var top = DrawTitle(context, size);
        if (Series.Count > 1) top = DrawLegend(context, size, top, Series.Select(s => (s.Name, SeriesBrush(SlotOf(s)))));
        var filled = Series.Where(s => s.Count > 0).ToArray();
        if (!FindTime() || filled.Length == 0)
        {
            var empty = Text(UiTexts.Get("No data"), FontSize, SecondaryBrush);
            context.DrawText(empty, new Point((size.Width - empty.Width) / 2, (size.Height + top - empty.Height) / 2));
            return;
        }
        var (from, to) = Time;
        double min = double.PositiveInfinity, max = double.NegativeInfinity;
        foreach (var series in filled)
            for (var i = series.IndexAt(from); i < series.Count && series[i].Time <= to; i++) Take(series[i].Value);
        // Between two readings, the line from one to the other.
        if (min > max)
            foreach (var series in filled)
                if (series.IndexAt(from) is var next && next > 0 && next < series.Count) { Take(series[next - 1].Value); Take(series[next].Value); }
        void Take(double value)
        {
            if (double.IsFinite(value)) (min, max) = (Math.Min(min, value), Math.Max(max, value));
        }
        if (!DrawAxes(context, size, top, min, max)) return;
        DrawTimeAxis(context, from, to);
        DrawLimitLines(context);

        _drawn.Clear();
        context.PushClip(new RectangleGeometry(Rect.Inflate(Plot, 0, 1)));
        foreach (var series in filled)
            context.DrawGeometry(null, new Pen(SeriesBrush(SlotOf(series)), 2) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, LineOf(series));
        context.Pop();
        foreach (var series in filled)
            if (Pointer is null) Dot(series, series[^1]);
        DrawLimitNames(context, _drawn);
        DrawLiveButton(context);
        if (Pointer is { } pointer) DrawPointer(context, filled, pointer);

        void Dot(TrendSeries series, TrendPoint point)
        {
            if (!double.IsFinite(point.Value) || point.Value < Axis.Min || point.Value > Axis.Max || point.Time < from || point.Time > to) return;
            context.DrawEllipse(SeriesBrush(SlotOf(series)), new Pen(Background, 2), new Point(X(point.Time), Y(point.Value)), 5, 5);
        }
    }

    private void DrawPointer(DrawingContext context, TrendSeries[] filled, DateTime pointer)
    {
        if (pointer < Time.From || pointer > Time.To) return;
        var x = X(pointer);
        context.DrawLine(new Pen(LineBrush, 1), new Point(x, Plot.Top), new Point(x, Plot.Bottom));
        var rows = new List<(Brush?, string, string)>();
        foreach (var series in filled)
        {
            var point = series.Nearest(pointer)!.Value;
            // Not a value from far away, when a series has stopped or not started.
            if (Math.Abs(X(point.Time) - x) > 12) point = new(pointer, double.NaN);
            else if (point.Value >= Axis.Min && point.Value <= Axis.Max)
                context.DrawEllipse(SeriesBrush(SlotOf(series)), new Pen(Background, 2), new Point(X(point.Time), Y(point.Value)), 5, 5);
            rows.Add((SeriesBrush(SlotOf(series)), series.Name, ValueText(point.Value)));
        }
        rows.AddRange((Limits ?? []).Where(l => double.IsFinite(l.Value)).Select(l => ((Brush?)null, l.Name, ValueText(l.Value))));
        DrawTip(context, new Point(x, Plot.Top), pointer.ToString("G", CultureInfo.CurrentCulture), rows);
    }

    internal StreamGeometry LineOf(TrendSeries series) =>
        TrendLines.Build(series, Time.From, Time.To, X, (time, value) => new Point(X(time), Y(value)), boxes: _drawn);

    private protected override void PointAt(Point at)
    {
        if (Time.To <= Time.From || Plot.Width <= 0) return;
        var time = TimeAt(at.X);
        // Onto the nearest reading of any series.
        SetPointer(Series.Select(s => s.Nearest(time)).Where(p => p is not null).Select(p => p!.Value.Time)
            .Where(t => t >= Time.From && t <= Time.To).OrderBy(t => (t - time).Duration()).Cast<DateTime?>().FirstOrDefault());
    }

    private protected override void MovePointer(int steps)
    {
        if (Series.FirstOrDefault(s => s.Count > 0) is not { } series) return;
        var last = series.IndexAt(Time.To);
        if (last == series.Count || series[last].Time > Time.To) last--;
        var first = series.IndexAt(Time.From);
        if (last < first) return;
        SetPointer(series[Math.Clamp(Pointer is { } pointer ? series.IndexAt(pointer) + steps : last, first, last)].Time);
    }

    private protected override void ClearPointer() => SetPointer(null);

    private void SetPointer(DateTime? time)
    {
        if (TimeView is { } view) { view.Pointer = time; return; }
        if (_pointer == time) return;
        _pointer = time;
        InvalidateVisual();
    }
}
