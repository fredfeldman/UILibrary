using static UILibrary.Wpf.Diagrams.GenericSymbols;
using static UILibrary.Wpf.Diagrams.SignalType;
using static UILibrary.Wpf.Diagrams.TerminalSide;

namespace UILibrary.Wpf.Diagrams;

/// <summary>DIN rail circuit breakers with the terminal marks of their makers.</summary>
/// <remarks>
/// The marks and the place of the neutral were read from the makers' circuit diagrams; see docs/wiring-devices.md. The
/// terminal ids of the poles are those of the generic circuit breakers. Siemens marks both ends of the neutral N, so the
/// lower one has the id "N2".
/// </remarks>
public static class CircuitBreakers
{
    private const string Abb = "ABB";
    private const string AbbSource = "ABB technical catalogue 2CSC400002D0204, System pro M compact, page 11/46";
    private const string AbbContactSource = AbbSource + " (breaker) and page 4/7 (contact)";
    private const string AbbNeutral = "The neutral is on the right and has the marks 3N and 4N, or 7N and 8N.";

    private const string Siemens = "Siemens";
    private const string SiemensManual = "Siemens configuration manual Miniature Circuit Breakers, 10/2015, ";
    private const string SiemensSource = SiemensManual + "page 8";
    private const string SiemensContactSource = SiemensManual + "pages 8 (breaker) and 15 (contact)";
    private const string SiemensNeutral = "The neutral is on the right. Both its ends are marked N; N2 is our name for the lower one.";
    private const string SiemensUl = "For UL 489 the manual gives 240/120 V AC for the -.HG40, 240 V AC for the -.HG41 and 480/277 V AC for the -.HG42.";
    private const string SiemensUlSource = SiemensManual + "page 116";
    private const string Polarity = "Direct current: mind the polarity. ";

    private const string Schneider = "Schneider Electric";
    private const string SchneiderSource = "Schneider Electric catalog, iC60N circuit breakers (curve B, C, D), page 36";
    private const string SchneiderWideSource = "Schneider Electric instruction sheet S1B6065804-06, 04/2016, page 1";
    private const string SchneiderContactSource = "Schneider Electric catalog, Electrical auxiliaries for iC60, page 50";
    private const string SchneiderWide = "The marks come from the drawing of an iC60 with 4 poles that feeds a surge protector; the sheet uses it for 3 poles too.";

    private const string Plain = "No auxiliary contacts.";
    private const string Off = "Contacts are drawn with the breaker off.";
    private const string NotTripped = "Contacts are drawn with the breaker off and not tripped.";
    private const string SameMarks = " The auxiliary switches 5ST301. and the fault signal contacts 5ST302. have the same marks. With both on one breaker, tell them apart in the drawing and on the wires.";

    // Marks of a changeover contact: the one that is closed as drawn, the one that is open, the common.
    private static readonly Contact AbbAuxiliary = new(["12", "14", "11"]);
    private static readonly Contact AbbSignal = new(["98", "96", "95"], Trip: true);
    private static readonly Contact SchneiderAuxiliary = new(["12", "14", "11"]);
    private static readonly Contact SchneiderSignal = new(["92", "94", "91"], Trip: true);

