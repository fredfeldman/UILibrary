using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Tests;

public class TableSortTests
{
    public enum Level { Low, Medium, High }

    public class Item
    {
        public string Name { get; set; } = "";
        public string Group { get; set; } = "";
        public int Key { get; set; }
        public Level Level { get; set; }
    }

    public sealed record Choice(int Id, string Text);

    private static Item[] Items(params string[] names) => [.. names.Select(n => new Item { Name = n })];
    private static string Names(UiTable table) => string.Join(",", table.Items.OfType<Item>().Select(i => i.Name));

    private static UiTable Show(Window window, System.Collections.IEnumerable rows, params DataGridColumn[] columns)
    {
        var table = new UiTable { AutoGenerateColumns = false, CanUserAddRows = false, ItemsSource = rows };
        foreach (var column in columns) table.Columns.Add(column);
        window.Content = table;
        window.Show();
        Wpf.Settle();
        return table;
    }

    private static DataGridTextColumn Text(string path) => new() { Header = path, Binding = new Binding(path) };

    [Fact]
    public void Numbers_in_a_text_count_as_numbers() => Wpf.Run(window =>
    {
        var table = Show(window, new ObservableCollection<Item>(Items("W10", "W2", "X1:10", "W1", "X1:9", "w3", "W01", "")), Text("Name"));
        table.SortBy(table.Columns[0], ListSortDirection.Ascending);
        Assert.Equal(",W1,W01,W2,w3,W10,X1:9,X1:10", Names(table).Replace("W01,W1,", "W1,W01,"));
        table.SortBy(table.Columns[0], ListSortDirection.Descending);
        Assert.StartsWith("X1:10,X1:9,W10,w3,W2", Names(table));
        table.SortBy(table.Columns[0], null);
        Assert.Equal("W10,W2,X1:10,W1,X1:9,w3,W01,", Names(table));
    });

    [Fact]
    public void The_list_of_filter_values_has_the_same_order() => Wpf.Run(window =>
    {
        var table = Show(window, Items("W10", "W2", "W1"), Text("Name"));
        Assert.Equal(["W1", "W2", "W10"], table.GetFilterValues(table.Columns[0]).Select(v => v.Text));
    });

    [Fact]
    public void A_new_row_goes_to_its_place_and_an_app_may_still_sort_itself() => Wpf.Run(window =>
    {
        var rows = new ObservableCollection<Item>(Items("W10", "W2"));
        var table = Show(window, rows, Text("Name"));
        table.SortBy(table.Columns[0], ListSortDirection.Ascending);
        rows.Add(new Item { Name = "W3" });
        Assert.Equal("W2,W3,W10", Names(table));
        Assert.False(table.CanMoveRows);
        table.Items.SortDescriptions.Add(new SortDescription("Name", ListSortDirection.Ascending));
        Assert.Equal("W10,W2,W3", Names(table));
    });

    [Fact]
    public void A_header_sorts_by_one_column_or_by_several() => Wpf.Run(window =>
    {
        Item[] rows = [new() { Name = "W10", Group = "B" }, new() { Name = "W9", Group = "B" }, new() { Name = "W1", Group = "A" }];
        var table = Show(window, rows, Text("Name"), Text("Group"));
        table.SortByHeader(table.Columns[1], add: false);
        table.SortByHeader(table.Columns[0], add: true);
        Assert.Equal("W1,W9,W10", Names(table));
        table.SortByHeader(table.Columns[0], add: true);
        Assert.Equal("W1,W10,W9", Names(table));
        Assert.Equal((ListSortDirection.Descending, ListSortDirection.Ascending), (table.Columns[0].SortDirection, table.Columns[1].SortDirection));
        var layout = table.SaveLayout();
        table.SortByHeader(table.Columns[0], add: false);
        Assert.Null(table.Columns[1].SortDirection);
        Assert.Equal("W1,W9,W10", Names(table));
        table.LoadLayout(layout);
        Assert.Equal("W1,W10,W9", Names(table));
    });

    [Fact]
    public void Groups_stay_together_and_have_an_order_when_rows_are_sorted() => Wpf.Run(window =>
    {
        Item[] rows = [new() { Name = "W1", Group = "P10" }, new() { Name = "W3", Group = "P2" }, new() { Name = "W2", Group = "P10" }];
        var table = Show(window, rows, Text("Name"), Text("Group"));
        table.SortBy(table.Columns[0], ListSortDirection.Descending);
        table.GroupBy = "Group";
        Assert.Equal("W3,W2,W1", Names(table));
        Assert.Equal(["P2", "P10"], table.Items.Groups!.Cast<CollectionViewGroup>().Select(g => g.Name));
        table.SortBy(table.Columns[1], ListSortDirection.Descending);
        Assert.Equal(["P10", "P2"], table.Items.Groups!.Cast<CollectionViewGroup>().Select(g => g.Name));
    });

    [Fact]
    public void A_choice_is_sorted_by_its_text_and_an_enum_by_its_values() => Wpf.Run(window =>
    {
        Item[] rows = [new() { Name = "a", Key = 1, Level = Level.High }, new() { Name = "b", Key = 2, Level = Level.Low }, new() { Name = "c", Key = 3, Level = Level.Medium }];
        Choice[] choices = [new(1, "Size 10"), new(2, "Size 4"), new(3, "Any")];
        var table = Show(window, rows,
            new UiComboColumn { Header = "Key", Binding = new Binding("Key"), ItemsSource = choices, DisplayMemberPath = "Text", SelectedValuePath = "Id" },
            new DataGridComboBoxColumn { Header = "Plain", SelectedValueBinding = new Binding("Key"), ItemsSource = choices, DisplayMemberPath = "Text", SelectedValuePath = "Id" },
            new UiComboColumn { Header = "Level", Binding = new Binding("Level") });
        foreach (var column in table.Columns.Take(2))
        {
            table.SortBy(column, ListSortDirection.Ascending);
            Assert.Equal("c,b,a", Names(table));
        }
        Assert.Equal(["Any", "Size 4", "Size 10"], table.GetFilterValues(table.Columns[0]).Select(v => v.Text));
        table.SortBy(table.Columns[2], ListSortDirection.Ascending);
        Assert.Equal("b,c,a", Names(table));
    });

    [Fact]
    public void A_data_table_sorts_as_before_and_a_tree_in_the_new_order() => Wpf.Run(window =>
    {
        var data = new DataTable();
        data.Columns.Add("Name");
        foreach (var name in new[] { "W2", "W10", "W1" }) data.Rows.Add(name);
        var table = Show(window, data.DefaultView, Text("Name"));
        table.SortBy(table.Columns[0], ListSortDirection.Ascending);
        Assert.Equal(["W1", "W10", "W2"], table.Items.OfType<DataRowView>().Select(r => (string)r["Name"]));

        var tree = new UiTreeList { AutoGenerateColumns = false, Roots = Items("W10", "W2", "W1") };
        tree.Columns.Add(Text("Name"));
        window.Content = tree;
        Wpf.Settle();
        tree.SortBy(tree.Columns[0], ListSortDirection.Ascending);
        Assert.Equal("W1,W2,W10", Names(tree));
    });
}
