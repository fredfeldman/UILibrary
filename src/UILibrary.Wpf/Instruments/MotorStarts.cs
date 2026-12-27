using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>How a start of a motor went.</summary>
public enum MotorStartResult
{
    /// <summary>It is still starting.</summary>
    Starting,
    Running,
    /// <summary>It was switched off before it ran, such as by its protection.</summary>
    Stopped,
    /// <summary>The current stayed high for too long.</summary>
    Stalled,
}

/// <summary>The current of a motor from the moment it was switched on. Make one from a record of a soft starter or a meter, or let a <see cref="MotorStartLog"/> find the starts.</summary>
public sealed class MotorStart
{
    private readonly List<(double Seconds, double Current)> _readings = [];

    internal MotorStart(DateTime start, double ratedCurrent) => (Start, RatedCurrent) = (start, ratedCurrent);

    public DateTime Start { get; }
    public double RatedCurrent { get; }
    /// <summary>The seconds after the start, and the current in amperes.</summary>
    public IReadOnlyList<(double Seconds, double Current)> Readings => _readings;
    public MotorStartResult Result { get; internal set; }
    /// <summary>The time until the current was down to that of a running motor. Until now or the end for one that did not get there.</summary>
    public TimeSpan RunUpTime { get; internal set; }
    /// <summary>The highest current, in amperes.</summary>
    public double Highest { get; private set; }

    internal void Add(DateTime time, double current)
    {
        _readings.Add(((time - Start).TotalSeconds, current));
        Highest = Math.Max(Highest, current);
    }

    /// <summary>
    /// How much of the way to a trip the start used, in %, for the earliest time of the curve. Each moment counts for its part of the time that its current may last, as relays with a memory add it up.
    /// </summary>
    public double UsedOf(TripCurve curve)
    {
        ArgumentNullException.ThrowIfNull(curve);
        var last = curve.Earliest[^1];
        double used = 0;
        for (var i = 1; i < _readings.Count; i++)
        {
            var (from, to) = (_readings[i - 1], _readings[i]);
            var current = (from.Current + to.Current) / 2;
            // Above its last point the curve says nothing, but it is not slower there.
            var time = current > last.X ? curve.TimesAt(last.X).Earliest : curve.TimesAt(current).Earliest;
            if (double.IsFinite(time)) used += (to.Seconds - from.Seconds) / time;
        }
        return used * 100;
    }
}

/// <summary>
/// Finds the starts of a motor in the readings of its current, and says when they change: longer or higher than usual, too close to the trip curve, or without success.
/// It needs a reading every tenth of a second or so while the motor starts. Use it from one thread.
/// </summary>
public sealed class MotorStartLog
{
    private readonly List<MotorStart> _starts = [];
    private MotorStart? _current;
    private bool _isOn;
    private DateTime? _last, _calm;

    /// <param name="ratedCurrent">In amperes.</param>
    public MotorStartLog(double ratedCurrent)
    {
        if (!(ratedCurrent > 0) || !double.IsFinite(ratedCurrent)) throw new ArgumentOutOfRangeException(nameof(ratedCurrent));
        RatedCurrent = ratedCurrent;
    }

    public double RatedCurrent { get; }
    /// <summary>When the relay or breaker of the motor trips. Null to compare with none.</summary>
    public TripCurve? Protection { get; init; }
    /// <summary>The current in rated currents below which the motor runs. 1.25 to begin with.</summary>
    public double RunningLevel { get; init; } = 1.25;
    /// <summary>How long the current has to stay below that. Longer for a star-delta starter, whose current goes down once before it is switched over. Half a second to begin with.</summary>
    public TimeSpan CalmTime { get; init; } = TimeSpan.FromSeconds(0.5);
    /// <summary>A start that takes longer than this has stalled. A minute to begin with.</summary>
    public TimeSpan LongestStart { get; init; } = TimeSpan.FromMinutes(1);
    /// <summary>The part of the trip curve in % that a start may use. 80 to begin with.</summary>
    public double WarningLevel { get; init; } = 80;
    /// <summary>The oldest starts go first. 60 to begin with.</summary>
    public int Capacity { get; init; } = 60;

    public IReadOnlyList<MotorStart> Starts => _starts;

    /// <summary>After readings that belong to a start.</summary>
    public event EventHandler? Changed;

