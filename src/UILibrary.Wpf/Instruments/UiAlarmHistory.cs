using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Instruments;

/// <summary>Table of alarm records: when each was raised, acknowledged and cleared. Search, filters and sorting work as in any <see cref="UiTable"/>.</summary>
public class UiAlarmHistory : UiTable
{
    public static readonly DependencyProperty RecordsProperty = DependencyProperty.Register(nameof(Records), typeof(IEnumerable<AlarmRecord>), typeof(UiAlarmHistory),
        new PropertyMetadata(null, (d, e) => ((UiAlarmHistory)d).OnRecordsReplaced(e.OldValue as INotifyCollectionChanged)));

    // A copy, kept up to date through a weak event: the log outlives its tables, and a view on it would hold on to them.
    private readonly ObservableCollection<AlarmRecord> _rows = [];

    public UiAlarmHistory()
    {
        (Title, EmptyText) = ("Alarm history", "No alarms recorded");
        (AutoGenerateColumns, IsReadOnly, CanUserAddRows, CanUserDeleteRows) = (false, true, false, false);

        Columns.Add(new DataGridTextColumn { Header = "Alarm", Binding = Read(nameof(AlarmRecord.Name)), Width = new(1, DataGridLengthUnitType.Star), MinWidth = 175 });
        Columns.Add(new UiStatusColumn { Header = "Severity", Binding = Read(nameof(AlarmRecord.Severity)), Width = 100, Rules = { new() { Value = "Alarm", Tone = Tone.Danger }, new() { Value = "Warning", Tone = Tone.Warning } } });
        Columns.Add(new UiStatusColumn { Header = "State", Binding = Read(nameof(AlarmRecord.StateText)), Width = 225, Rules = { new() { Value = "New", Tone = Tone.Danger }, new() { Value = "Cleared, not acknowledged", Tone = Tone.Warning }, new() { Value = "Acknowledged", Tone = Tone.Accent } } });
        Columns.Add(Time("Raised", nameof(AlarmRecord.RaisedAt)));
        Columns.Add(Time("Acknowledged", nameof(AlarmRecord.AcknowledgedAt)));
        Columns.Add(new DataGridTextColumn { Header = "By", Binding = Read(nameof(AlarmRecord.AcknowledgedBy)), Width = 95 });
        Columns.Add(Time("Cleared", nameof(AlarmRecord.ClearedAt)));
        var duration = new UiNumberColumn { Header = "Duration", Binding = Read(nameof(AlarmRecord.DurationText)), Width = 95, SortMemberPath = nameof(AlarmRecord.Duration) };
        UiColumn.SetAllowFilter(duration, false);
        Columns.Add(duration);

        // Rows change after they were added, so a filter such as "New" has to be checked again.
        var view = new ListCollectionView(_rows) { IsLiveFiltering = true, IsLiveSorting = true, IsLiveGrouping = true };
        foreach (var name in new[] { nameof(AlarmRecord.StateText), nameof(AlarmRecord.AcknowledgedAt), nameof(AlarmRecord.AcknowledgedBy), nameof(AlarmRecord.ClearedAt) })
            view.LiveFilteringProperties.Add(name);
        ItemsSource = view;

        static Binding Read(string path, string? format = null) => new(path) { Mode = BindingMode.OneWay, StringFormat = format };
        static DataGridTextColumn Time(string header, string path)
        {
            var column = new DataGridTextColumn { Header = header, Binding = Read(path, "G"), Width = 162 };
            UiColumn.SetAllowFilter(column, false); // every time is different
            return column;
        }
    }

    /// <summary>An <see cref="AlarmLog"/>'s records, or stored ones.</summary>
    public IEnumerable<AlarmRecord>? Records { get => (IEnumerable<AlarmRecord>?)GetValue(RecordsProperty); set => SetValue(RecordsProperty, value); }

    private void OnRecordsReplaced(INotifyCollectionChanged? old)
    {
        if (old is not null) CollectionChangedEventManager.RemoveHandler(old, OnRecordsChanged);
        if (Records is INotifyCollectionChanged now) CollectionChangedEventManager.AddHandler(now, OnRecordsChanged);
        Reload();
    }

    private void OnRecordsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e is { Action: NotifyCollectionChangedAction.Add, NewItems: { } added } && e.NewStartingIndex >= 0)
            for (var i = 0; i < added.Count; i++) _rows.Insert(e.NewStartingIndex + i, (AlarmRecord)added[i]!);
        else if (e is { Action: NotifyCollectionChangedAction.Remove, OldItems: { } removed } && e.OldStartingIndex >= 0)
            for (var i = 0; i < removed.Count; i++) _rows.RemoveAt(e.OldStartingIndex);
        else Reload();
    }

    private void Reload()
    {
        _rows.Clear();
        foreach (var record in Records ?? []) _rows.Add(record);
    }
}
