using System.Globalization;
using UILibrary.Wpf.Diagrams;

namespace UILibrary.Wpf.Projects;

public sealed record BomRow(int Quantity, string Manufacturer, string PartNumber, string Description, string Tags)
{
    /// <summary>Where the parts are: "Plate", "Door", "Field" or several of them. Empty when it is not known.</summary>
    public string Place { get; init; } = "";
}

/// <param name="Length">In meters: the length on the wire, or else an estimate from the layout.</param>
/// <param name="Place">"Panel" with both ends on the mounting plate, "Door" with an end on the door, "Field" with an end outside.</param>
public sealed record WireRow(string SheetId, string WireId, int Sheet, string Number, string From, string To, string Circuit, double? Voltage,
    string Size, string Color, double? Length, bool IsEstimate, string Place)
{
    public string LengthText => Length is { } l ? l.ToString("0.0", CultureInfo.CurrentCulture) + (IsEstimate ? " est." : "") : "";
}

public sealed record TerminalRow(string Strip, string Terminal, string WiresA, string ToA, string WiresB, string ToB);

public sealed record IoRow(string Key, string SheetId, string DeviceId, string Controller, string Type, string Terminal, string Label, string Kind,
    string ConnectedTo, string Wire, string Comment)
{
    public string State => ConnectedTo == "" ? "Spare" : "Used";
}

public sealed record ReferenceRow(string SheetId, string DeviceId, string Name, string Kind, string Position, string Symbol, string Others);

/// <summary>The lists for the workshop and for purchasing. All follow from the drawings.</summary>
public static class ProjectLists
{
    /// <summary>
    /// The parts to buy: components, what the user added as <see cref="PartInfo.Accessories"/>, and the rails and ducts of the mounting plate, a row for each length.
    /// </summary>
    /// <param name="piping">A piping drawing that belongs to the project. Its components are listed too, but for pipe fittings. One with the tag of a wired device is the same part.</param>
    /// <param name="pipingSheetId">Its components have what the user entered under this id, a slash and their own id, see <see cref="WiringProject.SetPart"/>.</param>
    public static IReadOnlyList<BomRow> Bom(ProjectIndex index, WiringDocument? piping = null, string pipingSheetId = "")
    {
        var piped = piping?.Devices.Where(PipingLink.IsPart).ToList() ?? [];
        var joined = piped.ToDictionary(d => d.Id, d => PipingLink.WiredAs(index, d));
        var wired = joined.Values.SelectMany(c => c).ToHashSet();
        var rows = index.Components.Where(c => !wired.Contains(c)).SelectMany(c => PartsOf(index, c).Select(p => Row(p, index.PlaceOf(c)))).ToList();
        foreach (var device in piped)
        {
            var own = index.Project.Parts.GetValueOrDefault($"{pipingSheetId}/{device.Id}") ?? new PartInfo();
            var place = joined[device.Id] is [var first, ..] ? index.PlaceOf(first) : own.Place ?? device.Definition.Place;
            rows.AddRange(PartsOf(index, device, own, joined[device.Id]).Select(p => Row(p, place)));
            AddAccessories(own, device.Tag, place);
        }
        foreach (var component in index.Components) AddAccessories(index.PartOf(component), component.Tag, index.PlaceOf(component));
        AddAccessories(index.Project.Parts.GetValueOrDefault(WiringProject.PanelKey) ?? new PartInfo(), "", null);
        rows.AddRange(index.Project.Sheets.SelectMany(s => PartsListEntry.ModulePlugs(s.Document.State)).Select(p => Row((p.Tag, p.Manufacturer ?? "", p.PartNumber ?? "", p.Name), MountingPlace.Plate)));
        rows.AddRange(index.Project.Layout.State.Fixtures.Select(f => Row(("", f.Manufacturer ?? "", f.PartNumber ?? "", f.Description), MountingPlace.Plate)));
        return [.. rows.GroupBy(r => (r.Maker, r.Number, r.Description))
            .OrderByDescending(g => g.Key.Maker != "" && g.Key.Maker == index.Project.FirstManufacturer).ThenBy(g => g.Key.Maker == "").ThenBy(g => g.Key.Maker).ThenBy(g => g.Key.Description)
            .Select(g => new BomRow(g.Sum(r => r.Count), g.Key.Maker, g.Key.Number, g.Key.Description, string.Join(", ", g.Select(r => r.Tag).Where(t => t != "").Distinct()))
            {
                Place = string.Join(", ", g.Select(r => r.Place).OfType<MountingPlace>().Distinct().Order()),
            })];

        void AddAccessories(PartInfo part, string tag, MountingPlace? place) =>
            rows.AddRange(part.Accessories.Where(a => a.Quantity > 0).Select(a => Row((tag, a.Manufacturer ?? "", a.PartNumber ?? "", a.Description), place, a.Quantity)));
        static (string Tag, string Maker, string Number, string Description, MountingPlace? Place, int Count) Row((string Tag, string Maker, string Number, string Description) part, MountingPlace? place, int count = 1) =>
            (part.Tag, part.Maker, part.Number, part.Description, place, count);
    }

