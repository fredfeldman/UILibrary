using System.Collections.ObjectModel;
using System.ComponentModel;

namespace UILibrary.Wpf.Instruments;

/// <summary>One occurrence of an alarm. Create one yourself to show stored history.</summary>
public sealed class AlarmRecord(string name, AlarmSeverity severity, DateTime raisedAt) : INotifyPropertyChanged
{
    private DateTime? _acknowledgedAt, _clearedAt;
    private string? _acknowledgedBy;

    public string Name { get; } = name;
    public AlarmSeverity Severity { get; } = severity;
    /// <summary>The severity in the language of the app.</summary>
    public string SeverityText => Severity == AlarmSeverity.Alarm ? UiTexts.Get("Alarm") : UiTexts.Get("Warning");
    public DateTime RaisedAt { get; } = raisedAt;
    public DateTime? AcknowledgedAt { get => _acknowledgedAt; init => _acknowledgedAt = value; }
    public string? AcknowledgedBy { get => _acknowledgedBy; init => _acknowledgedBy = value; }
    public DateTime? ClearedAt { get => _clearedAt; init => _clearedAt = value; }

    /// <summary>The measured value when it was raised. Null for an alarm without one.</summary>
    public double? Value { get; init; }
    /// <summary>The limit that it went over.</summary>
    public double? Limit { get; init; }
    public string? Unit { get; init; }
    public string Format { get; init; } = "0.##";
    public string ValueText => Value is { } value ? AlarmItem.AlarmText(value, Format, Unit) : "";
    public string LimitText => Limit is { } limit ? AlarmItem.AlarmText(limit, Format, Unit) : "";

    /// <summary>Cleared and acknowledged: nothing more will happen to it.</summary>
    public bool IsClosed => AcknowledgedAt is not null && ClearedAt is not null;

    /// <summary>The words the alarm panel uses, and "Closed".</summary>
    public string StateText => (AcknowledgedAt, ClearedAt) switch
    {
        (null, null) => UiTexts.Get("New"),
        (not null, null) => UiTexts.Get("Acknowledged"),
        (null, not null) => UiTexts.Get("Cleared, not acknowledged"),
        _ => UiTexts.Get("Closed"),
    };

    /// <summary>From raised to cleared. Null while active.</summary>
    public TimeSpan? Duration => ClearedAt - RaisedAt;
    public string DurationText => Duration is not { } d ? "" : (d.Days > 0 ? $"{d.Days} d " : "") + d.ToString(@"hh\:mm\:ss");

    public event PropertyChangedEventHandler? PropertyChanged;

    internal void Acknowledge(DateTime time, string? by)
    {
        (_acknowledgedAt, _acknowledgedBy) = (time, by);
        foreach (var name in new[] { nameof(AcknowledgedAt), nameof(AcknowledgedBy), nameof(StateText), nameof(IsClosed) }) PropertyChanged?.Invoke(this, new(name));
    }

    internal void Clear(DateTime time)
    {
        _clearedAt = time;
        foreach (var name in new[] { nameof(ClearedAt), nameof(Duration), nameof(DurationText), nameof(StateText), nameof(IsClosed) }) PropertyChanged?.Invoke(this, new(name));
    }
}

public sealed class AlarmRecordEventArgs(AlarmRecord record) : EventArgs
{
    public AlarmRecord Record { get; } = record;
}

/// <summary>
/// Writes down every occurrence of the alarms it watches, newest first. In memory only: use <see cref="RecordChanged"/> to store
/// them. Keep one log for as long as the app runs, and use it on the UI thread.
/// </summary>
public sealed class AlarmLog
{
    private readonly ObservableCollection<AlarmRecord> _records = [];
    private readonly Dictionary<AlarmItem, List<AlarmRecord>> _open = [];

    private readonly TimeProvider _clock;

    public AlarmLog(int capacity = 1000, TimeProvider? clock = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        Capacity = capacity;
        Records = new(_records);
        _clock = clock ?? TimeProvider.System;
        CompleteSince = _clock.GetLocalNow().DateTime;
    }

    /// <summary>When full, the oldest closed record goes first.</summary>
    public int Capacity { get; }
    public ReadOnlyObservableCollection<AlarmRecord> Records { get; }

    /// <summary>Every alarm raised after this time has a record here. It moves on when the log is full and drops the oldest. Statistics over a longer time would count too few.</summary>
    public DateTime CompleteSince { get; private set; }

    /// <summary>A record was added, acknowledged or cleared.</summary>
    public event EventHandler<AlarmRecordEventArgs>? RecordChanged;

    /// <summary>Starts recording. An alarm that is already up is recorded with the time it was raised.</summary>
    public void Watch(params IEnumerable<AlarmItem> alarms)
    {
        foreach (var alarm in alarms)
        {
            if (!_open.TryAdd(alarm, [])) continue;
            alarm.Occurred += OnOccurred;
            // Also one that is shelved.
            if (alarm.RaisedAt is { } raised && (alarm.IsActive || alarm.AcknowledgedAt is null))
                Add(alarm, new(alarm.Name, alarm.Severity, raised) { Limit = alarm.Limit, Unit = alarm.Unit, Format = alarm.Format, AcknowledgedAt = alarm.AcknowledgedAt, AcknowledgedBy = alarm.AcknowledgedBy, ClearedAt = alarm.ClearedAt });
        }
    }

    /// <summary>Stops recording. Records it has stay as they are.</summary>
    public void Unwatch(AlarmItem alarm)
    {
        if (_open.Remove(alarm)) alarm.Occurred -= OnOccurred;
    }

    private void OnOccurred(object? sender, AlarmEventArgs e)
    {
        var alarm = (AlarmItem)sender!;
        if (e.Kind is AlarmEventKind.Shelved or AlarmEventKind.Unshelved) return;
        if (e.Kind == AlarmEventKind.Raised)
        {
            Add(alarm, new(alarm.Name, alarm.Severity, e.Time) { Value = double.IsFinite(alarm.Value) ? alarm.Value : null, Limit = alarm.Limit, Unit = alarm.Unit, Format = alarm.Format });
            return;
        }
        var open = _open[alarm];
        // One acknowledgement covers every occurrence nobody had seen.
        foreach (var record in open.Where(r => e.Kind == AlarmEventKind.Cleared ? r.ClearedAt is null : r.AcknowledgedAt is null).ToArray())
        {
            if (e.Kind == AlarmEventKind.Cleared) record.Clear(e.Time); else record.Acknowledge(e.Time, e.By);
            if (record.IsClosed) open.Remove(record);
            RecordChanged?.Invoke(this, new(record));
        }
    }

    private void Add(AlarmItem alarm, AlarmRecord record)
    {
        _open[alarm].Add(record);
        _records.Insert(0, record);
        if (_records.Count > Capacity)
        {
            var last = _records.Count - 1;
            while (last > 0 && !_records[last].IsClosed) last--;
            if (last == 0) last = _records.Count - 1; // all open
            var gone = _records[last];
            _records.RemoveAt(last);
            if (gone.RaisedAt >= CompleteSince) CompleteSince = gone.RaisedAt.AddTicks(1);
            foreach (var open in _open.Values) open.Remove(gone);
        }
        RecordChanged?.Invoke(this, new(record));
    }
}
