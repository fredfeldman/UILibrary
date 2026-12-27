using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>
/// How warm a motor is, worked out from its current, as a thermal overload relay does it: at 100 % the relay trips. One body that heats up while the motor runs, and cools down slower while it stands still.
/// It shows and foresees. It is no protection: that is for a relay. Use it from one thread.
/// </summary>
public sealed class MotorThermalModel
{
    /// <summary>The current of the test from which trip classes have their names, in rated currents.</summary>
    private const double ClassCurrent = 7.2;

    private readonly List<TrendPoint> _history = [];
    private readonly List<DateTime> _starts = [];
    private double _level;
    private bool _wasRunning;

    /// <param name="ratedCurrent">In amperes.</param>
    /// <param name="heatingTime">The time constant while the motor runs.</param>
    /// <param name="coolingTime">The time constant while it stands still. Without its fan a motor needs two to four times as long.</param>
    public MotorThermalModel(double ratedCurrent, TimeSpan heatingTime, TimeSpan coolingTime)
    {
        if (!(ratedCurrent > 0) || !double.IsFinite(ratedCurrent)) throw new ArgumentOutOfRangeException(nameof(ratedCurrent));
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(heatingTime, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(coolingTime, TimeSpan.Zero);
        (RatedCurrent, HeatingTime, CoolingTime) = (ratedCurrent, heatingTime, coolingTime);
    }

    /// <summary>A relay that trips from cold after some seconds at 7.2 times the rated current, such as 10 for the slowest one of class 10.</summary>
    /// <param name="coolingFactor">How much slower the motor cools than it heats up.</param>
    public static MotorThermalModel FromTripTime(double ratedCurrent, double seconds, double coolingFactor = 3, double overload = 1.05)
    {
        if (!(seconds > 0) || !double.IsFinite(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
        if (!(coolingFactor > 0) || !double.IsFinite(coolingFactor)) throw new ArgumentOutOfRangeException(nameof(coolingFactor));
        if (!(overload >= 1 && overload < ClassCurrent)) throw new ArgumentOutOfRangeException(nameof(overload));
        var end = Math.Pow(ClassCurrent / overload, 2);
        var heating = TimeSpan.FromSeconds(seconds / Math.Log(end / (end - 1)));
        return new(ratedCurrent, heating, heating * coolingFactor) { Overload = overload };
    }

    public double RatedCurrent { get; }
    public TimeSpan HeatingTime { get; }
    public TimeSpan CoolingTime { get; }
    /// <summary>The current that just does not trip, in rated currents. 1.05 to begin with.</summary>
    public double Overload { get; init; } = 1.05;
    /// <summary>The level in % that is worth a warning. 90 to begin with.</summary>
    public double WarningLevel { get; init; } = 90;
    /// <summary>The current while it starts, in amperes, and for how long. With both the model says when the next start is possible.</summary>
    public double StartingCurrent { get; init; } = double.NaN;
    public TimeSpan StartTime { get; init; }
    /// <summary>How many starts the maker allows in an hour. 0 for no limit.</summary>
    public int MaximumStarts { get; init; }
    /// <summary>How long the levels stay in <see cref="History"/>. Two hours to begin with.</summary>
    public TimeSpan KeepFor { get; init; } = TimeSpan.FromHours(2);

    /// <summary>The warmth in %. A relay trips at 100.</summary>
    public double Level => _level * 100;
    /// <summary>The last known current, in amperes. NaN before the first.</summary>
    public double Current { get; private set; } = double.NaN;
    /// <summary>The time of the last reading, also of one without a current.</summary>
    public DateTime? Time { get; private set; }
    /// <summary>False when the last reading had no current. The model goes on with the one before.</summary>
    public bool HasSignal { get; private set; }
    public bool IsRunning => IsRunningAt(Current);
    /// <summary>The level in % over the time.</summary>
    public IReadOnlyList<TrendPoint> History => _history;

    public event EventHandler? Changed;

    private bool IsRunningAt(double current) => current > RatedCurrent * 0.05;
    private double EndAt(double current) => double.IsFinite(current) ? Math.Pow(current / (Overload * RatedCurrent), 2) : 0;
    private TimeSpan ConstantAt(double current) => IsRunningAt(current) ? HeatingTime : CoolingTime;

    /// <summary>The level in % after some time at a current, from the level now.</summary>
    public double LevelAfter(TimeSpan time, double current) => After(_level, time, current) * 100;

    private double After(double level, TimeSpan time, double current)
    {
        var end = EndAt(current);
        return end + (level - end) * Math.Exp(-(time / ConstantAt(current)));
    }

    /// <summary>Adds the current now. The one before is taken for the time until now. NaN means that there is no signal.</summary>
    /// <exception cref="ArgumentException">The time is before the last one.</exception>
    public void Add(DateTime time, double current)
    {
        if (Time is { } last)
        {
            if (time < last) throw new ArgumentException($"Readings must be in time order; {time} is before {last}.", nameof(time));
            _level = After(_level, time - last, Current);
        }
        Time = time;
        HasSignal = double.IsFinite(current) && current >= 0;
        if (HasSignal)
        {
            // The first reading does not tell when it was started.
            if (IsRunningAt(current) && !_wasRunning && double.IsFinite(Current)) _starts.Add(time);
            _wasRunning = IsRunningAt(current);
            Current = current;
        }
        _history.Add(new(time, Level));
        if (_history[0].Time < time - KeepFor * 1.1) _history.RemoveAll(p => p.Time < time - KeepFor);
        _starts.RemoveAll(s => s <= time - TimeSpan.FromHours(1));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Sets the level in %, such as the one that was saved, or that of the relay itself.</summary>
    public void SetLevel(double percent)
    {
        if (!double.IsFinite(percent) || percent < 0) throw new ArgumentOutOfRangeException(nameof(percent));
        _level = percent / 100;
        if (Time is { } time) _history.Add(new(time, percent));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The time until it trips when the current stays. Zero when it is at 100 % already, and null when it never trips.</summary>
    public TimeSpan? TimeToTrip(double current)
    {
        if (_level >= 1) return TimeSpan.Zero;
        var end = EndAt(current);
        return end <= 1 ? null : ConstantAt(current) * Math.Log((end - _level) / (end - 1));
    }

    /// <summary>The time until it trips at the current now.</summary>
    public TimeSpan? TripsIn => TimeToTrip(Current);

    /// <summary>The highest level in % from which a start does not reach 100 %. Below 0 the motor is too weak for such a start, and NaN when the start is not known.</summary>
    public double HighestLevelToStart
    {
        get
        {
            if (!(StartingCurrent > 0) || StartTime <= TimeSpan.Zero) return double.NaN;
            var end = EndAt(StartingCurrent);
            return end <= 1 ? 100 : (end - (end - 1) * Math.Exp(StartTime / HeatingTime)) * 100;
        }
    }

    /// <summary>How long it has to stand still until it can be started again without a trip. Zero when it can start now, and null when it never can or the start is not known.</summary>
    public TimeSpan? CanStartIn
    {
        get
        {
            var highest = HighestLevelToStart;
            if (double.IsNaN(highest) || highest <= 0) return null;
            return Level <= highest ? TimeSpan.Zero : CoolingTime * Math.Log(Level / highest);
        }
    }

    /// <summary>The starts in the last hour.</summary>
    public int StartsInHour => _starts.Count;

    /// <summary>What a person should know, with the worst first. Empty when all is well.</summary>
    public IReadOnlyList<InstrumentFinding> Check()
    {
        var found = new List<InstrumentFinding>();
        if (Level >= 100) found.Add(new(Tone.Danger, UiTexts.Get("A relay would have tripped")));
        else if (TripsIn is { } trip) found.Add(new(trip < TimeSpan.FromMinutes(5) ? Tone.Danger : Tone.Warning, UiTexts.Fill($"Trips in {UiSetpointProgram.TimeText(trip)} if the current stays")));
        else if (Level >= WarningLevel) found.Add(new(Tone.Warning, UiTexts.Get("Close to the trip, but it does not get there at this current")));
        if (HighestLevelToStart <= 0) found.Add(new(Tone.Danger, UiTexts.Get("Such a start trips even when the motor is cold")));
        else if (!IsRunning && CanStartIn is { } wait && wait > TimeSpan.Zero) found.Add(new(Tone.Warning, UiTexts.Fill($"Too warm to start. Wait {UiSetpointProgram.TimeText(wait)}")));
        if (MaximumStarts > 0 && StartsInHour > MaximumStarts) found.Add(new(Tone.Warning, UiTexts.Fill($"{StartsInHour} starts in the last hour, and {MaximumStarts} are allowed")));
        if (Time is not null && !HasSignal) found.Add(new(Tone.Neutral, UiTexts.Get("No current. The last one is used")));
        return [.. found.OrderByDescending(f => f.Tone)];
    }
}
