using System.Globalization;
using System.Windows;
using static UILibrary.Wpf.Diagrams.SignalType;
using static UILibrary.Wpf.Diagrams.TerminalSide;

namespace UILibrary.Wpf.Diagrams;

/// <summary>Manufacturer-independent symbols with the usual terminal markings, drawn in IEC style.</summary>
/// <remarks>Where North American practice differs, <see cref="AmericanDrawings"/> has another drawing. The drawings follow common practice and were not checked against a standard.</remarks>
public static class GenericSymbols
{
    // Fixed contact at the top, blade hinged below it.
    private const string Make = "M20,0 V20 M10,18 L20,40 V60 ";
    private const string Break = "M20,0 V20 H29 M27,16 L20,40 V60 ";
    private const string Button = "M15,29 H3 M7,23 H3 V35 H7 ";

    public static IReadOnlyList<DeviceDefinition> All { get; } = new[]
    {
        Symbol("terminal", "Terminal", "Terminal blocks", "X", 40, 40, "M20,0 V15 M20,25 V40 M15,20 A5,5 0 1 1 25,20 A5,5 0 1 1 15,20",
            At("1a", "1", Top, 20, Passive), At("1b", "", Bottom, 20, Passive)) with { JoinedTerminals = [["1a", "1b"]] },
        Strip(10),
        Symbol("terminal-pe", "Protective earth terminal", "Terminal blocks", "X", 40, 40, "M20,0 V20 M8,20 H32 M12,25 H28 M16,30 H24",
            At("PE", "PE", Top, 20, Earth)),

        Symbol("breaker-1p", "Circuit breaker, 1 pole", "Protection", "F", 40, 60, Breaker(20),
            At("1", "1", Top, 20, Mains), At("2", "2", Bottom, 20, Mains)),
        Symbol("breaker-3p", "Circuit breaker, 3 poles", "Protection", "Q", 120, 60, Breaker(20) + Breaker(60) + Breaker(100) + Link(15, 95, 29),
            Poles(20)),
        Symbol("fuse", "Fuse", "Protection", "F", 40, 60, "M20,0 V60 M14,16 H26 V44 H14 Z",
            At("1", "1", Top, 20, Mains), At("2", "2", Bottom, 20, Mains)),

        Symbol("contactor-3p", "Contactor, 3 poles", "Switching", "K", 160, 60,
            "M20,0 V20 M8,20 H32 V40 H8 Z M20,40 V60 " + Contactor(60) + Contactor(100) + Contactor(140) + Link(32, 135, 30),
            [At("A1", "A1", Top, 20, Coil), At("A2", "A2", Bottom, 20, Coil), .. Poles(60)]),
        Symbol("relay-coil", "Relay coil", "Switching", "K", 40, 60, "M20,0 V20 M4,20 H36 V40 H4 Z M20,40 V60",
            At("A1", "A1", Top, 20, Coil), At("A2", "A2", Bottom, 20, Coil)),
        Symbol("contact-no", "Contact, NO", "Switching", "K", 40, 60, Make,
            At("13", "13", Top, 20, Relay), At("14", "14", Bottom, 20, Relay)),
        Symbol("contact-nc", "Contact, NC", "Switching", "K", 40, 60, Break,
            At("21", "21", Top, 20, Relay), At("22", "22", Bottom, 20, Relay)),
        Symbol("contact-co", "Contact, changeover", "Switching", "K", 60, 60, "M20,0 V20 H26 M40,0 V20 H34 M22,16 L30,40 V60",
            At("12", "12", Top, 20, Relay) with { Description = "Normally closed" },
            At("14", "14", Top, 40, Relay) with { Description = "Normally open" },
            At("11", "11", Bottom, 30, Relay) with { Description = "Common" }),

        Symbol("transformer", "Transformer", "Supply", "T", 80, 80,
            "M20,0 V28 A5,5 0 0 0 30,28 A5,5 0 0 0 40,28 A5,5 0 0 0 50,28 A5,5 0 0 0 60,28 V0 " +
            "M20,80 V52 A5,5 0 0 1 30,52 A5,5 0 0 1 40,52 A5,5 0 0 1 50,52 A5,5 0 0 1 60,52 V80 M20,38 H60 M20,42 H60",
            At("P1", "P1", Top, 20, Mains) with { Description = "Primary" }, At("P2", "P2", Top, 60, Mains) with { Description = "Primary" },
            At("S1", "S1", Bottom, 20, ExtraLowVoltage) with { Description = "Secondary" },
            At("S2", "S2", Bottom, 60, ExtraLowVoltage) with { Description = "Secondary" }),
        Symbol("supply-24v", "24 V DC supply", "Supply", "G", 100, 80, "M4,16 H96 V64 H4 Z M20,0 V16 M50,0 V16 M80,0 V16 M30,64 V80 M70,64 V80",
            At("L", "L", Top, 20, Mains), At("N", "N", Top, 50, Mains), At("PE", "PE", Top, 80, Earth),
            At("+", "+", Bottom, 30, ExtraLowVoltage) with { Description = "24 V DC" },
            At("-", "−", Bottom, 70, ExtraLowVoltage) with { Description = "0 V" }) with { SymbolText = "24 V DC" },

        Symbol("motor-3ph", "Motor, 3 phase", "Loads", "M", 100, 90, "M15,60 A25,25 0 1 1 65,60 A25,25 0 1 1 15,60 M20,0 V45 M40,0 V35 M60,0 V45 M80,0 V60 H65",
            At("U", "U", Top, 20, Motor), At("V", "V", Top, 40, Motor), At("W", "W", Top, 60, Motor), At("PE", "PE", Top, 80, Earth))
            with { SymbolText = "M 3~", SymbolTextPosition = new Point(40, 60) },
        Symbol("lamp", "Pilot lamp", "Loads", "P", 40, 60,
            "M20,0 V20 M20,40 V60 M10,30 A10,10 0 1 1 30,30 A10,10 0 1 1 10,30 M12.93,22.93 L27.07,37.07 M27.07,22.93 L12.93,37.07",
            At("X1", "X1", Top, 20, Passive), At("X2", "X2", Bottom, 20, Passive)),

        Symbol("button-no", "Push button, NO", "Operating", "S", 40, 60, Make + Button,
            At("13", "13", Top, 20, Relay), At("14", "14", Bottom, 20, Relay)),
        Symbol("button-nc", "Push button, NC", "Operating", "S", 40, 60, Break + "M23,29 H3 M7,23 H3 V35 H7",
            At("21", "21", Top, 20, Relay), At("22", "22", Bottom, 20, Relay)),
    }.Select(AmericanDrawings.AddTo).ToArray();

