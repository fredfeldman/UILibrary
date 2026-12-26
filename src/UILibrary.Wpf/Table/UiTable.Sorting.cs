using System.Collections;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace UILibrary.Wpf.Table;

// The order of the rows. Numbers in a text count as numbers, so W2 comes before W10.
public partial class UiTable
{
    /// <summary>Compares rows by several properties. The groups go first, so that a group keeps its rows together and its place.</summary>
    private sealed class RowOrder(IReadOnlyList<TableLayout.Sort> sorts, List<(Func<object, object?> Read, bool IsDescending)> keys) : IComparer
    {
        public IReadOnlyList<TableLayout.Sort> Sorts { get; } = sorts;

        public int Compare(object? a, object? b)
        {
            foreach (var (read, isDescending) in keys)
                if (CompareValues(a is null ? null : read(a), b is null ? null : read(b)) is not 0 and var order) return isDescending ? -order : order;
            return 0;
        }
    }

    private protected static int CompareValues(object? a, object? b)
    {
        if (a is null || b is null) return (a is null ? 0 : 1) - (b is null ? 0 : 1);
        if (a is not string && a is IComparable comparable && a.GetType() == b.GetType()) return comparable.CompareTo(b);
        var (x, y) = (a.ToString(), b.ToString());
        var order = string.Compare(x, y, CultureInfo.CurrentCulture, CompareOptions.NumericOrdering);
        // W1 and W01 are the same number, and still need an order.
        return order != 0 ? order : string.Compare(x, y, StringComparison.CurrentCulture);
    }

    // Only a view of a list takes an order of its own. That of a DataTable sorts by itself.
    private ListCollectionView? SortableView => ItemsSource is null ? null : CollectionViewSource.GetDefaultView(ItemsSource) as ListCollectionView;

    private protected virtual IReadOnlyList<TableLayout.Sort> CurrentSorts => SortableView?.CustomSort is RowOrder order ? order.Sorts
        : [.. Items.SortDescriptions.Select(s => new TableLayout.Sort(s.PropertyName, s.Direction == ListSortDirection.Descending))];

    private protected virtual void SetSorts(IReadOnlyList<TableLayout.Sort> sorts)
    {
        sorts = [.. sorts.Where(s => !string.IsNullOrEmpty(s.Path))];
        if (SortableView is { } view && sorts.Count > 0)
        {
            var groups = GroupPaths.Select(path => sorts.FirstOrDefault(s => s.Path == path) ?? new TableLayout.Sort(path, false)).ToList();
            view.CustomSort = new RowOrder(sorts, [.. groups.Concat(sorts.Where(s => !groups.Contains(s))).Select(s => (SortKeyOf(s.Path), s.IsDescending))]);
            return;
        }
        using (Items.DeferRefresh())
        {
            if (SortableView is { CustomSort: RowOrder } sorted) sorted.CustomSort = null;
            Items.SortDescriptions.Clear();
            foreach (var sort in sorts) Items.SortDescriptions.Add(new SortDescription(sort.Path, DirectionOf(sort)));
        }
    }

    /// <summary>What rows are sorted by. For a choice that is the text on show, not the key behind it. An enum keeps the order of its values.</summary>
    private protected Func<object, object?> SortKeyOf(string path)
    {
        var value = CellReader.At(path, Culture);
        // An app that gives a column another path to sort by means the value of that.
        if (Columns.FirstOrDefault(c => c is ITextColumn { HasOwnText: true } or DataGridComboBoxColumn && c.SortMemberPath == path && CellEditor.BindingOf(c)?.Path?.Path == path) is { } column
            && Reports.TableData.ReaderOf(column, Culture) is { } text)
            return row => value.Value(row) is { } key ? key is Enum ? key : text(row) : null;
        return value.Value;
    }

    protected override void OnSorting(DataGridSortingEventArgs eventArgs)
    {
        // After the handlers of the app, and before WPF, whose order puts W10 before W2.
        void Sort(object? sender, DataGridSortingEventArgs e)
        {
            if (e.Handled || SortableView is null) return;
            e.Handled = true;
            SortByHeader(e.Column, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
        }
        Sorting += Sort;
        try { base.OnSorting(eventArgs); }
        finally { Sorting -= Sort; }
    }

    /// <summary>A click on a header. With Shift, the column comes after those that the rows are sorted by already.</summary>
    internal void SortByHeader(DataGridColumn column, bool add)
    {
        if (!Items.CanSort || string.IsNullOrEmpty(column.SortMemberPath)) return;
        if (!CommitEdit(DataGridEditingUnit.Row, true)) CancelEdit(DataGridEditingUnit.Row);
        var sort = new TableLayout.Sort(column.SortMemberPath, column.SortDirection == ListSortDirection.Ascending);
        var sorts = add ? CurrentSorts.ToList() : [];
        if (sorts.FindIndex(s => s.Path == sort.Path) is >= 0 and var place) sorts[place] = sort;
        else sorts.Add(sort);
        ShowSorts(sorts);
    }
}
