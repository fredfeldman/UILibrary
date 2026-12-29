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
    /// <summary>Put aside for some time by the operator. It may be active or not, and asks for nothing.</summary>
    Shelved,
}

public enum AlarmEventKind { Raised, Acknowledged, Cleared, Shelved, Unshelved }

public sealed class AlarmEventArgs(AlarmEventKind kind, DateTime time, string? by = null) : EventArgs
{
    public AlarmEventKind Kind { get; } = kind;
    public DateTime Time { get; } = time;
    /// <summary>Who acknowledged or shelved it, if known. Null for a shelving that ended by its time.</summary>
    public string? By { get; } = by;
}

/// <summary>
/// One alarm of a <see cref="UiAlarmPanel"/>. The app sets <see cref="IsActive"/> from its data, or gives it a <see cref="Limit"/> and sets the <see cref="Value"/>. Use it on the UI thread.
/// </summary>
public sealed class AlarmItem : INotifyPropertyChanged
{
    private readonly TimeProvider _clock;
    private readonly Alert _pending, _shelving;
    private AlarmState _state;
    private bool _isActive, _condition;
    private double _value = double.NaN;
    private double? _limit;

    public AlarmItem(string name, AlarmSeverity severity = AlarmSeverity.Alarm, TimeProvider? clock = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        (Name, Severity, _clock) = (name, severity, clock ?? TimeProvider.System);
        (_pending, _shelving) = (new Alert(_clock), new Alert(_clock));
    }

    public string Name { get; }
    public AlarmSeverity Severity { get; }
    public AlarmState State => IsShelved ? AlarmState.Shelved : _state;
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


    // ---- What the data says ----

    /// <summary>How long the <see cref="Condition"/> has to last before the alarm is raised, so that a short peak does not raise it. Zero by default.</summary>
    public TimeSpan RaiseDelay { get; init => field = NotNegative(value); }
    /// <summary>How long the <see cref="Condition"/> has to be away before the alarm clears. Zero by default.</summary>
    public TimeSpan ClearDelay { get; init => field = NotNegative(value); }

    private static TimeSpan NotNegative(TimeSpan delay) => delay >= TimeSpan.Zero && delay <= TimeSpan.FromDays(30) ? delay : throw new ArgumentOutOfRangeException(nameof(delay), delay, "A delay is from 0 to 30 days.");

    /// <summary>What the data says now. The alarm follows it after its delay.</summary>
    public bool Condition
    {
        get => _condition;
        set
        {
            if (_condition == value) return;
            _condition = value;
            if (value == _isActive) { _pending.Cancel(); return; } // back before the delay was over
            var delay = value ? RaiseDelay : ClearDelay;
            if (delay == TimeSpan.Zero) IsActive = value;
            else _pending.After(delay, () => IsActive = _condition);
        }
    }

