using System.Windows;
using static UILibrary.Wpf.Diagrams.GenericSymbols;
using static UILibrary.Wpf.Diagrams.PipeService;
using static UILibrary.Wpf.Diagrams.PortFlow;
using static UILibrary.Wpf.Diagrams.TerminalSide;

namespace UILibrary.Wpf.Diagrams;

/// <summary>
/// Manufacturer-independent symbols for piping drawings of refrigeration systems: compressors, heat exchangers, vessels, pumps,
/// valves, line components, fittings and instruments. <see cref="DeviceLibrary.CreatePiping"/> has them.
/// </summary>
/// <remarks>The drawings follow common practice and were not checked against a standard. Sizes and ratings are for the designer to give.</remarks>
public static class PipingSymbols
{
    private const string Machines = "Compressors and pumps", Exchangers = "Heat exchangers", Vessels = "Vessels", Valves = "Pipe valves",
        Controls = "Control valves", Line = "Line components", Instruments = "Pipe instruments";
    internal const string Fittings = "Pipe fittings";

    // Two triangles, tip to tip, in the middle of a component 60 wide.
    private const string Bow = "M18,{0} L42,{1} V{0} L18,{1} Z ", Leads = "M0,{0} H18 M42,{0} H60 ";
    private const string Dome = "M20,24 A10,10 0 0 1 40,24 Z M30,24 V40 ";
    private const string Capsule = "M30,20 H130 A14,20 0 0 1 130,60 H30 A14,20 0 0 1 30,20 Z ";
    private const string Fan = "M60,16 C50,7 42,8 42,16 C42,24 50,25 60,16 C70,7 78,8 78,16 C78,24 70,25 60,16 ";

