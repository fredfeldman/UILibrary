using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace UILibrary.Wpf.Table;

// Editing many cells at once, and undo.
public partial class UiTable
{
    /// <summary>Copies the first of the selected cells in each column into those below it. With one row selected, copies the row above. Ctrl+D.</summary>
    public static readonly RoutedCommand FillDownCommand = new(nameof(FillDownCommand), typeof(UiTable), [new KeyGesture(Key.D, ModifierKeys.Control)]);
    /// <summary>Continues the first of the selected cells in each column, as in W101, W102, W103. Ctrl+Shift+D.</summary>
    public static readonly RoutedCommand FillSeriesCommand = new(nameof(FillSeriesCommand), typeof(UiTable), [new KeyGesture(Key.D, ModifierKeys.Control | ModifierKeys.Shift)]);

    public static readonly DependencyProperty AllowBlockEditProperty = DependencyProperty.Register(
        nameof(AllowBlockEdit), typeof(bool), typeof(UiTable), new PropertyMetadata(false, (d, e) => ((UiTable)d).OnAllowBlockEditChanged((bool)e.NewValue)));

    /// <summary>
    /// Lets the user work as in a spreadsheet: paste, fill, clear and undo. Selects cells instead of rows, unless SelectionUnit says otherwise.
    /// </summary>
    public bool AllowBlockEdit { get => (bool)GetValue(AllowBlockEditProperty); set => SetValue(AllowBlockEditProperty, value); }

    /// <summary>Says whether a cell may be edited, by its row and column, for tables where that differs by row. Null allows all.</summary>
    public Func<object, DataGridColumn, bool>? CanEditCell { get; set; }

    /// <summary>After each edit by the user or by a method such as <see cref="PasteText"/>. Typing raises it only with <see cref="AllowBlockEdit"/>.</summary>
    public event EventHandler<TableEditResult>? CellsEdited;

    private const int MaxUndo = 100, MaxSelected = 2000;

    /// <summary>One step of undo. A row change has the place where the row was.</summary>
    private sealed record EditStep(IReadOnlyList<CellChange> Cells, IReadOnlyList<(object Row, int Index)> Rows, bool RowsWereAdded)
    {
        /// <summary>Rows that only changed their place.</summary>
        public List<(object Row, int Index)>? MovedFrom { get; init; }
        public List<(object Row, int Index)>? MovedTo { get; init; }
    }
    private sealed record CellWrite(CellEditor Cell, object? Value, string Text, string? Error);

    private readonly List<EditStep> _undo = [], _redo = [];
    private readonly List<(object Row, CellEditor Cell, object? Old)> _typed = [];
    private object? _typedRow;   // added by the user, and not finished
    private bool _addingRow;     // added by a paste
    private string? _editNote;

    private IEditableCollectionViewAddNewItem Rows => Items;
    private bool IsEditingRow => Rows.IsAddingNew || Rows.IsEditingItem;

    public bool CanUndo => _undo.Count > 0 || AllowBlockEdit && IsEditingRow;
    public bool CanRedo => _redo.Count > 0;

    private void InitializeEditing()
    {
        void Add(ICommand command, Action run, Func<bool> can) => CommandBindings.Add(new CommandBinding(command, (_, _) => run(), (_, e) =>
        {
            // Not handled otherwise, so that the app's own command further out gets its turn.
            if (AllowBlockEdit && !IsOutsideGrid(e.OriginalSource) && !IsInEditor(e.OriginalSource) && can()) e.CanExecute = true;
        }));
        Add(ApplicationCommands.Paste, () => Paste(), () => !IsReadOnly);
        Add(ApplicationCommands.Cut, Cut, () => !IsReadOnly && ClearsCells);
        Add(FillDownCommand, () => FillDown(), () => !IsReadOnly);
        Add(FillSeriesCommand, () => FillSeries(), () => !IsReadOnly);
        Add(InsertRowsCommand, () => InsertRows(Math.Max(1, SelectedRows().Count)), () => CanInsertRows);
        Add(DuplicateRowsCommand, () => DuplicateRows(), () => CanInsertRows);
        Add(DeleteRowsCommand, () => DeleteRows(), () => CanDeleteRows);
        Add(ApplicationCommands.Undo, () => Undo(), () => CanUndo && !IsReadOnly);
        Add(ApplicationCommands.Redo, () => Redo(), () => CanRedo && !IsReadOnly);
    }

