using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

public enum SparklineKind { Line, Columns }

/// <summary>A small chart without axes, for a table row or beside a number. It shows how a value moved, not how high it is.</summary>
public class UiSparkline : UiInstrument
{
    private static readonly FrameworkPropertyMetadataOptions Drawn = FrameworkPropertyMetadataOptions.AffectsRender;

    public static readonly DependencyProperty ValuesProperty = DependencyProperty.Register(nameof(Values), typeof(IEnumerable), typeof(UiSparkline),
        new FrameworkPropertyMetadata(null, Drawn, (d, e) => ((UiSparkline)d).OnValuesChanged(e.OldValue, e.NewValue)));
    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(nameof(Kind), typeof(SparklineKind), typeof(UiSparkline), new FrameworkPropertyMetadata(SparklineKind.Line, Drawn));
    public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(nameof(Minimum), typeof(double), typeof(UiSparkline), new FrameworkPropertyMetadata(double.NaN, Drawn));
    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(nameof(Maximum), typeof(double), typeof(UiSparkline), new FrameworkPropertyMetadata(double.NaN, Drawn));
    public static readonly DependencyProperty NormalFromProperty = DependencyProperty.Register(nameof(NormalFrom), typeof(double), typeof(UiSparkline), new FrameworkPropertyMetadata(double.NaN, Drawn));
    public static readonly DependencyProperty NormalToProperty = DependencyProperty.Register(nameof(NormalTo), typeof(double), typeof(UiSparkline), new FrameworkPropertyMetadata(double.NaN, Drawn));
    public static readonly DependencyProperty ShowLastProperty = DependencyProperty.Register(nameof(ShowLast), typeof(bool), typeof(UiSparkline), new FrameworkPropertyMetadata(true, Drawn));
    public static readonly DependencyProperty ShowExtremesProperty = DependencyProperty.Register(nameof(ShowExtremes), typeof(bool), typeof(UiSparkline), new FrameworkPropertyMetadata(false, Drawn));
    public static readonly DependencyProperty UnitProperty = DependencyProperty.Register(nameof(Unit), typeof(string), typeof(UiSparkline), new FrameworkPropertyMetadata(null));
    public static readonly DependencyProperty FormatProperty = DependencyProperty.Register(nameof(Format), typeof(string), typeof(UiSparkline), new FrameworkPropertyMetadata("0.##"));

    private const double Edge = 4; // room for the dots
    private List<TrendPoint>? _points; // null until read again. Without times, the time is the place in the list
    private string _told = "";

    // Words for the mouse too, made when they are needed. A ToolTip of the app replaces them.
    public UiSparkline() => SetCurrentValue(ToolTipProperty, "");

