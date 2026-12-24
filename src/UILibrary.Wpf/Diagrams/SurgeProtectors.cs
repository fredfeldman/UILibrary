using static UILibrary.Wpf.Diagrams.GenericSymbols;
using static UILibrary.Wpf.Diagrams.SignalType;
using static UILibrary.Wpf.Diagrams.TerminalSide;

namespace UILibrary.Wpf.Diagrams;

/// <summary>DIN rail surge protectors with the terminal marks and the internal circuit of their makers.</summary>
/// <remarks>
/// The marks were read from the makers' circuit diagrams; see docs/wiring-devices.md. The lines are drawn at the top and the
/// earth at the bottom, whatever end of the housing they are at. Terminals marked only with the earth symbol have the id "PE",
/// or "PE2" next to one that is marked PE.
/// </remarks>
public static class SurgeProtectors
{


    private const string Phoenix = "Phoenix Contact";
    private const string PhoenixLayout = " The maker draws the lines at the bottom and the earth at the top. Both earth terminals have only the earth symbol and are joined inside; PE2 is our name for the second one.";
    private const string PhoenixContact = " Remote contact: 11-12 is closed as the maker draws it. The data sheet does not say in words what state that is.";

    private const string Dehn = "DEHN";
    private const string DehnEarths = " PE2 is our name for the terminal with the earth symbol. It is joined to PE inside.";
    private const string DehnContact = " Remote contact: 11-12 is closed while all modules are good. 11-14 closes when one must be replaced or is pulled out.";
    private const string DehnInstructions = "; DEHN installation instructions 1550, 02.14, page 1 (contact)";

    private const string Schneider = "Schneider Electric";
    private const string SchneiderSource = "Schneider Electric instruction sheet S1B6065804-06, 04/2016, pages 1 and 3";
    private const string SchneiderContact = " Remote contact, only on types with an r: 11-12 is closed while the cartridges are good. 11-14 closes at their end of life.";
    private const string SchneiderPhases = " The sheet marks only the neutral. The phases have no label here; 1, 2 and 3 in a wire list are our names, from left to right. Drawn as for a supply from below, with the neutral on the left.";

    private const string Backup = " Look up the backup fuse or breaker in the maker's instructions.";

    private enum Circuit
    {
        /// <summary>A varistor from each line to earth.</summary>
        ToEarth,
        /// <summary>A varistor from each phase to the neutral, and a spark gap from there to earth.</summary>
        ToNeutral,
    }

