using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Instruments;

/// <summary>One line of a <see cref="UiEventSequence"/>.</summary>
public sealed class SequenceRow : INotifyPropertyChanged
{
    internal SequenceRow(SequenceEvent item) => Event = item;

    public SequenceEvent Event { get; }
    /// <summary>From the event that the table counts from. Negative before it.</summary>
    public TimeSpan After { get; private set; }
    /// <summary>From the event before it. Null for the first.</summary>
    public TimeSpan? Gap { get; private set; }
    /// <summary>Whether it surely came after the event before it.</summary>
    public bool IsSure { get; private set; }
    /// <summary>"First trip", or "Perhaps first".</summary>
    public string? Mark { get; private set; }
    public string AfterText { get; private set; } = "";
    /// <summary>With "≈" when the order is not certain.</summary>
    public string GapText => Gap is not { } gap ? "" : (IsSure ? "" : "≈ ") + Words(gap);
    public string TimeText { get; private set; } = "";
    public string? SourceName => Event.Source?.Name;

    public event PropertyChangedEventHandler? PropertyChanged;

    internal void Set(TimeSpan after, TimeSpan? gap, bool isSure, string? mark, bool isZero, bool hasDate)
    {
        var time = Event.Time;
        var words = (hasDate ? time.ToString("d", CultureInfo.CurrentCulture) + " " : "") + time.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);
        var text = isZero ? "0" : (after < TimeSpan.Zero ? "−" : "+") + Words(after.Duration());
        if (After == after && Gap == gap && IsSure == isSure && Mark == mark && AfterText == text && TimeText == words) return;
        (After, Gap, IsSure, Mark, AfterText, TimeText) = (after, gap, isSure, mark, text, words);
        PropertyChanged?.Invoke(this, new(null));
    }

    private static string Words(TimeSpan time) => time < TimeSpan.FromMinutes(1) ? UiTexts.Fill($"{time.TotalSeconds.ToString("0.000", CultureInfo.CurrentCulture)} s")
        : (time.Days > 0 ? $"{time.Days} d " : "") + time.ToString(time.TotalHours >= 1 ? @"h\:mm\:ss\.fff" : @"m\:ss\.fff", CultureInfo.InvariantCulture);
}

