using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Reports;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Tests;

public class TableSubtotalTests
{
    public class Row
    {
        public string Panel { get; set; } = "";
        public string Use { get; set; } = "";
        public double Length { get; set; }
    }

    private static UiTable Make(int groups, int each)
    {
        var table = new UiTable { AutoGenerateColumns = false, CanUserAddRows = false, Title = "Wires", ShowGroupSummaries = true, GroupBy = "Panel" };
        table.Columns.Add(new DataGridTextColumn { Header = "Panel", Binding = new Binding("Panel"), Width = 120 });
        table.Columns.Add(new DataGridTextColumn { Header = "Use", Binding = new Binding("Use"), Width = 120 });
        var length = new UiNumberColumn { Header = "Length", Binding = new Binding("Length"), Width = 140 };
        UiColumn.SetSummary(length, SummaryKind.Sum);
        table.Columns.Add(length);
        table.ItemsSource = new ObservableCollection<Row>(Enumerable.Range(0, groups * each).Select(i => new Row { Panel = "P" + (i / each + 1), Use = i % 2 == 0 ? "Power" : "Control", Length = i / each + 1 }));
        return table;
    }

    private static string TextOf(DependencyObject strip) => string.Join("|", Wpf.Descendants(strip).OfType<TextBlock>().Select(t => new TextRange(t.ContentStart, t.ContentEnd).Text));
    private static List<UiTableGroupSummaryRow> Strips(DependencyObject root) => [.. Wpf.Descendants(root).OfType<UiTableGroupSummaryRow>().Where(s => s.Children.Count > 0)];

    [Fact]
    public void Each_group_has_its_totals_under_the_right_column() => Wpf.Run(window =>
    {
        var table = Make(2, 3);
        window.Content = table;
        window.Show();
        Wpf.Settle();
        var strips = Strips(table);
        Assert.Equal(["Sum  3", "Sum  6"], strips.Select(TextOf));
        Assert.Contains("9", table.Summaries[0].Text);
        // Under the cells of the column, also while the table scrolls sideways.
        var cell = (FrameworkElement)table.Columns[2].GetCellContent(table.Items[0])!.Parent;
        var text = Wpf.Descendants(strips[0]).OfType<TextBlock>().Single();
        var left = cell.TranslatePoint(default, table).X;
        Assert.Equal(left + 12, text.TranslatePoint(default, table).X, 1);
        // It gives way to the name of the group.
        var name = Wpf.Descendants(table).OfType<StackPanel>().First(p => p.Name == "Caption");
        window.Width = 260;
        Wpf.Settle();
        var viewer = (ScrollViewer)table.Template.FindName("DG_ScrollViewer", table);
        viewer.ScrollToHorizontalOffset(60);
        Wpf.Settle();
        Assert.Equal(60, table.HorizontalOffset);
        Assert.Equal(cell.TranslatePoint(default, table).X + 12, text.TranslatePoint(default, table).X, 1);
        table.Columns[0].Width = table.Columns[1].Width = 20;
        window.Width = 150;
        viewer.ScrollToHorizontalOffset(0);
        Wpf.Settle();
        Assert.True(text.TranslatePoint(default, table).X >= name.TranslatePoint(new Point(name.ActualWidth, 0), table).X);
        Assert.Null(LayoutInformation.GetLayoutClip(text));
        // Without room for all of it, it does not show.
        table.Columns[2].Width = 60;
        Wpf.Settle();
        Assert.Equal(0, LayoutInformation.GetLayoutClip(text).Bounds.Width);
    });

