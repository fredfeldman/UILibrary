using System.ComponentModel;
using System.Globalization;

namespace UILibrary.Wpf.Instruments;

public enum AlarmSeverity { Warning, Alarm }

public enum AlarmState
{
    /// <summary>Not active, nothing to acknowledge.</summary>
    Normal,
    /// <summary>Active and not acknowledged.</summary>
    New,
    /// <summary>Active and acknowledged.</summary>
    Acknowledged,
    /// <summary>No longer active, but nobody acknowledged it. Stays until someone does.</summary>
    Cleared,
}

public enum AlarmEventKind { Raised, Acknowledged, Cleared }

public sealed class AlarmEventArgs(AlarmEventKind kind, DateTime time, string? by = null) : EventArgs
{
    public AlarmEventKind Kind { get; } = kind;
    public DateTime Time { get; } = time;
    /// <summary>Who acknowledged it, if known.</summary>
    public string? By { get; } = by;
}

/// <summary>One alarm of a <see cref="UiAlarmPanel"/>. The app sets <see cref="IsActive"/> from its data, on the UI thread.</summary>
public sealed class AlarmItem : INotifyPropertyChanged
{
    private readonly TimeProvider _clock;
    private bool _isActive;

    public AlarmItem(string name, AlarmSeverity severity = AlarmSeverity.Alarm, TimeProvider? clock = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        (Name, Severity, _clock) = (name, severity, clock ?? TimeProvider.System);
    }

    public string Name { get; }
    public AlarmSeverity Severity { get; }
    public AlarmState State { get; private set; }
    /// <summary>Local time the alarm last became active.</summary>
    public DateTime? RaisedAt { get; private set; }
    /// <summary>When and by whom it was acknowledged, since it was last raised.</summary>
    public DateTime? AcknowledgedAt { get; private set; }
    public string? AcknowledgedBy { get; private set; }
    /// <summary>When it ended, since it was last raised.</summary>
    public DateTime? ClearedAt { get; private set; }
    /// <summary>Times it became active since it was last acknowledged.</summary>
    public int Count { get; private set; }

    public bool NeedsAcknowledge => State is AlarmState.New or AlarmState.Cleared;

    /// <summary>Whether the alarm's condition is present now.</summary>
    public bool IsActive
    {
        get => _isActive;
        set
        {
            if (_isActive == value) return;
            _isActive = value;
            var now = _clock.GetLocalNow().DateTime;
            if (value)
            {
                RaisedAt = now;
                (AcknowledgedAt, AcknowledgedBy, ClearedAt) = (null, null, null);
                Count = NeedsAcknowledge ? Count + 1 : 1;
            }
            else ClearedAt = now;
            // Only an acknowledged alarm goes away by itself.
            SetState(value ? AlarmState.New : State == AlarmState.New ? AlarmState.Cleared : AlarmState.Normal, new(value ? AlarmEventKind.Raised : AlarmEventKind.Cleared, now));
        }
    }

    /// <summary>Marks the alarm as seen. False when there was nothing to acknowledge. Does not touch the cause.</summary>
    public bool Acknowledge(string? by = null)
    {
        if (!NeedsAcknowledge) return false;
        var now = _clock.GetLocalNow().DateTime;
        (AcknowledgedAt, AcknowledgedBy) = (now, string.IsNullOrWhiteSpace(by) ? null : by.Trim());
        SetState(_isActive ? AlarmState.Acknowledged : AlarmState.Normal, new(AlarmEventKind.Acknowledged, now, AcknowledgedBy));
        return true;
    }

    public string StateText => State switch
    {
        AlarmState.New => "New",
        AlarmState.Acknowledged => "Acknowledged",
        AlarmState.Cleared => "Cleared, not acknowledged",
        _ => "Normal",
    };

    /// <summary>When it was raised, and how often: "10:57:40 PM, 3 times".</summary>
    public string Detail => State == AlarmState.Normal || RaisedAt is not { } raised ? ""
        : raised.ToString(raised.Date == _clock.GetLocalNow().Date ? "T" : "G", CultureInfo.CurrentCulture) + (Count > 1 ? $", {Count} times" : "");

    /// <summary>Everything in words, for screen readers.</summary>
    public string Description => $"{Name}, {(Severity == AlarmSeverity.Alarm ? "alarm" : "warning")}, {StateText}" + (Detail.Length > 0 ? ", " + Detail : "");

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Raised for each step, for logs. <see cref="PropertyChanged"/> only says that something changed.</summary>
    public event EventHandler<AlarmEventArgs>? Occurred;

    private void SetState(AlarmState state, AlarmEventArgs step)
    {
        State = state;
        Occurred?.Invoke(this, step);
        PropertyChanged?.Invoke(this, new(null)); // everything depends on the state
    }
}
