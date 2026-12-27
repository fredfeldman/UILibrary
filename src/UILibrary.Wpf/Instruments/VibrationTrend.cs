using System.Globalization;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>The size of a machine, as ISO 20816-3 divides them.</summary>
public enum MachineSize
{
    /// <summary>From 15 to 300 kW, or an electric motor with a shaft height from 160 to 315 mm.</summary>
    Medium,
    /// <summary>Above 300 kW, or an electric motor with a shaft height from 315 mm.</summary>
    Large,
}

/// <summary>Where a vibration is good or bad. The ends of the zones are in mm/s, as the effective value (RMS) of the speed.</summary>
/// <param name="Good">Up to here it is like new: zone A.</param>
/// <param name="Acceptable">Up to here it can run for as long as wanted: zone B.</param>
/// <param name="Poor">Up to here it can run for a while, until it is repaired: zone C. Above it, in zone D, it is damaged.</param>
public sealed record VibrationZones(double Good, double Acceptable, double Poor)
{
    /// <summary>
    /// The usual zones for industrial machines, known from ISO 10816-3 and ISO 20816-3. They are for motors, fans and the like with turning parts, and not for piston compressors. What the maker says goes first.
    /// </summary>
    /// <param name="isFlexible">On a frame or on dampers that move with the machine, and not on solid ground.</param>
    public static VibrationZones Of(MachineSize size, bool isFlexible) => (size, isFlexible) switch
    {
        (MachineSize.Medium, false) => new(1.4, 2.8, 4.5), (MachineSize.Large, true) => new(3.5, 7.1, 11), _ => new(2.3, 4.5, 7.1),
    };

    internal bool IsValid => Good > 0 && Acceptable > Good && Poor > Acceptable && double.IsFinite(Poor);

    /// <summary>A, B, C or D.</summary>
    public char ZoneOf(double value) => value <= Good ? 'A' : value <= Acceptable ? 'B' : value <= Poor ? 'C' : 'D';
}

/// <summary>
/// The vibration of a bearing over weeks and months. It says in which zone it is, how much it changed since the machine was new or repaired, and when it will reach the next zone if it goes on like this.
/// Use it from one thread.
/// </summary>
public sealed class VibrationTrend
{
    private readonly List<TrendPoint> _values = [];
    private readonly List<(DateTime Time, string Text)> _repairs = [];

