using UILibrary.Wpf.Diagrams;
using static UILibrary.Wpf.Diagrams.CircuitType;

namespace UILibrary.Wpf.Projects;

/// <summary>
/// IEC 60204-1, edition 6.0 of 2016. The clause numbers are those of the publisher's contents list; the requirements are as a Siemens guide and an IDEC web page
/// give them. Amendment 1 of 2021 changes none of them.
/// </summary>
internal static class Iec60204Rules
{
    private const string Edition = "2016";
    private static StandardRules.Clause Siemens(string number, string pages) => new(number, Edition, "Siemens guide A5E38284819002A/RS-AB/002, 10/2017, " + pages);
    private static StandardRules.Clause Idec(string number) => new(number, Edition, "IDEC web page \"IEC 60204-1: 2016\"");

    // Table 6: PVC insulated copper at 40 °C. In a trunking or conduit as single wires (B1), and the most of all four ways to lay them.
    private static readonly Dictionary<double, (double InDuct, double Most)> Power6 = new()
    {
        [0.75] = (8.6, 10.4), [1] = (10.3, 12.4), [1.5] = (13.5, 16.1), [2.5] = (18.3, 22), [4] = (24, 30), [6] = (31, 37), [10] = (44, 52), [16] = (59, 70),
        [25] = (77, 88), [35] = (96, 110), [50] = (117, 133), [70] = (149, 171), [95] = (180, 207), [120] = (208, 240),
    };
    // The same table, "control circuit pairs".
    private static readonly Dictionary<double, (double InDuct, double Most)> Control6 = new(Power6) { [0.2] = (4.5, 4.5), [0.5] = (7.9, 7.9), [0.75] = (9.5, 10) };

    /// <summary>Table 1: the least protective conductor for line conductors of a size, all of copper.</summary>
    internal static double ProtectiveFor(double line) => line <= 16 ? line : line <= 35 ? 16 : line / 2;

    private static double? Mm2(PlacedWire w) => w.Wire.Size is { Unit: WireSizeUnit.SquareMillimeter } size ? size.Value : null;

