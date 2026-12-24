using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Linq;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Instruments;
using UILibrary.Wpf.Reports;
using UILibrary.Wpf.Table;
using UILibrary.Wpf.Theming;

namespace UILibrary.Wpf.Tests;

public class PrintButtonTests
{
    private sealed class Line
    {
        public string Tag { get; set; } = "";
        public decimal Price { get; set; }
        public double Done { get; set; }
        public DateTime Date { get; set; } = new(2026, 12, 22);
        public bool Paid { get; set; }
        public int Kind { get; set; } = 1;
        public long Serial { get; set; } = 12345678901234567;
    }

    private sealed class PrintButton : UiPrintButton
    {
        public UiPrintPreview? Preview;
        public (FixedDocument Document, string Name)? Printed;
        public string? Question, Problem;
        public bool Answer = true;
        protected override bool Confirm(string question) { Question = question; return Answer; }
        protected override void ShowProblem(string message) => Problem = message;
        protected override void Show(UiPrintPreview preview)
        {
            Preview = preview;
            (preview.WindowStartupLocation, preview.Left, preview.ShowActivated, preview.ShowInTaskbar) = (WindowStartupLocation.Manual, -10000, false, false);
            base.Show(preview);
        }
        protected override void Print(FixedDocument document, string name) => Printed = (document, name);
    }

    private sealed class ExportButton : UiExportButton
    {
        public string? Path, Offered, Filter, Problem;
        protected override string? AskForFile(string name, string filter) { (Offered, Filter) = (name, filter); return Path; }
        protected override void ShowProblem(string message) => Problem = message;
    }

    private sealed class Upper : IValueConverter
    {
        public object? Convert(object? value, Type t, object? p, CultureInfo c) => value?.ToString()?.ToUpperInvariant();
        public object ConvertBack(object? value, Type t, object? p, CultureInfo c) => throw new NotSupportedException();
    }

    private static void Click(ButtonBase button)
    {
        ((IInvokeProvider)new ButtonAutomationPeer((Button)button)).Invoke();
        Wpf.Settle();
    }

    private static UiTable Table(int rows)
    {
        var table = new UiTable { Title = "Lines", AutoGenerateColumns = false, CanUserAddRows = true };
        table.Columns.Add(new DataGridTextColumn { Header = "Tag", Binding = new Binding("Tag") });
        table.Columns.Add(new UiNumberColumn { Header = new TextBlock { Text = "Price" }, Binding = new Binding("Price") { StringFormat = "C2" } });
        table.Columns.Add(new UiProgressColumn { Header = "Done", Binding = new Binding("Done") { StringFormat = "{0:0}%" } });
        table.Columns.Add(new DataGridTextColumn { Header = "Date", Binding = new Binding("Date") { StringFormat = "d" } });
        table.Columns.Add(new DataGridCheckBoxColumn { Header = "Paid", Binding = new Binding("Paid") });
        table.Columns.Add(new DataGridTextColumn { Header = "Hidden", Binding = new Binding("Tag"), Visibility = Visibility.Collapsed });
        table.Columns.Add(new DataGridTemplateColumn { Header = "Button" });
        table.Columns.Add(new DataGridTextColumn { Header = "Loud", Binding = new Binding("Tag") { Converter = new Upper() } });
        table.Columns.Add(new DataGridComboBoxColumn { Header = "Kind", SelectedValueBinding = new Binding("Kind"), SelectedValuePath = "Key", DisplayMemberPath = "Value",
            ItemsSource = new Dictionary<int, string> { [1] = "First", [2] = "Second" } });
        table.Columns.Add(new DataGridTextColumn { Header = "Serial", Binding = new Binding("Serial") });
        table.ItemsSource = Enumerable.Range(1, rows).Select(i => new Line { Tag = $"-k{i}", Price = i * 1000.5m, Done = i, Paid = i % 2 == 0 }).ToList();
        return table;
    }

    private static string Text(DependencyObject root) => string.Join("|", Wpf.Descendants(root).OfType<TextBlock>().Select(t => new TextRange(t.ContentStart, t.ContentEnd).Text));

    // ---- Print ----

