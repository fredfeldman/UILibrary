using static UILibrary.Wpf.Diagrams.GenericSymbols;
using static UILibrary.Wpf.Diagrams.SignalType;
using static UILibrary.Wpf.Diagrams.TerminalSide;

namespace UILibrary.Wpf.Diagrams;

/// <summary>Control relays, with the terminal marks of the socket they are used in.</summary>
/// <remarks>
/// The marks were read from the makers' circuit diagrams; see docs/wiring-devices.md. A terminal id is the mark on the
/// socket, because wire lists print it. Sockets number the same relay in two ways, 11-12-14 or 9-1-5, and 12 and 14 are in
/// both with another meaning. So a relay with each kind of socket is a device of its own, and only those with 11-12-14 fit
/// the generic changeover relay.
/// </remarks>
public static class ControlRelays
{
    private const string FinderNote = " With a Finder diode module of standard polarity, A1 is +.";
    private const string NoPolarity = " The source shows no coil polarity.";
    private const string AllenBradleySource = "Rockwell Automation 700-TD552B-EN-P, August 2018, pages 39 and 43";
    private const string OmronSource = "Omron MY data sheet J36I-E-01, 06/09, pages 265, 268 and 269";

    public static IReadOnlyList<DeviceDefinition> All { get; } =
    [
        Relay("finder-55-32", "Finder 55.32 relay, 2 changeover", "Finder", "55.32 + 94.02 or 94.04", "Finder 55 series, IX-2026, pages 4 and 12",
            "The second contact is 41-42-44, not 21-22-24. The sockets also show the numbers 1 to 14." + FinderNote, [1, 4]),
        Relay("finder-55-33", "Finder 55.33 relay, 3 changeover", "Finder", "55.33 + 94.03", "Finder 55 series, IX-2026, pages 4 and 12",
            "The socket also shows other numbers; they differ from those of the 2 and 4 contact relays." + FinderNote, [1, 2, 3]),
        Relay("finder-55-34", "Finder 55.34 relay, 4 changeover", "Finder", "55.34 + 94.04", "Finder 55 series, IX-2026, pages 4 and 12",
            "The socket also shows the numbers 1 to 14." + FinderNote, [1, 2, 3, 4]),
        Relay("finder-40-31", "Finder 40.31 relay, 1 changeover", "Finder", "40.31 + 95.03", "Finder 40 series, VIII-2026, pages 3 and 14",
            "At most 10 A in this socket." + FinderNote, [1]),
        Relay("finder-40-52", "Finder 40.52 relay, 2 changeover", "Finder", "40.52 + 95.05", "Finder 40 series, VIII-2026, pages 3 and 14",
            "Only for the 40.52. In the same socket the 40.51 has its one contact on 21-12-14, and the 40.61 needs both sets in parallel above 10 A." + FinderNote, [1, 2]),
        Relay("finder-38-51", "Finder 38.51 interface relay, 1 changeover", "Finder", "38.51, 38.61", "Finder 38 series, I-2026, page 1",
            "The source calls the DC coils non-polarized. An older data sheet marks A1 as +, so check the module.", [1]),
        Relay("finder-38-52", "Finder 38.52 interface relay, 2 changeover", "Finder", "38.52, 38.62", "Finder 38 series, I-2026, page 4",
            "The 16 A types 38.01 and 38.11 use the same terminals with both sets in parallel." + NoPolarity, [1, 2]),

        Relay("schneider-rxm4ab2bd", "Schneider Zelio RXM relay, 4 changeover", "Schneider Electric", "RXM4AB2BD", "Schneider Electric product data sheet RXM4AB2BD, page 3",
            "24 V DC coil with LED. The diagram also gives the NEMA numbers 1 to 14; check which marks the socket has." + NoPolarity, [1, 2, 3, 4]),

        Relay("phoenix-plc-rsc-24dc-21-21-ms", "Phoenix Contact PLC-RSC relay module, 2 changeover", "Phoenix Contact", "PLC-RSC-24DC/21-21/MS (2910502)",
            "Phoenix Contact data sheet 2910502, 17 April 2025, pages 2 and 9",
            "The 24 V DC input has a polarity, but the source does not say which terminal is +. Check the marks on the module.", [1, 2]),

        Relay("allen-bradley-700-hc22", "Allen-Bradley 700-HC relay, 2 changeover", "Allen-Bradley", "700-HC22 + 700-HN103 or 700-HN104", AllenBradleySource,
            "The second contact is 41-42-44. With a DC supply the wiring diagram has − on A1 and + on A2.", [1, 4]),
        Relay("allen-bradley-700-hc22-hn128", "Allen-Bradley 700-HC relay, 2 changeover, numbered socket", "Allen-Bradley", "700-HC22 + 700-HN128", AllenBradleySource,
            "With a DC supply the wiring diagram has − on 13 and + on 14.", [1, 4], numbers: true),
        Relay("allen-bradley-700-hc4", "Allen-Bradley 700-HC relay, 4 changeover", "Allen-Bradley", "700-HC14, 700-HC24 + 700-HN103 or 700-HN104", AllenBradleySource,
            "With a DC supply the wiring diagram has − on A1 and + on A2.", [1, 2, 3, 4]),
        Relay("allen-bradley-700-hc4-hn128", "Allen-Bradley 700-HC relay, 4 changeover, numbered socket", "Allen-Bradley", "700-HC14, 700-HC24 + 700-HN128", AllenBradleySource,
            "With a DC supply the wiring diagram has − on 13 and + on 14.", [1, 2, 3, 4], numbers: true),

        Relay("omron-my2n", "Omron MY2N relay, 2 changeover", "Omron", "MY2N, MY2IN + PYF08A-E or PYF08A-N", OmronSource,
            "DC types: 13 is − and 14 is +. Types with N1 (MY2N1, MY2IN1) are the other way round. PYF08A-N also shows 11-12-14, 41-42-44, A1 and A2.", [1, 4], numbers: true),
        Relay("omron-my4n", "Omron MY4N relay, 4 changeover", "Omron", "MY4N, MY4IN + PYF14A-E or PYF14A-N", OmronSource,
            "DC types: 13 is − and 14 is +. Types with N1 (MY4N1, MY4IN1) are the other way round. PYF14A-N also shows 11-12-14 to 41-42-44, A1 and A2.", [1, 2, 3, 4], numbers: true),

        ContactorRelay("siemens-3rh2122-1fb40-1aa0", "Siemens SIRIUS contactor relay, 2 NO + 2 NC", "Siemens", "3RH2122-1FB40-1AA0",
            "Siemens data sheet 3RH2122-1FB40-1AA0, 9 April 2026, page 7", "24 V DC coil with a built-in diode: A1 is + and A2 is −.", 13, 21, 31, 43),
    ];

