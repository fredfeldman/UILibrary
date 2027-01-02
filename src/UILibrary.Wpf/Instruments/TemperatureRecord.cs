using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using UILibrary.Wpf.Reports;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Instruments;

/// <summary>How a day of a <see cref="TemperatureRecord"/> went.</summary>
public enum RecordState
{
    Good,
    /// <summary>The newest day, which is not over.</summary>
    Running,
    /// <summary>Too much of the day is not known.</summary>
    Incomplete,
    NoData,
    /// <summary>It was outside the limits for longer than allowed.</summary>
    Deviation,
}

/// <summary>A time outside the limits that was longer than allowed.</summary>
/// <param name="To">Null while it is still going on.</param>
/// <param name="Extreme">The worst reading, in °C.</param>
/// <param name="Duration">Up to the newest reading while it is still going on.</param>
public sealed record TemperatureDeviation(DateTime From, DateTime? To, bool IsTooWarm, double Extreme, TimeSpan Duration);

/// <summary>Who has looked at a day, and what they wrote.</summary>
public sealed record RecordSignature(string Person, DateTime Time, string? Remark = null);

/// <summary>One day of a <see cref="TemperatureRecord"/>. Temperatures are in °C, and NaN when nothing is known.</summary>
/// <param name="Mean">Each reading counts for as long as it lasted.</param>
/// <param name="Outside">The time outside the limits, also when it was allowed.</param>
/// <param name="Known">For how much of the day there are readings.</param>
public sealed record RecordDay(DateOnly Date, RecordState State, double Lowest, double Highest, double Mean, TimeSpan Outside, TimeSpan Known, RecordSignature? Signature);

/// <summary>
/// The temperatures of a room, a cabinet or a truck, day by day, as food safety plans such as HACCP ask for: the lowest, the highest and the mean, how long it was outside
/// the limits, and who looked at it. Give it the readings in the order of time, in local time. Use it from one thread.
/// </summary>
public sealed class TemperatureRecord
{
    // The clock goes back by an hour at the end of summer time.
    private static readonly TimeSpan ClockChange = TimeSpan.FromMinutes(65);

    private sealed class Day
    {
        public readonly List<TrendPoint> Readings = [];
        public double Lowest = double.PositiveInfinity, Highest = double.NegativeInfinity, Sum;
        public TimeSpan Known, Outside;
    }

    private sealed class Run(DateTime from, bool isWarm)
    {
        public readonly DateTime From = from;
        public readonly bool IsWarm = isWarm;
        public DateTime Last = from;
        public DateTime? To;
        public double Extreme = isWarm ? double.NegativeInfinity : double.PositiveInfinity;
        public TimeSpan Duration => (To ?? Last) - From;
    }

    private readonly SortedDictionary<DateOnly, Day> _days = [];
    private readonly Dictionary<DateOnly, RecordSignature> _signatures = [];
    private readonly List<Run> _runs = [];
    private Run? _run;
    private TrendPoint? _last;

