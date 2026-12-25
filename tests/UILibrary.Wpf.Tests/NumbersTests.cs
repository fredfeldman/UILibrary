using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Instruments;
using UILibrary.Wpf.Reports;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Tests;

public class NumbersTests
{
    private static T Show<T>(Window window, T control, double width = 500, double height = 300) where T : FrameworkElement
    {
        (control.Width, control.Height) = (width, height);
        window.Content = control;
        Wpf.Settle();
        return control;
    }

    private static void Press(UIElement on, Key key)
    {
        on.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(on)!, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
        Wpf.Settle();
    }

    private static string Value(UIElement element) => ((IValueProvider)UIElementAutomationPeer.CreatePeerForElement(element).GetPattern(PatternInterface.Value)).Value;
    private static string N(double number, string format = "0.##") => number.ToString(format, CultureInfo.CurrentCulture);
    private static string P(double share, int digits = 0) => share.ToString("P" + digits, CultureInfo.CurrentCulture);

    // Pie

    private static UiPieChart Pie(params (string Name, double Value)[] items)
    {
        var pie = new UiPieChart();
        foreach (var (name, value) in items) pie.Items.Add(new BarItem(name, value));
        return pie;
    }

    [Fact]
    public void Pie_slices_are_shares_of_the_whole_and_skip_what_has_no_size() => Wpf.Run(window =>
    {
        var pie = Show(window, Pie(("A", 30), ("B", double.NaN), ("C", 10), ("D", 0), ("E", -5)));
        Assert.Equal([("A", 30, 0.75, false), ("C", 10, 0.25, false)], pie.Slices());
        Assert.Equal($"Total 40: A 30, {P(0.75)}, C 10, {P(0.25)}. 3 without a value above zero", Value(pie));
        pie.Items.Clear();
        Assert.Equal("No data", pie.Description);
    });

    [Fact]
    public void Pie_puts_the_smallest_parts_together() => Wpf.Run(window =>
    {
        var pie = Show(window, Pie([.. Enumerable.Range(1, 12).Select(i => ($"P{i}", (double)i))]));
        var slices = pie.Slices();
        Assert.Equal(["P6", "P7", "P8", "P9", "P10", "P11", "P12", "Other"], slices.Select(s => s.Name));
        Assert.Equal(15, slices[^1].Value);
        Assert.True(slices[^1].IsRest);
        Assert.Equal(1, slices.Sum(s => s.Share), 9);
        pie.MaximumSlices = 3;
        Assert.Equal(["P11", "P12", "Other"], pie.Slices().Select(s => s.Name));
        Assert.Throws<ArgumentException>(() => pie.MaximumSlices = 9);
        // Exactly as many as fit need no rest.
        Assert.DoesNotContain(Pie([.. Enumerable.Range(1, 8).Select(i => ($"P{i}", 1.0))]).Slices(), s => s.IsRest);
    });

    [Fact]
    public void Pie_finds_the_slice_under_the_mouse_and_with_the_keys() => Wpf.Run(window =>
    {
        var pie = Show(window, Pie(("A", 50), ("B", 25), ("C", 25)));
        var circle = pie.Plot;
        Point At(double x, double y) => new(circle.X + circle.Width * x, circle.Y + circle.Height * y);
        Assert.Equal(0, pie.SliceAt(At(0.8, 0.5)));
        Assert.Equal(1, pie.SliceAt(At(0.3, 0.7)));
        Assert.Equal(2, pie.SliceAt(At(0.3, 0.3)));
        Assert.Null(pie.SliceAt(At(0.01, 0.01)));
        Assert.Equal(1, pie.SliceAt(At(0.49, 0.52)));
        pie.Hole = 0.6;
        Assert.Null(pie.SliceAt(At(0.49, 0.52)));

        Press(pie, Key.Right);
        Assert.Equal(0, pie.Pointer);
        Press(pie, Key.Left);
        Assert.Equal(2, pie.Pointer);
        Press(pie, Key.Right);
        Assert.Equal(0, pie.Pointer);
        Press(pie, Key.Escape);
        Assert.Null(pie.Pointer);
        Press(pie, Key.Left);
        pie.Items.RemoveAt(2);
        Wpf.Settle();
        Assert.Null(pie.Pointer);
    });

