using System.Windows;
using static UILibrary.Wpf.Diagrams.GenericSymbols;
using static UILibrary.Wpf.Diagrams.SignalType;
using static UILibrary.Wpf.Diagrams.TerminalSide;

namespace UILibrary.Wpf.Diagrams;

/// <summary>Time relays with the terminal marks of their makers.</summary>
/// <remarks>
/// The marks were read from the makers' connection diagrams; see docs/wiring-devices.md. A terminal id is the maker's mark,
/// because wire lists print it. A contact that can be set to switch at once has two marks, such as 25/21. All contacts are
/// drawn without power.
/// </remarks>
public static class TimeRelays
{
    private const string FromSupply = "Control input, switched from A1", VoltFree = "Control input, volt-free contact to Z2", Potentiometer = "Remote potentiometer";
    private const string FinderSource = "Finder 80 series, IX-2025, pages ";
    private const string FinderNote = " A1 is L or +, A2 is N or −.";
    private const string SetFirst = " Set the function before switching on.";
    private const string Instantaneous = " The second contact can be set to switch at once and then has the second of its marks: 21, 22, 24.";
    private const string AbbInputs = " Never connect X1, Y1, Z1 or Z2 to the supply.";
    private const string AbbSafety = "ABB safety instructions 1SVC 730 050 M1000 B, 02/23, pages 3 to 5";
    private const string SchneiderSource = "Schneider Electric instruction sheet NHA6153900 03, 06-2020, pages ";

