using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

/// <summary>The series of one chart, each with a color that stays its own while others come and go.</summary>
internal sealed class TrendSeriesCollection : ObservableCollection<TrendSeries>
{
    private readonly Dictionary<TrendSeries, int> _slots = [];
    private readonly int _max;
    private readonly Action _changed;

    public TrendSeriesCollection(int max, Action changed) => (_max, _changed) = (max, changed);

    public int SlotOf(TrendSeries series) => _slots[series];

    protected override void InsertItem(int index, TrendSeries item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (Contains(item)) throw new ArgumentException($"The chart already has the series '{item.Name}'.");
        if (Count >= _max) throw new InvalidOperationException($"This chart shows at most {_max} series. Use a second chart.");
        if (item.ColorSlot < 0 || item.ColorSlot >= _max) throw new ArgumentException($"The color slot must be 0 to {_max - 1}.");
        base.InsertItem(index, item);
    }

    protected override void SetItem(int index, TrendSeries item)
    {
        RemoveItem(index);
        InsertItem(index, item);
    }

    protected override void OnCollectionChanged(NotifyCollectionChangedEventArgs e)
    {
        foreach (var gone in _slots.Keys.Except(this).ToArray())
        {
            _slots.Remove(gone);
            WeakEventManager<TrendSeries, EventArgs>.RemoveHandler(gone, nameof(TrendSeries.Changed), OnPointsChanged);
        }
        foreach (var added in this.Where(s => !_slots.ContainsKey(s)).ToArray())
        {
            // Weak, because an app keeps its series longer than its charts.
            WeakEventManager<TrendSeries, EventArgs>.AddHandler(added, nameof(TrendSeries.Changed), OnPointsChanged);
            _slots[added] = added.ColorSlot ?? Enumerable.Range(0, _max).First(i => !_slots.ContainsValue(i));
        }
        base.OnCollectionChanged(e);
        _changed();
    }

    private void OnPointsChanged(object? sender, EventArgs e) => _changed();
}

internal static class TrendLines
{
    private static readonly TimeSpan[] Steps =
    [
        .. new[] { 1, 2, 5, 10, 15, 30 }.Select(s => TimeSpan.FromSeconds(s)), .. new[] { 1, 2, 5, 10, 15, 30 }.Select(m => TimeSpan.FromMinutes(m)),
        .. new[] { 1, 2, 3, 6, 12 }.Select(h => TimeSpan.FromHours(h)), .. new[] { 1, 2, 7, 14, 30, 90, 365, 3650 }.Select(d => TimeSpan.FromDays(d)),
    ];

    /// <summary>The smallest round step that gives at most this many parts.</summary>
    public static TimeSpan Step(TimeSpan span, int room) => Steps.FirstOrDefault(s => span / s <= Math.Max(room, 1), Steps[^1]);

    /// <summary>Multiples of the step from the one at or after <paramref name="from"/>.</summary>
    public static IEnumerable<DateTime> Marks(DateTime from, DateTime to, TimeSpan step)
    {
        for (var ticks = (from.Ticks + step.Ticks - 1) / step.Ticks * step.Ticks; ticks <= to.Ticks; ticks += step.Ticks) yield return new DateTime(ticks, from.Kind);
    }

    /// <summary>
    /// The line from one time to another, with at most a few points per pixel of <paramref name="along"/>. Keeps each pixel's
    /// extremes, so that no peak is lost. Pieces longer than <paramref name="longest"/> pixels are split, for curved time axes.
    /// </summary>
    public static StreamGeometry Build(TrendSeries series, DateTime from, DateTime to, Func<DateTime, double> along, Func<DateTime, double, Point> place,
        double longest = double.PositiveInfinity, List<Rect>? boxes = null) =>
        Build(series, Math.Max(series.IndexAt(from) - 1, 0), from, to, along, place, longest, boxes);

    /// <summary>All of a list that is in time order.</summary>
    public static StreamGeometry Build(IReadOnlyList<TrendPoint> points, Func<DateTime, double> along, Func<DateTime, double, Point> place) =>
        Build(points, 0, points[0].Time, points[^1].Time, along, place, double.PositiveInfinity, null);

    private static StreamGeometry Build(IReadOnlyList<TrendPoint> series, int first, DateTime from, DateTime to, Func<DateTime, double> along, Func<DateTime, double, Point> place,
        double longest, List<Rect>? boxes)
    {
        var geometry = new StreamGeometry();
        using var g = geometry.Open();
        var open = false;
        Point before = default;
        TrendPoint drawn = default, low = default, high = default, last = default;
        var column = int.MinValue;
        for (var i = first; i < series.Count; i++)
        {
            var point = series[i];
            // The parts of a line that cross the ends are cut there.
            if (point.Time < from)
            {
                if (i + 1 >= series.Count || series[i + 1].Time < from || Between(point, series[i + 1], from) is not { } cut) continue;
                point = cut;
            }
            var end = point.Time > to;
            if (end)
            {
                if (i == 0 || series[i - 1].Time >= to || Between(series[i - 1], point, to) is not { } cut) break;
                point = cut;
            }
            var at = double.IsFinite(point.Value) ? (int)Math.Floor(along(point.Time)) : int.MinValue;
            if (at != column) Flush();
            if (at == int.MinValue) open = false;
            else
            {
                if (at != column) { column = at; low = high = last = point; Go(point); }
                if (point.Value < low.Value) low = point;
                if (point.Value > high.Value) high = point;
                last = point;
            }
            if (end) break;
        }
        Flush();
        return geometry;

        static TrendPoint? Between(TrendPoint a, TrendPoint b, DateTime time) => !double.IsFinite(a.Value) || !double.IsFinite(b.Value) || b.Time <= a.Time ? null
            : new(time, a.Value + (b.Value - a.Value) * ((time - a.Time) / (b.Time - a.Time)));

        void Flush()
        {
            if (column == int.MinValue) return;
            column = int.MinValue;
            var (one, two) = low.Time <= high.Time ? (low, high) : (high, low);
            Go(one);
            Go(two);
            Go(last);
        }

        void Go(TrendPoint point)
        {
            if (open && double.IsFinite(longest))
            {
                var pieces = (int)Math.Min(Math.Ceiling((along(point.Time) - along(drawn.Time)) / longest), 1000);
                for (var i = 1; i < pieces; i++)
                    if (Between(drawn, point, drawn.Time + (point.Time - drawn.Time) * i / pieces) is { } middle) Line(place(middle.Time, middle.Value));
            }
            Line(place(point.Time, point.Value));
            drawn = point;
        }

        void Line(Point at)
        {
            if (!open) g.BeginFigure(at, false, false);
            g.LineTo(at, true, true); // also after a start, so that a lone point shows as a dot
            boxes?.Add(new Rect(open ? before : at, at));
            before = at;
            open = true;
        }
    }
}
