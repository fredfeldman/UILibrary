using System.Text.RegularExpressions;

namespace UILibrary.Wpf.Diagrams;

/// <summary>One row of <see cref="WiringDocument.PartsList"/>: a part, how many the drawing needs and where.</summary>
public sealed class PartsListEntry
{
    internal PartsListEntry(int item, IReadOnlyList<Part> parts)
    {
        var part = parts[0];
        (Item, Quantity, Description, Manufacturer, PartNumber) = (item, parts.Count, part.Name, part.Manufacturer, part.PartNumber);
        Tags = string.Join(", ", parts.Select(p => p.Tag).Where(t => t != "").Distinct().OrderBy(InNumberOrder, StringComparer.OrdinalIgnoreCase));
        DeviceIds = [.. parts.Select(p => p.DeviceId).OfType<string>()];
    }

    internal sealed record Part(string Tag, string Name, string? Manufacturer, string? PartNumber, string? DeviceId);

    /// <summary>Line number, from 1.</summary>
    public int Item { get; }
    public int Quantity { get; }
    /// <summary>The tags of the devices, such as "-K1, -K2".</summary>
    public string Tags { get; }
    public string Description { get; }
    public string? Manufacturer { get; }
    /// <summary>Null for a general symbol: a part still has to be chosen.</summary>
    public string? PartNumber { get; }
    /// <summary>For <see cref="UiWiringDiagram.Select"/>. Empty for the plugs between modules.</summary>
    public IReadOnlyList<string> DeviceIds { get; }

    internal static IReadOnlyList<PartsListEntry> Of(DiagramState state)
    {
        var parts = state.Devices.Where(d => d.Definition.Kind != DeviceKind.OffPageReference).GroupBy(d => d.Tag == "" ? "\n" + d.Id : d.Tag, StringComparer.OrdinalIgnoreCase).SelectMany(WithSameTag)
            .Select(d => new Part(d.Tag, d.Definition.Name, Known(d.Definition.Manufacturer), Known(d.Definition.PartNumber), d.Id))
            .Concat(ModulePlugs(state));
        return [.. parts.GroupBy(p => (p.Manufacturer, p.PartNumber, Name: p.PartNumber is null ? p.Name : ""))
            .OrderBy(g => g.Key.PartNumber is null).ThenBy(g => g.Key.Manufacturer is null).ThenBy(g => g.Key.Manufacturer, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(g => g.First().Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(g => g.Key.PartNumber, StringComparer.Ordinal)
            .Select((g, i) => new PartsListEntry(i + 1, [.. g]))];
    }

    // One device can be drawn as several symbols with one tag, such as a relay's coil and its contacts. General symbols then
    // count once, or not at all beside the real part. Parts with a number and terminals always count, one by one.
    private static IEnumerable<DiagramDevice> WithSameTag(IEnumerable<DiagramDevice> devices)
    {
        var all = devices.ToList();
        var counted = CountedOneByOne(all);
        return counted.Count > 0 ? counted : [all.Find(d => d.Definition.Terminals.Any(t => t.Signal == SignalType.Coil)) ?? all[0]];
    }

    internal static List<DiagramDevice> CountedOneByOne(IEnumerable<DiagramDevice> devices) =>
        [.. devices.Where(d => Known(d.Definition.PartNumber) is not null || d.Definition.TagPrefix == "X")];

    // Some makers sell the plug between two modules as a part of its own.
    internal static IEnumerable<Part> ModulePlugs(DiagramState state) =>
        from wire in state.Wires
        where state.FindTerminal(wire.From)?.Signal == SignalType.ExpansionBus
        let ends = new[] { wire.From, wire.To }.Select(e => state.FindDevice(e.DeviceId)?.Definition.Expansion).OfType<ExpansionInfo>().ToList()
        let part = ends.Select(e => wire.Length > 0 ? e.Cable ?? e.Plug : e.Plug).FirstOrDefault(p => p is not null)
        where part is not null
        select new Part("", part.Name, part.Manufacturer, part.PartNumber, null);

    private static string? Known(string? text) => string.IsNullOrWhiteSpace(text) ? null : text;

    // -K2 before -K10.
    private static string InNumberOrder(string tag) => Regex.Replace(tag, @"\d+", m => m.Value.PadLeft(12, '0'));
}