    /// <summary>The numbers, oldest first: any list of numbers, or a <see cref="TrendSeries"/>. An empty value or NaN is a gap. Changes of an <c>ObservableCollection</c> or a series show at once.</summary>
    [TypeConverter(typeof(DoubleCollectionConverter))]
    public IEnumerable? Values { get => (IEnumerable?)GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }
    /// <summary>A line for something measured all the time, or columns for amounts per day or month. Columns start at zero.</summary>
    public SparklineKind Kind { get => (SparklineKind)GetValue(KindProperty); set => SetValue(KindProperty, value); }
    /// <summary>The value at the lower edge. NaN, the default, fits it to the data. Set both ends to compare several sparklines.</summary>
    public double Minimum { get => (double)GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    /// <summary>The value at the upper edge. NaN, the default, fits it to the data.</summary>
    public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    /// <summary>Start of the normal range, drawn as a band. NaN means no lower end.</summary>
    public double NormalFrom { get => (double)GetValue(NormalFromProperty); set => SetValue(NormalFromProperty, value); }
    /// <summary>End of the normal range. NaN means no upper end.</summary>
    public double NormalTo { get => (double)GetValue(NormalToProperty); set => SetValue(NormalToProperty, value); }
    /// <summary>Marks the latest value.</summary>
    public bool ShowLast { get => (bool)GetValue(ShowLastProperty); set => SetValue(ShowLastProperty, value); }
    /// <summary>Marks the lowest and the highest value of a line.</summary>
    public bool ShowExtremes { get => (bool)GetValue(ShowExtremesProperty); set => SetValue(ShowExtremesProperty, value); }
    /// <summary>Unit in the tooltip and for screen readers.</summary>
    public string? Unit { get => (string?)GetValue(UnitProperty); set => SetValue(UnitProperty, value); }
    /// <summary>Number format in the tooltip and for screen readers.</summary>
    public string Format { get => (string)GetValue(FormatProperty); set => SetValue(FormatProperty, value); }

    protected override Size NaturalSize => new(120, 28);

    public override string Description
    {
        get
        {
            var real = Points.Where(p => double.IsFinite(p.Value)).Select(p => p.Value).ToList();
            if (real.Count == 0) return UiTexts.Get("No data");
            var last = Points[^1].Value;
            return UiTexts.Fill($"Latest {Words(last)}{(IsNormal(last) ? "" : UiTexts.Get(", outside the normal range"))}, lowest {Words(real.Min())}, highest {Words(real.Max())}");
        }
    }

    private string Words(double value) => double.IsFinite(value) ? $"{value.ToString(Format, CultureInfo.CurrentCulture)} {Unit}".Trim() : UiTexts.Get("no signal");
    private bool IsNormal(double value) => !(value < NormalFrom) && !(value > NormalTo);

    private List<TrendPoint> Points => _points ??= Read(Values);

    private static List<TrendPoint> Read(IEnumerable? values)
    {
        var points = new List<TrendPoint>();
        foreach (var value in values ?? Array.Empty<double>())
            points.Add(value is TrendPoint point ? point : new(new DateTime(points.Count), value switch
            {
                double number => number,
                null or DBNull => double.NaN,
                IConvertible number => Convert.ToDouble(number, CultureInfo.InvariantCulture),
                _ => throw new ArgumentException($"A sparkline shows numbers, and not {value.GetType().Name}. Bind it to a list of numbers or a TrendSeries."),
            }));
        return points;
    }

    private void OnValuesChanged(object? old, object? now)
    {
        // Weak, because the data lives longer than a row on screen.
        if (old is TrendSeries before) WeakEventManager<TrendSeries, EventArgs>.RemoveHandler(before, nameof(TrendSeries.Changed), OnSourceChanged);
        else if (old is INotifyCollectionChanged gone) CollectionChangedEventManager.RemoveHandler(gone, OnSourceChanged);
        if (now is TrendSeries series) WeakEventManager<TrendSeries, EventArgs>.AddHandler(series, nameof(TrendSeries.Changed), OnSourceChanged);
        else if (now is INotifyCollectionChanged list) CollectionChangedEventManager.AddHandler(list, OnSourceChanged);
        _points = null;
        TellDescriptionChanged();
    }

    private void OnSourceChanged(object? sender, EventArgs e)
    {
        _points = null;
        InvalidateVisual();
        TellDescriptionChanged();
    }

    protected override void OnToolTipOpening(ToolTipEventArgs e)
    {
        base.OnToolTipOpening(e);
        if (ToolTip is "") SetCurrentValue(ToolTipProperty, _told = string.IsNullOrEmpty(Label) ? Description : $"{Label}: {Description}");
    }

    protected override void OnToolTipClosing(ToolTipEventArgs e)
    {
        base.OnToolTipClosing(e);
        if (_told.Length > 0 && ToolTip is string text && text == _told) SetCurrentValue(ToolTipProperty, "");
    }

    protected override void Draw(DrawingContext context, Size size)
    {
        var points = Points;
        double low = double.PositiveInfinity, high = double.NegativeInfinity;
        foreach (var point in points)
            if (double.IsFinite(point.Value)) (low, high) = (Math.Min(low, point.Value), Math.Max(high, point.Value));
        if (low > high) return;
        var isColumns = Kind == SparklineKind.Columns;
        // Always from zero: a cut-off column misstates the comparison.
        var (min, max) = isColumns ? (Math.Min(low, 0), Math.Max(high, 0)) : (low, high);
        if (double.IsFinite(Minimum)) min = Minimum;
        if (double.IsFinite(Maximum)) max = Maximum;
        // A steady value is a line in the middle.
        if (!(max > min)) (min, max) = (min - 1, min + 1);
        var area = new Rect(Edge, Edge, size.Width - 2 * Edge, size.Height - 2 * Edge);
        double Y(double value) => area.Bottom - Math.Clamp((value - min) / (max - min), 0, 1) * area.Height;

        if ((double.IsFinite(NormalFrom) || double.IsFinite(NormalTo)) && !(NormalFrom > max) && !(NormalTo < min))
        {
            // An end that is out of sight takes the edge.
            var top = double.IsFinite(NormalTo) && NormalTo <= max ? Y(NormalTo) : 0;
            var bottom = double.IsFinite(NormalFrom) && NormalFrom >= min ? Y(NormalFrom) : size.Height;
            if (bottom > top) context.DrawRectangle(TrackBrush, null, new Rect(0, top, size.Width, bottom - top));
        }
        if (isColumns) DrawColumns(context, points, area, Y);
        else DrawLine(context, points, area, Y, low, high);
    }

    private void DrawLine(DrawingContext context, List<TrendPoint> points, Rect area, Func<double, double> y, double low, double high)
    {
        var (from, to) = (points[0].Time, points[^1].Time);
        double X(DateTime time) => to > from ? area.Left + (time - from) / (to - from) * area.Width : area.Right;
        Point At(TrendPoint point) => new(X(point.Time), y(point.Value));
        context.DrawGeometry(null, new Pen(AccentBrush, 1.5) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round },
            TrendLines.Build(points, X, (time, value) => new Point(X(time), y(value))));
        // A value between two gaps has no line, so it gets a dot that can be seen.
        bool IsGap(int i) => i < 0 || i >= points.Count || !double.IsFinite(points[i].Value);
        for (var i = 0; i < points.Count; i++)
            if (!IsGap(i) && IsGap(i - 1) && IsGap(i + 1)) context.DrawEllipse(AccentBrush, null, At(points[i]), 1.75, 1.75);
        if (ShowExtremes && high > low)
            foreach (var value in new[] { low, high })
                context.DrawEllipse(SecondaryBrush, null, At(points.Find(p => p.Value == value)), 2.5, 2.5);
        if (ShowLast && double.IsFinite(points[^1].Value))
            context.DrawEllipse(IsNormal(points[^1].Value) ? AccentBrush : DangerBrush, null, At(points[^1]), 3, 3);
    }

