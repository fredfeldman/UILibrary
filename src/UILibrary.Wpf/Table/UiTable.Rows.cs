using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace UILibrary.Wpf.Table;

// Rows that are inserted, duplicated and deleted, each as one step of undo.
public partial class UiTable
{
    /// <summary>Puts empty rows above the selected ones, as many as are selected. Ctrl and plus.</summary>
    public static readonly RoutedCommand InsertRowsCommand = new(nameof(InsertRowsCommand), typeof(UiTable),
        [new KeyGesture(Key.Add, ModifierKeys.Control), new KeyGesture(Key.OemPlus, ModifierKeys.Control), new KeyGesture(Key.OemPlus, ModifierKeys.Control | ModifierKeys.Shift)]);
    /// <summary>Puts copies of the selected rows below them. Ctrl+J.</summary>
    public static readonly RoutedCommand DuplicateRowsCommand = new(nameof(DuplicateRowsCommand), typeof(UiTable), [new KeyGesture(Key.J, ModifierKeys.Control)]);
    /// <summary>Deletes the rows that are selected or have a selected cell. Ctrl and minus.</summary>
    public static readonly RoutedCommand DeleteRowsCommand = new(nameof(DeleteRowsCommand), typeof(UiTable),
        [new KeyGesture(Key.Subtract, ModifierKeys.Control), new KeyGesture(Key.OemMinus, ModifierKeys.Control)]);

    public static readonly DependencyProperty AllowInsertRowsProperty = DependencyProperty.Register(
        nameof(AllowInsertRows), typeof(bool), typeof(UiTable), new PropertyMetadata(false));

    /// <summary>Lets the user insert and duplicate rows without the empty row at the end that CanUserAddRows shows. With CanUserAddRows they can do it anyway.</summary>
    public bool AllowInsertRows { get => (bool)GetValue(AllowInsertRowsProperty); set => SetValue(AllowInsertRowsProperty, value); }

    /// <summary>
    /// Makes the copy of a row for <see cref="DuplicateRows"/>. Without it, a new row gets the values of the columns that are not read-only, and nothing that no column shows.
    /// </summary>
    public Func<object, object>? CopyRow { get; set; }

    /// <summary>Whether <see cref="InsertRows"/> and <see cref="DuplicateRows"/> can add rows now. A tree list cannot, because only the app knows where its rows belong.</summary>
    public bool CanInsertRows => !IsReadOnly && (AllowInsertRows || CanUserAddRows) && TakesRows;

    private bool TakesRows => SourceList is null ? Rows.CanAddNew : HasMovableRows;

    /// <summary>Whether <see cref="DeleteRows"/> can delete rows now.</summary>
    public bool CanDeleteRows => !IsReadOnly && CanUserDeleteRows && (SourceList is null ? Rows.CanRemove : HasMovableRows);

    /// <summary>
    /// Inserts empty rows next to the selected ones, or at the end when nothing is selected. A source that does not tell of changes, such as a DataTable, gets them at the end.
    /// </summary>
    /// <param name="count">How many.</param>
    /// <param name="below">Below the last of the selected rows instead of above the first.</param>
    public TableEditResult InsertRows(int count = 1, bool below = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        var edit = new Edit(TableEditKind.InsertRows);
        if (!EndEdits() || !CanInsertRows) return Finish(edit);
        var selected = SelectedRows();
        var column = CurrentCell.Column;
        var next = selected.Count == 0 ? null : below ? selected[^1] : selected[0];
        AddRows(edit, Enumerable.Repeat((Func<object>?)null, count), next, below, row =>
        {
            if (next is not null) JoinGroup(row, next);
        });
        return FinishRows(edit, column);
    }

    /// <summary>Puts copies of the selected rows below the last of them.</summary>
    public TableEditResult DuplicateRows()
    {
        var edit = new Edit(TableEditKind.DuplicateRows);
        if (!EndEdits() || !CanInsertRows || SelectedRows() is not { Count: > 0 } selected) return Finish(edit);
        var column = CurrentCell.Column;
        if (CopyRow is { } copy) AddRows(edit, selected.Select(row => (Func<object>?)(() => copy(row))), selected[^1], true, _ => { });
        else
        {
            var editors = Columns.Select(EditorOf).OfType<CellEditor>().ToList();
            var from = new Queue<object>(selected);
            AddRows(edit, selected.Select(_ => (Func<object>?)null), selected[^1], true, row =>
            {
                var original = from.Dequeue();
                JoinGroup(row, original);
                foreach (var cell in editors)
                    if (cell.CanWrite(row)) TrySet(cell, row, cell.Get(original));
            });
        }
        return FinishRows(edit, column);
    }

