using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Table;
using UILibrary.Wpf.Theming;

namespace UILibrary.Wpf.Tests;

/// <summary>What the shortcuts taken for speed must not change. They count work, not time, so that a busy computer cannot fail them.</summary>
public class PerformanceTests
{
    private static UiTable Show(Window window, ObservableCollection<TableTests.Row> rows)
    {
        var amount = new UiNumberColumn { Header = "Amount", Binding = new Binding("Amount") };
        UiColumn.SetSummary(amount, SummaryKind.Sum);
        var table = new UiTable
        {
            AutoGenerateColumns = false, CanUserAddRows = false, ItemsSource = rows,
            Columns = { new DataGridTextColumn { Header = "Name", Binding = new Binding("Name") }, amount },
        };
        window.Content = table;
        Wpf.Settle();
        return table;
    }

    private static ObservableCollection<TableTests.Row> Rows(int count) =>
        new(Enumerable.Range(1, count).Select(i => new TableTests.Row { Name = "Row " + i, Amount = 1 }));

    [Fact]
    public void Selecting_rows_updates_the_status_but_not_the_summaries() => Wpf.Run(window =>
    {
        var table = Show(window, Rows(20));
        var refreshes = 0;
        table.SummariesChanged += () => refreshes++;
        table.SelectedItems.Add(table.Items[0]);
        table.SelectedItems.Add(table.Items[1]);
        Wpf.Settle();
        Assert.Equal("20 rows  ·  2 selected", table.StatusText);
        Assert.Equal(0, refreshes);
    });

    [Fact]
    public void The_row_for_new_items_is_not_counted() => Wpf.Run(window =>
    {
        var table = Show(window, Rows(3));
        table.CanUserAddRows = true;
        table.RefreshSummaries();
        Assert.Equal(4, table.Items.Count);
        Assert.Equal("3 rows", table.StatusText);
        Assert.Equal("3", table.Summaries.Single().Text);
    });

    [Fact]
    public void Summaries_of_a_large_table_rest_between_changes_and_end_up_right() => Wpf.Run(window =>
    {
        var rows = Rows(30_000);
        var table = Show(window, rows);
        var refreshes = 0;
        table.SummariesChanged += () => refreshes++;
        for (var i = 0; i < 200; i++)
        {
            rows.Add(new() { Name = "New", Amount = 1 });
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
            Assert.Equal($"{30_001 + i:N0} rows", table.StatusText); // the count never waits
        }
        Assert.InRange(refreshes, 0, 100);
        var patience = Stopwatch.StartNew();
        while (table.Summaries.Single().Text != "30200" && patience.Elapsed < TimeSpan.FromSeconds(20)) Wpf.Settle();
        Assert.Equal("30200", table.Summaries.Single().Text);
    });

