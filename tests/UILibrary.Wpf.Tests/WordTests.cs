using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Xml.Linq;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Instruments;
using UILibrary.Wpf.Reports;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Tests;

public class WordTests
{
    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

    private sealed record Order(string Customer, string Region, decimal Amount, DateTime Date, bool Paid = false);

    private sealed record Part(string Name, int Count, ObservableCollection<Part> Parts);

    private static UiTable Orders(int rows = 6)
    {
        var table = new UiTable { Title = "Orders", AutoGenerateColumns = false, CanUserAddRows = true };
        table.Columns.Add(new DataGridTextColumn { Header = "Customer", Binding = new Binding("Customer"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        table.Columns.Add(new DataGridTextColumn { Header = "Region", Binding = new Binding("Region") });
        table.Columns.Add(new DataGridTextColumn { Header = "Secret", Binding = new Binding("Region"), Visibility = Visibility.Collapsed });
        table.Columns.Add(new DataGridTemplateColumn { Header = "Button" });
        var amount = new UiNumberColumn { Header = new TextBlock { Text = "Amount" }, Binding = new Binding("Amount") { StringFormat = "C2" } };
        UiColumn.SetSummary(amount, SummaryKind.Sum);
        table.Columns.Add(amount);
        table.Columns.Add(new DataGridTextColumn { Header = "Date", Binding = new Binding("Date") { StringFormat = "yyyy-MM-dd" } });
        table.Columns.Add(new DataGridCheckBoxColumn { Header = "Paid", Binding = new Binding("Paid") });
        table.ItemsSource = Enumerable.Range(1, rows).Select(i => new Order($"-K{i} <Pump & fan>", i % 2 == 0 ? "North" : "South", i * 1000.5m, new DateTime(2026, 12, i % 28 + 1), i == 1)).ToList();
        return table;
    }

    /// <summary>All parts must be well formed.</summary>
    private static Dictionary<string, XDocument> Read(Action<Stream> write)
    {
        using var stream = new MemoryStream();
        write(stream);
        using var zip = new ZipArchive(new MemoryStream(stream.ToArray()));
        return zip.Entries.Where(e => !e.FullName.EndsWith(".png")).ToDictionary(e => e.FullName, e => { using var part = e.Open(); return XDocument.Load(part); });
    }

    private static XElement Body(Action<Stream> write) => Read(write)["word/document.xml"].Root!.Element(W + "body")!;
    private static string TextOf(XElement element) => string.Concat(element.Descendants().Select(e => e.Name == W + "t" ? e.Value : e.Name == W + "br" ? "\n" : e.Name == W + "tab" ? "\t" : ""));
    private static string[][] RowsOf(XElement table) => [.. table.Elements(W + "tr").Select(r => r.Elements(W + "tc").Select(TextOf).ToArray())];
    private static string? StyleOf(XElement paragraph) => (string?)paragraph.Descendants(W + "pStyle").FirstOrDefault()?.Attribute(W + "val");
    private static int[] Widths(XElement table) => [.. table.Descendants(W + "gridCol").Select(g => (int)g.Attribute(W + "w")!)];

    [Fact]
    public void Table_has_the_rows_shown_with_formats_and_totals() => Wpf.Run(window =>
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        var table = Orders();
        window.Content = table;
        Wpf.Settle();
        table.SearchText = "south";
        Wpf.Settle();
        var body = Body(s => UiExport.WriteWord(table, s));
        var word = Assert.Single(body.Elements(W + "tbl"));
        var rows = RowsOf(word);
        Assert.Equal(["Customer", "Region", "Amount", "Date", "Paid"], rows[0]);
        Assert.Equal(["-K1 <Pump & fan>", "South", "$1,000.50", "2026-12-02", "☑"], rows[1]);
        Assert.Equal("☐", rows[2][4]);
        Assert.Equal(["", "", "Sum $9,004.50", "", ""], rows[^1]);
        Assert.Equal(5, rows.Length);
        Assert.Single(word.Descendants(W + "tblHeader")); // again on every page
        Assert.All(word.Elements(W + "tr").Select(r => r.Elements(W + "tc").ElementAt(2)), c => Assert.Equal("right", (string?)c.Descendants(W + "jc").Single().Attribute(W + "val")));
        Assert.Equal(("Title", "Orders"), (StyleOf(body.Elements(W + "p").First()), TextOf(body.Elements(W + "p").First()))); // and not once more above the table
        Assert.DoesNotContain(body.Elements(W + "p"), p => StyleOf(p) == "Heading1");
        // The table fills the page, because a column takes what is left.
        var page = body.Element(W + "sectPr")!;
        var room = (int)page.Element(W + "pgSz")!.Attribute(W + "w")! - 2 * (int)page.Element(W + "pgMar")!.Attribute(W + "left")!;
        Assert.InRange(Widths(word).Sum(), room - 10, room);
    });

    [Fact]
    public void Groups_and_trees_keep_their_order_and_indents() => Wpf.Run(window =>
    {
        var table = Orders();
        var tree = new UiTreeList { ChildrenPath = "Parts", AutoGenerateColumns = false, AutoExpandLevels = 2 };
        tree.Columns.Add(new DataGridTextColumn { Header = "Name", Binding = new Binding("Name") });
        tree.Columns.Add(new UiNumberColumn { Header = "Count", Binding = new Binding("Count") });
        tree.Roots = new[] { new Part("Panel", 1, [new Part("Relay", 4, [])]), new Part("Fan", 2, []) };
        window.Content = new StackPanel { Children = { table, tree } };
        Wpf.Settle();
        table.GroupBy = "Region";
        Wpf.Settle();
        var tables = Body(new UiReport().Add(table).Add(tree).WriteWord).Elements(W + "tbl").ToList();
        Assert.Equal(["Customer", "South", "-K1", "-K3", "-K5", "North", "-K2", "-K4", "-K6", ""], RowsOf(tables[0]).Select(r => r[0].Split(' ')[0]));
        Assert.Equal("5", (string?)tables[0].Descendants(W + "gridSpan").First().Attribute(W + "val"));
        Assert.Equal([["Name", "Count"], ["Panel", "1"], ["Relay", "4"], ["Fan", "2"]], RowsOf(tables[1]));
        Assert.Equal("Relay", TextOf(Assert.Single(tables[1].Descendants(W + "ind")).Ancestors(W + "tc").First()));
    });

    [Fact]
    public void Report_has_text_pictures_and_page_breaks_and_can_still_be_printed() => Wpf.Run(_ =>
    {
        var note = new TextBlock { TextAlignment = TextAlignment.Center };
        note.Inlines.AddRange(new Inline[] { new Run("Plain "), new Bold(new Run("strong ")), new Italic(new Run("slanted")), new LineBreak(), new Run("next") });
        var heading = new TextBlock { Text = "Energy" };
        AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level2);
        var chart = new UiBarChart { Label = "Energy per day", Height = 150 };
        chart.Items.Add(new BarItem("Pump", 5));
        var report = new UiReport { Title = "Week \u000151", Paper = PaperSizes.Find("A3")!, Orientation = SheetOrientation.Landscape, Margins = new(20, 10, 20, 15) }
            .AddText("One\r\ntwo\tthree").Add(note).Add(heading).Add(chart).AddPageBreak().Add(new Border { Height = 3000, Background = System.Windows.Media.Brushes.Red }).AddPageBreak().Add(new UiTable());
        var parts = Read(report.WriteWord);
        var body = parts["word/document.xml"].Root!.Element(W + "body")!;
        var paragraphs = body.Elements(W + "p").ToList();
        Assert.Equal(["Week 51", "One\ntwo\tthree", "Plain strong slanted\nnext", "Energy"], paragraphs.Take(4).Select(TextOf));
        Assert.Equal("Heading2", StyleOf(paragraphs[3]));
        Assert.Equal("center", (string?)paragraphs[2].Descendants(W + "jc").Single().Attribute(W + "val"));
        Assert.Equal("strong ", TextOf(Assert.Single(paragraphs[2].Descendants(W + "b")).Ancestors(W + "r").First()));
        Assert.Equal("slanted", TextOf(Assert.Single(paragraphs[2].Descendants(W + "i")).Ancestors(W + "r").First()));
        Assert.Equal("Energy per day", (string?)body.Descendants().First(e => e.Name.LocalName == "docPr").Attribute("descr"));
        Assert.Equal(2, body.Descendants(W + "pageBreakBefore").Count());
        // A picture that is too tall for a page shrinks.
        var extents = body.Descendants().Where(e => e.Name.LocalName == "extent").Select(e => (Width: (double)e.Attribute("cx")! / 9525, Height: (double)e.Attribute("cy")! / 9525)).ToList();
        Assert.Equal((420 - 40) / 25.4 * 96, extents[0].Width, 1.0);
        Assert.Equal(150, extents[0].Height, 0.5);
        Assert.InRange(extents[1].Height, 900, (297 - 25) / 25.4 * 96);
        var size = body.Descendants(W + "pgSz").Single();
        Assert.Equal(("23811", "16838", "landscape"), ((string)size.Attribute(W + "w")!, (string)size.Attribute(W + "h")!, (string?)size.Attribute(W + "orient")));
        Assert.Contains("NUMPAGES", parts["word/footer1.xml"].ToString());
        Assert.Contains("Week 51", parts["docProps/core.xml"].ToString());

        Assert.Equal(paragraphs.Count, Body(report.WriteWord).Elements(W + "p").Count()); // a second time
        Assert.NotEmpty(report.CreateDocument().Pages);
        Assert.Throws<InvalidOperationException>(() => report.WriteWord(new MemoryStream()));
    });

    [Fact]
    public void Wide_tables_turn_the_paper_then_break_text_then_get_smaller_letters() => Wpf.Run(_ =>
    {
        ReportTable Wide(int columns, string cell) => new("Wide", [.. Enumerable.Range(1, columns).Select(i => $"C{i}")], [[.. Enumerable.Repeat<object?>(cell, columns)]]);
        (int[] Widths, bool IsWide, bool IsSmall) Look(ReportTable table)
        {
            var body = Body(s => UiExport.WriteWord([table], s));
            return (Widths(body.Element(W + "tbl")!), body.Descendants(W + "pgSz").Single().Attribute(W + "orient") is not null, body.Descendants(W + "tbl").Descendants(W + "sz").Any());
        }
        var few = Look(Wide(3, "relay"));
        Assert.Equal((false, false), (few.IsWide, few.IsSmall));
        Assert.True(few.Widths.Sum() < 5000); // no wider than it needs to be
        var more = Look(Wide(8, "relay contact at the pump"));
        Assert.Equal((true, false), (more.IsWide, more.IsSmall));
        var most = Look(Wide(30, "relaycontact"));
        Assert.Equal((true, true), (most.IsWide, most.IsSmall));
        Assert.True(most.Widths.Sum() <= 297 / 25.4 * 1440 - 1700);
        Assert.Contains("63", Assert.Throws<InvalidOperationException>(() => Look(Wide(64, "x"))).Message);
    });

    [Fact]
    public void Lists_follow_one_another_with_their_names() => Wpf.Run(_ =>
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        try
        {
            var body = Body(s => UiExport.WriteWord([new("Parts", ["Tag", "Qty"], [["-K1", 1.5], [null, null]]), new("Wires", ["Number", "Date"], [["1\n2", new DateTime(2026, 12, 23)]]), new("Empty", ["A"], [])], s, "Panel"));
            Assert.Equal(["Parts", "Wires", "Empty"], body.Elements(W + "p").Where(p => StyleOf(p) == "Heading1").Select(TextOf));
            var tables = body.Elements(W + "tbl").ToList();
            Assert.All(tables, t => Assert.Equal(W + "p", ((XElement)t.NextNode!).Name)); // else Word makes one table of two
            Assert.Equal(["-K1", "1,5"], RowsOf(tables[0])[1]);
            Assert.Equal(["1\n2", "23.12.2026"], RowsOf(tables[1])[1]);
            Assert.Single(RowsOf(tables[2]));
        }
        finally { CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US"); }
    });

    [Fact]
    public void Problem_keeps_the_file_that_is_there() => Wpf.Run(_ =>
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "old");
            Assert.Throws<InvalidOperationException>(() => new UiReport { Margins = new(500) }.AddText("x").SaveWord(path));
            Assert.Equal("old", File.ReadAllText(path));
            new UiReport().AddText("x").SaveWord(path);
            using var zip = ZipFile.OpenRead(path);
            Assert.NotNull(zip.GetEntry("word/document.xml"));
        }
        finally { File.Delete(path); }
    });
}
