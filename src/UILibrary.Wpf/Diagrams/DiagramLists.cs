namespace UILibrary.Wpf.Diagrams;

// Rows for tables. They have no setters on purpose: WPF can write to a record's init-only properties, so a table bound to
// the document's own records could change them behind the back of undo. Edit through WiringDocument, using the Id.

/// <summary>One row of <see cref="WiringDocument.DeviceList"/>.</summary>
public sealed class DeviceListEntry
{
    internal DeviceListEntry(DiagramDevice device) =>
        (Id, Tag, Name, Category, Manufacturer, PartNumber) = (device.Id, device.Tag, device.Definition.Name,
            device.Definition.Category, device.Definition.Manufacturer, device.Definition.PartNumber);

    public string Id { get; }
    public string Tag { get; }
    public string Name { get; }
    public string Category { get; }
    public string? Manufacturer { get; }
    public string? PartNumber { get; }
}

/// <summary>One row of <see cref="WiringDocument.WireList"/>.</summary>
public sealed class WireListEntry
{
    internal WireListEntry(DiagramState state, DiagramWire wire)
    {
        (Id, Number, Length) = (wire.Id, wire.Number, wire.Length);
        (Circuit, Voltage, Size) = (wire.Circuit, wire.Voltage, wire.Size);
        (Color, IsColorOverridden) = (state.ColorOf(wire), wire.ColorOverride is not null);
        (From, To) = (state.NameOf(wire.From), state.NameOf(wire.To));
        IsExpansionLink = state.FindTerminal(wire.From)?.Signal == SignalType.ExpansionBus;
    }

    public string Id { get; }
    public string Number { get; }
    /// <summary>Device tag and terminal, such as "-K1:13".</summary>
    public string From { get; }
    public string To { get; }
    public CircuitType Circuit { get; }
    public double? Voltage { get; }
    public WireSize? Size { get; }
    /// <summary>The resulting color code, from the profile or the wire's own override.</summary>
    public string Color { get; }
    public bool IsColorOverridden { get; }
    public double? Length { get; }
    /// <summary>True for the plug between expansion modules, which is not a wire to cut.</summary>
    public bool IsExpansionLink { get; }
}

/// <summary>One row of <see cref="WiringDocument.TerminalList"/>.</summary>
public sealed class TerminalListEntry
{
    internal TerminalListEntry(DiagramDevice device, TerminalDefinition terminal, IEnumerable<DiagramWire> wires)
    {
        (DeviceId, Device, Terminal, Label) = (device.Id, device.Tag, terminal.Id, terminal.Label);
        (Group, Signal, Description) = (terminal.Group, terminal.Signal, terminal.Description);
        JoinedTo = string.Join(", ", device.Definition.JoinedTo(terminal.Id));
        var attached = wires.ToList();
        WireCount = attached.Count;
        WireNumbers = string.Join(", ", attached.Select(w => w.Number).Where(n => n != "").Distinct());
    }

    public string DeviceId { get; }
    public string Device { get; }
    public string Terminal { get; }
    public string Label { get; }
    public string Group { get; }
    public SignalType Signal { get; }
    public string? Description { get; }
    /// <summary>Terminals of the same device that are joined to this one inside it, such as "1b".</summary>
    public string JoinedTo { get; }
    public int WireCount { get; }
    public string WireNumbers { get; }
}
