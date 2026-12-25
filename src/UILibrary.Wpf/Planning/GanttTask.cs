using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Planning;

/// <summary>
/// A line of a <see cref="UiGantt"/>, in whole days. With tasks of its own it is a group, and its dates and progress come from them.
/// </summary>
public sealed class GanttTask : INotifyPropertyChanged
{
    private readonly HashSet<GanttTask> _watched = [];
    private string _name;
    private string? _note;
    private DateTime _start;
    private int _days;
    private double _progress;
    private bool _isMilestone;
    private Tone _tone = Tone.Accent;

    /// <param name="days">How many days it takes, with the first and the last one.</param>
    public GanttTask(string name, DateTime start, int days = 1)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(days, 1);
        (_name, _start, _days) = (name, start.Date, days);
        Items.CollectionChanged += OnItemsChanged;
        After.CollectionChanged += (_, _) => Notify(nameof(After));
    }

    /// <summary>A group.</summary>
    public GanttTask(string name, IEnumerable<GanttTask> items) : this(name, DateTime.Today)
    {
        ArgumentNullException.ThrowIfNull(items);
        foreach (var item in items) Items.Add(item);
    }

    /// <summary>A point in time, such as a delivery.</summary>
    public static GanttTask Milestone(string name, DateTime day) => new(name, day) { IsMilestone = true };

    public string Name { get => _name; set => Set(ref _name, value); }
    /// <summary>A few words next to the bar, such as who does it.</summary>
    public string? Note { get => _note; set => Set(ref _note, value); }
    public Tone Tone { get => _tone; set => Set(ref _tone, value); }
    /// <summary>Whatever the app wants to find here again.</summary>
    public object? Tag { get; set; }

    /// <summary>The tasks of a group. A task has one place in the plan.</summary>
    public ObservableCollection<GanttTask> Items { get; } = [];
    /// <summary>The tasks that have to be done before this one starts. The chart draws an arrow from each, in red where the dates do not fit.</summary>
    public ObservableCollection<GanttTask> After { get; } = [];
    public bool IsGroup => Items.Count > 0;

    /// <summary>The first day. A task keeps its length when it changes, and a group moves all its tasks.</summary>
    public DateTime Start
    {
        get => IsGroup ? Items.Min(i => i.Start) : _start;
        set
        {
            var by = (value.Date - Start).Days;
            if (by == 0) return;
            if (!IsGroup)
            {
                _start = value.Date;
                NotifyDates();
                return;
            }
            foreach (var item in Items) item.Start = item.Start.AddDays(by);
        }
    }

    /// <summary>The last day, which counts.</summary>
    public DateTime End
    {
        get => IsGroup ? Items.Max(i => i.End) : _isMilestone ? _start : _start.AddDays(_days - 1);
        set
        {
            if (value.Date == End) return;
            if (value.Date < Start) throw new ArgumentException("The end is before the start.", nameof(value));
            Days = (value.Date - Start).Days + 1;
        }
    }

    /// <summary>How many days it takes, with the first and the last one.</summary>
    public int Days
    {
        get => (End - Start).Days + 1;
        set
        {
            if (value == Days) return;
            if (IsGroup) throw new InvalidOperationException("The length of a group comes from its tasks.");
            if (_isMilestone) throw new InvalidOperationException("A milestone has no length.");
            if (value < 1) throw new ArgumentException("A task takes one day or more.", nameof(value));
            _days = value;
            NotifyDates();
        }
    }

    /// <summary>What is done, from 0 to 1. In a group long tasks count more.</summary>
    public double Progress
    {
        get
        {
            if (!IsGroup) return _progress;
            var tasks = Leaves().Where(t => !t.IsMilestone).ToList();
            if (tasks.Count == 0) tasks = [.. Leaves()];
            return tasks.Sum(t => t._progress * t.Days) / tasks.Sum(t => t.Days);
        }
        set
        {
            if (value.Equals(Progress)) return;
            if (IsGroup) throw new InvalidOperationException("The progress of a group comes from its tasks.");
            if (!(value is >= 0 and <= 1)) throw new ArgumentException("Progress goes from 0 to 1, which is 0 % to 100 %.", nameof(value));
            Set(ref _progress, value);
        }
    }

    /// <summary>A diamond on its first day in place of a bar.</summary>
    public bool IsMilestone
    {
        get => _isMilestone;
        set
        {
            if (_isMilestone == value) return;
            _isMilestone = value;
            Notify(nameof(IsMilestone));
            NotifyDates();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    /// <summary>After anything changed, here or in a task below.</summary>
    public event EventHandler? Changed;

    /// <summary>
    /// Whether this starts before <paramref name="first"/> is done. The day after its last day is in time, and with a milestone the same day too.
    /// </summary>
    public bool StartsBeforeEndOf(GanttTask first)
    {
        ArgumentNullException.ThrowIfNull(first);
        return IsMilestone || first.IsMilestone ? Start < first.End : Start <= first.End;
    }

    /// <summary>This task, or the tasks below it that are no groups.</summary>
    internal IEnumerable<GanttTask> Leaves() => IsGroup ? Items.SelectMany(i => i.Leaves()) : [this];

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var gone in _watched.Except(Items).ToArray())
        {
            _watched.Remove(gone);
            gone.Changed -= OnItemChanged;
        }
        foreach (var item in Items)
            if (_watched.Add(item)) item.Changed += OnItemChanged;
        PropertyChanged?.Invoke(this, new(nameof(IsGroup)));
        OnItemChanged(this, e);
    }

    private void OnItemChanged(object? sender, EventArgs e)
    {
        foreach (var name in new[] { nameof(Start), nameof(End), nameof(Days), nameof(Progress) }) PropertyChanged?.Invoke(this, new(name));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void NotifyDates()
    {
        PropertyChanged?.Invoke(this, new(nameof(Start)));
        PropertyChanged?.Invoke(this, new(nameof(End)));
        Notify(nameof(Days));
    }

    private void Set<T>(ref T field, T value, [CallerMemberName] string name = "")
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Notify(name);
    }

    private void Notify(string name)
    {
        PropertyChanged?.Invoke(this, new(name));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public override string ToString() => Name;
}
