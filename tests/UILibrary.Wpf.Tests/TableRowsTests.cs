using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Reports;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Tests;

/// <summary>Formats, details, dragging, bands and comparing.</summary>
public class TableRowsTests
{
    public class Wire : INotifyPropertyChanged
    {
        private string _number = "";
        public string Number { get => _number; set { _number = value; Tell(); } }
        public string From { get; set; } = "";
        public string To { get; set; } = "";
        public double Length { get; set; }
        public ObservableCollection<Core> Cores { get; } = [];
        public event PropertyChangedEventHandler? PropertyChanged;
        private void Tell([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new(name));
    }

    public class Core
    {
        public string Color { get; set; } = "";
    }

    private static Wire New(string number, double length = 1, string from = "K1", string to = "X1") => new() { Number = number, Length = length, From = from, To = to };

    private static ObservableCollection<Wire> Wires(params string[] numbers) => new(numbers.Select((n, i) => New(n, i + 1)));

    private static T Fill<T>(T table) where T : UiTable
    {
        (table.AutoGenerateColumns, table.CanUserAddRows) = (false, false);
        table.Columns.Add(new DataGridTextColumn { Header = "Wire", Width = 100, Binding = new Binding("Number") });
        table.Columns.Add(new DataGridTextColumn { Header = "Device", Width = 100, Binding = new Binding("From") });
        table.Columns.Add(new DataGridTextColumn { Header = "Device", Width = 100, Binding = new Binding("To") });
        table.Columns.Add(new UiNumberColumn { Header = "Length", Width = 100, Binding = new Binding("Length") { StringFormat = "N1" } });
        return table;
    }

    private static UiTable Show(Window window, ObservableCollection<Wire> wires, params DataGridColumn[] first)
    {
        var table = new UiTable();
        foreach (var column in first) table.Columns.Add(column);
        Fill(table).ItemsSource = wires;
        window.Content = table;
        Wpf.Settle();
        return table;
    }

    private static DataGridRow RowOf(UiTable table, object item) => (DataGridRow)table.ItemContainerGenerator.ContainerFromItem(item);
    private static DataGridCell CellOf(UiTable table, object item, string path) =>
        (DataGridCell)table.Columns.First(c => c.SortMemberPath == path).GetCellContent(item).Parent;
    private static Tone ToneOf(DependencyObject d) => TableFormat.GetAppliedTone(d);
    private static string Numbers(IEnumerable<Wire> wires) => string.Join(",", wires.Select(w => w.Number));

    private static DependencyObject PrintedPage(UiTable table)
    {
        var page = new UiReport().Add(table).CreateDocument().Pages[0].Child;
        Wpf.Settle();
        return page;
    }

    // ---- Formats ----

    [Fact]
    public void Formats_color_cells_and_rows_and_follow_the_values() => Wpf.Run(window =>
    {
        var wires = Wires("W1", "", "W3");
        var table = Show(window, wires);
        table.Formats.Add(new TableFormat { Column = "Number", Operator = FilterOperator.Blank, Tone = Tone.Danger, ToolTip = "No number", IsBold = true });
        table.Formats.Add(new TableFormat { Column = "Length", Operator = FilterOperator.Greater, Value = "2", IsWholeRow = true });
        table.Formats.Add(new TableFormat { Column = "Gone", Operator = FilterOperator.Blank });
        var cell = CellOf(table, wires[1], "Number");
        Assert.Equal((Tone.Danger, "No number", FontWeights.Bold), (ToneOf(cell), cell.ToolTip, cell.FontWeight));
        Assert.NotEqual(Brushes.Transparent.Color, ((SolidColorBrush)cell.Background).Color);
        Assert.Equal((Tone.Neutral, Tone.Neutral, Tone.Warning), (ToneOf(CellOf(table, wires[0], "Number")), ToneOf(RowOf(table, wires[1])), ToneOf(RowOf(table, wires[2]))));
        wires[1].Number = "W2";
        Wpf.Settle();
        Assert.Equal((Tone.Neutral, null, FontWeights.Normal), (ToneOf(cell), cell.ToolTip, cell.FontWeight));
        table.SetCell(wires[0], table.Columns[3], 5.0); // the length does not tell of changes
        Assert.Equal(Tone.Warning, ToneOf(RowOf(table, wires[0])));
        table.Formats.Clear();
        Assert.Equal(Tone.Neutral, ToneOf(RowOf(table, wires[0])));
    });