    public static IReadOnlyList<DeviceDefinition> All { get; } =
    [
        Create("phoenix-val-ms-230-1-1-fm", "Phoenix Contact VAL-MS 230/1+1-FM surge protector", Phoenix, "2804432, VAL-MS 230/1+1-FM", "Phoenix Contact data sheet 2804432, 10 October 2018, page 5",
            "Type 2, one phase and neutral, 230 V AC." + PhoenixContact + PhoenixLayout, Circuit.ToNeutral, "L1 N", "PE:⏚ PE2:⏚", contact: true),
        Create("phoenix-val-ms-230-3-1", "Phoenix Contact VAL-MS 230/3+1 surge protector", Phoenix, "2838209, VAL-MS 230/3+1", "Phoenix Contact data sheet 2838209, 31 March 2025, page 6",
            "Type 2, three phases and neutral, 230/400 V AC. No remote contact." + PhoenixLayout, Circuit.ToNeutral, "L1 L2 L3 N", "PE:⏚ PE2:⏚"),
        Create("phoenix-val-ms-320-3-1-fm", "Phoenix Contact VAL-MS 320/3+1/FM surge protector", Phoenix, "2859181, VAL-MS 320/3+1/FM", "Phoenix Contact data sheet 2859181, 19 August 2014, page 7",
            "Type 2, three phases and neutral." + PhoenixContact + PhoenixLayout, Circuit.ToNeutral, "L1 L2 L3 N", "PE:⏚ PE2:⏚", contact: true),
        Create("phoenix-val-ms-t1-t2-175-1-1", "Phoenix Contact VAL-MS-T1/T2 175/12.5/1+1 surge protector", Phoenix, "2800675, VAL-MS-T1/T2 175/12.5/1+1", "Phoenix Contact data sheet 2800675, 10 September 2014, page 6",
            "Types 1 and 2, one phase and neutral. No remote contact." + PhoenixLayout, Circuit.ToNeutral, "L1 N", "PE:⏚ PE2:⏚"),
        Create("phoenix-val-ms-60", "Phoenix Contact VAL-MS 60 surge protector", Phoenix, "2868020, VAL-MS 60", "Phoenix Contact data sheet 2868020, 23 July 2014, page 6",
            "Type 2, one pole. No remote contact.", Circuit.ToEarth, "L", "N/PEN:N/PEN"),

        Create("dehn-dg-m-tn-275", "DEHNguard M TN 275 surge protector", Dehn, "952 200, DG M TN 275", "DEHN data sheet 952 200, 06.2022, page 1",
            "Type 2, one phase and neutral, TN system. No remote contact." + DehnEarths, Circuit.ToEarth, "L N", "PE2:⏚ PE:PE"),
        Create("dehn-dg-m-tnc-275", "DEHNguard M TNC 275 surge protector", Dehn, "952 300, DG M TNC 275", "DEHN data sheet 952 300, 08.2025, page 1",
            "Type 2, three phases, TN-C system. No remote contact. PE2 is our name for the terminal with the earth symbol. It is joined to PEN inside.", Circuit.ToEarth, "L1 L2 L3", "PE2:⏚ PEN:PEN"),
        Create("dehn-dg-m-tnc-275-fm", "DEHNguard M TNC 275 FM surge protector", Dehn, "DG M TNC 275 FM", "DEHN data sheet 952 300, 08.2025, page 1" + DehnInstructions,
            "Type 2, three phases, TN-C system." + DehnContact + " PE2 is our name for the terminal with the earth symbol. It is joined to PEN inside.", Circuit.ToEarth, "L1 L2 L3", "PE2:⏚ PEN:PEN", contact: true),
        Create("dehn-dg-m-tns-275-fm", "DEHNguard M TNS 275 FM surge protector", Dehn, "952 405, DG M TNS 275 FM", "DEHN data sheet 952 405, page 1" + DehnInstructions,
            "Type 2, three phases and neutral, TN-S system." + DehnContact + DehnEarths, Circuit.ToEarth, "L1 L2 L3 N", "PE2:⏚ PE:PE", contact: true),
        Create("dehn-dg-m-tt-275", "DEHNguard M TT 275 surge protector", Dehn, "952 310, DG M TT 275", "DEHN data sheet 952 310, 10.2022, page 1",
            "Type 2, three phases and neutral, TT and TN-S systems. No remote contact." + DehnEarths, Circuit.ToNeutral, "L1 L2 L3 N", "PE2:⏚ PE:PE"),
        Create("dehn-dg-m-tt-275-fm", "DEHNguard M TT 275 FM surge protector", Dehn, "DG M TT 275 FM", "DEHN data sheet 952 310, 10.2022, page 1" + DehnInstructions,
            "Type 2, three phases and neutral, TT and TN-S systems." + DehnContact + DehnEarths, Circuit.ToNeutral, "L1 L2 L3 N", "PE2:⏚ PE:PE", contact: true),

        Create("schneider-iprd-r-1p-n", "Schneider Acti9 iPRD surge protector, 1P+N", Schneider, "iPRD40r, iPRD65r, 1P+N", SchneiderSource,
            "Type 2, one phase and neutral, TT and TN-S systems." + SchneiderContact + " The sheet marks only the neutral. 1 in a wire list is our name for the phase. Drawn as for a supply from below, with the neutral on the left.",
            Circuit.ToNeutral, "N 1:", "PE:⏚", contact: true),
        Create("schneider-iprd-r-3p-n", "Schneider Acti9 iPRD surge protector, 3P+N", Schneider, "iPRD40r, iPRD65r, 3P+N", SchneiderSource,
            "Type 2, three phases and neutral, TT and TN-S systems." + SchneiderContact + SchneiderPhases, Circuit.ToNeutral, "N 1: 2: 3:", "PE:⏚", contact: true),
        Create("schneider-iprd-r-3p", "Schneider Acti9 iPRD surge protector, 3P", Schneider, "iPRD40r, iPRD65r, 3P", SchneiderSource,
            "Type 2, three phases, TN-C system." + SchneiderContact + " The sheet shows the 4P and names the 3P next to it.", Circuit.ToEarth, "1 2 3", "PE:⏚", contact: true),
        Create("schneider-iprd-r-4p", "Schneider Acti9 iPRD surge protector, 4P", Schneider, "iPRD40r, iPRD65r, 4P", SchneiderSource,
            "Type 2, four poles." + SchneiderContact + " The sheet does not say which of the four is the neutral.", Circuit.ToEarth, "1 2 3 4", "PE:⏚", contact: true),
    ];