    /// <summary>The value at which the alarm is raised. Null for an alarm without one.</summary>
    public double? Limit
    {
        get => _limit;
        set
        {
            _limit = value;
            Compare();
            PropertyChanged?.Invoke(this, new(null));
        }
    }
    /// <summary>The alarm is raised below the limit, and not above it.</summary>
    public bool IsLowLimit { get; init; }
    /// <summary>How far the value has to go back over the limit before the alarm clears, so that a value near the limit does not raise it again and again.</summary>
    public double Deadband { get; init => field = value >= 0 && double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "A deadband is not negative."); }
    /// <summary>Of the value and the limit, such as "°C".</summary>
    public string? Unit { get; set; }
    /// <summary>.NET number format of the value and the limit.</summary>
    public string Format { get; set; } = "0.##";

    /// <summary>The measured value. With a <see cref="Limit"/>, setting it raises and clears the alarm. NaN, for no signal, leaves the alarm as it is.</summary>
    public double Value
    {
        get => _value;
        set
        {
            if (_value.Equals(value)) return;
            _value = value;
            Compare();
            foreach (var name in new[] { nameof(Value), nameof(ValueText), nameof(Detail), nameof(Description) }) PropertyChanged?.Invoke(this, new(name));
        }
    }

    private void Compare()
    {
        if (_limit is not { } limit || !double.IsFinite(_value)) return;
        var over = IsLowLimit ? limit - _value : _value - limit;
        Condition = over > (_condition ? -Deadband : 0);
    }

    public string ValueText => double.IsFinite(_value) ? AlarmText(_value, Format, Unit) : "";
    /// <summary>"above 25 °C" or "below 2 bar".</summary>
    public string LimitText => _limit is { } limit ? (IsLowLimit ? "below " : "above ") + AlarmText(limit, Format, Unit) : "";
    internal static string AlarmText(double value, string format, string? unit) => $"{value.ToString(format, CultureInfo.CurrentCulture)} {unit}".TrimEnd();

    /// <summary>Whether the alarm is raised. Setting it does so at once, without the delay.</summary>
    public bool IsActive
    {
        get => _isActive;
        set
        {
            _condition = value;
            _pending.Cancel();
            if (_isActive == value) return;
            _isActive = value;
            var now = _clock.GetLocalNow().DateTime;
            if (value)
            {
                RaisedAt = now;
                (AcknowledgedAt, AcknowledgedBy, ClearedAt) = (null, null, null);
                Count = _state is AlarmState.New or AlarmState.Cleared ? Count + 1 : 1;
            }
            else ClearedAt = now;
            // Only an acknowledged alarm goes away by itself.
            SetState(value ? AlarmState.New : _state == AlarmState.New ? AlarmState.Cleared : AlarmState.Normal, new(value ? AlarmEventKind.Raised : AlarmEventKind.Cleared, now));
            if (!value && IsShelved) AcknowledgeNow(ShelvedBy);
        }
    }

    /// <summary>Marks the alarm as seen. False when there was nothing to acknowledge. Does not touch the cause.</summary>
    public bool Acknowledge(string? by = null)
    {
        if (!NeedsAcknowledge) return false;
        AcknowledgeNow(by);
        return true;
    }

    private void AcknowledgeNow(string? by)
    {
        if (_state is not (AlarmState.New or AlarmState.Cleared)) return;
        var now = _clock.GetLocalNow().DateTime;
        (AcknowledgedAt, AcknowledgedBy) = (now, string.IsNullOrWhiteSpace(by) ? null : by.Trim());
        SetState(_isActive ? AlarmState.Acknowledged : AlarmState.Normal, new(AlarmEventKind.Acknowledged, now, AcknowledgedBy));
    }

    // ---- Shelving ----

    /// <summary>When the alarm comes back by itself. Null when it is not shelved.</summary>
    public DateTime? ShelvedUntil { get; private set; }
    public string? ShelvedBy { get; private set; }
    public bool IsShelved => ShelvedUntil is not null;

    /// <summary>
    /// Puts the alarm aside for some time, such as while someone repairs what causes it. It does not flash or ask for anything then, and says until when. Its history goes on.
    /// When it clears meanwhile, that counts as acknowledged by who shelved it. When it is still active at the end, it asks to be acknowledged as before.
    /// </summary>
    /// <param name="time">Up to 30 days.</param>
    public void Shelve(TimeSpan time, string? by = null)
    {
        if (time <= TimeSpan.Zero || time > TimeSpan.FromDays(30)) throw new ArgumentOutOfRangeException(nameof(time), time, "Shelve an alarm for some time, up to 30 days.");
        var now = _clock.GetLocalNow().DateTime;
        (ShelvedUntil, ShelvedBy) = (now + time, string.IsNullOrWhiteSpace(by) ? null : by.Trim());
        _shelving.After(time, () => EndShelving(null));
        // One that is over already must not come back.
        if (_state == AlarmState.Cleared) AcknowledgeNow(ShelvedBy);
        SetState(_state, new(AlarmEventKind.Shelved, now, ShelvedBy));
    }

    /// <summary>Ends the shelving before its time. False when the alarm was not shelved.</summary>
    public bool Unshelve(string? by = null) => EndShelving(string.IsNullOrWhiteSpace(by) ? null : by.Trim());

    private bool EndShelving(string? by)
    {
        if (!IsShelved) return false;
        _shelving.Cancel();
        (ShelvedUntil, ShelvedBy) = (null, null);
        SetState(_state, new(AlarmEventKind.Unshelved, _clock.GetLocalNow().DateTime, by));
        return true;
    }

    public string StateText => State switch
    {
        AlarmState.New => UiTexts.Get("New"),
        AlarmState.Acknowledged => UiTexts.Get("Acknowledged"),
        AlarmState.Cleared => UiTexts.Get("Cleared, not acknowledged"),
        AlarmState.Shelved => UiTexts.Get("Shelved until ") + TimeText(ShelvedUntil!.Value, "t", "g"),
        _ => UiTexts.Get("Normal"),
    };

    private string TimeText(DateTime time, string today, string otherDay) => time.ToString(time.Date == _clock.GetLocalNow().Date ? today : otherDay, CultureInfo.CurrentCulture);

    /// <summary>When it was raised, how often, and the value now: "10:57:40 PM, 3 times, 27.3 °C".</summary>
    public string Detail => _state == AlarmState.Normal || RaisedAt is not { } raised ? ""
        : TimeText(raised, "T", "G") + (Count > 1 ? UiTexts.Fill($", {Count} times") : "") + (ValueText is { Length: > 0 } value ? ", " + value : "");

    /// <summary>Everything in words, for screen readers.</summary>
    public string Description => $"{Name}, {(Severity == AlarmSeverity.Alarm ? UiTexts.Get("alarm") : UiTexts.Get("warning"))}, {StateText}" + (Detail.Length > 0 ? ", " + Detail : "");

    public override string ToString() => Description;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Raised for each step, for logs. <see cref="PropertyChanged"/> only says that something changed.</summary>
    public event EventHandler<AlarmEventArgs>? Occurred;

    private void SetState(AlarmState state, AlarmEventArgs step)
    {
        _state = state;
        Occurred?.Invoke(this, step);
        PropertyChanged?.Invoke(this, new(null)); // everything depends on the state
    }

    /// <summary>Does something later, on the thread that asked for it.</summary>
    private sealed class Alert(TimeProvider clock)
    {
        private ITimer? _timer;
        private int _number;

        public void After(TimeSpan delay, Action action)
        {
            Cancel();
            var (number, context) = (_number, SynchronizationContext.Current);
            _timer = clock.CreateTimer(_ => { if (context is null) Run(); else context.Post(_ => Run(), null); }, null, delay, Timeout.InfiniteTimeSpan);

            void Run()
            {
                // It may have been on its way already when it was canceled.
                if (number == _number) action();
            }
        }

        public void Cancel()
        {
            _number++;
            _timer?.Dispose();
            _timer = null;
        }
    }
}
