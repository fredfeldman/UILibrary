using System.Collections.ObjectModel;
using System.Globalization;

namespace UILibrary.Wpf.Instruments;

/// <summary>A time of a day in which something is on, or has another value than usual. It ends at 24:00 at the latest: a night is in two days.</summary>
public sealed record SchedulePeriod
{
    /// <param name="from">From 0:00.</param>
    /// <param name="to">Up to 24:00, which is one day.</param>
    /// <param name="value">1 for something that is only on or off.</param>
    public SchedulePeriod(TimeSpan from, TimeSpan to, double value = 1)
    {
        if (from < TimeSpan.Zero || to > TimeSpan.FromDays(1) || to <= from) throw new ArgumentException($"A period is within one day and ends after it starts, not {from} to {to}.");
        if (!double.IsFinite(value)) throw new ArgumentException("A period has a value.");
        (From, To, Value) = (from, to, value);
    }

    public SchedulePeriod(TimeOnly from, TimeOnly to, double value = 1) : this(from.ToTimeSpan(), to == TimeOnly.MinValue ? TimeSpan.FromDays(1) : to.ToTimeSpan(), value) { }

    public TimeSpan From { get; }
    public TimeSpan To { get; }
    public double Value { get; }
}

/// <summary>What is wanted on one day.</summary>
public class ScheduleDay
{
    private IReadOnlyList<SchedulePeriod> _periods = [];

    internal ScheduleDay(string name) => Name = name;

    public string Name { get; }

    /// <summary>In order of time. They cannot overlap. Set the whole list to change it.</summary>
    public IReadOnlyList<SchedulePeriod> Periods
    {
        get => _periods;
        set
        {
            var sorted = value.OrderBy(p => p.From).ToArray();
            for (var i = 1; i < sorted.Length; i++)
                if (sorted[i].From < sorted[i - 1].To) throw new ArgumentException($"Two periods of {Name} overlap at {sorted[i].From:hh\\:mm}.");
            if (_periods.SequenceEqual(sorted)) return;
            _periods = sorted;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? Changed;

    /// <summary>The period at a time. Its start belongs to it and its end does not.</summary>
    public SchedulePeriod? PeriodAt(TimeSpan time) => _periods.FirstOrDefault(p => time >= p.From && time < p.To);
}

/// <summary>One or more dates on which its own periods count instead of those of the week, such as a holiday. Without periods all of it is off.</summary>
public sealed class ScheduleException : ScheduleDay
{
    public ScheduleException(string name, DateOnly from, DateOnly? to = null, IEnumerable<SchedulePeriod>? periods = null) : base(name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        (From, To) = (from, to ?? from);
        if (To < From) throw new ArgumentException("It ends before it starts.");
        Periods = [.. periods ?? []];
    }

    public DateOnly From { get; }
    /// <summary>The last day.</summary>
    public DateOnly To { get; }
}

/// <summary>What is wanted at each time of a week, with exceptions for some dates. Times are those of the wall clock. It switches nothing: the app or the controller asks it.</summary>
public sealed class WeekSchedule
{
    private readonly ScheduleDay[] _days = [.. Enumerable.Range(0, 7).Select(d => new ScheduleDay(CultureInfo.CurrentCulture.DateTimeFormat.GetDayName((DayOfWeek)d)))];
    private readonly HashSet<ScheduleException> _followed = [];

    public WeekSchedule()
    {
        foreach (var day in _days) day.Changed += OnChanged;
        Exceptions.CollectionChanged += (_, _) =>
        {
            foreach (var gone in _followed.Except(Exceptions).ToArray()) { _followed.Remove(gone); gone.Changed -= OnChanged; }
            foreach (var added in Exceptions) if (_followed.Add(added)) added.Changed += OnChanged;
            OnChanged(this, EventArgs.Empty);
        };
    }

    public ScheduleDay this[DayOfWeek day] => _days[(int)day];
    /// <summary>Where two are for the same date, the later one in the list counts.</summary>
    public ObservableCollection<ScheduleException> Exceptions { get; } = [];

    /// <summary>After any change of a day or an exception.</summary>
    public event EventHandler? Changed;

    private void OnChanged(object? sender, EventArgs e) => Changed?.Invoke(this, EventArgs.Empty);

    /// <summary>Gives several days the same periods.</summary>
    public void Set(IEnumerable<DayOfWeek> days, params IEnumerable<SchedulePeriod> periods)
    {
        var all = periods.ToArray();
        foreach (var day in days) this[day].Periods = all;
    }

    /// <summary>The exception or the day of the week that counts on a date.</summary>
    public ScheduleDay DayFor(DateTime date) => Exceptions.LastOrDefault(e => DateOnly.FromDateTime(date) is var d && d >= e.From && d <= e.To) ?? this[date.DayOfWeek];

    /// <summary>The period at a moment, or null when it is off.</summary>
    public SchedulePeriod? PeriodAt(DateTime time) => DayFor(time).PeriodAt(time.TimeOfDay);

    /// <summary>When something else is wanted next, or null when nothing changes within a year.</summary>
    public DateTime? NextChange(DateTime after)
    {
        var now = PeriodAt(after)?.Value;
        for (var date = after.Date; date <= after.Date.AddDays(366); date = date.AddDays(1))
            foreach (var time in DayFor(date).Periods.SelectMany(p => new[] { p.From, p.To }).Append(TimeSpan.Zero).Order())
                if (date + time is var at && at > after && PeriodAt(at)?.Value != now) return at;
        return null;
    }
}
