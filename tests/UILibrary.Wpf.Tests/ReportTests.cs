using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Xps.Packaging;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Reports;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Tests;

public class ReportTests
{
    private sealed record Part(int Id, string Name, string Group, decimal Price);

    private static List<Part> Parts(int count) => [.. Enumerable.Range(1, count).Select(i => new Part(i, "Part " + i, i % 3 == 0 ? "B" : "A", i))];

    private static UiTable Table(IEnumerable<Part> parts)
    {
        var table = new UiTable { AutoGenerateColumns = false, CanUserAddRows = true };
        table.Columns.Add(new UiNumberColumn { Header = "Id", Binding = new Binding("Id") });
        table.Columns.Add(new DataGridTextColumn { Header = "Name", Width = new DataGridLength(1, DataGridLengthUnitType.Star), Binding = new Binding("Name") });
        var price = new UiNumberColumn { Header = "Price", Width = 120, Binding = new Binding("Price") { StringFormat = "N2" } };
        UiColumn.SetSummary(price, SummaryKind.Sum);
        table.Columns.Add(price);
        table.ItemsSource = parts.ToList();
        return table;
    }

    private static List<FixedPage> Pages(FixedDocument document) => [.. document.Pages.Select(p => p.Child)];
    private static List<UiTable> Tables(FixedPage page) => [.. Wpf.Descendants(page).OfType<UiTable>()];
    private static List<DataGridRow> Rows(FixedPage page) => [.. Wpf.Descendants(page).OfType<DataGridRow>()];
    private static IEnumerable<int> Ids(FixedPage page) => Rows(page).Select(r => ((Part)r.Item).Id);
    private static double Bottom(FrameworkElement element, FixedPage page) => element.TransformToAncestor(page).Transform(new Point(0, element.ActualHeight)).Y;
    private static string Text(DependencyObject root) => string.Join("|", Wpf.Descendants(root).OfType<TextBlock>().Select(t => new TextRange(t.ContentStart, t.ContentEnd).Text));

    private static void AssertInside(FixedPage page, double marginMm = 15)
    {
        var limit = page.Height - marginMm * 96 / 25.4;
        foreach (var table in Tables(page)) Assert.True(Bottom(table, page) <= limit, "table runs off the page");
        foreach (var row in Rows(page)) Assert.True(Bottom(row, page) <= limit, "row runs off the page");
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(150, false)]
    [InlineData(150, true)]
    public void Every_row_is_printed_once_in_order(int count, bool landscape) => Wpf.Run(window =>
    {
        var report = new UiReport { Title = "Parts", Orientation = landscape ? SheetOrientation.Landscape : SheetOrientation.Portrait };
        var pages = Pages(report.AddText("Intro").Add(Table(Parts(count))).CreateDocument());
        Assert.Equal(Enumerable.Range(1, count), pages.SelectMany(Ids));
        Assert.Equal(count > 1, pages.Count > 1);
        for (var i = 0; i < pages.Count; i++)
        {
            AssertInside(pages[i]);
            Assert.Contains($"Page {i + 1} of {pages.Count}", Text(pages[i]));
            Assert.Contains("Name", Text(pages[i]));
            // Full pages, apart from the last.
            if (i < pages.Count - 1) Assert.True(Bottom(Tables(pages[i])[0], pages[i]) > pages[i].Height - 57 - 28 - 60, "page is not full");
        }
        if (count > 1) Assert.True(pages[0].Width < pages[0].Height != landscape);
    });

    // Every length around a full page, where the totals or the last row just fit or just do not.
    [Fact]
    public void The_total_is_on_the_last_page_only_and_counts_all_rows() => Wpf.Run(window =>
    {
        for (var count = 30; count <= 42; count++)
        {
            var pages = Pages(new UiReport().Add(Table(Parts(count))).CreateDocument());
            Assert.Equal(Enumerable.Range(1, count), pages.SelectMany(Ids));
            foreach (var page in pages) AssertInside(page);
            Assert.All(pages.SkipLast(1), p => Assert.False(Tables(p)[0].HasSummaries));
            Assert.NotEmpty(Rows(pages[^1]));
            Assert.Contains((count * (count + 1) / 2m).ToString("N2"), Text(pages[^1]));
        }
    });

