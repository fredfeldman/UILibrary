using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Reports;

namespace UILibrary.Wpf.Projects;

/// <summary>The lists of a project as plain tables, for Excel and for paper.</summary>
public static class ProjectReports
{
    /// <param name="piping">See <see cref="ProjectLists.Bom"/>.</param>
    /// <param name="pipingSheetId">See <see cref="ProjectLists.Bom"/>.</param>
    public static IReadOnlyList<ReportTable> All(ProjectIndex index, WiringDocument? piping = null, string pipingSheetId = "") =>
    [
        new("Bill of materials", ["Qty", "Manufacturer", "Part number", "Description", "Tags", "Place"],
            [.. ProjectLists.Bom(index, piping, pipingSheetId).Select(r => new object?[] { r.Quantity, r.Manufacturer, r.PartNumber, r.Description, r.Tags, r.Place })]),
        new("Wire list", ["Number", "From", "To", "Circuit", "Voltage", "Size", "Color", "Length (m)", "Length is", "Place", "Sheet"],
            [.. ProjectLists.Wires(index).Select(r => new object?[] { r.Number, r.From, r.To, r.Circuit, r.Voltage, r.Size, r.Color, r.Length,
                r.Length is null ? "" : r.IsEstimate ? "Estimate" : "Entered", r.Place, r.Sheet })]),
        new("Terminal plan", ["Strip", "Terminal", "Wires, side A", "To, side A", "Wires, side B", "To, side B"],
            [.. ProjectLists.Terminals(index).Select(r => new object?[] { r.Strip, r.Terminal, r.WiresA, r.ToA, r.WiresB, r.ToB })]),
        new("Controller IO", ["Device", "Type", "Terminal", "Label", "Kind", "Connected to", "Wire", "Comment"],
            [.. ProjectLists.Io(index).Select(r => new object?[] { r.Controller, r.Type, r.Terminal, r.Label, r.Kind, r.ConnectedTo == "" ? "Spare" : r.ConnectedTo, r.Wire, r.Comment })]),
        // Two labels for each wire, one for each end.
        new("Wire labels", ["Label", "At"],
            [.. ProjectLists.Wires(index).Where(r => r.Number != "").SelectMany(r => new[] { new object?[] { r.Number, r.From }, [r.Number, r.To] })]),
        new("Cross-references", ["Name", "Kind", "Position", "Symbol", "Also at"],
            [.. ProjectLists.References(index).Select(r => new object?[] { r.Name, r.Kind, r.Position, r.Symbol, r.Others })]),
    ];
}
