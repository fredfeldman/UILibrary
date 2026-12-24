using System.Windows;
using UILibrary.Wpf.Diagrams;

namespace UILibrary.Wpf.Projects;

/// <summary>Something on a piping component that needs wiring, such as the coil of a solenoid valve.</summary>
/// <param name="Suffix">What its tag has after that of the component. Empty but for the second part of a valve station with two.</param>
/// <param name="Offers">Ids of the wiring devices that are this part, the usual one first.</param>
/// <param name="Also">Ids of wiring devices that can stand for it as well, such as the general solenoid valve.</param>
/// <param name="IsRequired">False when it also comes without a coil, such as a main valve with mechanical pilots only.</param>
public sealed record PoweredPart(string Suffix, IReadOnlyList<string> Offers, IReadOnlyList<string> Also, bool IsRequired = true)
{
    // The component it is a part of, for the devices that name it themselves.
    internal string Component { get; init; } = "";

    public bool Fits(DeviceDefinition device) => Offers.Contains(device.Id) || Also.Contains(device.Id) || device.PipingComponents.Contains(Component);
}

/// <summary>
/// Joins a piping drawing with the wiring of a project: a component and a device with the same tag are one part. The minus sign in front
/// of an IEC tag does not count, so SV-1 and -SV-1 are the same.
/// </summary>
public static class PipingLink
{
    private const string Area = "Piping";
    private static readonly string[] Actuators = ["valve-actuator-modulating", "valve-actuator-3point"];
    private static readonly string[] Motors = ["motor-3ph", "motor-6-leads"];
    private static readonly string[] AnySolenoid = ["solenoid-valve"], AnyStepper = ["expansion-valve-stepper"];

    /// <summary>What of a piping component needs wiring. Empty for a hand valve, and for everything that is not a valve.</summary>
    /// <remarks>A component of a make states it in <see cref="DeviceDefinition.PoweredParts"/>.</remarks>
    public static IReadOnlyList<PoweredPart> PartsOf(DeviceDefinition piping)
    {
        if (piping.PoweredParts is { } parts) return [.. parts.Select(p => p with { Component = piping.Id })];
        PoweredPart? part = piping.Id switch
        {
            "pipe-valve-solenoid" => new("", AnySolenoid, []),
            "pipe-valve-reversing" => new("", AnySolenoid, [], IsRequired: false),
            "pipe-valve-motor" => new("", Actuators, AnyStepper),
            "pipe-valve-3way" => new("", Actuators, [], IsRequired: false),
            "pipe-valve-expansion-electronic" => new("", AnyStepper, []),
            _ => null,
        };
        return part is null ? [] : [part with { Component = piping.Id }];
    }

    /// <summary>Whether a wiring device could be the same part as a piping component, going by what they are: a compressor, a pump and its motor, a transmitter or a switch for the same quantity.</summary>
    public static bool CanBe(DeviceDefinition piping, DeviceDefinition device) => PartsOf(piping) is { Count: > 0 } parts ? parts[0].Suffix == "" && parts[0].Fits(device) : device.PipingComponents.Contains(piping.Id) || piping.Id switch
    {
        "pipe-compressor" or "pipe-compressor-reciprocating" or "pipe-compressor-screw" or "pipe-compressor-scroll" => device.Kind == DeviceKind.Compressor || Motors.Contains(device.Id),
        "pipe-pump" => device.Id == "motor-1ph" || Motors.Contains(device.Id),
        "pipe-instrument-pt" => device.Kind == DeviceKind.PressureTransmitter || device.Id is "pressure-transmitter" or "pressure-transducer",
        "pipe-instrument-pdt" => device.Id == "pressure-difference-transmitter",
        "pipe-instrument-psh" => device.Id is "pressure-switch-nc" or "pressure-switch-nc-reset" or "pressure-switch-co",
        "pipe-instrument-psl" => device.Id is "pressure-switch-no" or "pressure-switch-co",
        "pipe-instrument-tt" => device.Id is "temperature-transmitter" or "temperature-ntc" or "temperature-ptc" or "temperature-rtd-2w" or "temperature-rtd-3w" or "temperature-rtd-4w" or "thermocouple",
        "pipe-instrument-lt" => device.Id is "level-transmitter" or "level-probe",
        "pipe-instrument-lsh" or "pipe-instrument-lsl" => device.Id is "level-switch-nc" or "level-switch-no",
        "pipe-instrument-fs" => device.Id is "flow-switch-no" or "flow-switch-nc",
        "pipe-flow-meter" => device.Id == "flow-transmitter",
        _ => false,
    };

