using System.Collections;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;

namespace UILibrary.Wpf.Table;

// Rows that change their place.
public partial class UiTable
{
    private const double ScrollEdge = 24, ScrollStep = 10;

    private DropLine? _dropLine;

    /// <summary>
    /// Whether rows can go to another place now: the table is not read-only, has no sorting and no groups, and its source is a list that tells of changes, such as an ObservableCollection.
    /// </summary>
    public bool CanMoveRows => !IsReadOnly && HasMovableRows && WhyNoMove is null;

    // A tree has its rows in several lists, which only the app knows.
    private protected virtual bool HasMovableRows => SourceList is not null;

    private string? WhyNoMove => CurrentSorts.Count > 0 ? UiTexts.Get("Clear the sorting to move rows") : Items.GroupDescriptions.Count > 0 ? UiTexts.Get("Clear the groups to move rows") : null;

    /// <summary>Moves rows in the source, as one step of undo.</summary>
    /// <param name="rows">In the order that they get.</param>
    /// <param name="before">The row that comes after them, or null for the end.</param>
    public TableEditResult MoveRows(IEnumerable<object> rows, object? before)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var result = new TableEditResult(TableEditKind.MoveRows);
        if (!EndEdits() || !CanMoveRows || SourceList is not { } list) return result;
        var moving = new HashSet<object>(ReferenceEqualityComparer.Instance);
        List<object> moved = [.. rows.Where(r => IndexOf(list, r) >= 0 && moving.Add(r))];
        // The row to go before can be one of those that move.
        var place = before is null ? list.Count : IndexOf(list, before);
        if (place < 0) return result;
        while (place < list.Count && moving.Contains(list[place]!)) place++;
        var next = place < list.Count ? list[place] : null;
        var order = list.Cast<object>().Where(r => !moving.Contains(r)).ToList();
        order.InsertRange(next is null ? order.Count : order.FindIndex(r => ReferenceEquals(r, next)), moved);
        List<(object Row, int Index)> from = PlacesOf(moved), to = [.. moved.Select(r => (r, order.FindIndex(o => ReferenceEquals(o, r))))];
        if (from.SequenceEqual(to)) return result;

