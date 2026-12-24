using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace UILibrary.Pdf;

/// <summary>Pages of a file for the printer, each in the middle of the paper and turned the way it fits. A page larger than the paper gets smaller.</summary>
internal sealed class PdfPaginator(PdfFile file, int first, int last, Size paper) : DocumentPaginator
{
    private const double Finest = 300 / 96d, MostPixels = 40e6;

    public override bool IsPageCountValid => true;
    public override int PageCount => last - first + 1;
    public override Size PageSize { get; set; } = paper;
    public override IDocumentPaginatorSource? Source => null;

    public override DocumentPage GetPage(int number)
    {
        var size = file.GetPageSize(first + number);
        var turned = size.Width > size.Height != PageSize.Width > PageSize.Height;
        var space = turned ? new Size(PageSize.Height, PageSize.Width) : PageSize;
        var fit = Math.Min(1, Math.Min(space.Width / size.Width, space.Height / size.Height));
        var picture = file.Render(first + number, Math.Min(Finest * fit, Math.Sqrt(MostPixels / (size.Width * size.Height))), null);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            if (turned) context.PushTransform(new MatrixTransform(0, 1, -1, 0, PageSize.Width, 0));
            var (width, height) = (size.Width * fit, size.Height * fit);
            context.DrawImage(picture, new Rect((space.Width - width) / 2, (space.Height - height) / 2, width, height));
        }
        return new DocumentPage(visual, PageSize, new Rect(PageSize), new Rect(PageSize));
    }
}