    /// <param name="lines">Marks at the top, from left to right. "1:" has the id 1 and no label.</param>
    /// <param name="earths">Ids and labels at the bottom. They end at the neutral or at the right, but a single one is below the first line.</param>
    private static DeviceDefinition Create(string id, string name, string manufacturer, string partNumber, string source, string notes, Circuit circuit, string lines, string earths, bool contact = false)
    {
        const double Height = 100, NeutralNode = 18, Bus = 66, EarthBus = 80;
        var terminals = new List<TerminalDefinition>();
        var marks = lines.Split(' ');
        double width = 40 * marks.Length, right = width - 20;
        var path = "";
        var neutral = 0.0;
        for (var i = 0; i < marks.Length; i++)
        {
            double x = 20 + 40 * i;
            var parts = marks[i].Split(':');
            terminals.Add(At(parts[0], parts[^1], Top, x, Mains) with { Description = parts[0] == "N" ? "Neutral" : "Line" });
            if (parts[0] == "N" && circuit == Circuit.ToNeutral)
            {
                neutral = x;
                path += SparkGap(x, EarthBus);
            }
            else path += Varistor(x, circuit == Circuit.ToEarth ? EarthBus : Bus);
        }

        if (circuit == Circuit.ToNeutral)
        {
            // The lower ends of the varistors go up to the neutral, between it and the phase next to it.
            var last = neutral == right;
            path += last ? Text($"M20,{Bus} H{right - 20} V{NeutralNode} H{right} ") : Text($"M{right},{Bus} H40 V{NeutralNode} H20 ");
        }

        var earthMarks = earths.Split(' ');
        for (var i = 0; i < earthMarks.Length; i++)
        {
            var parts = earthMarks[i].Split(':');
            var x = earthMarks.Length == 1 ? 20 : right - 40 * (earthMarks.Length - 1 - i);
            terminals.Add(At(parts[0], parts[1], Bottom, x, Earth) with { Description = parts[0] is "PEN" or "N/PEN" ? "Neutral and earth" : "Earth" });
            path += Text($"M{x},{EarthBus} V{Height} ");
        }
        if (circuit == Circuit.ToEarth && marks.Length > 1) path += Text($"M20,{EarthBus} H{right} ");
        if (circuit == Circuit.ToNeutral && earthMarks.Length > 1) path += Text($"M{right - 40},{EarthBus} H{right} ");

        var (iec, american) = (path, path);
        if (contact)
        {
            iec += RefrigerationSymbols.ChangeoverContact(width, end: Height) + Link(right + 10, width + 26.3, 29);
            american += AmericanDrawings.Changeover(width, end: Height) + Link(right + 10, width + 16, 30);
            terminals.AddRange(RefrigerationSymbols.ChangeoverTerminals(width).Select(t => t with { Description = "Remote signal, " + t.Description!.ToLowerInvariant() }));
            width += 60;
        }
        return Symbol(id, name, "Surge protection", "F", width, Height, iec, [.. terminals]) with
        {
            Manufacturer = manufacturer, PartNumber = partNumber, Source = source, Notes = notes + Backup, AlternativeSymbols = American(american),
            JoinedTerminals = earthMarks.Length > 1 ? [[.. earthMarks.Select(m => m.Split(':')[0])]] : [],
        };
    }

    private static string Varistor(double x, double end) => Text($"M{x},0 V26 M{x - 5},26 H{x + 5} V50 H{x - 5} Z M{x - 13},24 V29 L{x + 10},50 M{x},50 V{end} ");

    /// <summary>A gas-filled spark gap: two arrows that point at each other.</summary>
    private static string SparkGap(double x, double end) => Text(
        $"M{x},0 V37 M{x - 4},31 L{x},37 L{x + 4},31 M{x},{end} V41 M{x - 4},47 L{x},41 L{x + 4},47 M{x - 11},39 A11,11 0 1 1 {x + 11},39 A11,11 0 1 1 {x - 11},39 ");
}