    // As in the parts list of a single drawing: real parts and terminals with one tag count one by one, symbols of one device once.
    private static IEnumerable<(string Tag, string Maker, string Number, string Description)> PartsOf(ProjectIndex index, Component component)
    {
        var (own, main) = (index.PartOf(component), component.Main.Device);
        var parts = PartsListEntry.CountedOneByOne(component.Places.Select(p => p.Device));
        // A number that the user entered makes a symbol a real part.
        if (parts.Count == 0 || own.PartNumber is not null && !parts.Exists(d => d.Definition == main.Definition)) parts.Insert(0, main);
        return parts.Select(d => d.Definition == main.Definition
            ? (component.Tag, own.Manufacturer ?? d.Definition.Manufacturer ?? "", own.PartNumber ?? d.Definition.PartNumber ?? "", own.Description ?? DescriptionOf(index, component))
            : (component.Tag, d.Definition.Manufacturer ?? "", d.Definition.PartNumber ?? "", d.Definition.Name));
    }

    // A piping component and its wiring devices are one part. What the user entered goes first, then the drawing that knows the product better.
    private static IEnumerable<(string Tag, string Maker, string Number, string Description)> PartsOf(ProjectIndex index, DiagramDevice piped, PartInfo own, IReadOnlyList<Component> wired)
    {
        var name = piped.Definition;
        if (wired.Count == 0)
        {
            yield return (piped.Tag, own.Manufacturer ?? name.Manufacturer ?? "", own.PartNumber ?? name.PartNumber ?? "", own.Description ?? name.Name);
            yield break;
        }
        var (main, entered) = (wired[0].Definition, index.PartOf(wired[0]));
        var byWiring = string.IsNullOrEmpty(name.Manufacturer) || !string.IsNullOrEmpty(main.PartNumber);
        yield return (PipingLink.IsSame(wired[0].Tag, piped.Tag) ? wired[0].Tag : piped.Tag, entered.Manufacturer ?? own.Manufacturer ?? (byWiring ? main.Manufacturer : null) ?? name.Manufacturer ?? "",
            entered.PartNumber ?? own.PartNumber ?? main.PartNumber ?? name.PartNumber ?? "",
            entered.Description ?? own.Description ?? (byWiring && !string.IsNullOrEmpty(main.Manufacturer) ? DescriptionOf(index, wired[0]) : name.Name));
        // Real parts with the same tag, and the second module of a valve station when the user gave it a number of its own.
        foreach (var more in PartsOf(index, wired[0]).Skip(1)) yield return more;
        foreach (var more in wired.Skip(1).Where(c => index.PartOf(c).PartNumber is not null).SelectMany(c => PartsOf(index, c))) yield return more;
    }

    public static string DescriptionOf(ProjectIndex index, Component component) =>
        index.Project.Layout.State.Find(component.Key)?.Variant is { } size ? $"{component.Definition.Name}, enclosure {size}" : component.Definition.Name;

    /// <summary>
    /// The real wires. One that is drawn in two parts, with an off-page reference between them, is one row. Where a reference
    /// has more than two places, the first one feeds all others; another order of the same connections is just as right.
    /// </summary>
    public static IReadOnlyList<WireRow> Wires(ProjectIndex index) => [.. Drawn(index).Select(w => Row(index, w))];