    public static string TagOf(DiagramDevice component, PoweredPart part) => component.Tag + part.Suffix;

    private static string Bare(string tag) => tag.Trim().TrimStart('-').ToUpperInvariant();
    public static bool IsSame(string tag, string other) => Bare(tag) != "" && Bare(tag) == Bare(other);

    /// <summary>The wiring device with a tag, or null.</summary>
    public static Component? Find(ProjectIndex index, string tag) => index.Components.FirstOrDefault(c => IsSame(c.Tag, tag));

    /// <summary>The piping component that a wiring device belongs to, or null.</summary>
    public static DiagramDevice? Find(WiringDocument piping, Component device) =>
        piping.Devices.FirstOrDefault(d => IsSame(d.Tag, device.Tag) || PartsOf(d.Definition).Any(p => IsSame(TagOf(d, p), device.Tag)));

    /// <summary>Whether a piping component is something to order. Pipe fittings and the marks at the end of a pipe are not: they follow from the pipework.</summary>
    public static bool IsPart(DiagramDevice component) => component.Definition.Category != PipingSymbols.Fittings;

    /// <summary>The wiring devices that are the same part as a piping component, its own tag first. A valve of another type under its tag is not.</summary>
    public static IReadOnlyList<Component> WiredAs(ProjectIndex index, DiagramDevice component)
    {
        var parts = PartsOf(component.Definition);
        return parts.Count == 0 ? Find(index, component.Tag) is { } same && (same.Definition.Kind == DeviceKind.Valve) == (component.Definition.Kind == DeviceKind.Valve) ? [same] : []
            : [.. parts.Select(p => (Part: p, Device: Find(index, TagOf(component, p)))).Where(p => p.Device is not null && p.Part.Fits(p.Device.Definition)).Select(p => p.Device!)];
    }

    /// <summary>
    /// The wiring devices that could be a piping component under another tag. Both are in the parts list then. Empty when the component is
    /// joined already, and when there is a device under its tag. A device that belongs to another component is left out.
    /// </summary>
    public static IReadOnlyList<Component> Candidates(ProjectIndex index, WiringDocument piping, DiagramDevice component)
    {
        if (Find(index, component.Tag) is not null) return [];
        var found = index.Components.Where(c => c.Tag != "" && CanBe(component.Definition, c.Definition) && Find(piping, c) is null).ToList();
        // A general motor stands for the compressor only when no wired compressor is left. It is more likely a fan.
        return found.Exists(c => c.Definition.Kind == DeviceKind.Compressor) ? [.. found.Where(c => c.Definition.Kind == DeviceKind.Compressor)] : found;
    }

    /// <summary>Puts the wiring device of a piping component on a sheet, with the same tag and without wires.</summary>
    public static DiagramDevice AddWiring(ProjectSheet sheet, DiagramDevice component, PoweredPart part, DeviceDefinition device)
    {
        if (!part.Fits(device)) throw new ArgumentException($"The {device.Name} is not the wiring of {component.Tag}.", nameof(device));
        return sheet.Document.AddDevice(device, FreeSpot(sheet, device.Size), TagOf(component, part));
    }

