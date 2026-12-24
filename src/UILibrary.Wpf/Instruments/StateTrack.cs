namespace UILibrary.Wpf.Instruments;

/// <summary>The states of one motor or valve over time, for a <see cref="UiStateTimeline"/>. It keeps the newest <see cref="Capacity"/> changes. Use it on the UI thread.</summary>
public sealed class StateTrack
{
    private readonly List<(DateTime Time, string? State)> _changes = [];

    public StateTrack(string name, int capacity = 10_000)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 2);
        (Name, Capacity) = (name, capacity);
    }

    public string Name { get; }
    public int Capacity { get; }
    /// <summary>When something was last heard. Nothing is known about later.</summary>
    public DateTime? Until { get; private set; }
    /// <summary>The state at <see cref="Until"/>. Null for unknown.</summary>
    public string? State => _changes.Count > 0 ? _changes[^1].State : null;
    internal DateTime? From => _changes.Count > 0 ? _changes[0].Time : null;

    public event EventHandler? Changed;

    /// <summary>The state at a time. It lasts until another is added, so add it again now and then to show that it still is. Null when the state is not known.</summary>
    /// <exception cref="ArgumentException">The time is before the last one.</exception>
    public void Add(DateTime time, string? state)
    {
        if (time < Until) throw new ArgumentException($"States must be in time order; {time} is before {Until}.");
        Until = time;
        if (_changes.Count == 0 || _changes[^1].State != state)
        {
            if (_changes.Count > 0 && _changes[^1].Time == time) _changes[^1] = (time, state); else _changes.Add((time, state));
            // Some more than needed, so that not every change moves the whole list.
            if (_changes.Count > Capacity + Capacity / 4) _changes.RemoveRange(0, _changes.Count - Capacity);
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        _changes.Clear();
        Until = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>How long it was in a state, such as the running hours of a motor.</summary>
    public TimeSpan TimeIn(string state, DateTime from, DateTime to) =>
        Pieces(from, to).Where(p => p.State == state).Aggregate(TimeSpan.Zero, (sum, p) => sum + (p.To - p.From));

    /// <summary>How often it went into a state, such as the starts of a motor.</summary>
    public int TimesInto(string state, DateTime from, DateTime to) =>
        _changes.Skip(1).Count(c => c.State == state && c.Time >= from && c.Time < to);

    /// <summary>The states of a time, one after the other, cut at its ends.</summary>
    internal IEnumerable<(DateTime From, DateTime To, string? State)> Pieces(DateTime from, DateTime to)
    {
        if (Until is not { } until) yield break;
        if (until < to) to = until;
        int low = 0, high = _changes.Count;
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (_changes[middle].Time <= from) low = middle + 1; else high = middle;
        }
        for (var i = Math.Max(low - 1, 0); i < _changes.Count && _changes[i].Time < to; i++)
        {
            var start = _changes[i].Time > from ? _changes[i].Time : from;
            var end = i + 1 < _changes.Count && _changes[i + 1].Time < to ? _changes[i + 1].Time : to;
            if (end > start) yield return (start, end, _changes[i].State);
        }
    }
}
