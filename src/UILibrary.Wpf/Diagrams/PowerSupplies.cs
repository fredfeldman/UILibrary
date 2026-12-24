using System.Windows;
using static UILibrary.Wpf.Diagrams.GenericSymbols;
using static UILibrary.Wpf.Diagrams.SignalType;
using static UILibrary.Wpf.Diagrams.TerminalSide;

namespace UILibrary.Wpf.Diagrams;

/// <summary>Single-phase and three-phase 24 V DC power supplies with the terminal marks of their makers.</summary>
/// <remarks>
/// The marks were read from the makers' documents; see docs/wiring-devices.md. A terminal id is the maker's mark, because
/// wire lists print it. Where a mark is on more than one terminal, the second has the id "+2" and so on, with the real mark
/// as its label. The mains is drawn at the top and the output at the bottom, wherever they are on the device.
/// </remarks>
public static class PowerSupplies
{
    private const string Repeated = " Terminals with the same mark are the same potential; +2 or −2 in a wire list is the second of them.";
    private const string ContactNote = " The DC OK contact is drawn without power and closes when the output is good.";

    public static IReadOnlyList<DeviceDefinition> All { get; } =
    [
        Create("siemens-sitop-psu100s", "Siemens SITOP PSU100S power supply", "Siemens", "6EP1332-2BA20, 6EP1333-2BA20, 6EP1334-2BA20, 6EP1336-2BA10",
            "SITOP PSU100S operating instructions C98130-A7589-A1-5-7629, 07.2014, pages 10 and 12; A5E50694671, 06.2022, page 2",
            "2.5, 5, 10 and 20 A." + Repeated + ContactNote + " The order of the output terminals is that of the types up to 10 A.",
            [Line("L1"), Neutral("N"), Ground("PE")], [.. Contact("13", "14"), .. Output("+", 2), .. Output("-", 2)]),

        Create("phoenix-quint-ps-1ac-24dc-10-co", "Phoenix Contact QUINT power supply, 10 A", "Phoenix Contact", "QUINT-PS/1AC/24DC/10/CO (2320911)",
            "Phoenix Contact data sheet 105398_en_02, pages 10, 18 and 19",
            "Dip coated version." + Repeated + ContactNote + " DC OK and I<IN are active 24 V signals of at most 20 mA, measured to −. I<IN goes off above the nominal current.",
            [Line("L (+)"), Neutral("N (−)"), Ground("PE")],
            [.. Contact("13", "14"), Signal("I<IN", "On below the nominal current"), Signal("DC OK", "On when the output is good"), .. Output("+", 3), .. Output("-", 3)]),

        Create("puls-cp10-241", "PULS CP10 power supply, 10 A", "PULS", "CP10.241, CP10.241-C1, CP10.241-S1, CP10.241-S2, CP10.242",
            "PULS data sheet DS-CP10.241-EN, Rev. 1.4, Aug. 2017, pages 9, 12 and 14",
            "Two + and three − terminals." + Repeated + ContactNote + " CP10.242 also takes DC and is marked N(−) and L(+).",
            [Neutral("N"), Line("L"), Ground("PE")], [.. Contact("13", "14"), .. Output("+", 2), .. Output("-", 3)]),

        Create("meanwell-ndr-240", "Mean Well NDR-240 power supply, 10 A", "Mean Well", "NDR-240-24", "Mean Well NDR-240-SPEC, 2020-10-20, page 4",
            "The terminals have pin numbers only. TB2 starts with −: on the SDR-240 the order is the other way round. No DC OK contact.",
            [Ground("TB1-1"), Neutral("TB1-2"), Line("TB1-3")], [Negative("TB2-1"), Negative("TB2-2"), Positive("TB2-3"), Positive("TB2-4")]),

        Create("meanwell-sdr-240", "Mean Well SDR-240 power supply, 10 A", "Mean Well", "SDR-240-24", "Mean Well SDR-240-SPEC, 2025-02-17, page 2",
            "The terminals have pin numbers only. On TB2 the + comes before the −: on the NDR-240 the order is the other way round." + ContactNote,
            [Ground("TB1-1"), Neutral("TB1-2"), Line("TB1-3")], [.. Contact("TB2-1", "TB2-2"), Positive("TB2-3"), Positive("TB2-4"), Negative("TB2-5"), Negative("TB2-6")]),

        // ---- Three phases ----
        Create("siemens-sitop-psu300s", "Siemens SITOP PSU300S power supply, 3 phases", "Siemens", "6EP1433-2BA20, 6EP1434-2BA10, 6EP1434-2BA20, 6EP1436-2BA10, 6EP1437-2BA20",
            "SITOP PSU300S operating instructions C98130-A7587-A1-6-7629, 01.2014, pages 10 and 12; A5E52071437, 06.2022, pages 2 and 3",
            "5, 10, 10, 20 and 40 A." + Repeated + ContactNote + " The order of the output terminals is that of the 5 A type.",
            [.. Phases, Ground("PE")], [.. Contact("13", "14"), .. Output("+", 2), .. Output("-", 2)]),
        Create("siemens-sitop-modular-3ph", "Siemens SITOP modular power supply, 3 phases", "Siemens", "6EP1436-3BA00, 6EP1437-3BA00",
            "SITOP modular 3 phase operating instructions C98130-A7538-A1-1-7629, 03.2013, page 10",
            "20 and 40 A. No signal contact on the unit itself." + Repeated + " The order of the output terminals is not in the source.",
            [.. Phases, Ground("PE")], [.. Output("+", 2), .. Output("-", 2)]),
        Create("phoenix-quint-ps-3ac-24dc-20", "Phoenix Contact QUINT power supply, 3 phases, 20 A", "Phoenix Contact", "QUINT-PS/3AC/24DC/20 (2866792), QUINT-PS/3AC/24DC/20/CO (2320924)",
            "Phoenix Contact data sheet 2320924, 10 November 2013, page 10; preliminary data sheet 103132_de_00, 09/2007, pages 7 and 10",
            "Two + and three − terminals." + Repeated + ContactNote + " DC OK and I<IN are active signals. For a DC supply, L1 is + and L3 is −.",
            [Phase("L1 (+)", 1), Phase("L2", 2), Phase("L3 (−)", 3), Ground("PE")],
            [.. Contact("13", "14"), Signal("I<IN", "On below the nominal current"), Signal("DC OK", "On when the output is good"), .. Output("+", 2), .. Output("-", 3)]),
        Create("puls-ct10-241", "PULS CT10 power supply, 3 phases, 10 A", "PULS", "CT10.241, CT10.241-C1", "PULS data sheet DS-CT10.241-EN, Rev. 2.3, Aug. 2022, page 10",
            "No DC OK contact, only a light. The earth terminal has the earth symbol." + Repeated,
            [.. Phases, Ground("PE")], [.. Output("+", 2), .. Output("-", 2)]),
        Create("allen-bradley-1606-xl240e-3", "Allen-Bradley 1606-XL power supply, 3 phases, 10 A", "Allen-Bradley", "1606-XL240E-3",
            "Rockwell Automation 1606-AP022A-EN-E, March 2003, page 1",
            "The marks are those on the photograph of the unit. The source is old, so compare them with your unit. No DC OK contact, only a light. The earth terminal has the earth symbol." + Repeated,
            [.. Phases, Ground("PE")], [.. Output("+", 2), .. Output("-", 2)]),
        Create("meanwell-tdr-240", "Mean Well TDR-240 power supply, 3 phases, 10 A", "Mean Well", "TDR-240-24", "Mean Well TDR-240-SPEC, 2026-11-30, page 4",
            "The terminals have pin numbers only. TB1 starts with L1: on the TDR-480 and TDR-960 pin 1 is the earth." + ContactNote,
            [Phase("TB1-1", 1), Phase("TB1-2", 2), Phase("TB1-3", 3), Ground("TB1-4")],
            [Positive("TB2-1"), Positive("TB2-2"), Negative("TB2-3"), Negative("TB2-4"), .. Contact("TB2-5", "TB2-6")]),
        Create("meanwell-tdr-480", "Mean Well TDR-480 power supply, 3 phases, 20 A", "Mean Well", "TDR-480-24", "Mean Well TDR-480-SPEC, 2026-11-30, pages 3 and 4",
            "The terminals have pin numbers only. TB1 starts with the earth: on the TDR-240 pin 1 is L1. The DC OK contact is an option, on pins 1 and 2 of CN25, and is not drawn.",
            [Ground("TB1-1"), Phase("TB1-2", 3), Phase("TB1-3", 2), Phase("TB1-4", 1)],
            [Positive("TB2-1"), Positive("TB2-2"), Negative("TB2-3"), Negative("TB2-4")]),
        Create("meanwell-tdr-960", "Mean Well TDR-960 power supply, 3 phases, 40 A", "Mean Well", "TDR-960-24", "Mean Well TDR-960-SPEC, 2024-09-06, page 2",
            "The terminals have pin numbers only. TB1 starts with the earth: on the TDR-240 pin 1 is L1. Pins 1 and 2 of CN205 are for current sharing: 1 is P− and 2 is P+." + ContactNote,
            [Ground("TB1-1"), Phase("TB1-2", 3), Phase("TB1-3", 2), Phase("TB1-4", 1)],
            [Positive("TB2-1"), Positive("TB2-2"), Positive("TB2-3"), Negative("TB2-4"), Negative("TB2-5"), Negative("TB2-6"),
             Signal("CN205-1", "Current sharing, P−"), Signal("CN205-2", "Current sharing, P+"), .. Contact("CN205-3", "CN205-4")]),
    ];

