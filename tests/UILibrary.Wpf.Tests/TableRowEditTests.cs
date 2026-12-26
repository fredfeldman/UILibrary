using System.Collections.ObjectModel;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Tests;

public class TableRowEditTests
{
    public class Wire
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Number { get; set; } = "";
        public string Group { get; set; } = "";
        public double Length { get; set; } = 1;
        public List<string> Notes { get; set; } = [];
    }

    public sealed class Fixed : Wire { public Fixed(string number) => Number = number; }

    private static UiTable Show(Window window, System.Collections.IEnumerable rows)
    {
        var table = new UiTable { AutoGenerateColumns = false, CanUserAddRows = false, AllowInsertRows = true, AllowBlockEdit = true, ItemsSource = rows };
        table.Columns.Add(new DataGridTextColumn { Header = "Id", Binding = new Binding("Id"), IsReadOnly = true });
        table.Columns.Add(new DataGridTextColumn { Header = "Number", Binding = new Binding("Number") });
        table.Columns.Add(new DataGridTextColumn { Header = "Group", Binding = new Binding("Group") });
        table.Columns.Add(new UiNumberColumn { Header = "Length", Binding = new Binding("Length") });
        window.Content = table;
        window.Show();
        Wpf.Settle();
        return table;
    }

    private static ObservableCollection<Wire> Wires(params string[] numbers) => [.. numbers.Select((n, i) => new Wire { Number = n, Length = i + 1, Group = i < 2 ? "A" : "B" })];
    private static string Numbers(IEnumerable<Wire> wires) => string.Join(",", wires.Select(w => w.Number));

    private static void Select(UiTable table, int row, int column = 1, int height = 1)
    {
        table.UnselectAllCells();
        for (var r = 0; r < height; r++) table.SelectedCells.Add(new DataGridCellInfo(table.Items[row + r], table.Columns[column]));
        table.CurrentCell = table.SelectedCells[0];
    }

    [Fact]
    public void Rows_are_inserted_beside_the_selected_ones_and_taken_back() => Wpf.Run(window =>
    {
        var rows = Wires("W1", "W2", "W3");
        var table = Show(window, rows);
        Select(table, 1);
        var result = table.InsertRows(2);
        Assert.Equal((TableEditKind.InsertRows, 2), (result.Kind, result.AddedRows.Count));
        Assert.Equal("W1,,,W2,W3", Numbers(rows));
        Assert.Same(rows[1], table.CurrentCell.Item);
        Wpf.Settle();
        Assert.Contains("2 rows added", table.StatusText);
        table.Undo();
        Assert.Equal("W1,W2,W3", Numbers(rows));
        table.Redo();
        Assert.Equal("W1,,,W2,W3", Numbers(rows));
        table.Undo();
        Select(table, 2);
        table.InsertRows(below: true);
        Assert.Equal("W1,W2,W3,", Numbers(rows));
        Assert.Throws<ArgumentOutOfRangeException>(() => table.InsertRows(0));
    });

    [Fact]
    public void Copies_have_what_the_columns_show_and_not_the_id() => Wpf.Run(window =>
    {
        var rows = Wires("W1", "W2", "W3");
        rows[0].Notes.Add("x");
        var table = Show(window, rows);
        Select(table, 0, height: 2);
        table.DuplicateRows();
        Assert.Equal("W1,W2,W1,W2,W3", Numbers(rows));
        Assert.Equal((2.0, "A"), (rows[3].Length, rows[3].Group));
        Assert.Equal(5, rows.Select(r => r.Id).Distinct().Count());
        Assert.Empty(rows[2].Notes);
        table.Undo();
        table.CopyRow = row => new Wire { Number = ((Wire)row).Number + "'", Notes = [.. ((Wire)row).Notes] };
        Select(table, 0);
        table.DuplicateRows();
        Assert.Equal("W1,W1',W2,W3", Numbers(rows));
        Assert.Equal(["x"], rows[1].Notes);
    });

    [Fact]
    public void Rows_with_a_selected_cell_are_deleted_and_come_back_to_their_places() => Wpf.Run(window =>
    {
        var rows = Wires("W1", "W2", "W3", "W4");
        var before = rows.ToList();
        var table = Show(window, rows);
        Select(table, 1, height: 2);
        Assert.Equal(2, table.DeleteRows().RemovedRows.Count);
        Assert.Equal("W1,W4", Numbers(rows));
        Assert.Same(rows[1], table.CurrentCell.Item);
        table.Undo();
        Assert.Equal(before, rows);
        table.CanUserDeleteRows = false;
        Assert.False(table.CanDeleteRows);
        Assert.False(table.DeleteRows().HasChanges);
    });

    [Fact]
    public void An_inserted_row_belongs_to_the_group_beside_it_and_a_filter_that_hides_it_is_named() => Wpf.Run(window =>
    {
        var rows = Wires("W1", "W2", "W3");
        var table = Show(window, rows);
        table.GroupBy = "Group";
        Select(table, 2);
        table.InsertRows();
        Assert.Equal("B", rows[2].Group);
        table.SearchText = "W3";
        Select(table, 0);
        table.InsertRows();
        Assert.Equal(5, rows.Count);
        Wpf.Settle();
        Assert.Contains("the filter hides all of them", table.StatusText);
    });

    [Fact]
    public void The_app_can_make_the_rows_and_refuse_them() => Wpf.Run(window =>
    {
        var rows = new ObservableCollection<Fixed> { new("a") };
        var table = Show(window, rows);
        Assert.Throws<InvalidOperationException>(() => table.InsertRows());
        table.AddingNewItem += (_, e) => e.NewItem = new Fixed("made");
        table.InsertRows();
        Assert.Equal(2, rows.Count);
        Assert.Contains(rows, r => r.Number == "made");
        table.AllowInsertRows = false;
        Assert.False(table.InsertRows().HasChanges);
        table.AllowInsertRows = true;
        table.IsReadOnly = true;
        Assert.False(table.CanInsertRows);
        Assert.False(table.CanDeleteRows);
    });

    [Fact]
    public void A_data_table_gets_its_rows_at_the_end() => Wpf.Run(window =>
    {
        var data = new DataTable();
        foreach (var name in new[] { "Id", "Number", "Group" }) data.Columns.Add(name);
        data.Columns.Add("Length", typeof(double));
        data.Rows.Add("1", "W1", "A", 2.5);
        data.Rows.Add("2", "W2", "A", 3);
        var table = Show(window, data.DefaultView);
        Select(table, 0);
        table.DuplicateRows();
        Assert.Equal(["W1", "W2", "W1"], data.Rows.Cast<DataRow>().Select(r => (string)r["Number"]));
        Assert.Equal((2.5, true), (data.Rows[2]["Length"], data.Rows[2].IsNull("Id")));
        Select(table, 0);
        table.DeleteRows();
        Assert.Equal(["W2", "W1"], data.Rows.Cast<DataRow>().Where(r => r.RowState != DataRowState.Deleted).Select(r => (string)r["Number"]));
    });

    [Fact]
    public void The_commands_work_in_the_cells_and_a_tree_has_none() => Wpf.Run(window =>
    {
        var rows = Wires("W1", "W2", "W3");
        var table = Show(window, rows);
        Select(table, 0, height: 2);
        UiTable.InsertRowsCommand.Execute(null, table);
        Assert.Equal(",,W1,W2,W3", Numbers(rows));
        UiTable.DeleteRowsCommand.Execute(null, table);
        Assert.Equal(",W1,W2,W3", Numbers(rows));
        UiTable.DuplicateRowsCommand.Execute(null, table);
        Assert.Equal(5, rows.Count);
        table.AllowBlockEdit = false;
        Assert.False(UiTable.InsertRowsCommand.CanExecute(null, table));

        var tree = new UiTreeList { Roots = Wires("W1"), AllowInsertRows = true, AllowBlockEdit = true };
        window.Content = tree;
        Wpf.Settle();
        Assert.False(tree.CanInsertRows);
        Assert.False(tree.CanDeleteRows);
    });
}