    public static IReadOnlyList<DeviceDefinition> All { get; } =
    [
        Create("abb-s201", "ABB S 200 circuit breaker, 1 pole", Abb, "S 201", AbbSource, Plain, "1"),
        Create("abb-s201-na", "ABB S 200 circuit breaker, 1 pole and neutral", Abb, "S 201 Na", AbbSource, Plain + " " + AbbNeutral, "1n"),
        Create("abb-s202", "ABB S 200 circuit breaker, 2 poles", Abb, "S 202", AbbSource, Plain, "12"),
        Create("abb-s203", "ABB S 200 circuit breaker, 3 poles", Abb, "S 203", AbbSource, Plain, "123"),
        Create("abb-s203-na", "ABB S 200 circuit breaker, 3 poles and neutral", Abb, "S 203 Na", AbbSource, Plain + " " + AbbNeutral, "123n"),
        Create("abb-s204", "ABB S 200 circuit breaker, 4 poles", Abb, "S 204", AbbSource, Plain, "1234"),
        Create("abb-s201-h6r", "ABB S 200 circuit breaker, 1 pole, auxiliary contact", Abb, "S 201 + S2C-H6R", AbbContactSource, Off + " 11-14 is closed while the breaker is on.", "1", AbbAuxiliary),
        Create("abb-s203-h6r", "ABB S 200 circuit breaker, 3 poles, auxiliary contact", Abb, "S 203 + S2C-H6R", AbbContactSource, Off + " 11-14 is closed while the breaker is on.", "123", AbbAuxiliary),
        Create("abb-s203-s-h6r", "ABB S 200 circuit breaker, 3 poles, trip signal", Abb, "S 203 + S2C-S/H6R", AbbContactSource + "; ABB instruction sheet GHS2007003P0005 for the similar S2C-S6RU",
            NotTripped + " After a trip 95-96 is closed and 95-98 is open: the other way round than on an overload relay. This holds with the selector of the contact on S; on H it is an auxiliary contact. "
            + "Measure it before you use it: with the breaker on, the catalog draws 95-96 closed, but the instruction sheet of the S2C-S6RU draws 95-98 closed.", "123", AbbSignal),

        Create("siemens-5sy-1p", "Siemens 5SY circuit breaker, 1 pole", Siemens, "5SY4, 5SY6, 5SY7, 5SY8", SiemensSource, Plain, "1"),
        Create("siemens-5sy-1p-n", "Siemens 5SY circuit breaker, 1 pole and neutral", Siemens, "5SY4, 5SY6, 5SY7, 5SY8", SiemensSource,
            Plain + " " + SiemensNeutral + " The 5SY in one module width also comes with the neutral on the left; that one is not covered.", "1N"),
        Create("siemens-5sy-2p", "Siemens 5SY circuit breaker, 2 poles", Siemens, "5SY4, 5SY6, 5SY7, 5SY8", SiemensSource, Plain, "12"),
        Create("siemens-5sy-3p", "Siemens 5SY circuit breaker, 3 poles", Siemens, "5SY4, 5SY6, 5SY7, 5SY8", SiemensSource, Plain, "123"),
        Create("siemens-5sy-3p-n", "Siemens 5SY circuit breaker, 3 poles and neutral", Siemens, "5SY4, 5SY6, 5SY7, 5SY8", SiemensSource,
            Plain + " " + SiemensNeutral + " One Siemens data sheet (5SY6605-7) also gives them the numbers 7 and 8.", "123N"),
        Create("siemens-5sy-4p", "Siemens 5SY circuit breaker, 4 poles", Siemens, "5SY4, 5SY6, 5SY7, 5SY8", SiemensSource, Plain, "1234"),
        WithPolarity(Create("siemens-5sy5-1p", "Siemens 5SY5 circuit breaker for DC, 1 pole", Siemens, "5SY5", SiemensSource, Polarity + "The manual gives minus at 1 and plus at 2. " + Plain, "1")),
        WithPolarity(Create("siemens-5sy5-2p", "Siemens 5SY5 circuit breaker for DC, 2 poles", Siemens, "5SY5", SiemensSource,
            Polarity + "The manual gives minus at 1 and plus at 2, but plus at 3 and minus at 4. " + Plain, "12")),
        Create("siemens-5sy-1p-5st3010", "Siemens 5SY circuit breaker, 1 pole, 1 NO + 1 NC", Siemens, "5SY4, 5SY6, 5SY7, 5SY8 + 5ST3010", SiemensContactSource, Off + SameMarks, "1", new(["13", "14"]), new(["21", "22"], Closed: true)),
        Create("siemens-5sy-3p-5st3010", "Siemens 5SY circuit breaker, 3 poles, 1 NO + 1 NC", Siemens, "5SY4, 5SY6, 5SY7, 5SY8 + 5ST3010", SiemensContactSource, Off + SameMarks, "123", new(["13", "14"]), new(["21", "22"], Closed: true)),
        Create("siemens-5sy-3p-5st3020", "Siemens 5SY circuit breaker, 3 poles, trip signal", Siemens, "5SY4, 5SY6, 5SY7, 5SY8 + 5ST3020", SiemensContactSource,
            NotTripped + " They do not move when the breaker is switched off by hand." + SameMarks, "123", new(["13", "14"], Trip: true), new(["21", "22"], Closed: true, Trip: true)),
        Create("siemens-5sj4-hg-1p", "Siemens 5SJ4 circuit breaker, UL 489, 1 pole", Siemens, "5SJ4...-.HG40, -.HG41, -.HG42", SiemensUlSource, Plain + " " + SiemensUl, "1"),
        Create("siemens-5sj4-hg-2p", "Siemens 5SJ4 circuit breaker, UL 489, 2 poles", Siemens, "5SJ4...-.HG40, -.HG41, -.HG42", SiemensUlSource, Plain + " " + SiemensUl, "12"),
        Create("siemens-5sj4-hg-3p", "Siemens 5SJ4 circuit breaker, UL 489, 3 poles", Siemens, "5SJ4...-.HG40, -.HG41, -.HG42", SiemensUlSource, Plain + " " + SiemensUl, "123"),
        Create("siemens-5sj4-hg-3p-5st3010", "Siemens 5SJ4 circuit breaker, UL 489, 3 poles, 1 NO + 1 NC", Siemens, "5SJ4...-.HG40, -.HG41, -.HG42 + 5ST3010-0HG", SiemensUlSource,
            Off + SameMarks + " " + SiemensUl, "123", new(["13", "14"]), new(["21", "22"], Closed: true)),
        Create("siemens-5sj4-hg-3p-5st3020", "Siemens 5SJ4 circuit breaker, UL 489, 3 poles, trip signal", Siemens, "5SJ4...-.HG40, -.HG41, -.HG42 + 5ST3020-0HG", SiemensUlSource,
            NotTripped + " They do not move when the breaker is switched off by hand." + SameMarks + " " + SiemensUl, "123", new(["13", "14"], Trip: true), new(["21", "22"], Closed: true, Trip: true)),

        Create("schneider-ic60n-1p", "Schneider Acti9 iC60N circuit breaker, 1 pole", Schneider, "iC60N", SchneiderSource, Plain, "1"),
        Create("schneider-ic60n-2p", "Schneider Acti9 iC60N circuit breaker, 2 poles", Schneider, "iC60N", SchneiderSource, Plain, "12"),
        Create("schneider-ic60n-3p", "Schneider Acti9 iC60N circuit breaker, 3 poles", Schneider, "iC60N", SchneiderWideSource, Plain + " " + SchneiderWide, "123"),
        Create("schneider-ic60n-4p", "Schneider Acti9 iC60N circuit breaker, 4 poles", Schneider, "iC60N", SchneiderWideSource, Plain + " " + SchneiderWide, "1234"),
        Create("schneider-ic60n-1p-iof", "Schneider Acti9 iC60N circuit breaker, 1 pole, auxiliary contact", Schneider, "iC60N + iOF (A9A26924)", SchneiderSource + "; " + SchneiderContactSource, Off, "1", SchneiderAuxiliary),
        Create("schneider-ic60n-3p-iof", "Schneider Acti9 iC60N circuit breaker, 3 poles, auxiliary contact", Schneider, "iC60N + iOF (A9A26924)", SchneiderWideSource + "; " + SchneiderContactSource,
            Off + " " + SchneiderWide, "123", SchneiderAuxiliary),
        Create("schneider-ic60n-3p-isd", "Schneider Acti9 iC60N circuit breaker, 3 poles, trip signal", Schneider, "iC60N + iSD (A9A26927)", SchneiderWideSource + "; " + SchneiderContactSource,
            NotTripped + " After a trip 91-94 is closed. " + SchneiderWide, "123", SchneiderSignal),
        Create("schneider-ic60n-3p-iof-sd-of", "Schneider Acti9 iC60N circuit breaker, 3 poles, auxiliary contact and trip signal", Schneider, "iC60N + iOF/SD+OF (A9A26929)", SchneiderWideSource + "; " + SchneiderContactSource,
            NotTripped + " After a trip 91-94 is closed. This is the SD position of the selector; in the OF position the second contact is an auxiliary contact with the marks 21, 22 and 24. " + SchneiderWide,
            "123", SchneiderAuxiliary, SchneiderSignal),
    ];

