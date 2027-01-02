namespace UILibrary.Wpf.Diagrams;

/// <summary>Checks the modules chained to each controller through expansion connectors.</summary>
/// <remarks>
/// A controller powers one I/O module itself. Every further one takes a share of a power supply: a quarter when
/// <see cref="ExpansionInfo.ModulesPerSupply"/> is 4. The limits are in the <see cref="ExpansionInfo"/> of each device.
/// </remarks>
public sealed class ExpansionRule : IDiagramRule
{
    public IEnumerable<DiagramIssue> Check(DiagramState state)
    {
        var issues = new List<DiagramIssue>();
        var links = state.Wires.Where(w => state.FindTerminal(w.From)?.Signal == SignalType.ExpansionBus).ToList();
        foreach (var wire in links)
            if (new[] { wire.From, wire.To }.Min(e => state.FindDevice(e.DeviceId)!.Definition.Expansion?.MaxCableLength) is { } most && wire.Length > most) issues.Add(new(IssueSeverity.Error,
                UiTexts.Fill($"The expansion cable from {state.FindDevice(wire.From.DeviceId)!.Tag} to {state.FindDevice(wire.To.DeviceId)!.Tag} is longer than {most} m."),
                [wire.From.DeviceId, wire.To.DeviceId]));

        var visited = new HashSet<string>();
        foreach (var controller in state.Devices.Where(d => d.Definition.Expansion?.Role == ExpansionRole.Controller))
            if (visited.Add(controller.Id)) CheckChain(state, controller, Follow(state, links, controller, visited), issues);

        foreach (var device in state.Devices.Where(d => d.Definition.Expansion is not null && !visited.Contains(d.Id)))
            issues.Add(new(IssueSeverity.Warning, UiTexts.Fill($"{device.Tag} ({device.Definition.Name}) is not connected to a controller."), [device.Id]));
        return issues;
    }

    /// <summary>How many power supplies a controller needs for these I/O modules.</summary>
    public static int SuppliesNeeded(IEnumerable<DeviceDefinition> ioModules)
    {
        var shares = ioModules.Select(m => m.Expansion is { ModulesPerSupply: > 0 } e ? 1.0 / e.ModulesPerSupply : 0).ToList();
        // The controller feeds one module; let that be the heaviest.
        var load = shares.Count == 0 ? 0 : shares.Sum() - shares.Max();
        return (int)Math.Ceiling(load - 1e-9);
    }

    private static List<DiagramDevice> Follow(DiagramState state, List<DiagramWire> links, DiagramDevice start, HashSet<string> visited)
    {
        var chain = new List<DiagramDevice>();
        var queue = new Queue<string>([start.Id]);
        while (queue.TryDequeue(out var id))
            foreach (var wire in links.Where(w => w.Touches(id)))
            {
                var next = wire.From.DeviceId == id ? wire.To.DeviceId : wire.From.DeviceId;
                if (!visited.Add(next)) continue;
                chain.Add(state.FindDevice(next)!);
                queue.Enqueue(next);
            }
        return chain;
    }

    private static void CheckChain(DiagramState state, DiagramDevice controller, List<DiagramDevice> chain, List<DiagramIssue> issues)
    {
        string[] ids = [controller.Id, .. chain.Select(d => d.Id)];
        var name = $"{controller.Tag} ({controller.Definition.Name})";
        if (chain.Any(d => d.Definition.Expansion?.Role == ExpansionRole.Controller))
            issues.Add(new(IssueSeverity.Error, UiTexts.Fill($"{name} shares its expansion chain with another controller."), ids));

        var max = controller.Definition.Expansion!.MaxModules;
        var supplyName = controller.Definition.Expansion.SupplyName;
        if (chain.Count > max)
            issues.Add(new(IssueSeverity.Error,
                UiTexts.Fill($"{name} takes at most {(max == 1 ? UiTexts.Get("1 expansion module") : UiTexts.Fill($"{max} expansion modules"))}, power supplies included. {chain.Count} are connected."), ids));

        var modules = chain.Where(d => d.Definition.Expansion?.Role == ExpansionRole.IoModule).ToList();
        var supplies = chain.Count(d => d.Definition.Expansion?.Role == ExpansionRole.PowerSupply);
        var needed = SuppliesNeeded(modules.Select(d => d.Definition));
        if (supplies < needed)
        {
            issues.Add(new(IssueSeverity.Error,
                UiTexts.Fill($"{name} needs {needed} {(supplyName ?? (needed == 1 ? UiTexts.Get("power supply") : UiTexts.Get("power supplies")))} for its {modules.Count} I/O modules. {(supplies == 0 ? UiTexts.Get("None is") : supplies + (supplies == 1 ? UiTexts.Get(" is") : UiTexts.Get(" are")))} connected."), ids));
            return;
        }

        // Enough supplies, but each one feeds the modules after it, as in the data sheet's example.
        var stretch = new List<DeviceDefinition>();
        var source = controller;
        foreach (var device in chain.Append(null))
        {
            if (device is not null && device.Definition.Expansion?.Role != ExpansionRole.PowerSupply)
            {
                stretch.Add(device.Definition);
                continue;
            }
            var overloaded = source == controller
                ? stretch.Count > 1
                : stretch.Sum(d => 1.0 / Math.Max(1, d.Expansion!.ModulesPerSupply)) > 1 + 1e-9;
            if (overloaded)
                issues.Add(new(IssueSeverity.Warning,
                    UiTexts.Fill($"{source.Tag} has {stretch.Count} I/O modules after it before the next {supplyName ?? UiTexts.Get("power supply")}, more than it can power."), [source.Id]));
            stretch.Clear();
            if (device is not null) source = device;
        }
    }
}
