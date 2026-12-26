using UILibrary.Wpf.Diagrams;

namespace UILibrary.Wpf.Projects;

/// <summary>A finding, with where to look and what it is based on.</summary>
public sealed record ProjectIssue(IssueSeverity Severity, string Area, string Message, string? SheetId = null, IReadOnlyList<string>? ItemIds = null)
{
    /// <summary>The document behind the finding, if one is.</summary>
    public string Source { get; init; } = "";
    /// <summary>The clause of a standard it is about, for a finding of a <see cref="WiringStandard"/>.</summary>
    public StandardReference? Reference { get; init; }
}

/// <summary>
/// Checks across a whole project. They find slips in the drawings, and what a derived project adds in <see cref="WiringProject.Check"/>, such as known wiring mistakes at certain devices. With
/// <see cref="WiringProject.Standards"/> they also compare wire colors, sizes and marks with UL 508A, NFPA 79 or IEC 60204-1. That is a small part of each: no
/// finding is not compliance, and nothing here assesses a safety function.
/// </summary>
public static class ProjectChecks
{
    public static IReadOnlyList<ProjectIssue> Run(WiringProject project)
    {
        var index = project.Index;
        return [.. Drawing(index).Concat(Library(project)).Concat(Layout(index)).Concat(project.Check(index))
            .Concat(project.Standards.SelectMany(s => s.Check(index))).OrderByDescending(i => i.Severity)];
    }

    /// <summary>A finding at a component.</summary>
    public static ProjectIssue At(Component c, IssueSeverity severity, string area, string message, string source = "") =>
        new(severity, area, message, c.Main.Sheet.Id, [c.Main.Device.Id]) { Source = source };

    /// <summary>Its tag and name, for the text of a finding.</summary>
    public static string Label(Component c) => $"{(c.Tag == "" ? "A device" : c.Tag)} ({c.Definition.Name})";

    // ---- Drawing ----

