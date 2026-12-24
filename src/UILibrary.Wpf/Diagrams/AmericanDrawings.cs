using System.Windows;
using static UILibrary.Wpf.Diagrams.GenericSymbols;

namespace UILibrary.Wpf.Diagrams;

/// <summary>
/// North American drawings of the generic symbols, by device id. A symbol that is not listed looks the same in both styles.
/// The field switches have theirs in <see cref="RefrigerationSymbols"/>.
/// </summary>
/// <remarks>Like the IEC drawings, these follow common practice and were not checked against a standard.</remarks>
internal static class AmericanDrawings
{
    private const string Coil = "M20,0 V17 M7,30 A13,13 0 1 1 33,30 A13,13 0 1 1 7,30 M20,43 V60 ";
    private const string MotorCircle = "M20,0 V45 M40,0 V35 M60,0 V45 M80,0 V60 H65 M15,60 A25,25 0 1 1 65,60 A25,25 0 1 1 15,60 ";
    private const string Phases = "M20,0 V16 M40,0 V16 M60,0 V16 M10,16 H70 V44 H10 Z ";

    // Text inside a drawing is taken over from the IEC one, except where it is given here.
    private static readonly Dictionary<string, (string Path, string? Text)> Drawings = new()
    {
        // Contacts, relays and timers
        ["contact-no"] = (Open(20), null),
        ["contact-nc"] = (Closed(20), null),
        ["contact-co"] = (Changeover(0), null),
        ["relay-coil"] = (Coil, null),
        ["relay-co"] = (Relay(1), null),
        ["contactor-3p"] = (Contactor([]), null),
        ["timer-coil-on"] = (Coil, "TON"),
        ["timer-coil-off"] = (Coil, "TOF"),
        ["timed-contact-on-no"] = (Blade(closed: false) + "M2,25 L7,30 L2,35 M7,30 H13.2", null),
        ["timed-contact-on-nc"] = (Blade(closed: true) + "M2,25 L7,30 L2,35 M7,30 H22.3", null),
        ["timed-contact-off-no"] = (Blade(closed: false) + "M7,25 L2,30 L7,35 M2,30 H13.2", null),
        ["timed-contact-off-nc"] = (Blade(closed: true) + "M7,25 L2,30 L7,35 M2,30 H22.3", null),

        // Protection
        ["breaker-1p"] = (Breaker(20), null),
        ["breaker-3p"] = (Breaker(20) + Breaker(60) + Breaker(100) + Link(33, 112, 30), null),
        ["motor-breaker-3p"] = (Breaker(20) + Breaker(60) + Breaker(100) + Link(33, 112, 30) + Heater(20, 60, 100) + Heater(60, 60, 100) + Heater(100, 60, 100), null),
        ["fuse"] = (Fuse(20, 0), null),
        ["fuse-3p"] = (Fuse(20, 0) + Fuse(60, 0) + Fuse(100, 0), null),
        ["disconnect-3p"] = (Disconnect(), null),
        ["disconnect-fused-3p"] = (Disconnect() + Fuse(20, 50) + Fuse(60, 50) + Fuse(100, 50), null),
        ["overload-3p"] = (Heater(20, 0, 60) + Heater(60, 0, 60) + Heater(100, 0, 60) + Closed(140) + Open(180) + Link(30, 178, 30), null),
        ["phase-monitor"] = (Phases + Link(70, 116, 30) + Changeover(80), null),
        ["thermistor-relay"] = ("M20,0 V16 M20,44 V60 M60,0 V16 M80,0 V16 M10,16 H90 V44 H10 Z " + Link(90, 136, 30) + Changeover(100), null),

        // Operating. The actuator is on the left and pushes the bridge to the right.
        ["button-no"] = (Bridge(20, closed: false) + "M10,30 H3 M3,24 V36", null),
        ["button-nc"] = (Bridge(20, closed: true) + "M23,30 H3 M3,24 V36", null),
        ["emergency-stop-nc"] = (Bridge(40, closed: true) + "M43,30 H12 M12,20 A12,12 0 0 0 12,40 Z", null),
        ["selector-2pos"] = (Bridge(40, closed: false) + "M30,30 H16 L11,24 L6,30 L11,36 L16,30", null),
        // X: closed in that position, O: open. Hand, Off, Auto from left to right.
        ["selector-hoa"] = (Bridge(60, closed: false) + Bridge(100, closed: false) + "M50,30 H20 L15,24 L10,30 L15,36 L20,30 " + Link(63, 90, 30)
            + Cross(40, 53) + Ring(46, 53) + Ring(52, 53) + Ring(80, 53) + Ring(86, 53) + Cross(92, 53), null),

        // Resistors
        ["temperature-ntc"] = (Resistor(1, 1), null),
        ["temperature-ptc"] = (Resistor(1, 1), null),
        ["temperature-rtd-2w"] = (Resistor(1, 1), null),
        ["temperature-rtd-3w"] = (Resistor(1, 2), null),
        ["temperature-rtd-4w"] = (Resistor(2, 2), null),
        ["position-potentiometer"] = ("M20,0 V44 H26 " + Across(26, 44) + "H60 V0 M40,0 V36 M37,30 L40,36 L43,30", null),
        ["heater"] = ("M20,0 V14 " + Down(20, 14) + "V60", null),
        ["heater-3ph"] = ("M20,0 V18 " + Down(20, 18) + "V60 H60 M40,0 V18 " + Down(40, 18) + "V60 M60,0 V18 " + Down(60, 18)
            + "V60 M80,0 V34 M72,34 H88 M75,38 H85 M78,42 H82", null),
        ["compressor-3ph"] = (MotorCircle + "M100,0 V40 " + Down(100, 40) + "V80 H120 V0 M88,74 H92 L110,38", null),

        // Loads, valves and supply
        ["lamp"] = ("M20,0 V20 M20,40 V60 M10,30 A10,10 0 1 1 30,30 A10,10 0 1 1 10,30 M28.5,21.5 L32,18 M28.5,38.5 L32,42 M11.5,21.5 L8,18 M11.5,38.5 L8,42", null),
        ["solenoid-valve"] = ("M20,0 V27 L22.5,20 L27.5,34 L32.5,20 L37.5,34 L40,27 V0 M60,0 V27 M52,27 H68 M55,31 H65 M58,35 H62 M30,38 V41 M30,44 V47 M30,50 V53 M14,49 V63 L46,49 V63 Z", null),
        ["receptacle"] = ("M22,34 A18,18 0 1 1 58,34 A18,18 0 1 1 22,34 M20,0 V34 H22 M40,0 V16 M60,0 V34 H58 M33,25 V34 M47,25 V34 M37.5,43 A2.5,2.5 0 1 1 42.5,43 A2.5,2.5 0 1 1 37.5,43", null),
    };

