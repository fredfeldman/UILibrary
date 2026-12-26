using UILibrary.Data;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Wpf.LiveData;

/// <summary>Feeds charts, alarms, envelopes and drawings from a <see cref="PointSource"/>. Each call goes on until its result is disposed.</summary>
public static class PointFollowing
{
    /// <summary>Adds a reading in every round, also when the value stays the same. Without a signal the line has a gap.</summary>
    public static IDisposable Follow(this TrendSeries series, PointSource source, string point)
    {
        var from = source[point];
        return On(source, [from], e =>
        {
            // The clock can go back, as at the end of summer time. The line waits for it then.
            if (series.Count == 0 || e.Time >= series[^1].Time) series.Add(e.Time, from.Value);
        });
    }

    /// <summary>Records the states of a point: their names in <see cref="PointDefinition.States"/>, or else the value as it is written. Without a signal the state is not known.</summary>
    public static IDisposable Follow(this StateTrack track, PointSource source, string point)
    {
        var from = source[point];
        return On(source, [from], e =>
        {
            if (track.Until is null || e.Time >= track.Until) track.Add(e.Time, from.HasSignal ? from.ValueText : null);
        });
    }

    public static IDisposable Follow(this BarItem bar, PointSource source, string point)
    {
        var from = source[point];
        bar.Value = from.Value;
        return On(source, [from], _ => bar.Value = from.Value);
    }

    /// <summary>Raises and clears an alarm by a value, such as <c>v => v > 25</c>. Without a signal the alarm stays as it is, because nobody knows; add one with <see cref="FollowSignal"/> for that.</summary>
    public static IDisposable Follow(this AlarmItem alarm, PointSource source, string point, Func<double, bool> isActive)
    {
        var from = source[point];
        TakeUnit(alarm, from);
        return On(source, [from], _ =>
        {
            alarm.Value = from.Value;
            if (from.HasSignal) alarm.Condition = isActive(from.Value);
        });
    }

    /// <summary>Raises and clears an alarm by its <see cref="AlarmItem.Limit"/>, with its deadband and delays. Without a signal the alarm stays as it is, because nobody knows.</summary>
    /// <exception cref="ArgumentException">The alarm has no limit.</exception>
    public static IDisposable Follow(this AlarmItem alarm, PointSource source, string point)
    {
        if (alarm.Limit is null) throw new ArgumentException($"The alarm \"{alarm.Name}\" has no limit. Set it, or give a condition such as v => v > 25.");
        var from = source[point];
        TakeUnit(alarm, from);
        return On(source, [from], _ => alarm.Value = from.Value);
    }

    /// <summary>Sets a condition by a value, such as <c>v => v > 0.5</c>. Without a function, a value other than 0 means that it is met. Without a signal the condition is not known.</summary>
    public static IDisposable Follow(this InterlockItem item, PointSource source, string point, Func<double, bool>? isMet = null)
    {
        var from = source[point];
        Set();
        return On(source, [from], _ => Set());

        void Set() => item.IsMet = !from.HasSignal ? null : isMet is null ? from.IsOn : isMet(from.Value);
    }

    /// <summary>Shows a point at an input or output, with its unit and format.</summary>
    public static IDisposable Follow(this IoChannel channel, PointSource source, string point)
    {
        var from = source[point];
        (channel.Unit, channel.Format, channel.Value) = (from.Unit, from.Definition.Format, from.Value);
        return On(source, [from], _ => channel.Value = from.Value);
    }

    /// <summary>Sets a stage from the output in percent: 0 is off. For a stage that is only on or off, any other value is on. Without a signal the stage is not known.</summary>
    public static IDisposable Follow(this CapacityStage stage, PointSource source, string point, bool isVariable = false)
    {
        var from = source[point];
        Set();
        return On(source, [from], _ => Set());

        void Set()
        {
            stage.IsRunning = from.HasSignal ? from.Value != 0 : null;
            stage.Output = isVariable && from.HasSignal ? from.Value : 100;
        }
    }

    /// <summary>Collects a step test from the output of a controller and its measured value.</summary>
    public static IDisposable Follow(this StepRecorder recorder, PointSource source, string output, string measured)
    {
        var (from, value) = (source[output], source[measured]);
        return On(source, [from, value], e => recorder.Add(e.Time, from.Value, value.Value));
    }

