using System.IO;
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
        var surface = CreateSurface(document, zones, deviceNote);
        var size = new Size(surface.Width, surface.Height);
        surface.Measure(size);
        surface.Arrange(new Rect(size));
        surface.UpdateLayout();
        return surface;
    }

    /// <summary>
    /// Writes the drawing as an SVG picture at its true size, which stays sharp at any scale and can be edited. Texts stay texts, and wires, devices and so on are groups of
    /// their own. Call it on a user interface thread.
    /// </summary>
    public static void WriteSvg(WiringDocument document, Stream target, SheetZones? zones = null, Func<DiagramDevice, string?>? deviceNote = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        var surface = CreateSurface(document, zones, deviceNote);
        SvgWriter.Write(surface.MakeLayers(), new Size(surface.Width, surface.Height), TitleOf(document), target);
    }

    /// <summary>
    /// Writes the drawing for a CAD program, as DXF of version R12. One unit is 1 mm. Wires, devices, wire numbers and so on are on layers of their own. Fills, line widths
    /// and a logo are left out, a striped wire has its first color, and all colors are the nearest numbered ones. Call it on a user interface thread.
    /// </summary>
    public static void WriteDxf(WiringDocument document, Stream target, SheetZones? zones = null, Func<DiagramDevice, string?>? deviceNote = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        var surface = CreateSurface(document, zones, deviceNote);
        surface.HasLabelsBeside = true;
        DxfWriter.Write(surface.MakeLayers(), new Size(surface.Width, surface.Height), target);
    }

    private static string TitleOf(WiringDocument document) =>
        string.Join(", ", document.Legend?.Details.Select(d => d.Value).Where(v => !string.IsNullOrWhiteSpace(v)) ?? []) is { Length: > 0 } title ? title : UiTexts.Get("Diagram");

    private static WiringDiagramSurface CreateSurface(WiringDocument document, SheetZones? zones, Func<DiagramDevice, string?>? deviceNote)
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
        return surface;
    }

    private static SolidColorBrush Brush(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }
}
