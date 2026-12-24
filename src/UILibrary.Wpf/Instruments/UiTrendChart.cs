using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

/// <summary>Lines over time, for live or recorded values that share one unit. Up to eight series.</summary>
public class UiTrendChart : UiChart
{
    public const int MaxSeries = 8;

    public static readonly DependencyProperty SpanProperty = DependencyProperty.Register(nameof(Span), typeof(TimeSpan), typeof(UiTrendChart),
        Meta(TimeSpan.Zero), v => (TimeSpan)v >= TimeSpan.Zero);

    private readonly TrendSeriesCollection _series;
    private readonly List<Rect> _drawn = []; // boxes around the line pieces of the last drawing
    private DateTime? _pointer;
    private (DateTime From, DateTime To) _time;

    public UiTrendChart() => _series = new TrendSeriesCollection(MaxSeries, InvalidateVisual);

    public ObservableCollection<TrendSeries> Series => _series;

    /// <summary>How far back to show from the newest point. Zero, the default, shows everything.</summary>
    public TimeSpan Span { get => (TimeSpan)GetValue(SpanProperty); set => SetValue(SpanProperty, value); }

    internal int SlotOf(TrendSeries series) => _series.SlotOf(series);
    internal DateTime? Pointer => _pointer;
    private protected override bool IsPointing => _pointer is not null;

    public override string Description
    {
        get
        {
            var latest = Series.Where(s => s.Count > 0).Select(s => $"{s.Name} {ValueText(s[^1].Value)}").ToArray();
            return latest.Length == 0 ? "No data" : string.Join(", ", latest);
        }
    }

    protected override void Draw(DrawingContext context, Size size)
    {
        var top = DrawTitle(context, size);
        if (Series.Count > 1) top = DrawLegend(context, size, top, Series.Select(s => (s.Name, SeriesBrush(SlotOf(s)))));
        var filled = Series.Where(s => s.Count > 0).ToArray();
        if (filled.Length == 0)
        {
            _time = default;
            var empty = Text("No data", FontSize, SecondaryBrush);
            context.DrawText(empty, new Point((size.Width - empty.Width) / 2, (size.Height + top - empty.Height) / 2));
            return;
        }
        var to = filled.Max(s => s[^1].Time);
        var from = Span > TimeSpan.Zero && to - DateTime.MinValue > Span ? to - Span : filled.Min(s => s[0].Time);
        if (from >= to) from = to.AddSeconds(-1);
        _time = (from, to);

        double min = double.PositiveInfinity, max = double.NegativeInfinity;
        foreach (var series in filled)
            for (var i = series.IndexAt(from); i < series.Count; i++)
                if (double.IsFinite(series[i].Value)) (min, max) = (Math.Min(min, series[i].Value), Math.Max(max, series[i].Value));
        if (!DrawAxes(context, size, top, min, max)) return;
        DrawTimeAxis(context, from, to);
        DrawLimitLines(context);

        _drawn.Clear();
        context.PushClip(new RectangleGeometry(Rect.Inflate(Plot, 0, 1)));
        foreach (var series in filled)
            context.DrawGeometry(null, new Pen(SeriesBrush(SlotOf(series)), 2) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, LineOf(series));
        context.Pop();
        foreach (var series in filled)
            if (_pointer is null) Dot(series, series[^1]);
        DrawLimitNames(context, _drawn);
        if (_pointer is { } pointer) DrawPointer(context, filled, pointer);

        void Dot(TrendSeries series, TrendPoint point)
        {
            if (!double.IsFinite(point.Value) || point.Value < Axis.Min || point.Value > Axis.Max || point.Time < from) return;
            context.DrawEllipse(SeriesBrush(SlotOf(series)), new Pen(Background, 2), new Point(X(point.Time), Y(point.Value)), 5, 5);
        }
    }

    private void DrawPointer(DrawingContext context, TrendSeries[] filled, DateTime pointer)
    {
        if (pointer < _time.From || pointer > _time.To) return;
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

    private double X(DateTime time) => Plot.Left + (time - _time.From) / (_time.To - _time.From) * Plot.Width;

    internal StreamGeometry LineOf(TrendSeries series) =>
        TrendLines.Build(series, _time.From, _time.To, X, (time, value) => new Point(X(time), Y(value)), boxes: _drawn);

    private protected override void PointAt(Point at)
    {
        if (_time.To <= _time.From || Plot.Width <= 0) return;
        var time = _time.From + (_time.To - _time.From) * Math.Clamp((at.X - Plot.Left) / Plot.Width, 0, 1);
        // Onto the nearest reading of any series.
        SetPointer(Series.Select(s => s.Nearest(time)).Where(p => p is not null).Select(p => p!.Value.Time)
            .Where(t => t >= _time.From).OrderBy(t => (t - time).Duration()).Cast<DateTime?>().FirstOrDefault());
    }

    private protected override void MovePointer(int steps)
    {
        if (Series.FirstOrDefault(s => s.Count > 0) is not { } series) return;
        var i = _pointer is { } pointer ? series.IndexAt(pointer) + steps : series.Count - 1;
        SetPointer(series[Math.Clamp(i, Math.Min(series.IndexAt(_time.From), series.Count - 1), series.Count - 1)].Time);
    }

    private protected override void ClearPointer() => SetPointer(null);

    private void SetPointer(DateTime? time)
    {
        if (_pointer == time) return;
        _pointer = time;
        InvalidateVisual();
    }
}
