using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Reports;

namespace UILibrary.Wpf.Table;

// Rows from Excel and CSV files.
public partial class UiTable
{
    /// <summary>Asks for a file and adds its rows.</summary>
    public static readonly RoutedCommand ImportCommand = new(nameof(ImportCommand), typeof(UiTable));

    public static readonly DependencyProperty ShowImportButtonProperty = DependencyProperty.Register(
        nameof(ShowImportButton), typeof(bool), typeof(UiTable), new PropertyMetadata(false));

    /// <summary>Shows a button in the toolbar that adds the rows of an Excel or CSV file.</summary>
    public bool ShowImportButton { get => (bool)GetValue(ShowImportButtonProperty); set => SetValue(ShowImportButtonProperty, value); }

    /// <summary>Whether <see cref="ImportRows"/> can add rows now. It needs a list that takes new rows, and does not ask for CanUserAddRows.</summary>
    public virtual bool CanImportRows => !IsReadOnly && TakesRows;

    /// <summary>Adds the rows of a file at the end, as <see cref="ImportRows"/>. Of a workbook with several sheets it takes the one whose headings suit the columns best.</summary>
    /// <exception cref="InvalidDataException">The file is damaged or of another kind.</exception>
    public TableEditResult ImportFile(string path)
    {
        var sheets = UiImport.Read(path);
        return ImportRows(sheets.MaxBy(s => ColumnsFor(s.Headers, null).Count(c => c is not null)) ?? new ReportTable("", [], []));
    }

    /// <summary>
    /// Adds rows at the end, as one step of undo. A heading belongs to the column with the same heading, the same band and heading as in "From: Device", or the same id. An empty cell
    /// leaves what a new row starts with, and so does a value that does not fit. Nothing happens when no heading has a column.
    /// </summary>
    /// <param name="data">For example from <see cref="UiImport"/>.</param>
    /// <param name="columns">The columns for headings that say it in another way. The others are looked up.</param>
    public virtual TableEditResult ImportRows(ReportTable data, IReadOnlyDictionary<string, DataGridColumn>? columns = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        var edit = new Edit(TableEditKind.Import);
        if (!EndEdits() || !CanImportRows) return FinishWithNote(edit);
        var targets = ColumnsFor(data.Headers, columns);
        var cells = targets.Select(c => c is null ? null : EditorOf(c)).ToArray();
        edit.UnknownHeaders.AddRange(data.Headers.Where((h, i) => h != "" && targets[i] is null));
        if (cells.All(c => c is null)) return FinishWithNote(edit);

        var next = 0;
        AddRows(edit, Enumerable.Repeat((Func<object>?)null, data.Rows.Count), null, false, row =>
        {
            var writes = new List<CellWrite>();
            var values = data.Rows[next++];
            for (var c = 0; c < Math.Min(values.Length, cells.Length); c++)
            {
                if (cells[c] is not { } cell || values[c] is not { } given || given is "" || !cell.CanWrite(row)) continue;
                var (value, error) = cell.Accept(row, given);
                writes.Add(new CellWrite(cell, value, Convert.ToString(given, Culture) ?? "", error));
            }
            var start = edit.Written.Count;
            Write(edit, row, writes, inEdit: true);
            TakeBackErrors(edit, start);
        });
        return FinishRows(edit, null);
    }

    private DataGridColumn?[] ColumnsFor(IReadOnlyList<string> headers, IReadOnlyDictionary<string, DataGridColumn>? given)
    {
        var free = ColumnsInOrder().Where(c => c is not IToolColumn && EditorOf(c) is not null).ToList();
        var found = new DataGridColumn?[headers.Count];
        // The surest first, so that "Device" does not take the column of "From: Device" away.
        Func<DataGridColumn, string>[] names = [TableData.TitleOf, IdOf, TableData.HeaderOf];
        for (var i = 0; i < found.Length; i++)
            if (given?.GetValueOrDefault(headers[i]) is { } column) free.Remove(found[i] = column);
        foreach (var name in names)
            for (var i = 0; i < found.Length; i++)
                if (found[i] is null && headers[i] != "" && free.Find(c => string.Equals(name(c).Trim(), headers[i].Trim(), StringComparison.CurrentCultureIgnoreCase)) is { } column)
                    free.Remove(found[i] = column);
        return found;
    }

    private void Import()
    {
        if (AskForImportFile() is not { } path) return;
        var cursor = Mouse.OverrideCursor;
        Mouse.OverrideCursor = Cursors.Wait;
        string? message = null;
        try
        {
            var result = ImportFile(path);
            if (!result.HasChanges && (result.UnknownHeaders.Count > 0 || result.Rejected.Count == 0)) message = result.UnknownHeaders.Count == 0 ? NothingImported : UiTexts.Fill($"No heading in the file is one of this table. It has {string.Join(", ", result.UnknownHeaders.Take(8))}.");
            else if (result.Rejected.Count + result.UnknownHeaders.Count > 0)
            {
                var problems = result.Rejected.Take(8).Select(r => $"{(r.Column is null ? "" : TableData.TitleOf(r.Column) + ": ")}{(r.Text == "" ? "" : $"“{r.Text}”. ")}{r.Reason}");
                message = result + "." + (result.Rejected.Count == 0 ? "" : "\n\n" + string.Join("\n", problems) + (result.Rejected.Count > 8 ? "\n…" : ""));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException) { message = e.Message; }
        finally { Mouse.OverrideCursor = cursor; }
        if (message is not null) ShowImportMessage(message);
    }

    private protected virtual string NothingImported => UiTexts.Get("The file has no rows.");

    /// <summary>Writes one column of many rows as one step of undo.</summary>
    private protected TableEditResult WriteValues(TableEditKind kind, DataGridColumn column, IEnumerable<(object Row, object? Value)> values, IEnumerable<RejectedCell> rejected)
    {
        var edit = new Edit(kind);
        if (EndEdits() && EditorOf(column) is { } cell)
        {
            edit.Rejected.AddRange(rejected);
            foreach (var (row, value) in values)
            {
                if (!MayWrite(row, cell)) continue;
                var text = Convert.ToString(value, Culture) ?? "";
                var (accepted, error) = cell.Check(value, text);
                Write(edit, row, [new CellWrite(cell, accepted, text, error)]);
            }
        }
        return FinishWithNote(edit);
    }

    // Tests replace these two, which need a user.
    protected virtual string? AskForImportFile()
    {
        var dialog = new OpenFileDialog { Title = UiTexts.Get("Import"), Filter = UiImport.FileFilter };
        return dialog.ShowDialog(Window.GetWindow(this)) == true ? dialog.FileName : null;
    }
    protected virtual void ShowImportMessage(string message) => UiMessage.Show(this, message, UiTexts.Get("Import"), Tone.Warning);
}