    private void OnAllowBlockEditChanged(bool allow)
    {
        if (allow && SelectionUnit == DataGridSelectionUnit.FullRow) SetCurrentValue(SelectionUnitProperty, DataGridSelectionUnit.CellOrRowHeader);
        else if (!allow && DependencyPropertyHelper.GetValueSource(this, SelectionUnitProperty).IsCurrent) InvalidateProperty(SelectionUnitProperty);
    }

    // The keys of an open editor belong to it.
    private static bool IsInEditor(object source) => FindAncestor<DataGridCell>(source as DependencyObject) is { IsEditing: true };

    // With whole rows selected, Delete means the rows.
    private bool ClearsCells => SelectionUnit != DataGridSelectionUnit.FullRow && SelectedItems.Count == 0 && SelectedCells.Count > 0;

    // ---- For the app ----

    /// <summary>Pastes the text on the clipboard, as Ctrl+V does.</summary>
    public TableEditResult Paste()
    {
        try { return PasteText(Clipboard.GetText()); }
        catch (ExternalException)
        {
            var result = new TableEditResult(TableEditKind.Paste);
            ShowNote(UiTexts.Get("Another app is using the clipboard. Try again"));
            return result;
        }
    }

    /// <summary>
    /// Writes lines of text with tabs between the cells, as spreadsheets copy them, from the first selected cell on. One value goes into every selected cell, and
    /// a block repeats to fill a selection that is a multiple of it. Lines past the last row become new rows when CanUserAddRows is on. Read-only cells are passed over.
    /// </summary>
    public TableEditResult PasteText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var block = ClipboardTable.Parse(text);
        if (block.Count == 0 || !EndEdits() || Selection() is not { } selection) return Finish(new Edit(TableEditKind.Paste));

        var (height, width) = (block.Count, block.Max(line => line.Count));
        var (down, across) = (selection.Rows.Count, selection.Columns.Count);
        var repeats = (down > height || across > width) && down % height == 0 && across % width == 0;
        if (!repeats) (down, across) = (height, width);

