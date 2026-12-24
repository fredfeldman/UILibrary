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
        return On(source, [from], _ => { if (from.HasSignal) alarm.IsActive = isActive(from.Value); });
    }

    /// <summary>Raises an alarm while a point has no signal.</summary>
    public static IDisposable FollowSignal(this AlarmItem alarm, PointSource source, string point)
    {
        var from = source[point];
        return On(source, [from], _ => alarm.IsActive = !from.HasSignal);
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
