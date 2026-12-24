using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Tests;

public class TableTests
{
    [Fact]
    public void A_table_printed_without_a_window_shows_totals_and_right_aligned_headers() => Wpf.Run(window =>
    {
        var table = new UiTable { AutoGenerateColumns = false, CanUserAddRows = false };
        var column = new UiNumberColumn { Header = "Amount", Width = 200, Binding = new System.Windows.Data.Binding("Length") };
        UiColumn.SetSummary(column, SummaryKind.Sum);
        table.Columns.Add(column);
        table.ItemsSource = new[] { "a", "bb", "ccc" };
        var page = new Border { Child = table };
        UILibrary.Wpf.Theming.ThemeManager.Apply(page, UILibrary.Wpf.Theming.ThemeManager.Print);
        // On purpose without letting queued work run.
        page.Measure(new Size(400, 300));
        page.Arrange(new Rect(0, 0, 400, 300));
        page.UpdateLayout();
        var row = Wpf.Descendants(page).OfType<UiTableSummaryRow>().Single();
        var total = Assert.IsType<TextBlock>(Assert.Single(row.Children));
        Assert.Contains("6", new System.Windows.Documents.TextRange(total.ContentStart, total.ContentEnd).Text);
        Assert.True(total.ActualWidth > 0 && row.ActualHeight > 0);
        var header = Wpf.Descendants(page).OfType<System.Windows.Controls.Primitives.DataGridColumnHeader>().Single(h => h.Column == column);
        Assert.Equal(HorizontalAlignment.Right, UiColumn.GetAlignment(header));
    });

    public class Row
    {
        public string Name { get; set; } = "";
        public string? City { get; set; }
        public decimal Amount { get; set; }
    }

    private static (UiTable Table, ObservableCollection<Row> Rows) Show(Window window)
    {
        var rows = new ObservableCollection<Row>
        {
            new() { Name = "Ada", City = "London", Amount = 100 },
            new() { Name = "Bo", City = "Paris", Amount = 250.5m },
            new() { Name = "Cy", City = "London", Amount = 50 },
            new() { Name = "Di", City = null, Amount = 1000 },
        };
        var amount = new UiNumberColumn { Header = "Amount", Binding = new Binding("Amount") { StringFormat = "C2" } };
        UiColumn.SetSummary(amount, SummaryKind.Sum);
        var table = new UiTable
        {
            AutoGenerateColumns = false, CanUserAddRows = false, ItemsSource = rows,
            Columns =
            {
                new DataGridTextColumn { Header = "Name", Binding = new Binding("Name") },
                new DataGridTextColumn { Header = "City", Binding = new Binding("City") },
                amount,
            },
        };
        window.Content = table;
        Wpf.Settle();
        return (table, rows);
    }

    private static string[] Names(UiTable table) => table.Items.Cast<Row>().Select(r => r.Name).ToArray();

    [Fact]
    public void Search_matches_displayed_text_across_columns() => Wpf.Run(window =>
    {
        var (table, _) = Show(window);
        table.SearchText = "lon ada";
        Assert.Equal(["Ada"], Names(table));
        table.SearchText = "$1,000";
        Assert.Equal(["Di"], Names(table));
        table.ClearFilters();
        Assert.Equal(4, table.Items.Count);
        Assert.False(table.IsFiltered);
    });

    [Fact]
    public void Column_filters_combine_and_offer_values_left_by_the_others() => Wpf.Run(window =>
    {
        var (table, _) = Show(window);
        table.SetColumnFilter(table.Columns[1], ["London"]);
        Assert.Equal(["Ada", "Cy"], Names(table));
        Assert.True(UiColumn.GetIsFiltered(table.Columns[1]));
        Assert.Equal(["Ada", "Cy"], table.GetFilterValues(table.Columns[0]).Select(v => v.Text));
        var cities = table.GetFilterValues(table.Columns[1]);
        Assert.Equal(["(Blank)", "London", "Paris"], cities.Select(v => v.Display));
        Assert.Equal([false, true, false], cities.Select(v => v.IsSelected));
        table.RowFilter = row => ((Row)row).Amount > 60;
        Assert.Equal(["Ada"], Names(table));
    });

    [Fact]
    public void Summaries_and_status_follow_filters_and_added_rows() => Wpf.Run(window =>
    {
        var (table, rows) = Show(window);
        Assert.Equal("$1,400.50", table.Summaries.Single().Text);
        Assert.Equal("4 rows", table.StatusText);
        table.SetColumnFilter(table.Columns[1], ["London"]);
        Wpf.Settle();
        Assert.Equal("$150.00", table.Summaries.Single().Text);
        Assert.Equal("2 of 4 rows", table.StatusText);
        rows.Add(new Row { Name = "Ed", City = "London", Amount = 1 });
        Wpf.Settle();
        Assert.Equal("$151.00", table.Summaries.Single().Text);
    });

