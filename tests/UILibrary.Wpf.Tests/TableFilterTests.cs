using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Tests;

public class TableFilterTests
{
    public class Part
    {
        public string Name { get; set; } = "";
        public string? Maker { get; set; }
        public decimal? Price { get; set; }
        public DateTime Added { get; set; }
        public bool Stocked { get; set; }
    }

    private static UiTable Create() => new()
    {
        AutoGenerateColumns = false, CanUserAddRows = false,
        Columns =
        {
            new DataGridTextColumn { Header = "Part", Binding = new Binding("Name") },
            new DataGridTextColumn { Header = "Made by", Binding = new Binding("Maker") },
            new UiNumberColumn { Header = "Price", Binding = new Binding("Price") { StringFormat = "C2" } },
            new UiDateColumn { Header = "Added", Binding = new Binding("Added") },
            new UiToggleColumn { Header = "Stocked", Binding = new Binding("Stocked") },
        },
    };

    private static ObservableCollection<Part> Parts() =>
    [
        new() { Name = "Relay", Maker = "Finder", Price = 9.5m, Added = new(2026, 1, 5, 14, 30, 0), Stocked = true },
        new() { Name = "Contactor", Maker = "Schneider", Price = 100, Added = new(2026, 2, 1) },
        new() { Name = "Fuse", Maker = " ", Price = null, Added = new(2026, 3, 1) },
        new() { Name = "Relay base", Maker = null, Price = 20, Added = new(2026, 3, 2), Stocked = true },
    ];

    private static UiTable Show(Window window)
    {
        var table = Create();
        table.ItemsSource = Parts();
        window.Content = table;
        Wpf.Settle();
        return table;
    }

    private static string Names(UiTable table) => string.Join(",", table.Items.Cast<Part>().Select(p => p.Name));

    [Fact]
    public void Conditions_compare_by_what_the_column_holds() => Wpf.Run(window =>
    {
        var table = Show(window);
        void Check(int column, FilterOperator by, object? value, object? second, string expected)
        {
            table.ClearFilters();
            table.SetColumnFilter(table.Columns[column], by, value, second);
            Assert.Equal(expected, Names(table));
        }
        Check(0, FilterOperator.Contains, "RELAY", null, "Relay,Relay base");
        Check(0, FilterOperator.DoesNotContain, "a", null, "Fuse");
        Check(0, FilterOperator.StartsWith, "con", null, "Contactor");
        Check(0, FilterOperator.EndsWith, "y", null, "Relay");
        Check(0, FilterOperator.Equals, "relay", null, "Relay");
        Check(0, FilterOperator.Greater, "Fuse", null, "Relay,Relay base");
        Check(1, FilterOperator.Blank, null, null, "Fuse,Relay base");
        Check(1, FilterOperator.NotBlank, null, null, "Relay,Contactor");
        Check(1, FilterOperator.NotEquals, "Finder", null, "Contactor,Fuse,Relay base");
        Check(2, FilterOperator.Greater, 9.5, null, "Contactor,Relay base");
        Check(2, FilterOperator.LessOrEqual, "$20", null, "Relay,Relay base");
        Check(2, FilterOperator.Between, 9.5m, 20, "Relay,Relay base");
        Check(2, FilterOperator.Equals, 100, null, "Contactor");
        Check(2, FilterOperator.Less, "x", null, "");
        Check(2, FilterOperator.Blank, null, null, "Fuse");
        Check(3, FilterOperator.Equals, new DateTime(2026, 1, 5), null, "Relay");
        Check(3, FilterOperator.LessOrEqual, "1/5/2026", null, "Relay");
        Check(3, FilterOperator.Between, new DateOnly(2026, 2, 1), new DateTime(2026, 3, 1), "Contactor,Fuse");
        Check(4, FilterOperator.Equals, true, null, "Relay,Relay base");
    });

    [Fact]
    public void Rules_nest_and_leave_out_unknown_columns() => Wpf.Run(window =>
    {
        var table = Show(window);
        table.AdvancedFilter = FilterGroup.Any(
            new FilterCondition("Price", FilterOperator.Greater, 50),
            FilterGroup.All(new FilterCondition("Name", FilterOperator.StartsWith, "relay"), new FilterCondition("Maker", FilterOperator.Blank)),
            new FilterCondition("Gone", FilterOperator.Blank));
        Assert.Equal("Contactor,Relay base", Names(table));
        Assert.True(table.IsFiltered);
        table.SearchText = "base";
        Assert.Equal("Relay base", Names(table));
        table.ClearFilters();
        Assert.Equal(4, table.Items.Count);
        Assert.Null(table.AdvancedFilter);
        table.AdvancedFilter = FilterGroup.All(new FilterCondition("Gone", FilterOperator.Blank));
        Assert.Equal(4, table.Items.Count);
    });

