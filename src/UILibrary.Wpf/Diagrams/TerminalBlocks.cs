using static UILibrary.Wpf.Diagrams.GenericSymbols;
using static UILibrary.Wpf.Diagrams.SignalType;
using static UILibrary.Wpf.Diagrams.TerminalSide;

namespace UILibrary.Wpf.Diagrams;

/// <summary>DIN rail terminal blocks with the internal circuit their makers show.</summary>
/// <remarks>
/// The makers print no terminal numbers: the number on a terminal block is the marker the panel builder puts on it. The ids are
/// ours, like those of the generic terminals: "1a" and "1b" are the two ends of level 1, "2a" and "2b" those of level 2, and
/// "PEa" and "PEb" those of an earthed level. What was read from the makers' documents is which points are joined; see
/// docs/wiring-devices.md.
/// </remarks>
public static class TerminalBlocks
{
    private const string Phoenix = "Phoenix Contact", Wago = "WAGO", AllenBradley = "Allen-Bradley";
    private const string PushIn = "Rockwell Automation 1492-TD017C-EN-P, April 2020, page ";

    private const string NumberNote = "The maker prints no terminal numbers. The numbers here are positions, not marks on the part: use your own marker numbers. ";
    private const string LevelNote = "1 is the lower level and 2 the upper. ";
    private const string EarthNote = "The metal foot connects the block to the mounting rail. ";
    private const string FuseNote = "The side for the supply is not in the source. ";
    private const string LightNote = "The light is in parallel with the fuse, so a small current still flows when the fuse has blown. ";