    private const string LineText = "Mains, L", NeutralText = "Mains, N", GroundText = "Protective earth", PositiveText = "+24 V DC", NegativeText = "0 V", ContactText = "DC OK, normally open";

    private static TerminalDefinition Mark(string id, SignalType signal, string description) => At(id, id, Bottom, 0, signal) with { Description = description };
    private static TerminalDefinition Line(string id) => Mark(id, Mains, LineText);
    private static TerminalDefinition Phase(string id, int number) => Mark(id, Mains, Text($"{LineText}{number}"));
    private static IEnumerable<TerminalDefinition> Phases => Enumerable.Range(1, 3).Select(i => Phase(Text($"L{i}"), i));
    private static TerminalDefinition Neutral(string id) => Mark(id, Mains, NeutralText);
    private static TerminalDefinition Ground(string id) => Mark(id, Earth, GroundText);
    private static TerminalDefinition Positive(string id) => Mark(id, ExtraLowVoltage, PositiveText);
    private static TerminalDefinition Negative(string id) => Mark(id, ExtraLowVoltage, NegativeText);
    private static TerminalDefinition Signal(string id, string description) => Mark(id, ExtraLowVoltage, description);
    private static TerminalDefinition[] Contact(string from, string to) => [Mark(from, Relay, ContactText), Mark(to, Relay, ContactText)];

