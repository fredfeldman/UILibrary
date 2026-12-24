using static UILibrary.Wpf.Diagrams.GenericSymbols;
using static UILibrary.Wpf.Diagrams.SignalType;
using static UILibrary.Wpf.Diagrams.TerminalSide;

namespace UILibrary.Wpf.Diagrams;

/// <summary>DIN rail fuse holders with the terminal marks of their makers.</summary>
/// <remarks>
/// The marks and the place of the neutral were read from the makers' wiring diagrams; see docs/wiring-devices.md. The
/// terminal ids of the fused poles are those of the generic fuses. The makers mark only the top end of the neutral, so its
/// bottom end has the id "N2" and no label.
/// </remarks>
public static class FuseHolders
{
    private const string Abb = "ABB";
    private const string AbbSource = "ABB catalog 2CSC444003B0204, E 90 range for the North American market, pages 24 to 29";
    private const string AbbNote = "Check whether your type may be opened under load. The catalog says so for the E 90/32 and gives AC-22B at 400 V, AC-20B at 690 V; "
        + "the E 90/50 and E 90/125 are AC-20B. Types with an s have a blown fuse indicator.";
    private const string AbbNeutral = " The neutral is on the right: on Schneider TeSys DF it is on the left. The 'sx' types are not covered. N2 is our name for the unmarked lower end of the neutral.";
    private const string Schneider = "Schneider Electric";
    private const string SchneiderSource = "Schneider Electric catalog 9080CT0801, TeSys DF fuseholders, 2008, pages 3 to 5";
    private const string SchneiderNote = "Check in the instructions whether your type may be opened under load. Types with a V have a neon light for a blown fuse, 110 to 690 V.";
    private const string SchneiderNeutral = " The neutral has a tubular link instead of a fuse and is on the left: on ABB E 90 it is on the right. N2 is our name for the unmarked lower end of the neutral.";

    public static IReadOnlyList<DeviceDefinition> All { get; } =
    [
        Create("abb-e90-1p", "ABB E 90 fuse holder, 1 pole", Abb, "E 91/32, E 91/32 PV, E 91/30 CC, E 91/50, E 91/125, E 91/30 J", AbbSource, AbbNote, "1"),
        Create("abb-e90-1p-n", "ABB E 90 fuse holder, 1 pole and neutral", Abb, "E 91N/32, E 91N/30 CC, E 91N/50, E 91N/125", AbbSource, AbbNote + AbbNeutral, "1N"),
        Create("abb-e90-2p", "ABB E 90 fuse holder, 2 poles", Abb, "E 92/32, E 92/32 PV, E 92/30 CC, E 92/50, E 92/125, E 92/30 J", AbbSource, AbbNote, "12"),
        Create("abb-e90-3p", "ABB E 90 fuse holder, 3 poles", Abb, "E 93/32, E 93/30 CC, E 93/50, E 93/125, E 93/30 J", AbbSource, AbbNote, "123"),
        Create("abb-e90-3p-n", "ABB E 90 fuse holder, 3 poles and neutral", Abb, "E 93N/32, E 93N/30 CC, E 93N/50, E 93N/125", AbbSource, AbbNote + AbbNeutral, "123N"),
        Create("abb-e90-4p", "ABB E 90 fuse holder, 4 poles", Abb, "E 94/32, E 94/30 CC", AbbSource, AbbNote, "1234"),

        Unmarked(Create("schneider-df-1p", "Schneider TeSys DF fuse holder, 1 pole", Schneider, "DF81, DF101, DF141, DF221, DFCC1", SchneiderSource,
            "The catalog shows no terminal marks for the single pole. 1 and 2 in a wire list are our names for its upper and lower end. " + SchneiderNote, "1")),
        Create("schneider-df-1p-n", "Schneider TeSys DF fuse holder, 1 pole and neutral", Schneider, "DF81N, DF101N, DF141N, DF221N", SchneiderSource, SchneiderNote + SchneiderNeutral, "N1"),
        Create("schneider-df-2p", "Schneider TeSys DF fuse holder, 2 poles", Schneider, "DF82, DF102, DF142, DF222, DFCC2", SchneiderSource, SchneiderNote, "12"),
        Create("schneider-df-3p", "Schneider TeSys DF fuse holder, 3 poles", Schneider, "DF83, DF103, DF143C, DF223C, DFCC3", SchneiderSource, SchneiderNote, "123"),
        Create("schneider-df-3p-n", "Schneider TeSys DF fuse holder, 3 poles and neutral", Schneider, "DF83N, DF103N, DF143NC, DF223NC", SchneiderSource, SchneiderNote + SchneiderNeutral, "N123"),
    ];

    /// <param name="poles">The poles from left to right: a digit for a fuse, N for the neutral.</param>
    private static DeviceDefinition Create(string id, string name, string manufacturer, string partNumber, string source, string notes, string poles)
    {
        var terminals = new List<TerminalDefinition>();
        string iec = "", american = "";
        for (var i = 0; i < poles.Length; i++)
        {
            double x = 20 + 40 * i;
            var neutral = poles[i] == 'N';
            var top = neutral ? "N" : Text($"{2 * (poles[i] - '0') - 1}");
            var bottom = neutral ? "N2" : Text($"{2 * (poles[i] - '0')}");
            terminals.Add(At(top, top, Top, x, Mains) with { Description = neutral ? "Neutral" : "Fused" });
            terminals.Add(At(bottom, neutral ? "" : bottom, Bottom, x, Mains) with { Description = neutral ? "Neutral" : "Fused" });
            iec += Blade(x) + (neutral ? "" : FuseOnBlade(x));
            american += AmericanDrawings.OpenBlade(x) + (neutral ? Text($"M{x},40 V80 ") : AmericanDrawings.ShortFuse(x));
        }
        double last = 40 * poles.Length - 20;
        if (poles.Length > 1)
        {
            // From blade to blade: the middle of each one is 6 to the left of its pole.
            iec += Link(20, last - 11, 40);
            american += Link(15, last - 7, 28);
        }
        return Symbol(id, name, "Protection", "F", 40 * poles.Length, 80, iec, [.. terminals]) with
        {
            Manufacturer = manufacturer, PartNumber = partNumber, Source = source, Notes = notes, AlternativeSymbols = American(american),
        };
    }

    private static DeviceDefinition Unmarked(DeviceDefinition holder) => holder with { Terminals = [.. holder.Terminals.Select(t => t with { Label = "" })] };

    private static string Blade(double x) => Text($"M{x},0 V26 M{x - 5},26 H{x + 5} M{x - 12},27 L{x},52 V80 ");

    /// <summary>A fuse that lies along the blade.</summary>
    private static string FuseOnBlade(double x) => Text($"M{x + 0.6},44.3 L{x - 5.4},31.8 L{x - 12.4},35.2 L{x - 6.4},47.7 Z ");
}