    public static IEnumerable<ProjectIssue> Check(ProjectIndex index)
    {
        var rules = new StandardRules(index, "IEC 60204-1");
        var wires = rules.Wires.Select(w => w.Placed).ToList();
        var usual = Siemens("13.2.4", "page 192");
        const string advice = " This is a recommendation.";
        string[] reserved = ["GNYE"];
        var controls = wires.Where(w => w.Wire.Circuit is AcControl or DcControl).ToList();
        // Where only its color tells the neutral, blue is taken.
        var isBlueTaken = wires.Any(w => w.Wire is { Circuit: Neutral or ExternallyPoweredNeutral, Number: "" } && StandardRules.ColorOf(w) == "BU");
        return
        [
            .. rules.Color(ProtectiveEarth, ["GNYE"], Siemens("13.2.2", "pages 161 and 190"), true, " In the USA and Canada green alone is right too. In a cable whose cores all have one color, marking the ends is enough."),
            .. rules.Color(Neutral, ["BU"], Siemens("13.2.3", "page 191"), true, " Light blue is recommended. In the USA and Canada it is white or grey.", reserved),
            .. rules.Issues(wires.Where(w => w.Wire.Circuit is not (ProtectiveEarth or Unspecified) && StandardRules.ColorOf(w) == "GNYE"), IssueSeverity.Error, Siemens("13.2.2", "page 190"),
                "green-yellow is only for protective conductors."),
            .. rules.Color(Power, ["BK"], usual, false, advice, reserved, false),
            .. rules.Color(AcControl, ["RD"], usual, false, advice, reserved, false),
            .. rules.Color(DcControl, ["BU"], usual, false, advice, reserved, false),
            .. rules.Color(DcGrounded, ["BU", "BK"], usual, false, " Black is for power." + advice, reserved, false),
            .. rules.Color(ExternallyPowered, ["OG"], usual, false, advice, reserved, false),
            .. rules.Color(ExternallyPoweredDc, ["OG"], usual, false, advice, reserved, false),
            .. rules.Color(ExternallyPoweredNeutral, ["BU", "OG"], usual, false, advice, reserved, false),
            .. isBlueTaken ? rules.Issues(wires.Where(w => w.Wire.Circuit is not (Neutral or ExternallyPoweredNeutral) && StandardRules.ColorOf(w) == "BU"), IssueSeverity.Warning, Siemens("13.2.3", "page 191"),
                "blue may not be used for other wires where only its color identifies the neutral. Give the neutral wires a number, or change the color.") : [],

            .. rules.Issues(wires.Where(w => w.Wire.Circuit == Power && Mm2(w) < 0.75), IssueSeverity.Warning, Idec("12.2 and table 5"), "power wires should be 0.75 mm² or larger inside an enclosure."),
            .. rules.Issues(controls.Where(w => Mm2(w) < 0.2), IssueSeverity.Warning, Idec("12.2 and table 5"), "control wires should be 0.2 mm² or larger. Only data cables may go down to 0.08 mm²."),
            // Neutrals and such can belong to a power or a control circuit. Below the least size of both they are wrong in either.
            .. rules.Issues(wires.Where(w => w.Wire.Circuit is not (Power or AcControl or DcControl or Unspecified) && Mm2(w) < 0.2), IssueSeverity.Warning, Idec("12.2 and table 5"),
                "no wire should be smaller than 0.2 mm², and 0.75 mm² in a power circuit. Only data cables may go down to 0.08 mm²."),
            .. Loads(rules), .. Protection(rules), .. Protective(rules, index), .. Shared(rules, index),

            .. rules.Issues(wires.Where(w => w.Wire is { Circuit: AcControl, Voltage: > 277 }), IssueSeverity.Warning, Idec("9.1.2"), "AC control circuits should have at most 230 V at 50 Hz and 277 V at 60 Hz. In the USA the most is 120 V."),
            .. rules.Issues(wires.Where(w => w.Wire is { Circuit: AcControl, Voltage: > 230 and <= 277 }), IssueSeverity.Info, Idec("9.1.2"), "AC control circuits should have more than 230 V only at 60 Hz. In the USA the most is 120 V."),
            .. rules.Issues(wires.Where(w => w.Wire is { Circuit: DcControl, Voltage: > 220 }), IssueSeverity.Warning, Idec("9.1.2"), "DC control circuits should have at most 220 V."),
            // A color can identify these.
            .. rules.Issues(wires.Where(w => w.Wire.Number == "" && !(w.Wire.Circuit == ProtectiveEarth && StandardRules.ColorOf(w) == "GNYE") && !(w.Wire.Circuit == Neutral && StandardRules.ColorOf(w) == "BU")),
                IssueSeverity.Warning, Siemens("13.2.1", "page 189"), "each wire has to be identifiable at its ends as in the diagram, by number, letters or color."),
            .. rules.Unknown(isMetric: true), rules.Limits(WiringStandards.Iec60204.NotChecked),
        ];
    }

    /// <summary>Wires to a motor or heater have to carry its current. The standard asks for no 125%.</summary>
    private static IEnumerable<ProjectIssue> Loads(StandardRules rules) =>
        from load in rules.LoadWires()
        from issue in Carry(rules, load.Wires, load.Amperes, Power6, IssueSeverity.Error, $"{load.Load.Tag} takes {load.Amperes:0.##} A", Siemens("12.4 and table 6", "page 140"))
        select issue;

    /// <summary>Control wires behind a fuse or breaker, as far as the next device, against its rating.</summary>
    private static IEnumerable<ProjectIssue> Protection(StandardRules rules) =>
        from device in rules.ProtectedWires()
        from issue in Carry(rules, device.Wires, device.Amperes, Control6, IssueSeverity.Warning, $"{device.Device.Tag} protects at {device.Amperes:0.##} A", Siemens("7.2.4 and table 6", "pages 140, 148 and 153"))
        select issue;