        var edit = new Edit(TableEditKind.Paste);
        // A selection can have gaps, which stay as they are.
        var rows = repeats ? selection.Rows : ShownRows().Skip(selection.FirstRow).ToList();
        var editors = (repeats ? selection.Columns : ShownColumns().Skip(selection.FirstColumn).Take(across)).Select(EditorOf).ToArray();
        for (var r = 0; r < down; r++)
        {
            var line = block[r % height];
            var row = rows.ElementAtOrDefault(r);
            var isNew = row is null;
            if (row is null && !CanAddRow)
            {
                edit.Rejected.AddRange(line.Where(t => t != "").Select(t => new RejectedCell(null, null, t, UiTexts.Get("There are no more rows"))));
                continue;
            }
            if (row is null) row = AddRow();
            var writes = new List<CellWrite>();
            for (var c = 0; c < across; c++)
            {
                if (line.ElementAtOrDefault(c % width) is not { } value) continue; // a short line leaves the rest alone
                if (c >= editors.Length)
                {
                    if (value != "") edit.Rejected.Add(new RejectedCell(null, null, value, UiTexts.Get("There are no more columns")));
                    continue;
                }
                if (editors[c] is not { } cell || !MayWrite(row, cell) || repeats && !isNew && !selection.Has(row, cell.Column)) continue;
                // An empty cell in a new row keeps what the row starts with.
                if (isNew && value == "") continue;
                var (parsed, error) = cell.Parse(row, value);
                writes.Add(new CellWrite(cell, parsed, value, error));
            }
            if (isNew) FinishRow(edit, row, writes);
            else Write(edit, row, writes);
        }
        var result = Finish(edit);
        if (result.HasChanges && !repeats) SelectBlock(selection.FirstRow, down, selection.FirstColumn, across);
        ShowNote(result.ToString());
        return result;
    }

    /// <summary>Copies the first of the selected cells in each column into the others. With one row selected, copies the row above.</summary>
    public TableEditResult FillDown()
    {
        var edit = new Edit(TableEditKind.Fill);
        if (EndEdits() && Selection() is { } selection)
            FillColumns(edit, selection, (cell, cells) =>
            {
                var rows = ShownRows();
                var above = cells.Count > 1 ? cells[0] : rows.ElementAtOrDefault(rows.FindIndex(r => ReferenceEquals(r, cells[0])) - 1);
                if (above is null) return [];
                var value = cell.Get(above);
                return cells.Skip(cells.Count > 1 ? 1 : 0).Select(row => (row, (object?)value, (string?)null));
            });
        return FinishWithNote(edit);
    }

    /// <summary>
    /// Continues each column of the selection from its first cell: W101 becomes W102, W103 and so on. Numbers and dates count too, other values repeat. When cells
    /// at the start are filled and the rest is empty, it continues the filled ones and takes the step from the last two.
    /// </summary>
    /// <param name="step">What to add each time. Null takes it from the cells, or else 1.</param>
    public TableEditResult FillSeries(decimal? step = null)
    {
        var edit = new Edit(TableEditKind.Fill);
        if (EndEdits() && Selection() is { } selection)
            FillColumns(edit, selection, (cell, cells) =>
            {
                var values = cells.Select(cell.Get).ToList();
                var empty = values.FindIndex(v => v is null or "");
                // All filled: the user numbers them again from the first.
                var seeds = empty < 0 ? 1 : empty;
                if (seeds == 0) return [];
                var next = CellSeries.From(values.GetRange(0, seeds), step);
                return cells.Skip(seeds).Select((row, n) => (row, next(n + 1), next(n + 1) is null ? UiTexts.Get("The series has no more values") : null));
            });
        return FinishWithNote(edit);
    }

    /// <summary>Empties the selected cells. A number, date or other value that cannot be empty stays.</summary>
    public TableEditResult ClearCells()
    {
        var edit = new Edit(TableEditKind.Clear);
        if (EndEdits() && Selection() is { } selection)
            foreach (var row in selection.Rows)
                Write(edit, row, [.. selection.Columns.Where(c => selection.Has(row, c)).Select(EditorOf).OfType<CellEditor>().Where(c => MayWrite(row, c)).Select(cell =>
                {
                    var (value, error) = cell.Empty(row);
                    return new CellWrite(cell, value, "", error);
                })]);
        return FinishWithNote(edit);
    }

    /// <summary>Writes one value, as if the user had typed it: with the checks of the binding and as one step of undo.</summary>
    public TableEditResult SetCell(object row, DataGridColumn column, object? value)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(column);
        var edit = new Edit(TableEditKind.Typing);
        if (EndEdits() && EditorOf(column) is { } cell && MayWrite(row, cell))
        {
            var text = Convert.ToString(value, Culture) ?? "";
            var (accepted, error) = cell.Check(value, text);
            Write(edit, row, [new CellWrite(cell, accepted, text, error)]);
        }
        var result = Finish(edit);
        if (result.Rejected.Count > 0) ShowNote(result.ToString());
        return result;
    }

    /// <summary>Takes back the last edit, however many cells it had. A cell that the app has changed since then stays.</summary>
    public TableEditResult Undo()
    {
        if (!EndEdits() || _undo.Count == 0) return new TableEditResult(TableEditKind.Undo);
        return Replay(_undo, _redo, TableEditKind.Undo);
    }

    /// <summary>Does again what <see cref="Undo"/> took back.</summary>
    public TableEditResult Redo()
    {
        if (!EndEdits() || _redo.Count == 0) return new TableEditResult(TableEditKind.Redo);
        return Replay(_redo, _undo, TableEditKind.Redo);
    }

    /// <summary>Forgets all steps, for example after the app has loaded other values into the same rows.</summary>
    public void ClearUndo()
    {
        _undo.Clear();
        _redo.Clear();
        _typed.Clear();
        _typedRow = null;
    }

    // ---- Writing ----

    private sealed class Edit(TableEditKind kind)
    {
        public TableEditKind Kind { get; } = kind;
        public List<(object Row, CellEditor Cell, object? Old, object? New, string Text)> Written { get; } = [];
        public List<RejectedCell> Rejected { get; } = [];
        public List<object> Added { get; } = [];
        public List<string> UnknownHeaders { get; } = [];
    }

    private CellEditor? EditorOf(DataGridColumn column) => CellEditor.For(column, Culture);

    private bool MayWrite(object row, CellEditor cell) => !IsReadOnly && cell.CanWrite(row) && CanEditCell?.Invoke(row, cell.Column) != false;

    /// <summary>False when an open editor holds a value that is not valid, and stays open.</summary>
    private bool EndEdits() => CommitEdit(DataGridEditingUnit.Row, true) && !IsEditingRow;

    private void FillColumns(Edit edit, CellSelection selection, Func<CellEditor, List<object>, IEnumerable<(object Row, object? Value, string? Error)>> values)
    {
        // By row, so that each row is edited once.
        var writes = new Dictionary<object, List<CellWrite>>(ReferenceEqualityComparer.Instance);
        foreach (var column in selection.Columns)
        {
            var cells = selection.Rows.Where(row => selection.Has(row, column)).ToList();
            if (cells.Count == 0 || EditorOf(column) is not { } cell) continue;
            foreach (var (row, value, error) in values(cell, cells))
            {
                if (!MayWrite(row, cell)) continue;
                var text = Convert.ToString(value, Culture) ?? "";
                var (accepted, problem) = error is null ? cell.Check(value, text) : (null, error);
                if (!writes.TryGetValue(row, out var list)) writes[row] = list = [];
                list.Add(new CellWrite(cell, accepted, text, problem));
            }
        }
        foreach (var (row, list) in writes) Write(edit, row, list);
    }

    private static void Write(Edit edit, object row, List<CellWrite> writes, bool inEdit = false)
    {
        edit.Rejected.AddRange(writes.Where(w => w.Error is not null).Select(w => new RejectedCell(row, w.Cell.Column, w.Text, w.Error!)));
        writes = [.. writes.Where(w => w.Error is null && !Equals(w.Cell.Get(row), w.Value))];
        if (writes.Count == 0) return;
        var editable = inEdit ? null : row as IEditableObject;
        var start = edit.Written.Count;
        editable?.BeginEdit();
        foreach (var (cell, value, text, _) in writes)
        {
            var old = cell.Get(row);
            try { cell.Set(row, value); }
            catch (Exception e) when (e is not OutOfMemoryException) // a setter throws what it likes
            {
                edit.Rejected.Add(new RejectedCell(row, cell.Column, text, e.GetBaseException().Message));
                continue;
            }
            edit.Written.Add((row, cell, old, cell.Get(row), text));
        }
        try { editable?.EndEdit(); }
        catch (Exception e) when (e is not OutOfMemoryException) // such as a rule of a DataTable for the whole row
        {
            editable!.CancelEdit();
            edit.Rejected.AddRange(edit.Written.Skip(start).Select(w => new RejectedCell(row, w.Cell.Column, w.Text, e.GetBaseException().Message)));
            edit.Written.RemoveRange(start, edit.Written.Count - start);
        }
    }

    /// <summary>Takes back what the objects call wrong. Only when all is written, because one cell can be right or wrong by another.</summary>
    private static void TakeBackErrors(Edit edit, int start = 0)
    {
        var wrong = edit.Written.Skip(start).Select(w => (Cell: w, Error: w.Cell.ErrorOf(w.Row))).Where(w => w.Error is not null).ToList();
        foreach (var (cell, error) in wrong)
        {
            Restore(cell.Row, cell.Cell, cell.Old);
            edit.Written.Remove(cell);
            edit.Rejected.Add(new RejectedCell(cell.Row, cell.Cell.Column, cell.Text, error!));
        }
    }

    private static bool Restore(object row, CellEditor cell, object? value)
    {
        var editable = row as IEditableObject;
        try
        {
            editable?.BeginEdit();
            cell.Set(row, value);
            editable?.EndEdit();
            return true;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            editable?.CancelEdit();
            return false;
        }
    }

    private TableEditResult Finish(Edit edit)
    {
        TakeBackErrors(edit);
        var added = new HashSet<object>(edit.Added, ReferenceEqualityComparer.Instance);
        var result = new TableEditResult(edit.Kind)
        {
            Changes = [.. edit.Written.Where(w => !added.Contains(w.Row) && !Equals(w.Old, w.New)).Select(w => new CellChange(w.Row, w.Cell.Column, w.Old, w.New))],
            Rejected = edit.Rejected, AddedRows = edit.Added, UnknownHeaders = edit.UnknownHeaders,
        };
        if (!result.HasChanges) return result;
        Remember(new EditStep(result.Changes, PlacesOf(edit.Added), true));
        Tell(result);
        return result;
    }

    private TableEditResult FinishWithNote(Edit edit)
    {
        var result = Finish(edit);
        ShowNote(result.ToString());
        return result;
    }

    private void Tell(TableEditResult result)
    {
        QueueRefresh();
        foreach (var row in _liveRows)
        {
            if (HasFormats) ShowFormat(row);
            ShowName(row);
        }
        CommandManager.InvalidateRequerySuggested();
        CellsEdited?.Invoke(this, result);
    }

    /// <summary>Shows what an edit did in the footer, until something else is selected.</summary>
    private void ShowNote(string text)
    {
        _editNote = text;
        QueueStatus();
    }

    // ---- Rows ----

    private bool CanAddRow => CanUserAddRows && !IsReadOnly && Rows.CanAddNew;

    private object AddRow()
    {
        _addingRow = true;
        try
        {
            var row = Rows.AddNew();
            OnInitializingNewItem(new InitializingNewItemEventArgs(row));
            return row;
        }
        finally { _addingRow = false; }
    }

    private void FinishRow(Edit edit, object row, List<CellWrite> writes)
    {
        var start = edit.Written.Count;
        Write(edit, row, writes, inEdit: true);
        TakeBackErrors(edit, start);
        if (edit.Written.Count == start) Rows.CancelNew(); // nothing for it was right
        else
        {
            try
            {
                Rows.CommitNew();
                edit.Added.Add(row);
            }
            catch (Exception e) when (e is not OutOfMemoryException) // such as a rule of a DataTable for the whole row
            {
                Rows.CancelNew();
                edit.Rejected.AddRange(edit.Written.Skip(start).Select(w => new RejectedCell(null, w.Cell.Column, w.Text, e.GetBaseException().Message)));
                edit.Written.RemoveRange(start, edit.Written.Count - start);
            }
        }
    }

    // A list that tells of changes takes a row back at its place. Others only add at the end, or cannot take the same object again.
    private IList? SourceList => Items.SourceCollection is IList { IsReadOnly: false, IsFixedSize: false } list and INotifyCollectionChanged and not ItemCollection ? list : null;

    private List<(object Row, int Index)> PlacesOf(IReadOnlyCollection<object> rows)
    {
        if (SourceList is not { } list) return [.. rows.Select(row => (row, -1))];
        // One look at the list for all of them, because there can be thousands.
        var places = new Dictionary<object, int>(ReferenceEqualityComparer.Instance);
        for (var i = list.Count - 1; i >= 0; i--)
            if (list[i] is { } row) places[row] = i;
        return [.. rows.Select(row => (row, places.GetValueOrDefault(row, -1)))];
    }

    private bool PutBack(IReadOnlyList<(object Row, int Index)> rows)
    {
        if (SourceList is { } list)
        {
            foreach (var (row, index) in rows.OrderBy(r => r.Index)) list.Insert(Math.Clamp(index, 0, list.Count), row);
            return true;
        }
        if (!Rows.CanAddNewItem) return false;
        foreach (var (row, _) in rows)
        {
            Rows.AddNewItem(row);
            Rows.CommitNew();
        }
        return true;
    }

    private bool TakeOut(IReadOnlyCollection<object> rows)
    {
        if (SourceList is { } list)
        {
            // From the source, because a filter can hide the row from the view. From its end, so that the other places stay right.
            foreach (var (_, place) in PlacesOf(rows).Where(r => r.Index >= 0).OrderByDescending(r => r.Index).ToList()) list.RemoveAt(place);
            return true;
        }
        if (!Rows.CanRemove) return false;
        foreach (var row in rows) Rows.Remove(row);
        return true;
    }

    // ---- Undo ----

    private void Remember(EditStep step)
    {
        _undo.Add(step);
        if (_undo.Count > MaxUndo) _undo.RemoveAt(0);
        _redo.Clear();
    }

    private TableEditResult Replay(List<EditStep> from, List<EditStep> to, TableEditKind kind)
    {
        var step = from[^1];
        from.RemoveAt(from.Count - 1);
        var back = kind == TableEditKind.Undo;
        var result = new TableEditResult(kind);
        var canReverse = true;
        if (step.Rows.Count > 0)
        {
            object[] rows = [.. step.Rows.Select(r => r.Row)];
            if (step.RowsWereAdded == back)
            {
                canReverse = SourceList is not null || Rows.CanAddNewItem;
                step = step with { Rows = PlacesOf(rows) };
                if (TakeOut(rows)) result.RemovedRows = rows;
            }
            else if (PutBack(step.Rows)) result.AddedRows = rows;
        }

        if ((back ? step.MovedFrom : step.MovedTo) is { } places && SourceList is { } source)
        {
            PlaceRows(source, places);
            result.MovedRows = [.. places.Select(p => p.Row)];
            SelectRows(result.MovedRows);
        }

        var editors = new Dictionary<DataGridColumn, CellEditor?>();
        var changes = new List<CellChange>();
        foreach (var cell in back ? step.Cells.Reverse() : step.Cells)
        {
            var (old, now) = back ? (cell.NewValue, cell.OldValue) : (cell.OldValue, cell.NewValue);
            if (!editors.TryGetValue(cell.Column, out var editor)) editors[cell.Column] = editor = CellEditor.For(cell.Column, Culture, always: true);
            if (editor is null || !Equals(editor.Get(cell.Row), old) || !Restore(cell.Row, editor, now)) continue;
            changes.Add(cell with { OldValue = old, NewValue = now });
        }
        result.Changes = changes;
        if (canReverse) to.Add(step);
        if (result.HasChanges)
        {
            SelectCells([.. changes.Select(c => (c.Row, c.Column))]);
            Tell(result);
        }
        ShowNote((back ? UiTexts.Get("Undone: ") : UiTexts.Get("Done again: ")) + result);
        return result;
    }

    // ---- What the user types ----

    protected override void OnBeginningEdit(DataGridBeginningEditEventArgs e)
    {
        base.OnBeginningEdit(e);
        if (e.Cancel) return;
        // These work without an editor.
        if (e.Column is UiToggleColumn or IToolColumn || CanEditCell?.Invoke(e.Row.Item, e.Column) == false) e.Cancel = true;
        else if (AllowBlockEdit && e.Row.Item != CollectionView.NewItemPlaceholder && EditorOf(e.Column) is { } cell
            && !_typed.Exists(t => ReferenceEquals(t.Row, e.Row.Item) && t.Cell.Column == e.Column)) _typed.Add((e.Row.Item, cell, cell.Get(e.Row.Item)));
    }

    protected override void OnInitializingNewItem(InitializingNewItemEventArgs e)
    {
        base.OnInitializingNewItem(e);
        if (AllowBlockEdit && !_addingRow) _typedRow = e.NewItem;
    }

    protected override void OnExecutedCommitEdit(ExecutedRoutedEventArgs e)
    {
        base.OnExecutedCommitEdit(e);
        RememberTyping();
    }

    protected override void OnExecutedCancelEdit(ExecutedRoutedEventArgs e)
    {
        base.OnExecutedCancelEdit(e);
        RememberTyping();
    }

    // Until the row is finished, Escape can take its cells back.
    private void RememberTyping()
    {
        if (IsEditingRow || _typed.Count == 0 && _typedRow is null) return;
        var (typed, added) = (_typed.ToArray(), _typedRow);
        _typed.Clear();
        _typedRow = null;
        if (added is not null)
        {
            if (!Items.SourceCollection.Cast<object>().Any(r => ReferenceEquals(r, added))) return;
            Remember(new EditStep([], PlacesOf([added]), true));
            Tell(new TableEditResult(TableEditKind.AddRow) { AddedRows = [added] });
            return;
        }
        foreach (var (row, cell, old) in typed)
        {
            if (cell.Get(row) is var now && Equals(now, old)) continue;
            CellChange[] change = [new(row, cell.Column, old, now)];
            Remember(new EditStep(change, [], false));
            Tell(new TableEditResult(TableEditKind.Typing) { Changes = change });
        }
    }

    protected override void OnCanExecuteDelete(CanExecuteRoutedEventArgs e)
    {
        if (IsOutsideGrid(e.OriginalSource)) return;
        if (AllowBlockEdit && ClearsCells && !IsInEditor(e.OriginalSource)) (e.CanExecute, e.Handled) = (!IsReadOnly, true);
        else base.OnCanExecuteDelete(e);
    }

    protected override void OnExecutedDelete(ExecutedRoutedEventArgs e)
    {
        if (!AllowBlockEdit)
        {
            base.OnExecutedDelete(e);
            return;
        }
        if (ClearsCells)
        {
            ClearCells();
            e.Handled = true;
            return;
        }
        var before = PlacesOf(SelectedItems.Cast<object>().Where(r => r != CollectionView.NewItemPlaceholder).ToList());
        base.OnExecutedDelete(e);
        TellDeleted(before);
    }

    private void Cut()
    {
        ApplicationCommands.Copy.Execute(null, this);
        ClearCells();
    }

    // ---- The selection ----

    /// <summary>The selected cells as a block. The first row is that of the rows on show, and one past them for the row that adds a new one.</summary>
    private sealed record CellSelection(int FirstRow, int FirstColumn, List<object> Rows, List<DataGridColumn> Columns, HashSet<(object, DataGridColumn)>? Cells)
    {
        public bool Has(object row, DataGridColumn column) => Cells?.Contains((row, column)) != false;
    }

    private sealed class CellComparer : IEqualityComparer<(object Row, DataGridColumn Column)>
    {
        public bool Equals((object Row, DataGridColumn Column) x, (object Row, DataGridColumn Column) y) => ReferenceEquals(x.Row, y.Row) && x.Column == y.Column;
        public int GetHashCode((object Row, DataGridColumn Column) cell) => HashCode.Combine(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(cell.Row), cell.Column);
    }

    private List<object> ShownRows() => [.. Items.Cast<object>().Where(r => r != CollectionView.NewItemPlaceholder)];

    private List<DataGridColumn> ShownColumns() => [.. Columns.Where(c => c.Visibility == Visibility.Visible && c is not IToolColumn).OrderBy(c => c.DisplayIndex)];

    // The grip or the arrow of a row would be an empty cell in a spreadsheet.
    protected override void OnCopyingRowClipboardContent(DataGridRowClipboardEventArgs e)
    {
        e.ClipboardRowContent.RemoveAll(c => c.Column is IToolColumn);
        base.OnCopyingRowClipboardContent(e);
    }

    private CellSelection? Selection()
    {
        List<(object, DataGridColumn)> cells;
        // With whole rows selected, the column is that of the current cell.
        if (SelectionUnit == DataGridSelectionUnit.FullRow)
            cells = CurrentCell.Column is not { } column ? [] : [.. SelectedItems.Cast<object>().Select(row => (row, column))];
        else cells = [.. SelectedCells.Where(c => c.IsValid).Select(c => (c.Item, c.Column))];
        if (cells.Count == 0 && CurrentCell.IsValid) cells = [(CurrentCell.Item, CurrentCell.Column)];

        var columns = ShownColumns();
        var chosen = cells.ToHashSet(new CellComparer());
        var used = cells.Select(c => c.Item2).ToHashSet();
        var usedRows = new HashSet<object>(cells.Select(c => c.Item1), ReferenceEqualityComparer.Instance);
        var rows = ShownRows();
        var selected = rows.Where(usedRows.Contains).ToList();
        var shown = columns.Where(used.Contains).ToList();
        if (shown.Count == 0) return null;
        var firstRow = selected.Count == 0 ? rows.Count : rows.FindIndex(r => ReferenceEquals(r, selected[0]));
        if (selected.Count == 0 && !usedRows.Contains(CollectionView.NewItemPlaceholder)) return null;
        return new CellSelection(firstRow, columns.IndexOf(shown[0]), selected, shown, chosen);
    }

    private void SelectBlock(int firstRow, int height, int firstColumn, int width)
    {
        // A block of this size takes too long to select, and nobody looks at all of it.
        if ((long)height * width > MaxSelected) return;
        var columns = ShownColumns().Skip(firstColumn).Take(width).ToList();
        SelectCells([.. ShownRows().Skip(firstRow).Take(height).SelectMany(row => columns.Select(column => (row, column)))]);
    }

    private void SelectCells(List<(object Row, DataGridColumn Column)> cells)
    {
        if (SelectionUnit == DataGridSelectionUnit.FullRow || cells.Count is 0 or > MaxSelected) return;
        var rows = new HashSet<object>(ShownRows(), ReferenceEqualityComparer.Instance);
        cells.RemoveAll(c => !rows.Contains(c.Row) || c.Column.Visibility != Visibility.Visible || !Columns.Contains(c.Column));
        if (cells.Count == 0) return;
        UnselectAllCells();
        foreach (var (row, column) in cells) SelectedCells.Add(new DataGridCellInfo(row, column));
    }

    // ---- The menu of the cells ----

    private void OpenCellMenu(DataGridCell cell)
    {
        if (!cell.IsSelected && SelectionUnit != DataGridSelectionUnit.FullRow)
        {
            UnselectAllCells();
            CurrentCell = new DataGridCellInfo(cell);
            SelectedCells.Add(new DataGridCellInfo(cell));
        }
        var menu = new ContextMenu { PlacementTarget = cell };
        void Add(string text, string keys, bool enabled, Action action)
        {
            var item = new MenuItem { Header = text, InputGestureText = keys, IsEnabled = enabled };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }
        var canEdit = !IsReadOnly;
        Add(UiTexts.Get("Undo"), UiTexts.Get("Ctrl+Z"), CanUndo && canEdit, () => Undo());
        Add(UiTexts.Get("Redo"), UiTexts.Get("Ctrl+Y"), CanRedo && canEdit, () => Redo());
        menu.Items.Add(new Separator());
        Add(UiTexts.Get("Cut"), UiTexts.Get("Ctrl+X"), canEdit && ClearsCells, Cut);
        Add(UiTexts.Get("Copy"), UiTexts.Get("Ctrl+C"), true, () => ApplicationCommands.Copy.Execute(null, this));
        Add(UiTexts.Get("Paste"), UiTexts.Get("Ctrl+V"), canEdit, () => Paste());
        menu.Items.Add(new Separator());
        Add(UiTexts.Get("Fill down"), UiTexts.Get("Ctrl+D"), canEdit, () => FillDown());
        Add(UiTexts.Get("Fill series"), UiTexts.Get("Ctrl+Shift+D"), canEdit, () => FillSeries());
        if (SelectionUnit != DataGridSelectionUnit.FullRow) Add(UiTexts.Get("Clear cells"), ClearsCells ? UiTexts.Get("Del") : "", canEdit, () => ClearCells());
        AddRowMenuItems(menu, Add);
        menu.IsOpen = true;
    }
}
