using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using UILibrary.Wpf.Reports;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Tests;

public class TreeListTests
{
    public class Part(string name, decimal price = 0, params Part[] parts)
    {
        public string Name { get; set; } = name;
        public decimal Price { get; set; } = price;
        public ObservableCollection<Part> Parts { get; set; } = new(parts);
        public override string ToString() => Name;
    }

    private static Part[] Sample() =>
    [
        new("Pump", 1, new Part("Motor", 20, new Part("Bearing", 3), new Part("Axle", 4)), new Part("Housing", 10)),
        new("Fan", 2, new Part("Blade", 5)),
        new("Lamp", 6),
    ];

    private static UiTreeList Show(Window window, System.Collections.IEnumerable roots, int levels = 0)
    {
        var price = new UiNumberColumn { Header = "Price", Binding = new Binding("Price") };
        UiColumn.SetSummary(price, SummaryKind.Sum);
        var tree = new UiTreeList
        {
            Title = "Parts", ChildrenPath = "Parts", AutoExpandLevels = levels, Roots = roots,
            Columns = { new DataGridTextColumn { Header = "Name", Width = 300, Binding = new Binding("Name") }, price },
        };
        window.Content = tree;
        Wpf.Settle();
        return tree;
    }

    private static string Names(UiTreeList tree) => string.Join(" ", tree.Items.Cast<Part>().Select(p => p.Name));
    private static TreeExpander Expander(UiTreeList tree, Part part) =>
        Wpf.Descendants((DataGridRow)tree.ItemContainerGenerator.ContainerFromItem(part)).OfType<TreeExpander>().First();

    [Fact]
    public void Rows_open_and_close() => Wpf.Run(window =>
    {
        var parts = Sample();
        var tree = Show(window, parts);
        Assert.Equal("Pump Fan Lamp", Names(tree));
        tree.Expand(parts[0]);
        Assert.Equal("Pump Motor Housing Fan Lamp", Names(tree));
        tree.Expand(parts[0].Parts[0]);
        Assert.Equal("Pump Motor Bearing Axle Housing Fan Lamp", Names(tree));
        tree.Collapse(parts[0]);
        Assert.Equal("Pump Fan Lamp", Names(tree));
        tree.Expand(parts[0]);
        Assert.True(tree.IsExpanded(parts[0].Parts[0])); // stayed open inside
        tree.CollapseAll();
        Assert.Equal("Pump Fan Lamp", Names(tree));
        tree.ExpandAll();
        Assert.Equal(8, tree.Items.Count);
        Assert.Same(parts[0], tree.ParentOf(parts[0].Parts[1]));
        Assert.Null(tree.ParentOf(parts[0]));
    });

    [Fact]
    public void The_chevron_shows_only_where_there_is_something_below_and_opens_it() => Wpf.Run(window =>
    {
        var parts = Sample();
        var tree = Show(window, parts);
        Assert.Equal(Visibility.Hidden, Expander(tree, parts[2]).Visibility);
        var pump = Expander(tree, parts[0]);
        Assert.Equal((Visibility.Visible, false), (pump.Visibility, pump.IsChecked));
        ((System.Windows.Automation.Provider.IToggleProvider)new System.Windows.Automation.Peers.ToggleButtonAutomationPeer(pump)).Toggle();
        Wpf.Settle();
        Assert.True(pump.IsChecked);
        Assert.Equal(5, tree.Items.Count);
        Assert.True(Expander(tree, parts[0].Parts[0]).Margin.Left > pump.Margin.Left);
        // The other columns have none.
        var row = (DataGridRow)tree.ItemContainerGenerator.ContainerFromItem(parts[0]);
        Assert.Equal([Visibility.Visible, Visibility.Collapsed], Wpf.Descendants(row).OfType<TreeExpander>().Select(e => e.Visibility));
    });

    [Fact]
    public void Changes_of_the_collections_show() => Wpf.Run(window =>
    {
        var parts = new ObservableCollection<Part>(Sample());
        var tree = Show(window, parts, levels: 1);
        Assert.Equal("Pump Motor Housing Fan Blade Lamp", Names(tree));
        parts[2].Parts.Add(new Part("Bulb"));
        parts[1].Parts.Clear();
        parts.Insert(0, new Part("Valve", 0, new Part("Coil")));
        Wpf.Settle();
        Assert.Equal("Valve Coil Pump Motor Housing Fan Lamp Bulb", Names(tree)); // Lamp was open while it had nothing
        Assert.Equal(Visibility.Visible, Expander(tree, parts[3]).Visibility);
        Assert.Equal(Visibility.Hidden, Expander(tree, parts[2]).Visibility);
    });

