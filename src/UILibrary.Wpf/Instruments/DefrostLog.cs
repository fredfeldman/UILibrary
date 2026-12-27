using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>What a cooler does. The names are those that most controllers use.</summary>
public enum DefrostPhase
{
    Cooling,
    /// <summary>The refrigerant is sucked out of the cooler before it gets warm.</summary>
    PumpDown,
    Heating,
    /// <summary>The water runs off.</summary>
    Dripping,
    /// <summary>It is cold again, but the fans wait until the last drops have frozen.</summary>
    FanDelay,
}

/// <summary>What ended the heating of a defrost.</summary>
public enum DefrostEnd
{
    /// <summary>It is still heating, or was seen only in part.</summary>
    Unknown,
    /// <summary>The cooler got warm enough. That is how it should be.</summary>
    Temperature,
    /// <summary>The longest time was over first.</summary>
    Time,
    /// <summary>Neither, such as a person.</summary>
    Stopped,
}

/// <summary>A reading during a defrost.</summary>
/// <param name="Coil">The temperature of the cooler, in °C. NaN when it is not known.</param>
/// <param name="Room">The temperature of the air in the room, in °C. NaN when it is not known.</param>
public readonly record struct DefrostReading(DateTime Time, DefrostPhase Phase, double Coil, double Room);

/// <summary>One defrost, from a <see cref="DefrostLog"/>.</summary>
public sealed class Defrost
{
    private readonly List<DefrostReading> _readings;
    private readonly DefrostLog _log;

    internal Defrost(DefrostLog log, DateTime start, IEnumerable<DefrostReading> before) => (_log, Start, _readings) = (log, start, [.. before]);

    public DateTime Start { get; }
    /// <summary>With some from before the start, and from the time after it.</summary>
    public IReadOnlyList<DefrostReading> Readings => _readings;
    /// <summary>When it was cooling again. Null while it goes on.</summary>
    public DateTime? Finish { get; private set; }
    /// <summary>The log did not see how it started, so its times are too short.</summary>
    public bool IsPartial => _readings.Count == 0 || _readings[0].Time >= Start;
    public TimeSpan HeatingTime { get; private set; }
    public DefrostEnd End { get; private set; }
    /// <summary>The highest temperature of the cooler while it was heated.</summary>
    public double CoilHighest { get; private set; } = double.NaN;
    /// <summary>The room just before.</summary>
    public double RoomBefore => _readings.LastOrDefault(r => r.Time < Start, new(default, default, double.NaN, double.NaN)).Room;
    public double RoomHighest { get; private set; } = double.NaN;
    /// <summary>How long it took after the start until the room was as cold as before, within half a kelvin. Null when it was not, or is not known.</summary>
    public TimeSpan? RoomBackAfter { get; private set; }

    internal void Add(DefrostReading now)
    {
        var last = _readings.Count > 0 && _readings[^1].Time >= Start ? _readings[^1] : (DefrostReading?)null;
        _readings.Add(now);
        // The phase of a reading lasts until the next one.
        if (last is { Phase: DefrostPhase.Heating })
        {
            HeatingTime += now.Time - last.Value.Time;
            CoilHighest = Highest(CoilHighest, now.Coil);
        }
        if (now.Phase == DefrostPhase.Heating) (CoilHighest, End) = (Highest(CoilHighest, now.Coil), DefrostEnd.Unknown);
        else if (last is { Phase: DefrostPhase.Heating } && !IsPartial)
            // The last reading can be a little before the end.
            End = CoilHighest >= _log.EndTemperature - 0.5 ? DefrostEnd.Temperature : HeatingTime >= _log.LongestHeating * 0.97 ? DefrostEnd.Time : DefrostEnd.Stopped;
        if (now.Phase == DefrostPhase.Cooling) Finish ??= now.Time;
        if (RoomBackAfter is null)
        {
            RoomHighest = Highest(RoomHighest, now.Room);
            if (Finish is not null && now.Room <= RoomBefore + 0.5) RoomBackAfter = now.Time - Start;
        }

        static double Highest(double a, double b) => double.IsNaN(a) ? b : double.IsNaN(b) ? a : Math.Max(a, b);
    }

    /// <summary>The phases with their times after the start.</summary>
    internal IEnumerable<(DefrostPhase Phase, TimeSpan From, TimeSpan To)> Phases
    {
        get
        {
            var inside = _readings.Where(r => r.Time >= Start).ToArray();
            for (var i = 0; i < inside.Length;)
            {
                var next = i;
                while (next < inside.Length && inside[next].Phase == inside[i].Phase) next++;
                yield return (inside[i].Phase, inside[i].Time - Start, inside[Math.Min(next, inside.Length - 1)].Time - Start);
                i = next;
            }
        }
    }
}

/// <summary>
/// Cuts the readings of a cooler into defrosts, and says what is wrong with them: ended by time, longer than usual, or not needed so often. Use it from one thread.
/// </summary>
public sealed class DefrostLog
{
    private readonly List<Defrost> _defrosts = [];
    private readonly Queue<DefrostReading> _before = [];
    private DefrostReading? _last;