    [Fact]
    public void Print_opens_a_preview_with_the_rows_shown_in_the_theme_of_the_window() => Wpf.Run(window =>
    {
        ThemeManager.Apply(window, ThemeManager.ModernLight, Colors.Green);
        var table = Table(80);
        var button = new PrintButton { Target = table };
        window.Content = new DockPanel { Children = { button, table } };
        Wpf.Settle();
        table.RowFilter = r => ((Line)r).Done > 70;
        Assert.Equal("Print", button.Content);
        Click(button);
        Assert.Null(button.Problem);
        var preview = button.Preview!;
        Wpf.Settle();
        var theme = Assert.Single(preview.Resources.MergedDictionaries.OfType<ThemeResources>());
        Assert.Equal((ThemeManager.ModernLight, (Color?)Colors.Green), (theme.Theme, theme.Accent));
        var pages = ((FixedDocument)preview.Viewer.Document).Pages;
        Assert.Equal(10, pages.SelectMany(p => Wpf.Descendants(p.Child).OfType<DataGridRow>()).Count());
        Assert.True(pages[0].Child.IsVisible);
        // The title is not repeated above the table.
        Assert.Equal(2, Text(pages[0].Child).Split('|').Count(t => t == "Lines")); // heading and footer
        Assert.Contains("1 of 1", Text(preview.Viewer));
        // Every button of the toolbar has something to do.
        foreach (var tool in Wpf.Descendants(preview.Viewer).OfType<ButtonBase>().Where(b => b.Command is not null && b.TemplatedParent == preview.Viewer))
            Assert.True(((RoutedCommand)tool.Command).CanExecute(tool.CommandParameter, tool) || tool.ToolTip is "Previous page" or "Next page", tool.ToolTip as string);
        foreach (var command in new[] { ApplicationCommands.Find, NavigationCommands.IncreaseZoom, NavigationCommands.DecreaseZoom, DocumentViewer.FitToHeightCommand })
            command.Execute(null, preview.Viewer);
        preview.Close();
    });

    [Fact]
    public void Turning_the_paper_makes_the_pages_again() => Wpf.Run(window =>
    {
        var button = new PrintButton { Target = Table(60) };
        var asked = 0;
        button.Printing += (_, e) => { asked++; e.Report.Title = "Mine"; e.Report.Add(new TextBlock { Text = "extra" }); };
        window.Content = new DockPanel { Children = { button, button.Target } };
        Wpf.Settle();
        Click(button);
        var viewer = button.Preview!.Viewer;
        var upright = (FixedDocument)viewer.Document;
        var turn = Wpf.Descendants(viewer).OfType<ToggleButton>().First(t => t.Content as string == "Landscape");
        Assert.True(turn.IsVisible);
        ((IToggleProvider)new ToggleButtonAutomationPeer(turn)).Toggle();
        Wpf.Settle();
        var turned = (FixedDocument)viewer.Document;
        Assert.NotSame(upright, turned);
        Assert.True(turned.Pages[0].Child.Width > turned.Pages[0].Child.Height);
        Assert.Equal(60, turned.Pages.SelectMany(p => Wpf.Descendants(p.Child).OfType<DataGridRow>()).Count());
        Assert.Contains("extra", Text(turned.Pages[^1].Child));
        Assert.Contains("Mine", Text(turned.Pages[0].Child));
        Assert.Equal(2, asked);
        button.Preview.Close();
    });

    [Fact]
    public void Without_preview_it_prints_at_once_and_the_app_can_cancel_or_supply_pages() => Wpf.Run(window =>
    {
        var button = new PrintButton { ShowPreview = false };
        window.Content = button;
        Wpf.Settle();
        Click(button);
        Assert.Equal("There is nothing to print.", button.Problem);
        var own = new FixedDocument();
        PrintingEventHandler supply = (_, e) => e.Document = own;
        button.Printing += supply;
        Click(button);
        Assert.Same(own, button.Printed!.Value.Document);
        button.Printing -= supply;
        button.Printed = null;
        button.Printing += (_, e) => e.Cancel = true;
        Click(button);
        Assert.Null(button.Printed);
        Assert.Null(button.Preview);
    });