    [Fact]
    public void The_drop_down_sets_a_condition_and_shows_it_again() => Wpf.Run(window =>
    {
        var table = Show(window);
        var header = Wpf.Descendants(table).OfType<DataGridColumnHeader>().First(h => h.Column == table.Columns[2]);
        var popup = (Popup)table.Template.FindName("PART_FilterPopup", table);
        var panel = (UiTableFilterPanel)popup.Child;
        void Open()
        {
            UiTable.OpenFilterCommand.Execute(header, table);
            Wpf.Settle();
        }
        Open();
        var choice = Wpf.Descendants(panel).OfType<ComboBox>().First();
        Assert.Equal("Any value", choice.SelectedItem.ToString());
        choice.SelectedItem = choice.Items.Cast<object>().First(i => i.ToString() == "at least");
        Wpf.Settle();
        var field = Wpf.Descendants(panel).OfType<UiTextField>().First(f => f.IsVisible);
        field.Text = "many";
        panel.Apply();
        Assert.Equal(4, table.Items.Count);
        Assert.NotNull(field.ErrorText);
        field.Text = "20";
        panel.Apply();
        Assert.Equal("Contactor,Relay base", Names(table));
        Assert.True(UiColumn.GetIsFiltered(table.Columns[2]));
        Assert.Equal(20m, table.GetColumnCondition(table.Columns[2])!.Value);
        Open();
        Assert.Equal("at least", Wpf.Descendants(panel).OfType<ComboBox>().First().SelectedItem.ToString());
        table.SetColumnFilter(table.Columns[2], null);
        Assert.Equal(4, table.Items.Count);
        popup.IsOpen = false;
    });

    [Fact]
    public void The_builder_shows_the_filter_and_makes_one() => Wpf.Run(window =>
    {
        var table = Create();
        table.ItemsSource = Parts();
        var builder = new UiFilterBuilder { Table = table };
        window.Content = new DockPanel { Children = { builder, table } };
        Wpf.Settle();
        Assert.Null(builder.Filter); // the empty rule to start with
        Button Find(string name) => Wpf.Descendants(builder).OfType<Button>().First(b => (b.Content as string ?? b.ToolTip as string) == name);
        var boxes = Wpf.Descendants(builder).OfType<ComboBox>().ToList();
        Assert.Equal(["Part", "Made by", "Price", "Added", "Stocked"], boxes[1].Items.Cast<object>().Select(i => i.ToString()));
        Wpf.Descendants(builder).OfType<UiTextField>().First(f => f.IsVisible).Text = "relay";
        Find("Add rule").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Wpf.Settle();
        boxes = [.. Wpf.Descendants(builder).OfType<ComboBox>()];
        boxes[3].SelectedIndex = 4;
        Wpf.Settle();
        Assert.True(builder.Apply());
        var expected = FilterGroup.All(new FilterCondition("Name", FilterOperator.Contains, "relay"), new FilterCondition("Stocked", FilterOperator.Equals, true));
        Assert.Equal(expected, table.AdvancedFilter);
        Assert.Equal("Relay,Relay base", Names(table));
        table.AdvancedFilter = FilterGroup.Any(new FilterCondition("Price", FilterOperator.Between, 1m, 10m), expected);
        Assert.Equal(table.AdvancedFilter, builder.Filter);
        table.ClearFilters();
        Assert.Null(builder.Filter);
    });

    [Fact]
    public void A_layout_comes_back_in_another_table() => Wpf.Run(window =>
    {
        var table = Show(window);
        table.Columns[2].DisplayIndex = 0;
        table.Columns[0].Width = new DataGridLength(222);
        table.Columns[1].Width = new DataGridLength(2, DataGridLengthUnitType.Star);
        table.Columns[3].Visibility = Visibility.Collapsed;
        table.SortBy(table.Columns[0], ListSortDirection.Descending);
        table.GroupBy = "Stocked";
        table.SetColumnFilter(table.Columns[0], ["Relay", "Relay base", "Fuse"]);
        table.SetColumnFilter(table.Columns[2], FilterOperator.LessOrEqual, 20.5);
        table.AdvancedFilter = FilterGroup.Any(new FilterCondition("Added", FilterOperator.Greater, new DateTime(2026, 1, 1)), FilterGroup.All(new FilterCondition("Stocked", FilterOperator.Equals, true)));
        var json = table.SaveLayout();

        // Before the rows come, as when an app starts.
        var other = Create();
        other.LoadLayout(json);
        other.ItemsSource = Parts();
        window.Content = other;
        Wpf.Settle();
        Assert.Equal(["Price", "Part", "Made by", "Added", "Stocked"], other.Columns.OrderBy(c => c.DisplayIndex).Select(c => c.Header));
        Assert.Equal((222, DataGridLengthUnitType.Star), (other.Columns[0].Width.Value, other.Columns[1].Width.UnitType));
        Assert.Equal(Visibility.Collapsed, other.Columns[3].Visibility);
        Assert.Equal(ListSortDirection.Descending, other.Columns[0].SortDirection);
        Assert.Equal("Stocked", other.GroupBy);
        Assert.Equal("Relay base,Relay", Names(other));
        Assert.Equal(json, other.SaveLayout());
        other.ResetLayout();
        Assert.Equal("Relay,Contactor,Fuse,Relay base", Names(other));
        Assert.Equal("Part", other.Columns.OrderBy(c => c.DisplayIndex).First().Header);
        Assert.Null(other.GroupBy);
    });

