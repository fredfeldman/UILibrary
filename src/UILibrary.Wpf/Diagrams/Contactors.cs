using static UILibrary.Wpf.Diagrams.GenericSymbols;
using static UILibrary.Wpf.Diagrams.SignalType;
using static UILibrary.Wpf.Diagrams.TerminalSide;

namespace UILibrary.Wpf.Diagrams;

/// <summary>Three-pole contactors with the terminal marks of their makers.</summary>
/// <remarks>
/// The marks and the order of the contacts were read from the makers' circuit diagrams; see docs/wiring-devices.md. The
/// terminal ids are those of the generic contactor, so a diagram means the same with either.
/// </remarks>
public static class Contactors
{
    private enum Marks { Slash, Plain, Number } // 1/L1, 1L1, 1

    private const string SchneiderSource = "Schneider Electric S1B2573201-03, 04/2021, page 2; W9 1378322 0211 A10, 04/2021, page 1";
    private const string AbbSource = "ABB catalog page 1SBC101463S0201 Rev. B, page 5/155";
    private const string AllenBradleySource = "Rockwell Automation 100-TD013D-EN-P, April 2015, pages 19 and 20";
    private const string AbbNote = "The coil takes AC or DC. Only AF..Z types with a 12-20 V DC (20) or 24 V DC (30) coil have a polarity: A1 is +, A2 is −.";
    private const string AllenBradleyNote = "The source shows no polarity for DC coils. Check the marks on the contactor.";

    public static IReadOnlyList<DeviceDefinition> All { get; } =
    [
        Create("schneider-lc1d09-d38", "Schneider TeSys D contactor, 1 NO + 1 NC", "Schneider Electric", "LC1D09, D12, D18, D25, D32, D38", Marks.Slash, SchneiderSource,
            "Three-pole types with screw or spring terminals. With a DC coil, A1 is + and A2 is −.", 13, 21),

        Create("abb-af09-af16-30-10", "ABB AF contactor, 1 NO", "ABB", "AF09, AF12, AF16 (-30-10)", Marks.Plain, AbbSource, AbbNote, 13),
        Create("abb-af09-af16-30-01", "ABB AF contactor, 1 NC", "ABB", "AF09, AF12, AF16 (-30-01)", Marks.Plain, AbbSource, AbbNote, 21),
        Create("abb-af26-af96-30-00", "ABB AF contactor, no auxiliary contact", "ABB", "AF26 to AF96 (-30-00)", Marks.Plain, AbbSource, AbbNote),
        Create("abb-af26-af38-30-11", "ABB AF contactor, 1 NO + 1 NC", "ABB", "AF26, AF30, AF38 (-30-11)", Marks.Plain, AbbSource,
            AbbNote + " AF40 to AF96 in version -30-11 have other marks: 13X-14X and 21X-22X.", 13, 21),
        Create("abb-af09-af96-30-22", "ABB AF contactor, 2 NO + 2 NC", "ABB", "AF09 to AF96 (-30-22)", Marks.Plain, AbbSource, AbbNote, 13, 21, 31, 43),

        Create("siemens-3rt2016-1bb41", "Siemens SIRIUS contactor, 1 NO", "Siemens", "3RT2016-1BB41", Marks.Slash, "Siemens data sheet 3RT2016-1BB41, 17 March 2022, page 8",
            "24 V DC coil: A1 is + and A2 is −.", 13),
        Create("siemens-3rt2016-1bb42", "Siemens SIRIUS contactor, 1 NC", "Siemens", "3RT2016-1BB42", Marks.Slash, "Siemens data sheet 3RT2016-1BB42, 17 March 2022, page 8",
            "24 V DC coil: A1 is + and A2 is −.", 21),
        Create("siemens-3rt2026-1bb40", "Siemens SIRIUS contactor, 1 NO + 1 NC", "Siemens", "3RT2026-1BB40", Marks.Slash, "Siemens data sheet 3RT2026-1BB40-0CC0, 13 May 2025, page 8",
            "24 V DC coil: A1 is + and A2 is −. The source covers the version for communication (-0CC0).", 13, 21),
        Create("siemens-3rt2024-1an24", "Siemens SIRIUS contactor, 2 NO + 2 NC", "Siemens", "3RT2024-1AN24", Marks.Slash, "Siemens data sheet 3RT2024-1AN24, 18 September 2025, page 8",
            "220 V AC coil. 31-32 and 43-44 are on the removable auxiliary switch.", 13, 21, 31, 43),

        Create("allen-bradley-100-c09-c23-10", "Allen-Bradley 100-C contactor, 1 NO", "Allen-Bradley", "100-C09, C12, C16, C23 (…10)", Marks.Number, AllenBradleySource, AllenBradleyNote, 13),
        Create("allen-bradley-100-c09-c23-01", "Allen-Bradley 100-C contactor, 1 NC", "Allen-Bradley", "100-C09, C12, C16, C23 (…01)", Marks.Number, AllenBradleySource, AllenBradleyNote, 21),
        Create("allen-bradley-100-c30-c97-00", "Allen-Bradley 100-C contactor, no auxiliary contact", "Allen-Bradley", "100-C30, C37, C43, C55, C60, C72, C85, C97 (…00)", Marks.Number, AllenBradleySource, AllenBradleyNote),
    ];

    /// <param name="auxiliary">First number of each auxiliary contact, left to right. A number ending in 1 is an NC contact, in 3 an NO contact.</param>
    private static DeviceDefinition Create(string id, string name, string manufacturer, string partNumber, Marks marks, string source, string notes, params int[] auxiliary)
    {
        var symbol = "M20,0 V20 M8,20 H32 V40 H8 Z M20,40 V60 " + Contactor(60) + Contactor(100) + Contactor(140);
        List<TerminalDefinition> terminals = [At("A1", "A1", Top, 20, Coil), At("A2", "A2", Bottom, 20, Coil)];
        foreach (var pole in Poles(60))
        {
            var label = marks switch { Marks.Slash => pole.Label, Marks.Plain => pole.Label.Replace("/", ""), _ => pole.Id };
            terminals.Add(pole with { Label = label });
        }

        var x = 140.0;
        var end = x - 5; // where the link meets the last blade
        foreach (var number in auxiliary)
        {
            x += 40;
            var closed = number % 10 == 1;
            symbol += closed ? Opening(x) : Closing(x);
            end = closed ? x + 2.9 : x - 5;
            var kind = closed ? "Normally closed" : "Normally open";
            terminals.Add(At(Text($"{number}"), Text($"{number}"), Top, x, Relay) with { Description = kind });
            terminals.Add(At(Text($"{number + 1}"), Text($"{number + 1}"), Bottom, x, Relay) with { Description = kind });
        }
        return Symbol(id, name, "Contactors", "K", x + 20, 60, symbol + Link(32, end, 30), [.. terminals]) with
        {
            Manufacturer = manufacturer, PartNumber = partNumber, Source = source, Notes = notes,
            AlternativeSymbols = American(AmericanDrawings.Contactor([.. auxiliary.Select(n => n % 10 == 1)])),
        };
    }
}
