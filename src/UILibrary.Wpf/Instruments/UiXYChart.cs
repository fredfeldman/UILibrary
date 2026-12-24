using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

public enum XYStyle { Line, Points, LineAndPoints }

/// <summary>A curve or a group of points of a <see cref="UiXYChart"/>, in the order given. It keeps the newest <see cref="Capacity"/> points. Use it on the UI thread.</summary>
public sealed class XYSeries
{
    private readonly List<Point> _points = [];

    public XYSeries(string name, IEnumerable<Point>? points = null, int capacity = 10_000)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 2);
        (Name, Capacity) = (name, capacity);
        AddRange(points ?? []);
    }

    public string Name { get; }
    public int Capacity { get; }
    public XYStyle Style { get; init; }
    /// <summary>Color slot, 0 to 7. Left out, it is the place in the chart.</summary>
    public int? ColorSlot { get; init; }
    /// <summary>NaN is a gap in the line.</summary>
    public IReadOnlyList<Point> Points => _points;

    public event EventHandler? Changed;

    public void Add(double x, double y) => AddRange([new Point(x, y)]);

    public void AddRange(IEnumerable<Point> points)
    {
        _points.AddRange(points);
        if (_points.Count > Capacity) _points.RemoveRange(0, _points.Count - Capacity);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        _points.Clear();
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>One value against another, such as the head of a pump over its flow, with the point where it works now.</summary>
public class UiXYChart : UiChart
{
    public const int MaxSeries = 8;

    private static DependencyProperty Add<T>(string name, T value) => DependencyProperty.Register(name, typeof(T), typeof(UiXYChart), Meta(value));
    public static readonly DependencyProperty XLabelProperty = Add<string?>(nameof(XLabel), null);
    public static readonly DependencyProperty XUnitProperty = Add<string?>(nameof(XUnit), null);
    public static readonly DependencyProperty XFormatProperty = Add(nameof(XFormat), "0.##");
    public static readonly DependencyProperty XMinimumProperty = Add(nameof(XMinimum), double.NaN);
    public static readonly DependencyProperty XMaximumProperty = Add(nameof(XMaximum), double.NaN);
    public static readonly DependencyProperty MarkProperty = Add<Point?>(nameof(Mark), null);
    public static readonly DependencyProperty MarkNameProperty = Add(nameof(MarkName), "Now");

    private readonly List<XYSeries> _followed = [];
    private (XYSeries Series, double At)? _pointer; // 2.5 is halfway from the third point to the fourth
    private (double Min, double Max) _x = (0, 1);

    public UiXYChart() => Series.CollectionChanged += (_, _) =>
    {
        if (Series.Count > MaxSeries) throw new InvalidOperationException($"This chart shows at most {MaxSeries} series. Use a second chart.");
        // Weak, because the series can outlive this.
        foreach (var series in _followed.Except(Series).ToList()) { WeakEventManager<XYSeries, EventArgs>.RemoveHandler(series, nameof(XYSeries.Changed), OnChanged); _followed.Remove(series); }
        foreach (var series in Series.Except(_followed).ToList()) { WeakEventManager<XYSeries, EventArgs>.AddHandler(series, nameof(XYSeries.Changed), OnChanged); _followed.Add(series); }
        _pointer = null;
        InvalidateVisual();
    };

    public ObservableCollection<XYSeries> Series { get; } = [];
    /// <summary>What goes from left to right, such as "Flow".</summary>
    public string? XLabel { get => (string?)GetValue(XLabelProperty); set => SetValue(XLabelProperty, value); }
    public string? XUnit { get => (string?)GetValue(XUnitProperty); set => SetValue(XUnitProperty, value); }
    public string XFormat { get => (string)GetValue(XFormatProperty); set => SetValue(XFormatProperty, value); }
    /// <summary>Left end of the axis. NaN, the default, fits it to the data.</summary>
    public double XMinimum { get => (double)GetValue(XMinimumProperty); set => SetValue(XMinimumProperty, value); }
    public double XMaximum { get => (double)GetValue(XMaximumProperty); set => SetValue(XMaximumProperty, value); }
    /// <summary>A marked point, such as where the pump works now. Null for none.</summary>
    public Point? Mark { get => (Point?)GetValue(MarkProperty); set => SetValue(MarkProperty, value); }
    public string MarkName { get => (string)GetValue(MarkNameProperty); set => SetValue(MarkNameProperty, value); }

    private void OnChanged(object? sender, EventArgs e) => InvalidateVisual();

    protected override Size NaturalSize => new(420, 280);
    private protected override bool IsPointing => _pointer is not null;
    internal double X(double value) => Plot.Left + (value - _x.Min) / (_x.Max - _x.Min) * Plot.Width;
    private Point Place(Point value) => new(X(value.X), Y(value.Y));
    private static bool IsReal(Point p) => double.IsFinite(p.X) && double.IsFinite(p.Y);
    private Brush BrushOf(XYSeries series) => SeriesBrush(Math.Clamp(series.ColorSlot ?? Series.IndexOf(series), 0, MaxSeries - 1));
    private string XText(double value) => $"{value.ToString(XFormat, CultureInfo.CurrentCulture)} {XUnit}".Trim();

    public override string Description => Mark is { } mark && IsReal(mark) ? $"{MarkName} {XText(mark.X)}, {ValueText(mark.Y)}"
        : Series.Any(s => s.Points.Any(IsReal)) ? string.Join(", ", Series.Select(s => s.Name)) : "No data";

    protected override void Draw(DrawingContext context, Size size)
    {
        Plot = Rect.Empty;
        var top = DrawTitle(context, size);
        if (Series.Count > 1) top = DrawLegend(context, size, top, Series.Select(s => (s.Name, BrushOf(s))));
        var all = Series.SelectMany(s => s.Points).Concat(Mark is { } m ? [m] : []).Where(IsReal).ToList();
        if (all.Count == 0)
        {
            var empty = Text("No data", FontSize, SecondaryBrush);
            context.DrawText(empty, new Point((size.Width - empty.Width) / 2, (size.Height + top - empty.Height) / 2));
            return;
        }
        var title = string.Join(", ", new[] { XLabel, XUnit }.Where(t => !string.IsNullOrEmpty(t)));
        var below = title.Length > 0 ? Text(title, SmallSize, SecondaryBrush, maxWidth: size.Width) : null;
        if (!DrawAxes(context, new Size(size.Width, size.Height - (below?.Height + 4 ?? 0)), top, all.Min(p => p.Y), all.Max(p => p.Y))) { Plot = Rect.Empty; return; }
        if (below is not null) context.DrawText(below, new Point(Plot.Left + Math.Max((Plot.Width - below.Width) / 2, 0), size.Height - below.Height));
        DrawXAxis(context, size, all.Min(p => p.X), all.Max(p => p.X));
        DrawLimitLines(context);

        var boxes = new List<Rect>();
        context.PushClip(new RectangleGeometry(Rect.Inflate(Plot, 1, 1)));
        foreach (var series in Series)
        {
            var brush = BrushOf(series);
            if (series.Style != XYStyle.Points) context.DrawGeometry(null, new Pen(brush, 2) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Line(series, boxes));
            if (series.Style == XYStyle.Line) continue;
            foreach (var point in series.Points.Where(IsReal)) context.DrawEllipse(brush, new Pen(Background, 1), Place(point), 4, 4);
        }
        if (Mark is { } mark && IsReal(mark))
        {
            // Lines to both axes, to read the numbers there.
            var at = Place(mark);
            var pen = new Pen(Foreground, 1) { DashStyle = new DashStyle([3, 3], 0) };
            context.DrawLine(pen, at, new Point(at.X, Plot.Bottom));
            context.DrawLine(pen, at, new Point(Plot.Left, at.Y));
            context.DrawEllipse(Background, new Pen(Foreground, 2.5), at, 5.5, 5.5);
            var text = Text(MarkName, SmallSize, Foreground, bold: true);
            var box = new Rect(at.X + 10 + text.Width > Plot.Right ? at.X - 10 - text.Width : at.X + 10, at.Y - text.Height - 4 < Plot.Top ? at.Y + 4 : at.Y - text.Height - 4, text.Width, text.Height);
            context.DrawText(text, box.TopLeft);
            boxes.Add(box);
        }
        context.Pop();
        DrawLimitNames(context, boxes);
        if (_pointer is not { } pointer || PointOf(pointer.Series, pointer.At) is not { } shown || !IsReal(shown)) return;
        context.DrawEllipse(BrushOf(pointer.Series), new Pen(Background, 2), Place(shown), 5, 5);
        DrawTip(context, new Point(Math.Clamp(X(shown.X), Plot.Left, Plot.Right), Plot.Top), pointer.Series.Name, [(null, XLabel ?? "X", XText(shown.X)), (BrushOf(pointer.Series), Label ?? "Y", ValueText(shown.Y))]);
    }

    private void DrawXAxis(DrawingContext context, Size size, double min, double max)
    {
        var count = Math.Clamp((int)(Plot.Width / 70), 2, 10);
        (min, max) = Scale.Round(min, max, count);
        if (double.IsFinite(XMinimum)) min = XMinimum;
        if (double.IsFinite(XMaximum)) max = XMaximum;
        if (!(max > min)) max = min + 1;
        _x = (min, max);
        var step = Scale.Step(max - min, count);
        var right = double.NegativeInfinity;
        foreach (var tick in Scale.Ticks(min, max, count))
        {
            var x = Math.Round(X(tick)) + 0.5;
            context.DrawLine(new Pen(TrackBrush, 1), new Point(x, Plot.Top), new Point(x, Plot.Bottom));
            var text = Text(Scale.Text(tick, step), SmallSize, SecondaryBrush);
            var left = Math.Clamp(x - text.Width / 2, 0, Math.Max(size.Width - text.Width, 0));
            if (left < right + 6) continue;
            context.DrawText(text, new Point(left, Plot.Bottom + 6));
            right = left + text.Width;
        }
        context.DrawLine(new Pen(LineBrush, 1), new Point(Plot.Left, Math.Round(Plot.Bottom) + 0.5), new Point(Plot.Right, Math.Round(Plot.Bottom) + 0.5));
    }

    private StreamGeometry Line(XYSeries series, List<Rect> boxes)
    {
        var geometry = new StreamGeometry();
        using var g = geometry.Open();
        Point? before = null;
        foreach (var point in series.Points)
        {
            if (!IsReal(point)) { before = null; continue; }
            var at = Place(point);
            // WPF cannot draw to places very far away.
            at = new Point(Math.Clamp(at.X, -1e5, 1e5), Math.Clamp(at.Y, -1e5, 1e5));
            if (before is null) g.BeginFigure(at, false, false);
            g.LineTo(at, true, true);
            boxes.Add(new Rect(before ?? at, at));
            before = at;
        }
        return geometry;
    }

    // ---- The pointer ----

    /// <summary>What the tooltip shows.</summary>
    internal (XYSeries Series, Point Value)? Pointed => _pointer is { } p && PointOf(p.Series, p.At) is { } value ? (p.Series, value) : null;

    private static Point? PointOf(XYSeries series, double at)
    {
        var i = (int)at;
        if (i >= series.Points.Count) return null;
        return at == i || i + 1 >= series.Points.Count ? series.Points[i] : series.Points[i] + (series.Points[i + 1] - series.Points[i]) * (at - i);
    }

    private protected override void PointAt(Point at)
    {
        if (Plot.IsEmpty) return;
        // The nearest place on any line, or point.
        (XYSeries, double)? best = null;
        var least = 30.0;
        foreach (var series in Series)
            for (var i = 0; i < series.Points.Count; i++)
            {
                if (!IsReal(series.Points[i])) continue;
                var from = Place(series.Points[i]);
                var along = 0.0;
                if (series.Style != XYStyle.Points && i + 1 < series.Points.Count && IsReal(series.Points[i + 1]) && Place(series.Points[i + 1]) - from is { LengthSquared: > 0 } way)
                    along = Math.Clamp((at - from) * way / way.LengthSquared, 0, 1);
                else way = default;
                var away = (from + way * along - at).Length;
                if (away < least) (least, best) = (away, (series, i + along));
            }
        SetPointer(best);
    }

    private protected override void MovePointer(int steps)
    {
        if (Series.FirstOrDefault(s => s.Points.Any(IsReal)) is not { } first) return;
        var (series, at) = _pointer ?? (first, steps > 0 ? -1 : first.Points.Count);
        var i = steps > 0 ? (int)Math.Floor(at) + 1 : (int)Math.Ceiling(at) - 1;
        while (i >= 0 && i < series.Points.Count && !IsReal(series.Points[i])) i += Math.Sign(steps);
        if (i >= 0 && i < series.Points.Count) SetPointer((series, i));
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key is Key.Up or Key.Down && Series.Where(s => s.Points.Any(IsReal)).ToList() is { Count: > 0 } filled)
        {
            var at = _pointer is { } p ? filled.IndexOf(p.Series) + (e.Key == Key.Up ? -1 : 1) : 0;
            var series = filled[Math.Clamp(at, 0, filled.Count - 1)];
            if (series != _pointer?.Series) SetPointer((series, series.Points.Select((point, i) => (point, i)).First(n => IsReal(n.point)).i));
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    private protected override void ClearPointer() => SetPointer(null);

    private void SetPointer((XYSeries, double)? pointer)
    {
        if (_pointer == pointer) return;
        _pointer = pointer;
        InvalidateVisual();
    }
}
