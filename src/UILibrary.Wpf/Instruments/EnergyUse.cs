namespace UILibrary.Wpf.Instruments;

/// <summary>What was used on one day.</summary>
/// <param name="Covered">For how much of the day it is known.</param>
/// <param name="IsEstimated">Part of it comes from a long time without readings that went past midnight, and was spread evenly.</param>
public readonly record struct EnergyDay(DateOnly Date, double Energy, TimeSpan Covered, bool IsEstimated)
{
    /// <summary>At least 23 hours are known, which is the shortest day, when summer time starts.</summary>
    public bool IsComplete => Covered >= TimeSpan.FromHours(23) - TimeSpan.FromMinutes(1);
}

/// <summary>
/// Sorts the use of energy, or of water or gas, into hours and days. Feed it the readings of a meter, or amounts that are already worked out. All times are local times. Use it from one thread.
/// </summary>
public sealed class EnergyUse
{
    private readonly Dictionary<DateTime, double> _hours = [];
    private readonly Dictionary<DateOnly, EnergyDay> _days = [];
    private (DateTime Time, double Counter)? _last;

    /// <summary>After each amount.</summary>
    public event EventHandler? Changed;

    /// <summary>What was used in a longer time than this is marked as spread evenly when it goes past midnight. Two hours to begin with.</summary>
    public TimeSpan LongestGap { get; set; } = TimeSpan.FromHours(2);

    public IReadOnlyCollection<EnergyDay> Days => _days.Values;

    /// <summary>One day, or null when nothing is known of it.</summary>
    public EnergyDay? this[DateOnly day] => _days.TryGetValue(day, out var found) ? found : null;

    /// <summary>The 24 hours of a day. NaN where nothing is known. The hour that comes twice at the end of summer time holds both.</summary>
    public IReadOnlyList<double> HoursOf(DateOnly day)
    {
        var start = day.ToDateTime(default);
        return [.. Enumerable.Range(0, 24).Select(h => _hours.TryGetValue(start.AddHours(h), out var energy) ? energy : double.NaN)];
    }

    /// <summary>An amount that was used between two times. It is spread evenly over them. Below zero is energy that was given back.</summary>
    public void Add(DateTime from, DateTime to, double energy)
    {
        if (to <= from) throw new ArgumentException("The end is after the start.", nameof(to));
        if (!double.IsFinite(energy)) throw new ArgumentOutOfRangeException(nameof(energy));
        (from, to) = (Plain(from), Plain(to));
        Spread(from, to, energy);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// The reading of a meter that only counts up. The first one is the start. NaN is left out, so what was used without a signal is counted when the signal is back.
    /// A smaller reading than the last is taken as a new meter: it is a new start, and what was used since the last reading is not known.
    /// </summary>
    public void AddReading(DateTime time, double counter)
    {
        if (!double.IsFinite(counter)) return;
        time = Plain(time);
        var last = _last;
        _last = (time, counter);
        if (last is not { } before || counter < before.Counter) return;
        // The clock went back, as at the end of summer time. How long it took is not known, but how much is.
        if (time > before.Time) Spread(before.Time, time, counter - before.Counter);
        else if (counter > before.Counter) Put(time, counter - before.Counter, TimeSpan.Zero, false);
        else return;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        _hours.Clear();
        _days.Clear();
        _last = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    // The same time is found whether it was marked as local or not.
    private static DateTime Plain(DateTime time) => DateTime.SpecifyKind(time.Kind == DateTimeKind.Utc ? time.ToLocalTime() : time, DateTimeKind.Unspecified);

    private void Spread(DateTime from, DateTime to, double energy)
    {
        var isEstimated = to - from > LongestGap && to > from.Date.AddDays(1);
        for (var at = from; at < to;)
        {
            var next = at.Date.AddHours(at.Hour + 1);
            if (next > to) next = to;
            Put(at, energy * ((next - at) / (to - from)), next - at, isEstimated);
            at = next;
        }
    }

    private void Put(DateTime time, double energy, TimeSpan covered, bool isEstimated)
    {
        var hour = time.Date.AddHours(time.Hour);
        _hours[hour] = _hours.GetValueOrDefault(hour) + energy;
        var date = DateOnly.FromDateTime(time);
        var day = _days.TryGetValue(date, out var found) ? found : new(date, 0, default, false);
        _days[date] = day with { Energy = day.Energy + energy, Covered = day.Covered + covered, IsEstimated = day.IsEstimated || isEstimated };
    }
}