    public static IReadOnlyList<DeviceDefinition> All { get; } =
    [
        Create("finder-80-01", "Finder 80.01 time relay, multifunction", "Finder", "80.01, 80.51", FinderSource + "3, 6 and 10",
            "B1 is for the functions with a control signal." + FinderNote + SetFirst, Function.Any, [Input("B1")], First),
        Create("finder-80-11", "Finder 80.11 time relay, on delay", "Finder", "80.11", FinderSource + "4 and 10",
            FinderNote.Trim(), Function.OnDelay, [], First),
        Create("finder-80-21", "Finder 80.21 time relay, interval", "Finder", "80.21", FinderSource + "4 and 10",
            FinderNote.Trim(), Function.Any, [], First),
        Create("finder-80-41", "Finder 80.41 time relay, off delay with control signal", "Finder", "80.41", FinderSource + "4 and 10",
            "Needs its supply all the time." + FinderNote, Function.OffDelay, [Input("B1")], First),
        Create("finder-80-61", "Finder 80.61 time relay, true off delay", "Finder", "80.61", FinderSource + "5 and 10",
            "The delay starts when the supply goes off." + FinderNote, Function.OffDelay, [], First),
        Create("finder-80-91", "Finder 80.91 time relay, asymmetrical flasher", "Finder", "80.91", FinderSource + "5 and 10",
            "Without a control signal, the source has a link from A1 to B1." + FinderNote + SetFirst, Function.Any, [Input("B1")], First),
        StarDelta("finder-80-82", "Finder 80.82 time relay, star-delta", "Finder", "80.82", FinderSource + "5 and 10",
            "18 is star and 28 is delta." + FinderNote),

        Create("siemens-3rp2505-1bw30", "Siemens SIRIUS 3RP2505 time relay, multifunction", "Siemens", "3RP2505-1BW30",
            "Siemens data sheet 3RP2505-1BW30, 4 January 2023, page 5",
            "Marked A1(+), B1(+) and A2(−). A2 is there twice, on the same potential. The device marks the second contact 21/25, 22/26 and 24/28.",
            Function.Any, [Input("B1")], First, new("22/26", "24/28", "21/25")),
        Create("siemens-3rp2505-1rw30", "Siemens SIRIUS 3RP2505 time relay, multifunction, positively driven", "Siemens", "3RP2505-1RW30",
            "Siemens data sheet 3RP2505-1RW30, 13 August 2021, pages 1 and 6",
            "A2 is there twice, on the same potential.", Function.Any, [Input("B1")], First, Second),

        Create("abb-ct-ers-21", "ABB CT-ERS.21 time relay, on delay", "ABB", "CT-ERS.21", AbbSafety, "No control input.", Function.OnDelay, [], First, Second),
        Create("abb-ct-mvs-21", "ABB CT-MVS.21 time relay, multifunction", "ABB", "CT-MVS.21", AbbSafety,
            "Y1/B1 is switched from the supply, unlike on the CT-MFS.21. The potentiometer is between Z1 and Z2." + Instantaneous,
            Function.Any, [Input("Y1/B1"), Remote("Z1"), Remote("Z2")], First, Switchable),
        Create("abb-ct-mfs-21", "ABB CT-MFS.21 time relay, multifunction, volt-free inputs", "ABB", "CT-MFS.21",
            "ABB data sheet 2CDC111121D0201, page 9; " + AbbSafety,
            "Y1 to Z2 starts and X1 to Z2 pauses, each with a volt-free contact. The potentiometer is between Z1 and Z2." + AbbInputs + Instantaneous,
            Function.Any, [Free("Y1"), Free("X1"), Remote("Z1"), Remote("Z2") with { Description = "Common of X1, Y1 and the potentiometer" }], First, Switchable),
        StarDelta("abb-ct-sds-22", "ABB CT-SDS.22 time relay, star-delta", "ABB", "CT-SDS.22", "ABB data sheet 2CDC111093D0201, page 3",
            "17-18 is the first contact and 17-28 the second. The page read does not say in words which is star."),

        Create("schneider-re17ramu", "Schneider RE17 time relay, on delay", "Schneider Electric", "RE17RAMU",
            "Schneider Electric product data sheet RE17RAMU, page 5", "Y1 is for a control signal.", Function.OnDelay, [Input("Y1")], First),
        Create("schneider-re22r1mymr", "Schneider RE22 time relay, multifunction, 1 changeover", "Schneider Electric", "RE22R1MYMR", SchneiderSource + "1, 2 and 6",
            "X1 is pause, Y1 is start. The potentiometer is between Z1 and Z2." + SetFirst,
            Function.Any, [Input("X1"), Input("Y1"), Remote("Z1"), Remote("Z2")], First),
        Create("schneider-re22r2mymr", "Schneider RE22 time relay, multifunction, 2 changeover", "Schneider Electric", "RE22R2MYMR", SchneiderSource + "1, 2 and 6",
            "X1 is pause, Y1 is start. The potentiometer is between Z1 and Z2." + Instantaneous,
            Function.Any, [Input("X1"), Input("Y1"), Remote("Z1"), Remote("Z2")], First, Switchable),
        Create("schneider-re22r2qtmr", "Schneider RE22 time relay, star-delta, 2 changeover", "Schneider Electric", "RE22R2QTMR", SchneiderSource + "5 and 6",
            "Star is on 15-16, which is also closed without power. Delta is on 25-28.", Function.StarDelta, [], First, Second),

        Create("omron-h3dt-n2", "Omron H3DT-N2 time relay, multifunction", "Omron", "H3DT-N2", "Omron data sheet L191-E1-01, 10/2019, page 1",
            "The supply has no polarity. B1 is the start input." + Instantaneous, Function.Any, [Input("B1")], First, Switchable),
    ];

    private enum Function { Any, OnDelay, OffDelay, StarDelta }

    private sealed record Changeover(string Closed, string Open, string Common);

    private static Changeover First => new("16", "18", "15");
    private static Changeover Second => new("26", "28", "25");
    private static Changeover Switchable => new("26/22", "28/24", "25/21");

    private static TerminalDefinition Input(string id) => At(id, id, Top, 0, Coil) with { Description = FromSupply };
    private static TerminalDefinition Free(string id) => At(id, id, Top, 0, DigitalInput) with { Description = VoltFree };
    private static TerminalDefinition Remote(string id) => At(id, id, Top, 0, Reference) with { Description = Potentiometer };

