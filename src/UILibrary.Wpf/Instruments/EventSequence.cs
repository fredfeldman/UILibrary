using System.Globalization;

namespace UILibrary.Wpf.Instruments;

/// <summary>Where events come from, such as a controller with a clock of its own. Events without a source count as from one clock.</summary>
public sealed class SequenceSource(string name)
{
    public string Name { get; } = name;

    /// <summary>How much its clock is ahead of the others. It is taken off the times. Negative for one that is behind.</summary>
    public TimeSpan ClockAhead { get; set { if (field == value) return; field = value; Changed?.Invoke(); } }

    /// <summary>How far its times can be off, either way. Events of different sources that are closer than both can be off have no certain order.</summary>
    public TimeSpan Uncertainty
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            if (field == value) return;
            field = value;
            Changed?.Invoke();
        }
    }

    internal event Action? Changed;
}

/// <summary>Something that happened at a time.</summary>
/// <param name="recordedAt">The time its source wrote down, as exact as it is known.</param>
/// <param name="name">Such as "High pressure".</param>
/// <param name="state">What it became, such as "On" or "Tripped".</param>
public sealed class SequenceEvent(DateTime recordedAt, string name, string? state = null, SequenceSource? source = null)
{
    public DateTime RecordedAt { get; } = recordedAt;
    public string Name { get; } = name;
    public string? State { get; } = state;
    public SequenceSource? Source { get; } = source;
    /// <summary>The device, such as "-B1".</summary>
    public string? Tag { get; init; }
    /// <summary>Whether it stops something, so that it can be the reason of what follows.</summary>
    public bool IsTrip { get; init; }

    /// <summary>With the clock of its source put right.</summary>
    public DateTime Time
    {
        get
        {
            var ticks = RecordedAt.Ticks - (Source?.ClockAhead.Ticks ?? 0);
            return new(Math.Clamp(ticks, DateTime.MinValue.Ticks, DateTime.MaxValue.Ticks), RecordedAt.Kind);
        }
    }
    public string Title => string.IsNullOrEmpty(Tag) ? Name : $"{Tag} {Name}";

    /// <summary>Whether it surely came before the other one.</summary>
    public bool IsSurelyBefore(SequenceEvent other)
    {
        var gap = other.Time - Time;
        // The error of one clock is the same for both.
        return gap > (ReferenceEquals(Source, other.Source) ? TimeSpan.Zero : (Source?.Uncertainty ?? TimeSpan.Zero) + (other.Source?.Uncertainty ?? TimeSpan.Zero));
    }
}

/// <summary>
/// Events in the order in which they happened, also when they arrive late or from controllers with different clocks. It says which trip came first, and when that is not certain. Use it on the UI thread.
/// </summary>
public sealed class EventSequence
{
    private readonly List<SequenceEvent> _events = [];
    private readonly HashSet<SequenceSource> _sources = [];
    private readonly HashSet<AlarmItem> _alarms = [];

    /// <param name="capacity">When full, the oldest events go first.</param>
    public EventSequence(int capacity = 10_000)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        Capacity = capacity;
    }

    public int Capacity { get; }
    /// <summary>The oldest first.</summary>
    public IReadOnlyList<SequenceEvent> Events => _events;
    public event EventHandler? Changed;

    public void Add(params IEnumerable<SequenceEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);
        SequenceEvent[] all = [.. events];
        if (all.Length == 0) return;
        foreach (var source in all.Select(e => e.Source).OfType<SequenceSource>())
            if (_sources.Add(source)) source.Changed += OnClock;
        _events.AddRange(all);
        Sort();
        if (_events.Count > Capacity) _events.RemoveRange(0, _events.Count - Capacity);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        foreach (var source in _sources) source.Changed -= OnClock;
        _sources.Clear();
        _events.Clear();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void OnClock()
    {
        Sort();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Sort()
    {
        // Most come in order. Events of the same time stay as they came.
        for (var i = 1; i < _events.Count; i++)
        {
            if (_events[i].Time >= _events[i - 1].Time) continue;
            SequenceEvent[] sorted = [.. _events.OrderBy(e => e.Time)];
            _events.Clear();
            _events.AddRange(sorted);
            return;
        }
    }

    /// <summary>Writes down when these alarms are raised and cleared, with the clock of this computer. That is as exact as the app sees them, and not more.</summary>
    public void Watch(params IEnumerable<AlarmItem> alarms)
    {
        foreach (var alarm in alarms)
            if (_alarms.Add(alarm)) alarm.Occurred += OnAlarm;
    }

    public void Unwatch(AlarmItem alarm)
    {
        if (_alarms.Remove(alarm)) alarm.Occurred -= OnAlarm;
    }

    private void OnAlarm(object? sender, AlarmEventArgs e)
    {
        if (e.Kind is not (AlarmEventKind.Raised or AlarmEventKind.Cleared)) return;
        var alarm = (AlarmItem)sender!;
        var isRaised = e.Kind == AlarmEventKind.Raised;
        Add(new SequenceEvent(e.Time, alarm.Name, isRaised ? UiTexts.Get("Raised") : UiTexts.Get("Cleared")) { IsTrip = isRaised && alarm.Severity == AlarmSeverity.Alarm });
    }

    /// <summary>The first trip by its time. Null when there is none.</summary>
    public SequenceEvent? FirstTrip => _events.Find(e => e.IsTrip);

    /// <summary>All trips that may have been the first, as the clocks are not exact enough to tell. One when it is certain.</summary>
    public IReadOnlyList<SequenceEvent> PossibleFirstTrips => FirstTrip is { } first ? [.. _events.Where(e => e.IsTrip && !first.IsSurelyBefore(e))] : [];

    /// <summary>In a sentence, which trip came first.</summary>
    public string Summary
    {
        get
        {
            if (_events.Count == 0) return UiTexts.Get("No events");
            var trips = PossibleFirstTrips;
            return trips.Count switch
            {
                0 => _events.Count == 1 ? UiTexts.Get("1 event, no trip") : UiTexts.Fill($"{_events.Count} events, no trip"),
                1 => UiTexts.Fill($"First trip: {trips[0].Title}, {trips[0].Time.ToString("T", CultureInfo.CurrentCulture)}"),
                _ => UiTexts.Fill($"Too close to tell which came first: {string.Join(", ", trips.Select(t => t.Title))}"),
            };
        }
    }
}
