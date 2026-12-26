using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using UILibrary.Wpf.Table;
using UILibrary.Wpf.Theming;

namespace UILibrary.Wpf.Reports;

/// <summary>Fills the pages of a <see cref="UiReport"/> from top to bottom.</summary>
internal sealed class ReportLayout
{
    // A table that starts below something else shows at least this many rows there.
    private const int FewestFirstRows = 2;

    private readonly UiReport _report;
    private readonly Size _size, _body;
    // Loading the styles is slow, so all pages share them.
    private readonly ThemeResources _theme;
    private readonly List<(FixedPage Page, StackPanel Body, TextBlock Number)> _pages = [];

    public ReportLayout(UiReport report, Size size, Size body)
    {
        (_report, _size, _body) = (report, size, body);
        _theme = new ThemeResources { Theme = report.Theme };
        NewPage();
    }

    private StackPanel Body => _pages[^1].Body;

    public void NewPage()
    {
        var body = new StackPanel();
        var number = new TextBlock { HorizontalAlignment = HorizontalAlignment.Right };
        var title = new TextBlock { Text = _report.Title, TextTrimming = TextTrimming.CharacterEllipsis };
        DockPanel.SetDock(number, Dock.Right);
        var footer = new DockPanel { Children = { number, title }, VerticalAlignment = VerticalAlignment.Bottom };
        foreach (var text in new[] { number, title })
        {
            text.SetResourceReference(TextBlock.ForegroundProperty, "Ui.Brush.TextMuted");
            text.SetResourceReference(TextBlock.FontSizeProperty, "Ui.FontSize.Small");
        }
        var grid = new Grid { RowDefinitions = { new RowDefinition(), new RowDefinition { Height = new GridLength(UiReport.FooterHeight) } }, Children = { body, footer } };
        Grid.SetRow(footer, 1);
        var root = new Border { Width = _size.Width, Height = _size.Height, Padding = _report.PageMargin, Child = grid, IsHitTestVisible = false };
        // In a preview the page is a picture, not something to work in.
        KeyboardNavigation.SetTabNavigation(root, KeyboardNavigationMode.None);
        ThemeManager.Apply(root, _theme);
        root.SetResourceReference(Border.BackgroundProperty, "Ui.Brush.Surface");
        _pages.Add((new FixedPage { Width = _size.Width, Height = _size.Height, Children = { root } }, body, number));
    }

    public FixedDocument Finish()
    {
        var document = new FixedDocument();
        document.DocumentPaginator.PageSize = _size;
        for (var i = 0; i < _pages.Count; i++)
        {
            var (page, _, number) = _pages[i];
            number.Text = UiTexts.Fill($"Page {i + 1} of {_pages.Count}");
            page.Measure(_size);
            page.Arrange(new Rect(_size));
            page.UpdateLayout();
            document.Pages.Add(new PageContent { Child = page });
        }
        // In the document some tables make their rows again. A printer gets the pages at once, and would not see them.
        foreach (var (page, _, _) in _pages) page.UpdateLayout();
        return document;
    }

    /// <summary>Lays out the current page and returns the height in use.</summary>
    private double Measure()
    {
        Body.Measure(new Size(_body.Width, double.PositiveInfinity));
        Body.Arrange(new Rect(0, 0, _body.Width, Body.DesiredSize.Height));
        Body.UpdateLayout();
        return Body.DesiredSize.Height;
    }

    public void Place(FrameworkElement element)
    {
        Body.Children.Add(element);
        if (Measure() - element.Margin.Bottom <= _body.Height) return;
        Body.Children.Remove(element);
        NextPage();
        Body.Children.Add(element);
        var used = Measure();
        if (used <= _body.Height) return;
        // Too tall even for a page of its own.
        var height = element.DesiredSize.Height;
        var scale = Math.Max(0.05, (_body.Height - (used - height)) / height);
        element.LayoutTransform = new ScaleTransform(scale, scale);
    }