    [Fact]
    public void The_first_format_counts_and_one_can_look_at_all_rows() => Wpf.Run(window =>
    {
        var wires = Wires("W1", "W1", "W3");
        var table = Show(window, wires);
        table.Formats.Add(new TableFormat { Test = row => wires.Count(w => w.Number == ((Wire)row).Number) > 1, Cells = "Number, To", Tone = Tone.Danger });
        table.Formats.Add(new TableFormat { Rule = FilterGroup.Any(new FilterCondition("Number", FilterOperator.NotBlank)), Cells = "Number", Tone = Tone.Accent });
        Assert.Equal((Tone.Danger, Tone.Danger, Tone.Neutral, Tone.Accent),
            (ToneOf(CellOf(table, wires[0], "Number")), ToneOf(CellOf(table, wires[0], "To")), ToneOf(CellOf(table, wires[0], "From")), ToneOf(CellOf(table, wires[2], "Number"))));
        wires.RemoveAt(1);
        Wpf.Settle();
        Assert.Equal(Tone.Accent, ToneOf(CellOf(table, wires[0], "Number")));
    });

    [Fact]
    public void Containers_that_are_used_again_get_the_colors_of_their_new_row() => Wpf.Run(window =>
    {
        ObservableCollection<Wire> wires = [.. Enumerable.Range(0, 500).Select(i => New(i % 2 == 0 ? "" : $"W{i}"))];
        var table = Show(window, wires);
        table.Formats.Add(new TableFormat { Column = "Number", Operator = FilterOperator.Blank });
        foreach (var target in new[] { 250, 499, 3 })
        {
            table.ScrollIntoView(wires[target]);
            Wpf.Settle();
            var rows = Wpf.Descendants(table).OfType<DataGridRow>().Where(r => r.IsVisible).ToList();
            Assert.True(rows.Count > 5);
            foreach (var row in rows)
                Assert.Equal(((Wire)row.Item).Number == "" ? Tone.Warning : Tone.Neutral, ToneOf(CellOf(table, row.Item, "Number")));
        }
    });

    [Fact]
    public void Reports_have_the_colors_too() => Wpf.Run(window =>
    {
        var table = Show(window, Wires("", "W2"));
        table.Columns[0].Visibility = Visibility.Collapsed;
        table.Formats.Add(new TableFormat { Column = "Number", Operator = FilterOperator.Blank, Cells = "To" });
        var page = PrintedPage(table);
        var cell = Assert.Single(Wpf.Descendants(page).OfType<DataGridCell>(), c => ToneOf(c) == Tone.Warning);
        Assert.Equal("To", cell.Column.SortMemberPath);
    });

    // ---- Details ----

    private static DataTemplate CoresTemplate => (DataTemplate)XamlReader.Parse("""
        <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:ui="urn:uilibrary:wpf">
          <ui:UiTable ItemsSource="{Binding Cores}" ShowToolbar="False" ShowFooter="False" AutoGenerateColumns="False" CanUserAddRows="False" Margin="20,4">
            <ui:UiTable.Columns><DataGridTextColumn Header="Color" Width="*" Binding="{Binding Color}" /></ui:UiTable.Columns>
          </ui:UiTable>
        </DataTemplate>
        """);

