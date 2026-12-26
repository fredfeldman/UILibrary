using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;

namespace UILibrary.Wpf.Instruments;

/// <summary>One condition that a machine needs, such as "High pressure switch". The app sets <see cref="IsMet"/> from its data. Use it on the UI thread.</summary>
public sealed class InterlockItem : INotifyPropertyChanged
{
    private bool? _isMet;
    private bool _isBypassed;

    /// <param name="name">Said as it is when all is well, such as "Oil pressure present".</param>
    /// <param name="detail">Where to look, such as the tag of the switch.</param>
    public InterlockItem(string name, string? detail = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        (Name, Detail) = (name, detail);
    }

    public string Name { get; }
    public string? Detail { get; }

    /// <summary>Null, the default, when nobody knows, such as without a connection.</summary>
    public bool? IsMet { get => _isMet; set { if (_isMet != value) { _isMet = value; Tell(); } } }
    /// <summary>The controller does without this condition now. It is only shown here; the bypass itself is made in the controller.</summary>
    public bool IsBypassed { get => _isBypassed; set { if (_isBypassed != value) { _isBypassed = value; Tell(); } } }
    /// <summary>When this condition stopped the machine, if it was the first one that went away.</summary>
    public DateTime? StoppedAt { get; private set; }

    public bool IsFirst => StoppedAt is not null;
    /// <summary>Whether it needs a look: not met, not known, or the one that stopped the machine.</summary>
    public bool IsOpen => IsFirst || !IsBypassed && IsMet != true;
    public string StateText => IsBypassed ? UiTexts.Get("Bypassed") : IsMet switch { true => UiTexts.Get("Met"), false => UiTexts.Get("Missing"), null => UiTexts.Get("Not known") };
    public string StopText => StoppedAt is { } time ? UiTexts.Fill($"Stopped it at {time.ToString("T", CultureInfo.CurrentCulture)}") : "";
    public string Description => string.Join(", ", new[] { Name, StateText, StopText }.Where(t => t.Length > 0));

    public event PropertyChangedEventHandler? PropertyChanged;

    internal void MarkFirst(DateTime? time)
    {
        if (StoppedAt == time) return;
        StoppedAt = time;
        Tell();
    }

    private void Tell() => PropertyChanged?.Invoke(this, new(null));

    public override string ToString() => Description;
}

/// <summary>
/// The conditions that a machine needs before it starts, and while it runs. It remembers which one went away first, because others often follow when the machine stops.
/// </summary>
public sealed class Interlocks : ObservableCollection<InterlockItem>
{
    private readonly TimeProvider _clock;
    private DateTime? _stoppedAt;
    private bool _wasReady;

    public Interlocks() : this(null) { }
    public Interlocks(TimeProvider? clock) => _clock = clock ?? TimeProvider.System;

    /// <summary>
    /// Conditions that go away within this time of the first one count as first too, because nobody can tell their order. Values that are read in one round come right after each other. 0.1 seconds by default.
    /// </summary>
    public TimeSpan SameTime { get; set => field = value >= TimeSpan.Zero ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "The time is not negative."); } = TimeSpan.FromMilliseconds(100);

    /// <summary>True when every condition is met or bypassed, false when one is missing, null when one is not known, or there are none.</summary>
    public bool? IsReady => this.Any(i => i is { IsBypassed: false, IsMet: false }) ? false : Count == 0 || this.Any(i => i is { IsBypassed: false, IsMet: null }) ? null : true;
    /// <summary>How many conditions are missing. Those that are not known do not count.</summary>
    public int Missing => this.Count(i => i is { IsBypassed: false, IsMet: false });
    /// <summary>What stopped the machine the last time: one condition, or more when they went away together. It stays when they come back, until <see cref="ClearFirst"/> or the next stop.</summary>
    public IReadOnlyList<InterlockItem> First => [.. this.Where(i => i.IsFirst)];
    public bool HasFirst => this.Any(i => i.IsFirst);

    /// <summary>One line for the user, such as "2 conditions missing".</summary>
    public string Summary
    {
        get
        {
            var text = IsReady switch
            {
                true => UiTexts.Get("Ready"),
                false => Missing == 1 ? UiTexts.Get("1 condition missing") : UiTexts.Fill($"{Missing} conditions missing"),
                null => Count == 0 ? "" : UiTexts.Get("Not known"),
            };
            var bypassed = this.Count(i => i.IsBypassed);
            return bypassed == 0 ? text : text + ", " + UiTexts.Fill($"{bypassed} bypassed");
        }
    }

    /// <summary>When all conditions were met and one went away.</summary>
    public event EventHandler? Stopped;

    /// <summary>Says which condition was the first, for a controller that finds it out itself. That is surer than here, because it looks many times a second.</summary>
    public void SetFirst(InterlockItem item, DateTime time)
    {
        if (!Contains(item)) throw new ArgumentException("The condition is not in this list.", nameof(item));
        ClearFirst();
        _stoppedAt = null; // no others by this list
        item.MarkFirst(time);
    }

    /// <summary>Forgets what stopped the machine.</summary>
    public void ClearFirst()
    {
        _stoppedAt = null;
        foreach (var item in this) item.MarkFirst(null);
    }

    protected override void InsertItem(int index, InterlockItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (Contains(item)) throw new ArgumentException("The condition is in this list already.", nameof(item));
        base.InsertItem(index, item);
        item.PropertyChanged += OnItemChanged;
        Look();
    }

    protected override void RemoveItem(int index)
    {
        this[index].PropertyChanged -= OnItemChanged;
        base.RemoveItem(index);
        Look();
    }

    protected override void SetItem(int index, InterlockItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (IndexOf(item) is >= 0 and var other && other != index) throw new ArgumentException("The condition is in this list already.", nameof(item));
        this[index].PropertyChanged -= OnItemChanged;
        base.SetItem(index, item);
        item.PropertyChanged += OnItemChanged;
        Look();
    }

    protected override void ClearItems()
    {
        foreach (var item in this) item.PropertyChanged -= OnItemChanged;
        base.ClearItems();
        Look();
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        var item = (InterlockItem)sender!;
        var isStop = false;
        if (item is { IsBypassed: false, IsMet: false, IsFirst: false })
        {
            var now = _clock.GetLocalNow().DateTime;
            if (_wasReady)
            {
                isStop = true;
                _wasReady = false;
                ClearFirst();
                _stoppedAt = now;
                item.MarkFirst(now);
            }
            else if (_stoppedAt is { } time && now >= time && now - time <= SameTime) item.MarkFirst(time);
        }
        Look();
        if (isStop) Stopped?.Invoke(this, EventArgs.Empty);
    }

    private void Look()
    {
        // A lost connection is no stop, so what was ready before stays so.
        if (IsReady is { } ready) _wasReady = ready;
        foreach (var name in new[] { nameof(IsReady), nameof(Missing), nameof(First), nameof(HasFirst), nameof(Summary) }) OnPropertyChanged(new(name));
    }
}