    /// <summary>Starts a page, taking along the text at the end of this one: it is the heading of what comes next.</summary>
    private void NextPage()
    {
        if (Body.Children.Count == 0) return;
        var heading = Body.Children.Cast<UIElement>().Reverse().TakeWhile(e => e is TextBlock).Reverse().ToList();
        // Nothing but text: moving it would leave an empty page.
        if (heading.Count == Body.Children.Count) heading.Clear();
        foreach (var text in heading) Body.Children.Remove(text);
        NewPage();
        foreach (var text in heading) Body.Children.Add(text);
    }

    public void PlaceTable(UiTable source)
    {
        var rows = source.Items.Cast<object>().Where(r => r != CollectionView.NewItemPlaceholder).ToList();
        if (!string.IsNullOrEmpty(source.Title) && source.Title != _report.Title)
        {
            var title = new TextBlock { Text = source.Title, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, UiReport.Gap, 0, UiReport.Gap) };
            title.SetResourceReference(TextBlock.FontSizeProperty, "Ui.FontSize.Title");
            Place(title);
        }
        var widths = ColumnWidths(source, rows);
        var start = 0;
        while (true)
        {
            var isFresh = Body.Children.OfType<FrameworkElement>().All(e => e is TextBlock);
            var placed = PlaceRows(source, rows, start, widths, fewest: isFresh ? 1 : Math.Min(FewestFirstRows, rows.Count - start));
            if (placed is null)
            {
                NextPage();
                continue;
            }
            start += placed.Value;
            if (start >= rows.Count) return;
            NewPage();
        }
    }

    /// <summary>Puts as many rows as fit on the current page. Null when fewer than <paramref name="fewest"/> do.</summary>
    private int? PlaceRows(UiTable source, List<object> rows, int start, double[] widths, int fewest)
    {
        var isEmptyPage = Body.Children.Count == 0;
        var (table, slice) = Copy(source, widths);
        table.Margin = new Thickness(0, 0, 0, 2 * UiReport.Gap);
        table.SummaryRows = source.RowsToSummarize;
        table.HideSummaries = true;
        Body.Children.Add(table);
        Measure();
        double LowestRow() => RowsOf(table).Select(r => r.TransformToAncestor(Body).Transform(new Point(0, r.ActualHeight)).Y).DefaultIfEmpty(0).Max();

        // Add rows until the page is full. Each step guesses from the height left.
        var next = start;
        const double border = 1;
        while (next < rows.Count)
        {
            var rowHeight = slice.Count == 0 ? Math.Max(8, table.MinRowHeight) * Scale(table) : Math.Max(4, RowsOf(table).Min(r => r.ActualHeight) * Scale(table));
            var bottom = slice.Count == 0 ? Body.DesiredSize.Height - table.Margin.Bottom : LowestRow();
            var count = Math.Min(rows.Count - next, Math.Max(1, (int)Math.Ceiling((_body.Height - bottom) / rowHeight)));
            foreach (var row in rows.GetRange(next, count)) slice.Add(row);
            next += count;
            Measure();
            if (LowestRow() + border > _body.Height) break;
        }
        bool Overflows() => (slice.Count == 0 ? 0 : LowestRow()) + border > _body.Height;
        void DropRow()
        {
            slice.RemoveAt(slice.Count - 1);
            next--;
            Measure();
        }
        // Rows whose bottom is past the page go at once, then one at a time, because a group heading can go with a row.
        var fitting = RowsOf(table).Count(r => r.TransformToAncestor(Body).Transform(new Point(0, r.ActualHeight)).Y + border <= _body.Height);
        while (slice.Count > Math.Max(1, fitting)) { slice.RemoveAt(slice.Count - 1); next--; }
        Measure();
        while (slice.Count > 1 && Overflows()) DropRow();
        if (next == rows.Count)
        {
            // The totals stay with at least one row.
            table.HideSummaries = false;
            table.RefreshSummaries();
            var height = Measure() - table.Margin.Bottom;
            if (height > _body.Height && slice.Count > 1)
            {
                table.HideSummaries = true;
                table.RefreshSummaries();
                DropRow();
            }
        }
        var fits = Measure() - table.Margin.Bottom <= _body.Height + 0.5;
        // On an empty page a single row that is too tall is cut off, as there is no better place for it.
        if ((fits && slice.Count >= Math.Min(fewest, rows.Count)) || isEmptyPage) return next - start;
        Body.Children.Remove(table);
        return null;
    }

    private static double Scale(FrameworkElement element) => element.LayoutTransform is ScaleTransform scale ? scale.ScaleY : 1;

    private static IEnumerable<DataGridRow> RowsOf(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is DataGridRow row)
            {
                if (row.IsVisible || row.Visibility == Visibility.Visible) yield return row;
            }
            else foreach (var inner in RowsOf(child)) yield return inner;
        }
    }

    private static List<DataGridColumn> VisibleColumns(UiTable source) =>
        [.. source.Columns.Where(c => c.Visibility == Visibility.Visible && c is not IToolColumn).OrderBy(c => c.DisplayIndex)];

    private (UiTable Table, ObservableCollection<object> Slice) Copy(UiTable source, double[]? widths)
    {
        var table = TableCopy.Create(source);
        var columns = VisibleColumns(source);
        for (var i = 0; i < columns.Count; i++)
        {
            var column = TableCopy.Create(columns[i]);
            if (widths is not null)
            {
                (column.MinWidth, column.MaxWidth) = (0, double.PositiveInfinity);
                column.Width = new DataGridLength(widths[i]);
            }
            table.Columns.Add(column);
        }
        if (widths is not null)
        {
            var width = widths.Sum() + 2;
            table.Width = width;
            table.HorizontalAlignment = HorizontalAlignment.Left;
            if (width > _body.Width) table.LayoutTransform = new ScaleTransform(_body.Width / width, _body.Width / width);
        }
        var slice = new ObservableCollection<object>();
        var view = new ListCollectionView(slice);
        foreach (var group in source.Items.GroupDescriptions) view.GroupDescriptions.Add(group);
        table.ItemsSource = view;
        return (table, slice);
    }

    /// <summary>The same widths for every page. Columns that fit their content are measured over all rows.</summary>
    private double[] ColumnWidths(UiTable source, List<object> rows)
    {
        var columns = VisibleColumns(source);
        var lengths = columns.Select(c => c.Width).ToArray();
        var widths = lengths.Select((l, i) => l.IsAbsolute ? Math.Clamp(l.Value, columns[i].MinWidth, columns[i].MaxWidth) : 0).ToArray();
        if (lengths.Any(l => !l.IsAbsolute && !l.IsStar))
        {
            var (table, slice) = Copy(source, null);
            table.HideSummaries = true;
            for (var i = 0; i < columns.Count; i++)
                if (lengths[i].IsStar) table.Columns[i].Width = new DataGridLength(Math.Max(20, columns[i].MinWidth));
            Body.Children.Add(table);
            // In parts, so that not every row is on screen at once.
            const int part = 200;
            for (var start = 0; start == 0 || start < rows.Count; start += part)
            {
                slice.Clear();
                foreach (var row in rows.Skip(start).Take(part)) slice.Add(row);
                Measure();
                for (var i = 0; i < columns.Count; i++)
                    if (!lengths[i].IsAbsolute && !lengths[i].IsStar) widths[i] = Math.Max(widths[i], Math.Ceiling(table.Columns[i].ActualWidth));
            }
            Body.Children.Remove(table);
        }
        // Share what is left, and give a column that reaches its limit just that.
        var open = Enumerable.Range(0, columns.Count).Where(i => lengths[i].IsStar).ToList();
        var left = _body.Width - 2 - widths.Sum();
        while (open.Count > 0)
        {
            var weight = open.Sum(i => lengths[i].Value);
            double Share(int i) => weight > 0 ? Math.Max(0, left) * lengths[i].Value / weight : 0;
            var limited = open.Where(i => Share(i) < columns[i].MinWidth).ToList();
            if (limited.Count == 0) limited = open.Where(i => Share(i) > columns[i].MaxWidth).ToList();
            if (limited.Count == 0)
            {
                foreach (var i in open) widths[i] = Share(i);
                break;
            }
            foreach (var i in limited)
            {
                widths[i] = Math.Clamp(Share(i), columns[i].MinWidth, columns[i].MaxWidth);
                left -= widths[i];
                open.Remove(i);
            }
        }
        return widths;
    }
}