    [Fact]
    public void Rows_open_to_a_table_of_their_own() => Wpf.Run(window =>
    {
        var wires = Wires("W1", "W2", "W3");
        wires[0].Cores.Add(new Core { Color = "BK" });
        wires[1].Cores.Add(new Core { Color = "BN" });
        var table = new UiTable { RowDetailsTemplate = CoresTemplate };
        table.Columns.Add(new UiDetailsColumn { ItemsPath = "Cores" });
        Fill(table).ItemsSource = wires;
        window.Content = table;
        Wpf.Settle();
        var toggled = 0;
        table.DetailsToggled += (_, _) => toggled++;
        ToggleButton Arrow(object row) => (ToggleButton)table.Columns[0].GetCellContent(row);
        Assert.Equal((Visibility.Visible, Visibility.Hidden), (Arrow(wires[0]).Visibility, Arrow(wires[2]).Visibility));
        wires[2].Cores.Add(new Core { Color = "BU" });
        Assert.Equal(Visibility.Visible, Arrow(wires[2]).Visibility);
        table.SelectedItem = wires[1];
        Wpf.Settle();
        Assert.Empty(Wpf.Descendants(table).OfType<UiTable>()); // a selected row alone does not open

        ((IPressColumn)table.Columns[0]).Press((DataGridCell)Arrow(wires[0]).Parent);
        Wpf.Settle();
        Assert.True(table.HasOpenDetails(wires[0]));
        Assert.True(Arrow(wires[0]).IsChecked);
        var inner = Assert.Single(Wpf.Descendants(table).OfType<UiTable>());
        Assert.Equal("BK", ((Core)inner.Items[0]).Color);
        Assert.InRange(inner.ActualWidth, table.ActualWidth - 60, table.ActualWidth); // the star column gets the width in view
        Assert.True(inner.Columns[0].ActualWidth > 800);
        table.OpenAllDetails();
        Wpf.Settle();
        Assert.Equal(3, Wpf.Descendants(table).OfType<UiTable>().Count());
        table.SearchText = "W2";
        Wpf.Settle();
        Assert.Equal("BN", ((Core)Assert.Single(Wpf.Descendants(table).OfType<UiTable>()).Items[0]).Color);
        table.CloseAllDetails();
        table.SearchText = "";
        Wpf.Settle();
        Assert.DoesNotContain(Wpf.Descendants(table).OfType<UiTable>(), t => t.IsVisible);
        Assert.Equal(6, toggled);
    });

    [Fact]
    public void Keys_in_the_details_do_not_reach_the_table_around_them() => Wpf.Run(window =>
    {
        var wires = Wires("W1", "W2");
        wires[0].Cores.Add(new Core { Color = "BK" });
        var table = new UiTable { RowDetailsTemplate = CoresTemplate, AllowBlockEdit = true };
        Fill(table).ItemsSource = wires;
        window.Content = table;
        Wpf.Settle();
        table.OpenDetails(wires[0]);
        Wpf.Settle();
        table.SelectedCells.Add(new DataGridCellInfo(wires[1], table.Columns[0]));
        var inner = Assert.Single(Wpf.Descendants(table).OfType<UiTable>());
        var cell = Wpf.Descendants(inner).OfType<DataGridCell>().First();
        Assert.False(UiTable.FillDownCommand.CanExecute(null, cell));
        Assert.True(UiTable.FillDownCommand.CanExecute(null, CellOf(table, wires[1], "Number")));
        ApplicationCommands.Delete.Execute(null, cell);
        Assert.Equal("W2", wires[1].Number);
    });

    // ---- Moving ----

    [Fact]
    public void Rows_move_and_undo_puts_them_back() => Wpf.Run(window =>
    {
        var wires = Wires("1", "2", "3", "4", "5");
        var table = Show(window, wires, new UiDragColumn());
        Wire a = wires[0], b = wires[1], d = wires[3], e = wires[4];
        var removed = 0;
        wires.CollectionChanged += (_, change) => removed += change.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Move ? 0 : 1;
        TableEditResult? told = null;
        table.CellsEdited += (_, result) => told = result;
        Assert.Equal("1 row moved", table.MoveRows([a], d).ToString());
        Assert.Equal("2,3,1,4,5", Numbers(wires));
        Assert.Equal(TableEditKind.MoveRows, told!.Kind);
        table.MoveRows([e, b], a);
        Assert.Equal("3,5,2,1,4", Numbers(wires));
        table.MoveRows([wires[0], wires[2]], null);
        Assert.Equal("5,1,4,3,2", Numbers(wires));
        Assert.False(table.MoveRows([wires[0]], wires[0]).HasChanges);
        table.Undo();
        table.Undo();
        Assert.Equal("2,3,1,4,5", Numbers(wires));
        table.Redo();
        Assert.Equal("3,5,2,1,4", Numbers(wires));
        table.Undo();
        table.Undo();
        Assert.Equal("1,2,3,4,5", Numbers(wires));
        Assert.Equal(0, removed);
        Assert.Equal([a], table.SelectedItems.Cast<object>());
    });