    [Fact]
    public void A_moved_object_stays_open_whichever_list_changes_first() => Wpf.Run(window =>
    {
        var parts = new ObservableCollection<Part>(Sample());
        var tree = Show(window, parts);
        var motor = parts[0].Parts[0];
        tree.Expand(parts[0]);
        tree.Expand(parts[1]);
        tree.Expand(motor);
        parts[1].Parts.Add(motor);
        parts[0].Parts.Remove(motor);
        Wpf.Settle();
        Assert.Equal("Pump Housing Fan Blade Motor Bearing Axle Lamp", Names(tree));
        parts.Remove(parts[1]);
        Wpf.Settle();
        Assert.Equal("Pump Housing Lamp", Names(tree));
        motor.Parts.Add(new Part("Lost")); // no longer in the tree
        Wpf.Settle();
        Assert.Equal("Pump Housing Lamp", Names(tree));
    });

    [Fact]
    public void An_object_below_itself_does_not_hang() => Wpf.Run(window =>
    {
        var part = new Part("Loop");
        part.Parts.Add(new Part("Inner", 0, part));
        part.Parts.Add(part);
        var tree = Show(window, new[] { part });
        tree.ExpandAll();
        Assert.Equal("Loop Inner", Names(tree));
    });

    [Fact]
    public void Search_finds_rows_in_closed_ones_and_shows_what_is_above() => Wpf.Run(window =>
    {
        var parts = Sample();
        var tree = Show(window, parts);
        tree.SearchText = "axle";
        Assert.Equal("Pump Motor Axle", Names(tree));
        tree.RefreshSummaries();
        Assert.Equal("1 of 8 rows", tree.StatusText);
        Assert.Equal("4", tree.Summaries.Single().Text); // only what was found
        tree.Collapse(parts[0].Parts[0]);
        Assert.Equal("Pump Motor", Names(tree));
        tree.SearchText = "";
        Assert.Equal("Pump Fan Lamp", Names(tree)); // as before the search
        Assert.Contains(tree.GetFilterValues(tree.Columns[0]), v => v.Text == "Bearing");
        tree.SetColumnFilter(tree.Columns[0], ["Blade"]);
        Assert.Equal("Fan Blade", Names(tree));
    });

    [Fact]
    public void Totals_count_closed_rows() => Wpf.Run(window =>
    {
        var tree = Show(window, Sample());
        tree.RefreshSummaries();
        Assert.Equal(("51", "8 rows"), (tree.Summaries.Single().Text, tree.StatusText));
    });

    [Fact]
    public void Sorting_keeps_rows_under_their_parent() => Wpf.Run(window =>
    {
        var parts = Sample();
        var tree = Show(window, parts, levels: 9);
        tree.SortBy(tree.Columns[0], ListSortDirection.Ascending);
        Assert.Equal("Fan Blade Lamp Pump Housing Motor Axle Bearing", Names(tree));
        Wpf.Settle();
        var header = Wpf.Descendants(tree).OfType<DataGridColumnHeader>().First(h => h.Column == tree.Columns[0]);
        typeof(DataGridColumnHeader).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(header, null);
        Wpf.Settle();
        Assert.Equal(ListSortDirection.Descending, tree.Columns[0].SortDirection);
        Assert.Equal("Pump Motor Bearing Axle Housing Lamp Fan Blade", Names(tree));
        tree.SortBy(tree.Columns[0], null);
        Assert.Equal("Pump Motor Bearing Axle Housing Fan Blade Lamp", Names(tree));
    });

    [Fact]
    public void The_selection_survives_sorting_and_goes_to_the_row_that_closes_over_it() => Wpf.Run(window =>
    {
        var parts = Sample();
        var tree = Show(window, parts, levels: 9);
        var axle = parts[0].Parts[0].Parts[1];
        tree.SelectedItem = axle;
        tree.SortBy(tree.Columns[0], ListSortDirection.Descending);
        Assert.Same(axle, tree.SelectedItem);
        tree.Collapse(parts[0]);
        Assert.Same(parts[0], tree.SelectedItem);
        Assert.True(tree.Reveal(axle));
        Assert.Same(axle, tree.SelectedItem);
        Assert.False(tree.Reveal(new Part("Other")));
    });