    public static IReadOnlyList<DeviceDefinition> All { get; } =
    [
        // ---- Compressors and pumps ----
        Compressor("pipe-compressor", "Compressor", ""),
        Compressor("pipe-compressor-reciprocating", "Compressor, reciprocating", "M32,33 H48 V41 H32 Z M40,41 V50 "),
        Compressor("pipe-compressor-screw", "Compressor, screw", "M28,40 L32,34 L37,46 L42,34 L47,46 L52,34 L55,40 "),
        Compressor("pipe-compressor-scroll", "Compressor, scroll", "M40,41 A3,3 0 0 1 46,41 A6,6 0 0 1 34,41 A8,8 0 0 1 50,41 "),
        Part("pipe-pump", "Pump", Machines, "P", 60, 60, "M12,30 A18,18 0 1 1 48,30 A18,18 0 1 1 12,30 M21,14.4 L48,30 L21,45.6 ", Port("IN", Left, 30, In), Port("OUT", Right, 30, Out))
            with { SymbolPipe = "M0,30 H12 M48,30 H60", PipeRun = PipeRun.SameFluid, SymbolBody = "M12,30 A18,18 0 1 1 48,30 A18,18 0 1 1 12,30 Z" },

        // ---- Heat exchangers. The fluid changes in them, so a pipe on one side says nothing about the other. ----
        Coil("pipe-condenser-air", "Condenser, air cooled", "CD", "M0,40 H88 V53 H32 V66 H88 V80 H120 ",
            Port("IN", Left, 40, In, Discharge), Port("OUT", Right, 80, Out, Liquid)),
        Coil("pipe-gas-cooler", "Gas cooler, air cooled", "GC", "M0,40 H88 V53 H32 V66 H88 V80 H120 ",
            Port("IN", Left, 40, In, Discharge), Port("OUT", Right, 80, Out)),
        Part("pipe-condenser-evaporative", "Condenser, evaporative", Exchangers, "CD", 120, 140,
            "M20,30 H100 V130 H20 Z M60,30 V24 " + Fan + "M32,42 H88 M40,42 L36,50 M40,42 L44,50 M60,42 L56,50 M60,42 L64,50 M80,42 L76,50 M80,42 L84,50 "
            + "M0,60 H88 V73 H32 V86 H88 V100 H120 M20,114 C27,110 33,118 40,114 C47,110 53,118 60,114 C67,110 73,118 80,114 C87,110 93,118 100,114 ",
            Port("IN", Left, 60, In, Discharge), Port("OUT", Right, 100, Out, Liquid)) with { SymbolBody = "M20,30 H100 V130 H20 Z" },
        Shell("pipe-condenser-water", "Condenser, water cooled, shell and tube", "CD",
            Port("IN", Top, 40, In, Discharge), Port("OUT", Bottom, 100, Out, Liquid), Port("W-IN", Left, 40, In, SecondarySupply), Port("W-OUT", Right, 40, Out, SecondaryReturn)),
        Shell("pipe-chiller", "Evaporator for water or brine, shell and tube", "EV",
            Port("OUT", Top, 40, Out, Suction), Port("IN", Bottom, 100, In), Port("W-IN", Left, 40, In, SecondaryReturn), Port("W-OUT", Right, 40, Out, SecondarySupply)),
        Coil("pipe-air-cooler", "Evaporator, air cooler", "EV", "M0,80 H88 V66 H32 V53 H88 V40 H120 ",
            Port("IN", Left, 80, In), Port("OUT", Right, 40, Out, Suction)),
        Part("pipe-plate-exchanger", "Plate heat exchanger", Exchangers, "HX", 80, 80, "M0,20 H20 M0,60 H20 M60,20 H80 M60,60 H80 M20,10 H60 V70 H20 Z M28,10 V70 M36,10 V70 M44,10 V70 M52,10 V70 ",
            Port("A-IN", Left, 20, In), Port("A-OUT", Left, 60, Out), Port("B-IN", Right, 60, In), Port("B-OUT", Right, 20, Out)) with { SymbolBody = "M20,10 H60 V70 H20 Z" },
        Part("pipe-suction-exchanger", "Liquid to suction heat exchanger", Exchangers, "HX", 100, 60, "M0,20 H100 M0,40 H24 L32,32 L40,48 L48,32 L56,48 L64,32 L76,40 H100 M16,10 H84 V54 H16 Z ",
            Port("S-IN", Left, 20, In, Suction), Port("S-OUT", Right, 20, Out, Suction), Port("L-IN", Right, 40, In, Liquid), Port("L-OUT", Left, 40, Out, Liquid)) with { SymbolBody = "M16,10 H84 V54 H16 Z" },
        Shell("pipe-oil-cooler", "Oil cooler", "OC",
            Port("IN", Top, 40, In, Oil), Port("OUT", Bottom, 100, Out, Oil), Port("C-IN", Left, 40, In), Port("C-OUT", Right, 40, Out)),

        // ---- Vessels ----
        Part("pipe-receiver", "Liquid receiver, horizontal", Vessels, "LR", 160, 80, Capsule + Link(20, 140, 44) + "M40,0 V20 M80,0 V20 M120,0 V20 M120,80 V60 M40,80 V60 ",
            Port("IN", Top, 40, In, Liquid), Port("EQ", Top, 80, Either, optional: true, about: "Equalizing or vent line"), Port("PSV", Top, 120, Out, Relief, true, "To the safety valve"),
            Port("OUT", Bottom, 120, Out, Liquid), Port("DRAIN", Bottom, 40, Out, optional: true)) with { SymbolBody = Capsule },
        Vessel("pipe-receiver-vertical", "Liquid receiver, vertical", "LR", 140, Link(20, 60, 84),
            Port("IN", Top, 40, In, Liquid), Port("PSV", Right, 40, Out, Relief, true, "To the safety valve"), Port("OUT", Bottom, 40, Out, Liquid)),
        Vessel("pipe-accumulator", "Suction accumulator", "AC", 120, "M20,40 H30 V46 M60,40 H52 V88 A8,8 0 0 1 36,88 V56 ",
            Port("IN", Left, 40, In, Suction), Port("OUT", Right, 40, Out, Suction), Port("OIL", Bottom, 40, Out, Oil, true)),
        Vessel("pipe-separator", "Liquid separator for pump circulation", "LS", 180, Link(20, 60, 104) + "M20,40 H60 M20,46 H60 M20,40 L26,46 L32,40 L38,46 L44,40 L50,46 L56,40 ",
            Port("WET", Left, 60, In, Suction, about: "Wet return from the evaporators"), Port("DRY", Top, 40, Out, Suction, about: "Dry suction to the compressors"),
            Port("FEED", Right, 80, In, about: "Liquid make-up"), Port("PSV", Right, 60, Out, Relief, true, "To the safety valve"),
            Port("OUT", Bottom, 40, Out, LowPressureLiquid, about: "To the pumps"), Port("OIL", Left, 140, Out, Oil, true)),
        Vessel("pipe-flash-tank", "Flash tank or economizer", "FT", 140, Link(20, 60, 84),
            Port("IN", Left, 60, In), Port("GAS", Top, 40, Out, about: "Flash gas"), Port("PSV", Right, 40, Out, Relief, true, "To the safety valve"), Port("OUT", Bottom, 40, Out, about: "Liquid")),
        Vessel("pipe-oil-separator", "Oil separator", "OS", 120, "M20,56 H60 M20,62 H60 M20,56 L26,62 L32,56 L38,62 L44,56 L50,62 L56,56 M40,72 V84 M36,79 L40,84 L44,79 ",
            Port("IN", Left, 40, In, Discharge), Port("OUT", Right, 40, Out, Discharge), Port("OIL", Bottom, 40, Out, Oil)),
        Vessel("pipe-oil-pot", "Oil pot or oil receiver", "OP", 100, Link(20, 60, 64),
            Port("IN", Top, 40, In, Oil), Port("VENT", Right, 40, Either, optional: true), Port("OUT", Bottom, 40, Out, Oil)),
        Vessel("pipe-expansion-vessel", "Expansion vessel for water or brine", "XV", 100, "M20,50 C28,42 36,58 44,50 C50,44 56,54 60,50 ", Port("1", Bottom, 40, Either)),

        // ---- Hand and safety valves ----
        InLine("pipe-valve", "Shut-off valve", Valves, "V", 40, At(Bow, 12, 28), PipeRun.SameLine),
        InLine("pipe-valve-globe", "Shut-off valve, globe", Valves, "V", 40, At(Bow, 12, 28) + Dot(30, 20), PipeRun.SameLine),
        InLine("pipe-valve-ball", "Ball valve", Valves, "V", 40, "M18,12 L25.5,17 M18,12 V28 L25.5,23 M42,12 L34.5,17 M42,12 V28 L34.5,23 M24.5,20 A5.5,5.5 0 1 1 35.5,20 A5.5,5.5 0 1 1 24.5,20 ", PipeRun.SameLine),
        InLine("pipe-valve-butterfly", "Butterfly valve", Valves, "V", 40, "M18,10 V30 M42,10 V30 M20,28 L40,12 " + Dot(30, 20), PipeRun.SameLine),
        InLine("pipe-valve-regulating", "Hand regulating valve", Valves, "RV", 40, At(Bow, 12, 28) + "M18,34 L42,6 M35,7.5 L42,6 L41.5,13 ", PipeRun.SameFluid),
        InLine("pipe-valve-access", "Service valve with access port", Valves, "V", 40, At(Bow, 12, 28) + "M30,20 V8 M25,8 H35 M27,4 H33 ", PipeRun.SameLine),
        Part("pipe-valve-angle", "Shut-off valve, angle", Valves, "V", 60, 60, "M22,44 H38 L30,30 Z M44,22 V38 L30,30 Z ", Port("1", Bottom, 30, Either), Port("2", Right, 30, Either))
            with { SymbolPipe = "M30,60 V44 M44,30 H60", PipeRun = PipeRun.SameLine },
        Part("pipe-valve-3way", "Three-way valve", Valves, "V", 60, 60, "M16,22 V38 L30,30 Z M44,22 V38 L30,30 Z M22,44 H38 L30,30 Z ", Port("1", Left, 30, Either), Port("2", Right, 30, Either), Port("3", Bottom, 30, Either))
            with { SymbolPipe = "M0,30 H16 M44,30 H60 M30,60 V44", PipeRun = PipeRun.SameFluid },
        Check("pipe-valve-check", "Check valve", "CV", ""),
        Check("pipe-valve-stop-check", "Stop check valve", "SCV", "M30,16 V5 M23,5 H37 "),
        Part("pipe-valve-safety", "Safety relief valve", Valves, "PSV", 60, 60, "M22,44 H38 L30,30 Z M44,22 V38 L30,30 Z M30,60 V44 M44,30 H60 M30,30 V4 M24,24 L36,20 M24,18 L36,14 M24,12 L36,8 ",
            Port("IN", Bottom, 30, In), Port("OUT", Right, 30, Out, Relief)),
        InLine("pipe-rupture-disc", "Rupture disc", Valves, "PSE", 40, "M24,8 V32 M36,8 V32 M24,10 A14,14 0 0 1 24,30 ", PipeRun.SameFluid, directed: true, edge: 24),
        InLine("pipe-valve-drain", "Quick closing oil drain valve", Valves, "V", 60, At(Bow, 32, 48) + "M30,40 V24 M24,30 L36,26 M24,25 L36,21 M30,22 V14 M20,14 H42 ", PipeRun.SameFluid),

        // ---- Control valves ----
        InLine("pipe-valve-solenoid", "Solenoid valve", Controls, "SV", 60, At(Bow, 32, 48) + "M30,40 V22 M21,6 H39 V22 H21 Z ", PipeRun.SameLine, directed: true) with { SymbolText = "S", SymbolTextPosition = new Point(30, 14) },
        InLine("pipe-valve-motor", "Motor valve", Controls, "MV", 60, At(Bow, 32, 48) + "M30,40 V23 M21,14 A9,9 0 1 1 39,14 A9,9 0 1 1 21,14 ", PipeRun.SameFluid, directed: true) with { SymbolText = "M", SymbolTextPosition = new Point(30, 14) },
        InLine("pipe-valve-pneumatic", "Control valve, diaphragm actuator", Controls, "CV", 60, At(Bow, 32, 48) + Dome, PipeRun.SameFluid, directed: true),
        InLine("pipe-regulator-inlet", "Pressure regulator, holds the inlet pressure", Controls, "PCV", 60, At(Bow, 32, 48) + Dome + "M20,21 H9 V26 M9,29 V33 M9,36 V40 ", PipeRun.SameFluid, directed: true),
        InLine("pipe-regulator-outlet", "Pressure regulator, holds the outlet pressure", Controls, "PCV", 60, At(Bow, 32, 48) + Dome + "M40,21 H51 V26 M51,29 V33 M51,36 V40 ", PipeRun.SameFluid, directed: true),
        Part("pipe-valve-expansion", "Thermostatic expansion valve", Controls, "TXV", 80, 60, At(Leads, 40) + "M60,40 H80 " + At(Bow, 32, 48) + Dome + "M30,14 V6 H66 V12 M62,12 H70 V28 H62 Z ",
            Port("IN", Left, 40, In, Liquid), Port("OUT", Right, 40, Out), Port("EQ", Bottom, 30, Either, optional: true, about: "External equalizer")),
        Part("pipe-valve-expansion-electronic", "Electronic expansion valve", Controls, "EEV", 60, 60, At(Leads, 40) + At(Bow, 32, 48) + "M30,40 V22 M21,6 H39 V22 H21 Z M21,22 L39,6 ",
            Port("IN", Left, 40, In), Port("OUT", Right, 40, Out)),
        Part("pipe-valve-float", "Float valve", Controls, "FV", 60, 60, At(Leads, 40) + At(Bow, 32, 48) + "M30,40 V24 L42,17 M41,14 A6,6 0 1 1 53,14 A6,6 0 1 1 41,14 ",
            Port("IN", Left, 40, In), Port("OUT", Right, 40, Out)),
        Part("pipe-valve-reversing", "Four-way reversing valve", Controls, "RVV", 80, 80, "M10,28 H70 V52 H10 Z M40,0 V28 L60,52 V80 M20,80 V52 A10,12 0 0 1 40,52 V80 ",
            Port("D", Top, 40, In, Discharge), Port("E", Bottom, 20, Either, about: "To the indoor coil"), Port("S", Bottom, 40, Out, Suction), Port("C", Bottom, 60, Either, about: "To the outdoor coil")) with { SymbolBody = "M10,28 H70 V52 H10 Z" },
        InLine("pipe-valve-water", "Water regulating valve, pressure controlled", Controls, "WV", 60, At(Bow, 32, 48) + Dome + "M30,14 V4 ", PipeRun.SameFluid, directed: true),

        // ---- Line components ----
        InLine("pipe-filter-drier", "Filter drier", Line, "FD", 40, "M14,9 H46 V31 H14 Z M22,9 V31 M38,9 V31 M22,15 L28,9 M22,23 L36,9 M22,31 L38,15 M30,31 L38,23 ", PipeRun.SameLine, directed: true, edge: 14),
        InLine("pipe-filter", "Filter", Line, "F", 40, "M14,9 H46 V31 H14 Z M30,9 V13 M30,16 V20 M30,23 V27 M30,30 V31 ", PipeRun.SameLine, directed: true, edge: 14),
        InLine("pipe-strainer", "Strainer, Y type", Line, "ST", 40, "M14,14 V26 M46,14 V26 M26,20 L36,34 M32,37 L40,31 ", PipeRun.SameLine, directed: true) with { SymbolPipe = "M0,20 H60" },
        InLine("pipe-sight-glass", "Sight glass", Line, "SG", 40, "M20,20 A10,10 0 1 1 40,20 A10,10 0 1 1 20,20 M26,20 A4,4 0 1 1 34,20 A4,4 0 1 1 26,20 ", PipeRun.SameLine, edge: 20),
        InLine("pipe-muffler", "Muffler", Line, "MU", 40, "M12,10 H48 V30 H12 Z M24,10 V22 M36,30 V18 ", PipeRun.SameLine, edge: 12),
        InLine("pipe-hose", "Flexible connection or vibration absorber", Line, "FX", 40, "M12,12 V28 M48,12 V28 M12,20 C15,12 18,12 21,20 C24,28 27,28 30,20 C33,12 36,12 39,20 C42,28 45,28 48,20 ", PipeRun.SameLine, edge: 12),
        InLine("pipe-orifice", "Orifice plate", Line, "FO", 40, "M30,8 V17 M30,23 V32 ", PipeRun.SameFluid) with { SymbolPipe = "M0,20 H60" },
        InLine("pipe-flow-meter", "Flow meter", Line, "FE", 40, "M17,20 A13,13 0 1 1 43,20 A13,13 0 1 1 17,20 ", PipeRun.SameLine, directed: true, edge: 17) with { SymbolText = "FE", SymbolTextPosition = new Point(30, 20) },

        // ---- Fittings. They have no tag. ----
        Fitting("pipe-tee", "Tee", 40, 40, Dot(20, 20), "M0,20 H40 M20,20 V40", Port("1", Left, 20, Either), Port("2", Right, 20, Either), Port("3", Bottom, 20, Either)),
        Fitting("pipe-cross", "Cross", 40, 40, Dot(20, 20), "M0,20 H40 M20,0 V40", Port("1", Left, 20, Either), Port("2", Right, 20, Either), Port("3", Top, 20, Either), Port("4", Bottom, 20, Either)),
        Fitting("pipe-reducer", "Reducer", 40, 40, "M12,11 L28,16 V24 L12,29 Z ", "M0,20 H12 M28,20 H40", Port("1", Left, 20, Either, about: "Large end"), Port("2", Right, 20, Either, about: "Small end")),
        Fitting("pipe-flange", "Flange pair", 40, 40, "M18,10 V30 M22,10 V30 ", "M0,20 H18 M22,20 H40", Port("1", Left, 20, Either), Port("2", Right, 20, Either)) with { PipeRun = PipeRun.SameLine },
        Fitting("pipe-union", "Union", 40, 40, "M15,12 V28 M20,9 V31 M25,12 V28 ", "M0,20 H40", Port("1", Left, 20, Either), Port("2", Right, 20, Either)) with { PipeRun = PipeRun.SameLine },
        Fitting("pipe-cap", "Cap", 20, 20, "M10,3 V17 M10,3 A9,9 0 0 1 10,17 ", "M0,10 H10", Port("1", Left, 10, Either)),
        Fitting("pipe-trap", "Oil trap", 60, 40, "", "M0,10 H14 V24 A8,8 0 0 0 30,24 V10 H60", Port("1", Left, 10, Either), Port("2", Right, 10, Either)) with { PipeRun = PipeRun.SameLine },
        Part("pipe-to-sheet", "Continues on another sheet", Fittings, "TO", 60, 40, "M16,10 H40 L52,20 L40,30 H16 Z ", Port("1", Left, 20, In)) with { SymbolPipe = "M0,20 H16" },
        Part("pipe-from-sheet", "Comes from another sheet", Fittings, "FROM", 60, 40, "M8,10 H32 L44,20 L32,30 H8 Z ", Port("1", Right, 20, Out)) with { SymbolPipe = "M44,20 H60" },
        Part("pipe-vent", "Discharge to the open air", Fittings, "VT", 40, 40, "M20,18 V6 M14,12 L20,5 L26,12 M10,18 H30 ", Port("1", Bottom, 20, In)) with { SymbolPipe = "M20,40 V18" },
        Part("pipe-floor-drain", "Drain to the floor", Fittings, "FL", 40, 40, "M8,18 H32 M8,18 L20,32 L32,18 M20,32 V38 ", Port("1", Top, 20, In)) with { SymbolPipe = "M20,0 V18" },

        // ---- Instruments. A tee joins them to the pipe. ----
        Instrument("PI", "Pressure gauge"), Instrument("PT", "Pressure transmitter"), Instrument("PDT", "Differential pressure transmitter", second: true),
        Instrument("PSH", "Pressure switch, high"), Instrument("PSL", "Pressure switch, low"), Instrument("TI", "Thermometer"), Instrument("TT", "Temperature transmitter"),
        Instrument("LI", "Level gauge", second: true), Instrument("LT", "Level transmitter", second: true), Instrument("LSH", "Level switch, high"), Instrument("LSL", "Level switch, low"),
        Instrument("FS", "Flow switch"),
    ];