    [Fact]
    public void Existing_view_filter_is_kept_and_given_back() => Wpf.Run(window =>
    {
        var rows = new List<Row> { new() { Name = "Ada" }, new() { Name = "Adam" }, new() { Name = "Bo" } };
        var view = new ListCollectionView(rows) { Filter = r => ((Row)r).Name.StartsWith('A') };
        var original = view.Filter;
        var table = new UiTable { ItemsSource = view, CanUserAddRows = false };
        window.Content = table;
        Wpf.Settle();
        table.SearchText = "adam";
        Assert.Single(table.Items);
        table.ItemsSource = null;
        Assert.Equal(original, view.Filter);
    });

    [Fact]
    public void Headers_follow_their_column_after_reordering() => Wpf.Run(window =>
    {
        var (table, _) = Show(window);
        UiColumn.SetAllowFilter(table.Columns[0], false);
        table.AllowFiltering = false;
        table.AllowFiltering = true;
        table.SetColumnFilter(table.Columns[1], ["London"]);
        void Check()
        {
            var headers = Wpf.Descendants(table).OfType<DataGridColumnHeader>().Where(h => h.Column is not null).ToList();
            Assert.Equal(3, headers.Count);
            foreach (var header in headers)
            {
                Assert.Equal(UiColumn.GetAlignment(header.Column), UiColumn.GetAlignment(header));
                Assert.Equal(UiColumn.GetCanFilter(header.Column), UiColumn.GetCanFilter(header));
                Assert.Equal(UiColumn.GetIsFiltered(header.Column), UiColumn.GetIsFiltered(header));
            }
        }
        Check();
        table.Columns[2].DisplayIndex = 0;
        Wpf.Settle();
        Check();
    });

    [Fact]
    public void Grouping_and_sorting() => Wpf.Run(window =>
    {
        var (table, _) = Show(window);
        table.GroupBy = "City";
        Wpf.Settle();
        Assert.Equal(3, table.Items.Groups.Count);
        table.GroupBy = null;
        Assert.Null(table.Items.Groups);
        table.SortBy(table.Columns[2], ListSortDirection.Descending);
        Assert.Equal(["Di", "Bo", "Ada", "Cy"], Names(table));
    });

    [Fact]
    public void Filtering_during_an_edit_does_not_throw() => Wpf.Run(window =>
    {
        var (table, _) = Show(window);
        table.CurrentCell = new DataGridCellInfo(table.Items[0], table.Columns[2]);
        Assert.True(table.BeginEdit());
        var editor = Assert.IsType<TextBox>(table.Columns[2].GetCellContent(table.Items[0]));
        Assert.Equal("100", editor.Text); // no currency format while editing
        table.SearchText = "bo";
        Assert.Equal(["Bo"], Names(table));
    });

    [Fact]
    public void Data_tables_display_with_filtering_turned_off() => Wpf.Run(window =>
    {
        var data = new DataTable();
        data.Columns.Add("Name", typeof(string));
        data.Rows.Add("Ada");
        var table = new UiTable { ItemsSource = data.DefaultView, CanUserAddRows = false };
        window.Content = table;
        Wpf.Settle();
        Assert.Single(table.Items);
        Assert.False(UiColumn.GetCanFilter(table.Columns[0]));
        table.SearchText = "x"; // ignored: the view cannot filter
        Assert.Single(table.Items);
    });

    [Fact]
    public void Filter_panel_applies_only_values_matching_its_search() => Wpf.Run(window =>
    {
        var panel = new UiTableFilterPanel();
        window.Content = panel;
        HashSet<string>? applied = null;
        var calls = 0;
        panel.Applied += (values, _) => { applied = values; calls++; };
        panel.Load([new("Ada", 1, true), new("Adam", 1, true), new("Bo", 1, true)], FilterValueKind.Text, null, System.Globalization.CultureInfo.CurrentCulture);
        panel.Apply();
        Assert.Null(applied);
        panel.SearchText = "ad";
        panel.Apply();
        Assert.Equal(["Ada", "Adam"], applied!.Order());
        panel.AllSelected = false;
        panel.Apply();
        Assert.Empty(applied!);
        Assert.Equal(3, calls);
    });

    [Fact]
    public void Selected_text_keeps_the_theme_color_also_without_the_focus() => Wpf.Run(window =>
    {
        foreach (var theme in new[] { UILibrary.Wpf.Theming.ThemeManager.ModernDark, UILibrary.Wpf.Theming.ThemeManager.ModernLight })
        {
            UILibrary.Wpf.Theming.ThemeManager.Apply(window, theme);
            var table = new UiTable { ItemsSource = new[] { new { Name = "a" }, new { Name = "b" } } };
            window.Content = table;
            Wpf.Settle();
            table.SelectedIndex = 0;
            Wpf.Settle();
            var cells = Wpf.Descendants(table).OfType<DataGridCell>().ToList();
            Assert.True(cells[0].IsSelected);
            Assert.Equal(((System.Windows.Media.SolidColorBrush)table.FindResource("Ui.Brush.Text")).Color, ((System.Windows.Media.SolidColorBrush)cells[0].Foreground).Color);
        }
    });
}
