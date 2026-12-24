using System.Globalization;
using System.Windows;

namespace UILibrary.Wpf.Diagrams;

public enum PaperUnit { Millimeter, Inch }

/// <summary>
/// A paper size, in the unit it is defined in. Which side is given first does not matter: the orientation of the
/// <see cref="DiagramSheet"/> decides that. An app adds its own to <see cref="UiWiringDiagram.PaperSizes"/>.
/// </summary>
public sealed record PaperSize(string Name, double Width, double Height, PaperUnit Unit = PaperUnit.Millimeter)
{
    public const double MillimetersPerInch = 25.4;
    /// <summary>Shortest and longest side a sheet can have, in millimeters.</summary>
    public const double MinSide = 50, MaxSide = 5000;

    public double WidthInMillimeters => Width * PerUnit;
    public double HeightInMillimeters => Height * PerUnit;
    private double PerUnit => Unit == PaperUnit.Inch ? MillimetersPerInch : 1;

    internal bool IsValid => new[] { WidthInMillimeters, HeightInMillimeters }.All(s => s is >= MinSide and <= MaxSide);

    /// <summary>"A3 (297 × 420 mm)".</summary>
    public override string ToString() =>
        string.Create(CultureInfo.CurrentCulture, $"{Name} ({Width} × {Height} {(Unit == PaperUnit.Inch ? "in" : "mm")})");
}

/// <summary>The standard sizes: ISO A, ANSI and ARCH.</summary>
public static class PaperSizes
{
    public static IReadOnlyList<PaperSize> All { get; } =
    [
        new("A4", 210, 297), new("A3", 297, 420), new("A2", 420, 594), new("A1", 594, 841), new("A0", 841, 1189),
        Inches("ANSI A", 8.5, 11), Inches("ANSI B", 11, 17), Inches("ANSI C", 17, 22), Inches("ANSI D", 22, 34), Inches("ANSI E", 34, 44),
        Inches("ARCH A", 9, 12), Inches("ARCH B", 12, 18), Inches("ARCH C", 18, 24), Inches("ARCH D", 24, 36), Inches("ARCH E", 36, 48),
    ];

    public static PaperSize? Find(string name) => All.FirstOrDefault(s => s.Name == name);

    private static PaperSize Inches(string name, double width, double height) => new(name, width, height, PaperUnit.Inch);
}

public enum SheetOrientation { Landscape, Portrait }

/// <summary>Distances from the edge of the page to the margin line, in millimeters.</summary>
public readonly record struct SheetMargins(double Left, double Top, double Right, double Bottom)
{
    public SheetMargins(double all) : this(all, all, all, all) { }
}

/// <summary>
/// The page a diagram is drawn on. Its top-left corner is always the origin of the diagram, and its scale is fixed, so
/// another size never moves or resizes a device.
/// </summary>
public sealed record DiagramSheet(PaperSize Size, SheetOrientation Orientation = SheetOrientation.Landscape)
{
    /// <summary>The scale of every sheet: the 20 units between two terminals are 5 mm on paper.</summary>
    public const double MillimetersPerUnit = 0.25;

    public SheetMargins Margins { get; init; } = new(10);

    /// <summary>The whole page, in diagram units.</summary>
    public Rect Page
    {
        get
        {
            var (a, b) = (Size.WidthInMillimeters, Size.HeightInMillimeters);
            var (small, large) = (Math.Min(a, b) / MillimetersPerUnit, Math.Max(a, b) / MillimetersPerUnit);
            return Orientation == SheetOrientation.Landscape ? new Rect(0, 0, large, small) : new Rect(0, 0, small, large);
        }
    }

    /// <summary>The area inside the margins, in diagram units.</summary>
    public Rect Frame
    {
        get
        {
            var page = Page;
            Point start = new(Margins.Left / MillimetersPerUnit, Margins.Top / MillimetersPerUnit);
            return new Rect(start, new Point(page.Right - Margins.Right / MillimetersPerUnit, page.Bottom - Margins.Bottom / MillimetersPerUnit));
        }
    }

    internal string? WhyInvalid()
    {
        if (Size is not { IsValid: true }) return $"Each side of a sheet must be from {PaperSize.MinSide} to {PaperSize.MaxSide} mm.";
        if (!Enum.IsDefined(Orientation) || !Enum.IsDefined(Size.Unit)) return "The sheet is not valid.";
        if (new[] { Margins.Left, Margins.Top, Margins.Right, Margins.Bottom }.Any(m => !(m >= 0 && double.IsFinite(m)))) return "A margin cannot be negative.";
        return (Margins.Left + Margins.Right) / MillimetersPerUnit < Page.Width && (Margins.Top + Margins.Bottom) / MillimetersPerUnit < Page.Height
            ? null : "The margins leave no room on the sheet.";
    }
}