    /// <summary>A row of feed-through terminals. Position n has the terminals "na" on top and "nb" below.</summary>
    public static DeviceDefinition Strip(int positions)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(positions, 1);
        var symbol = "";
        var terminals = new List<TerminalDefinition>();
        for (var n = 1; n <= positions; n++)
        {
            var x = 20 * n;
            symbol += Text($"M{x},0 V15 M{x},25 V40 M{x - 5},20 A5,5 0 1 1 {x + 5},20 A5,5 0 1 1 {x - 5},20 ");
            terminals.Add(At($"{n}a", Text($"{n}"), Top, x, Passive));
            terminals.Add(At($"{n}b", "", Bottom, x, Passive));
        }
        return Symbol(Text($"terminal-strip-{positions}"), Text($"Terminal strip, {positions} positions"), "Terminal blocks", "X",
            20 * positions + 20, 40, symbol, [.. terminals]) with { JoinedTerminals = [.. terminals.Chunk(2).Select(p => p.Select(t => t.Id).ToArray())] };
    }

    internal static DeviceDefinition Symbol(string id, string name, string category, string prefix, double width, double height,
        string symbol, params TerminalDefinition[] terminals) =>
        new(id, name, category, terminals) { TagPrefix = prefix, Width = width, Height = height, Symbol = symbol };

    internal static Dictionary<SymbolStyle, SymbolDrawing> American(string path) => new() { [SymbolStyle.NorthAmerican] = new SymbolDrawing(path) };

    internal static TerminalDefinition At(string id, string label, TerminalSide side, double offset, SignalType signal) =>
        new(id, label, "", side, signal) { Offset = offset };

    internal static TerminalDefinition[] Poles(double x) =>
    [
        At("1", "1/L1", Top, x, Mains), At("2", "2/T1", Bottom, x, Mains),
        At("3", "3/L2", Top, x + 40, Mains), At("4", "4/T2", Bottom, x + 40, Mains),
        At("5", "5/L3", Top, x + 80, Mains), At("6", "6/T3", Bottom, x + 80, Mains),
    ];

    internal static string Closing(double x, double y = 0, double end = 60) => Text($"M{x},0 V{y + 20} M{x - 10},{y + 18} L{x},{y + 40} V{end} ");
    internal static string Opening(double x, double y = 0, double end = 60) => Text($"M{x},0 V{y + 20} H{x + 9} M{x + 7},{y + 16} L{x},{y + 40} V{end} ");
    internal static string Breaker(double x) => Closing(x) + Text($"M{x - 4},16 L{x + 4},24 M{x + 4},16 L{x - 4},24 ");
    internal static string Contactor(double x) => Closing(x) + Text($"M{x},12 A4,4 0 0 1 {x},20 ");

    /// <summary>Dashed mechanical link.</summary>
    internal static string Link(double from, double to, double y)
    {
        var dashes = "";
        for (var x = from; x < to; x += 7) dashes += Text($"M{x},{y} H{Math.Min(x + 4, to)} ");
        return dashes;
    }

    internal static string Text(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