    [Fact]
    public void The_report_follows_the_filter_sort_hidden_columns_and_groups_on_screen() => Wpf.Run(window =>
    {
        var table = Table(Parts(120));
        window.Content = table;
        Wpf.Settle();
        table.RowFilter = p => ((Part)p).Id > 20;
        table.SortBy(table.Columns[0], System.ComponentModel.ListSortDirection.Descending);
        table.GroupBy = "Group";
        table.Columns[1].Visibility = Visibility.Collapsed;
        Wpf.Settle();
        var shown = table.Items.Cast<object>().OfType<Part>().Select(p => p.Id).ToList();
        var pages = Pages(new UiReport().Add(table).CreateDocument());
        Assert.Equal(100, shown.Count);
        Assert.Equal(shown, pages.SelectMany(Ids));
        foreach (var page in pages)
        {
            AssertInside(page);
            Assert.DoesNotContain("Name", Text(page));
            Assert.NotEmpty(Wpf.Descendants(page).OfType<GroupItem>());
        }
        Assert.Same(window, table.Parent);
        Assert.Equal(shown, table.Items.Cast<object>().OfType<Part>().Select(p => p.Id));
    });

    [Fact]
    public void Columns_have_the_same_width_on_every_page() => Wpf.Run(window =>
    {
        var parts = Parts(100);
        parts[90] = parts[90] with { Id = 1234567890 };
        var pages = Pages(new UiReport().Add(Table(parts)).CreateDocument());
        var widths = pages.Select(p => string.Join(",", Tables(p)[0].Columns.Select(c => Math.Round(c.ActualWidth)))).Distinct();
        Assert.Single(widths);
        Assert.True(Tables(pages[0])[0].Columns[0].ActualWidth > 80);
    });

    [Fact]
    public void A_wide_table_shrinks_to_the_page() => Wpf.Run(window =>
    {
        var table = Table(Parts(80));
        table.Columns[1].Width = 1500;
        var pages = Pages(new UiReport().Add(table).CreateDocument());
        Assert.Equal(Enumerable.Range(1, 80), pages.SelectMany(Ids));
        foreach (var page in pages)
        {
            AssertInside(page);
            var printed = Tables(page)[0];
            Assert.True(printed.TransformToAncestor(page).Transform(new Point(printed.ActualWidth, 0)).X <= page.Width - 56);
        }
    });

    [Fact]
    public void Every_column_type_keeps_its_settings() => Wpf.Run(window =>
    {
        var table = new UiTable { AutoGenerateColumns = false };
        table.Columns.Add(new UiStatusColumn { Header = "Group", Binding = new Binding("Group"), Rules = { new StatusRule { Value = "A", Tone = Tone.Danger } } });
        table.Columns.Add(new UiProgressColumn { Header = "Done", Width = 150, Maximum = 10, Binding = new Binding("Id") });
        table.Columns.Add(new DataGridCheckBoxColumn { Header = "Odd", Binding = new Binding("Name.Length") { Mode = BindingMode.OneWay, Converter = new Odd() } });
        table.ItemsSource = Parts(2);
        var page = Pages(new UiReport().Add(table).CreateDocument()).Single();
        Assert.All(Wpf.Descendants(page).OfType<UiBadge>(), b => Assert.Equal(Tone.Danger, b.Tone));
        Assert.Equal(2, Wpf.Descendants(page).OfType<UiBadge>().Count());
        Assert.All(Wpf.Descendants(page).OfType<ProgressBar>(), b => Assert.Equal(10, b.Maximum));
        Assert.Equal(2, Wpf.Descendants(page).OfType<DataGridCell>().SelectMany(Wpf.Descendants).OfType<CheckBox>().Count()); // the hidden find bar has some too
    });

    private sealed class Odd : IValueConverter
    {
        public object Convert(object value, Type type, object? parameter, System.Globalization.CultureInfo culture) => (int)value % 2 == 1;
        public object ConvertBack(object value, Type type, object? parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
    }