        PlaceRows(list, to);
        result.MovedRows = moved;
        Remember(new EditStep([], [], false) { MovedFrom = from, MovedTo = to });
        SelectRows(moved);
        Tell(result);
        ShowNote(result.ToString());
        return result;
    }

    private static int IndexOf(IList list, object row)
    {
        // By reference, because records with the same values are equal.
        for (var i = 0; i < list.Count; i++)
            if (ReferenceEquals(list[i], row)) return i;
        return -1;
    }

    private static void PlaceRows(IList list, List<(object Row, int Index)> places)
    {
        // The row stays in the list all the time where the list can do that, so that nobody takes it for deleted.
        var move = list.GetType().GetMethod("Move", BindingFlags.Public | BindingFlags.Instance, [typeof(int), typeof(int)]);
        void Move(object row, int target)
        {
            var now = IndexOf(list, row);
            target = Math.Clamp(target, 0, list.Count - 1);
            if (now < 0 || now == target) return;
            if (move is not null) move.Invoke(list, [now, target]);
            else
            {
                list.RemoveAt(now);
                list.Insert(target, row);
            }
        }
        var ordered = places.OrderBy(p => p.Index).ToList();
        // From the end one after the other, a row does not push away those that are already right.
        if (ordered.Count > 1)
            foreach (var (row, _) in ordered) Move(row, list.Count - 1);
        foreach (var (row, index) in ordered) Move(row, index);
    }

    private void SelectRows(IReadOnlyList<object> rows)
    {
        if (SelectionUnit == DataGridSelectionUnit.Cell) return;
        if (SelectionMode == DataGridSelectionMode.Single)
        {
            SelectedItem = rows.FirstOrDefault();
            return;
        }
        if (SelectedItems.Count == rows.Count && rows.All(SelectedItems.Contains)) return;
        UnselectAll();
        if (rows.Count <= MaxSelected)
            foreach (var row in rows) SelectedItems.Add(row);
    }

    // ---- By the mouse ----

    /// <summary>The selected rows in their order when the row is one of them, or else it alone.</summary>
    internal IReadOnlyList<object> RowsToDrag(object row)
    {
        if (!SelectedItems.Contains(row)) return [row];
        var selected = new HashSet<object>(SelectedItems.Cast<object>(), ReferenceEqualityComparer.Instance);
        return [.. ShownRows().Where(selected.Contains)];
    }

    internal void DragRows(UiDragColumn column, object row, DependencyObject source)
    {
        if (!EndEdits()) return;
        var rows = RowsToDrag(row);
        if (rows.Count == 1) SelectRows(rows);
        var start = column.Start(this, rows);
        if (start.Cancel) return;
        if (column.CanReorder && !IsReadOnly && HasMovableRows && WhyNoMove is { } reason) ShowNote(reason);
        try { DragDrop.DoDragDrop(source, start.Data, DragDropEffects.Move | DragDropEffects.Copy); }
        finally { HideDropLine(); }
    }

    internal void SelectByGrip(object row, bool toggle)
    {
        if (SelectionUnit == DataGridSelectionUnit.Cell) return;
        if (!toggle || SelectionMode == DataGridSelectionMode.Single) SelectRows([row]);
        else if (SelectedItems.Contains(row)) SelectedItems.Remove(row);
        else SelectedItems.Add(row);
    }

    private IReadOnlyList<object>? OwnRows(DragEventArgs e) =>
        CanMoveRows && Columns.OfType<UiDragColumn>().Any(c => c.CanReorder) && e.Data.GetData(typeof(DraggedRows)) is DraggedRows dragged && dragged.Table == this ? dragged.Rows : null;

    protected override void OnDragOver(DragEventArgs e)
    {
        base.OnDragOver(e);
        if (e.Handled || !e.Data.GetDataPresent(typeof(DraggedRows))) return; // of the app
        e.Handled = true;
        e.Effects = DragDropEffects.None;
        if (OwnRows(e) is null) return;
        e.Effects = DragDropEffects.Move;
        if (_viewer is not null)
        {
            var y = e.GetPosition(_viewer).Y;
            if (y > _viewer.ActualHeight - ScrollEdge) _viewer.ScrollToVerticalOffset(_viewer.VerticalOffset + ScrollStep);
            else if (y < ScrollEdge + ColumnHeadersHeight) _viewer.ScrollToVerticalOffset(_viewer.VerticalOffset - ScrollStep);
        }
        ShowDropLine(e.GetPosition(this));
    }

    protected override void OnDragLeave(DragEventArgs e)
    {
        base.OnDragLeave(e);
        HideDropLine();
    }

    protected override void OnDrop(DragEventArgs e)
    {
        base.OnDrop(e);
        HideDropLine();
        if (e.Handled || OwnRows(e) is not { } rows) return;
        e.Handled = true;
        DropRows(rows, e.GetPosition(this));
    }

    private double ColumnHeadersHeight => (HeadersVisibility & DataGridHeadersVisibility.Column) != 0 && !double.IsNaN(ColumnHeaderHeight) ? ColumnHeaderHeight : 32;

    internal void DropRows(IReadOnlyList<object> rows, Point position)
    {
        if (PlaceAt(position) is not var (row, below)) return;
        object? before = row.Item;
        if (below && SourceList is { } list)
        {
            // Next to what the user sees, even when a filter hides the row that follows in the source.
            var next = IndexOf(list, row.Item) + 1;
            before = next < list.Count ? list[next] : null;
        }
        MoveRows(rows, before);
    }

    /// <summary>The row beside which something dropped here goes. Below the last row it is that one.</summary>
    private (DataGridRow Row, bool Below)? PlaceAt(Point position)
    {
        DataGridRow? nearest = null;
        double best = double.MaxValue, top = 0;
        foreach (var row in _liveRows)
        {
            if (!row.IsVisible || !row.IsDescendantOf(this) || row.Item == System.Windows.Data.CollectionView.NewItemPlaceholder) continue;
            var y = row.TranslatePoint(default, this).Y;
            var distance = position.Y < y ? y - position.Y : Math.Max(0, position.Y - y - row.ActualHeight);
            if (distance < best) (nearest, best, top) = (row, distance, y);
        }
        return nearest is null ? null : (nearest, position.Y > top + nearest.ActualHeight / 2);
    }

    internal void ShowDropLine(Point position)
    {
        if (PlaceAt(position) is not var (row, below))
        {
            HideDropLine();
            return;
        }
        if (_dropLine is not null && _dropLine.Row == row && _dropLine.IsBelow == below) return;
        HideDropLine();
        if (AdornerLayer.GetAdornerLayer(row) is not { } layer) return;
        layer.Add(_dropLine = new DropLine(row, below, _viewer?.ViewportWidth ?? row.ActualWidth));
    }

    internal bool HasDropLine => _dropLine is not null;

    private void HideDropLine()
    {
        if (_dropLine is null) return;
        (System.Windows.Media.VisualTreeHelper.GetParent(_dropLine) as AdornerLayer)?.Remove(_dropLine);
        _dropLine = null;
    }

    // ---- By the keyboard ----

    /// <summary>Alt with up or down in a cell of the drag column.</summary>
    private bool MoveByKey(KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is not (Key.Up or Key.Down) || Keyboard.Modifiers != ModifierKeys.Alt || e.OriginalSource is not DataGridCell { Column: UiDragColumn { CanReorder: true } column } cell) return false;
        MoveBy(RowsToDrag(cell.DataContext), key == Key.Down);
        // The container can be another one now.
        var item = cell.DataContext;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () =>
        {
            CurrentCell = new DataGridCellInfo(item, column);
            ScrollIntoView(item);
            (column.GetCellContent(item)?.Parent as DataGridCell)?.Focus();
        });
        return true;
    }

    /// <summary>One place up or down among the rows on show.</summary>
    internal void MoveBy(IReadOnlyList<object> rows, bool down)
    {
        if (!CanMoveRows)
        {
            if (WhyNoMove is { } reason) ShowNote(reason);
            return;
        }
        var shown = ShownRows();
        var edge = shown.FindIndex(r => ReferenceEquals(r, down ? rows[^1] : rows[0])) + (down ? 1 : -1);
        if (edge < 0 || edge >= shown.Count) return;
        if (!down) MoveRows(rows, shown[edge]);
        else if (SourceList is { } list) MoveRows(rows, IndexOf(list, shown[edge]) + 1 is var next && next < list.Count ? list[next] : null);
    }
}