    [Fact]
    public void Views_have_names_and_are_saved_with_the_layout() => Wpf.Run(window =>
    {
        var table = Show(window);
        var changes = 0;
        table.ViewsChanged += (_, _) => changes++;
        table.SetColumnFilter(table.Columns[1], FilterOperator.Blank);
        table.SaveView(" No maker ");
        table.ResetLayout();
        Assert.Equal(4, table.Items.Count);
        Assert.Null(table.CurrentView);
        table.Columns[2].Visibility = Visibility.Collapsed;
        table.SaveView("Short");
        Assert.True(table.ShowView("no MAKER"));
        Assert.Equal(("No maker", "Fuse,Relay base", Visibility.Visible), (table.CurrentView, Names(table), table.Columns[2].Visibility));
        var other = Create();
        other.LoadLayout(table.SaveLayout());
        Assert.Equal(["No maker", "Short"], other.ViewNames);
        Assert.Equal("No maker", other.CurrentView);
        Assert.True(table.DeleteView("No maker"));
        Assert.False(table.ShowView("No maker"));
        Assert.Null(table.CurrentView);
        Assert.Equal(3, changes);
    });

    [Fact]
    public void Layouts_survive_other_columns_and_edited_files() => Wpf.Run(window =>
    {
        var table = Show(window);
        var before = table.SaveLayout();
        foreach (var bad in new[] { "", "x", "null", "{}", "[]", """{"version":2,"layout":{}}""" }) Assert.Throws<InvalidDataException>(() => table.LoadLayout(bad));
        Assert.Equal(before, table.SaveLayout());
        table.LoadLayout("""
            {"version":1,"view":"none","views":[null,{"name":""}],"layout":{
              "columns":[null,{"id":"Gone"},{"id":"Price","width":-5,"unit":"what"},{"id":"Name","width":1e99},{"id":"Name"},{"id":"Maker","hidden":true}],
              "sort":[{"path":"Nothing"},null,{"path":"Name"}],"group":["Nothing",null],
              "filter":{"match":"any","rules":[null,{"column":"Name","is":"what"},{"column":"Name","is":"contains","value":"relay"}]}}}
            """);
        Wpf.Settle();
        // The file does not have the dates and the stock, so they stay after the column they follow.
        Assert.Equal(["Price", "Added", "Stocked", "Part", "Made by"], table.Columns.OrderBy(c => c.DisplayIndex).Select(c => c.Header));
        Assert.Equal("Relay,Relay base", Names(table));
        Assert.Null(table.GroupBy);
        Assert.Single(table.Columns, c => c.SortDirection is not null);
        table.LoadLayout("""{"version":1,"layout":{"columns":[{"id":"Name","hidden":true},{"id":"Maker","hidden":true},{"id":"Price","hidden":true},{"id":"Added","hidden":true},{"id":"Stocked","hidden":true}]}}""");
        Assert.Single(table.Columns, c => c.Visibility == Visibility.Visible);
    });

    [Fact]
    public void Layouts_work_with_generated_columns_and_trees() => Wpf.Run(window =>
    {
        var table = new UiTable { CanUserAddRows = false };
        table.LoadLayout("""{"version":1,"layout":{"columns":[{"id":"Price"},{"id":"Name","hidden":true}],"sort":[{"path":"Price","descending":true}]}}""");
        table.ItemsSource = Parts();
        window.Content = table;
        Wpf.Settle();
        Assert.Equal("Price", table.Columns.OrderBy(c => c.DisplayIndex).First().Header);
        Assert.Equal("Contactor,Relay base,Relay,Fuse", Names(table));

        var tree = new UiTreeList { Roots = Parts(), Columns = { new DataGridTextColumn { Header = "Part", Binding = new Binding("Name") }, new DataGridTextColumn { Header = "Made by", Binding = new Binding("Maker") } } };
        window.Content = tree;
        Wpf.Settle();
        tree.SortBy(tree.Columns[0], ListSortDirection.Descending);
        tree.SaveView("Down");
        tree.ResetLayout();
        Assert.Equal("Relay,Contactor,Fuse,Relay base", Names(tree));
        tree.ShowView("Down");
        Assert.Equal("Relay base,Relay,Fuse,Contactor", Names(tree));
    });
}