    public static IReadOnlyList<DeviceDefinition> All { get; } =
    [
        Create("phoenix-ut-4", "Phoenix Contact UT 4 terminal block", Phoenix, "UT 4 (3044102)", "Phoenix Contact data sheet 3044102, 20 July 2020, page 5", "", Through(20, "1")),
        Create("phoenix-uttb-4", "Phoenix Contact UTTB 4 terminal block, two levels", Phoenix, "UTTB 4 (3044814), UTTB 4 BU (3044791)",
            "Phoenix Contact data sheets 3044814, 12/10/2019, page 5; 3044791, 15 May 2026, page 7", LevelNote + "The levels are separate.", Through(20, "1"), Through(60, "2")),
        Create("phoenix-ut-4-hesiled-24", "Phoenix Contact UT 4-HESILED 24 fuse terminal block", Phoenix, "UT 4-HESILED 24 (5X20) BU (3046537)",
            "Phoenix Contact data sheet 3046537, 06/20/2018, page 3", "For 24 V and 5 x 20 mm fuses. " + LightNote + FuseNote, Fuse(20, "1", light: true)),
        Create("phoenix-ut-4-l-hesiled-24", "Phoenix Contact UT 4-L/HESILED 24 fuse terminal block, two levels", Phoenix, "UT 4-L/HESILED 24 (5X20) (3214366)",
            "Phoenix Contact data sheet 3214366, 06/20/2018, page 4", "For 24 V and 5 x 20 mm fuses. " + LevelNote + "The levels are separate; the fuse is in the upper one. " + LightNote + FuseNote,
            Through(20, "1"), Fuse(60, "2", light: true)),

        Create("wago-2002-1201", "WAGO 2002-1201 terminal block", Wago, "2002-1201", "WAGO data sheet 2002-1201, 02.05.2019, page 1", "", Through(20, "1")),
        Create("wago-2002-1207", "WAGO 2002-1207 earth terminal block", Wago, "2002-1207", "WAGO data sheet 2002-1207, 02.05.2019, page 1", EarthNote, Earthed(20)),
        Create("wago-2002-2201", "WAGO 2002-2201 terminal block, two levels", Wago, "2002-2201", "WAGO data sheet 2002-2201, 02.05.2019, page 1",
            LevelNote + "The levels are separate. The 2002-2209 looks alike, but its levels are joined.", Through(20, "1"), Through(60, "2")),
        Create("wago-2002-2209", "WAGO 2002-2209 terminal block, two joined levels", Wago, "2002-2209", "WAGO data sheet 2002-2209, 28.07.2023, pages 1 and 2",
            LevelNote + "All four connections are joined inside. Blue, for the neutral. The 2002-2201 looks alike, but its levels are separate.",
            Through(20, "1"), Through(60, "2"), Joined(20, 60)),
        Create("wago-2002-1611", "WAGO 2002-1611 fuse terminal block", Wago, "2002-1611", "WAGO data sheet 2002-1611, 02.05.2019, page 1", "For 5 x 20 mm fuses. No light. " + FuseNote, Fuse(20, "1", light: false)),
        Create("wago-2002-1911-1000-867", "WAGO 2002-1911/1000-867 fuse terminal block with light", Wago, "2002-1911/1000-867", "WAGO data sheet 2002-1911/1000-867, 02.05.2019, page 1",
            "For 120 V and 5 x 20 mm fuses. The light passes 2 mA when the fuse has blown. " + LightNote + FuseNote, Fuse(20, "1", light: true)),

        Create("allen-bradley-1492-p4", "Allen-Bradley 1492-P4 terminal block", AllenBradley, "1492-P4", PushIn + "8", "", Through(20, "1")),
        Create("allen-bradley-1492-pg4", "Allen-Bradley 1492-PG4 earth terminal block", AllenBradley, "1492-PG4", PushIn + "25", EarthNote, Earthed(20)),
        Create("allen-bradley-1492-pd4", "Allen-Bradley 1492-PD4 terminal block, two levels", AllenBradley, "1492-PD4", PushIn + "36",
            LevelNote + "The levels are separate. On the 1492-PD4C they are joined.", Through(20, "1"), Through(60, "2")),
        Create("allen-bradley-1492-pd4c", "Allen-Bradley 1492-PD4C terminal block, two joined levels", AllenBradley, "1492-PD4C", PushIn + "37",
            LevelNote + "All four connections are joined inside. On the 1492-PD4 the levels are separate.", Through(20, "1"), Through(60, "2"), Joined(20, 60)),
        Create("allen-bradley-1492-pdg4", "Allen-Bradley 1492-PDG4 terminal block, earth and through", AllenBradley, "1492-PDG4", PushIn + "40",
            "The lower level is the earth and the upper level is separate. On the 1492-PDG4C both are the earth. " + EarthNote, Earthed(20), Through(60, "2")),
        Create("allen-bradley-1492-pdg4c", "Allen-Bradley 1492-PDG4C earth terminal block, two joined levels", AllenBradley, "1492-PDG4C", PushIn + "41",
            "All four connections are the earth. On the 1492-PDG4 the upper level is separate. " + EarthNote, Earthed(20), Through(60, "PE2", Earth), Joined(20, 60)),
        Create("allen-bradley-1492-pkd4", "Allen-Bradley 1492-PKD4 disconnect terminal block", AllenBradley, "1492-PKD4", PushIn + "50",
            "The disconnect is drawn closed. The source does not say whether it may be opened under load.", Knife(20, "1")),
        Create("allen-bradley-1492-pfb4", "Allen-Bradley 1492-PFB4 fuse terminal block", AllenBradley, "1492-PFB4", PushIn + "91", "For 5 x 20 mm fuses. No light. " + FuseNote, Fuse(20, "1", light: false)),
        Create("allen-bradley-1492-pfb4-light", "Allen-Bradley 1492-PFB4 fuse terminal block with light", AllenBradley, "1492-PFB424, 1492-PFB448, 1492-PFB4120, 1492-PFB4250", PushIn + "91",
            "For 5 x 20 mm fuses. The light is for 10 to 36 V (424), 30 to 70 V (448), 60 to 150 V (4120) or 100 to 250 V (4250), AC or DC. " + LightNote + FuseNote, Fuse(20, "1", light: true)),
    ];