    [Fact]
    public void Sorted_or_read_only_tables_do_not_move_rows() => Wpf.Run(window =>
    {
        var wires = Wires("1", "2");
        var table = Show(window, wires);
        Assert.True(table.CanMoveRows);
        table.SortBy(table.Columns[0], ListSortDirection.Descending);
        Assert.False(table.MoveRows([wires[0]], null).HasChanges);
        table.SortBy(table.Columns[0], null);
        table.IsReadOnly = true;
        Assert.False(table.CanMoveRows);
        table.IsReadOnly = false;
        table.ItemsSource = wires.ToList(); // does not tell of changes
        Assert.False(table.CanMoveRows);
    });

    [Fact]
    public void Dropped_rows_go_where_the_line_is() => Wpf.Run(window =>
    {
        var wires = Wires("1", "2z", "3", "4z", "5z");
        var table = Show(window, wires, new UiDragColumn());
        Point At(object row, double part) => RowOf(table, row).TranslatePoint(new Point(5, RowOf(table, row).ActualHeight * part), table);
        table.ShowDropLine(At(wires[1], 0.2));
        Assert.True(table.HasDropLine);
        table.DropRows([wires[4]], At(wires[1], 0.2));
        Assert.Equal("1,5z,2z,3,4z", Numbers(wires));
        table.DropRows([wires[0]], new Point(5, 5000));
        Assert.Equal("5z,2z,3,4z,1", Numbers(wires));
        // With a filter, next to the row that the user sees.
        table.SearchText = "z";
        Wpf.Settle();
        table.DropRows([wires[0]], At(wires[1], 0.8));
        Assert.Equal("2z,5z,3,4z,1", Numbers(wires));
        table.MoveBy([wires[0]], down: true);
        table.MoveBy([wires[3]], down: true); // the last on show stays
        Assert.Equal("5z,2z,3,4z,1", Numbers(wires));
        table.MoveBy([wires[3]], down: false);
        Assert.Equal("5z,4z,2z,3,1", Numbers(wires));
    });

    [Fact]
    public void Dragging_takes_the_selected_rows_and_the_data_of_the_app() => Wpf.Run(window =>
    {
        var wires = Wires("1", "2", "3");
        var column = new UiDragColumn();
        var table = Show(window, wires, column);
        table.SelectedItems.Add(wires[2]);
        table.SelectedItems.Add(wires[0]);
        Assert.Equal([wires[0], wires[2]], table.RowsToDrag(wires[2]));
        Assert.Equal([wires[1]], table.RowsToDrag(wires[1]));
        // What a wiring diagram takes.
        var device = Diagrams.DeviceLibrary.CreateDefault().Definitions[0];
        column.Dragging += (_, e) => e.Data.SetData(typeof(Diagrams.DeviceDefinition), device);
        Assert.Same(device, column.Start(table, table.RowsToDrag(wires[2])).Data.GetData(typeof(Diagrams.DeviceDefinition)));
        Assert.True(table.AllowDrop);
        table.SelectByGrip(wires[1], toggle: false);
        table.SelectByGrip(wires[2], toggle: true);
        Assert.Equal([wires[1], wires[2]], table.SelectedItems.Cast<object>());
    });

