using UILibrary.Wpf.Diagrams;

namespace UILibrary.Wpf.Projects;

/// <summary>A wire at a terminal, with where it really ends: beyond off-page references.</summary>
/// <param name="Target">The symbol at the other end. Null when the wire ends at a reference that goes nowhere.</param>
public sealed record DetailWire(string Text, string To, string ToWhat, Placement? Target);

public sealed record DetailTerminal(TerminalDefinition Terminal, string Comment, IReadOnlyList<DetailWire> Wires);

/// <summary>
/// All terminals of one component, from every place where it is drawn, with what is wired to them. It follows from the
/// drawings, so it is always up to date and nothing on it counts twice in the lists.
/// </summary>
public sealed class ComponentDetail
{
    public ComponentDetail(ProjectIndex index, Component component)
    {
        Component = component;
        var wires = ProjectLists.Wires(index).SelectMany(w => new[] { (End: w.From, Other: w.To, Wire: w), (End: w.To, Other: w.From, Wire: w) }).ToLookup(w => w.End);
        var terminals = component.Places.OrderByDescending(p => p == component.Main).SelectMany(p => p.Device.Definition.Terminals).DistinctBy(t => t.Id)
            .Select(t => new DetailTerminal(t, index.Project.IoComments.GetValueOrDefault(WiringProject.IoKey(component.Key, t.Id), ""),
                [.. wires[$"{component.Tag}:{t.Id}"].Select(w => WireTo(index, w.Other, w.Wire))]))
            // The connector for modules only matters when there is one.
            .Where(t => t.Terminal.Signal != SignalType.ExpansionBus || t.Wires.Count > 0).ToList();
        Left = terminals.FindAll(t => t.Terminal.Side is TerminalSide.Top or TerminalSide.Left);
        Right = terminals.FindAll(t => t.Terminal.Side is TerminalSide.Bottom or TerminalSide.Right);
        if (terminals.Count > 8 && (Left.Count == 0 || Right.Count == 0)) (Left, Right) = ([.. terminals.Take((terminals.Count + 1) / 2)], [.. terminals.Skip((terminals.Count + 1) / 2)]);
    }

    public Component Component { get; }
    /// <summary>The terminals on top of the device, or on its left.</summary>
    public IReadOnlyList<DetailTerminal> Left { get; }
    public IReadOnlyList<DetailTerminal> Right { get; }
    public IEnumerable<DetailTerminal> Terminals => Left.Concat(Right);

    /// <summary>Whether a drawing of its own helps: many terminals, and several of them wired.</summary>
    public static bool IsUseful(ProjectIndex index, Component component)
    {
        if (!CanHave(component)) return false;
        var terminals = component.Places.SelectMany(p => p.Device.Definition.Terminals).Where(t => t.Signal != SignalType.ExpansionBus).Select(t => t.Id).Distinct().ToList();
        return terminals.Count >= 12 && terminals.Count(t => index.IsWired(component, t)) >= 4;
    }

    /// <summary>Without a tag there is no telling which wires belong to it.</summary>
    public static bool CanHave(Component component) => component.Tag != "";

    private static DetailWire WireTo(ProjectIndex index, string other, WireRow wire)
    {
        var text = string.Join("  ", new[] { wire.Number, wire.Color, wire.Size }.Where(t => t != ""));
        if (text == "") text = wire.Circuit;
        var colon = other.LastIndexOf(':');
        if (colon > 0 && index.Components.FirstOrDefault(c => c.Tag == other[..colon]) is { } component
            && component.Places.FirstOrDefault(p => p.Device.Definition.FindTerminal(other[(colon + 1)..]) is not null) is { } place)
        {
            var terminal = place.Device.Definition.FindTerminal(other[(colon + 1)..])!;
            var isBus = terminal.Signal == SignalType.ExpansionBus;
            var what = terminal.Label == "" || terminal.Label == terminal.Id || isBus ? component.Definition.Name : $"{component.Definition.Name}, {terminal.Label}";
            return new(text, isBus ? component.Tag : other, $"{what}   {place.Position}", place);
        }
        return new(text, other, "Off-page reference without another end", null);
    }
}
