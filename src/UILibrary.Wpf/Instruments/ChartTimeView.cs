using System.Runtime.CompilerServices;
using System.Windows.Threading;

namespace UILibrary.Wpf.Instruments;

/// <summary>
/// The time that several charts show together, such as trends above each other. Give the same one to the <see cref="UiTimeChart.TimeView"/> of each:
/// then they zoom and look back together, show the values of the same moment, and their time axes line up.
/// </summary>
public sealed class ChartTimeView
{
    private sealed class Place { public double Needed; }

    // Weak, because this can live as a resource, longer than its charts.
    private readonly ConditionalWeakTable<UiTimeChart, Place> _charts = [];
    private TimeSpan _span;
    private DateTime? _viewTime, _pointer;

    /// <summary>How long a time to show. Zero, the default, shows everything.</summary>
    public TimeSpan Span
    {
        get => _span;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            Set(value, _viewTime, null);
        }
    }

    /// <summary>The newest time to show. Null, the default, follows the newest reading of all the charts.</summary>
    public DateTime? ViewTime { get => _viewTime; set => Set(_span, value, Home); }

    /// <summary>The moment that the user points at in one of the charts.</summary>
    public DateTime? Pointer
    {
        get => _pointer;
        set
        {
            if (_pointer == value) return;
            _pointer = value;
            Redraw();
        }
    }

    /// <summary>The time or the zoom is another one.</summary>
    public event EventHandler? Changed;

    /// <summary>The span before the user zoomed.</summary>
    internal TimeSpan? Home { get; private set; }

    internal void Set(TimeSpan span, DateTime? viewTime, TimeSpan? home)
    {
        Home = home;
        if (_span == span && _viewTime == viewTime) return;
        (_span, _viewTime) = (span, viewTime);
        Redraw();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    internal void Add(UiTimeChart chart)
    {
        _charts.AddOrUpdate(chart, new Place());
        Redraw();
    }

    internal void Remove(UiTimeChart chart)
    {
        _charts.Remove(chart);
        Redraw();
    }

    /// <summary>The charts that are on show, or else all: one on a closed tab must not decide what the others show.</summary>
    private IEnumerable<UiTimeChart> Shown => _charts.Select(c => c.Key).Where(c => c.IsVisible).ToList() is { Count: > 0 } visible ? visible : _charts.Select(c => c.Key);

    /// <summary>The oldest and the newest time of all the charts.</summary>
    internal (DateTime From, DateTime To)? Data
    {
        get
        {
            var all = Shown.Select(c => c.OwnData).OfType<(DateTime From, DateTime To)>().ToList();
            return all.Count == 0 ? null : (all.Min(d => d.From), all.Max(d => d.To));
        }
    }

    internal void Redraw(UiTimeChart? except = null)
    {
        foreach (var (chart, _) in _charts)
            if (chart != except) chart.InvalidateVisual();
    }

    /// <summary>The room to the left of the plots, which is that of the chart with the widest numbers.</summary>
    internal double Align(UiTimeChart chart, double needed)
    {
        if (!_charts.TryGetValue(chart, out var place)) return needed;
        var before = Widest();
        place.Needed = needed;
        var now = Widest();
        // Not while this one is drawn. The others then find what they need, so it does not go round.
        if (before != now) chart.Dispatcher.BeginInvoke(DispatcherPriority.Render, () => Redraw(chart));
        return now;

        double Widest() => _charts.Where(c => c.Key == chart || c.Key.IsVisible).Select(c => c.Value.Needed).DefaultIfEmpty().Max();
    }
}