    [Fact]
    public void Tool_columns_are_not_copied_printed_or_exported() => Wpf.Run(window =>
    {
        var table = Show(window, Wires("1"), new UiDragColumn(), new UiDetailsColumn());
        Assert.Equal(["Wire", "Device", "Device", "Length"], TableData.Read(table).Headers);
        var page = PrintedPage(table);
        Assert.Equal(4, Wpf.Descendants(page).OfType<DataGridCell>().Count());
        table.AllowBlockEdit = true;
        table.SelectedCells.Clear();
        table.SelectedCells.Add(new DataGridCellInfo(table.Items[0], table.Columns[2]));
        table.PasteText("W9\tK9");
        Assert.Equal(("W9", "K9"), (((Wire)table.Items[0]).Number, ((Wire)table.Items[0]).From));
    });

    // ---- Bands ----

    [Fact]
    public void Neighbors_with_one_band_share_a_heading() => Wpf.Run(window =>
    {
        var table = Show(window, Wires("1"));
        var strip = Wpf.Descendants(table).OfType<UiTableBandRow>().Single();
        Assert.Equal(0, strip.ActualHeight);
        UiColumn.SetBand(table.Columns[1], "From");
        UiColumn.SetBand(table.Columns[2], "To");
        UiColumn.SetBand(table.Columns[3], "To");
        table.InvalidateMeasure();
        Wpf.Settle();
        (string, double, double)[] Headings() => [.. strip.Children.Cast<Border>().Select(b => (((TextBlock)b.Child).Text, b.TranslatePoint(default, strip).X, b.ActualWidth))];
        Assert.Equal([("From", 106, 88), ("To", 206, 188)], Headings());
        Assert.True(strip.ActualHeight > 15);
        table.Columns[0].DisplayIndex = 2; // between the two of one band
        table.Columns[1].Width = 150;
        Wpf.Settle();
        Assert.Equal([("From", 6, 138), ("To", 156, 88), ("To", 356, 88)], Headings());
        Assert.Equal(["From: Device", "To: Device", "Wire", "To: Length"], TableData.Read(table).Headers);
        Assert.Equal("From: Device", table.HeaderOf(table.Columns[1]));
        var page = PrintedPage(table);
        Assert.Equal(3, Wpf.Descendants(page).OfType<UiTableBandRow>().Single().Children.Count);
    });

    // ---- Comparing ----

    private static UiCompareTable Compare(Window window, IEnumerable<Wire> before, IEnumerable<Wire> after, string? key = "Number")
    {
        var table = new UiCompareTable { KeyPath = key };
        table.Columns.Add(new UiChangeColumn { Header = "Change" });
        table.Columns.Add(new UiChangeColumn { Header = "What", Content = ChangeColumnContent.Details });
        Fill(table);
        (table.Before, table.After) = (before, after);
        window.Content = table;
        Wpf.Settle();
        return table;
    }

    [Fact]
    public void Two_revisions_show_added_removed_and_changed_rows() => Wpf.Run(window =>
    {
        Wire[] before = [New("0"), New("1"), New("2", 1.2), New("3"), New("4")], after = [New("1"), New("2", 2.5, to: ""), New("4"), New("5")];
        var table = Compare(window, before, after);
        Assert.Equal("0,1,2,3,4,5", Numbers(table.Items.Cast<Wire>()));
        Assert.Equal([RowChangeKind.Removed, RowChangeKind.Unchanged, RowChangeKind.Changed, RowChangeKind.Removed, RowChangeKind.Unchanged, RowChangeKind.Added], table.Changes.Select(c => c.Kind));
        Assert.Contains("1 added  ·  2 removed  ·  1 changed", table.StatusText);
        Assert.Equal((Tone.Danger, Tone.Success, Tone.Neutral), (ToneOf(RowOf(table, before[0])), ToneOf(RowOf(table, after[3])), ToneOf(RowOf(table, after[1]))));
        Assert.Equal((Tone.Warning, "Was 1.2"), (ToneOf(CellOf(table, after[1], "Length")), CellOf(table, after[1], "Length").ToolTip));
        Assert.Equal(Tone.Neutral, ToneOf(CellOf(table, after[1], "From")));
        var data = TableData.Read(table);
        Assert.Equal(["Changed", "Device: X1 → (empty); Length: 1.2 → 2.5"], data.Rows[2].Take(2));
        table.SetColumnFilter(table.Columns[0], ["Added"]);
        Assert.Equal("5", Numbers(table.Items.Cast<Wire>()));
        table.ClearFilters();
        table.ShowUnchanged = false;
        Assert.Equal("0,2,3,5", Numbers(table.Items.Cast<Wire>()));
        Assert.Throws<InvalidOperationException>(() => table.ItemsSource = before);
        UiCompareTable.SetIgnoreChanges(table.Columns[5], true);
        table.Compare();
        Assert.Equal("To", Assert.Single(table.Changes.Single(c => c.Kind == RowChangeKind.Changed).Cells).Column.SortMemberPath);
        var page = PrintedPage(table);
        Assert.Contains(Wpf.Descendants(page).OfType<UiBadge>(), b => b.Content is "Changed");
        Assert.Contains(Wpf.Descendants(page).OfType<DataGridRow>(), r => ToneOf(r) == Tone.Danger);
    });