    [Fact]
    public void Left_and_right_walk_the_tree() => Wpf.Run(window =>
    {
        var parts = Sample();
        var tree = Show(window, parts);
        bool Press(Part part, Key key) => tree.Navigate(tree.Find(part)!, key, tree.Columns[0]);
        Assert.True(Press(parts[0], Key.Right));
        Assert.True(tree.IsExpanded(parts[0]));
        Assert.False(Press(parts[0], Key.Right)); // on to the next cell
        Assert.True(Press(parts[0].Parts[1], Key.Left));
        Assert.Same(parts[0], tree.SelectedItem);
        Assert.True(Press(parts[0], Key.Left));
        Assert.False(tree.IsExpanded(parts[0]));
        Assert.False(Press(parts[0], Key.Left));
        Assert.False(Press(parts[2], Key.Right));
    });

    [Fact]
    public void Reload_reads_lists_that_do_not_tell_and_keeps_rows_open() => Wpf.Run(window =>
    {
        var list = new List<Part>(Sample());
        var tree = Show(window, list);
        tree.Expand(list[0]);
        list.RemoveAt(2);
        list[0].Parts = [new Part("Seal")]; // another collection
        tree.Reload();
        Assert.Equal("Pump Seal Fan", Names(tree));
        Wpf.Settle();
        tree.ChildrenSelector = item => item is Part { Name: "Fan" } fan ? fan.Parts : null;
        tree.Expand(list[1]);
        Assert.Equal("Pump Fan Blade", Names(tree));
        Wpf.Settle();
        Assert.True(Expander(tree, list[1]).IsChecked);
    });

    [Fact]
    public void Many_rows_open_at_once() => Wpf.Run(window =>
    {
        var part = new Part("Rail", 0, [.. Enumerable.Range(0, 5000).Select(i => new Part("Terminal " + i, 1))]);
        var tree = Show(window, new[] { part, new Part("End") });
        var resets = 0;
        ((System.Collections.Specialized.INotifyCollectionChanged)tree.Items).CollectionChanged += (_, _) => resets++;
        tree.CurrentCell = new DataGridCellInfo(part, tree.Columns[0]);
        tree.Expand(part);
        Assert.Equal((5002, 1), (tree.Items.Count, resets));
        Assert.Same(part, tree.CurrentCell.Item);
        Wpf.Settle();
        Assert.True(Wpf.Descendants(tree).OfType<DataGridRow>().Count() < 100);
    });

    [Fact]
    public void Items_source_and_new_rows_are_refused() => Wpf.Run(window =>
    {
        var tree = Show(window, Sample());
        Assert.Throws<InvalidOperationException>(() => tree.ItemsSource = Sample());
        var other = new UiTreeList { CanUserAddRows = true, CanUserDeleteRows = true };
        Assert.False(other.CanUserAddRows || other.CanUserDeleteRows);
    });

    [Fact]
    public void A_report_keeps_the_indent_and_the_totals_and_excel_has_spaces() => Wpf.Run(window =>
    {
        var parts = Sample();
        var tree = Show(window, parts);
        tree.Expand(parts[0]);
        var document = new UiReport { Title = "Parts" }.Add(tree).CreateDocument();
        var page = document.Pages[0].Child;
        page.UpdateLayout();
        var rows = Wpf.Descendants(page).OfType<DataGridRow>().ToList();
        Assert.Equal(5, rows.Count);
        double Indent(int row) => Wpf.Descendants(rows[row]).OfType<TextBlock>().First(t => t.Text == ((Part)rows[row].Item).Name).TransformToAncestor(rows[row]).Transform(new()).X;
        Assert.Equal(Indent(0) + 18, Indent(1), 0.5);
        Assert.Equal(Indent(0), Indent(3), 0.5);
        var total = Wpf.Descendants(page).OfType<UiTableSummaryRow>().Single();
        Assert.Contains("51", string.Concat(Wpf.Descendants(total).OfType<TextBlock>().Select(t => new System.Windows.Documents.TextRange(t.ContentStart, t.ContentEnd).Text)));

        Assert.Equal(["Pump", "   Motor", "   Housing", "Fan", "Lamp"], TableData.Read(tree, indent: true).Rows.Select(r => r[0]));
        using var csv = new MemoryStream();
        UiExport.WriteCsv(tree, csv);
        Assert.DoesNotContain("   Motor", System.Text.Encoding.UTF8.GetString(csv.ToArray()));
    });
}
