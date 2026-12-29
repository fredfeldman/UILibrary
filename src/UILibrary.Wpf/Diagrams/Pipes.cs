namespace UILibrary.Wpf.Diagrams;

/// <summary>What flows in a pipe of a piping drawing.</summary>
public enum PipeService { Unspecified, Suction, Discharge, Liquid, LowPressureLiquid, HotGas, Oil, SecondarySupply, SecondaryReturn, Relief, Drain }

/// <param name="Color">Color code from <see cref="WireColors.All"/>.</param>
public sealed record PipeServiceChoice(PipeService Service, string Name, string Color)
{
    public override string ToString() => Name;
}

/// <summary>Pipe services with display names and colors. The colors only tell lines apart: they are not from a standard.</summary>
public static class PipeServices
{
    public static IReadOnlyList<PipeServiceChoice> All { get; } =
    [
        new(PipeService.Unspecified, UiTexts.Get("Not specified"), "BK"), new(PipeService.Suction, UiTexts.Get("Suction"), "BU"), new(PipeService.Discharge, UiTexts.Get("Discharge"), "RD"),
        new(PipeService.Liquid, UiTexts.Get("Liquid"), "OG"), new(PipeService.LowPressureLiquid, UiTexts.Get("Low pressure liquid"), "GN"), new(PipeService.HotGas, UiTexts.Get("Hot gas"), "PK"),
        new(PipeService.Oil, UiTexts.Get("Oil"), "BN"), new(PipeService.SecondarySupply, UiTexts.Get("Water or brine supply"), "TQ"), new(PipeService.SecondaryReturn, UiTexts.Get("Water or brine return"), "VT"),
        new(PipeService.Relief, UiTexts.Get("Relief"), "GY"), new(PipeService.Drain, UiTexts.Get("Drain"), "YE"),
    ];

    public static PipeServiceChoice Of(PipeService service) => All.First(s => s.Service == service);
}

/// <summary>Which way the fluid goes at a pipe port.</summary>
public enum PortFlow { Either, In, Out }

/// <summary>What stays the same on both sides of a component in a pipe.</summary>
public enum PipeRun
{
    /// <summary>Nothing, as in a compressor.</summary>
    None,
    /// <summary>The fluid, as in a tee or a reducer.</summary>
    SameFluid,
    /// <summary>The fluid, the line number and the size, as in a shut-off valve.</summary>
    SameLine,
}

/// <summary>One row of <see cref="WiringDocument.PipeList"/>.</summary>
public sealed class PipeListEntry
{
    internal PipeListEntry(DiagramState state, DiagramWire pipe)
    {
        (Id, Number, Size, Length) = (pipe.Id, pipe.Number, pipe.PipeSize, pipe.Length);
        (From, To) = (state.NameOf(pipe.From), state.NameOf(pipe.To));
        (Service, Color) = (PipeServices.Of(pipe.Service ?? PipeService.Unspecified).Name, state.ColorOf(pipe));
    }

    public string Id { get; }
    public string Number { get; }
    /// <summary>Component tag and port, such as "C-1:OUT". The fluid flows from here.</summary>
    public string From { get; }
    public string To { get; }
    public string Service { get; }
    public string? Size { get; }
    public string Color { get; }
    public double? Length { get; }
}

/// <summary>Checks pipes: arrows against the flow of a component, services that do not match and ports left open.</summary>
public sealed class PipeRule : IDiagramRule
{
    public IEnumerable<DiagramIssue> Check(DiagramState state)
    {
        var pipes = state.Wires.Where(w => w.IsPipe).ToList();
        if (pipes.Count == 0) yield break;
        foreach (var pipe in pipes)
        {
            if (state.FindTerminal(pipe.From) is not { } from || state.FindTerminal(pipe.To) is not { } to) continue;
            string start = state.NameOf(pipe.From), end = state.NameOf(pipe.To);
            if (from.Flow == to.Flow && from.Flow != PortFlow.Either)
                yield return new(IssueSeverity.Warning, UiTexts.Fill($"{start} and {end} are both {(from.Flow == PortFlow.Out ? UiTexts.Get("outlets") : UiTexts.Get("inlets"))}."), [pipe.Id]);
            else if (from.Flow == PortFlow.In || to.Flow == PortFlow.Out)
                yield return new(IssueSeverity.Warning, UiTexts.Fill($"The arrow from {start} to {end} goes against the flow. Reverse the pipe."), [pipe.Id]);
            if (pipe.Service is { } service and not PipeService.Unspecified)
                foreach (var (port, name) in new[] { (from, start), (to, end) })
                    if (port.Service is { } expected && expected != service)
                        yield return new(IssueSeverity.Warning, UiTexts.Fill($"{name} is for {PipeServices.Of(expected).Name.ToLowerInvariant()}, but its pipe is marked {PipeServices.Of(service).Name.ToLowerInvariant()}."), [pipe.Id]);
        }

        var used = pipes.SelectMany(p => new[] { p.From, p.To }).ToHashSet();
        var devices = used.Select(u => u.DeviceId).ToHashSet();
        var open = state.Devices.Where(d => devices.Contains(d.Id))
            .SelectMany(d => d.Definition.Terminals.Where(t => t is { Signal: SignalType.Pipe, IsOptional: false }).Select(t => new TerminalRef(d.Id, t.Id)))
            .Where(t => !used.Contains(t)).ToList();
        if (open.Count > 0)
            yield return new(IssueSeverity.Info, UiTexts.Get("Ports without a pipe: ") + string.Join(", ", open.Take(5).Select(state.NameOf)) + (open.Count > 5 ? UiTexts.Fill($" and {open.Count - 5} more.") : "."),
                [.. open.Select(o => o.DeviceId).Distinct()]);
    }
}