    internal static List<DrawnWire> Drawn(ProjectIndex index)
    {
        var placed = index.Project.Sheets.SelectMany(s => s.Document.Wires.Select(w => (Sheet: s, Wire: w))).ToList();
        (TerminalRef Far, string? Link) Split(ProjectSheet sheet, DiagramWire wire)
        {
            string? LinkOf(TerminalRef end) => sheet.Document.State.FindDevice(end.DeviceId) is { } d && d.Definition.Kind == DeviceKind.OffPageReference && d.Tag != "" ? d.Tag : null;
            return (LinkOf(wire.From), LinkOf(wire.To)) switch
            {
                (null, { } to) => (wire.From, to), ({ } from, null) => (wire.To, from), _ => (wire.From, null),
            };
        }
        var first = placed.Where(p => Split(p.Sheet, p.Wire).Link is not null).GroupBy(p => Split(p.Sheet, p.Wire).Link!, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var drawn = new List<DrawnWire>();
        foreach (var (sheet, wire) in placed)
        {
            var (far, link) = Split(sheet, wire);
            if (link is not null && first.TryGetValue(link, out var origin))
            {
                if (origin.Wire == wire && origin.Sheet == sheet) continue; // part of the rows of the others
                var start = Split(origin.Sheet, origin.Wire).Far;
                drawn.Add(new(link, origin.Sheet, origin.Wire, start, sheet, wire, far));
            }
            else drawn.Add(new(null, sheet, wire, wire.From, sheet, wire, wire.To));
        }
        return drawn;
    }

    /// <summary>A real wire: its first half with the far end, and its second half. Both are the same when it is drawn in one piece, without a reference.</summary>
    internal sealed record DrawnWire(string? Reference, ProjectSheet FromSheet, DiagramWire First, TerminalRef From, ProjectSheet ToSheet, DiagramWire Second, TerminalRef To)
    {
        // What a half does not say is empty, so that the other one counts.
        public (string First, string Second) Sizes => (First.Size?.ToString() ?? "", Second.Size?.ToString() ?? "");
        public (string First, string Second) Colors => (ColorOf(FromSheet, First), ColorOf(ToSheet, Second));
        public (string First, string Second) Circuits => (NameOf(First.Circuit), NameOf(Second.Circuit));

        private static string ColorOf(ProjectSheet sheet, DiagramWire wire) => wire.ColorOverride is null && wire.Circuit == CircuitType.Unspecified ? "" : sheet.Document.State.ColorOf(wire);
        private static string NameOf(CircuitType type) => type == CircuitType.Unspecified ? "" : CircuitTypes.All.First(c => c.Type == type).Name;
    }

    internal static bool Differ((string First, string Second) halves) => halves.First != "" && halves.Second != "" && halves.First != halves.Second;
    private static string Both((string First, string Second) halves) => Differ(halves) ? $"{halves.First} / {halves.Second}" : halves.First == "" ? halves.Second : halves.First;

    private static WireRow Row(ProjectIndex index, DrawnWire drawn)
    {
        var (fromSheet, first, from, sheet, wire, to) = (drawn.FromSheet, drawn.First, drawn.From, drawn.ToSheet, drawn.Second, drawn.To);
        var length = drawn.Reference is null ? wire.Length : first.Length + wire.Length; // null when a half has none
        var state = sheet.Document.State;
        var bus = wire.From.TerminalId.StartsWith("BUS-") && state.FindTerminal(wire.From)?.Signal == SignalType.ExpansionBus;
        var ends = new[] { index.ComponentOf(fromSheet, from.DeviceId), index.ComponentOf(sheet, to.DeviceId) };
        var estimate = length is null && !bus && ends is [{ } a, { } b] ? EstimateLength(index, a, b) : null;
        var known = ends.OfType<Component>().Select(index.PlaceOf).ToList();
        return new WireRow(sheet.Id, wire.Id, index.Project.NumberOf(sheet), wire.Number == "" ? first.Number : wire.Number, NameOf(index, fromSheet, from), NameOf(index, sheet, to),
            bus ? "Module connector" : Both(drawn.Circuits) is { Length: > 0 } circuit ? circuit : CircuitTypes.All.First(c => c.Type == wire.Circuit).Name, wire.Voltage ?? first.Voltage, Both(drawn.Sizes),
            bus ? "" : Both(drawn.Colors) is { Length: > 0 } color ? color : state.ColorOf(wire), length ?? estimate, estimate is not null, known.Count == 0 ? "" : known.Max() switch { MountingPlace.Plate => "Panel", var place => place.ToString() });
    }

    // A reference is not where a wire ends, so the list says where it goes on.
    private static string NameOf(ProjectIndex index, ProjectSheet sheet, TerminalRef end)
    {
        var device = sheet.Document.State.FindDevice(end.DeviceId)!;
        return device.Definition.Kind == DeviceKind.OffPageReference ? $"{device.Tag} {index.OtherPlaces(sheet, device)}".Trim() : $"{device.Tag}:{end.TerminalId}";
    }

    /// <summary>Along the plate's edges between the middles of both devices, plus the allowance. Null unless both are placed.</summary>
    private static double? EstimateLength(ProjectIndex index, Component from, Component to)
    {
        var layout = index.Project.Layout.State;
        LayoutItem? Item(Component c) => c.Places.Select(p => layout.Find($"{p.Sheet.Id}/{p.Device.Id}")).FirstOrDefault(i => i is not null);
        if (Item(from) is not { } a || Item(to) is not { } b) return null;
        var distance = Math.Abs(a.X + a.Width / 2 - b.X - b.Width / 2) + Math.Abs(a.Y + a.Height / 2 - b.Y - b.Height / 2);
        return Math.Ceiling((distance + layout.WireAllowance) / 100) / 10;
    }

    /// <summary>The terminal strips, with what is wired to each side.</summary>
    public static IReadOnlyList<TerminalRow> Terminals(ProjectIndex index)
    {
        var rows = new List<TerminalRow>();
        foreach (var component in index.Components.Where(c => c.Definition.Kind == DeviceKind.TerminalBlock))
        {
            var groups = component.Definition.Terminals.GroupBy(t => t.Id.EndsWith('a') || t.Id.EndsWith('b') ? t.Id[..^1] : t.Id);
            foreach (var group in groups)
            {
                var a = SideOf(index, component, group.First().Id);
                var b = group.Count() > 1 ? SideOf(index, component, group.Last().Id) : ("", "");
                rows.Add(new TerminalRow(component.Tag, group.Key, a.Item1, a.Item2, b.Item1, b.Item2));
            }
        }
        return rows;
    }

    private static (string Wires, string To) SideOf(ProjectIndex index, Component component, string terminal)
    {
        var wires = new List<string>();
        var ends = new List<string>();
        foreach (var place in component.Places)
        {
            var here = new TerminalRef(place.Device.Id, terminal);
            foreach (var wire in place.Sheet.Document.Wires.Where(w => w.Touches(here)))
            {
                wires.Add(wire.Number);
                ends.Add(NameOf(index, place.Sheet, wire.From == here ? wire.To : wire.From));
            }
        }
        return (string.Join(", ", wires.Where(w => w != "").Distinct()), string.Join(", ", ends));
    }

    /// <summary>Every input, output and bus terminal of the controllers, modules and drives of a make. General symbols are left out.</summary>
    public static IReadOnlyList<IoRow> Io(ProjectIndex index)
    {
        var rows = new List<IoRow>();
        foreach (var component in index.Components.Where(c => c.Definition is { Kind: DeviceKind.Controller or DeviceKind.Drive, Manufacturer: not null }))
        {
            var place = component.Main;
            foreach (var terminal in component.Definition.Terminals)
            {
                var kind = terminal.Signal switch
                {
                    SignalType.AnalogInput => "Analog input", SignalType.AnalogOutput => "Analog output", SignalType.DigitalInput => "Digital input",
                    SignalType.Relay => "Relay", SignalType.Stepper => "Stepper", SignalType.Communication when int.TryParse(terminal.Id, out _) => "Bus", _ => null,
                };
                if (kind is null) continue;
                var wired = index.IsWired(component, terminal.Id);
                var net = index.NetOf(component, terminal.Id);
                var others = net.Ends.Where(t => t.Component != component).Select(t => t.Name).Distinct().ToList();
                var to = !wired ? "" : others.Count == 0 ? "wired, no device" : string.Join(", ", others.Take(5)) + (others.Count > 5 ? " …" : "");
                var key = WiringProject.IoKey(component.Key, terminal.Id);
                rows.Add(new IoRow(key, place.Sheet.Id, place.Device.Id, component.Tag, component.Definition.Name, terminal.Id, terminal.Label, kind, to,
                    wired ? string.Join(", ", net.Wires.Select(w => w.Wire.Number).Where(n => n != "").Distinct()) : "", index.Project.IoComments.GetValueOrDefault(key, "")));
            }
        }
        return rows;
    }

    /// <summary>Off-page references, and devices drawn in more than one place.</summary>
    public static IReadOnlyList<ReferenceRow> References(ProjectIndex index)
    {
        ReferenceRow Row(Placement p, string kind) => new(p.Sheet.Id, p.Device.Id, p.Device.Tag, kind, p.Position, p.Device.Definition.Name,
            index.OtherPlaces(p.Sheet, p.Device) ?? "nowhere else");
        return [.. index.Links.OrderBy(l => l.Key, StringComparer.OrdinalIgnoreCase).SelectMany(l => l).Select(p => Row(p, "Off-page reference")),
            .. index.Components.Where(c => c.Places.Count > 1).SelectMany(c => c.Places).Select(p => Row(p, "Device"))];
    }
}