    /// <summary>One level of a block. A drawing for North America is needed only for a fuse.</summary>
    private sealed record Level(string Iec, string American, double Right, params TerminalDefinition[] Terminals)
    {
        /// <summary>Whether the two ends are one conductor, unlike those of a fuse or a disconnect.</summary>
        public bool IsThrough { get; init; }
        /// <summary>A bar that joins the levels before it.</summary>
        public bool JoinsLevels { get; init; }
    }

    private static DeviceDefinition Create(string id, string name, string manufacturer, string partNumber, string source, string notes, params Level[] levels)
    {
        var iec = string.Concat(levels.Select(l => l.Iec));
        var american = string.Concat(levels.Select(l => l.American));
        var joined = levels.Where(l => l.IsThrough).Select(l => l.Terminals.Select(t => t.Id).ToArray()).ToArray();
        if (levels.Any(l => l.JoinsLevels)) joined = [[.. joined.SelectMany(g => g)]];
        return Symbol(id, name, "Terminal blocks", "X", levels.Max(l => l.Right), Height, iec, [.. levels.SelectMany(l => l.Terminals)]) with
        {
            Manufacturer = manufacturer, PartNumber = partNumber, Source = source, Notes = (NumberNote + notes).TrimEnd(),
            JoinedTerminals = joined, AlternativeSymbols = american == iec ? null : American(american),
        };
    }

    private const double Height = 80;

    private static Level Same(string drawing, double right, params TerminalDefinition[] terminals) => new(drawing, drawing, right, terminals);

    private static TerminalDefinition[] Ends(double x, string level, SignalType signal) =>
    [
        At(level + "a", level is "PE" or "PE2" ? "PE" : level, Top, x, signal), At(level + "b", "", Bottom, x, signal),
    ];

    // The makers draw a circle for each clamp and a line for what is joined inside.
    private static string Clamps(double x) => Text($"M{x},0 V12 M{x - 4},16 A4,4 0 1 1 {x + 4},16 A4,4 0 1 1 {x - 4},16 M{x - 4},64 A4,4 0 1 1 {x + 4},64 A4,4 0 1 1 {x - 4},64 M{x},68 V80 ");
    private static string Dot(double x, double y) => Text($"M{x - 1.5},{y} A1.5,1.5 0 1 1 {x + 1.5},{y} A1.5,1.5 0 1 1 {x - 1.5},{y} ");

    private static Level Through(double x, string level, SignalType signal = Passive) => Same(Clamps(x) + Text($"M{x},20 V60 "), x + 20, Ends(x, level, signal)) with { IsThrough = true };
    private static Level Earthed(double x) => Same(Clamps(x) + Text($"M{x},20 V60 M{x},46 H{x - 8} M{x - 8},40 V52 M{x - 11},42.5 V49.5 M{x - 14},45 V47 "), x + 20, Ends(x, "PE", Earth)) with { IsThrough = true };
    private static Level Joined(double from, double to) => Same(Text($"M{from},32 H{to} ") + Dot(from, 32) + Dot(to, 32), 0) with { JoinsLevels = true };
    private static Level Knife(double x, string level) =>
        Same(Clamps(x) + Text($"M{x},20 V31 M{x - 5},31 H{x + 5} M{x},34 V46 M{x - 5},49 H{x + 5} M{x},49 V60 "), x + 20, Ends(x, level, Passive));

    private static Level Fuse(double x, string level, bool light)
    {
        var lamp = light
            ? Text($"M{x},24 H{x + 20} V35 M{x + 20},45 V56 H{x} M{x + 15},40 A5,5 0 1 1 {x + 25},40 A5,5 0 1 1 {x + 15},40 M{x + 16.5},36.5 L{x + 23.5},43.5 M{x + 23.5},36.5 L{x + 16.5},43.5 ")
              + Dot(x, 24) + Dot(x, 56)
            : "";
        return new(Clamps(x) + lamp + Text($"M{x},20 V60 M{x - 5},29 H{x + 5} V51 H{x - 5} Z "),
            Clamps(x) + lamp + Text($"M{x},20 V28 A6,6 0 0 1 {x},40 A6,6 0 0 0 {x},52 V60 "), light ? x + 40 : x + 20, Ends(x, level, Passive));
    }
}