    private static string At(string format, params object[] y) => string.Format(System.Globalization.CultureInfo.InvariantCulture, format, y);

    // Lines are 1.5 wide, so small circles inside each other fill the dot.
    private static string Dot(double x, double y) => Text($"M{x - 2.5},{y} A2.5,2.5 0 1 1 {x + 2.5},{y} A2.5,2.5 0 1 1 {x - 2.5},{y} M{x - 1.2},{y} H{x + 1.2} ");

    private static TerminalDefinition Port(string id, TerminalSide side, double offset, PortFlow flow, PipeService? service = null, bool optional = false, string? about = null) =>
        new(id, id, "", side, SignalType.Pipe) { Offset = offset, Flow = flow, Service = service, IsOptional = optional, Description = about };

    private static DeviceDefinition Part(string id, string name, string category, string prefix, double width, double height, string symbol, params TerminalDefinition[] ports) =>
        Symbol(id, name, category, prefix, width, height, symbol, ports);

    private static DeviceDefinition InLine(string id, string name, string category, string prefix, double height, string symbol, PipeRun run, bool directed = false, double edge = 18)
    {
        var y = height == 40 ? 20 : 40;
        return Part(id, name, category, prefix, 60, height, symbol,
            directed ? [Port("IN", Left, y, In), Port("OUT", Right, y, Out)] : [Port("1", Left, y, Either), Port("2", Right, y, Either)])
            with { SymbolPipe = Text($"M0,{y} H{edge} M{60 - edge},{y} H60"), PipeRun = run };
    }