    /// <param name="endTemperature">The temperature of the cooler that ends the heating, in °C. The setting of the controller.</param>
    /// <param name="longestHeating">The time after which the controller ends the heating anyway.</param>
    public DefrostLog(double endTemperature, TimeSpan longestHeating)
    {
        if (!double.IsFinite(endTemperature)) throw new ArgumentOutOfRangeException(nameof(endTemperature));
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(longestHeating, TimeSpan.Zero);
        (EndTemperature, LongestHeating) = (endTemperature, longestHeating);
    }

    public double EndTemperature { get; }
    public TimeSpan LongestHeating { get; }
    /// <summary>The highest temperature that the room may have, in °C. NaN, the default, for none.</summary>
    public double RoomMaximum { get; init; } = double.NaN;
    /// <summary>How long to keep readings before and after a defrost. They show whether the room gets cold again. Ten minutes before, and an hour after it.</summary>
    public TimeSpan TimeBefore { get; init; } = TimeSpan.FromMinutes(10);
    public TimeSpan TimeAfter { get; init; } = TimeSpan.FromHours(1);
    /// <summary>The oldest defrosts go first. 60 to begin with.</summary>
    public int Capacity { get; init; } = 60;

    public IReadOnlyList<Defrost> Defrosts => _defrosts;

    /// <summary>After each reading.</summary>
    public event EventHandler? Changed;

    /// <summary>Adds what the controller says now. Call it all the time, also while the cooler cools.</summary>
    /// <exception cref="ArgumentException">The time is before the last one.</exception>
    public void Add(DateTime time, DefrostPhase phase, double coil, double room)
    {
        if (_last is { } before && time < before.Time) throw new ArgumentException($"Readings must be in time order; {time} is before {before.Time}.", nameof(time));
        var now = new DefrostReading(time, phase, coil, room);
        var current = _defrosts.Count > 0 ? _defrosts[^1] : null;
        if (phase != DefrostPhase.Cooling && (_last is null || _last.Value.Phase == DefrostPhase.Cooling))
        {
            while (_before.Count > 0 && time - _before.Peek().Time > TimeBefore) _before.Dequeue();
            _defrosts.Add(current = new(this, time, _before));
            if (_defrosts.Count > Math.Max(Capacity, 1)) _defrosts.RemoveAt(0);
        }
        if (current is not null && (current.Finish is not { } finish || time - finish <= TimeAfter)) current.Add(now);
        if (phase == DefrostPhase.Cooling)
        {
            _before.Enqueue(now);
            while (time - _before.Peek().Time > TimeBefore) _before.Dequeue();
        }
        else _before.Clear();
        _last = now;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>What a person should know about the last defrosts, with the worst first. Empty when all is well.</summary>
    public IReadOnlyList<InstrumentFinding> Check(ChartUnits units = ChartUnits.Metric)
    {
        var texts = UnitTexts.Of(units);
        var found = new List<InstrumentFinding>();
        var ended = _defrosts.Where(d => d.End != DefrostEnd.Unknown).ToArray();
        if (ended.Length == 0) return found;
        var last = ended[^1];
        var byTime = ended.Reverse().TakeWhile(d => d.End == DefrostEnd.Time).Count();
        if (byTime >= 3) found.Add(new(Tone.Danger, UiTexts.Fill($"The last {byTime} defrosts ended by time. There may still be ice. Look at the heaters, the valve and the sensor")));
        else if (byTime > 0) found.Add(new(Tone.Warning, UiTexts.Fill($"Ended by time at {(double.IsFinite(last.CoilHighest) ? texts.DegreeText(last.CoilHighest) : UiTexts.Get("No signal"))}, before the cooler had {texts.DegreeText(EndTemperature)}")));
        if (last.RoomHighest > RoomMaximum) found.Add(new(Tone.Warning, UiTexts.Fill($"The room got up to {texts.DegreeText(last.RoomHighest)}, and {texts.DegreeText(RoomMaximum)} is allowed")));

        // The ten before it say what is usual.
        var usual = ended.SkipLast(1).Where(d => d.End == DefrostEnd.Temperature).TakeLast(10).Select(d => d.HeatingTime).Order().ToArray();
        if (last.End == DefrostEnd.Temperature && usual.Length >= 3)
        {
            var middle = usual[usual.Length / 2];
            if (last.HeatingTime > middle * 1.5 && last.HeatingTime - middle > TimeSpan.FromMinutes(2))
                found.Add(new(Tone.Warning, UiTexts.Fill($"Took {UiSetpointProgram.TimeText(last.HeatingTime)} to heat, and {UiSetpointProgram.TimeText(middle)} is usual. There was more ice, or less heat")));
        }
        if (ended.Length >= 4 && ended.TakeLast(4).All(d => d.End == DefrostEnd.Temperature && d.HeatingTime < LongestHeating * 0.2))
            found.Add(new(Tone.Accent, UiTexts.Get("There is little ice each time. Fewer defrosts may be enough")));
        return found;
    }
}