    /// <param name="minimum">The lowest temperature allowed, in °C. NaN for none.</param>
    /// <param name="maximum">The highest temperature allowed, in °C. NaN for none.</param>
    public TemperatureRecord(string name, double minimum, double maximum)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (double.IsInfinity(minimum) || double.IsInfinity(maximum) || minimum >= maximum) throw new ArgumentException("The minimum is below the maximum.", nameof(minimum));
        (Name, Minimum, Maximum) = (name, minimum, maximum);
    }

    public string Name { get; }
    public double Minimum { get; }
    public double Maximum { get; }
    /// <summary>How long it may be outside the limits at a time, such as for a defrost or a delivery. Half an hour to begin with.</summary>
    public TimeSpan AllowedTime { get; init; } = TimeSpan.FromMinutes(30);
    /// <summary>When readings are further apart than this, nothing is known of the time between them. An hour to begin with.</summary>
    public TimeSpan LongestGap { get; init; } = TimeSpan.FromHours(1);
    /// <summary>How much of a day may be unknown before it is marked as incomplete. An hour to begin with.</summary>
    public TimeSpan AllowedMissing { get; init; } = TimeSpan.FromHours(1);

    /// <summary>After new readings and signatures.</summary>
    public event EventHandler? Changed;

    public DateOnly? FirstDay => _days.Count == 0 ? null : _days.Keys.First();
    public DateOnly? LastDay => _last is { } last ? DateOnly.FromDateTime(last.Time) : null;

    /// <summary>The times outside the limits that were longer than <see cref="AllowedTime"/>, the oldest first.</summary>
    public IReadOnlyList<TemperatureDeviation> Deviations => [.. _runs.Append(_run).OfType<Run>().Where(IsLong).Select(r => new TemperatureDeviation(r.From, r.To, r.IsWarm, r.Extreme, r.Duration))];

    private bool IsLong(Run run) => run.Duration > AllowedTime;

    /// <summary>Adds a reading in °C. NaN means that the sensor gave none.</summary>
    /// <exception cref="ArgumentException">The time is before the last one, by more than a change of the clock.</exception>
    public void Add(DateTime time, double temperature)
    {
        Put(time, temperature);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void AddRange(IEnumerable<TrendPoint> readings)
    {
        ArgumentNullException.ThrowIfNull(readings);
        try { foreach (var (time, value) in readings) Put(time, value); }
        finally { Changed?.Invoke(this, EventArgs.Empty); }
    }

    /// <summary>Notes that someone has looked at a day. A second signature takes the place of the first.</summary>
    public void Sign(DateOnly day, string person, string? remark = null, DateTime? time = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(person);
        _signatures[day] = new(person, time ?? DateTime.Now, remark);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Put(DateTime time, double value)
    {
        time = DateTime.SpecifyKind(time.Kind == DateTimeKind.Utc ? time.ToLocalTime() : time, DateTimeKind.Unspecified);
        if (double.IsInfinity(value)) value = double.NaN;
        var last = _last;
        if (last is { } before && time < before.Time - ClockChange) throw new ArgumentException($"Readings must be in time order; {time} is before {before.Time}.", nameof(time));
        _last = new(time, value);
        var day = DayOf(time);
        day.Readings.Add(new(time, value));
        // How long a reading before a missing one lasted is not known.
        if (double.IsNaN(value)) return;
        (day.Lowest, day.Highest) = (Math.Min(day.Lowest, value), Math.Max(day.Highest, value));
        var isJoined = last is { } from && double.IsFinite(from.Value) && time > from.Time && time - from.Time <= LongestGap;
        if (isJoined) Spread(last!.Value, new(time, value));
        Follow(isJoined ? last : null, new(time, value));
    }

    private Day DayOf(DateTime time)
    {
        var date = DateOnly.FromDateTime(time);
        if (!_days.TryGetValue(date, out var day)) _days[date] = day = new();
        return day;
    }

    private static double Between(TrendPoint a, TrendPoint b, DateTime time) => a.Value + (b.Value - a.Value) * ((time - a.Time) / (b.Time - a.Time));

    /// <summary>The line between two readings, cut at midnight.</summary>
    private void Spread(TrendPoint from, TrendPoint to)
    {
        while (from.Time < to.Time)
        {
            var midnight = from.Time.Date.AddDays(1);
            var end = to.Time <= midnight ? to : new TrendPoint(midnight, Between(from, to, midnight));
            var day = DayOf(from.Time);
            var length = end.Time - from.Time;
            day.Known += length;
            day.Sum += (from.Value + end.Value) / 2 * length.TotalHours;
            day.Outside += length * (PartAbove(from.Value, end.Value, Maximum) + PartAbove(-from.Value, -end.Value, -Minimum));
            // At midnight it can be higher than at any reading of the day.
            (day.Lowest, day.Highest) = (Math.Min(day.Lowest, end.Value), Math.Max(day.Highest, end.Value));
            from = end;
        }
    }

    private static double PartAbove(double a, double b, double limit)
    {
        if (double.IsNaN(limit) || a <= limit && b <= limit) return 0;
        return a > limit && b > limit ? 1 : (Math.Max(a, b) - limit) / Math.Abs(b - a);
    }

    /// <summary>Follows the times outside the limits. One goes on over a gap when it is outside before and after, as nobody knows better.</summary>
    private void Follow(TrendPoint? last, TrendPoint now)
    {
        if (_run is { } run && !IsOut(now.Value, run.IsWarm))
        {
            run.To = last is { } from ? Crossing(from, now, run.IsWarm ? Maximum : Minimum) : run.Last;
            if (IsLong(run)) _runs.Add(run);
            _run = null;
        }
        foreach (var isWarm in new[] { true, false })
        {
            if (!IsOut(now.Value, isWarm)) continue;
            _run ??= new(last is { } from ? Crossing(from, now, isWarm ? Maximum : Minimum) : now.Time, isWarm);
            _run.Last = now.Time > _run.Last ? now.Time : _run.Last;
            _run.Extreme = isWarm ? Math.Max(_run.Extreme, now.Value) : Math.Min(_run.Extreme, now.Value);
        }
    }

    private bool IsOut(double value, bool isWarm) => isWarm ? value > Maximum : value < Minimum;

    private static DateTime Crossing(TrendPoint a, TrendPoint b, double limit) => a.Value == b.Value ? b.Time : a.Time + (b.Time - a.Time) * Math.Clamp((limit - a.Value) / (b.Value - a.Value), 0, 1);

    /// <summary>One day, also one without readings.</summary>
    public RecordDay this[DateOnly date]
    {
        get
        {
            var signature = _signatures.GetValueOrDefault(date);
            var isBad = Deviations.Any(d => DateOnly.FromDateTime(d.From) <= date && (d.To is not { } to || DateOnly.FromDateTime(to) >= date) && date <= LastDay);
            if (!_days.TryGetValue(date, out var day) || day.Lowest > day.Highest)
                return new(date, isBad ? RecordState.Deviation : date == LastDay ? RecordState.Running : RecordState.NoData, double.NaN, double.NaN, double.NaN, default, default, signature);
            var mean = day.Known > TimeSpan.Zero ? day.Sum / day.Known.TotalHours : day.Readings.Where(r => double.IsFinite(r.Value)).Average(r => r.Value);
            var start = date.ToDateTime(default);
            // The day on which summer time starts has 23 hours.
            var length = TimeSpan.FromHours(24) - (TimeZoneInfo.Local.GetUtcOffset(start.AddDays(1)) - TimeZoneInfo.Local.GetUtcOffset(start));
            if (length > TimeSpan.FromHours(24)) length = TimeSpan.FromHours(24);
            var state = isBad ? RecordState.Deviation : day.Known + AllowedMissing >= length ? RecordState.Good : date == LastDay ? RecordState.Running : RecordState.Incomplete;
            return new(date, state, day.Lowest, day.Highest, mean, day.Outside, day.Known, signature);
        }
    }

    /// <summary>The days from one to another, both included. A day without readings is there too, as someone has to explain it.</summary>
    public IReadOnlyList<RecordDay> DaysBetween(DateOnly from, DateOnly to) => [.. Enumerable.Range(0, Math.Max(to.DayNumber - from.DayNumber + 1, 0)).Select(i => this[from.AddDays(i)])];

    internal IReadOnlyList<TrendPoint> ReadingsOf(DateOnly date) => _days.TryGetValue(date, out var day) ? day.Readings : [];

    // ---- On paper ----

    internal static string StateText(RecordState state) => state switch
    {
        RecordState.Good => UiTexts.Get("Good"), RecordState.Running => UiTexts.Get("Not over yet"), RecordState.Incomplete => UiTexts.Get("Readings missing"),
        RecordState.NoData => UiTexts.Get("No readings"), _ => UiTexts.Get("Outside the limits"),
    };

    internal static string TimeText(TimeSpan time) => time.TotalMinutes < 0.5 ? "–" : UiSetpointProgram.TimeText(TimeSpan.FromMinutes(Math.Round(time.TotalMinutes)), isLong: true);

    internal string LimitText(ChartUnits units)
    {
        var texts = UnitTexts.Of(units);
        return (double.IsNaN(Minimum), double.IsNaN(Maximum)) switch
        {
            (true, true) => UiTexts.Get("No limits"),
            (true, _) => UiTexts.Fill($"At most {texts.DegreeText(Maximum)}"),
            (_, true) => UiTexts.Fill($"At least {texts.DegreeText(Minimum)}"),
            _ => UiTexts.Fill($"From {texts.DegreeText(Minimum)} to {texts.DegreeText(Maximum)}"),
        };
    }

    /// <summary>A row for each day, for Excel or <see cref="ReportPages.Of"/>.</summary>
    public ReportTable ToTable(DateOnly from, DateOnly to, ChartUnits units = ChartUnits.Metric)
    {
        var texts = UnitTexts.Of(units);
        object? Degrees(double celsius) => double.IsFinite(celsius) ? Math.Round(celsius * texts.DegreeFactor + texts.DegreeOffset, 1) : null;
        return new(Name, [UiTexts.Get("Date"), $"{UiTexts.Get("Lowest")}, {texts.Degree}", $"{UiTexts.Get("Highest")}, {texts.Degree}", $"{UiTexts.Get("Mean")}, {texts.Degree}", UiTexts.Get("Minutes outside"), UiTexts.Get("Hours known"), UiTexts.Get("State"), UiTexts.Get("Signed by"), UiTexts.Get("Signed at"), UiTexts.Get("Remark")],
            [.. DaysBetween(from, to).Select(d => new object?[] { d.Date.ToDateTime(default), Degrees(d.Lowest), Degrees(d.Highest), Degrees(d.Mean), Math.Round(d.Outside.TotalMinutes), Math.Round(d.Known.TotalHours, 1), StateText(d.State), d.Signature?.Person, d.Signature?.Time, d.Signature?.Remark })]);
    }

    private sealed record DayRow(string Date, string Lowest, string Highest, string Mean, string Outside, string State, string Signed, string Remark);
    private sealed record DeviationRow(string From, string To, string Duration, string Extreme);

    /// <summary>A record to print and sign: the limits, a row for each day, and each time outside the limits that was too long.</summary>
    public UiReport CreateReport(DateOnly from, DateOnly to, ChartUnits units = ChartUnits.Metric, string? title = null)
    {
        var texts = UnitTexts.Of(units);
        string Degrees(double celsius) => double.IsFinite(celsius) ? texts.DegreeText(celsius) : "–";
        static string At(DateTime time) => time.ToString("g", CultureInfo.CurrentCulture);
        var days = DaysBetween(from, to);
        var report = new UiReport { Title = title ?? UiTexts.Fill($"Temperature record, {Name}") };
        report.AddText(UiTexts.Fill($"{from.ToString("d", CultureInfo.CurrentCulture)} to {to.ToString("d", CultureInfo.CurrentCulture)}") + ". " + LimitText(units) + ". " + UiTexts.Fill($"Up to {TimeText(AllowedTime)} outside the limits is allowed at a time"));
        report.Add(Table(days.Select(d => new DayRow(d.Date.ToString("d", CultureInfo.CurrentCulture), Degrees(d.Lowest), Degrees(d.Highest), Degrees(d.Mean), TimeText(d.Outside), StateText(d.State), d.Signature?.Person ?? "", d.Signature?.Remark ?? "")).ToArray(),
            (UiTexts.Get("Date"), nameof(DayRow.Date), 1.1), (UiTexts.Get("Lowest"), nameof(DayRow.Lowest), 1), (UiTexts.Get("Highest"), nameof(DayRow.Highest), 1), (UiTexts.Get("Mean"), nameof(DayRow.Mean), 1), (UiTexts.Get("Time outside"), nameof(DayRow.Outside), 1),
            (UiTexts.Get("State"), nameof(DayRow.State), 1.8), (UiTexts.Get("Signed by"), nameof(DayRow.Signed), 1.3), (UiTexts.Get("Remark"), nameof(DayRow.Remark), 1.8)));

        var heading = new TextBlock { Text = UiTexts.Get("Outside the limits for too long"), FontWeight = FontWeights.SemiBold, FontSize = 15, Margin = new Thickness(0, 12, 0, 4) };
        AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level2);
        report.Add(heading);
        var bad = Deviations.Where(d => DateOnly.FromDateTime(d.From) <= to && (d.To is not { } end || DateOnly.FromDateTime(end) >= from)).ToArray();
        if (bad.Length == 0) report.AddText(UiTexts.Get("None"));
        else report.Add(Table(bad.Select(d => new DeviationRow(At(d.From), d.To is { } end ? At(end) : UiTexts.Get("Not over yet"), TimeText(d.Duration), Degrees(d.Extreme))).ToArray(),
            (UiTexts.Get("From"), nameof(DeviationRow.From), 1.5), (UiTexts.Get("To"), nameof(DeviationRow.To), 1.5), (UiTexts.Get("Duration"), nameof(DeviationRow.Duration), 1), (UiTexts.Get("Worst"), nameof(DeviationRow.Extreme), 1)));
        report.AddText(UiTexts.Get("Checked by") + " ______________________________");
        return report;

        static UiTable Table(object[] rows, params (string Header, string Property, double Width)[] columns)
        {
            var table = new UiTable { AutoGenerateColumns = false, ItemsSource = rows };
            foreach (var (header, property, width) in columns)
                table.Columns.Add(new DataGridTextColumn { Header = header, Binding = new Binding(property) { Mode = BindingMode.OneWay }, Width = new DataGridLength(width, DataGridLengthUnitType.Star) });
            return table;
        }
    }
}