    /// <summary>Deletes the rows that are selected or have a selected cell.</summary>
    public TableEditResult DeleteRows()
    {
        var result = new TableEditResult(TableEditKind.DeleteRows);
        if (!EndEdits() || !CanDeleteRows || SelectedRows() is not { Count: > 0 } selected) return result;
        var shown = ShownRows();
        var place = shown.FindIndex(r => ReferenceEquals(r, selected[0]));
        var column = CurrentCell.Column;
        var before = PlacesOf(selected);
        TakeOut(selected);
        result = TellDeleted(before);
        shown = ShownRows();
        // The next row, so that the user can go on.
        if (shown.Count > 0) SelectForTyping(shown[Math.Min(place, shown.Count - 1)], column);
        ShowNote(result.ToString());
        return result;
    }

    /// <summary>The rows on show that are selected or have a selected cell, in their order.</summary>
    private List<object> SelectedRows()
    {
        var chosen = new HashSet<object>(SelectedItems.Cast<object>(), ReferenceEqualityComparer.Instance);
        if (SelectionUnit != DataGridSelectionUnit.FullRow) chosen.UnionWith(SelectedCells.Where(c => c.IsValid).Select(c => c.Item));
        if (chosen.Count == 0 && CurrentCell.IsValid) chosen.Add(CurrentCell.Item);
        return [.. ShownRows().Where(chosen.Contains)];
    }

