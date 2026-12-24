namespace UILibrary.Wpf.Diagrams;

/// <summary>The symbols that continue a wire on another sheet: an arrow-shaped flag with one terminal. References with the same tag are one potential in a <see cref="Projects.WiringProject"/>.</summary>
public static class OffPageReferences
{
    /// <summary>The id of the only terminal.</summary>
    public const string Terminal = "1";

    public static DeviceDefinition Down { get; } = Link("link-down", "Off-page reference, terminal on top", TerminalSide.Top, "M20,0 V14 M8,14 H32 V28 L20,38 L8,28 Z");
    public static DeviceDefinition Up { get; } = Link("link-up", "Off-page reference, terminal below", TerminalSide.Bottom, "M20,40 V26 M8,26 H32 V12 L20,2 L8,12 Z");
    public static IReadOnlyList<DeviceDefinition> All { get; } = [Down, Up];

    private static DeviceDefinition Link(string id, string name, TerminalSide side, string symbol) =>
        new(id, name, "Off-page references", [new(Terminal, "", "", side, SignalType.Passive) { Offset = 20 }])
        {
            Kind = DeviceKind.OffPageReference, TagPrefix = "REF", Width = 40, Height = 40, Symbol = symbol,
            Notes = "Give it the same name on another sheet to continue the wire there.",
        };
}
