using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace UILibrary.Wpf.Diagrams;

/// <summary>Draws a diagram for paper: dark lines on white, at the true size of its sheet.</summary>
public static class DiagramPrinter
{
    // Close to real insulation colors. White is grey, or it would not show.
    private static readonly (string Code, string Color)[] WirePaint =
    [
        ("BK", "#000000"), ("BN", "#7A4A21"), ("RD", "#C81E1E"), ("OG", "#D9700F"), ("YE", "#C2A800"), ("GN", "#1D8A3A"),
        ("BU", "#1552B5"), ("VT", "#6F3FC0"), ("GY", "#6E7681"), ("WH", "#A8AEB8"), ("PK", "#D0578F"), ("TQ", "#0E8F8F"),
    ];

    /// <summary>
    /// A page to add to a document that is printed. A diagram without a sheet gets a page around everything on it. Call it
    /// on a user interface thread; the page does not follow later edits.
    /// </summary>
    public static FrameworkElement CreatePage(WiringDocument document, SheetZones? zones = null, Func<DiagramDevice, string?>? deviceNote = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        // A copy, so that this control never changes a setting of the app's document.
        var owner = new UiWiringDiagram { Document = new WiringDocument(document.State), Zones = zones, DeviceNote = deviceNote };
        var surface = WiringDiagramSurface.ForPrint(owner);
        foreach (var (code, color) in WirePaint) surface.Resources["Ui.Brush.Wire." + code] = Brush(color);
        surface.Background = Brushes.White;
        surface.DeviceFill = Brush("#F4F5F7");
        surface.DeviceStroke = surface.TextBrush = surface.PageEdgeBrush = surface.MarginBrush = Brushes.Black;
        surface.MutedBrush = Brush("#4A5160");
        surface.GridBrush = Brush("#C9CED6");
        TextElement.SetFontFamily(surface, new FontFamily("Segoe UI"));
        var size = new Size(surface.Width, surface.Height);
        surface.Measure(size);
        surface.Arrange(new Rect(size));
        surface.UpdateLayout();
        return surface;
    }

    private static SolidColorBrush Brush(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }
}