    /// <param name="contacts">First digit of each contact, left to right: 1 is 11-12-14.</param>
    /// <param name="numbers">Whether the socket has the numbers 1 to 14 of the relay's blades instead: contact 1 is 9-1-5, contact 4 is 12-4-8, the coil 13-14.</param>
    private static DeviceDefinition Relay(string id, string name, string manufacturer, string partNumber, string source, string notes, int[] contacts, bool numbers = false)
    {
        var (first, second) = numbers ? ("13", "14") : ("A1", "A2");
        List<TerminalDefinition> terminals = [At(first, first, Top, 20, Coil), At(second, second, Bottom, 20, Coil)];
        var last = 40.0 + 60 * (contacts.Length - 1);
        var symbol = "M20,0 V20 M4,20 H36 V40 H4 Z M20,40 V60 " + Link(36, last + 26, 29);
        for (var i = 0; i < contacts.Length; i++)
        {
            var (x, n) = (40.0 + 60 * i, contacts[i]);
            var (common, closed, open) = numbers ? (n + 8, n, n + 4) : (10 * n + 1, 10 * n + 2, 10 * n + 4);
            symbol += RefrigerationSymbols.ChangeoverContact(x);
            terminals.AddRange(RefrigerationSymbols.ChangeoverTerminals(x, Text($"{closed}"), Text($"{open}"), Text($"{common}")));
        }
        return Symbol(id, name, "Control relays", "K", last + 60, 60, symbol, [.. terminals]) with
        {
            Manufacturer = manufacturer, PartNumber = partNumber, Source = source, Notes = notes,
            AlternativeSymbols = American(AmericanDrawings.Relay(contacts.Length)),
        };
    }

    /// <param name="contacts">First number of each contact, left to right. A number ending in 1 is an NC contact, in 3 an NO contact.</param>
    private static DeviceDefinition ContactorRelay(string id, string name, string manufacturer, string partNumber, string source, string notes, params int[] contacts)
    {
        List<TerminalDefinition> terminals = [At("A1", "A1", Top, 20, Coil), At("A2", "A2", Bottom, 20, Coil)];
        var symbol = "M20,0 V20 M8,20 H32 V40 H8 Z M20,40 V60 ";
        var (x, end) = (20.0, 0.0);
        foreach (var number in contacts)
        {
            x += 40;
            var closed = number % 10 == 1;
            symbol += closed ? Opening(x) : Closing(x);
            end = closed ? x + 2.9 : x - 5; // where the link meets the blade
            var kind = closed ? "Normally closed" : "Normally open";
            terminals.Add(At(Text($"{number}"), Text($"{number}"), Top, x, SignalType.Relay) with { Description = kind });
            terminals.Add(At(Text($"{number + 1}"), Text($"{number + 1}"), Bottom, x, SignalType.Relay) with { Description = kind });
        }
        return Symbol(id, name, "Control relays", "K", x + 20, 60, symbol + Link(32, end, 30), [.. terminals]) with
        {
            Manufacturer = manufacturer, PartNumber = partNumber, Source = source, Notes = notes,
            AlternativeSymbols = American(AmericanDrawings.ContactorRelay([.. contacts.Select(n => n % 10 == 1)])),
        };
    }
}