    // Bullet graph

    [Fact]
    public void Bullet_graph_tells_value_range_and_target() => Wpf.Run(window =>
    {
        var graph = Show(window, new UiBulletGraph { Label = "Output", Unit = "kW", Value = 72, Setpoint = 80 }, 300, 80);
        graph.Ranges.Add(new InstrumentRange { To = 50, Name = "Poor" });
        graph.Ranges.Add(new InstrumentRange { From = 50, Name = "Good" });
        Wpf.Settle();
        Assert.Equal("72 kW, Good, target 80 kW", Value(graph));
        graph.Setpoint = double.NaN;
        Assert.Equal("72 kW, Good", graph.Description);
        graph.Value = double.NaN;
        Assert.Equal("No signal", graph.Description);
    });

    // The colors on a line through the middle of the bar.
    private static Color[] Middle(UiBulletGraph graph)
    {
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)graph.ActualWidth, (int)graph.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(graph);
        var pixels = new byte[bitmap.PixelWidth * 4];
        bitmap.CopyPixels(new Int32Rect(0, (int)(graph.Body.Y + graph.Body.Height / 2), bitmap.PixelWidth, 1), pixels, pixels.Length, 0);
        return [.. Enumerable.Range(0, bitmap.PixelWidth).Select(i => Color.FromRgb(pixels[i * 4 + 2], pixels[i * 4 + 1], pixels[i * 4]))];
    }

    [Fact]
    public void Bullet_bar_starts_at_zero_and_the_target_is_a_line() => Wpf.Run(window =>
    {
        var graph = Show(window, new UiBulletGraph { Minimum = -100, Maximum = 100, Value = 50, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, AccentBrush = Brushes.Red, Foreground = Brushes.Lime }, 200, 80);
        var colors = Middle(graph);
        Assert.NotEqual(Colors.Red, colors[90]);
        Assert.Equal(Colors.Red, colors[110]);
        Assert.Equal(Colors.Red, colors[140]);
        Assert.NotEqual(Colors.Red, colors[160]);
        graph.Value = -50;
        graph.Setpoint = 50;
        Wpf.Settle();
        colors = Middle(graph);
        Assert.Equal(Colors.Red, colors[60]);
        Assert.NotEqual(Colors.Red, colors[110]);
        Assert.Contains(Colors.Lime, colors[148..153]);
    });

    // Treemap

    [Theory]
    [InlineData(6, 4, new double[] { 6, 6, 4, 3, 2, 2, 1 })]
    [InlineData(300, 20, new double[] { 100, 1, 1, 1 })]
    [InlineData(20, 300, new double[] { 5 })]
    public void Treemap_areas_are_the_values_and_fill_the_room(double width, double height, double[] values)
    {
        var places = UiTreemap.Squares(values, new Rect(10, 20, width, height));
        Assert.Equal(values.Length, places.Length);
        for (var i = 0; i < values.Length; i++)
        {
            Assert.Equal(values[i] / values.Sum(), places[i].Width * places[i].Height / (width * height), 6);
            Assert.True(places[i].X >= 9.999 && places[i].Y >= 19.999 && places[i].Right <= 10.001 + width && places[i].Bottom <= 20.001 + height);
            for (var j = 0; j < i; j++)
            {
                var both = Rect.Intersect(places[i], places[j]);
                Assert.True(both.IsEmpty || both.Width * both.Height < 1e-6);
            }
        }
    }

    [Fact]
    public void Treemap_tiles_are_near_to_squares()
    {
        var places = UiTreemap.Squares([.. Enumerable.Repeat(1.0, 16)], new Rect(0, 0, 400, 400));
        Assert.All(places, p => Assert.InRange(p.Width / p.Height, 0.5, 2));
    }

    private static UiTreemap Map() => new()
    {
        Unit = "h",
        Items = { new TreemapItem("Panel 1", [new("Wiring", 30), new("Doors", 10), new("None", 0)]), new TreemapItem("Panel 2", [new("Wiring", 60)]) },
    };

    [Fact]
    public void Treemap_groups_are_the_sum_of_their_parts() => Wpf.Run(window =>
    {
        var map = Show(window, Map());
        Assert.Equal($"Total 100 h: Panel 2 60 h, {P(0.6)}, Panel 1 40 h, {P(0.4)}", Value(map));
        Assert.Equal(["Panel 2", "Panel 2, Wiring", "Panel 1", "Panel 1, Wiring", "Panel 1, Doors"], map.Tiles.Select(t => t.Path));
        // The color is that of the place in the list, not of the size.
        Assert.Equal([1, 1, 0, 0, 0], map.Tiles.Select(t => t.Color));
        foreach (var part in map.Tiles.Where(t => !t.IsGroup))
            Assert.True(map.Tiles.Single(t => t.IsGroup && t.Item.Items.Contains(part.Item)).Place.Contains(part.Place));
        map.Items[0].Items[0].Value = 90;
        Wpf.Settle();
        Assert.StartsWith("Total 160 h: Panel 1 100 h", map.Description);
        Assert.Equal("Panel 1", map.Tiles[0].Path);
        map.Items[1].Items.Add(new TreemapItem("Labels", 5));
        Wpf.Settle();
        Assert.Contains(map.Tiles, t => t.Path == "Panel 2, Labels");
        map.Items.Clear();
        Wpf.Settle();
        Assert.Equal("No data", map.Description);
        Assert.Empty(map.Tiles);
    });

    [Fact]
    public void Treemap_pointer_goes_over_the_parts_and_lets_go_of_one_that_is_gone() => Wpf.Run(window =>
    {
        var map = Show(window, Map());
        Press(map, Key.Right);
        Assert.Equal(60, map.Pointer!.Value);
        Press(map, Key.Right);
        Assert.Equal(30, map.Pointer!.Value);
        Press(map, Key.Left);
        Press(map, Key.Left);
        Assert.Equal("Doors", map.Pointer!.Name);
        map.Items[0].Items.RemoveAt(1);
        Wpf.Settle();
        Assert.Null(map.Pointer);
        Press(map, Key.Right);
        Press(map, Key.Escape);
        Assert.Null(map.Pointer);
    });

    [Fact]
    public void Treemap_does_not_keep_alive_what_shows_a_long_lived_part() => Wpf.Run(_ =>
    {
        var item = new TreemapItem("A", 5);
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static WeakReference Make(TreemapItem item) => new(new UiTreemap { Items = { item } });
        var map = Make(item);
        Wpf.Settle();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(map.IsAlive);
        item.Value = 6;
    });

    // Pivot table

    private sealed class Part(string panel, string? kind, DateTime date, double cost)
    {
        public string Panel { get; set; } = panel;
        public string? Kind { get; } = kind;
        public DateTime Date { get; } = date;
        public double Cost { get; set; } = cost;
    }

    private static ObservableCollection<Part> Parts() =>
    [
        new("MCC-1", "Drive", new(2026, 2, 3), 900), new("MCC-1", "Relay", new(2026, 1, 5), 20), new("MCC-1", "Relay", new(2026, 2, 7), 40),
        new("PLC-1", "Relay", new(2026, 1, 9), 30), new("PLC-1", null, new(2025, 12, 9), 10.5),
    ];

    private static PivotField Field(string? path, PivotArea area, SummaryKind summary = SummaryKind.Sum, string? format = null, string? header = null) =>
        new() { Path = path, Area = area, Summary = summary, Format = format, Header = header };

    private static UiPivotTable Pivot(Window window, System.Collections.IEnumerable source, params PivotField[] fields)
    {
        var pivot = new UiPivotTable { Title = "Cost", Source = source };
        foreach (var field in fields) pivot.Fields.Add(field);
        return Show(window, pivot, 900, 500);
    }

    private static object? Cell(UiPivotTable pivot, PivotRow row, int column) => CellReader.For(pivot.Columns[column], CultureInfo.InvariantCulture)!.Value(row);
    private static string[] Rows(UiPivotTable pivot) =>
        [.. pivot.Items.Cast<PivotRow>().Select(r => string.Join(" ", new[] { r.Name }.Concat(Enumerable.Range(1, pivot.Columns.Count - 1).Select(c => Convert.ToString(Cell(pivot, r, c), CultureInfo.InvariantCulture) is { Length: > 0 } t ? t : "-"))))];
    private static string[] Headers(UiPivotTable pivot) => [.. pivot.Columns.Select(TableData.TitleOf)];
    private static string[] Totals(UiPivotTable pivot) => [.. pivot.Summaries.Select(s => s.Caption + s.Text)];
    private static PivotRow Row(UiPivotTable pivot, string name) => pivot.Items.Cast<PivotRow>().First(r => r.Name == name);

    [Fact]
    public void Pivot_sums_by_rows_and_columns() => Wpf.Run(window =>
    {
        var pivot = Pivot(window, Parts(), Field("Panel", PivotArea.Row), Field("Kind", PivotArea.Row), Field("Date", PivotArea.Column, format: "yyyy-MM"), Field("Cost", PivotArea.Value));
        Assert.Equal(["Panel, Kind", "Cost: 2025-12", "Cost: 2026-01", "Cost: 2026-02", "Cost: Total"], Headers(pivot));
        Assert.Equal(["MCC-1 - 20 940 960", "PLC-1 10.5 30 - 40.5"], Rows(pivot));
        pivot.ExpandAll();
        Wpf.Settle();
        Assert.Equal(["MCC-1 - 20 940 960", "Drive - - 900 900", "Relay - 20 40 60", "PLC-1 10.5 30 - 40.5", "(empty) 10.5 - - 10.5", "Relay - 30 - 30"], Rows(pivot));
        Assert.Equal(["Total", N(10.5), "50", "940", N(1000.5, "#,0.##")], Totals(pivot));
        pivot.ShowTotalRow = pivot.ShowTotalColumn = false;
        Wpf.Settle();
        Assert.Equal(4, pivot.Columns.Count);
        Assert.False(pivot.HasSummaries);
    });

    [Fact]
    public void Pivot_total_has_room_where_the_rows_are_narrower() => Wpf.Run(window =>
    {
        var source = Enumerable.Range(0, 200).Select(i => new Part($"P{i}", "Relay", new(2026, 1, 1), 5_555_555.555)).ToList(); // the total is all ones
        var pivot = Pivot(window, source, Field("Panel", PivotArea.Row), Field("Cost", PivotArea.Value, format: "N2"));
        var total = Wpf.Descendants(pivot).OfType<UiTableSummaryRow>().Single().Children.OfType<TextBlock>().Last();
        var needed = new TextBlock { FontWeight = FontWeights.SemiBold, FontSize = total.FontSize, FontFamily = total.FontFamily, Text = pivot.Summaries[1].Text };
        System.Windows.Documents.Typography.SetNumeralAlignment(needed, FontNumeralAlignment.Tabular);
        needed.Measure(new Size(1000, 100));
        Assert.True(total.ActualWidth >= needed.DesiredSize.Width, $"{total.ActualWidth} of {needed.DesiredSize.Width}");
    });

    [Fact]
    public void Pivot_total_of_averages_is_the_average_of_the_source() => Wpf.Run(window =>
    {
        var pivot = Pivot(window, Parts(), Field("Panel", PivotArea.Row), Field("Cost", PivotArea.Value, SummaryKind.Average), Field(null, PivotArea.Value, SummaryKind.Count, header: "Parts"),
            Field("Kind", PivotArea.Value, SummaryKind.Count), Field("Cost", PivotArea.Value, SummaryKind.Min), Field("Date", PivotArea.Value, SummaryKind.Max, "yyyy"));
        Assert.Equal(["Panel", "Cost, average", "Parts", "Kind, count", "Cost, lowest", "Date, highest"], Headers(pivot));
        Assert.Equal(20.25m, Cell(pivot, Row(pivot, "PLC-1"), 1));
        Assert.Equal(["PLC-1", "2", "1", "10.5"], new[] { "PLC-1" }.Concat(Enumerable.Range(2, 3).Select(c => Convert.ToString(Cell(pivot, Row(pivot, "PLC-1"), c), CultureInfo.InvariantCulture)!)));
        Assert.Equal(["Total", N(200.1), "5", "4", N(10.5), "2026"], Totals(pivot));
    });

    [Fact]
    public void Pivot_with_several_values_puts_their_names_below_the_keys() => Wpf.Run(window =>
    {
        var pivot = Pivot(window, Parts(), Field("Kind", PivotArea.Row), Field("Panel", PivotArea.Column), Field("Date", PivotArea.Column, format: "yyyy"), Field("Cost", PivotArea.Value), Field(null, PivotArea.Value, SummaryKind.Count));
        Assert.Equal(["Kind", "MCC-1, 2026: Cost", "MCC-1, 2026: Count", "PLC-1, 2025: Cost", "PLC-1, 2025: Count", "PLC-1, 2026: Cost", "PLC-1, 2026: Count", "Total: Cost", "Total: Count"], Headers(pivot));
        pivot.Fields.RemoveAt(4);
        Wpf.Settle();
        Assert.Equal(["Kind", "Cost, MCC-1: 2026", "Cost, PLC-1: 2025", "Cost, PLC-1: 2026", "Cost: Total"], Headers(pivot));
    });

    [Fact]
    public void Pivot_without_some_fields_still_shows_something() => Wpf.Run(window =>
    {
        var pivot = Pivot(window, Parts());
        Assert.Equal(["All 5"], Rows(pivot));
        pivot.Fields.Add(Field("Panel", PivotArea.Row));
        Wpf.Settle();
        Assert.Equal(["MCC-1 3", "PLC-1 2"], Rows(pivot));
        pivot.Fields.Add(Field("Nowhere", PivotArea.Row));
        pivot.Fields.Add(Field("Panel", PivotArea.Value));
        Wpf.Settle();
        Assert.Equal(["MCC-1 -", "PLC-1 -"], Rows(pivot)); // text has no sum
        pivot.Source = null;
        Wpf.Settle();
        Assert.Empty(pivot.Items);
        Assert.False(pivot.HasSummaries);
    });

    [Fact]
    public void Pivot_follows_the_source_and_keeps_open_rows_and_columns() => Wpf.Run(window =>
    {
        var parts = Parts();
        var pivot = Pivot(window, parts, Field("Panel", PivotArea.Row), Field("Kind", PivotArea.Row), Field("Date", PivotArea.Column, format: "yyyy-MM"), Field("Cost", PivotArea.Value));
        var mcc = Row(pivot, "MCC-1");
        pivot.Expand(mcc);
        pivot.SelectedItem = mcc;
        var january = pivot.Columns[2];
        january.Width = 133;
        parts.RemoveAt(4);
        parts.Add(new("AUX", "Relay", new(2026, 3, 1), 7));
        Wpf.Settle();
        Assert.Equal(["AUX - - 7 7", "MCC-1 20 940 - 960", "Drive - 900 - 900", "Relay 20 40 - 60", "PLC-1 30 - - 30"], Rows(pivot));
        Assert.Same(january, pivot.Columns[1]);
        Assert.Equal(133, january.Width.Value);
        Assert.Same(mcc, pivot.SelectedItem);

        parts[0].Cost = 1000; // tells nobody
        Wpf.Settle();
        Assert.Equal(960m, Cell(pivot, mcc, 4));
        pivot.Reload();
        Assert.Equal(1060m, Cell(pivot, mcc, 4));
        Wpf.Settle();
        Assert.Contains(Wpf.Descendants(pivot).OfType<TextBlock>(), t => t.Text == 1060.ToString("#,0", CultureInfo.CurrentCulture));
    });

    [Fact]
    public void Cells_of_a_selected_row_leave_the_color_to_the_row() => Wpf.Run(window =>
    {
        var pivot = Pivot(window, Parts(), Field("Panel", PivotArea.Row));
        pivot.SelectedIndex = 0;
        Wpf.Settle();
        DataGridCell First() => Wpf.Descendants(pivot).OfType<DataGridCell>().First();
        Assert.True(First().IsSelected);
        Assert.Equal(Colors.Transparent, ((SolidColorBrush)First().Background).Color);
        pivot.SelectionUnit = DataGridSelectionUnit.Cell;
        pivot.SelectedCells.Add(new DataGridCellInfo(pivot.Items[0], pivot.Columns[0]));
        Wpf.Settle();
        Assert.NotEqual(Colors.Transparent, ((SolidColorBrush)First().Background).Color);
    });

    [Fact]
    public void Pivot_shows_new_numbers_in_rows_that_stay() => Wpf.Run(window =>
    {
        var parts = Parts();
        var pivot = Pivot(window, parts, Field("Panel", PivotArea.Row), Field("Cost", PivotArea.Value));
        var row = (DataGridRow)pivot.ItemContainerGenerator.ContainerFromItem(Row(pivot, "PLC-1"));
        parts.Add(new("PLC-1", "Relay", new(2026, 1, 9), 100));
        Wpf.Settle();
        Assert.Same(row, pivot.ItemContainerGenerator.ContainerFromItem(Row(pivot, "PLC-1")));
        Assert.Contains(Wpf.Descendants(row).OfType<TextBlock>(), t => t.Text == N(140.5));
    });

    [Fact]
    public void Pivot_sorts_each_level_by_a_value_also_after_a_change() => Wpf.Run(window =>
    {
        var parts = Parts();
        var pivot = Pivot(window, parts, Field("Panel", PivotArea.Row), Field("Kind", PivotArea.Row), Field("Cost", PivotArea.Value));
        pivot.ExpandAll();
        pivot.SortBy(pivot.Columns[1], System.ComponentModel.ListSortDirection.Ascending);
        Assert.Equal(["PLC-1", "(empty)", "Relay", "MCC-1", "Relay", "Drive"], pivot.Items.Cast<PivotRow>().Select(r => r.Name));
        parts.Add(new("PLC-1", "Drive", new(2026, 1, 9), 5000));
        Wpf.Settle();
        Assert.Equal(["MCC-1", "Relay", "Drive", "PLC-1", "(empty)", "Relay", "Drive"], pivot.Items.Cast<PivotRow>().Select(r => r.Name));
    });

    [Fact]
    public void Pivot_search_leaves_the_total_of_what_it_finds() => Wpf.Run(window =>
    {
        var pivot = Pivot(window, Parts(), Field("Panel", PivotArea.Row), Field("Kind", PivotArea.Row), Field("Cost", PivotArea.Value));
        pivot.SearchText = "relay";
        Wpf.Settle();
        Assert.Equal(["MCC-1 960", "Relay 60", "PLC-1 40.5", "Relay 30"], Rows(pivot));
        Assert.Equal(["Total", "90"], Totals(pivot));
        pivot.SearchText = "mcc";
        Wpf.Settle();
        Assert.Equal(["Total", "960"], Totals(pivot));
        pivot.SearchText = "";
        Wpf.Settle();
        Assert.Equal(["Total", N(1000.5, "#,0.##")], Totals(pivot));
    });

    [Fact]
    public void Pivot_leaves_out_columns_that_nobody_could_read_but_counts_them() => Wpf.Run(window =>
    {
        var source = Enumerable.Range(0, 50).Select(i => new Part("A", $"K{i:00}", new(2026, 1, 1), 1)).ToList();
        var pivot = Pivot(window, source, Field("Panel", PivotArea.Row), Field("Kind", PivotArea.Column), Field("Cost", PivotArea.Value));
        Assert.Equal(52, pivot.Columns.Count);
        pivot.MaximumColumns = 3;
        Wpf.Settle();
        Assert.Equal(["Panel", "Cost: K00", "Cost: K01", "Cost: K02", "Cost: Total"], Headers(pivot));
        Assert.Equal(["A 1 1 1 50"], Rows(pivot));
        Assert.Contains("The first 3 of 50 columns", pivot.StatusText);
    });

    [Fact]
    public void Pivot_tells_the_source_rows_of_a_cell() => Wpf.Run(window =>
    {
        var parts = Parts();
        var pivot = Pivot(window, parts, Field("Panel", PivotArea.Row), Field("Kind", PivotArea.Row), Field("Date", PivotArea.Column, format: "yyyy-MM"), Field("Cost", PivotArea.Value));
        var mcc = Row(pivot, "MCC-1");
        Assert.Equal([parts[0], parts[2]], pivot.ItemsOf(mcc, pivot.Columns[3]));
        Assert.Equal(3, pivot.ItemsOf(mcc, pivot.Columns[4]).Count);
        Assert.Equal(3, pivot.ItemsOf(mcc).Count);
        Assert.Equal([parts[1], parts[2]], pivot.ItemsOf(mcc.Children[1]));
        Assert.Same(mcc, mcc.Children[1].Parent);
        Assert.Equal(("Kind", "Relay"), (mcc.Children[1].Field!.Path, mcc.Children[1].Key));
    });

    [Fact]
    public void Pivot_columns_with_odd_names_work_and_are_the_same_next_time() => Wpf.Run(window =>
    {
        Part[] source = [new("A", "x.y[0]/(z)", new(2026, 1, 1), 5), new("A", "Ærø _5", new(2026, 1, 1), 6), new("A", "x_y", new(2026, 1, 1), 7)];
        UiPivotTable Make() => Pivot(window, source, Field("Panel", PivotArea.Row), Field("Kind", PivotArea.Column), Field("Cost", PivotArea.Value));
        var pivot = Make();
        Assert.Equal(4, pivot.Columns.Skip(1).Count(c => Cell(pivot, Row(pivot, "A"), pivot.Columns.IndexOf(c)) is decimal));
        Assert.Equal(4, Wpf.Descendants(pivot).OfType<DataGridCell>().Select(c => (c.Content as TextBlock)?.Text).Count(t => t is "5" or "6" or "7" or "18"));
        var layout = pivot.SaveLayout();
        pivot.Columns[1].Width = 222;
        pivot.SortBy(pivot.Columns[1], System.ComponentModel.ListSortDirection.Descending);
        layout = pivot.SaveLayout();
        var next = Make();
        next.LoadLayout(layout);
        Assert.Equal(222, next.Columns[1].Width.Value);
        Assert.Equal(System.ComponentModel.ListSortDirection.Descending, next.Columns[1].SortDirection);
    });

    [Fact]
    public void Pivot_sums_are_exact_and_survive_large_numbers()
    {
        var sum = new PivotSum();
        foreach (var value in new object?[] { 0.1, 0.2, null, double.NaN, "text", true }) sum.Add(value);
        Assert.Equal(0.3m, sum.Result(SummaryKind.Sum));
        Assert.Equal(4, sum.Result(SummaryKind.Count));
        sum.Add(1e300);
        Assert.Equal(1e300, sum.Result(SummaryKind.Sum));
        var other = new PivotSum();
        other.Add(5);
        other.Add(sum);
        Assert.Equal(1e300, other.Result(SummaryKind.Sum));
        Assert.Null(new PivotSum().Result(SummaryKind.Average));
    }

    [Fact]
    public void Pivot_prints_and_exports_with_its_totals() => Wpf.Run(window =>
    {
        var pivot = Pivot(window, Parts(), Field("Panel", PivotArea.Row), Field("Kind", PivotArea.Row), Field("Cost", PivotArea.Value, SummaryKind.Average));
        pivot.ExpandAll();
        Wpf.Settle();
        var data = TableData.Read(pivot, indent: true);
        Assert.Equal(["Panel, Kind", "Cost, average"], data.Headers);
        Assert.Equal(["MCC-1", 320m], data.Rows[0]);
        Assert.Equal("   Drive", data.Rows[1][0]);

        var word = WordTable.Read(pivot);
        Assert.Equal(["", N(200.1)], word.Rows[^1].Cells);

        var document = new UiReport { Title = "Cost" }.Add(pivot).CreateDocument();
        var page = document.Pages[0].Child;
        page.UpdateLayout();
        var texts = Wpf.Descendants(page).OfType<TextBlock>().Select(t => new System.Windows.Documents.TextRange(t.ContentStart, t.ContentEnd).Text).ToList();
        Assert.True(texts.Contains("Relay"), string.Join("|", texts));
        Assert.Contains(texts, t => t.Contains(N(200.1)));
    });

    [Fact]
    public void Pivot_refuses_rows_from_elsewhere() => Wpf.Run(_ =>
    {
        var pivot = new UiPivotTable();
        Assert.Throws<InvalidOperationException>(() => pivot.Roots = new[] { "x" });
        Assert.Throws<InvalidOperationException>(() => pivot.ItemsSource = new[] { "x" });
        pivot.IsReadOnly = false;
        Assert.True(pivot.IsReadOnly);
    });

    [Fact]
    public void Pivot_reads_many_rows_quickly() => Wpf.Run(window =>
    {
        var random = new Random(1);
        var source = Enumerable.Range(0, 50_000).Select(i => new Part($"P{random.Next(40)}", $"K{random.Next(20)}", new DateTime(2026, 1, 1).AddDays(random.Next(365)), random.Next(100))).ToList();
        var pivot = Pivot(window, source, Field("Panel", PivotArea.Row), Field("Kind", PivotArea.Row), Field("Date", PivotArea.Column, format: "yyyy-MM"), Field("Cost", PivotArea.Value));
        var clock = System.Diagnostics.Stopwatch.StartNew();
        pivot.Reload();
        Assert.True(clock.ElapsedMilliseconds < 3000, $"{clock.ElapsedMilliseconds} ms");
        Assert.Equal((decimal)source.Sum(p => p.Cost), pivot.Items.Cast<PivotRow>().Sum(r => (decimal)Cell(pivot, r, 13)!));
    });

    // Choosing the fields

    private static T Named<T>(DependencyObject root, string name) where T : DependencyObject => Wpf.Descendants(root).OfType<T>().Single(c => AutomationProperties.GetName(c) == name);

    [Fact]
    public void Fields_can_be_moved_by_the_user() => Wpf.Run(window =>
    {
        var pivot = new UiPivotTable { Source = Parts() };
        foreach (var field in new[] { Field("Panel", PivotArea.Row), Field("Cost", PivotArea.Value), Field("Kind", PivotArea.Row), Field("Date", PivotArea.None, format: "yyyy") }) pivot.Fields.Add(field);
        var chooser = new UiPivotFields { Table = pivot, Width = 320 };
        Show(window, new DockPanel { Children = { chooser, pivot } }, 1000, 500);
        Assert.False(Named<Button>(chooser, "Move Panel up").IsEnabled);
        Named<Button>(chooser, "Move Kind up").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Wpf.Settle();
        Assert.Equal(["Kind", "Panel"], pivot.Fields.Where(f => f.Area == PivotArea.Row).Select(f => f.Path));
        Assert.Equal("Kind, Panel", pivot.Columns[0].Header);

        Named<ComboBox>(chooser, "Place of Date").SelectedIndex = 1;
        Wpf.Settle();
        Assert.Equal(PivotArea.Column, pivot.Fields[3].Area);
        Assert.Equal(["Kind, Panel", "Cost: 2025", "Cost: 2026", "Cost: Total"], Headers(pivot));
        // The places are named in the lists too, so only the headings count.
        Assert.DoesNotContain(Wpf.Descendants(chooser).OfType<TextBlock>(), t => t.Text == "Hidden" && AutomationProperties.GetHeadingLevel(t) != AutomationHeadingLevel.None);

        Named<ComboBox>(chooser, "What is made of Cost").SelectedIndex = 4;
        Wpf.Settle();
        Assert.Equal(SummaryKind.Max, pivot.Fields.Single(f => f.Path == "Cost").Summary);
        Assert.Equal("Cost, highest: 2025", Headers(pivot)[1]);

        pivot.Fields.Clear();
        Wpf.Settle();
        Assert.Contains(Wpf.Descendants(chooser).OfType<TextBlock>(), t => t.Text == "None, so the rows are counted");
    });

    [Fact]
    public void Focus_stays_with_the_field_that_moves() => Wpf.Run(window =>
    {
        var pivot = new UiPivotTable { Source = Parts() };
        foreach (var field in new[] { Field("Panel", PivotArea.Row), Field("Kind", PivotArea.Row) }) pivot.Fields.Add(field);
        var chooser = Show(window, new UiPivotFields { Table = pivot }, 360, 400);
        window.Activate();
        var up = Named<Button>(chooser, "Move Kind up");
        Keyboard.Focus(up);
        up.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Wpf.Settle();
        // Up has no more to do, so the focus is on the button beside it.
        Assert.Equal("Move Kind down", AutomationProperties.GetName((DependencyObject)Keyboard.FocusedElement));
    });
}
