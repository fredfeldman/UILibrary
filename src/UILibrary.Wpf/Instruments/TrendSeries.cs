using System.Collections;

namespace UILibrary.Wpf.Instruments;

/// <summary>A reading. <see cref="double.NaN"/> is a gap in the line.</summary>
public readonly record struct TrendPoint(DateTime Time, double Value);

/// <summary>A named line of a <see cref="UiTrendChart"/>. Keeps the newest <see cref="Capacity"/> points. Use it on the UI thread.</summary>
public sealed class TrendSeries : IReadOnlyList<TrendPoint>
{
    private readonly TrendPoint[] _points;
    private int _first;

    public TrendSeries(string name, int capacity = 10_000)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 2);
        Name = name;
        _points = new TrendPoint[capacity];
    }

    public string Name { get; }
    public int Capacity => _points.Length;
    public int Count { get; private set; }

    /// <summary>Color slot, 0 to 7. A chart picks a free one, and the series keeps it when others come and go.</summary>
    public int? ColorSlot { get; init; }

    public TrendPoint this[int index] => (uint)index < (uint)Count ? _points[(_first + index) % Capacity] : throw new ArgumentOutOfRangeException(nameof(index));

    public event EventHandler? Changed;

    /// <exception cref="ArgumentException">The time is before the newest point's.</exception>
    public void Add(DateTime time, double value)
    {
        Append(new(time, value));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void AddRange(IEnumerable<TrendPoint> points)
    {
        try { foreach (var point in points) Append(point); }
        finally { Changed?.Invoke(this, EventArgs.Empty); }
    }

    public void Clear()
    {
        (_first, Count) = (0, 0);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Append(TrendPoint point)
    {
        if (Count > 0 && point.Time < this[Count - 1].Time) throw new ArgumentException($"Points must be in time order; {point.Time} is before {this[Count - 1].Time}.");
        if (Count < Capacity) _points[(_first + Count++) % Capacity] = point;
        else { _points[_first] = point; _first = (_first + 1) % Capacity; }
    }

    /// <summary>Index of the first point at or after the time, or <see cref="Count"/>.</summary>
    internal int IndexAt(DateTime time)
    {
        int low = 0, high = Count;
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (this[middle].Time < time) low = middle + 1; else high = middle;
        }
        return low;
    }

    internal TrendPoint? Nearest(DateTime time)
    {
        if (Count == 0) return null;
        var i = IndexAt(time);
        if (i == Count) return this[i - 1];
        return i > 0 && time - this[i - 1].Time < this[i].Time - time ? this[i - 1] : this[i];
    }

    public IEnumerator<TrendPoint> GetEnumerator() { for (var i = 0; i < Count; i++) yield return this[i]; }
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