    private static DeviceDefinition Check(string id, string name, string prefix, string stem) =>
        InLine(id, name, Valves, prefix, 40, "M20,11 V29 L40,20 Z M40,11 V29 " + stem, PipeRun.SameLine, directed: true, edge: 20);

    private static DeviceDefinition Compressor(string id, string name, string mark)
    {
        const string circle = "M14,40 A26,26 0 1 1 66,40 A26,26 0 1 1 14,40 ";
        return Part(id, name, Machines, "C", 80, 80, circle + "M0,40 H14 M66,40 H80 M40,80 V66 M60,80 V56.6 M20,23.4 L64,30 M20,56.6 L64,50 " + mark,
            Port("IN", Left, 40, In, Suction), Port("OUT", Right, 40, Out, Discharge),
            Port("ECO", Bottom, 40, In, optional: true, about: "Economizer or side port"), Port("OIL", Bottom, 60, In, Oil, true, "Oil return or injection")) with { SymbolBody = circle };
    }

    private static DeviceDefinition Coil(string id, string name, string prefix, string pipe, params TerminalDefinition[] ports) =>
        Part(id, name, Exchangers, prefix, 120, 100, "M20,30 H100 V90 H20 Z M60,30 V16 " + Fan + pipe, ports) with { SymbolBody = "M20,30 H100 V90 H20 Z" };