    [Fact]
    public void The_kept_drawing_of_a_diagram_is_never_out_of_date() => Wpf.Run(window =>
    {
        var definition = GenericSymbols.All.First(d => d.Terminals.Count >= 2);
        var document = new WiringDocument();
        var a = document.AddDevice(definition, new Point(0, 0));
        var b = document.AddDevice(definition, new Point(200, 0));
        var wire = document.Connect(new(a.Id, definition.Terminals[0].Id), new(b.Id, definition.Terminals[^1].Id));
        var diagram = new UiWiringDiagram { Document = document };
        window.Content = diagram;
        Wpf.Settle();
        var surface = Wpf.Descendants(diagram).OfType<WiringDiagramSurface>().Single();
        byte[] Pixels()
        {
            Wpf.Settle();
            // The picture includes the surface's distance from the edge of its parent.
            var corner = VisualTreeHelper.GetOffset(surface) + new Vector(surface.ActualWidth, surface.ActualHeight);
            var bitmap = new RenderTargetBitmap((int)corner.X, (int)corner.Y, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(surface);
            var pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
            bitmap.CopyPixels(pixels, bitmap.PixelWidth * 4, 0);
            return pixels;
        }
        var before = Pixels();
        void Check(string what, Action change)
        {
            change();
            var kept = Pixels();
            Assert.False(before.AsSpan().SequenceEqual(kept), what + ": nothing changed");
            surface.ForgetDrawings();
            surface.InvalidateVisual();
            Assert.True(kept.AsSpan().SequenceEqual(Pixels()), what + ": out of date");
            before = kept;
        }
        Check("select a device", () => diagram.Select(a.Id));
        Check("select a wire", () => diagram.Select(wire.Id));
        Check("deselect", () => diagram.Select(Array.Empty<string>()));
        Check("tag", () => document.SetTag(a.Id, "-X99"));
        Check("wire color", () => document.UpdateWire(wire.Id, w => w with { ColorOverride = "RD" }));
        Check("wire number", () => document.UpdateWire(wire.Id, w => w with { Number = "4711" }));
        Check("move", () => document.MoveDevices([b.Id], new Vector(0, 60)));
        Check("undo", document.Undo);
        Check("page", () => document.Sheet = new DiagramSheet(PaperSizes.All[0]));
        Check("fit the page", surface.ZoomToFit);
        Check("watermark", () => document.Watermark = new DiagramWatermark { Text = new WatermarkText("DRAFT") });
        Check("zoom", () => surface.ZoomAt(new Point(100, 100), 1.3));
        diagram.Select(a.Id);
        Pixels();
        Check("drag", () => surface.PreviewMove(new Vector(40, 40)));
        Check("drag further", () => surface.PreviewMove(new Vector(80, 40)));
        Check("accent", () => ThemeManager.Apply(window, ThemeManager.ModernDark, Colors.Orange));
        Check("theme", () => ThemeManager.Apply(window, ThemeManager.ModernLight));
        Check("another theme", () => ThemeManager.Apply(window, ThemeManager.Paper));
        Check("font", () => diagram.FontFamily = new FontFamily("Courier New"));
    });

    [Fact]
    public void Routes_kept_over_an_edit_equal_routing_from_scratch() => Parallel.For(1, 5, seed => CheckKeptRoutes(seed, steps: 20));

    private static void CheckKeptRoutes(int seed, int steps)
    {
        var random = new Random(seed);
        var definitions = DeviceLibrary.CreateDefault().Definitions.Where(d => d.Terminals.Count is >= 2 and < 30).ToArray();
        var document = new WiringDocument();
        TerminalRef Terminal()
        {
            var device = document.Devices[random.Next(document.Devices.Count)];
            return new(device.Id, device.Definition.Terminals[random.Next(device.Definition.Terminals.Count)].Id);
        }
        // Now and then on top of one another and off the grid, where routing takes its fallbacks.
        Point Place() => new(random.Next(1400), random.Next(1100));
        void Connect()
        {
            var (a, b) = (Terminal(), Terminal());
            if (document.WhyNotConnect(a, b) is null) document.Connect(a, b);
        }
        for (var i = 0; i < 25; i++) document.AddDevice(definitions[random.Next(definitions.Length)], Place());
        for (var i = 0; i < 40; i++) Connect();
        WireRouter.RoutesOf(document.State);
        int kept = 0, wires = 0;
        for (var step = 0; step < steps; step++)
        {
            document.SnapToGrid = random.Next(4) > 0;
            var device = document.Devices[random.Next(document.Devices.Count)].Id;
            switch (random.Next(10))
            {
                case 0: document.AddDevice(definitions[random.Next(definitions.Length)], Place()); break;
                case 1: document.Delete([device]); break;
                case 2: document.Delete([document.Wires[random.Next(document.Wires.Count)].Id]); break;
                case 3 or 4: Connect(); break;
                case 5: document.Undo(); break;
                case 6: document.SetTag(device, "-T" + step); break;
                case 7:
                    var moved = document.Wires[random.Next(document.Wires.Count)];
                    if (moved.Path is not null && random.Next(3) == 0) document.ResetWirePaths([moved.Id]);
                    else document.MoveWirePart(moved.Id, random.Next(document.RouteOf(moved.Id).Count - 1), random.Next(-8, 9) * 10);
                    break;
                case 8: document.Rotate([device], random.Next(1, 4) * 90); break;
                default: document.MoveDevices([device], new Vector(random.Next(-90, 90), random.Next(-90, 90))); break;
            }
            // Several edits in a row without drawing, too.
            if (random.Next(4) == 0) continue;
            var routes = WireRouter.RoutesOf(document.State);
            var scratch = WireRouter.Route(document.State);
            Assert.Equal(scratch.Count, routes.Count);
            foreach (var (id, route) in scratch) Assert.Equal(route, routes[id]);
            kept += document.Wires.Count - WireRouter.SearchedIn(document.State);
            wires += document.Wires.Count;
        }
        Assert.True(kept > 0, $"kept {kept} of {wires}");
    }

    [Fact]
    public void Moving_a_device_leaves_wires_elsewhere_alone()
    {
        var definition = GenericSymbols.All.First(d => d.Terminals.Count >= 2);
        var document = new WiringDocument();
        for (var i = 0; i < 20; i++)
        {
            var a = document.AddDevice(definition, new Point(0, i * 400));
            var b = document.AddDevice(definition, new Point(200, i * 400));
            document.Connect(new(a.Id, definition.Terminals[0].Id), new(b.Id, definition.Terminals[^1].Id));
        }
        WireRouter.RoutesOf(document.State);
        document.MoveDevices([document.Devices[0].Id], new Vector(20, 0));
        Assert.Equal(1, WireRouter.SearchedIn(document.State));
    }
}