    public VibrationTrend(string name, VibrationZones zones)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(zones);
        if (!zones.IsValid) throw new ArgumentException("Each zone ends above the one before.", nameof(zones));
        (Name, Zones) = (name, zones);
    }

    public string Name { get; }
    public VibrationZones Zones { get; }
    /// <summary>How far back to look for the direction. Sixty days to begin with.</summary>
    public TimeSpan Window { get; init; } = TimeSpan.FromDays(60);
    /// <summary>A forecast goes no further than this. Half a year to begin with.</summary>
    public TimeSpan Horizon { get; init; } = TimeSpan.FromDays(182);

    /// <summary>The values in mm/s, the oldest first.</summary>
    public IReadOnlyList<TrendPoint> Values => _values;
    /// <summary>After each of these the trend begins anew.</summary>
    public IReadOnlyList<(DateTime Time, string Text)> Repairs => _repairs;

    public event EventHandler? Changed;

    /// <summary>Adds a value in mm/s. NaN is left out. Take them at the same speed and load, or they cannot be compared.</summary>
    /// <exception cref="ArgumentException">The time is before the last one.</exception>
    public void Add(DateTime time, double value)
    {
        Put(new(time, value));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void AddRange(IEnumerable<TrendPoint> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        try { foreach (var value in values) Put(value); }
        finally { Changed?.Invoke(this, EventArgs.Empty); }
    }

    private void Put(TrendPoint value)
    {
        if (!double.IsFinite(value.Value)) return;
        if (value.Value < 0) throw new ArgumentOutOfRangeException(nameof(value), "An effective value is not below zero.");
        if (_values.Count > 0 && value.Time < _values[^1].Time) throw new ArgumentException($"Values must be in time order; {value.Time} is before {_values[^1].Time}.");
        _values.Add(value);
    }

    /// <summary>Notes a repair, such as "New bearing". What was before it does not count for the trend.</summary>
    public void AddRepair(DateTime time, string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        var index = _repairs.Count;
        while (index > 0 && _repairs[index - 1].Time > time) index--;
        _repairs.Insert(index, (time, text));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private TrendPoint[] SinceRepair => _repairs.Count == 0 ? [.. _values] : [.. _values.Where(v => v.Time >= _repairs[^1].Time)];

    /// <summary>The value in mm/s when it was new or repaired: the middle one of the first five since then. NaN without at least five.</summary>
    public double Baseline => SinceRepair is { Length: >= 5 } values ? values.Take(5).Select(v => v.Value).Order().ElementAt(2) : double.NaN;

    /// <summary>
    /// The straight line through the values of the <see cref="Window"/>: its value at the last time, and how much it goes up each day. Null with less than six values, or when they are spread too much to tell a direction.
    /// </summary>
    public (double Value, double PerDay)? Line
    {
        get
        {
            if (_values.Count == 0) return null;
            var end = _values[^1].Time;
            var values = SinceRepair.Where(v => v.Time >= end - Window).ToArray();
            if (values.Length < 6) return null;
            var points = values.Select(v => (X: (v.Time - end).TotalDays, Y: v.Value)).ToArray();
            double meanX = points.Average(p => p.X), meanY = points.Average(p => p.Y);
            double xx = points.Sum(p => (p.X - meanX) * (p.X - meanX)), xy = points.Sum(p => (p.X - meanX) * (p.Y - meanY));
            if (xx <= 0) return null;
            var slope = xy / xx;
            var rest = points.Sum(p => Math.Pow(p.Y - meanY - slope * (p.X - meanX), 2));
            // The slope has to be clearly larger than its own error.
            if (slope == 0 || Math.Abs(slope) < 3 * Math.Sqrt(rest / (points.Length - 2) / xx)) return null;
            return (meanY - slope * meanX, slope);
        }
    }

    /// <summary>When the line gets to a value in mm/s. Null when it is there already, does not go up, or needs longer than the <see cref="Horizon"/>.</summary>
    public DateTime? Reaches(double value)
    {
        if (Line is not { PerDay: > 0 } line || line.Value >= value) return null;
        var days = (value - line.Value) / line.PerDay;
        return days > Horizon.TotalDays ? null : _values[^1].Time.AddDays(days);
    }

    /// <summary>What a person should know, with the worst first. Empty when all is well.</summary>
    public IReadOnlyList<InstrumentFinding> Check(ChartUnits units = ChartUnits.Metric)
    {
        var found = new List<InstrumentFinding>();
        if (_values.Count == 0) return found;
        var last = _values[^1].Value;
        var zone = Zones.ZoneOf(last);
        if (zone == 'D') found.Add(new(Tone.Danger, UiTexts.Get("So strong that the machine takes damage")));
        else if (zone == 'C') found.Add(new(Tone.Warning, UiTexts.Get("Too strong to run on for long. Plan a repair")));
        // ISO 20816-1 calls a change of a quarter of the end of zone B a large one, also when it is still in a good zone.
        if (Math.Abs(last - Baseline) > Zones.Acceptable / 4)
            found.Add(new(zone == 'D' ? Tone.Danger : Tone.Warning, UiTexts.Fill($"Changed from {ValueText(Baseline, units)} to {ValueText(last, units)}. Find out why, also when the zone is good")));
        var next = zone is 'A' or 'B' ? Zones.Acceptable : Zones.Poor;
        if (zone != 'D' && Reaches(next) is { } when)
            found.Add(new(when - _values[^1].Time < TimeSpan.FromDays(30) ? Tone.Warning : Tone.Accent, UiTexts.Fill($"Gets to {ValueText(next, units)} around {when.ToString("d", CultureInfo.CurrentCulture)} if it goes on like this")));
        return [.. found.OrderByDescending(f => f.Tone)];
    }

    internal static (double Factor, string Unit, string Format) UnitOf(ChartUnits units) => units == ChartUnits.UnitedStates ? (1 / 25.4, "in/s", "0.00") : (1, "mm/s", "0.0");

    internal static string ValueText(double value, ChartUnits units)
    {
        var (factor, unit, format) = UnitOf(units);
        return $"{(value * factor).ToString(format, CultureInfo.CurrentCulture)} {unit}";
    }
}
