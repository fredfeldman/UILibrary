using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace UILibrary.Wpf.Table;

// The bar to find and replace.
public partial class UiTable
{
    public static readonly RoutedCommand FindNextCommand = new(nameof(FindNextCommand), typeof(UiTable), [new KeyGesture(Key.F3)]);
    public static readonly RoutedCommand FindPreviousCommand = new(nameof(FindPreviousCommand), typeof(UiTable), [new KeyGesture(Key.F3, ModifierKeys.Shift)]);
    public static readonly RoutedCommand ReplaceMatchCommand = new(nameof(ReplaceMatchCommand), typeof(UiTable));
    public static readonly RoutedCommand ReplaceAllCommand = new(nameof(ReplaceAllCommand), typeof(UiTable));
    public static readonly RoutedCommand CloseFinderCommand = new(nameof(CloseFinderCommand), typeof(UiTable));

    private FrameworkElement? _findBar;

    /// <summary>Finds and replaces texts in the table. With <see cref="AllowBlockEdit"/>, Ctrl+F and Ctrl+H open its bar.</summary>
    public TableFinder Finder { get; }

    private void InitializeFinding()
    {
        void Add(ICommand command, Action run, Func<bool> can) => CommandBindings.Add(new CommandBinding(command, (_, _) => run(), (_, e) => { if (can()) e.CanExecute = true; }));
        Add(ApplicationCommands.Find, OpenFinder, () => AllowBlockEdit);
        Add(ApplicationCommands.Replace, OpenFinder, () => AllowBlockEdit);
        Add(FindNextCommand, Finder.FindNext, () => Finder.IsOpen && Finder.Text != "");
        Add(FindPreviousCommand, Finder.FindPrevious, () => Finder.IsOpen && Finder.Text != "");
        Add(ReplaceMatchCommand, Finder.Replace, () => Finder.CanReplace && Finder.Matches.Count > 0);
        Add(ReplaceAllCommand, () => Finder.ReplaceAll(), () => Finder.CanReplace && Finder.Matches.Count > 0);
        Add(CloseFinderCommand, CloseFinder, () => Finder.IsOpen);
    }

    /// <summary>Opens the bar to find and replace, also in a table without <see cref="AllowBlockEdit"/>. That one only finds.</summary>
    public void OpenFinder()
    {
        EndEdits();
        Finder.IsOpen = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (!Finder.IsOpen || GetTemplateChild("PART_FindText") is not TextBox field) return;
            field.Focus();
            field.SelectAll();
        });
    }

    public void CloseFinder()
    {
        Finder.IsOpen = false;
        if (CurrentCell is { IsValid: true, Column: { } column, Item: var row } && column.GetCellContent(row)?.Parent is DataGridCell cell) cell.Focus();
        else Focus();
    }

    private void HookFindBar()
    {
        if (_findBar is not null) _findBar.PreviewKeyDown -= OnFindKey;
        _findBar = GetTemplateChild("PART_FindBar") as FrameworkElement;
        if (_findBar is not null) _findBar.PreviewKeyDown += OnFindKey;
    }

    private void OnFindKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) CloseFinder();
        else if (e.Key == Key.Enter && e.OriginalSource is TextBox)
        {
            if (Keyboard.Modifiers == ModifierKeys.Shift) Finder.FindPrevious();
            else Finder.FindNext();
        }
        else return;
        e.Handled = true;
    }

    internal List<TableMatch> FindCells(string text, bool matchCase, bool wholeCell)
    {
        if (text == "") return [];
        var how = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var columns = ShownColumns().Select(c => (Column: c, Text: ShownText(c))).Where(c => c.Text is not null).ToList();
        return [.. ShownRows().SelectMany(row => columns.Where(c => wholeCell ? c.Text!(row).Equals(text, how) : c.Text!(row).Contains(text, how)).Select(c => new TableMatch(row, c.Column)))];
    }

    /// <summary>What the cells of a column show. Null for a column without a text, such as one with buttons.</summary>
    private Func<object, string>? ShownText(DataGridColumn column)
    {
        if (column is UiSparklineColumn || Reports.TableData.ReaderOf(column, Culture) is not { } read) return null;
        var reader = CellReader.For(column, Culture);
        return row => read(row) is var value && value is string text ? text : reader?.Format(value) ?? Convert.ToString(value, Culture) ?? "";
    }

    internal TableEditResult ReplaceIn(IReadOnlyList<TableMatch> matches)
    {
        var edit = new Edit(TableEditKind.Replace);
        if (EndEdits())
        {
            var how = Finder.MatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            var columns = matches.Select(m => m.Column).Distinct().ToDictionary(c => c, c => (Cell: EditorOf(c), Text: ShownText(c)));
            foreach (var row in matches.GroupBy(m => m.Row, ReferenceEqualityComparer.Instance))
            {
                var writes = new List<CellWrite>();
                foreach (var (_, column) in row)
                {
                    if (columns[column] is not ({ } cell, { } shown) || !MayWrite(row.Key!, cell)) continue;
                    var text = shown(row.Key!).Replace(Finder.Text, Finder.Replacement, how);
                    var (value, error) = cell.Parse(row.Key!, text);
                    writes.Add(new CellWrite(cell, value, text, error));
                }
                Write(edit, row.Key!, writes);
            }
        }
        return FinishWithNote(edit);
    }

    internal void ShowCell(object row, DataGridColumn column) => SelectForTyping(row, column, mayFocus: false);
}