    /// <summary>The definition with its North American drawing, if there is one.</summary>
    public static DeviceDefinition AddTo(DeviceDefinition definition) => !Drawings.TryGetValue(definition.Id, out var drawing) ? definition : definition with
    {
        AlternativeSymbols = new Dictionary<SymbolStyle, SymbolDrawing>
        {
            [SymbolStyle.NorthAmerican] = new(drawing.Path, drawing.Text ?? definition.SymbolText, definition.SymbolTextPosition),
        },
    };

    /// <summary>Coil, three poles and auxiliary contacts, each 40 to the right of the one before.</summary>
    /// <param name="auxiliaryClosed">For each auxiliary contact, whether it is normally closed.</param>
    internal static string Contactor(IReadOnlyList<bool> auxiliaryClosed) =>
        Coil + Open(60) + Open(100) + Open(140) + string.Concat(auxiliaryClosed.Select((closed, i) => closed ? Closed(180 + 40 * i) : Open(180 + 40 * i)))
        + Link(33, 138 + 40 * auxiliaryClosed.Count, 30);

    /// <summary>Coil and changeover contacts, each 60 to the right of the one before.</summary>
    internal static string Relay(int contacts) =>
        Coil + Link(33, 16 + 60 * contacts, 30) + string.Concat(Enumerable.Range(0, contacts).Select(i => Changeover(40 + 60 * i)));

    /// <summary>Coil and single contacts, each 40 to the right of the one before.</summary>
    /// <param name="closed">For each contact, whether it is normally closed.</param>
    internal static string ContactorRelay(IReadOnlyList<bool> closed) =>
        Coil + string.Concat(closed.Select((c, i) => c ? Closed(60 + 40 * i) : Open(60 + 40 * i))) + Link(33, 18 + 40 * closed.Count, 30);

    /// <summary>Contacts of a motor breaker, 100 high, to the right of its poles at 20, 60 and 100.</summary>
    /// <param name="contacts">For each contact, whether it is normally closed and whether it signals a trip.</param>
    internal static string BreakerContacts(IReadOnlyList<(bool Closed, bool Trip)> contacts)
    {
        var path = "";
        var (switched, tripped) = (0, 0);
        for (var i = 0; i < contacts.Count; i++)
        {
            var x = 140 + 40 * i;
            var y = contacts[i].Trip ? 50 : 0;
            path += contacts[i].Closed ? Closed(x, y, 100) : Open(x, y, 100);
            if (contacts[i].Trip) tripped = x; else switched = x;
        }
        return path + (switched > 0 ? Link(116, switched - 2, 30) : "") + (tripped > 0 ? Link(112, tripped - 2, 80) : "");
    }

    // ---- Contacts: two plates ----

    internal static string Open(double x, double y = 0, double end = 60) => Text($"M{x},0 V{y + 24} M{x - 12},{y + 24} H{x + 12} M{x - 12},{y + 36} H{x + 12} M{x},{y + 36} V{end} ");
    internal static string Closed(double x, double y = 0, double end = 60) => Open(x, y, end) + Text($"M{x - 10},{y + 44} L{x + 10},{y + 16} ");