    private static IEnumerable<ProjectIssue> Drawing(ProjectIndex index)
    {
        foreach (var c in index.Components)
        {
            if (c.Tag == "") yield return At(c, IssueSeverity.Warning, "Drawing", $"{Label(c)} has no tag.");
            // With a part number it is a part of its own, such as a contact block.
            else if (c.Definition.Kind == DeviceKind.Contact && (index.PartOf(c).PartNumber ?? c.Definition.PartNumber) is null)
                yield return At(c, IssueSeverity.Warning, "Drawing", $"{c.Tag} is only a contact: no relay or other device in the project has this tag.");
            var devices = c.Places.Where(p => p.Device.Definition.Kind != DeviceKind.Contact).ToList();
            if (devices.Count > 1)
                yield return new(IssueSeverity.Error, "Drawing", $"The tag {c.Tag} is on {devices.Count} devices: {string.Join(", ", devices.Select(d => d.Position))}.",
                    devices[1].Sheet.Id, [devices[1].Device.Id]);
            else if (c.Places.SelectMany(p => p.Device.Definition.Terminals).GroupBy(t => t.Id).Where(g => g.Count() > 1).Select(g => g.Key).ToList() is { Count: > 0 } twice)
                yield return new(IssueSeverity.Error, "Drawing", $"{c.Tag} has terminal {string.Join(", ", twice)} more than once: {string.Join(", ", c.Places.Select(p => p.Position))}.",
                    c.Places[^1].Sheet.Id, [c.Places[^1].Device.Id]);
            if (c.Places.All(p => !p.Sheet.Document.Wires.Any(w => w.Touches(p.Device.Id))))
                yield return At(c, IssueSeverity.Info, "Drawing", $"{Label(c)} has no wires.");
        }
        foreach (var link in index.Links)
        {
            var first = link.First();
            if (link.Key == "" || link.Count() == 1)
                yield return new(IssueSeverity.Warning, "Drawing", link.Key == "" ? "An off-page reference has no name." : $"The reference {link.Key} at {first.Position} leads nowhere.",
                    first.Sheet.Id, [first.Device.Id]);
            foreach (var place in link.Where(p => !p.Sheet.Document.Wires.Any(w => w.Touches(p.Device.Id))))
                yield return new(IssueSeverity.Warning, "Drawing", $"The reference {link.Key} at {place.Position} has no wire.", place.Sheet.Id, [place.Device.Id]);
        }

        foreach (var sheet in index.Project.Sheets.Where(s => IsFull(s)))
            yield return new(IssueSeverity.Info, "Drawing", $"Sheet {index.Project.NumberOf(sheet)} is getting full. Move a group of devices to another sheet.", sheet.Id);

        var numbered = index.Nets.SelectMany(n => n.Wires.Where(w => w.Wire.Number != "").Select(w => (Net: n, Wire: w))).ToList();
        foreach (var number in numbered.Where(w => !w.Net.IsEarth).GroupBy(w => w.Wire.Wire.Number).Where(g => g.Select(w => w.Net).Distinct().Count() > 1))
        {
            var other = number.First(w => w.Net != number.First().Net).Wire;
            yield return new(IssueSeverity.Error, "Wire numbers", $"Wire number {number.Key} is on {number.Select(w => w.Net).Distinct().Count()} separate potentials.", other.Sheet.Id, [other.Wire.Id]);
        }
        foreach (var net in index.Nets)
        {
            var numbers = net.Wires.Select(w => w.Wire.Number).Distinct().ToList();
            if (numbers.Count > 1)
                yield return new(IssueSeverity.Info, "Wire numbers", $"One potential has the wire numbers {string.Join(", ", numbers.Select(n => n == "" ? "none" : n))}. Renumbering gives it one.",
                    net.Wires[^1].Sheet.Id, [net.Wires[^1].Wire.Id]);
            var volts = net.Wires.Select(w => w.Wire.Voltage).OfType<double>().Distinct().ToList();
            if (volts.Count > 1)
                yield return new(IssueSeverity.Warning, "Voltages", $"Wires of one potential state different voltages: {string.Join(", ", volts.Select(v => v + " V"))}.",
                    net.Wires[^1].Sheet.Id, [net.Wires[^1].Wire.Id]);
        }
        foreach (var wire in ProjectLists.Drawn(index).Where(w => w.Reference is not null))
        {
            var (one, two) = (index.Project.NumberOf(wire.FromSheet), index.Project.NumberOf(wire.ToSheet));
            var differ = new[] { ("size", wire.Sizes), ("color", wire.Colors), ("circuit", wire.Circuits) }.Where(p => ProjectLists.Differ(p.Item2))
                .Select(p => $"{p.Item1} {p.Item2.First} on sheet {one} and {p.Item2.Second} on sheet {two}").ToList();
            if (differ.Count > 0)
                yield return new(IssueSeverity.Warning, "Drawing", $"The wire at reference {wire.Reference} is one wire, but its halves differ: {string.Join(", ", differ)}.", wire.ToSheet.Id, [wire.Second.Id]);
        }
        var unsized = index.Nets.SelectMany(n => n.Wires).Where(w => w.Wire.Size is null).ToList();
        if (unsized.Count > 0)
            yield return new(IssueSeverity.Info, "Drawing", $"{unsized.Count} {(unsized.Count == 1 ? "wire has" : "wires have")} no size yet.", unsized[0].Sheet.Id,
                [.. unsized.Where(w => w.Sheet == unsized[0].Sheet).Select(w => w.Wire.Id)]);
        var generic = index.Components.Where(c => (index.PartOf(c).PartNumber ?? c.Definition.PartNumber) is null && c.Definition.Manufacturer is null).ToList();
        if (generic.Count > 0)
            yield return At(generic[0], IssueSeverity.Info, "Parts", $"{generic.Count} {(generic.Count == 1 ? "component has" : "components have")} no part number yet: {Names(generic)}.");
    }

    /// <summary>Whether the devices, with the room that their wires need, take up more than half of a sheet.</summary>
    public static bool IsFull(ProjectSheet sheet) => sheet.Document.Sheet is { } paper && IsFull(paper, sheet.Document.Devices);

    public static bool IsFull(DiagramSheet paper, IEnumerable<DiagramDevice> devices) => paper.Frame is var frame
        && devices.Sum(d => (d.Size.Width + 60) * (d.Size.Height + 60)) > frame.Width * frame.Height / 2;

    // The library's own checks: expansion chains, terminals that exclude each other and the edge of the sheet.
    private static IEnumerable<ProjectIssue> Library(WiringProject project)
    {
        foreach (var sheet in project.Sheets)
        {
            foreach (var issue in new ExpansionRule().Check(sheet.Document.State))
                yield return new(issue.Severity, "Expansion", issue.Message, sheet.Id, issue.ItemIds) { Source = sheet.Document.State.FindDevice(issue.ItemIds[0])?.Definition.Expansion?.Source ?? "" };
            foreach (var issue in new TerminalChoiceRule().Check(sheet.Document.State))
                yield return new(issue.Severity, "Terminals", issue.Message, sheet.Id, issue.ItemIds) { Source = sheet.Document.State.FindDevice(issue.ItemIds[0])?.Definition.Source ?? "" };
            foreach (var issue in new SheetRule().Check(sheet.Document.State))
                yield return new(issue.Severity, "Drawing", $"Sheet {project.NumberOf(sheet)}: {issue.Message}", sheet.Id, issue.ItemIds);
        }
    }

