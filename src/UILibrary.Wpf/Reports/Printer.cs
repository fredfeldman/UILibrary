using System.Globalization;
using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using UILibrary.Wpf.Barcodes;
using UILibrary.Wpf.CodeEditing;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Instruments;
using UILibrary.Wpf.Planning;
using UILibrary.Wpf.Table;
using UILibrary.Wpf.Theming;

namespace UILibrary.Wpf.Reports;

/// <summary>What the print and export buttons share: the printer dialog, a drawing's page and pictures.</summary>
internal static class Printer
{
    private const double MaxPixels = 40e6;

    /// <summary>Letter where inches are usual, else A4.</summary>
    public static PaperSize UsualPaper => PaperSizes.Find(RegionInfo.CurrentRegion.IsMetric ? "A4" : "ANSI A")!;

    /// <summary>Asks for a printer, with the paper set to the size of the pages. Null when the user cancels.</summary>
    public static PrintDialog? Ask(Size page)
    {
        var dialog = new PrintDialog();
        // The paper is given standing up; the orientation turns it.
        dialog.PrintTicket.PageMediaSize = new PageMediaSize(Math.Min(page.Width, page.Height), Math.Max(page.Width, page.Height));
        dialog.PrintTicket.PageOrientation = page.Width > page.Height ? PageOrientation.Landscape : PageOrientation.Portrait;
        return dialog.ShowDialog() == true ? dialog : null;
    }

    public static bool Print(FixedDocument document, string name)
    {
        var paginator = document.DocumentPaginator;
        if (Ask(document.Pages.Count > 0 ? new Size(document.Pages[0].Child.Width, document.Pages[0].Child.Height) : paginator.PageSize) is not { } dialog) return false;
        dialog.PrintDocument(paginator, name);
        return true;
    }

    /// <summary>One page with the drawing at true size. Without a sheet the drawing shrinks to fit the usual paper.</summary>
    public static FixedDocument Drawing(UiWiringDiagram diagram)
    {
        var drawing = DiagramPrinter.CreatePage(diagram.Document, diagram.Zones, diagram.DeviceNote);
        var size = new Size(drawing.Width, drawing.Height);
        FrameworkElement content = drawing;
        if (diagram.Document.Sheet is null)
        {
            const double margin = 40;
            var paper = new DiagramSheet(UsualPaper, size.Width > size.Height ? SheetOrientation.Landscape : SheetOrientation.Portrait).Page;
            const double scale = DiagramSheet.MillimetersPerUnit * 96 / 25.4;
            size = new Size(paper.Width * scale, paper.Height * scale);
            var fit = Math.Min(1, Math.Min((size.Width - 2 * margin) / drawing.Width, (size.Height - 2 * margin) / drawing.Height));
            drawing.LayoutTransform = new ScaleTransform(fit, fit);
            content = new Border { Width = size.Width, Height = size.Height, Padding = new Thickness(margin), Background = Brushes.White, Child = drawing };
            (drawing.HorizontalAlignment, drawing.VerticalAlignment) = (HorizontalAlignment.Left, VerticalAlignment.Top);
        }
        var page = new FixedPage { Width = size.Width, Height = size.Height, Children = { content }, IsHitTestVisible = false };
        page.Measure(size);
        page.Arrange(new Rect(size));
        page.UpdateLayout();
        var document = new FixedDocument { Pages = { new PageContent { Child = page } } };
        document.DocumentPaginator.PageSize = size;
        return document;
    }

    /// <summary>A picture in the colors for paper, whatever the theme on screen is.</summary>
    public static BitmapSource Picture(FrameworkElement source)
    {
        if (source is UiWiringDiagram diagram)
        {
            var page = DiagramPrinter.CreatePage(diagram.Document, diagram.Zones, diagram.DeviceNote);
            return Paint(page.RenderSize, 2, context => context.DrawRectangle(new VisualBrush(page)
                { Stretch = Stretch.None, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(page.RenderSize) }, null, new Rect(page.RenderSize)));
        }
        if (source is UiBarcode code)
        {
            var (bars, size) = code.ToDrawing();
            return Paint(size, 6, context => context.DrawDrawing(bars));
        }
        if (source is UiBoxChart chart)
        {
            var (boxes, size) = chart.ToDrawing();
            return Paint(size, 2, context => context.DrawDrawing(boxes));
        }
        if (source is UiGantt gantt)
        {
            // All rows in one picture, as wide as a sheet on its side.
            var (plan, size) = GanttPages.Make(gantt, new Size(1400, 1e6))[0];
            return Paint(size, 2, context => context.DrawDrawing(plan));
        }
        if (source is UiCodeEditor editor)
        {
            var (page, size) = CodePages.Make(editor, new Size(1000, 1e6))[0];
            return Paint(size, 2, context => context.DrawDrawing(page));
        }
        var drawing = Lines(source);
        return Paint(source.RenderSize, 3, context => context.DrawDrawing(drawing));
    }

    /// <summary>What a chart, gauge, barcode, flow chart or organization chart draws, in the colors for paper. It stays sharp at any size.</summary>
    public static DrawingGroup Lines(FrameworkElement source)
    {
        if (source is UiBarcode code) return code.ToDrawing().Drawing;
        if (source is UiBoxChart boxes) return boxes.ToDrawing().Drawing;
        if (source is not UiInstrument instrument) throw new ArgumentException($"There is no picture of a {source.GetType().Name}. Use a diagram, a plan, a chart, a gauge or a barcode.", nameof(source));
        if (instrument.ActualWidth < 1 || instrument.ActualHeight < 1) throw new InvalidOperationException("Show the chart first: it has no size yet.");
        (instrument as UiChart)?.HidePointer();
        // Nothing is drawn on screen until this returns, so the user never sees the other colors.
        var palette = new ResourceDictionary { Source = ThemeManager.Get(ThemeManager.Print).Palette };
        instrument.Resources.MergedDictionaries.Add(palette);
        try
        {
            instrument.UpdateLayout();
            var drawing = VisualTreeHelper.GetDrawing(instrument).Clone();
            drawing.Freeze();
            return drawing;
        }
        finally
        {
            instrument.Resources.MergedDictionaries.Remove(palette);
            instrument.UpdateLayout();
        }
    }

    public static RenderTargetBitmap Paint(Size size, double scale, Action<DrawingContext> draw)
    {
        scale = Math.Min(scale, Math.Sqrt(MaxPixels / (size.Width * size.Height)));
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(Brushes.White, null, new Rect(size));
            draw(context);
        }
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(size.Width * scale), (int)Math.Ceiling(size.Height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    /// <summary>Ends an edit in the table, so that the value just typed counts.</summary>
    public static void FinishEdit(FrameworkElement? source)
    {
        if ((source as UiTable ?? (source as UiGantt)?.Table) is { } table) table.CommitEdit(DataGridEditingUnit.Row, true);
    }

    public static string? NameOf(FrameworkElement? source) => source switch
    {
        UiTable table => table.Title, UiWiringDiagram diagram => diagram.Title ?? UiTexts.Get("Diagram"), UiInstrument instrument => instrument.Label, UiBarcode bars => bars.Value,
        UiGantt gantt => gantt.Title, UiBoxChart chart => chart.Label, UiCodeEditor code => code.Title, _ => null,
    };
}