    private static IEnumerable<ProjectIssue> Carry(StandardRules rules, IEnumerable<PlacedWire> wires, double needed, Dictionary<double, (double InDuct, double Most)> table, IssueSeverity severity, string why, StandardRules.Clause clause)
    {
        foreach (var size in wires.Where(w => Mm2(w) is not null).GroupBy(w => w.Wire.Size!.Value))
        {
            if (!table.TryGetValue(size.Key.Value, out var carries))
            {
                // Below the least size another rule speaks.
                if (size.Key.Value >= table.Keys.Min())
                    foreach (var issue in rules.Issues(size, IssueSeverity.Info, clause, $"current not checked, because the source has no value for {size.Key}.")) yield return issue;
                continue;
            }
            if (needed <= carries.InDuct) continue;
            var found = needed > carries.Most
                ? rules.Issues(size, severity, clause, $"{size.Key} carries at most {carries.Most:0.##} A at 40 °C, but {why}.")
                : rules.Issues(size, IssueSeverity.Warning, clause, $"{why}. {size.Key} carries {carries.InDuct:0.##} A in a wiring duct at 40 °C, and more only when laid openly.");
            foreach (var issue in found) yield return issue;
        }
    }

    /// <summary>
    /// A protective conductor against the line conductors of the device it goes to. Between two devices the one that needs less decides: a motor's
    /// protective conductor starts at a drive with larger supply wires.
    /// </summary>
    private static IEnumerable<ProjectIssue> Protective(StandardRules rules, ProjectIndex index)
    {
        var lines = rules.Wires.Select(w => w.Placed).Where(w => w.Wire.Circuit is Power or AcControl && Mm2(w) is not null)
            .SelectMany(w => DevicesOf(w, index).Select(c => (Component: c, Size: Mm2(w)!.Value))).GroupBy(l => l.Component).ToDictionary(g => g.Key, g => g.Max(l => l.Size));
        return
            from w in rules.Wires.Select(w => w.Placed).Where(w => w.Wire.Circuit == ProtectiveEarth && Mm2(w) is not null)
            let found = DevicesOf(w, index).Where(lines.ContainsKey).Select(c => (Component: c, Line: lines[c])).OrderBy(l => ProtectiveFor(l.Line)).FirstOrDefault()
            where found.Component is not null && Mm2(w) < ProtectiveFor(found.Line)
            group w by (found.Component.Tag, found.Line) into same
            from issue in rules.Issues(same, IssueSeverity.Warning, Siemens("8.2.2 and table 1", "page 163"), $"a protective conductor for {same.Key.Line:0.##} mm² line conductors at {same.Key.Tag} needs "
                + $"{ProtectiveFor(same.Key.Line):0.##} mm². A calculation by IEC 60364-5-54, 543.1.2 may allow less.")
            select issue;
    }

    /// <summary>Terminal blocks are left out: they serve many circuits, and have a clamp for each wire.</summary>
    private static IEnumerable<Component> DevicesOf(PlacedWire w, ProjectIndex index) => new[] { w.Wire.From, w.Wire.To }.Select(e => index.ComponentOf(w.Sheet, e.DeviceId))
        .OfType<Component>().Where(c => c.Definition.Kind != DeviceKind.TerminalBlock).Distinct();

    /// <summary>Several protective conductors on one terminal.</summary>
    private static IEnumerable<ProjectIssue> Shared(StandardRules rules, ProjectIndex index) =>
        from end in rules.Wires.Select(w => w.Placed).Where(w => w.Wire.Circuit == ProtectiveEarth)
            .SelectMany(w => new[] { w.Wire.From, w.Wire.To }.Select(e => (Wire: w, e.TerminalId, Component: index.ComponentOf(w.Sheet, e.DeviceId))))
        where end.Component is { Definition.Kind: not DeviceKind.TerminalBlock }
        group end.Wire by (end.Component, end.TerminalId) into terminal
        where terminal.Distinct().Count() > 1
        from issue in rules.Issues(terminal.Distinct(), IssueSeverity.Warning, Idec("13.1.1"), $"only one protective conductor may go to one terminal, here {terminal.Key.Component.Tag}:{terminal.Key.TerminalId}.")
        select issue;
}