    [Fact]
    public void A_heading_moves_with_what_follows_and_tall_elements_shrink() => Wpf.Run(window =>
    {
        var pages = Pages(new UiReport()
            .Add(new Border { Height = 900 }).AddText("Heading").Add(Table(Parts(10)))
            .Add(new Border { Height = 3000, Tag = "tall" })
            .AddPageBreak().AddText("End").CreateDocument());
        Assert.Equal(4, pages.Count);
        Assert.DoesNotContain("Heading", Text(pages[0]));
        Assert.Contains("Heading", Text(pages[1]));
        Assert.Equal(10, Rows(pages[1]).Count);
        var tall = Wpf.Descendants(pages[2]).OfType<Border>().Single(b => b.Tag is "tall");
        Assert.True(Bottom(tall, pages[2]) <= pages[2].Height - 56);
        Assert.Contains("End", Text(pages[3]));
    });

    [Fact]
    public void Mistakes_are_explained() => Wpf.Run(window =>
    {
        var shown = new Border();
        window.Content = shown;
        Assert.Throws<ArgumentException>(() => new UiReport().Add(shown));
        Assert.Throws<InvalidOperationException>(() => new UiReport { Margins = new(200) }.CreateDocument());
        var report = new UiReport().AddText("x");
        report.CreateDocument();
        Assert.Throws<InvalidOperationException>(report.CreateDocument);
    });

    [Fact]
    public void A_preview_on_screen_keeps_the_pages_and_totals() => Wpf.Run(window =>
    {
        UILibrary.Wpf.Theming.ThemeManager.Apply(window, UILibrary.Wpf.Theming.ThemeManager.ModernDark);
        var document = new UiReport { Title = "Parts" }.Add(Table(Parts(60))).CreateDocument();
        window.Content = new DocumentViewer { Document = document };
        Wpf.Settle();
        window.UpdateLayout();
        Wpf.Settle();
        var pages = Pages(document);
        Assert.True(pages[0].IsVisible);
        Assert.Equal(Enumerable.Range(1, 60), pages.SelectMany(Ids));
        Assert.False(Tables(pages[0])[0].HasSummaries);
        Assert.Contains("1,830.00", Text(pages[^1]));
        Assert.Equal(Colors.Black, ((SolidColorBrush)Tables(pages[0])[0].Foreground).Color);
    });

    [Theory]
    [InlineData(1, true)]
    [InlineData(4, true)]
    [InlineData(1, false)]
    [InlineData(4, false)]
    public void Every_row_is_printed_without_a_preview(int tables, bool hasFixedWidths) => Wpf.Run(_ =>
    {
        var report = new UiReport { Title = "Parts" };
        for (var i = 0; i < tables; i++)
        {
            var table = Table(Parts(5));
            // Without a column that is as wide as its content, the first table made its rows again after the pages were done.
            if (hasFixedWidths) table.Columns.RemoveAt(0);
            report.AddText("Table " + i).Add(table);
        }
        var document = report.CreateDocument();
        // Straight to the printer, before anything else can happen.
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".xps");
        try
        {
            using (var xps = new XpsDocument(path, FileAccess.ReadWrite)) XpsDocument.CreateXpsDocumentWriter(xps).Write(document.DocumentPaginator);
            using var zip = System.IO.Compression.ZipFile.OpenRead(path);
            var pages = string.Concat(zip.Entries.Where(e => e.FullName.EndsWith(".fpage", StringComparison.Ordinal)).Select(e => { using var reader = new StreamReader(e.Open()); return reader.ReadToEnd(); }));
            foreach (var part in Parts(5)) Assert.Equal(tables, System.Text.RegularExpressions.Regex.Count(pages, $"UnicodeString=\"{part.Name}\""));
        }
        finally { File.Delete(path); }
    });

    // What a printer driver gets: the pages written out by the print system.
    [Fact]
    public void The_print_system_accepts_the_document() => Wpf.Run(window =>
    {
        var document = new UiReport { Title = "Parts" }.Add(Table(Parts(60))).CreateDocument();
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".xps");
        try
        {
            using (var xps = new XpsDocument(path, FileAccess.ReadWrite)) XpsDocument.CreateXpsDocumentWriter(xps).Write(document.DocumentPaginator);
            using var read = new XpsDocument(path, FileAccess.Read);
            Assert.Equal(document.Pages.Count, read.GetFixedDocumentSequence().DocumentPaginator.PageCount);
        }
        finally { File.Delete(path); }
    });
}
