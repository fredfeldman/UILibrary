using static UILibrary.Wpf.Diagrams.GenericSymbols;
using static UILibrary.Wpf.Diagrams.SignalType;
using static UILibrary.Wpf.Diagrams.TerminalSide;

namespace UILibrary.Wpf.Diagrams;

/// <summary>Overload relays and motor protection breakers with the terminal marks of their makers.</summary>
/// <remarks>
/// The marks and the order of the contacts were read from the makers' circuit diagrams; see docs/wiring-devices.md. The
/// terminal ids are those of the generic overload relay and motor breaker, so a diagram means the same with either.
/// </remarks>
public static class MotorProtection
{
    private enum Marks { Slash, Plain, Number, NumberLast } // 1/L1, 1L1, 1, L1/1

    private const string SchneiderRelaySource = "Telemecanique (Schneider Electric) TeSys catalog, 2001, page 2/119";
    private const string SchneiderBreakerSource = "Schneider Electric GV2, GV3, and GV7 catalog, 06/2010, pages 62 and 63";
    private const string AbbBreakerSource = "ABB catalog 1SXU000023C0202 Rev. A, March 2014, page 4.17";
    private const string AllenBradleyBreakerSource = "Rockwell Automation 140-TD005H-EN-P, February 2025, pages 8 and 20";

    private const string RelayNote = "Opens 95-96 and closes 97-98 when it trips. The contactor carries the motor current: put 95-96 in its coil circuit.";
    private const string BreakerNote = "Auxiliary contacts are drawn with the breaker off.";
    private const string TripNote = "Contacts are drawn with the breaker off and not tripped.";

    public static IReadOnlyList<DeviceDefinition> OverloadRelays { get; } =
    [
        Relay("schneider-lrd", "Schneider TeSys LRD overload relay", "Schneider Electric", "LRD01 to LRD35, LRD3322 to LRD4369", Marks.Number, SchneiderRelaySource,
            RelayNote + " The source is an old catalog; newer relays may be marked 1/L1, 2/T1 and so on."),
        Relay("schneider-lr9d", "Schneider TeSys LR9D electronic overload relay", "Schneider Electric", "LR9D5367 to LR9D5569", Marks.Slash, SchneiderRelaySource,
            RelayNote + " The source is an old catalog. LR9D67 and LR9D69 have more terminals and are not covered."),
        Relay("abb-tf42-tf96", "ABB TF overload relay", "ABB", "TF42, TF65, TF96", Marks.Plain, "ABB data sheets 2CDC106023D0201, page 2 (TF42); 2CDC106069D0202, page 2 (TF65, TF96)",
            RelayNote),
        Relay("siemens-3ru2116", "Siemens SIRIUS overload relay", "Siemens", "3RU2116-0BB0, -0KB0, -1AB0, -1GB1", Marks.Slash,
            "Siemens data sheets 3RU2116-0KB0, 14 April 2021, page 6; 3RU2116-1GB1, 18 November 2023, page 5",
            RelayNote + " The diagram shows A2 and 14/22 as straight connections to the contactor above; 14/22 is 14 or 22, whichever that contactor has. "
            + "The -..B0 types plug into the contactor and have no input terminals of their own.", contactorTerminals: true),
        Relay("allen-bradley-193-e100", "Allen-Bradley E100 overload relay", "Allen-Bradley", "193-1EE, 193-1EF, 592-1EF", Marks.NumberLast, "Rockwell Automation 193-TD013B-EN-P, August 2020, page 7",
            RelayNote + " The source marks the poles in three ways: 1 and 2, L1 and T1, or L1/1 and T1/2."),
    ];