    /// <summary>NC on the left and NO on the right, joined at the common below.</summary>
    /// <param name="half">Half of the distance between the two.</param>
    internal static string Changeover(double x, double half = 10, double y = 0, double end = 60)
    {
        var open = x + 20 + 2 * half;
        return Text($"M{x + 20},0 V{y + 24} M{x + 12},{y + 24} H{x + 28} M{x + 12},{y + 36} H{x + 28} M{x + 13},{y + 43} L{x + 27},{y + 17} M{open},0 V{y + 24} M{open - 8},{y + 24} H{open + 8} M{open - 8},{y + 36} H{open + 8} M{x + 20},{y + 36} V{y + 48} H{open} V{y + 36} M{x + 20 + half},{y + 48} V{end} ");
    }

    // ---- Switches: two contact circles ----

    private static string Circles(double x, double upper, double lower) => Text(
        $"M{x},0 V{upper - 3} M{x - 3},{upper} A3,3 0 1 1 {x + 3},{upper} A3,3 0 1 1 {x - 3},{upper} M{x - 3},{lower} A3,3 0 1 1 {x + 3},{lower} A3,3 0 1 1 {x - 3},{lower} M{x},{lower + 3} V60 ");

    private static string Blade(bool closed) => Circles(20, 14, 46) + (closed ? "M21,43.2 L24,12 " : "M18.5,43.4 L8,17 ");

    /// <summary>For fuse holders 80 high: an open blade in the upper part, and a fuse below it.</summary>
    internal static string OpenBlade(double x) => Text(
        $"M{x},0 V14 M{x - 3},17 A3,3 0 1 1 {x + 3},17 A3,3 0 1 1 {x - 3},17 M{x - 3},37 A3,3 0 1 1 {x + 3},37 A3,3 0 1 1 {x - 3},37 M{x - 1.5},34.4 L{x - 11},18 ");
    internal static string ShortFuse(double x) => Text($"M{x},40 V44 A6.25,6.25 0 0 1 {x},56.5 A6.25,6.25 0 0 0 {x},69 V80 ");

    /// <summary>A push button contact: a bridge that lies on the far side when closed, or stands off on the near side.</summary>
    private static string Bridge(double x, bool closed) => Circles(x, 20, 40) + Text($"M{(closed ? x + 3 : x - 10)},15 V45 ");

    private static string Disconnect()
    {
        var path = "M4,30 H13 M4,24 V36 " + Link(17, 92, 30);
        foreach (var x in new[] { 20.0, 60, 100 }) path += Circles(x, 14, 46) + Text($"M{x - 1.5},43.4 L{x - 12},17 ");
        return path;
    }

    // ---- Power parts ----

    internal static string Breaker(double x) => Text($"M{x},0 V20 M{x},40 V60 M{x + 6},18 A14,14 0 0 1 {x + 6},42 ");
    private static string Fuse(double x, double y) => y == 0
        ? Text($"M{x},0 V15 A7.5,7.5 0 0 1 {x},30 A7.5,7.5 0 0 0 {x},45 V60 ")
        : Text($"M{x},{y} V{y + 12} A6.5,6.5 0 0 1 {x},{y + 25} A6.5,6.5 0 0 0 {x},{y + 38} V{y + 50} ");

    /// <summary>Overload heater: two hooks facing each other.</summary>
    internal static string Heater(double x, double from, double to)
    {
        var middle = (from + to) / 2;
        return Text($"M{x},{from} V{middle - 6} A4,4 0 0 1 {x - 8},{middle - 6} M{x},{to} V{middle + 6} A4,4 0 0 1 {x + 8},{middle + 6} ");
    }

    // ---- Resistors, continuing the current line ----

    /// <summary>28 wide.</summary>
    private static string Across(double x, double y) => Text(
        $"L{x + 2.5},{y - 6} L{x + 7},{y + 6} L{x + 11.5},{y - 6} L{x + 16},{y + 6} L{x + 20.5},{y - 6} L{x + 25},{y + 6} L{x + 28},{y} ");
    /// <summary>32 high.</summary>
    private static string Down(double x, double y) => Text(
        $"L{x + 6},{y + 3} L{x - 6},{y + 8} L{x + 6},{y + 13} L{x - 6},{y + 18} L{x + 6},{y + 23} L{x - 6},{y + 28} L{x},{y + 32} ");

    /// <summary>Same leads as the IEC drawing.</summary>
    private static string Resistor(int left, int right)
    {
        var x = 20.0 * left + 6;
        return Text($"M20,0 V34 H{x} ") + Across(x, 34) + Text($"H{x + 14 + 20 * right} V0 M{x - 2},46 H{x + 4} L{x + 25},22 ")
            + (left > 1 ? "M40,0 V34 " : "") + (right > 1 ? Text($"M{x + 34},0 V34 ") : "");
    }

    private static string Cross(double x, double y) => Text($"M{x},{y - 2} L{x + 4},{y + 2} M{x + 4},{y - 2} L{x},{y + 2} ");
    private static string Ring(double x, double y) => Text($"M{x},{y} A2,2 0 1 1 {x + 4},{y} A2,2 0 1 1 {x},{y} ");
}