    /// <summary>Adds a reading in amperes. NaN is left out.</summary>
    /// <exception cref="ArgumentException">The time is before the last one.</exception>
    public void Add(DateTime time, double current)
    {
        if (Put(time, current)) Changed?.Invoke(this, EventArgs.Empty);
    }

    public void AddRange(IEnumerable<TrendPoint> readings)
    {
        ArgumentNullException.ThrowIfNull(readings);
        var isNew = false;
        try { foreach (var (time, value) in readings) isNew |= Put(time, value); }
        finally { if (isNew) Changed?.Invoke(this, EventArgs.Empty); }
    }

    private bool Put(DateTime time, double current)
    {
        if (_last is { } last && time < last) throw new ArgumentException($"Readings must be in time order; {time} is before {last}.", nameof(time));
        if (!double.IsFinite(current)) return false;
        var isFirst = _last is null;
        _last = time;
        var isOn = current > RatedCurrent * 0.1;
        // One that runs already was started before anyone looked.
        if (isOn && !_isOn && !isFirst)
        {
            _starts.Add(_current = new(time, RatedCurrent));
            if (_starts.Count > Math.Max(Capacity, 1)) _starts.RemoveAt(0);
            _calm = null;
        }
        _isOn = isOn;
        if (_current is not { } start) return false;
        start.Add(time, Math.Max(current, 0));
        if (start.Result == MotorStartResult.Running)
        {
            // A little of the time after it shows that it runs.
            if (!isOn || time - start.Start > start.RunUpTime * 1.3 + CalmTime * 2) _current = null;
            return true;
        }
        start.RunUpTime = time - start.Start;
        if (!isOn) (start.Result, _current) = (MotorStartResult.Stopped, null);
        else if (current > RatedCurrent * RunningLevel)
        {
            _calm = null;
            if (time - start.Start > LongestStart) (start.Result, _current) = (MotorStartResult.Stalled, null);
        }
        else
        {
            _calm ??= time;
            if (time - _calm.Value >= CalmTime) (start.Result, start.RunUpTime) = (MotorStartResult.Running, _calm.Value - start.Start);
        }
        return true;
    }

    /// <summary>What a person should know about the last start, with the worst first. Empty when all is well.</summary>
    public IReadOnlyList<InstrumentFinding> Check()
    {
        var found = new List<InstrumentFinding>();
        var ended = _starts.Where(s => s.Result != MotorStartResult.Starting).ToArray();
        if (ended.Length == 0) return found;
        var last = ended[^1];
        var time = UiMotorStart.Seconds(last.RunUpTime);
        if (last.Result == MotorStartResult.Stopped) found.Add(new(Tone.Danger, UiTexts.Fill($"Switched off after {time}, before it ran")));
        if (last.Result == MotorStartResult.Stalled) found.Add(new(Tone.Danger, UiTexts.Fill($"The current did not go down within {time}")));
        if (Protection is { } curve && last.UsedOf(curve) is var used && used >= WarningLevel)
            found.Add(new(used >= 100 ? Tone.Danger : Tone.Warning, UiTexts.Fill($"The start uses {UiMotorStart.Percent(used)} of the time until {curve.Name} trips")));

        // The ten before it say what is usual.
        var before = ended.SkipLast(1).Where(s => s.Result == MotorStartResult.Running).TakeLast(10).ToArray();
        if (last.Result != MotorStartResult.Running || before.Length < 3) return [.. found.OrderByDescending(f => f.Tone)];
        var usualTime = TimeSpan.FromSeconds(Middle(before.Select(s => s.RunUpTime.TotalSeconds)));
        if (last.RunUpTime > usualTime * 1.3 && last.RunUpTime - usualTime > TimeSpan.FromSeconds(0.3))
            found.Add(new(Tone.Warning, UiTexts.Fill($"Took {time} to start, and {UiMotorStart.Seconds(usualTime)} is usual. Look at the load, the bearings and the voltage")));
        if (Middle(before.Select(s => s.Highest)) is var usual && last.Highest > usual * 1.2)
            found.Add(new(Tone.Warning, UiTexts.Fill($"The current got up to {UiMotorStart.Amperes(last.Highest)}, and {UiMotorStart.Amperes(usual)} is usual")));
        return [.. found.OrderByDescending(f => f.Tone)];

        static double Middle(IEnumerable<double> values) => values.Order().ToArray() is var all ? all[all.Length / 2] : double.NaN;
    }
}