    /// <summary>Supply and control inputs on a box, then the changeover contacts.</summary>
    private static DeviceDefinition Create(string id, string name, string manufacturer, string partNumber, string source, string notes,
        Function function, TerminalDefinition[] inputs, params Changeover[] contacts)
    {
        List<TerminalDefinition> terminals = [At("A1", "A1", Top, 20, Coil), At("A2", "A2", Bottom, 20, Coil)];
        var x = 20.0;
        for (var i = 0; i < inputs.Length; i++)
        {
            // The label of the one before needs the room.
            x += i > 0 && inputs[i - 1].Label.Length > 2 ? 40 : 20;
            terminals.Add(inputs[i] with { Offset = x });
        }
        var box = Box(x + 16, terminals.Skip(2).Select(t => t.Offset ?? 0));
        var (iec, american) = ("", "");
        var (start, common) = (x + 20, 0.0);
        foreach (var contact in contacts)
        {
            // Long marks need twice the room between NC and NO.
            var half = contact.Open.Length > 2 ? 20 : 10;
            common = start + 20 + half;
            iec += RefrigerationSymbols.ChangeoverContact(start, half);
            american += AmericanDrawings.Changeover(start, half);
            terminals.AddRange(RefrigerationSymbols.ChangeoverTerminals(start, contact.Closed, contact.Open, contact.Common, half));
            start = common + half;
        }
        // The last mark is to the right of its terminal.
        var width = start + (contacts[^1].Open.Length > 2 ? 30 : 20);
        return Finish(id, name, manufacturer, partNumber, source, notes, function, width, box, x + 16, iec, american, common - 4, common - contacts.Length, terminals);
    }

    /// <summary>17 is the common of two contacts that are both open without power: 18 and 28.</summary>
    private static DeviceDefinition StarDelta(string id, string name, string manufacturer, string partNumber, string source, string notes)
    {
        const string common = "M60,0 V14 H100 ";
        TerminalDefinition[] terminals =
        [
            At("A1", "A1", Top, 20, Coil), At("A2", "A2", Bottom, 20, Coil),
            At("17", "17", Top, 60, Relay) with { Description = "Common" },
            At("18", "18", Bottom, 60, Relay) with { Description = "Normally open" }, At("28", "28", Bottom, 100, Relay) with { Description = "Normally open" },
        ];
        return Finish(id, name, manufacturer, partNumber, source, notes, Function.StarDelta, 120, Box(36, []), 36,
            common + "M60,14 V20 M50,18 L60,40 V60 M100,14 V20 M90,18 L100,40 V60 ",
            common + "M60,14 V24 M48,24 H72 M48,36 H72 M60,36 V60 M100,14 V24 M88,24 H112 M88,36 H112 M100,36 V60 ", 95, 98, terminals);
    }

    /// <summary>The leads of A1, A2 and the inputs, and the box they go to.</summary>
    private static string Box(double right, IEnumerable<double> inputs) =>
        Text($"M20,0 V20 M4,20 H{right} V40 H4 Z M20,40 V60 ") + string.Concat(inputs.Select(x => Text($"M{x},0 V20 ")));

    private static DeviceDefinition Finish(string id, string name, string manufacturer, string partNumber, string source, string notes, Function function, double width,
        string box, double right, string iec, string american, double iecLink, double americanLink, IReadOnlyList<TerminalDefinition> terminals)
    {
        // On and off delay have the marks of the generic timer coils.
        var mark = function switch { Function.OnDelay => "M12,20 V40 M4,20 L12,40 M12,20 L4,40 ", Function.OffDelay => "M12,20 V40 M6,20 V40 M8,20 V40 M10,20 V40 ", _ => "" };
        var text = function switch { Function.OnDelay => "TON", Function.OffDelay => "TOF", Function.StarDelta => "Y/Δ", _ => "t" };
        var middle = new Point((4 + right) / 2, 30);
        return Symbol(id, name, "Time relays", "K", width, 60, box + mark + iec + Link(right, iecLink, 30), [.. terminals]) with
        {
            Manufacturer = manufacturer, PartNumber = partNumber, Source = source, Notes = notes,
            SymbolText = mark.Length > 0 ? null : text, SymbolTextPosition = middle,
            AlternativeSymbols = new Dictionary<SymbolStyle, SymbolDrawing>
            {
                [SymbolStyle.NorthAmerican] = new(box + american + Link(right, americanLink, 30), text, middle),
            },
        };
    }
}
