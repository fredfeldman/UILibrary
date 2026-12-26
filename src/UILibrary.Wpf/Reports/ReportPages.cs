using System.Globalization;
using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace UILibrary.Wpf.Reports;

/// <summary>
/// Pages of any size for one print job, such as drawings on A3 and lists on A4. For a report of controls on one paper size, use
/// <see cref="UiReport"/>. Sizes are in units of 1/96 inch, at true size.
/// </summary>
public static class ReportPages
{
    /// <summary>A white page with what <paramref name="draw"/> draws on it.</summary>
    public static FrameworkElement Draw(Size size, Action<DrawingContext> draw)
    {
        var page = new Page(draw) { Width = size.Width, Height = size.Height };
        page.Measure(size);
        page.Arrange(new Rect(size));
        return page;
    }

    /// <summary>A table on as many A4 pages as it needs, landscape. The headers are on every page.</summary>
    /// <param name="footer">Stands before the page number.</param>
    public static IReadOnlyList<FrameworkElement> Of(ReportTable table, string heading, string footer = "")
    {
        ArgumentNullException.ThrowIfNull(table);
        const double margin = 40, size = 9.5, top = margin + 34;
        double width = 297 / 25.4 * 96, height = 210 / 25.4 * 96, room = width - 2 * margin;
        // Columns share the width by what they hold, within limits so that one long text does not take it all.
        var weights = table.Headers.Select((h, c) => (double)Math.Clamp(table.Rows.Select(r => Show(r[c]).Length).Append(h.Length).Max(), 5, 42)).ToArray();
        var widths = weights.Select(w => w / weights.Sum() * room).ToArray();
        FormattedText[] Cells(IEnumerable<string> cells, bool bold) => [.. cells.Select((c, i) => Text(c, size, widths[i] - 6, bold))];

        var header = Cells(table.Headers, true);
        var pages = new List<List<(FormattedText[] Cells, double Height)>> { new() };
        var used = 0.0;
        foreach (var row in table.Rows)
        {
            var cells = Cells(row.Select(Show), false);
            var tall = cells.Select(c => c.Height).DefaultIfEmpty().Max() + 4;
            if (used + tall > height - top - margin - 24)
            {
                pages.Add([]);
                used = 0;
            }
            pages[^1].Add((cells, tall));
            used += tall;
        }

        return [.. pages.Select((rows, n) => Draw(new Size(width, height), context =>
        {
            context.DrawText(Text(heading, 14, room, bold: true), new Point(margin, margin - 10));
            context.DrawText(Text(UiTexts.Fill($"{footer}   Page {n + 1} of {pages.Count}").TrimStart(), size, room), new Point(margin, height - margin + 6));
            var y = top;
            void Row(FormattedText[] cells, double tall)
            {
                var x = margin;
                for (var c = 0; c < cells.Length; x += widths[c++]) context.DrawText(cells[c], new Point(x + 2, y + 2));
                y += tall;
                context.DrawLine(new Pen(Brushes.LightGray, 0.5), new Point(margin, y), new Point(margin + room, y));
            }
            Row(header, 18);
            foreach (var (cells, tall) in rows) Row(cells, tall);
        }))];
    }

    /// <summary>Asks for a printer and prints. "Microsoft Print to PDF" makes a PDF. False when the user cancels.</summary>
    public static bool Print(IReadOnlyList<FrameworkElement> pages, string name)
    {
        var dialog = new PrintDialog();
        dialog.PrintTicket.PageOrientation = PageOrientation.Landscape;
        if (dialog.ShowDialog() != true) return false;
        dialog.PrintDocument(CreatePaginator(pages, new Size(dialog.PrintableAreaWidth, dialog.PrintableAreaHeight)), name);
        return true;
    }

    /// <summary>Fits each page to the paper: turned when that suits it better, made smaller when needed, never larger.</summary>
    public static DocumentPaginator CreatePaginator(IReadOnlyList<FrameworkElement> pages, Size paper) => new Paginator(pages, paper);

    internal static FormattedText Text(string text, double size, double width, bool bold = false) => new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
        new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), size, Brushes.Black, 1)
        { MaxTextWidth = Math.Max(1, width), MaxLineCount = 3, Trimming = TextTrimming.CharacterEllipsis };

    private static string Show(object? value) => value is double d ? d.ToString("0.##", CultureInfo.CurrentCulture) : Convert.ToString(value, CultureInfo.CurrentCulture) ?? "";

    private sealed class Page(Action<DrawingContext> draw) : FrameworkElement
    {
        protected override void OnRender(DrawingContext context)
        {
            context.DrawRectangle(Brushes.White, null, new Rect(RenderSize));
            draw(context);
        }
    }

    private sealed class Paginator(IReadOnlyList<FrameworkElement> pages, Size paper) : DocumentPaginator
    {
        public override bool IsPageCountValid => true;
        public override int PageCount => pages.Count;
        public override Size PageSize { get => paper; set { } }
        public override IDocumentPaginatorSource? Source => null;

        public override DocumentPage GetPage(int number)
        {
            var page = pages[number];
            double w = page.Width, h = page.Height;
            var turn = w > h != paper.Width > paper.Height;
            var scale = Math.Min(1, Math.Min(paper.Width / (turn ? h : w), paper.Height / (turn ? w : h)));
            var transform = new TransformGroup();
            if (turn)
            {
                transform.Children.Add(new RotateTransform(90));
                transform.Children.Add(new TranslateTransform(h, 0));
            }
            transform.Children.Add(new ScaleTransform(scale, scale));
            var holder = new ContainerVisual { Transform = transform };
            if (VisualTreeHelper.GetParent(page) is ContainerVisual earlier) earlier.Children.Remove(page);
            holder.Children.Add(page);
            return new DocumentPage(holder, paper, new Rect(paper), new Rect(paper));
        }
    }}
