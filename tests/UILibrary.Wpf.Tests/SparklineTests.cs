using System.Collections;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using UILibrary.Wpf.Instruments;
using UILibrary.Wpf.Reports;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Tests;

public class SparklineTests
{
    private const int Width = 100, Height = 40;

    private static UiSparkline Show(Window window, IEnumerable? values, SparklineKind kind = SparklineKind.Line)
    {
        var line = new UiSparkline { Values = values, Kind = kind, Width = Width, Height = Height };
        window.Content = line;
        Wpf.Settle();
        return line;
    }

    /// <summary>Where a brush of the theme shows, as columns and rows of pixels.</summary>
    private static List<(int X, int Y)> Find(FrameworkElement element, string brush)
    {
        var color = ((SolidColorBrush)element.FindResource("Ui.Brush." + brush)).Color;
        var bitmap = new RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen()) context.DrawRectangle(new VisualBrush(element) { Stretch = Stretch.None }, null, new Rect(element.RenderSize));
        bitmap.Render(visual);
        var bytes = new byte[Width * Height * 4];
        bitmap.CopyPixels(bytes, Width * 4, 0);
        return [.. Enumerable.Range(0, Width * Height).Where(i => bytes[i * 4 + 2] == color.R && bytes[i * 4 + 1] == color.G && bytes[i * 4] == color.B).Select(i => (i % Width, i / Width))];
    }

    [Fact]
    public void A_line_goes_from_the_oldest_to_the_latest_value() => Wpf.Run(window =>
    {
        var line = Show(window, new[] { 1, 2, 3, 4, 5 });
        var drawn = Find(line, "AccentText");
        Assert.True(drawn.Where(p => p.X < 20).Average(p => p.Y) > drawn.Where(p => p.X > 80).Average(p => p.Y) + 20);
        // The last value has a dot.
        Assert.True(drawn.Count(p => p.X > 92) > 10);
        line.ShowLast = false;
        Wpf.Settle();
        Assert.True(Find(line, "AccentText").Count(p => p.X > 92) < 10);
    });

    [Fact]
    public void Lists_of_any_numbers_work_and_other_lists_say_what_is_wrong() => Wpf.Run(window =>
    {
        var line = Show(window, null);
        Assert.Equal("No data", line.Description);
        foreach (var values in new IEnumerable[] { new[] { 1m, 3m, 2m }, new float?[] { 1, 3, null, 2 }, new ArrayList { 1, 3.0, 2L }, new[] { new TrendPoint(DateTime.Today, 1), new(DateTime.Today.AddDays(1), 3), new(DateTime.Today.AddDays(2), 2) } })
        {
            line.Values = values;
            Assert.Equal("Latest 2, lowest 1, highest 3", line.Description);
        }
        line.Values = new[] { DateTimeOffset.Now };
        Assert.Contains("TrendSeries", Assert.Throws<ArgumentException>(() => line.Description).Message);
        line.Values = null;
    });

    [Fact]
    public void Numbers_can_be_written_in_xaml() => Wpf.Run(_ =>
    {
        var line = (UiSparkline)XamlReader.Parse("<ui:UiSparkline xmlns:ui=\"urn:uilibrary:wpf\" Values=\"1 2.5 -3\" Unit=\"bar\" />");
        Assert.Equal([1, 2.5, -3], line.Values!.Cast<double>());
        Assert.EndsWith("bar", line.Description);
    });

    [Fact]
    public void A_missing_value_is_a_gap_and_a_steady_value_is_in_the_middle() => Wpf.Run(window =>
    {
        var line = Show(window, new[] { 5, 5, double.NaN, double.NaN, double.NaN, 5, 5 });
        var drawn = Find(line, "AccentText");
        Assert.DoesNotContain(drawn, p => p.X is > 25 and < 75);
        Assert.All(drawn, p => Assert.InRange(p.Y, Height / 2 - 4, Height / 2 + 4));
        line.Values = new[] { 1, double.PositiveInfinity, 2, double.NaN };
        Wpf.Settle();
        Assert.Equal("Latest no signal, lowest 1, highest 2", line.Description);
        Assert.NotEmpty(Find(line, "AccentText")); // lone values are dots
    });

    [Fact]
    public void Columns_start_at_zero_and_the_last_one_stands_out() => Wpf.Run(window =>
    {
        var chart = Show(window, new[] { 10, -10, 0, 10 }, SparklineKind.Columns);
        var others = Find(chart, "BorderStrong");
        var middle = Height / 2;
        Assert.All(others.Where(p => p.X < 25), p => Assert.True(p.Y <= middle));
        Assert.All(others.Where(p => p.X is > 28 and < 48), p => Assert.True(p.Y >= middle - 1));
        Assert.InRange(others.Count(p => p.X is > 52 and < 72), 1, 30); // zero is a thin mark
        Assert.All(Find(chart, "AccentText"), p => Assert.True(p.X > 72));
        chart.Values = new[] { 100, 101 };
        Wpf.Settle();
        // Nearly equal amounts look nearly equal.
        Assert.True(Find(chart, "BorderStrong").Select(p => p.Y).Distinct().Count() > 28);
    });

    [Fact]
    public void Thousands_of_values_keep_their_peak() => Wpf.Run(window =>
    {
        var values = new double[20_000];
        values[12_345] = 9;
        foreach (var kind in Enum.GetValues<SparklineKind>())
        {
            var chart = Show(window, values, kind);
            Assert.Contains(Find(chart, kind == SparklineKind.Line ? "AccentText" : "BorderStrong"), p => p.Y < 12 && p.X is > 55 and < 68);
        }
    });

    [Fact]
    public void The_normal_range_is_a_band_and_the_mark_shows_a_value_outside() => Wpf.Run(window =>
    {
        var line = Show(window, new[] { 0, 10, 5 });
        Assert.Empty(Find(line, "Control"));
        (line.NormalFrom, line.NormalTo) = (4, 6);
        Wpf.Settle();
        Assert.All(Find(line, "Control"), p => Assert.InRange(p.Y, 15, 25));
        Assert.NotEmpty(Find(line, "Control"));
        Assert.Empty(Find(line, "Signal.Danger"));
        line.Values = new[] { 0, 10, 8 };
        Wpf.Settle();
        Assert.NotEmpty(Find(line, "Signal.Danger"));
        Assert.Equal("Latest 8, outside the normal range, lowest 0, highest 10", line.Description);
        line.NormalTo = double.NaN;
        Wpf.Settle();
        Assert.Contains(Find(line, "Control"), p => p.Y == 0); // open at the top
        (line.NormalFrom, line.NormalTo) = (50, 60);
        Wpf.Settle();
        Assert.Empty(Find(line, "Control"));
    });

    [Fact]
    public void New_values_show_and_the_data_does_not_keep_the_chart_alive() => Wpf.Run(window =>
    {
        var list = new ObservableCollection<double> { 1, 2 };
        var line = Show(window, list);
        list.Add(7);
        Assert.StartsWith("Latest 7", line.Description);
        var series = new TrendSeries("A") { { DateTime.Today, 3 } };
        line.Values = series;
        series.Add(DateTime.Today.AddHours(1), 4);
        Assert.Equal("Latest 4, lowest 3, highest 4", line.Description);
        list.Add(9); // no longer shown
        Assert.StartsWith("Latest 4", line.Description);

        var (gone, other) = (Make(list), Make(series));
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(gone.IsAlive || other.IsAlive);

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static WeakReference Make(IEnumerable values) => new(new UiSparkline { Values = values });
    });

    [Fact]
    public void Screen_readers_get_the_numbers() => Wpf.Run(window =>
    {
        var line = Show(window, new[] { 1.25, 3 });
        (line.Label, line.Unit, line.Format) = ("Suction", "bar", "0.0");
        var peer = UIElementAutomationPeer.CreatePeerForElement(line);
        Assert.Equal("Suction", peer.GetName());
        Assert.Equal($"Latest {3:0.0} bar, lowest {1.3:0.0} bar, highest {3:0.0} bar", ((IValueProvider)peer.GetPattern(PatternInterface.Value)).Value);
        Assert.False(line.Focusable);
    });

    private sealed record Row(string Name, double[] History) { public double Latest => History[^1]; }

    private static (UiTable Table, UiSparklineColumn Column) Table(Window window)
    {
        var column = new UiSparklineColumn { Header = "Trend", Binding = new Binding("History"), Unit = "bar", NormalTo = 8, Width = 120 };
        var table = new UiTable
        {
            AutoGenerateColumns = false, CanUserAddRows = false, Columns = { new DataGridTextColumn { Header = "Name", Binding = new Binding("Name") { Mode = BindingMode.OneWay } }, column },
            ItemsSource = new List<Row> { new("One", [1, 2, 3]), new("Two", [4, 9]) },
        };
        window.Content = table;
        Wpf.Settle();
        return (table, column);
    }

    [Fact]
    public void A_table_column_shows_one_in_every_row() => Wpf.Run(window =>
    {
        var (table, column) = Table(window);
        var lines = Wpf.Descendants(table).OfType<UiSparkline>().ToList();
        Assert.Equal(["Latest 3 bar, lowest 1 bar, highest 3 bar", "Latest 9 bar, outside the normal range, lowest 4 bar, highest 9 bar"], lines.Select(l => l.Description));
        Assert.All(lines, l => Assert.Equal("Trend", l.Label));
        Assert.False(column.CanUserSort);
        Assert.False(UiColumn.GetCanFilter(column));
        table.SearchText = "Double"; // the name of the type is no text of the row
        Wpf.Settle();
        Assert.Empty(table.Items);
        table.SearchText = "two";
        Wpf.Settle();
        Assert.Single(table.Items);
    });

    [Fact]
    public void Exports_leave_the_column_out_unless_it_gives_a_value_and_prints_draw_it() => Wpf.Run(window =>
    {
        var (table, column) = Table(window);
        Assert.Equal(["Name"], TableData.Read(table).Headers);
        column.ClipboardContentBinding = new Binding("Latest") { Mode = BindingMode.OneWay };
        var data = TableData.Read(table);
        Assert.Equal(["Name", "Trend"], data.Headers);
        Assert.Equal([3.0, 9.0], data.Rows.Select(r => r[1]));
        var copy = (UiSparklineColumn)TableCopy.Create(column);
        Assert.Equal((8, "bar"), (copy.NormalTo, copy.Unit));
        var page = new UiReport().Add(table).CreateDocument().Pages.Single().Child;
        Assert.Equal(2, Wpf.Descendants(page).OfType<UiSparkline>().Count(l => l.ActualWidth > 50));
    });
}