    public static IReadOnlyList<DeviceDefinition> Breakers { get; } =
    [
        Breaker("schneider-gv2-gv3p", "Schneider TeSys GV motor breaker", "Schneider Electric", "GV2ME, GV2P, GV3P", Marks.Slash, SchneiderBreakerSource, "No auxiliary contacts."),
        Breaker("schneider-gv2-gv3p-gvae11", "Schneider TeSys GV motor breaker, 1 NO + 1 NC", "Schneider Electric", "GV2ME, GV2P, GV3P + GVAE11", Marks.Slash, SchneiderBreakerSource,
            BreakerNote + " GVAE11 mounts on the front.", 13, 21),
        Breaker("schneider-gv2-gv3p-gvan11", "Schneider TeSys GV motor breaker, 1 NC + 1 NO, side", "Schneider Electric", "GV2ME, GV2P, GV3P + GVAN11", Marks.Slash, SchneiderBreakerSource,
            BreakerNote + " GVAN11 mounts on the side. It also has the marks 61-62 and 73-74 in brackets.", 31, 43),
        Breaker("schneider-gv2-gv3p-gvad1010", "Schneider TeSys GV motor breaker, trip signal + 1 NO", "Schneider Electric", "GV2ME, GV2P, GV3P + GVAD1010", Marks.Slash, SchneiderBreakerSource,
            TripNote + " GVAD1010 mounts on the side. 97-98 closes after a trip.", 97, 53),

        Breaker("abb-ms116-ms132", "ABB motor breaker", "ABB", "MS116, MS132", Marks.Plain, AbbBreakerSource, "No auxiliary contacts."),
        Breaker("abb-ms116-ms132-hkf1-11", "ABB motor breaker, 1 NO + 1 NC", "ABB", "MS116, MS132 + HKF1-11", Marks.Plain, AbbBreakerSource, BreakerNote + " HKF1-11 mounts on the front.", 13, 21),
        Breaker("abb-ms116-ms132-hk1-11", "ABB motor breaker, 1 NO + 1 NC, side", "ABB", "MS116, MS132 + HK1-11", Marks.Plain, AbbBreakerSource, BreakerNote + " HK1-11 mounts on the right.", 33, 41),
        Breaker("abb-ms116-ms132-sk1-11", "ABB motor breaker, trip signal", "ABB", "MS116, MS132 + SK1-11", Marks.Plain, AbbBreakerSource,
            TripNote + " SK1-11 mounts on the right. After a trip 57-58 closes and 65-66 opens.", 57, 65),

        Breaker("siemens-3rv2011-a15", "Siemens SIRIUS motor breaker, 1 NO + 1 NC", "Siemens", "3RV2011-1DA15, 3RV2011-1KA15", Marks.Slash,
            "Siemens data sheets 3RV2011-1DA15, 12 March 2015, page 8; 3RV2011-1KA15, 24 September 2020, page 10", BreakerNote, 13, 21),

        Breaker("allen-bradley-140mp", "Allen-Bradley 140MP motor breaker", "Allen-Bradley", "140MP-A", Marks.Plain, AllenBradleyBreakerSource, "No auxiliary contacts."),
        Breaker("allen-bradley-140mp-afa11", "Allen-Bradley 140MP motor breaker, 1 NO + 1 NC", "Allen-Bradley", "140MP-A + 140MP-A-AFA11", Marks.Plain, AllenBradleyBreakerSource,
            BreakerNote + " AFA11 mounts on the front.", 13, 21),
        Breaker("allen-bradley-140mp-asa11", "Allen-Bradley 140MP motor breaker, 1 NO + 1 NC, side", "Allen-Bradley", "140MP-A + 140MP-A-ASA11", Marks.Plain, AllenBradleyBreakerSource,
            BreakerNote + " ASA11 mounts on the right.", 33, 41),
        Breaker("allen-bradley-140mp-asar11", "Allen-Bradley 140MP motor breaker, trip signal", "Allen-Bradley", "140MP-A + 140MP-A-ASAR11", Marks.Plain, AllenBradleyBreakerSource,
            TripNote + " ASAR11 mounts on the right. After a trip 57-58 closes and 65-66 opens.", 57, 65),
    ];

    public static IReadOnlyList<DeviceDefinition> All { get; } = [.. OverloadRelays, .. Breakers];