    [Fact]
    public void A_box_in_the_toolbar_hides_unchanged_rows() => Wpf.Run(window =>
    {
        // As in a page that is not on show at first.
        var page = (ContentControl)XamlReader.Parse("""
            <ContentControl xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" xmlns:ui="urn:uilibrary:wpf" Visibility="Collapsed">
              <ui:UiCompareTable x:Name="Wires" KeyPath="Number">
                <ui:UiCompareTable.ToolbarContent>
                  <CheckBox IsChecked="{Binding ShowUnchanged, ElementName=Wires}" />
                </ui:UiCompareTable.ToolbarContent>
                <ui:UiCompareTable.Columns><DataGridTextColumn Header="Wire" Binding="{Binding Number}" /></ui:UiCompareTable.Columns>
              </ui:UiCompareTable>
            </ContentControl>
            """);
        var table = (UiCompareTable)page.Content;
        (table.Before, table.After) = (new[] { New("1") }, new[] { New("1"), New("2") });
        window.Content = page;
        Wpf.Settle();
        page.Visibility = Visibility.Visible;
        Wpf.Settle();
        var box = (CheckBox)table.ToolbarContent!;
        Assert.True(box.IsChecked);
        box.IsChecked = false;
        Assert.Equal("2", Numbers(table.Items.Cast<Wire>()));
    });

    [Fact]
    public void Rows_without_a_key_belong_together_when_all_is_the_same() => Wpf.Run(window =>
    {
        var table = Compare(window, [New("", 1), New("", 2), New("A", 1), New("A", 2)], [New("", 2), New("", 3), New("A", 1), New("A", 9)]);
        Assert.Equal([RowChangeKind.Removed, RowChangeKind.Unchanged, RowChangeKind.Added, RowChangeKind.Unchanged, RowChangeKind.Changed], table.Changes.Select(c => c.Kind));
        table.KeySelector = row => ((Wire)row).Length;
        Assert.Equal(2, table.Changes.Count(c => c.Kind == RowChangeKind.Unchanged) + table.Changes.Count(c => c.Kind == RowChangeKind.Changed));
        table.KeySelector = null;
        table.KeyPath = null;
        Assert.DoesNotContain(table.Changes, c => c.Kind == RowChangeKind.Changed);
    });

    [Fact]
    public void Lists_that_tell_of_changes_are_compared_again() => Wpf.Run(window =>
    {
        ObservableCollection<Wire> before = Wires("1"), after = Wires("1");
        var table = Compare(window, before, after);
        Assert.Equal(RowChangeKind.Unchanged, table.Changes.Single().Kind);
        after.Add(New("2"));
        after.Add(New("3"));
        Wpf.Settle();
        Assert.Equal(2, table.Changes.Count(c => c.Kind == RowChangeKind.Added));
        table.Before = null;
        Assert.Equal(3, table.Changes.Count(c => c.Kind == RowChangeKind.Added));
    });
}
