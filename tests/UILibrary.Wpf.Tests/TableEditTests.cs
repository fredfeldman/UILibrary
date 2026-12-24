using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Data;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Reports;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Tests;

public class TableEditTests
{
    public enum Kind { Power, Control, Signal }

    public class Wire : INotifyPropertyChanged, IDataErrorInfo
    {
        private string _number = "", _color = "BK", _size = "", _part = "";
        private double _length;
        private int _cores = 1;
        private bool _shielded;
        private Kind _kind;
        private DateTime? _tested;
        private DateOnly _due;
        private Color _label = Colors.Red;
        private int? _sizeKey;

        public string Number { get => _number; set => Set(ref _number, value, nameof(Number)); }
        public string Color { get => _color; set => Set(ref _color, value, nameof(Color)); }
        public string Size { get => _size; set => Set(ref _size, value, nameof(Size)); }
        public string Part { get => _part; set => Set(ref _part, value, nameof(Part)); }
        public double Length { get => _length; set => Set(ref _length, value < 0 ? throw new ArgumentException("No negative length") : value, nameof(Length)); }
        public int Cores { get => _cores; set => Set(ref _cores, value, nameof(Cores)); }
        public bool Shielded { get => _shielded; set => Set(ref _shielded, value, nameof(Shielded)); }
        public Kind Kind { get => _kind; set => Set(ref _kind, value, nameof(Kind)); }
        public DateTime? Tested { get => _tested; set => Set(ref _tested, value, nameof(Tested)); }
        public DateOnly Due { get => _due; set => Set(ref _due, value, nameof(Due)); }
        public Color Label { get => _label; set => Set(ref _label, value, nameof(Label)); }
        public int? SizeKey { get => _sizeKey; set => Set(ref _sizeKey, value, nameof(SizeKey)); }

        public event PropertyChangedEventHandler? PropertyChanged;
        private void Set<T>(ref T field, T value, string name)
        {
            field = value;
            PropertyChanged?.Invoke(this, new(name));
        }
        public string Error => "";
        public string this[string column] => column == nameof(Cores) && Cores < 1 ? "At least one core" : "";
    }

    public sealed record Size(int Id, string Text);

    private static UiTable Show(Window window, int count, params DataGridColumn[] columns)
    {
        var table = new UiTable { AutoGenerateColumns = false, CanUserAddRows = false, AllowBlockEdit = true };
        foreach (var column in columns) table.Columns.Add(column);
        table.ItemsSource = new ObservableCollection<Wire>(Enumerable.Range(1, count).Select(i => new Wire { Number = "W" + i, Length = i }));
        window.Content = table;
        Wpf.Settle();
        return table;
    }

    private static DataGridTextColumn Text(string path, bool validates = false) => new() { Header = path, Binding = new Binding(path) { ValidatesOnDataErrors = validates } };
    private static UiNumberColumn Number(string path, string? format = null) => new() { Header = path, Binding = new Binding(path) { StringFormat = format, ValidatesOnDataErrors = true } };
    private static List<Wire> Wires(UiTable table) => [.. ((IEnumerable<Wire>)table.Items.SourceCollection)];

    private static void Select(UiTable table, int row, int column, int height = 1, int width = 1)
    {
        table.UnselectAllCells();
        for (var r = 0; r < height; r++)
            for (var c = 0; c < width; c++) table.SelectedCells.Add(new DataGridCellInfo(table.Items[row + r], table.Columns[column + c]));
        table.CurrentCell = table.SelectedCells[0];
    }

    private static T Open<T>(UiTable table, int row, int column, RoutedEventArgs? e = null) where T : FrameworkElement
    {
        table.CurrentCell = new DataGridCellInfo(table.Items[row], table.Columns[column]);
        table.ScrollIntoView(table.Items[row], table.Columns[column]);
        table.UpdateLayout();
        Assert.True(e is null ? table.BeginEdit() : table.BeginEdit(e));
        return Assert.IsAssignableFrom<T>(table.Columns[column].GetCellContent(table.Items[row]));
    }

    private static string Shown(UiTable table, int row, int column)
    {
        var content = table.Columns[column].GetCellContent(table.Items[row])!;
        return (content as TextBlock ?? Wpf.Descendants(content).OfType<TextBlock>().First()).Text;
    }