    /// <param name="Marks">Upper and lower terminal, or for a changeover contact the closed one, the open one and the common.</param>
    private sealed record Contact(string[] Marks, bool Closed = false, bool Trip = false)
    {
        public bool IsChangeover => Marks.Length == 3;
    }

    /// <param name="poles">The poles from left to right: a digit, N for a neutral marked N (Siemens), n for a neutral marked with a number and N (ABB).</param>
    private static DeviceDefinition Create(string id, string name, string manufacturer, string partNumber, string source, string notes, string poles, params Contact[] contacts)
    {
        var terminals = new List<TerminalDefinition>();
        string iec = "", american = "";
        // With a trip signal the releases are drawn too, because it is they that move the contact.
        var tripSignal = contacts.Any(c => c.Trip);
        double height = tripSignal ? 100 : 60;
        for (var i = 0; i < poles.Length; i++)
        {
            double x = 20 + 40 * i;
            var neutral = char.IsLetter(poles[i]);
            var (top, bottom) = (Text($"{2 * i + 1}"), Text($"{2 * i + 2}"));
            if (poles[i] == 'N') (top, bottom) = ("N", "N2");
            if (poles[i] == 'n') (top, bottom) = (top + "N", bottom + "N");
            terminals.Add(At(top, top, Top, x, Mains) with { Description = neutral ? "Neutral" : "" });
            terminals.Add(At(bottom, bottom == "N2" ? "N" : bottom, Bottom, x, Mains) with { Description = neutral ? "Neutral" : "" });
            iec += poles[i] == 'n' ? Closing(x) : GenericSymbols.Breaker(x);
            american += neutral ? AmericanDrawings.Open(x) : AmericanDrawings.Breaker(x);
            if (tripSignal)
            {
                iec += RefrigerationSymbols.Thermal(x, 60, height);
                american += AmericanDrawings.Heater(x, 60, 72) + Text($"M{x},72 V{height} ");
            }
        }

        double left = 40 * poles.Length, last = left - 20;
        // Where the links to the operator and to the releases end.
        var (switched, tripped) = ((Iec: 15.0, American: 0.0), (Iec: 0.0, American: 0.0));
        if (poles.Length > 1) switched = (last - 5, last + 12);
        foreach (var contact in contacts)
        {
            // The North American contacts are higher, to stay clear of the marks below them.
            double y = contact.Trip ? 50 : 0, americanY = contact.Trip ? 36 : 0;
            var end = contact switch
            {
                { IsChangeover: true } => (left + 26.3, left + 16),
                { Closed: true } => (left + 22.9, left + 18),
                _ => (left + 15, left + 18),
            };
            if (contact.Trip) tripped = end; else switched = end;
            var purpose = contact.Trip ? "Trip signal, n" : "N";
            if (contact.IsChangeover)
            {
                iec += RefrigerationSymbols.ChangeoverContact(left, y: y, end: height);
                american += AmericanDrawings.Changeover(left, y: americanY, end: height);
                terminals.AddRange(RefrigerationSymbols.ChangeoverTerminals(left, contact.Marks[0], contact.Marks[1], contact.Marks[2])
                    .Select(t => t with { Description = contact.Trip ? "Trip signal, " + t.Description!.ToLowerInvariant() : t.Description }));
                left += 60;
            }
            else
            {
                var x = left + 20;
                iec += contact.Closed ? Opening(x, y, height) : Closing(x, y, height);
                american += contact.Closed ? AmericanDrawings.Closed(x, americanY, height) : AmericanDrawings.Open(x, americanY, height);
                var kind = purpose + (contact.Closed ? "ormally closed" : "ormally open");
                terminals.Add(At(contact.Marks[0], contact.Marks[0], Top, x, Relay) with { Description = kind });
                terminals.Add(At(contact.Marks[1], contact.Marks[1], Bottom, x, Relay) with { Description = kind });
                left += 40;
            }
        }
        if (switched.Iec > 15) iec += Link(15, switched.Iec, 29);
        if (switched.American > 33) american += Link(33, switched.American, 30);
        if (tripped.Iec > 0)
        {
            iec += Link(last + 4, tripped.Iec, 80);
            american += Link(last + 12, tripped.American, 66);
        }
        return Symbol(id, name, "Circuit breakers", "F", left, height, iec, [.. terminals]) with
        {
            Manufacturer = manufacturer, PartNumber = partNumber, Source = source, Notes = notes, AlternativeSymbols = American(american),
        };
    }

    /// <summary>Siemens 5SY5: minus above and plus below on the first pole, the other way round on the second.</summary>
    private static DeviceDefinition WithPolarity(DeviceDefinition breaker) => breaker with
    {
        Terminals = [.. breaker.Terminals.Select(t => t with { Description = t.Id is "1" or "4" ? "Minus" : "Plus" })],
    };
}
