using System.Globalization;
using System.Windows;
using UILibrary.Wpf.Diagrams;

namespace UILibrary.Wpf.Projects;

/// <summary>How drawings look. These follow common practice; neither was checked against a standard.</summary>
public enum DrawingConvention { Iec, NorthAmerican }

public enum WireNumbering { Sequential, BySheet }

/// <summary>Symbols, tags and cross-references of a <see cref="DrawingConvention"/>.</summary>
public static class Conventions
{
    public static SymbolStyle SymbolsOf(DrawingConvention convention) =>
        convention == DrawingConvention.Iec ? SymbolStyle.Iec : SymbolStyle.NorthAmerican;

    /// <summary>IEC sheets have ten numbered columns. North American ones have line numbers on the left: 200 to 219 on sheet 2.</summary>
    public static SheetZones ZonesOf(DrawingConvention convention, int sheetNumber) =>
        convention == DrawingConvention.Iec ? new SheetZones(10) : new SheetZones(0, 20, sheetNumber * 100);

    /// <summary>"/2.4" for sheet 2, column 4, or "207" for a line number.</summary>
    public static string PositionText(DrawingConvention convention, int sheetNumber, DiagramSheet? sheet, Rect bounds)
    {
        var center = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        var zones = ZonesOf(convention, sheetNumber);
        if (sheet is null) return Invariant($"/{sheetNumber}");
        return convention == DrawingConvention.Iec ? Invariant($"/{sheetNumber}.{zones.ColumnAt(sheet, center)}") : zones.RowAt(sheet, center);
    }

    public static string TagOf(DrawingConvention convention, DeviceDefinition definition, int number) =>
        definition.Kind == DeviceKind.OffPageReference ? Invariant($"REF{number}")
        : convention == DrawingConvention.Iec ? Invariant($"-{definition.TagPrefix}{number}")
        : Invariant($"{AmericanPrefix(definition)}{number}");

    // Customary abbreviations.
    private static string AmericanPrefix(DeviceDefinition d) => d switch
    {
        { Kind: DeviceKind.Drive } => "VFD",
        { Expansion: not null } => "PLC",
        { Kind: DeviceKind.Compressor, Manufacturer: not null } => "COMP",
        { Category: "Pressure transmitters" } => "PT",
        { Category: "Field switches" } => d.Name switch
        {
            var n when n.Contains("ressure") => "PS", var n when n.Contains("emperature") => "TS", var n when n.Contains("Flow") => "FS",
            var n when n.Contains("Float") => "FLS", _ => "LS",
        },
        _ when d.Id.StartsWith("fuse") => "FU",
        _ when d.Id.StartsWith("disconnect") => "DISC",
        { Category: "Surge protection" } => "SPD",
        _ when d.Category == "Circuit breakers" || d.Id.StartsWith("breaker") || d.Id.Contains("motor-breaker") => "CB",
        _ when d.Id.StartsWith("overload") => "OL",
        _ when d.TagPrefix == "K" && d.Name.Contains("ontactor") => "M",
        { TagPrefix: "K" } => "CR",
        { TagPrefix: "M" } => "MTR", { TagPrefix: "Q" } => "CB", { TagPrefix: "X" } => "TB", { TagPrefix: "G" } => "PWR",
        { Id: "transformer" } => "XFMR", { TagPrefix: "P" } => "LT",
        _ when d.Id.StartsWith("button") => "PB",
        _ when d.Id.StartsWith("selector") => "SS",
        _ => d.TagPrefix,
    };

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