    /// <param name="contactorTerminals">Whether the relay carries the contactor's A2 and 14/22 through to terminals of its own.</param>
    private static DeviceDefinition Relay(string id, string name, string manufacturer, string partNumber, Marks marks, string source, string notes, bool contactorTerminals = false)
    {
        var generic = RefrigerationSymbols.All.First(d => d.Id == "overload-3p");
        const string Through = "M215,5 L220,10 L225,5 M220,10 V60 M255,5 L260,10 L265,5 M260,10 V60 ";
        var american = generic.DrawingFor(SymbolStyle.NorthAmerican)!.Path;
        List<TerminalDefinition> terminals = [.. Marked(marks, 20),
            At("95", "95", Top, 140, SignalType.Relay) with { Description = "Trip, normally closed" }, At("96", "96", Bottom, 140, SignalType.Relay) with { Description = "Trip, normally closed" },
            At("97", "97", Top, 180, SignalType.Relay) with { Description = "Trip, normally open" }, At("98", "98", Bottom, 180, SignalType.Relay) with { Description = "Trip, normally open" }];
        if (contactorTerminals)
        {
            terminals.Add(At("A2", "A2", Bottom, 220, Coil) with { Description = "A2 of the contactor" });
            terminals.Add(At("14/22", "14/22", Bottom, 260, SignalType.Relay) with { Description = "14 or 22 of the contactor" });
        }
        return Symbol(id, name, "Overload relays", "F", contactorTerminals ? 280 : 200, 60, generic.Symbol + (contactorTerminals ? Through : ""), [.. terminals]) with
        {
            Manufacturer = manufacturer, PartNumber = partNumber, Source = source, Notes = notes,
            AlternativeSymbols = American(american + (contactorTerminals ? Through : "")),
        };
    }

    /// <param name="contacts">First number of each contact, left to right. See <see cref="IsClosed"/> and <see cref="IsTrip"/>.</param>
    private static DeviceDefinition Breaker(string id, string name, string manufacturer, string partNumber, Marks marks, string source, string notes, params int[] contacts)
    {
        var generic = RefrigerationSymbols.All.First(d => d.Id == "motor-breaker-3p");
        var symbol = generic.Symbol!;
        var terminals = new List<TerminalDefinition>(Marked(marks, 20));
        var x = 100.0;
        var (switched, tripped) = (0.0, 0.0); // where the links to the operator and to the releases end
        foreach (var number in contacts)
        {
            x += 40;
            var (closed, trip) = (IsClosed(number), IsTrip(number));
            var y = trip ? 50 : 0;
            symbol += closed ? Opening(x, y, 100) : Closing(x, y, 100);
            var end = closed ? x + 2.9 : x - 5;
            if (trip) tripped = end; else switched = end;
            var kind = (trip ? "Trip signal, n" : "N") + (closed ? "ormally closed" : "ormally open");
            terminals.Add(At(Text($"{number}"), Text($"{number}"), Top, x, SignalType.Relay) with { Description = kind });
            terminals.Add(At(Text($"{number + 1}"), Text($"{number + 1}"), Bottom, x, SignalType.Relay) with { Description = kind });
        }
        if (switched > 0) symbol += Link(99, switched, 29);
        if (tripped > 0) symbol += Link(104, tripped, 80);
        return Symbol(id, name, "Motor breakers", "Q", x + 20, 100, symbol, [.. terminals]) with
        {
            Manufacturer = manufacturer, PartNumber = partNumber, Source = source, Notes = notes,
            AlternativeSymbols = American(generic.DrawingFor(SymbolStyle.NorthAmerican)!.Path
                + AmericanDrawings.BreakerContacts([.. contacts.Select(n => (IsClosed(n), IsTrip(n)))])),
        };
    }

    /// <summary>All makers here end NC contacts in 1 or 5 and NO contacts in 3 or 7.</summary>
    private static bool IsClosed(int number) => number % 10 is 1 or 5;
    /// <summary>All makers here end contacts that signal a trip in 5 or 7.</summary>
    private static bool IsTrip(int number) => number % 10 is 5 or 7;

    private static IEnumerable<TerminalDefinition> Marked(Marks marks, double x) => Poles(x).Select(pole => pole with
    {
        Label = marks switch
        {
            Marks.Slash => pole.Label,
            Marks.Plain => pole.Label.Replace("/", ""),
            Marks.NumberLast => pole.Label[2..] + "/" + pole.Id,
            _ => pole.Id,
        },
    });
}