    [Theory]
    [InlineData("a\tb\r\nc\td\r\n", "a|b/c|d")]
    [InlineData("a\t\r\n\tb", "a|/|b")]
    [InlineData("a\t", "a|")]
    [InlineData("\"two\nlines\"\t\"say \"\"hi\"\"\"\nx", "two\nlines|say \"hi\"/x")]
    [InlineData("\"half inch\tb", "\"half inch|b")]
    [InlineData("a\n\nb", "a//b")]
    [InlineData("", "")]
    public void Clipboard_text_is_read_as_spreadsheets_write_it(string text, string expected) =>
        Assert.Equal(expected, string.Join('/', ClipboardTable.Parse(text).Select(r => string.Join('|', r))));

    [Fact]
    public void Series_count_on()
    {
        static object?[] Next(object?[] seeds, decimal? step = null)
        {
            var next = CellSeries.From(seeds, step);
            return [next(1), next(2)];
        }
        Assert.Equal(["W102", "W103"], Next(["W101"]));
        Assert.Equal(["W010", "W011"], Next(["W009"]));
        Assert.Equal(["W107", "W109"], Next(["W103", "W105"]));
        Assert.Equal(["X1:4A", "X1:5A"], Next(["X1:3A"]));
        Assert.Equal(["W111", "W121"], Next(["W101"], 10));
        Assert.Equal(["W1", "W0"], Next(["W3", "W2"]));
        Assert.Equal([null, null], Next(["W0"], -1));
        Assert.Equal(["PE", "PE"], Next(["PE"]));
        Assert.Equal([3, 4], Next([2]));
        Assert.Equal([2.5, 3.0], Next([1.5, 2.0]));
        Assert.Equal([new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 2)], Next([new DateOnly(2026, 12, 31)]));
        Assert.Equal([null, null], Next([byte.MaxValue]));
    }

    [Fact]
    public void A_block_is_pasted_and_undone_as_one_step() => Wpf.Run(window =>
    {
        var table = Show(window, 4, Text("Number"), Number("Length", "{0:N1} m"), Number("Cores"));
        var edits = new List<TableEditResult>();
        table.CellsEdited += (_, e) => edits.Add(e);
        Select(table, 1, 0);
        var result = table.PasteText("A1\t1,250.5 m\t2\r\nA2\t7\t3\r\n");
        Assert.Equal(6, result.Changes.Count);
        Assert.Empty(result.Rejected);
        Assert.Equal(["W1", "A1", "A2", "W4"], Wires(table).Select(w => w.Number));
        Assert.Equal([1, 1250.5, 7, 4], Wires(table).Select(w => w.Length));
        Assert.Equal(6, table.SelectedCells.Count);
        Wpf.Settle();
        Assert.Contains("6 cells changed", table.StatusText);
        table.Undo();
        Assert.Equal(["W1", "W2", "W3", "W4"], Wires(table).Select(w => w.Number));
        Assert.False(table.CanUndo);
        table.Redo();
        Assert.Equal(1250.5, Wires(table)[1].Length);
        Assert.Equal([TableEditKind.Paste, TableEditKind.Undo, TableEditKind.Redo], edits.Select(e => e.Kind));
    });

    [Fact]
    public void Paste_refuses_what_does_not_fit_and_keeps_the_rest() => Wpf.Run(window =>
    {
        var table = Show(window, 2, Text("Number"), Number("Length"), Number("Cores"));
        Select(table, 0, 0);
        var result = table.PasteText("A\tlong\t0\t9\nB\t-1\t1.5\nC\t1\t1");
        Assert.Equal(["A", "B"], Wires(table).Select(w => w.Number));
        Assert.Equal([1, 2], Wires(table).Select(w => w.Length));
        Assert.Equal([1, 1], Wires(table).Select(w => w.Cores));
        Assert.Equal(2, result.Changes.Count);
        Assert.Contains(result.Rejected, r => r.Reason == "No negative length");
        Assert.Contains(result.Rejected, r => r.Reason == "At least one core");
        Assert.Contains(result.Rejected, r => r.Reason == "There are no more columns");
        Assert.Equal(3, result.Rejected.Count(r => r.Reason == "There are no more rows"));
        Assert.Equal(8, result.Rejected.Count);
    });

    [Fact]
    public void One_value_fills_the_selection_and_a_block_repeats() => Wpf.Run(window =>
    {
        var table = Show(window, 4, Text("Number"), Text("Size"));
        Select(table, 0, 1, 4);
        table.PasteText("1.5");
        Assert.All(Wires(table), w => Assert.Equal("1.5", w.Size));
        table.PasteText("a\nb");
        Assert.Equal(["a", "b", "a", "b"], Wires(table).Select(w => w.Size));
        // Only what is selected, also when that has gaps.
        table.UnselectAllCells();
        foreach (var row in new[] { 0, 3 }) table.SelectedCells.Add(new DataGridCellInfo(table.Items[row], table.Columns[1]));
        table.PasteText("x");
        Assert.Equal(["x", "b", "a", "x"], Wires(table).Select(w => w.Size));
    });

    [Fact]
    public void Hidden_and_read_only_columns_and_filtered_rows_stay() => Wpf.Run(window =>
    {
        var table = Show(window, 4, Text("Number"), Text("Size"), Text("Part"), Text("Color"));
        table.Columns[1].Visibility = Visibility.Collapsed;
        table.Columns[2].IsReadOnly = true;
        table.RowFilter = w => ((Wire)w).Number != "W2";
        Select(table, 0, 0);
        var result = table.PasteText("A\tB\tC\nD\tE\tF");
        Assert.Empty(result.Rejected);
        Assert.Equal(["A", "W2", "D", "W4"], Wires(table).Select(w => w.Number));
        Assert.Equal(["C", "BK", "F", "BK"], Wires(table).Select(w => w.Color));
        Assert.All(Wires(table), w => Assert.Equal("", w.Part + w.Size));
        table.CanEditCell = (row, column) => row != table.Items[0];
        Select(table, 0, 0, 2);
        table.PasteText("Z");
        Assert.Equal(["A", "W2", "Z", "W4"], Wires(table).Select(w => w.Number));
    });

    [Fact]
    public void Pasted_lines_past_the_end_become_rows() => Wpf.Run(window =>
    {
        var table = Show(window, 1, Text("Number"), Number("Cores"));
        table.CanUserAddRows = true;
        Wpf.Settle();
        Select(table, 0, 0);
        var result = table.PasteText("A\t2\nB\t3\nC\t0");
        Assert.Equal(["A", "B", "C"], Wires(table).Select(w => w.Number));
        Assert.Equal([2, 3, 1], Wires(table).Select(w => w.Cores));
        Assert.Equal(2, result.AddedRows.Count);
        Assert.Single(result.Rejected);
        table.Undo();
        Assert.Equal(["W1"], Wires(table).Select(w => w.Number));
        table.Redo();
        Assert.Equal(["A", "B", "C"], Wires(table).Select(w => w.Number));
        // On the row for a new one.
        table.UnselectAllCells();
        table.CurrentCell = new DataGridCellInfo(CollectionView.NewItemPlaceholder, table.Columns[0]);
        table.PasteText("D");
        Assert.Equal("D", Wires(table)[^1].Number);
    });

    [Fact]
    public void Fill_down_and_series() => Wpf.Run(window =>
    {
        var table = Show(window, 5, Text("Number"), Number("Length"), Text("Size"));
        Wires(table)[0].Number = "W101";
        Select(table, 0, 0, 5, 2);
        table.FillSeries();
        Assert.Equal(["W101", "W102", "W103", "W104", "W105"], Wires(table).Select(w => w.Number));
        table.Undo();
        Wires(table)[0].Size = "10";
        Wires(table)[1].Size = "20";
        Select(table, 0, 2, 5);
        table.FillSeries();
        Assert.Equal(["10", "20", "30", "40", "50"], Wires(table).Select(w => w.Size));
        table.FillDown();
        Assert.All(Wires(table), w => Assert.Equal("10", w.Size));
        Select(table, 3, 1);
        table.FillDown();
        Assert.Equal(3, Wires(table)[3].Length);
        table.Undo();
        table.Undo();
        Assert.Equal(["10", "20", "30", "40", "50"], Wires(table).Select(w => w.Size));
    });

    [Fact]
    public void Clearing_keeps_what_cannot_be_empty() => Wpf.Run(window =>
    {
        var table = Show(window, 2, Text("Number"), Number("Length"), new UiDateColumn { Header = "Tested", Binding = new Binding("Tested") });
        Wires(table)[0].Tested = new DateTime(2026, 5, 1);
        Select(table, 0, 0, 1, 3);
        Assert.True(ApplicationCommands.Delete.CanExecute(null, table));
        ApplicationCommands.Delete.Execute(null, table);
        var wire = Wires(table)[0];
        Assert.Equal(("", 1d, null), (wire.Number, wire.Length, wire.Tested));
        Wpf.Settle();
        Assert.Contains("This cannot be empty", table.StatusText);
        table.Undo();
        Assert.Equal(("W1", new DateTime(2026, 5, 1)), (wire.Number, wire.Tested));
    });

    [Fact]
    public void Typing_and_deleted_rows_are_steps_too() => Wpf.Run(window =>
    {
        var table = Show(window, 3, Text("Number"), Text("Size"));
        Select(table, 0, 0);
        table.PasteText("P");
        Open<TextBox>(table, 0, 0).Text = "T";
        table.CommitEdit(DataGridEditingUnit.Cell, true);
        Open<TextBox>(table, 0, 1).Text = "S";
        table.CommitEdit(DataGridEditingUnit.Row, true);
        Assert.Equal(("T", "S"), (Wires(table)[0].Number, Wires(table)[0].Size));
        table.UnselectAllCells();
        table.SelectedItem = table.Items[1];
        ApplicationCommands.Delete.Execute(null, table);
        Assert.Equal(["T", "W3"], Wires(table).Select(w => w.Number));
        table.Undo();
        Assert.Equal(["T", "W2", "W3"], Wires(table).Select(w => w.Number));
        table.Undo();
        Assert.Equal(("T", ""), (Wires(table)[0].Number, Wires(table)[0].Size));
        table.Undo();
        Assert.Equal("P", Wires(table)[0].Number);
        table.Undo();
        Assert.Equal("W1", Wires(table)[0].Number);
        Assert.False(table.CanUndo);
    });

    [Fact]
    public void Undo_leaves_what_the_app_changed_and_the_source_forgets() => Wpf.Run(window =>
    {
        var table = Show(window, 2, Text("Number"));
        Select(table, 0, 0, 2);
        table.PasteText("P");
        Wires(table)[0].Number = "app";
        table.Undo();
        Assert.Equal(["app", "W2"], Wires(table).Select(w => w.Number));
        Select(table, 0, 0);
        table.PasteText("Q");
        table.ItemsSource = new ObservableCollection<Wire> { new() };
        Assert.False(table.CanUndo || table.CanRedo);
    });

    [Fact]
    public void A_table_without_block_edit_works_as_before() => Wpf.Run(window =>
    {
        var table = Show(window, 2, Text("Number"));
        table.AllowBlockEdit = false;
        Assert.Equal(DataGridSelectionUnit.FullRow, table.SelectionUnit);
        Assert.False(ApplicationCommands.Paste.CanExecute(null, table));
        Assert.False(ApplicationCommands.Undo.CanExecute(null, table));
        Open<TextBox>(table, 0, 0).Text = "T";
        table.CommitEdit(DataGridEditingUnit.Row, true);
        Assert.False(table.CanUndo);
    });

    [Fact]
    public void Rows_of_a_data_table_can_be_pasted_and_undone() => Wpf.Run(window =>
    {
        var data = new DataTable();
        data.Columns.Add("Name", typeof(string));
        data.Columns.Add("Count", typeof(int));
        data.Rows.Add("a", 1);
        data.Rows.Add("b", 2);
        var table = new UiTable { ItemsSource = data.DefaultView, CanUserAddRows = true, AllowBlockEdit = true };
        window.Content = table;
        Wpf.Settle();
        Select(table, 0, 0);
        table.PasteText("x\t\ny\t5\nz\t6");
        Assert.Equal([DBNull.Value, 5, 6], data.Rows.Cast<DataRow>().Select(r => r["Count"]));
        table.Undo();
        Assert.Equal(["a", "b"], data.DefaultView.Cast<DataRowView>().Select(r => r["Name"]));
        Assert.Equal([1, 2], data.DefaultView.Cast<DataRowView>().Select(r => r["Count"]));
    });

    // ---- Editor columns ----

    [Fact]
    public void Combo_column_shows_finds_copies_and_pastes_the_text_of_a_key() => Wpf.Run(window =>
    {
        var sizes = new ObservableCollection<Size> { new(1, "1.5 mm²"), new(2, "2.5 mm²") };
        var table = Show(window, 3, new UiComboColumn { Header = "Size", Binding = new Binding("SizeKey"), ItemsSource = sizes, DisplayMemberPath = "Text", SelectedValuePath = "Id" });
        Wires(table)[0].SizeKey = 2;
        Assert.Equal("2.5 mm²", Shown(table, 0, 0));
        Assert.Equal("2.5 mm²", table.Columns[0].OnCopyingCellClipboardContent(table.Items[0]));
        Assert.Equal("2.5 mm²", TableData.Read(table).Rows[0][0]);
        table.SearchText = "2.5";
        Assert.Single(table.Items);
        table.SearchText = "";
        Wpf.Settle();
        Select(table, 1, 0);
        var result = table.PasteText("1.5 MM²\n4 mm²");
        Assert.Equal(1, Wires(table)[1].SizeKey);
        Assert.Contains("no choice", result.Rejected.Single().Reason);
        sizes.Add(new(9, "9 mm²"));
        Wires(table)[2].SizeKey = 9;
        Assert.Equal("9 mm²", Shown(table, 2, 0));
        var field = Open<UiComboField>(table, 0, 0);
        Assert.Equal(2, field.SelectedValue);
        field.SelectedIndex = 0;
        table.CommitEdit(DataGridEditingUnit.Row, true);
        Assert.Equal(1, Wires(table)[0].SizeKey);
        Assert.Equal("1.5 mm²", Shown(table, 0, 0));
    });

    [Fact]
    public void Combo_column_offers_the_values_of_an_enum_and_keeps_an_old_value() => Wpf.Run(window =>
    {
        var table = Show(window, 2, new UiComboColumn { Header = "Kind", Binding = new Binding("Kind") }, new UiComboColumn { Header = "Size", Binding = new Binding("Size"), ItemsSource = new[] { "1", "2" } });
        var field = Open<UiComboField>(table, 0, 0);
        Assert.Equal([Kind.Power, Kind.Control, Kind.Signal], field.Items.Cast<Kind>());
        field.SelectedItem = Kind.Signal;
        table.CommitEdit(DataGridEditingUnit.Row, true);
        Assert.Equal(Kind.Signal, Wires(table)[0].Kind);
        Wires(table)[0].Size = "old";
        field = Open<UiComboField>(table, 0, 1);
        Assert.Equal(["old", "1", "2"], field.Items.Cast<string>());
        table.CommitEdit(DataGridEditingUnit.Row, true);
        Assert.Equal("old", Wires(table)[0].Size);
        table.Undo();
        Assert.Equal(Kind.Power, Wires(table)[0].Kind);
    });

    [Fact]
    public void Suggest_column_takes_typed_text_or_only_the_list() => Wpf.Run(window =>
    {
        var column = new UiSuggestColumn { Header = "Part", Binding = new Binding("Part"), ItemsSource = new[] { "LC1D09", "LC1D12" } };
        var table = Show(window, 2, column);
        Open<UiSuggestField>(table, 0, 0).Text = "other";
        table.CommitEdit(DataGridEditingUnit.Row, true);
        Assert.Equal("other", Wires(table)[0].Part);
        Open<UiSuggestField>(table, 0, 0).Text = "gone";
        table.CancelEdit(DataGridEditingUnit.Cell);
        table.CancelEdit(DataGridEditingUnit.Row);
        Wpf.Settle();
        Assert.Equal("other", Wires(table)[0].Part);
        column.OnlyFromList = true;
        Select(table, 0, 0);
        var result = table.PasteText("lc1d09\nxyz");
        Assert.Equal(["LC1D09", ""], Wires(table).Select(w => w.Part));
        Assert.Single(result.Rejected);
    });

    [Fact]
    public void Date_column_edits_both_kinds_of_dates() => Wpf.Run(window =>
    {
        var table = Show(window, 1, new UiDateColumn { Header = "Tested", Binding = new Binding("Tested") }, new UiDateColumn { Header = "Due", Binding = new Binding("Due") });
        var field = Open<UiDateField>(table, 0, 0);
        // Typed, and committed before the field has lost the focus.
        ((TextBox)field.Template.FindName("PART_TextBox", field)).Text = "5/17/2026";
        table.CommitEdit(DataGridEditingUnit.Row, true);
        Assert.Equal(new DateTime(2026, 5, 17), Wires(table)[0].Tested);
        Assert.Equal("5/17/2026", Shown(table, 0, 0));
        Open<UiDateField>(table, 0, 1).SelectedDate = new DateTime(2027, 1, 2);
        table.CommitEdit(DataGridEditingUnit.Row, true);
        Assert.Equal(new DateOnly(2027, 1, 2), Wires(table)[0].Due);
        Select(table, 0, 0);
        table.PasteText("6/1/2026\t6/2/2026");
        Assert.Equal((new DateTime(2026, 6, 1), new DateOnly(2026, 6, 2)), (Wires(table)[0].Tested, Wires(table)[0].Due));
    });

    [Fact]
    public void Color_column_has_colors_and_wire_codes() => Wpf.Run(window =>
    {
        var table = Show(window, 2, new UiColorColumn { Header = "Label", Binding = new Binding("Label") }, new UiColorColumn { Header = "Wire", Binding = new Binding("Color"), UseWireCodes = true });
        Assert.Equal(("#FF0000", "BK Black"), (Shown(table, 0, 0), Shown(table, 0, 1)));
        Open<UiColorField>(table, 0, 0).Value = Colors.Blue;
        table.CommitEdit(DataGridEditingUnit.Row, true);
        Assert.Equal(Colors.Blue, Wires(table)[0].Label);
        Open<UiComboField>(table, 0, 1).SelectedValue = "GNYE";
        table.CommitEdit(DataGridEditingUnit.Row, true);
        Assert.Equal("GNYE", Wires(table)[0].Color);
        Select(table, 0, 0);
        table.PasteText("#00FF00\tbrown\n#zz\tBU Blue");
        Assert.Equal([Colors.Lime, Colors.Red], Wires(table).Select(w => w.Label));
        Assert.Equal(["BN", "BU"], Wires(table).Select(w => w.Color));
        table.SearchText = "blue";
        Assert.Single(table.Items);
    });

    [Fact]
    public void Toggle_and_button_columns_work_at_once() => Wpf.Run(window =>
    {
        object? pressed = null, commanded = null;
        var button = new UiButtonColumn { Content = "Open", Command = new Command(row => commanded = row) };
        button.Click += (_, e) => pressed = e.Row;
        var toggle = new UiToggleColumn { Header = "Shielded", Binding = new Binding("Shielded") };
        var table = Show(window, 2, toggle, button);
        ((ButtonBase)button.GetCellContent(table.Items[1])).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.Same(table.Items[1], pressed);
        ((IPressColumn)button).Press((DataGridCell)button.GetCellContent(table.Items[0]).Parent);
        Assert.Same(table.Items[0], pressed);
        Assert.Same(table.Items[0], commanded);

        var cell = (DataGridCell)toggle.GetCellContent(table.Items[0]).Parent;
        ((IPressColumn)toggle).Press(cell);
        Assert.True(Wires(table)[0].Shielded);
        Assert.True(((UiToggleSwitch)cell.Content).IsChecked);
        table.Undo();
        Assert.False(Wires(table)[0].Shielded);
        Assert.False(((UiToggleSwitch)cell.Content).IsChecked);
        table.IsReadOnly = true;
        ((IPressColumn)toggle).Press(cell);
        Assert.False(Wires(table)[0].Shielded);
        // A report has no use for buttons.
        new UiReport().Add(table).CreateDocument();
    });

    private sealed class Command(Action<object?> run) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => parameter is not null;
        public void Execute(object? parameter) => run(parameter);
    }
}
