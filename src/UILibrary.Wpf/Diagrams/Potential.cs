namespace UILibrary.Wpf.Diagrams;

/// <summary>Terminals that are one electrical potential on a diagram, and the wires between them.</summary>
/// <remarks>
/// It reaches through what is joined inside a device (<see cref="DeviceDefinition.JoinedTerminals"/>), but not through a
/// contact, a fuse or a load, and not to another device with the same tag or to another diagram.
/// </remarks>
public sealed class Potential
{
    private readonly List<TerminalRef> _terminals = [];
    private readonly List<DiagramWire> _wires = [];

    private Potential() { }

    public IReadOnlyList<TerminalRef> Terminals => _terminals;
    public IReadOnlyList<DiagramWire> Wires => _wires;

    /// <summary>Every terminal belongs to exactly one potential, also without a wire. Expansion connectors carry many and are left out, as are pipe ports.</summary>
    internal static IReadOnlyList<Potential> Find(DiagramState state)
    {
        var parents = new Dictionary<TerminalRef, TerminalRef>();
        foreach (var device in state.Devices)
            foreach (var terminal in device.Definition.Terminals.Where(t => t.Signal is not (SignalType.ExpansionBus or SignalType.Pipe)))
                parents[new(device.Id, terminal.Id)] = new(device.Id, terminal.Id);

        TerminalRef Root(TerminalRef terminal)
        {
            while (parents[terminal] is var parent && parent != terminal) terminal = parents[terminal] = parents[parent];
            return terminal;
        }
        void Join(TerminalRef a, TerminalRef b)
        {
            if (parents.ContainsKey(a) && parents.ContainsKey(b)) parents[Root(b)] = Root(a);
        }

        foreach (var device in state.Devices)
            foreach (var group in device.Definition.JoinedTerminals)
                foreach (var other in group.Skip(1)) Join(new(device.Id, group[0]), new(device.Id, other));
        foreach (var wire in state.Wires) Join(wire.From, wire.To);

        var found = new Dictionary<TerminalRef, Potential>();
        var list = new List<Potential>();
        foreach (var terminal in parents.Keys.ToList())
        {
            if (!found.TryGetValue(Root(terminal), out var potential))
            {
                found[Root(terminal)] = potential = new Potential();
                list.Add(potential);
            }
            potential._terminals.Add(terminal);
        }
        foreach (var wire in state.Wires.Where(w => parents.ContainsKey(w.From))) found[Root(wire.From)]._wires.Add(wire);
        return list;
    }
}