    // The first free place in reading order. A full sheet takes it at the top left, where the user sees it and can move it.
    private static Point FreeSpot(ProjectSheet sheet, Size size)
    {
        var frame = sheet.Document.Sheet?.Frame ?? new Rect(0, 0, 1600, 1100);
        var start = new Point(frame.X + 60, frame.Y + 60);
        var taken = sheet.Document.Devices.Select(d => Rect.Inflate(d.Bounds, 40, 30)).Concat(
            sheet.Document.Wires.SelectMany(w => sheet.Document.RouteOf(w.Id) is var route ? route.Zip(route.Skip(1), (a, b) => Rect.Inflate(new Rect(a, b), 10, 10)) : [])).ToList();
        for (var y = start.Y; y + size.Height < frame.Bottom - 20; y += 20)
            for (var x = start.X; x + size.Width < frame.Right - 20; x += 20)
                if (new Rect(new Point(x, y), size) is var spot && !taken.Exists(t => t.IntersectsWith(spot))) return spot.TopLeft;
        return start;
    }

    /// <summary>
    /// Valves that are only in the piping or only in the wiring, those that are not the same valve in both, and components that may be in the
    /// parts list twice because their tags differ. Nothing while there is no piping.
    /// </summary>
    /// <param name="sheetId">What the findings about the piping name as their sheet.</param>
    public static IEnumerable<ProjectIssue> Check(ProjectIndex index, WiringDocument piping, string sheetId)
    {
        if (piping.Devices.Count == 0) yield break;
        ProjectIssue On(DiagramDevice d, IssueSeverity severity, string message) => new(severity, Area, message, sheetId, [d.Id]);
        static string Name(DiagramDevice d) => $"{(d.Tag == "" ? d.Definition.Kind == DeviceKind.Valve ? "A valve" : "A component" : d.Tag)} ({d.Definition.Name})";

        foreach (var same in piping.Devices.Where(d => PartsOf(d.Definition).Count > 0 && d.Tag != "").GroupBy(d => Bare(d.Tag)).Where(g => g.Count() > 1))
            yield return On(same.Last(), IssueSeverity.Error, $"The tag {same.First().Tag} is on {same.Count()} valves of the piping diagram.");
        foreach (var component in piping.Devices)
        {
            var parts = PartsOf(component.Definition);
            var twice = Candidates(index, piping, component);
            var other = twice.Count == 1 ? ProjectChecks.Label(twice[0]) : $"one of {ProjectChecks.Names(twice)}";
            const string advice = "it is in the parts list twice: give both the same tag.";
            if (twice.Count > 0 && !(parts.Count > 0 && parts[0].IsRequired))
                yield return On(component, IssueSeverity.Warning, $"{Name(component)} may be {other} in the wiring. If so, {advice}");
            if (parts.Count == 0 && component.Definition.Kind == DeviceKind.Valve && Find(index, component.Tag) is { Definition.Kind: DeviceKind.Valve } powered)
                yield return On(component, IssueSeverity.Warning, $"{Name(component)} has no coil or motor, but in the wiring {powered.Tag} is a {powered.Definition.Name}.");
            foreach (var part in parts)
            {
                if (Find(index, TagOf(component, part)) is not { } device)
                {
                    if (part.IsRequired)
                        yield return On(component, IssueSeverity.Warning, part.Suffix == "" ? $"{Name(component)} is on the piping diagram but not in the wiring.{(twice.Count > 0 ? $" If it is {other} there, {advice}" : "")}"
                            : $"The second powered module of {Name(component)} is not in the wiring. It belongs there as {TagOf(component, part)}.");
                }
                else if (!part.Fits(device.Definition))
                    yield return On(component, IssueSeverity.Warning, $"{Name(component)} is not the same valve in the wiring: there {device.Tag} is a {device.Definition.Name}.");
            }
        }
        foreach (var device in index.Components.Where(c => c.Definition.Kind == DeviceKind.Valve && Find(piping, c) is null))
            yield return ProjectChecks.At(device, IssueSeverity.Info, Area, $"{ProjectChecks.Label(device)} is in the wiring but not on the piping diagram.");
    }
}