    private void DrawColumns(DrawingContext context, List<TrendPoint> points, Rect area, Func<double, double> y)
    {
        // More values than room: each column is the strongest of its neighbors.
        var count = Math.Min(points.Count, Math.Max((int)(area.Width / 3), 1));
        var band = area.Width / count;
        var width = Math.Clamp(band - Math.Min(2, band / 3), 1, 14);
        var zero = y(0);
        for (var i = 0; i < count; i++)
        {
            var end = (int)((i + 1L) * points.Count / count);
            var value = double.NaN;
            for (var j = (int)((long)i * points.Count / count); j < end; j++)
                if (double.IsFinite(points[j].Value) && !(Math.Abs(points[j].Value) <= Math.Abs(value))) value = points[j].Value;
            var isLast = ShowLast && i == count - 1;
            // With several values in the last column, the latest is what the mark is about.
            if (isLast) value = points[^1].Value;
            if (!double.IsFinite(value)) continue;
            var (top, bottom) = (Math.Min(y(value), zero), Math.Max(y(value), zero));
            // Zero is a value too, and not a gap.
            if (bottom - top < 1) top = bottom - 1;
            context.DrawRectangle(!isLast ? LineBrush : IsNormal(value) ? AccentBrush : DangerBrush, null, new Rect(area.Left + (i + 0.5) * band - width / 2, top, width, bottom - top));
        }
    }
}