    [Fact]
    public void A_long_table_asks_first() => Wpf.Run(window =>
    {
        var button = new PrintButton { Target = Table(1001), Answer = false };
        window.Content = button;
        Click(button);
        Assert.Contains("rows", button.Question);
        Assert.Null(button.Preview);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_diagram_prints_on_its_sheet_or_shrinks_to_the_usual_paper(bool hasSheet) => Wpf.Run(window =>
    {
        var diagram = new UiWiringDiagram();
        diagram.Document.AddDevice(diagram.Library!.Find("motor-3ph")!, new Point(100, 100));
        diagram.Document.AddDevice(diagram.Library.Find("motor-3ph")!, new Point(4000, 100));
        if (hasSheet) diagram.Document.Sheet = new DiagramSheet(PaperSizes.Find("A3")!);
        var button = new PrintButton { Target = diagram, ShowPreview = false };
        window.Content = new DockPanel { Children = { button, diagram } };
        Wpf.Settle();
        Click(button);
        var page = Assert.Single(button.Printed!.Value.Document.Pages).Child;
        var paper = hasSheet ? PaperSizes.Find("A3")! : Printer.UsualPaper;
        Assert.Equal(paper.HeightInMillimeters, page.Width * 25.4 / 96, 1);
        Assert.Equal(paper.WidthInMillimeters, page.Height * 25.4 / 96, 1);
        var drawing = Wpf.Descendants(page).OfType<WiringDiagramSurface>().Single();
        var bounds = drawing.TransformToAncestor(page).TransformBounds(new Rect(drawing.RenderSize));
        Assert.True(bounds.Right <= page.Width + 1 && bounds.Bottom <= page.Height + 1, bounds.ToString());
        Assert.False(button.Create(SheetOrientation.Portrait)!.Value.CanTurn);
    });

    [Fact]
    public void A_dark_chart_prints_on_white_and_stays_dark_on_screen() => Wpf.Run(window =>
    {
        var chart = new UiBarChart { Label = "Energy", Width = 400, Height = 200 };
        chart.Items.Add(new BarItem("Pump", 5));
        // Not in a corner, and partly out of view.
        window.Content = new ScrollViewer { Height = 200, Content = new Border { Padding = new Thickness(50), Child = chart } };
        Wpf.Settle();
        var before = ((SolidColorBrush)chart.Foreground).Color;
        var picture = Printer.Picture(chart);
        Assert.Equal((1200, 600), (picture.PixelWidth, picture.PixelHeight));
        Assert.Equal(400, picture.Width, 0.5);
        var pixels = new byte[1200 * 600 * 4];
        picture.CopyPixels(pixels, 1200 * 4, 0);
        Assert.Equal([255, 255, 255, 255], pixels[..4]);
        bool HasDark(int fromRow, int rows) => Enumerable.Range(fromRow * 1200, rows * 1200).Any(i => pixels[4 * i] + pixels[4 * i + 1] + pixels[4 * i + 2] < 300);
        Assert.True(HasDark(0, 60), "title is missing");
        Assert.True(HasDark(540, 60), "names below are missing");
        Assert.Equal(before, ((SolidColorBrush)chart.Foreground).Color);
        Assert.Empty(chart.Resources.MergedDictionaries);
        Assert.Throws<InvalidOperationException>(() => Printer.Picture(new UiBarChart()));
        Assert.Throws<ArgumentException>(() => Printer.Picture(new Button()));
    });

    [Fact]
    public void Tables_and_diagrams_show_their_buttons_when_asked_and_Printing_bubbles() => Wpf.Run(window =>
    {
        var table = Table(3);
        window.Content = table;
        Wpf.Settle();
        var print = Wpf.Descendants(table).OfType<UiPrintButton>().Single();
        var export = Wpf.Descendants(table).OfType<UiExportButton>().Single();
        Assert.False(print.IsVisible || export.IsVisible);
        (table.ShowPrintButton, table.ShowExportButton) = (true, true);
        Wpf.Settle();
        Assert.True(print.IsVisible && export.IsVisible);
        Assert.Same(table, print.Target);
        var heard = 0;
        UiPrintButton.AddPrintingHandler(table, (_, _) => heard++);
        Assert.NotNull(print.Create(SheetOrientation.Portrait));
        Assert.Equal(1, heard);

        var diagram = new UiWiringDiagram { ShowPrintButton = true, ShowExportButton = true, ShowPartsListButton = true };
        window.Content = diagram;
        Wpf.Settle();
        Assert.Same(diagram, Wpf.Descendants(diagram).OfType<UiPrintButton>().Single(b => b.IsVisible).Target);
        Assert.Same(diagram, Wpf.Descendants(diagram).OfType<UiExportButton>().Single(b => b.IsVisible).Target);
    });

    // ---- Export ----

    private static XElement[] Cells(byte[] file, out XDocument styles)
    {
        using var zip = new ZipArchive(new MemoryStream(file));
        XDocument Part(string name) { using var s = zip.GetEntry(name)!.Open(); return XDocument.Load(s); }
        foreach (var entry in zip.Entries) Part(entry.FullName);
        styles = Part("xl/styles.xml");
        return [.. Part("xl/worksheets/sheet1.xml").Descendants().Where(e => e.Name.LocalName == "c")];
    }

    [Fact]
    public void Excel_gets_the_rows_shown_as_numbers_dates_and_text() => Wpf.Run(window =>
    {
        var table = Table(12);
        window.Content = table;
        Wpf.Settle();
        table.SearchText = "-k1";
        table.SortBy(table.Columns[1], System.ComponentModel.ListSortDirection.Descending);
        table.Columns[1].SortMemberPath = "Price";
        Wpf.Settle();
        var stream = new MemoryStream();
        UiExport.WriteExcel(table, stream);
        var cells = Cells(stream.ToArray(), out var styles).ToDictionary(c => (string)c.Attribute("r")!);
        // The column with only a button and the hidden one are left out.
        Assert.Equal(["Tag", "Price", "Done", "Date", "Paid", "Loud", "Kind", "Serial"], "ABCDEFGH".Select(c => cells[c + "1"].Value));
        Assert.False(cells.ContainsKey("I1"));
        Assert.Equal(4, cells.Keys.Count(k => k[0] == 'A') - 1); // -k1, -k10, -k11, -k12
        var first = cells.Single(c => c.Key[0] == 'A' && c.Value.Value == "-k12").Key[1..];
        Assert.Equal("inlineStr", (string?)cells["A" + first].Attribute("t"));
        Assert.Equal("12006.0", cells["B" + first].Value);
        Assert.Equal(new DateTime(2026, 12, 22).ToOADate().ToString(CultureInfo.InvariantCulture), cells["D" + first].Value);
        Assert.Equal(("b", "1"), ((string?)cells["E" + first].Attribute("t"), cells["E" + first].Value));
        Assert.Equal("-K12", cells["F" + first].Value);
        Assert.Equal("First", cells["G" + first].Value);
        Assert.Equal("inlineStr", (string?)cells["H" + first].Attribute("t")); // too long for a number in Excel
        Assert.Equal("12345678901234567", cells["H" + first].Value);
        var formats = styles.Descendants().Where(e => e.Name.LocalName == "numFmt").Select(e => (string)e.Attribute("formatCode")!);
        Assert.Equal(["\"$\"#,##0.00", "0\"%\""], formats);
    });

    [Theory]
    [InlineData("N0", "#,##0")]
    [InlineData("F3", "0.000")]
    [InlineData("P1", "0.0%")]
    [InlineData("{0:N1} kW", "#,##0.0\" kW\"")]
    [InlineData("{}{0:0.0} °C", "0.0\" °C\"")]
    [InlineData("#,##0.00", "#,##0.00")]
    [InlineData("0;(0)", null)]
    [InlineData("X4", null)]
    [InlineData("", null)]
    public void Formats_carry_over_to_Excel_where_it_has_them(string format, string? expected) =>
        Assert.Equal(expected, ExcelWriter.NumberFormat(format, CultureInfo.GetCultureInfo("en-US")));

    [Theory]
    [InlineData("en-US", "Tag,Price,", "-k1,1000.5,1,12/22/2026")]
    [InlineData("de-DE", "Tag;Price;", "-k1;1000,5;1;22.12.2026")]
    public void Csv_uses_the_separators_of_the_region(string culture, string header, string row) => Wpf.Run(window =>
    {
        CultureInfo.CurrentCulture = new CultureInfo(culture, useUserOverride: false);
        var table = Table(1);
        window.Content = table;
        Wpf.Settle();
        var stream = new MemoryStream();
        UiExport.WriteCsv(table, stream);
        Assert.Equal([0xEF, 0xBB, 0xBF], stream.ToArray()[..3]);
        var lines = Encoding.UTF8.GetString(stream.ToArray()[3..]).Split("\r\n");
        Assert.StartsWith(header, lines[0]);
        Assert.StartsWith(row, lines[1]);
        ((Line)table.Items[0]!).Tag = "a \"b\"; c,\nd";
        stream = new MemoryStream();
        UiExport.WriteCsv(table, stream);
        Assert.Contains("\"a \"\"b\"\"; c,\nd\"", Encoding.UTF8.GetString(stream.ToArray()));
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
    });

    [Fact]
    public void The_export_button_saves_what_the_file_name_asks_for_and_keeps_the_old_file_on_a_problem() => Wpf.Run(window =>
    {
        var folder = Directory.CreateTempSubdirectory("uilibrary-").FullName;
        try
        {
            var table = Table(2);
            table.Title = "A/B: lines";
            var chart = new UiBarChart { Label = "Energy", Height = 100 };
            chart.Items.Add(new BarItem("Pump", 5));
            var button = new ExportButton { Target = table };
            window.Content = new StackPanel { Children = { button, table, chart } };
            Wpf.Settle();
            Click(button); // canceled
            Assert.Equal("A_B_ lines", button.Offered);
            Assert.Contains("*.xlsx", button.Filter);
            Assert.Contains("*.docx", button.Filter);
            Assert.Empty(Directory.GetFiles(folder));
            foreach (var (target, name) in new (FrameworkElement, string)[] { (table, "t.xlsx"), (table, "t.docx"), (table, "t.CSV"), (chart, "c.png"), (new UiWiringDiagram(), "d.png") })
            {
                (button.Target, button.Path) = (target, Path.Combine(folder, name));
                Click(button);
                Assert.Null(button.Problem);
                Assert.True(new FileInfo(button.Path).Length > 20, name);
            }
            Assert.Equal(400, 400 * BitmapDecoder.Create(new MemoryStream(File.ReadAllBytes(Path.Combine(folder, "c.png"))), BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.Count);
            var kept = File.ReadAllBytes(Path.Combine(folder, "c.png"));
            (button.Target, button.Path) = (table, Path.Combine(folder, "c.png"));
            Click(button);
            Assert.Contains(".xlsx", button.Problem);
            Assert.Equal(kept, File.ReadAllBytes(Path.Combine(folder, "c.png")));
            // Open in another program, such as Excel.
            (button.Problem, button.Path) = (null, Path.Combine(folder, "t.xlsx"));
            using (File.Open(button.Path, FileMode.Open, FileAccess.Read, FileShare.None)) Click(button);
            Assert.NotNull(button.Problem);
        }
        finally { Directory.Delete(folder, recursive: true); }
    });

    [Fact]
    public void A_value_still_being_typed_is_exported() => Wpf.Run(window =>
    {
        var table = Table(1);
        var button = new ExportButton { Target = table };
        window.Content = new DockPanel { Children = { button, table } };
        Wpf.Settle();
        table.CurrentCell = new DataGridCellInfo(table.Items[0], table.Columns[0]);
        Assert.True(table.BeginEdit());
        Wpf.Settle();
        Wpf.Descendants(table).OfType<TextBox>().First(b => b.Text == "-k1").Text = "-Q9";
        Click(button);
        Assert.Equal("-Q9", ((Line)table.Items[0]!).Tag);
    });

    // ---- Parts list ----

    private static readonly DeviceLibrary Library = Gallery.DemoDevices.CreateLibrary();

    private static DiagramDevice Add(WiringDocument document, string id, string? tag = null) => document.AddDevice(Library.Find(id)!, new Point(document.Devices.Count * 900, 0), tag);

    [Fact]
    public void Equal_devices_share_a_row_and_real_parts_come_first() => Wpf.Run(_ =>
    {
        var document = new WiringDocument();
        Add(document, "motor-3ph", "-M10");
        Add(document, "motor-3ph", "-M2");
        Add(document, "demo-drive", "-T1");
        Assert.Equal([(1, 1, "-T1"), (2, 2, "-M2, -M10")], document.PartsList.Select(p => (p.Item, p.Quantity, p.Tags)));
        Assert.Equal("Sample Works", document.PartsList[0].Manufacturer);
        Assert.Null(document.PartsList[1].PartNumber);
        Assert.Equal(2, document.PartsList[1].DeviceIds.Count);
        document.Undo();
        Assert.Equal([2], document.PartsList.Select(p => p.Quantity));
    });

    [Fact]
    public void Symbols_with_one_tag_are_one_part_but_real_parts_and_terminals_all_count() => Wpf.Run(_ =>
    {
        var document = new WiringDocument();
        Add(document, "contact-no", "-K1");
        Add(document, "relay-coil", "-K1");
        Add(document, "contact-nc", "-k1");
        Assert.Equal((Library.Find("relay-coil")!.Name, 1), (Assert.Single(document.PartsList).Description, document.PartsList[0].Quantity));

        var real = Library.Definitions.First(d => d.PartNumber is not null && d.TagPrefix == "K");
        document.AddDevice(real, new Point(0, 900), "-K1");
        Assert.Equal(real.PartNumber, Assert.Single(document.PartsList).PartNumber);

        var strip = new WiringDocument();
        for (var i = 0; i < 3; i++) Add(strip, "terminal-strip-10", "-X1");
        Assert.Equal((3, "-X1"), (Assert.Single(strip.PartsList).Quantity, strip.PartsList[0].Tags));
        // Devices without a tag are not one device.
        var untagged = new WiringDocument();
        for (var i = 0; i < 2; i++) Add(untagged, "lamp", "");
        Assert.Equal((2, ""), (Assert.Single(untagged.PartsList).Quantity, untagged.PartsList[0].Tags));
    });

    [Fact]
    public void The_plug_between_modules_is_a_part() => Wpf.Run(_ =>
    {
        var document = new WiringDocument();
        var controller = Add(document, "demo-controller");
        var module = Add(document, "demo-io-8");
        var wire = document.Connect(new(controller.Id, "BUS-R"), new(module.Id, "BUS-L"));
        Assert.Contains(document.PartsList, p => p.PartNumber == "SC-P" && p.Quantity == 1 && p.DeviceIds.Count == 0);
        document.UpdateWire(wire.Id, w => w with { Length = 1.5 });
        Assert.Contains(document.PartsList, p => p.PartNumber == "SC-C");
        Assert.DoesNotContain(document.PartsList, p => p.PartNumber == "SC-P");
    });

    [Fact]
    public void The_parts_window_follows_the_drawing_selects_on_it_and_exports() => Wpf.Run(window =>
    {
        var diagram = new UiWiringDiagram { Title = "Pump", ShowPartsListButton = true };
        window.Content = diagram;
        Assert.False(UiWiringDiagram.ShowPartsListCommand.CanExecute(null, diagram));
        var motor = Add(diagram.Document, "motor-3ph", "-M1");
        Assert.True(UiWiringDiagram.ShowPartsListCommand.CanExecute(null, diagram));
        var parts = diagram.ShowPartsList();
        parts.Left = -10000;
        Assert.Same(parts, diagram.ShowPartsList());
        Wpf.Settle();
        Assert.True(diagram.Selection.IsEmpty);
        var list = (UiPartsList)parts.Content;
        Assert.Equal("Parts list: Pump", list.Title);
        Assert.Single(list.Items);
        list.SelectedIndex = 0;
        Assert.Equal([motor.Id], diagram.Selection.Ids);
        var shown = list.ItemsSource;
        diagram.Document.MoveDevices([motor.Id], new Vector(50, 50));
        Assert.Same(shown, list.ItemsSource);
        Assert.Equal(0, list.SelectedIndex);
        Add(diagram.Document, "lamp");
        Wpf.Settle();
        Assert.Equal(2, list.Items.Count);
        list.SearchText = "motor";
        Add(diagram.Document, "motor-3ph");
        Wpf.Settle();
        Assert.Equal(2, ((PartsListEntry)Assert.Single(list.Items.Cast<object>())).Quantity);
        var stream = new MemoryStream();
        UiExport.WriteExcel(list, stream);
        Assert.Contains(Cells(stream.ToArray(), out XDocument _), c => c.Value.StartsWith("-M1, "));
        diagram.Document = new WiringDocument();
        Wpf.Settle();
        Assert.Empty(list.Items);
        parts.Close();
        Assert.NotSame(parts, diagram.ShowPartsList());
    });
}