    [Fact]
    public void Totals_follow_edits_filters_and_the_property() => Wpf.Run(window =>
    {
        var table = Make(2, 4);
        window.Content = table;
        window.Show();
        Wpf.Settle();
        table.SetCell(table.Items[0], table.Columns[2], 11.0);
        Wpf.Settle();
        Assert.Equal("Sum  14", TextOf(Strips(table)[0]));
        table.SearchText = "Power";
        Wpf.Settle();
        Assert.Equal(["Sum  12", "Sum  4"], Strips(table).Select(TextOf));
        table.GroupBy = "Panel,Use";
        table.SearchText = "";
        Wpf.Settle();
        Assert.Equal(["Sum  14", "Sum  12", "Sum  2", "Sum  8", "Sum  4", "Sum  4"], Strips(table).Select(TextOf));
        table.ShowGroupSummaries = false;
        Wpf.Settle();
        Assert.Empty(Strips(table));
    });

    [Fact]
    public void A_long_table_scrolls_to_its_end_with_totals() => Wpf.Run(window =>
    {
        var table = Make(20, 25);
        window.Content = table;
        (window.Width, window.Height) = (500, 420);
        window.Show();
        Wpf.Settle();
        var viewer = (ScrollViewer)table.Template.FindName("DG_ScrollViewer", table);
        for (var step = 0; step < 90 && viewer.VerticalOffset < viewer.ScrollableHeight; step++)
        {
            viewer.PageDown();
            Wpf.Settle();
            // No gaps: the rows, headings and totals in view fill it.
            var parts = Wpf.Descendants(table).OfType<FrameworkElement>().Where(e => e is DataGridRow || e is UiTableGroupSummaryRow).Where(e => e.IsVisible)
                .Select(e => e.TransformToAncestor(viewer).TransformBounds(new Rect(e.RenderSize))).Where(r => r.Bottom > 60 && r.Top < viewer.ActualHeight - 60).OrderBy(r => r.Top).ToList();
            Assert.NotEmpty(parts);
            foreach (var (above, below) in parts.Zip(parts.Skip(1))) Assert.InRange(below.Top - above.Bottom, -1, 40);
        }
        Assert.Equal(viewer.ScrollableHeight, viewer.VerticalOffset, 1);
        Assert.Contains("Sum  500", Strips(table).Select(TextOf));
        bool IsShown(int row) => table.Columns[1].GetCellContent(table.Items[row]) is { IsVisible: true } cell && cell.TranslatePoint(default, table).Y is > 0 and < 400;
        foreach (var row in new[] { 260, 3, 499, 0, 120, 480 })
        {
            table.Reveal(table.Items[row], table.Columns[1]);
            Wpf.Settle();
            Assert.True(IsShown(row));
        }
        var closed = Wpf.Descendants(table).OfType<GroupItem>().Single(g => g.Content is CollectionViewGroup { Name: "P20" });
        ((System.Windows.Controls.Primitives.ToggleButton)closed.Template.FindName("Toggle", closed)).IsChecked = false;
        Wpf.Settle();
        Assert.False(IsShown(480));
        table.Reveal(table.Items[480], table.Columns[1]);
        Wpf.Settle();
        Assert.True(IsShown(480));
    });

    [Fact]
    public void Paper_has_the_total_of_the_whole_group_on_every_page() => Wpf.Run(_ =>
    {
        var report = new UiReport();
        report.Add(Make(3, 40));
        List<FixedPage> pages = [.. report.CreateDocument().Pages.Select(p => p.Child)];
        Assert.True(pages.Count > 1);
        var texts = pages.SelectMany(Strips).Select(TextOf).ToList();
        Assert.Equal(["Sum  40", "Sum  80", "Sum  120"], texts.Distinct());
        Assert.True(texts.Count > 3); // a group that goes on has its heading again
    });

    [Fact]
    public void Word_has_a_line_of_totals_after_each_group() => Wpf.Run(_ =>
    {
        var word = WordTable.Read(Make(2, 2));
        Assert.Equal([WordRowKind.Group, WordRowKind.Data, WordRowKind.Data, WordRowKind.Total, WordRowKind.Group, WordRowKind.Data, WordRowKind.Data, WordRowKind.Total, WordRowKind.Total], word.Rows.Select(r => r.Kind));
        Assert.Equal(["", "", "4"], word.Rows[7].Cells);
        Assert.Equal(["", "", "6"], word.Rows[8].Cells);
    });
}