    // ---- Layout ----

    private static IEnumerable<ProjectIssue> Layout(ProjectIndex index)
    {
        var state = index.Project.Layout.State;
        var items = state.Items.Select(i => (Item: i, Component: index.FindComponent(i.Key))).Where(i => i.Component is not null).ToList();
        foreach (var (_, c) in items.Where(i => !index.IsOnPlate(i.Component!)))
            yield return Finding(c!, IssueSeverity.Info, $"{c!.Tag} is drawn on the mounting plate, but its place is {(index.PlaceOf(c) == MountingPlace.Door ? "the door" : "the field")}.");
        for (var a = 0; a < items.Count; a++)
        {
            var (item, component) = (items[a].Item, items[a].Component!);
            // Such as after the change to another drive was undone on the drawing only.
            if (item.Variant is { } variant && PhysicalData.SizesOf(component.Definition).All(s => s.Variant != variant))
                yield return Finding(component, IssueSeverity.Warning, $"{component.Tag} has enclosure {variant} on the mounting plate, which the {component.Definition.Name} does not come in. Choose its size again.");
            if (!PanelLayout.Inside(state, item)) yield return Finding(component, IssueSeverity.Error, $"{component.Tag} reaches outside the mounting plate.");
            else if (item.Clearance.Top < -0.01 || item.Clearance.Bottom > state.PlateHeight + 0.01)
                yield return Finding(component, IssueSeverity.Warning, $"{component.Tag} needs {item.ClearAbove:0} mm above and {item.ClearBelow:0} mm below, more than the plate leaves. Check the space to the enclosure.");
            for (var b = a + 1; b < items.Count; b++)
            {
                var (other, tag) = (items[b].Item, items[b].Component!.Tag);
                if (PanelLayout.Overlap(item.Bounds, other.Bounds)) yield return Finding(component, IssueSeverity.Error, $"{component.Tag} and {tag} overlap.");
                else if (PanelLayout.Collides(item, other)) yield return Finding(component, IssueSeverity.Error, $"{component.Tag} and {tag} are too close: one is in the cooling space of the other.");
            }
            foreach (var duct in state.Fixtures.Where(f => f.Kind == FixtureKind.Duct))
                if (PanelLayout.Overlap(item.Bounds, duct.Bounds)) yield return Finding(component, IssueSeverity.Error, $"{component.Tag} overlaps a wire duct.");
                else if (PanelLayout.Overlap(item.Clearance, duct.Bounds)) yield return Finding(component, IssueSeverity.Warning, $"A wire duct is in the cooling space of {component.Tag}.");
            if (item.OnRail && !state.Fixtures.Any(f => f.Kind == FixtureKind.Rail && Math.Abs(f.Y + f.Height / 2 - item.Y - item.Height / 2) < 1 && f.X <= item.X + 0.01 && f.Bounds.Right >= item.X + item.Width - 0.01))
                yield return Finding(component, IssueSeverity.Warning, $"{component.Tag} is not on a rail.");
        }
        var guessed = items.Where(i => i.Item.IsGuess).Select(i => i.Component!).ToList();
        if (guessed.Count > 0) yield return Finding(guessed[0], IssueSeverity.Warning, $"The size of {Names(guessed)} is a guess, at least in part. Enter it from the data sheet.");
        foreach (var (item, component) in items.Where(i => PhysicalData.SizesOf(i.Component!.Definition).Count > 1))
            if (item.Variant is { } frame)
                yield return Finding(component!, IssueSeverity.Info, $"{component!.Tag} is laid out as enclosure {frame}. The enclosure depends on the drive's power: choose yours in the panel layout.");
        var missing = index.Components.Where(c => index.IsOnPlate(c) && items.All(i => i.Component != c)).ToList();
        if (missing.Count > 0) yield return Finding(missing[0], IssueSeverity.Info, $"Not placed on the mounting plate: {Names(missing)}.");

        static ProjectIssue Finding(Component c, IssueSeverity severity, string message) => At(c, severity, "Layout", message);
    }

    internal static string Names(IReadOnlyList<Component> components) =>
        string.Join(", ", components.Take(6).Select(c => c.Tag)) + (components.Count > 6 ? $" and {components.Count - 6} more" : "");
}
