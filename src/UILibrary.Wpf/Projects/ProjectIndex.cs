using UILibrary.Wpf.Diagrams;

namespace UILibrary.Wpf.Projects;

/// <summary>A symbol on a sheet.</summary>
public sealed record Placement(ProjectSheet Sheet, int SheetNumber, DiagramDevice Device, string Position);

public sealed record PlacedWire(ProjectSheet Sheet, int SheetNumber, DiagramWire Wire);

/// <summary>One physical device: every symbol with the same tag, on any sheet.</summary>
public sealed class Component
{
    internal Component(string tag, IReadOnlyList<Placement> places)
    {
        (Tag, Places) = (tag, places);
        Main = places.FirstOrDefault(p => p.Device.Definition.Kind != DeviceKind.Contact) ?? places[0];
        Key = $"{Main.Sheet.Id}/{Main.Device.Id}";
    }

    public string Tag { get; }
    public IReadOnlyList<Placement> Places { get; }
    /// <summary>The symbol of the device itself, rather than one of its contacts.</summary>
    public Placement Main { get; }
    public DeviceDefinition Definition => Main.Device.Definition;
    /// <summary>Stays the same when the tag changes, so that saved data can refer to it.</summary>
    public string Key { get; }
}

public sealed record NetTerminal(Component Component, Placement Place, TerminalDefinition Terminal)
{
    public string Name => $"{Component.Tag}:{Terminal.Id}";
}

/// <summary>Everything that is one electrical potential, across sheets and through feed-through terminals.</summary>
public sealed class Net
{
    internal List<PlacedWire> WireList { get; } = [];
    internal List<NetTerminal> TerminalList { get; } = [];
    public IReadOnlyList<PlacedWire> Wires => WireList;
    public IReadOnlyList<NetTerminal> Terminals => TerminalList;
    public bool IsEarth => WireList.Any(w => w.Wire.Circuit == CircuitType.ProtectiveEarth);

    /// <summary>Terminals of devices, without the terminal blocks in between.</summary>
    public IEnumerable<NetTerminal> Ends => TerminalList.Where(t => t.Component.Definition.Kind != DeviceKind.TerminalBlock);
}

/// <summary>What follows from all sheets together. It describes one moment; the project makes a new one after an edit.</summary>
public sealed class ProjectIndex
{
    private readonly Dictionary<string, string> _parents = [];
    private readonly Dictionary<string, Net> _nets = [];
    private readonly Dictionary<(string Sheet, string Device), Component> _componentOf = [];

    internal ProjectIndex(WiringProject project)
    {
        Project = project;
        var places = (
            from sheet in project.Sheets
            let number = project.NumberOf(sheet)
            from device in sheet.Document.Devices
            orderby number, Math.Floor(device.Position.Y / 60), device.Position.X
            select new Placement(sheet, number, device, Conventions.PositionText(project.Convention, number, sheet.Document.Sheet, device.Bounds))).ToList();

        Links = places.Where(p => p.Device.Definition.Kind == DeviceKind.OffPageReference).ToLookup(p => p.Device.Tag, StringComparer.OrdinalIgnoreCase);
        // Without a tag a symbol stands for itself.
        Components = [.. places.Where(p => p.Device.Definition.Kind != DeviceKind.OffPageReference)
            .GroupBy(p => p.Device.Tag == "" ? $"\n{p.Sheet.Id}/{p.Device.Id}" : p.Device.Tag)
            .Select(g => new Component(g.First().Device.Tag, [.. g]))];
        foreach (var component in Components)
            foreach (var place in component.Places) _componentOf[(place.Sheet.Id, place.Device.Id)] = component;

        foreach (var component in Components)
            foreach (var joined in component.Places.SelectMany(p => p.Device.Definition.JoinedTerminals))
                foreach (var other in joined.Skip(1)) Join(Node(component, joined[0]), Node(component, other));

        var wires = (from sheet in project.Sheets
                     let number = project.NumberOf(sheet)
                     from wire in sheet.Document.Wires
                     where sheet.Document.State.FindTerminal(wire.From)?.Signal != SignalType.ExpansionBus
                     select new PlacedWire(sheet, number, wire)).ToList();
        foreach (var wire in wires) Join(Node(wire.Sheet, wire.Wire.From), Node(wire.Sheet, wire.Wire.To));

        // In reading order of their first wire, which is also the order for numbering.
        foreach (var wire in wires.OrderBy(w => w.SheetNumber).ThenBy(w => TopOf(w)).ThenBy(w => LeftOf(w)))
            NetAt(Node(wire.Sheet, wire.Wire.From)).WireList.Add(wire);
        foreach (var component in Components)
            foreach (var place in component.Places)
                foreach (var terminal in place.Device.Definition.Terminals.Where(t => t.Signal != SignalType.ExpansionBus))
                    NetAt(Node(component, terminal.Id)).TerminalList.Add(new NetTerminal(component, place, terminal));
        Nets = [.. _nets.Values];
        Details = [.. project.Details.Select(FindComponent).OfType<Component>().Where(ComponentDetail.CanHave).Distinct()];
    }