    private static DeviceDefinition Shell(string id, string name, string prefix, params TerminalDefinition[] ports) =>
        Part(id, name, Exchangers, prefix, 140, 80, "M16,20 H124 V60 H16 Z M30,20 V60 M110,20 V60 M30,30 H110 M30,40 H110 M30,50 H110 M40,0 V20 M100,80 V60 M0,40 H16 M124,40 H140 ", ports)
            with { SymbolBody = "M16,20 H124 V60 H16 Z" };

    // 80 wide, with a lead at each port.
    private static DeviceDefinition Vessel(string id, string name, string prefix, double height, string inside, params TerminalDefinition[] ports)
    {
        var body = Text($"M20,30 A20,14 0 0 1 60,30 V{height - 30} A20,14 0 0 1 20,{height - 30} Z ");
        var leads = string.Concat(ports.Select(p => p.Side switch
        {
            Top => Text($"M{p.Offset},0 V16 "), Bottom => Text($"M{p.Offset},{height} V{height - 16} "),
            Left => Text($"M0,{p.Offset} H20 "), _ => Text($"M80,{p.Offset} H60 "),
        }));
        return Part(id, name, Vessels, prefix, 80, height, body + leads + inside, ports) with { SymbolBody = body };
    }

    private static DeviceDefinition Fitting(string id, string name, double width, double height, string symbol, string pipe, params TerminalDefinition[] ports) =>
        Part(id, name, Fittings, "", width, height, symbol, ports) with { SymbolPipe = pipe, PipeRun = PipeRun.SameFluid };

    private static DeviceDefinition Instrument(string letters, string name, bool second = false) =>
        Part("pipe-instrument-" + letters.ToLowerInvariant(), $"{name} ({letters})", Instruments, letters, 40, 60, "M4,20 A16,16 0 1 1 36,20 A16,16 0 1 1 4,20 ",
            second ? [Port("1", Bottom, 10, Either), Port("2", Bottom, 30, Either)] : [Port("1", Bottom, 20, Either)])
            with { SymbolPipe = second ? "M10,60 V32.5 M30,60 V32.5" : "M20,60 V36", SymbolText = letters, SymbolTextPosition = new Point(20, 20) };
}