    private static IEnumerable<TerminalDefinition> Output(string mark, int count) => Enumerable.Range(1, count).Select(i =>
        (mark == "+" ? Positive("+") : Negative("-")) with { Id = i == 1 ? mark : Text($"{mark}{i}"), Label = mark == "+" ? "+" : "−" });

    /// <summary>A box with the input at the top and the output at the bottom, both left to right.</summary>
    private static DeviceDefinition Create(string id, string name, string manufacturer, string partNumber, string source, string notes,
        TerminalDefinition[] input, TerminalDefinition[] output)
    {
        List<TerminalDefinition> terminals = [];
        var (symbol, contact, width) = ("", 0.0, 0.0);
        foreach (var side in new[] { input, output })
        {
            var x = 20.0;
            for (var i = 0; i < side.Length; i++)
            {
                if (i > 0) x += side[i].Label == side[i - 1].Label ? 20 : 40;
                var terminal = side[i] with { Offset = x, Side = side == input ? Top : Bottom };
                terminals.Add(terminal);
                if (terminal.Description == ContactText)
                {
                    if (contact == 0) contact = x;
                    continue;
                }
                symbol += side == input ? Text($"M{x},0 V16 ") : Text($"M{x},84 V100 ");
                // A pin number does not say what the terminal is for, so the drawing does.
                if (terminal.Id.StartsWith("TB", StringComparison.Ordinal)) symbol += Function(terminal.Description!, x);
            }
            width = Math.Max(width, x + 20);
        }
        symbol = Text($"M4,16 H{width - 4} V84 H4 Z ") + symbol;
        var text = new Point(width / 2, 42);
        // Two leads, then the contact lying between them.
        var leads = Text($"M{contact},100 V64 H{contact + 14} M{contact + 40},100 V64 H{contact + 26} ");
        var plates = Text($"M{contact},100 V64 H{contact + 16} M{contact + 40},100 V64 H{contact + 24} M{contact + 16},56 V72 M{contact + 24},56 V72 ");
        return Symbol(id, name, "Power supplies", "G", width, 100, contact == 0 ? symbol : symbol + leads + Text($"L{contact + 12},54 "), [.. terminals]) with
        {
            Manufacturer = manufacturer, PartNumber = partNumber, Source = source, Notes = notes, SymbolText = "24 V DC", SymbolTextPosition = text,
            // One output each, so terminals with the same mark or function are the same potential.
            JoinedTerminals = [.. terminals.Where(t => t.Description is PositiveText or NegativeText).GroupBy(t => t.Description)
                .Select(g => g.Select(t => t.Id).ToArray()).Where(g => g.Length > 1)],
            AlternativeSymbols = contact == 0 ? null : new Dictionary<SymbolStyle, SymbolDrawing> { [SymbolStyle.NorthAmerican] = new(symbol + plates, "24 V DC", text) },
        };
    }

    private static string PhaseLetter(double x) => Text($"M{x - 5},21 V29 H{x - 1} ");

    private static string Function(string description, double x) => description switch
    {
        LineText => Text($"M{x - 2.5},21 V29 H{x + 2.5} "),
        LineText + "1" => PhaseLetter(x) + Text($"M{x + 3},21 V29 "),
        LineText + "2" => PhaseLetter(x) + Text($"M{x + 1},21 H{x + 5} V25 H{x + 1} V29 H{x + 5} "),
        LineText + "3" => PhaseLetter(x) + Text($"M{x + 1},21 H{x + 5} V29 H{x + 1} M{x + 1},25 H{x + 5} "),
        NeutralText => Text($"M{x - 3},29 V21 L{x + 3},29 V21 "),
        GroundText => Text($"M{x},16 V22 M{x - 6},22 H{x + 6} M{x - 4},25 H{x + 4} M{x - 2},28 H{x + 2} "),
        PositiveText => Text($"M{x - 4},74 H{x + 4} M{x},70 V78 "),
        NegativeText => Text($"M{x - 4},74 H{x + 4} "),
        _ => "",
    };
}
