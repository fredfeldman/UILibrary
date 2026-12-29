using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;

namespace UILibrary.Wpf.Table;

// Colors by condition.
public partial class UiTable
{
    private sealed record FormatTest(TableFormat Format, Predicate<object> Test, DataGridColumn[]? Cells);

    private readonly HashSet<DataGridRow> _liveRows = [];
    private readonly HashSet<object> _changedItems = new(ReferenceEqualityComparer.Instance);
    private List<FormatTest>? _formatTests;

    /// <summary>Colors for cells and rows that meet a condition. After changing one that is in here, call <see cref="RefreshFormats"/>.</summary>
    public ObservableCollection<TableFormat> Formats { get; } = [];

    /// <summary>The table that a printed copy takes its colors from.</summary>
    internal UiTable? FormatSource { get; set; }

    /// <summary>Looks at the conditions again. Edits, lists that tell of changes and rows with INotifyPropertyChanged do it themselves.</summary>
    public void RefreshFormats()
    {
        _formatTests = null;
        foreach (var row in _liveRows) ShowFormat(row);
    }

    private protected virtual bool HasFormats => Formats.Count > 0;

    /// <summary>What fits a row, or null when nothing does.</summary>
    internal virtual RowFormat? FormatOf(object item)
    {
        if (Formats.Count == 0) return null;
        TableFormat? whole = null;
        Dictionary<DataGridColumn, TableFormat>? cells = null;
        foreach (var (format, test, columns) in _formatTests ??= [.. Formats.Select(Compile).OfType<FormatTest>()])
        {
            if (columns is null ? whole is not null : cells is not null && Array.TrueForAll(columns, cells.ContainsKey)) continue;
            if (!test(item)) continue;
            if (columns is null) whole = format;
            else foreach (var column in columns) (cells ??= []).TryAdd(column, format);
        }
        return whole is null && cells is null ? null : new RowFormat(whole, cells ?? []);
    }

    private FormatTest? Compile(TableFormat format)
    {
        var tests = new List<Predicate<object>>();
        CellReader? Find(string id) => FindColumn(id) is { } column ? CellReader.For(column, Culture) : null;
        if (format.Column is { Length: > 0 } tested)
        {
            // Without the column there is nothing to say about it.
            if (FilterCompiler.Compile(new FilterCondition(tested, format.Operator, format.Value, format.Second), Find, Culture) is not { } test) return null;
            tests.Add(test);
        }
        if (format.Rule is { } rule)
        {
            if (FilterCompiler.Compile(rule, Find, Culture) is not { } test) return null;
            tests.Add(test);
        }
        if (format.Test is { } own) tests.Add(own);
        if (tests.Count == 0) return null;
        var names = format.IsWholeRow ? null : format.Cells ?? format.Column;
        return new FormatTest(format, tests.Count == 1 ? tests[0] : row => tests.TrueForAll(t => t(row)),
            names is null ? null : [.. names.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(FindColumn).OfType<DataGridColumn>()]);
    }

    private void ShowFormat(DataGridRow row) =>
        row.SetValue(RowFormat.AppliedProperty, row.Item == CollectionView.NewItemPlaceholder || row.Item is null ? null : (FormatSource ?? this).FormatOf(row.Item));

    protected override void PrepareContainerForItemOverride(DependencyObject element, object item)
    {
        base.PrepareContainerForItemOverride(element, item);
        if (element is not DataGridRow row) return;
        _liveRows.Add(row);
        // Weak, so that objects that outlive the window do not keep the table.
        if (item is INotifyPropertyChanged source) PropertyChangedEventManager.AddHandler(source, OnItemPropertyChanged, "");
        if (HasFormats || FormatSource is not null || row.GetValue(RowFormat.AppliedProperty) is not null) ShowFormat(row);
        ShowDetailsOf(row);
        ShowName(row);
        if (_namesRows) _rowsToName.Add(row);
    }

    protected override void ClearContainerForItemOverride(DependencyObject element, object item)
    {
        base.ClearContainerForItemOverride(element, item);
        if (element is not DataGridRow row) return;
        _liveRows.Remove(row);
        _rowsToName.Remove(row);
        if (item is INotifyPropertyChanged source) PropertyChangedEventManager.RemoveHandler(source, OnItemPropertyChanged, "");
    }

    // Many changes in a row make one update. They can come from any thread, as with bindings.
    private void OnItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is null || !HasFormats && !_namesRows) return;
        lock (_changedItems)
            if (!_changedItems.Add(sender) || _changedItems.Count > 1) return;
        Dispatcher.BeginInvoke(DispatcherPriority.DataBind, () =>
        {
            object[] items;
            lock (_changedItems)
            {
                items = [.. _changedItems];
                _changedItems.Clear();
            }
            foreach (var item in items)
            {
                if (ItemContainerGenerator.ContainerFromItem(item) is not DataGridRow row) continue;
                if (HasFormats) ShowFormat(row);
                ShowName(row);
                // The text of a template can follow later.
                QueueName(row);
            }
        });
    }
}