/// <summary>
/// The table of what happened, to the millisecond, such as after a trip: how long after the first trip each event came, and how long after the one before it. Search, filters and export work as in any <see cref="UiTable"/>.
/// </summary>
public class UiEventSequence : UiTable
{
    public static readonly DependencyProperty SequenceProperty = DependencyProperty.Register(nameof(Sequence), typeof(EventSequence), typeof(UiEventSequence), new PropertyMetadata(null, (d, e) => ((UiEventSequence)d).OnSequence((EventSequence?)e.OldValue)));
    public static readonly DependencyProperty ZeroProperty = DependencyProperty.Register(nameof(Zero), typeof(SequenceEvent), typeof(UiEventSequence),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiEventSequence)d).Fill()));
    private static readonly DependencyPropertyKey SummaryKey = DependencyProperty.RegisterReadOnly(nameof(Summary), typeof(string), typeof(UiEventSequence), new PropertyMetadata(""));
    public static readonly DependencyProperty SummaryProperty = SummaryKey.DependencyProperty;

    private readonly ObservableCollection<SequenceRow> _rows = [];
    private readonly DataGridColumn _source, _tag;
    private readonly Button _count;
    private bool _isQueued, _hasSource, _hasTag;

    public UiEventSequence()
    {
        (Title, EmptyText) = (UiTexts.Get("Sequence of events"), UiTexts.Get("No events"));
        (AutoGenerateColumns, IsReadOnly, CanUserAddRows, CanUserDeleteRows) = (false, true, false, false);

        Columns.Add(Number(UiTexts.Get("After"), nameof(SequenceRow.AfterText), nameof(SequenceRow.After)));
        Columns.Add(Number(UiTexts.Get("Since the last"), nameof(SequenceRow.GapText), nameof(SequenceRow.Gap)));
        Columns.Add(_tag = Words(UiTexts.Get("Tag"), "Event.Tag", 90));
        var name = Words(UiTexts.Get("Event"), "Event.Name", 160);
        name.Width = new(1, DataGridLengthUnitType.Star);
        Columns.Add(name);
        Columns.Add(Words(UiTexts.Get("State"), "Event.State", 110));
        Columns.Add(new UiStatusColumn { Header = UiTexts.Get("Trip"), Binding = Read(nameof(SequenceRow.Mark)), Width = 150, MinWidth = 100, Rules = { new() { Value = UiTexts.Get("First trip"), Tone = Tone.Danger }, new() { Value = UiTexts.Get("Perhaps first"), Tone = Tone.Warning } } });
        Columns.Add(_source = Words(UiTexts.Get("Source"), nameof(SequenceRow.SourceName), 150));
        var time = Words(UiTexts.Get("Time"), nameof(SequenceRow.TimeText), 125);
        time.SortMemberPath = "Event.Time";
        UiColumn.SetAllowFilter(time, false);
        Columns.Add(time);
        // They come with the first event that has one.
        _source.Visibility = _tag.Visibility = Visibility.Collapsed;
        ItemsSource = _rows;

        _count = new Button { Content = UiTexts.Get("Count from here"), ToolTip = UiTexts.Get("Count the times from the selected event"), IsEnabled = false };
        _count.Click += (_, _) => CountFromSelected();
        var summary = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0), TextTrimming = TextTrimming.CharacterEllipsis };
        summary.SetBinding(TextBlock.TextProperty, new Binding(nameof(Summary)) { Source = this });
        AutomationProperties.SetLiveSetting(summary, AutomationLiveSetting.Polite);
        ToolbarContent = new StackPanel { Orientation = Orientation.Horizontal, Children = { _count, summary } };

        static Binding Read(string path) => new(path) { Mode = BindingMode.OneWay };
        static DataGridTextColumn Words(string header, string path, double width) => new() { Header = header, Binding = Read(path), Width = width, MinWidth = Math.Min(width, 80) };
        static UiNumberColumn Number(string header, string path, string sort)
        {
            var column = new UiNumberColumn { Header = header, Binding = Read(path), Width = 125, MinWidth = 90, SortMemberPath = sort };
            UiColumn.SetAllowFilter(column, false);
            return column;
        }
    }

    public EventSequence? Sequence { get => (EventSequence?)GetValue(SequenceProperty); set => SetValue(SequenceProperty, value); }
    /// <summary>The event that the times count from. Null, the default, for the first trip, or the first event when there is no trip.</summary>
    public SequenceEvent? Zero { get => (SequenceEvent?)GetValue(ZeroProperty); set => SetValue(ZeroProperty, value); }
    /// <summary>Which trip came first, in a sentence.</summary>
    public string Summary => (string)GetValue(SummaryProperty);
    /// <summary>The event of the selected row.</summary>
    public SequenceEvent? ChosenEvent => (SelectedItem as SequenceRow)?.Event;

    /// <summary>Counts the times from the selected event. When they already do, from the first trip again.</summary>
    public void CountFromSelected()
    {
        if (ChosenEvent is { } chosen) SetCurrentValue(ZeroProperty, ReferenceEquals(Zero, chosen) ? null : chosen);
    }

    protected override void OnSelectionChanged(SelectionChangedEventArgs e)
    {
        base.OnSelectionChanged(e);
        if (_count is not null) _count.IsEnabled = ChosenEvent is not null;
    }

    private void OnSequence(EventSequence? old)
    {
        // Weak, because a sequence can live as long as the app.
        if (old is not null) WeakEventManager<EventSequence, EventArgs>.RemoveHandler(old, nameof(EventSequence.Changed), OnChanged);
        if (Sequence is not null) WeakEventManager<EventSequence, EventArgs>.AddHandler(Sequence, nameof(EventSequence.Changed), OnChanged);
        Fill();
    }

    // Once for all the events that come together.
    private void OnChanged(object? sender, EventArgs e)
    {
        if (_isQueued) return;
        _isQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.DataBind, () => { _isQueued = false; Fill(); });
    }

    private void Fill()
    {
        var events = Sequence?.Events ?? [];
        var same = 0;
        while (same < Math.Min(events.Count, _rows.Count) && ReferenceEquals(_rows[same].Event, events[same])) same++;
        if (same < _rows.Count)
        {
            // Something came in between or went away. The rows are kept, and with them the selection.
            var known = new Dictionary<SequenceEvent, SequenceRow>();
            foreach (var row in _rows) known.TryAdd(row.Event, row);
            var selected = SelectedItem as SequenceRow;
            _rows.Clear();
            foreach (var item in events) _rows.Add(known.Remove(item, out var row) ? row : new(item));
            if (selected is not null && _rows.Contains(selected)) SelectedItem = selected;
        }
        else for (var i = same; i < events.Count; i++) _rows.Add(new(events[i]));

        var trips = Sequence?.PossibleFirstTrips ?? [];
        // One that is no longer there counts for nothing.
        var zero = Zero is { } chosen && events.Contains(chosen) ? chosen : trips.Count > 0 ? trips[0] : events.Count > 0 ? events[0] : null;
        var hasDate = events.Count > 0 && events[0].Time.Date != events[^1].Time.Date;
        for (var i = 0; i < events.Count; i++)
        {
            var (item, last) = (events[i], i > 0 ? events[i - 1] : null);
            _rows[i].Set(item.Time - zero!.Time, last is null ? null : item.Time - last.Time, last?.IsSurelyBefore(item) ?? true,
                !trips.Contains(item) ? null : trips.Count == 1 ? UiTexts.Get("First trip") : UiTexts.Get("Perhaps first"), ReferenceEquals(item, zero), hasDate);
        }
        // Once, so that the user can hide them again.
        if (!_hasSource && events.Any(e => e.Source is not null)) (_hasSource, _source.Visibility) = (true, Visibility.Visible);
        if (!_hasTag && events.Any(e => !string.IsNullOrEmpty(e.Tag))) (_hasTag, _tag.Visibility) = (true, Visibility.Visible);
        SetValue(SummaryKey, Sequence?.Summary ?? "");
    }
}