    /// <summary>A row that is not in the list yet: from the AddingNewItem event, or else made by its constructor.</summary>
    private object NewRow()
    {
        var args = new AddingNewItemEventArgs();
        OnAddingNewItem(args);
        if (args.NewItem is { } own) return own;
        var type = SourceList!.GetType().GetInterfaces().FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IList<>))?.GetGenericArguments()[0];
        if (type is null or { IsAbstract: true } || type.GetConstructor(Type.EmptyTypes) is null)
            throw new InvalidOperationException($"The table cannot make a new {type?.Name ?? "row"}. Give the type a public constructor without parameters, or set NewItem in the AddingNewItem event.");
        return Activator.CreateInstance(type)!;
    }

    /// <param name="rows">What makes each row. Null for a new one.</param>
    private void AddRows(Edit edit, IEnumerable<Func<object>?> rows, object? beside, bool below, Action<object> fill)
    {
        if (SourceList is not { } list)
        {
            foreach (var make in rows)
            {
                try
                {
                    var row = make is null ? AddRow() : Rows.AddNewItem(make());
                    fill(row);
                    Rows.CommitNew();
                    edit.Added.Add(row);
                }
                catch (Exception e) when (e is not OutOfMemoryException) // such as a rule of a DataTable for the whole row
                {
                    if (Rows.IsAddingNew) Rows.CancelNew();
                    edit.Rejected.Add(new RejectedCell(null, null, "", e.GetBaseException().Message));
                }
            }
            return;
        }
        var place = beside is null ? list.Count : IndexOf(list, beside) + (below ? 1 : 0);
        foreach (var make in rows)
        {
            var row = make is null ? NewRow() : make();
            if (make is null)
            {
                _addingRow = true;
                try { OnInitializingNewItem(new InitializingNewItemEventArgs(row)); }
                finally { _addingRow = false; }
            }
            // Filled first, so that sorting, groups and filters see what the row has.
            fill(row);
            list.Insert(Math.Min(place++, list.Count), row);
            edit.Added.Add(row);
        }
    }

    // Without the value of its group, a new row would open a group of its own.
    private void JoinGroup(object row, object neighbor)
    {
        foreach (var path in GroupPaths)
            if (Columns.FirstOrDefault(c => CellEditor.BindingOf(c)?.Path?.Path == path) is { } column && CellEditor.For(column, Culture, always: true) is { } cell && cell.CanWrite(row))
                TrySet(cell, row, cell.Get(neighbor));
    }

    private static void TrySet(CellEditor cell, object row, object? value)
    {
        try { cell.Set(row, value); }
        catch (Exception e) when (e is not OutOfMemoryException) { } // a setter throws what it likes, and the row keeps what it started with
    }

    private TableEditResult FinishRows(Edit edit, DataGridColumn? column)
    {
        var result = Finish(edit);
        var shown = new HashSet<object>(ShownRows(), ReferenceEqualityComparer.Instance);
        if (result.AddedRows.FirstOrDefault(shown.Contains) is { } first) SelectForTyping(first, column);
        var hidden = result.AddedRows.Count(r => !shown.Contains(r));
        ShowNote(result + (hidden == 0 ? "" : UiTexts.Get(", and the filter hides ") + (hidden == result.AddedRows.Count ? UiTexts.Get("all of them") : UiTexts.Fill($"{hidden:N0} of them"))));
        return result;
    }

    private void SelectForTyping(object row, DataGridColumn? column, bool mayFocus = true)
    {
        column = column is { Visibility: Visibility.Visible } && Columns.Contains(column) ? column : ShownColumns().FirstOrDefault();
        if (column is null) return;
        var hadFocus = mayFocus && IsKeyboardFocusWithin;
        if (SelectionUnit == DataGridSelectionUnit.FullRow) SelectedItem = row;
        else
        {
            UnselectAllCells();
            SelectedCells.Add(new DataGridCellInfo(row, column));
        }
        CurrentCell = new DataGridCellInfo(row, column);
        Reveal(row, column);
        // The cell of a new row is only there after the layout.
        if (hadFocus) Dispatcher.BeginInvoke(DispatcherPriority.Input, () => (column.GetCellContent(row)?.Parent as DataGridCell)?.Focus());
    }

    /// <summary>Scrolls to a cell. In a table with groups WPF alone does not find a row that was never shown, or one in a closed group.</summary>
    internal void Reveal(object row, DataGridColumn column)
    {
        if (_viewer is not { } viewer || Items.Groups is not { } groups || PathTo(groups, row) is not { } path)
        {
            ScrollIntoView(row, column);
            return;
        }
        UpdateLayout();
        double? Top() => _liveRows.FirstOrDefault(r => ReferenceEquals(r.Item, row) && r.IsVisible && r.IsDescendantOf(viewer)) is { } live ? live.TranslatePoint(default, viewer).Y : null;
        // The headings of the columns cover the top.
        var (first, last) = (ColumnHeadersHeight, viewer.ActualHeight - 2 * ColumnHeadersHeight);
        bool IsInView() => Top() is { } y && y >= first && y <= last;
        // A guess, as if all lines had the same height, brings its group into view. A closed group then opens.
        var (line, lines) = (LineOf(groups, row), 0);
        Count(groups, ref lines);
        for (var attempt = 0; attempt < 3 && !IsInView(); attempt++)
        {
            viewer.ScrollToVerticalOffset(Top() is { } y ? viewer.VerticalOffset + y - viewer.ActualHeight / 2 : viewer.ExtentHeight * line / Math.Max(1, lines) - viewer.ViewportHeight / 2);
            UpdateLayout();
            foreach (var item in FindAll<GroupItem>(viewer).ToList())
                if (item.Content is CollectionViewGroup group && path.Contains(group) && item.Template?.FindName("Toggle", item) is ToggleButton { IsChecked: false } toggle) toggle.IsChecked = true;
            UpdateLayout();
        }
        // Only sideways now.
        if (IsInView()) ScrollIntoView(row, column);

        static void Count(IEnumerable<object> items, ref int lines)
        {
            foreach (var item in items)
            {
                lines++;
                if (item is CollectionViewGroup group) Count(group.Items, ref lines);
            }
        }

        static int LineOf(IEnumerable<object> items, object row)
        {
            var lines = 0;
            Find(items);
            return lines;

            bool Find(IEnumerable<object> items)
            {
                foreach (var item in items)
                {
                    if (ReferenceEquals(item, row)) return true;
                    lines++;
                    if (item is CollectionViewGroup group && Find(group.Items)) return true;
                }
                return false;
            }
        }
    }

    private static IEnumerable<T> FindAll<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T found) yield return found;
            foreach (var inner in FindAll<T>(child)) yield return inner;
        }
    }

    /// <summary>The groups around a row or a group, from the outside in. Null when it is in none of them.</summary>
    private static List<CollectionViewGroup>? PathTo(IEnumerable<object>? groups, object target)
    {
        foreach (var group in groups?.OfType<CollectionViewGroup>() ?? [])
        {
            if (group == target || group.IsBottomLevel && group.Items.Any(i => ReferenceEquals(i, target))) return [group];
            if (!group.IsBottomLevel && PathTo(group.Items, target) is { } rest) return [group, .. rest];
        }
        return null;
    }

    private TableEditResult TellDeleted(List<(object Row, int Index)> before)
    {
        var left = new HashSet<object>(Items.SourceCollection.Cast<object>(), ReferenceEqualityComparer.Instance);
        before.RemoveAll(r => left.Contains(r.Row));
        var result = new TableEditResult(TableEditKind.DeleteRows) { RemovedRows = [.. before.Select(r => r.Row)] };
        if (before.Count == 0) return result;
        if (SourceList is not null || Rows.CanAddNewItem) Remember(new EditStep([], before, false));
        else ClearUndo(); // the older steps would come back without this one
        Tell(result);
        return result;
    }

    private void AddRowMenuItems(ContextMenu menu, Action<string, string, bool, Action> add)
    {
        if (!CanInsertRows && !CanDeleteRows) return;
        var count = Math.Max(1, SelectedRows().Count);
        string Rows(string one, string many) => count == 1 ? one : string.Format(Culture, many, count);
        menu.Items.Add(new Separator());
        if (CanInsertRows)
        {
            add(Rows(UiTexts.Get("Insert row above"), UiTexts.Get("Insert {0:N0} rows above")), UiTexts.Get("Ctrl++"), true, () => InsertRows(count));
            add(Rows(UiTexts.Get("Insert row below"), UiTexts.Get("Insert {0:N0} rows below")), "", true, () => InsertRows(count, below: true));
            add(Rows(UiTexts.Get("Duplicate row"), UiTexts.Get("Duplicate {0:N0} rows")), UiTexts.Get("Ctrl+J"), true, () => DuplicateRows());
        }
        if (CanDeleteRows) add(Rows(UiTexts.Get("Delete row"), UiTexts.Get("Delete {0:N0} rows")), UiTexts.Get("Ctrl+-"), true, () => DeleteRows());
    }
}