    // An alarm with a unit of its own has its own format too.
    private static void TakeUnit(AlarmItem alarm, DataPoint point)
    {
        if (alarm.Unit is null) (alarm.Unit, alarm.Format) = (point.Unit, point.Definition.Format);
    }

    /// <summary>Raises an alarm while a point has no signal.</summary>
    public static IDisposable FollowSignal(this AlarmItem alarm, PointSource source, string point)
    {
        var from = source[point];
        return On(source, [from], _ => alarm.Condition = !from.HasSignal);
    }

    /// <summary>Moves the operating point. Both points have to be saturated temperatures, not pressures.</summary>
    public static IDisposable Follow(this UiCompressorEnvelope envelope, PointSource source, string evaporating, string condensing)
    {
        var (low, high) = (source[evaporating], source[condensing]);
        return On(source, [low, high], _ => envelope.SetOperatingPoint(low.Value, high.Value));
    }

    /// <summary>
    /// Writes live values next to the symbols on a drawing: each point beside the device whose tag is its <see cref="PointDefinition.Device"/>.
    /// Devices drawn as a box have no room for it. The values are not part of the document.
    /// </summary>
    public static IDisposable ShowPoints(this UiWiringDiagram diagram, PointSource source)
    {
        var before = diagram.DeviceNote;
        var texts = Texts();
        Func<DiagramDevice, string?> note = device => string.Join("  ", new[] { before?.Invoke(device), texts.GetValueOrDefault(device.Tag) }.Where(t => !string.IsNullOrEmpty(t)));
        diagram.DeviceNote = note;
        source.Updated += OnUpdated;
        return new Ending(() =>
        {
            source.Updated -= OnUpdated;
            if (diagram.DeviceNote == note) diagram.DeviceNote = before;
        });

        void OnUpdated(object? sender, PointsUpdatedEventArgs e)
        {
            // Drawing again costs time, so only when something reads differently.
            var now = Texts();
            if (now.Count == texts.Count && now.All(t => texts.GetValueOrDefault(t.Key) == t.Value)) return;
            texts = now;
            diagram.RefreshNotes();
        }

        Dictionary<string, string> Texts() => source.Points.Where(p => !string.IsNullOrEmpty(p.Definition.Device)).GroupBy(p => p.Definition.Device!)
            .ToDictionary(d => d.Key, d => string.Join(", ", d.Select(p => p.ValueText)));
    }

    /// <summary>Shows a point as the present reading of a loop test. Its unit has to be that of the test.</summary>
    public static IDisposable Follow(this LoopTest test, PointSource source, string point)
    {
        var from = source[point];
        test.Reading = from.Value;
        return On(source, [from], _ => test.Reading = from.Value);
    }

    /// <summary>Sets a cause or an effect by a value, such as <c>v => v > 25</c>. Without a function, a value other than 0 means that it is active. Without a signal it is not known.</summary>
    public static IDisposable Follow(this CauseEffectItem item, PointSource source, string point, Func<double, bool>? isActive = null)
    {
        var from = source[point];
        Set();
        return On(source, [from], _ => Set());

        void Set() => item.IsActive = !from.HasSignal ? null : isActive is null ? from.IsOn : isActive(from.Value);
    }

    /// <summary>Counts what a meter reads. The point is the reading of the meter, which only goes up, and not the power.</summary>
    public static IDisposable Follow(this EnergyUse use, PointSource source, string point)
    {
        var from = source[point];
        return On(source, [from], e => use.AddReading(e.Time, from.Value));
    }

    private static Ending On(PointSource source, DataPoint[] points, Action<PointsUpdatedEventArgs> action)
    {
        source.Updated += OnUpdated;
        return new Ending(() => source.Updated -= OnUpdated);

        void OnUpdated(object? sender, PointsUpdatedEventArgs e)
        {
            if (points.Any(e.Points.Contains)) action(e);
        }
    }

    private sealed class Ending(Action end) : IDisposable
    {
        private Action? _end = end;
        public void Dispose() => Interlocked.Exchange(ref _end, null)?.Invoke();
    }
}