    public WiringProject Project { get; }
    public IReadOnlyList<Component> Components { get; }
    /// <summary>Off-page references by name. Large and small letters are the same.</summary>
    public ILookup<string, Placement> Links { get; }
    public IReadOnlyList<Net> Nets { get; }

    /// <summary>The components with a detail drawing, in its order: D1, D2 and so on.</summary>
    public IReadOnlyList<Component> Details { get; }

    public Component? ComponentOf(ProjectSheet sheet, string deviceId) => _componentOf.GetValueOrDefault((sheet.Id, deviceId));
    public Component? FindComponent(string key) => Components.FirstOrDefault(c => c.Places.Any(p => $"{p.Sheet.Id}/{p.Device.Id}" == key));

    public Net NetOf(Component component, string terminal) => NetAt(Node(component, terminal));
    public Net NetOf(PlacedWire wire) => NetAt(Node(wire.Sheet, wire.Wire.From));

    /// <summary>Whether a terminal has a wire of its own, on any sheet.</summary>
    public bool IsWired(Component component, string terminal) => NetOf(component, terminal).Wires.Any(w => component.Places
        .Any(p => p.Sheet == w.Sheet && w.Wire.Touches(new TerminalRef(p.Device.Id, terminal))));

    /// <summary>What the mounting plate says on a component. Null when it is no longer in the project.</summary>
    public LayoutLabel? LabelOf(string key) => FindComponent(key) is { } component ? new(component.Tag, component.Definition.Name) : null;

    /// <summary>What the user entered for a component, or an empty record.</summary>
    public PartInfo PartOf(Component component) => component.Places
        .Select(p => Project.Parts.GetValueOrDefault($"{p.Sheet.Id}/{p.Device.Id}")).FirstOrDefault(p => p is not null) ?? new PartInfo();

    public MountingPlace PlaceOf(Component component) => PartOf(component).Place ?? component.Definition.Place;
    public bool IsOnPlate(Component component) => PlaceOf(component) == MountingPlace.Plate;

    /// <summary>Where else a device or a reference is drawn, such as "/2.4  /3.1", or null when nowhere.</summary>
    public string? OtherPlaces(ProjectSheet sheet, DiagramDevice device)
    {
        var places = device.Definition.Kind == DeviceKind.OffPageReference ? Links[device.Tag] : ComponentOf(sheet, device.Id)?.Places ?? [];
        var others = places.Where(p => p.Sheet != sheet || p.Device.Id != device.Id).Select(p => p.Position).Distinct().ToList();
        return others.Count == 0 ? null : string.Join("  ", others.Take(4)) + (others.Count > 4 ? " …" : "");
    }

    /// <summary>What a drawing says at a device: its other places, and its detail drawing such as "D1".</summary>
    public string? NoteOf(ProjectSheet sheet, DiagramDevice device)
    {
        var detail = ComponentOf(sheet, device.Id) is { } component ? Details.ToList().IndexOf(component) : -1;
        return detail < 0 ? OtherPlaces(sheet, device) : $"D{detail + 1}  {OtherPlaces(sheet, device)}".Trim();
    }

    private static double TopOf(PlacedWire w) => Math.Floor(w.Sheet.Document.State.FindDevice(w.Wire.From.DeviceId)!.Position.Y / 60);
    private static double LeftOf(PlacedWire w)
    {
        var device = w.Sheet.Document.State.FindDevice(w.Wire.From.DeviceId)!;
        return device.PositionOf(device.Definition.FindTerminal(w.Wire.From.TerminalId)!).X;
    }

    private static string Node(Component component, string terminal) => $"{component.Key}\n{terminal}";

    private string Node(ProjectSheet sheet, TerminalRef end) => ComponentOf(sheet, end.DeviceId) is { } component
        ? Node(component, end.TerminalId)
        : "link\n" + sheet.Document.State.FindDevice(end.DeviceId)!.Tag.ToUpperInvariant();

    private string Root(string node)
    {
        while (_parents.TryGetValue(node, out var parent)) node = parent;
        return node;
    }

    private void Join(string a, string b)
    {
        if (Root(a) is var first && Root(b) is var second && first != second) _parents[second] = first;
    }

    private Net NetAt(string node)
    {
        var root = Root(node);
        if (!_nets.TryGetValue(root, out var net)) _nets[root] = net = new Net();
        return net;
    }
}
