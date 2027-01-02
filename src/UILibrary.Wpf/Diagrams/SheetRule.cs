using System.Windows;

namespace UILibrary.Wpf.Diagrams;

/// <summary>Warns about devices, wires and texts that reach outside the sheet, devices and texts that touch the project legend, and a legend that
/// does not fit. A diagram without a sheet has no outside.</summary>
public sealed class SheetRule : IDiagramRule
{
    public IEnumerable<DiagramIssue> Check(DiagramState state)
    {
        if (state.Sheet is not { } sheet) yield break;
        // Room for rounding: inch sizes do not end on whole units.
        var page = Rect.Inflate(sheet.Page, 0.01, 0.01);
        var devices = state.Devices.Where(d => !page.Contains(d.Bounds)).ToList();
        var routes = WireRouter.RoutesOf(state);
        var wires = state.Wires.Where(w => routes.TryGetValue(w.Id, out var route) && !route.All(page.Contains)).ToList();
        var texts = state.Texts.Where(t => !page.Contains(t.Bounds)).ToList();
        if (devices.Count + wires.Count + texts.Count > 0)
            yield return new DiagramIssue(IssueSeverity.Warning, UiTexts.Fill($"Outside the {sheet.Size.Name} sheet: ")
                + Names([.. devices.Select(d => d.Tag), .. wires.Select(w => w.Number == "" ? UiTexts.Get("a cable") : $"{(w.IsPipe ? UiTexts.Get("pipe") : UiTexts.Get("wire"))} {w.Number}"), .. texts.Select(t => UiTexts.Fill($"text {t.Summary}"))]) + ".",
                [.. devices.Select(d => d.Id), .. wires.Select(w => w.Id), .. texts.Select(t => t.Id)]);

        var legend = LegendLayout.Of(state);
        var lines = legend.Omitted.Where(i => i.Kind is not (LegendItemKind.Heading or LegendItemKind.Note))
            .Select(i => i.Kind == LegendItemKind.WireColor ? i.Value : i.Text).ToList();
        if (lines.Count > 0)
            yield return new DiagramIssue(IssueSeverity.Warning, UiTexts.Fill($"The project legend does not fit on the sheet. Missing: {Names(lines)}."), []);
        var under = legend.Box.IsEmpty ? [] : state.Devices.Where(d => d.Bounds.IntersectsWith(legend.Box)).ToList();
        var over = legend.Box.IsEmpty ? [] : state.Texts.Where(t => t.Bounds.IntersectsWith(legend.Box)).ToList();
        if (over.Count > 0)
            yield return new DiagramIssue(IssueSeverity.Warning, UiTexts.Fill($"On the project legend: text {Names([.. over.Select(t => t.Summary)])}."), [.. over.Select(t => t.Id)]);
        if (under.Count > 0)
            yield return new DiagramIssue(IssueSeverity.Warning, UiTexts.Fill($"Under the project legend: {Names([.. under.Select(d => d.Tag)])}."), [.. under.Select(d => d.Id)]);
    }

    internal static string Names(IReadOnlyList<string> names) =>
        string.Join(", ", names.Take(6)) + (names.Count > 6 ? UiTexts.Fill($" and {names.Count - 6} more") : "");
}
