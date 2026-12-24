using UILibrary.Wpf.Diagrams;
using static UILibrary.Wpf.Diagrams.CircuitType;

namespace UILibrary.Wpf.Projects;

/// <summary>
/// Requirements of a standard that a drawing can be compared with. Switch it on with <see cref="WiringProject.SetStandards"/>. It covers a small part
/// of the standard: a project without findings does not comply because of that. Make one of your own from your copy of a standard.
/// </summary>
/// <param name="Id">Saved in project files, so keep it stable.</param>
/// <param name="Edition">The editions its requirements were taken from.</param>
/// <param name="Check">Finds what differs from the standard. It runs after every edit.</param>
public sealed record WiringStandard(string Id, string Name, string Edition, Func<ProjectIndex, IEnumerable<ProjectIssue>> Check)
{
    /// <summary>The colors it asks for. Null leaves the project's own.</summary>
    public WireColorProfile? Colors { get; init; }
    /// <summary>What it asks for that is not checked, in a sentence for the user.</summary>
    public string NotChecked { get; init; } = "";
}

/// <summary>
/// UL 508A, NFPA 79 and IEC 60204-1, as far as public documents quote them. The library's authors did not have the standards themselves: every requirement names
/// the clause and the document that quotes it, so that it can be compared with the edition that applies. See docs/standards.md.
/// </summary>
public static class WiringStandards
{
    private const string Rest = "short-circuit current rating, disconnecting means, branch circuit protection, grounding conductor size, spacings, temperature and bundling corrections, "
        + "component approvals, markings and documentation";

    private static WireColorProfile Colored(string name, string excepted) => new(name, new Dictionary<CircuitType, string>
    {
        [Power] = "BK", [AcControl] = "RD", [DcControl] = "BU", [Neutral] = "WH", [ProtectiveEarth] = "GN", [DcGrounded] = "WHBU",
        [ExternallyPowered] = "OG", [ExternallyPoweredDc] = excepted, [ExternallyPoweredNeutral] = "WHOG",
    });

    /// <summary>Industrial control panels. The rules of part 2 for industrial machinery, clause 66, are included.</summary>
    public static WiringStandard Ul508A { get; } = new("ul-508a", "UL 508A", "as quoted from February 2010", Ul508ARules.Check)
        { Colors = Colored("UL 508A", "OG"), NotChecked = Rest };

    /// <summary>Electrical equipment of industrial machinery.</summary>
    public static WiringStandard Nfpa79 { get; } = new("nfpa-79", "NFPA 79", "2024 where its reports show the text, otherwise as quoted from 2021 and 2012", Nfpa79Rules.Check)
        { Colors = Colored("NFPA 79", "OGBU"), NotChecked = Rest };

    /// <summary>
    /// Electrical equipment of machines, outside North America; EN 60204-1 in Europe. Its colors for neutral wires are not those of UL 508A and NFPA 79, and it
    /// gives sizes in mm², so a project cannot follow it and one of those in every point.
    /// </summary>
    public static WiringStandard Iec60204 { get; } = new("iec-60204-1", "IEC 60204-1", "edition 6.0 of 2016, as quoted", Iec60204Rules.Check)
    {
        Colors = new("IEC 60204-1", new Dictionary<CircuitType, string>
        {
            [Power] = "BK", [AcControl] = "RD", [DcControl] = "BU", [Neutral] = "BU", [ProtectiveEarth] = "GNYE", [DcGrounded] = "BU",
            [ExternallyPowered] = "OG", [ExternallyPoweredDc] = "OG", [ExternallyPoweredNeutral] = "BU",
        }),
        NotChecked = "short-circuit current rating, disconnecting means, protection of power circuits, overload protection of motors, transformers for control circuits, wiring outside the enclosure, "
            + "temperature and bundling corrections, voltage drop, stop and safety functions, EMC, markings, documentation and testing",
    };

    public static IReadOnlyList<WiringStandard> All { get; } = [Ul508A, Nfpa79, Iec60204];
    public static WiringStandard? Find(string id) => All.FirstOrDefault(s => s.Id == id);
}

/// <summary>What the rules of the standards share: they put the wires with one finding together, sheet by sheet.</summary>
internal sealed class StandardRules(ProjectIndex index, string standard)
{
    private const string Guide = "Siemens guide A5E02118900A, 08/2014, page ";

    /// <summary>Where a requirement stands, and the public document that quotes it.</summary>
    public sealed record Clause(string Number, string Edition, string QuotedIn);

    public static Clause FromGuide(string number, string edition, int page) => new(number, edition, Guide + page);

    /// <summary>All wires that belong to a circuit, with their potential.</summary>
    public IReadOnlyList<(PlacedWire Placed, Net Net)> Wires { get; } = [.. index.Nets.SelectMany(n => n.Wires.Where(w => !w.Wire.IsPipe).Select(w => (w, n)))];

    public static string ColorOf(PlacedWire w) => w.Sheet.Document.State.ColorOf(w.Wire);
    public static string NameOf(string color) => WireColors.All.First(c => c.Code == color).Name.ToLowerInvariant();
    private static string NameOf(CircuitType circuit) => CircuitTypes.All.First(c => c.Type == circuit).Name;

    public ProjectIssue Issue(IssueSeverity severity, Clause? clause, string message, string? sheet = null, IReadOnlyList<string>? items = null) => new(severity, standard, message, sheet, items)
    {
        Reference = clause is null ? null : new StandardReference(standard, clause.Edition, clause.Number),
        Source = clause is null ? "" : $"{standard}, {clause.Edition}, {clause.Number} ({clause.QuotedIn})",
    };

    /// <summary>One finding for the wires of each sheet: "Wires 101, 102: ...".</summary>
    public IEnumerable<ProjectIssue> Issues(IEnumerable<PlacedWire> wires, IssueSeverity severity, Clause? clause, string message) =>
        from w in wires
        group w by w.Sheet into sheet
        select Issue(severity, clause, $"{Names([.. sheet])}: {message}", sheet.Key.Id, [.. sheet.Select(w => w.Wire.Id)]);

    private static string Names(IReadOnlyList<PlacedWire> wires)
    {
        var numbers = wires.Select(w => w.Wire.Number).Where(n => n != "").Distinct().ToList();
        if (numbers.Count == 0) return wires.Count == 1 ? "A wire without a number" : $"{wires.Count} wires without a number";
        var text = (numbers.Count == 1 ? "Wire " : "Wires ") + string.Join(", ", numbers.Take(8));
        return numbers.Count > 8 ? $"{text} and {numbers.Count - 8} more" : text;
    }

    /// <summary>What has to be entered before a wire can be checked.</summary>
    public IEnumerable<ProjectIssue> Unknown(bool isMetric = false) =>
    [
        .. Issues(Wires.Select(w => w.Placed).Where(w => w.Wire.Circuit == Unspecified), IssueSeverity.Info, null, "not checked, because no circuit type is set."),
        .. Issues(Wires.Select(w => w.Placed).Where(w => w.Wire.Size is { } size && size.Unit == WireSizeUnit.SquareMillimeter != isMetric), IssueSeverity.Info, null, isMetric
            ? "size not checked. The standard gives sizes in mm², and the library does not convert AWG and kcmil."
            : "size not checked. The standard gives sizes in AWG and kcmil, and the library does not convert mm²."),
    ];

    /// <param name="allowed">The color to use first, then others that are also right.</param>
    /// <param name="reported">Colors that another rule reports.</param>
    /// <param name="isRequired">False where the standard lets other colors be used too.</param>
    /// <param name="isGreenReserved">Whether green is only for protective conductors.</param>
    public IEnumerable<ProjectIssue> Color(CircuitType circuit, string[] allowed, Clause clause, bool isRequired, string more = "", string[]? reported = null, bool isGreenReserved = true) =>
        from color in Wires.Select(w => w.Placed).Where(w => w.Wire.Circuit == circuit).GroupBy(ColorOf)
        where !allowed.Contains(color.Key) && reported?.Contains(color.Key) != true
        from issue in Issues(color, isRequired || isGreenReserved && color.Key is "GN" or "GNYE" ? IssueSeverity.Error : IssueSeverity.Warning, clause,
            $"{NameOf(circuit)} in {NameOf(color.Key)}. The standard gives {string.Join(" or ", allowed.Select(NameOf))}.{more}")
        select issue;

    /// <summary>Whether a wire is smaller than a gauge. A size in mm² is never compared.</summary>
    public static bool IsSmaller(PlacedWire w, int gauge) => w.Wire.Size is { Unit: WireSizeUnit.Awg } size && size.Value > gauge;
    public static bool IsAwg(PlacedWire w, params int[] gauges) => w.Wire.Size is { Unit: WireSizeUnit.Awg } size && gauges.Any(g => g == size.Value);

    /// <summary>Whether a potential goes to a controller or the electronics of a drive, where smaller wires are allowed.</summary>
    public static bool IsElectronic(Net net) => net.Ends.Any(e => e.Component.Definition.Kind == DeviceKind.Controller
        || e.Component.Definition.Kind == DeviceKind.Drive && e.Terminal.Signal is not (SignalType.Mains or SignalType.Motor or SignalType.Relay or SignalType.DcLink));

    /// <summary>Power wires of 16 and 18 AWG, which both standards allow up to a current, and smaller ones.</summary>
    public IEnumerable<ProjectIssue> SmallPower(Clause least, Clause exception)
    {
        var power = Wires.Where(w => w.Placed.Wire.Circuit == Power).ToList();
        foreach (var issue in Issues(power.Select(w => w.Placed).Where(w => IsSmaller(w, 14) && !IsAwg(w, 16, 18)), IssueSeverity.Error, least, "power wires smaller than 14 AWG.")) yield return issue;
        foreach (var (gauge, motor, slow, other, fuse) in new[] { (16, 8.0, 5.5, 8.0, 10), (18, 5.0, 3.5, 5.6, 7) })
        {
            var found = power.Where(w => IsAwg(w.Placed, gauge)).ToLookup(w => CurrentOf(w.Net) is { } a && a.Amperes > (a.IsMotor ? motor : other));
            foreach (var issue in Issues(found[true].Select(w => w.Placed), IssueSeverity.Error, exception, $"{gauge} AWG is too small for the current entered: up to {motor} A for a motor, {other} A for other loads."))
                yield return issue;
            foreach (var issue in Issues(found[false].Select(w => w.Placed), IssueSeverity.Warning, exception,
                $"{gauge} AWG power wires are allowed only under conditions: a motor up to {motor} A with class 10 or {slow} A with class 20 overload protection, or another load up to {other} A "
                + $"behind at most {fuse} A; and fuses of class CC, J or T, or a device marked for {gauge} AWG."))
                yield return issue;
        }
    }

    private static bool IsMotor(Component c) => c.Definition.Kind == DeviceKind.Compressor || c.Definition is { Kind: DeviceKind.Load, TagPrefix: "M" };
    private static bool IsHeater(Component c) => c.Definition is { Kind: DeviceKind.Load, TagPrefix: "E" };

    private (double Amperes, bool IsMotor)? CurrentOf(Net net) => net.Ends.Where(e => e.Component.Definition.Kind is DeviceKind.Load or DeviceKind.Compressor)
        .Select(e => (index.PartOf(e.Component).RatedCurrent ?? 0, IsMotor(e.Component))).OrderDescending().FirstOrDefault() is { Item1: > 0 } found ? found : null;

    /// <summary>The motors and heaters with a current, and their power wires as far as the next device.</summary>
    public IEnumerable<(Component Load, double Amperes, IReadOnlyList<PlacedWire> Wires)> LoadWires() =>
        from load in index.Components
        where IsMotor(load) || IsHeater(load)
        let amperes = index.PartOf(load).RatedCurrent
        where amperes is not null
        select (load, amperes.Value, (IReadOnlyList<PlacedWire>)[.. load.Places.SelectMany(p => p.Device.Definition.Terminals).DistinctBy(t => t.Id)
            .SelectMany(t => index.NetOf(load, t.Id).Wires).Where(w => w.Wire.Circuit == Power).Distinct()]);

    /// <summary>The fuses and breakers with a rating, and the control wires behind them as far as the next device.</summary>
    public IEnumerable<(Component Device, double Amperes, IReadOnlyList<PlacedWire> Wires)> ProtectedWires() =>
        from device in index.Components
        where IsOvercurrentDevice(device.Definition)
        let rating = index.PartOf(device).RatedCurrent
        where rating is not null
        select (device, rating.Value, (IReadOnlyList<PlacedWire>)[.. LoadSide.Where(t => device.Definition.FindTerminal(t) is not null)
            .SelectMany(t => index.NetOf(device, t).Wires).Where(w => w.Wire.Circuit is AcControl or DcControl).Distinct()]);

    /// <summary>Wires to a motor or heater have to carry 125% of its current. A wire that also feeds something else has to carry more; that is not worked out.</summary>
    public IEnumerable<ProjectIssue> Loads(Clause clause, Func<WireSize, (double? At60, double? At75)> ampacity)
    {
        foreach (var (load, amperes, all) in LoadWires())
        {
            var needed = amperes * 1.25;
            var wires = all.Where(w => w.Wire.Size is { Unit: not WireSizeUnit.SquareMillimeter } && !IsAwg(w, 16, 18) && !IsSmaller(w, 18));
            foreach (var issue in Carry(wires, needed, ampacity, clause, IssueSeverity.Error, $"125% of the {amperes:0.##} A of {load.Tag} is {needed:0.##} A", "")) yield return issue;
        }
    }

    private static readonly string[] LoadSide = ["2", "4", "6", "8"];
    private static bool IsOvercurrentDevice(DeviceDefinition d) => d.Category == "Circuit breakers" || d.Id is "fuse" || d.Id.StartsWith("fuse-") || d.Id.StartsWith("breaker-") || FuseHolders.All.Contains(d);

    /// <summary>Control wires behind a fuse or breaker, as far as the next device, against its rating.</summary>
    public IEnumerable<ProjectIssue> Protection(Clause clause, Func<WireSize, (double? At60, double? At75)> ampacity, string more)
    {
        foreach (var (device, rating, wires) in ProtectedWires())
        {
            foreach (var issue in Carry(wires, rating, ampacity, clause, IssueSeverity.Warning, $"{device.Tag} protects at {rating:0.##} A", more)) yield return issue;
        }
    }

    private IEnumerable<ProjectIssue> Carry(IEnumerable<PlacedWire> wires, double needed, Func<WireSize, (double? At60, double? At75)> ampacity, Clause clause, IssueSeverity severity, string why, string more)
    {
        foreach (var size in wires.Where(w => w.Wire.Size is not null).GroupBy(w => w.Wire.Size!.Value))
        {
            var (at60, at75) = ampacity(size.Key);
            if (at75 is not { } most || needed <= (at60 ?? most)) continue;
            var found = needed > most ? Issues(size, severity, clause, $"{size.Key} carries {most:0.##} A, but {why}.{more}")
                : Issues(size, IssueSeverity.Info, clause, $"{why}. {size.Key} carries that only when the terminals at both ends are rated for 75 °C; at 60 °C it is {(at60 is { } a ? $"{a:0.##} A" : "not given")}.");
            foreach (var issue in found) yield return issue;
        }
    }

    /// <summary>Always there, so that an otherwise empty list is not mistaken for compliance.</summary>
    public ProjectIssue Limits(string notChecked) => Issue(IssueSeverity.Info, null, $"Only wire colors, sizes and marks are compared with {standard}. Not checked: {notChecked}.");
}

/// <summary>Ampacities of copper by size, at 60 and 75 °C.</summary>
internal static class Ampacities
{
    // UL 508A table 28.1, Siemens guide pages 223 and 224.
    private static readonly Dictionary<WireSize, (double?, double?)> Ul = new()
    {
        [WireSize.Awg(14)] = (15, 15), [WireSize.Awg(12)] = (20, 20), [WireSize.Awg(10)] = (30, 30), [WireSize.Awg(8)] = (40, 50), [WireSize.Awg(6)] = (55, 65),
        [WireSize.Awg(4)] = (70, 85), [WireSize.Awg(3)] = (85, 100), [WireSize.Awg(2)] = (95, 115), [WireSize.Awg(1)] = (110, 130), [WireSize.Awg(0)] = (null, 150),
        [WireSize.Awg(-1)] = (null, 175), [WireSize.Awg(-2)] = (null, 200), [WireSize.Awg(-3)] = (null, 230), [WireSize.Kcmil(250)] = (null, 255), [WireSize.Kcmil(300)] = (null, 285),
        [WireSize.Kcmil(350)] = (null, 310), [WireSize.Kcmil(400)] = (null, 335), [WireSize.Kcmil(500)] = (null, 380), [WireSize.Kcmil(600)] = (null, 420), [WireSize.Kcmil(700)] = (null, 460),
        [WireSize.Kcmil(750)] = (null, 475), [WireSize.Kcmil(800)] = (null, 490), [WireSize.Kcmil(900)] = (null, 520), [WireSize.Kcmil(1000)] = (null, 545),
    };

    // UL 508A table 38.1, page 225: control circuits of 10 A and less. It has one column.
    private static readonly Dictionary<int, double> UlControl = new() { [16] = 10, [18] = 7, [20] = 5, [22] = 3, [24] = 2, [26] = 1, [28] = 0.8, [30] = 0.5 };

    // NFPA 79 table 12.5.1 with the changes for 2021: first revision 38-NFPA 79-2019, page 45.
    private static readonly Dictionary<WireSize, (double?, double?)> Nfpa = new()
    {
        [WireSize.Awg(30)] = (null, 0.5), [WireSize.Awg(28)] = (null, 0.8), [WireSize.Awg(26)] = (null, 1), [WireSize.Awg(24)] = (2, 2), [WireSize.Awg(22)] = (3, 3), [WireSize.Awg(20)] = (5, 5),
        [WireSize.Awg(18)] = (7, 7), [WireSize.Awg(16)] = (10, 10), [WireSize.Awg(14)] = (15, 20), [WireSize.Awg(12)] = (20, 25), [WireSize.Awg(10)] = (30, 35), [WireSize.Awg(8)] = (40, 50),
        [WireSize.Awg(6)] = (55, 65), [WireSize.Awg(4)] = (70, 85), [WireSize.Awg(3)] = (85, 100), [WireSize.Awg(2)] = (95, 115), [WireSize.Awg(1)] = (110, 130), [WireSize.Awg(0)] = (125, 150),
        [WireSize.Awg(-1)] = (145, 175), [WireSize.Awg(-2)] = (165, 200), [WireSize.Awg(-3)] = (195, 230), [WireSize.Kcmil(250)] = (215, 255), [WireSize.Kcmil(300)] = (240, 285),
        [WireSize.Kcmil(350)] = (260, 310), [WireSize.Kcmil(400)] = (280, 335), [WireSize.Kcmil(500)] = (320, 380), [WireSize.Kcmil(600)] = (355, 420), [WireSize.Kcmil(700)] = (385, 460),
        [WireSize.Kcmil(750)] = (400, 475), [WireSize.Kcmil(800)] = (410, 490), [WireSize.Kcmil(900)] = (435, 520), [WireSize.Kcmil(1000)] = (455, 545),
    };

    public static (double? At60, double? At75) OfUl(WireSize size) => Ul.GetValueOrDefault(size);
    public static (double? At60, double? At75) OfUlControl(WireSize size) => size.Unit == WireSizeUnit.Awg && UlControl.TryGetValue((int)size.Value, out var a) ? (a, a) : OfUl(size);
    public static (double? At60, double? At75) OfNfpa(WireSize size) => Nfpa.GetValueOrDefault(size);
}

internal static class Ul508ARules
{
    private const string Edition = "February 2010";
    private static StandardRules.Clause At(string number, int page) => StandardRules.FromGuide(number, Edition, page);

    public static IEnumerable<ProjectIssue> Check(ProjectIndex index)
    {
        var rules = new StandardRules(index, "UL 508A");
        var colors = At("17.3, 66.5 and 66.9.1", 234);
        const string machinery = " For machinery panels.";
        var controls = rules.Wires.Where(w => w.Placed.Wire.Circuit is AcControl or DcControl).ToList();
        return
        [
            .. rules.Color(ProtectiveEarth, ["GN", "GNYE"], colors, true),
            .. rules.Color(Neutral, ["WH", "GY"], colors, true, " Three white stripes are right too."),
            .. rules.Color(Power, ["BK"], colors, false, machinery),
            .. rules.Color(AcControl, ["RD", "BK"], colors, false, " Black is only for control at line voltage." + machinery),
            .. rules.Color(DcControl, ["BU"], colors, false, machinery),
            .. rules.Color(DcGrounded, ["WHBU"], colors, false, machinery),
            .. rules.Color(ExternallyPowered, ["OG", "YE"], colors, false, machinery),
            .. rules.Color(ExternallyPoweredDc, ["OG", "YE", "OGBU"], colors, false, machinery),
            .. rules.Color(ExternallyPoweredNeutral, ["WHOG"], colors, false, " White with yellow stripes is right too." + machinery),
            .. rules.SmallPower(At("29.6 and 66.5.4", 222), At("table 66.2", 222)),
            .. rules.Issues(controls.Where(w => StandardRules.IsSmaller(w.Placed, 18) && !StandardRules.IsElectronic(w.Net)).Select(w => w.Placed), IssueSeverity.Error, At("66.9.2 and table 38.1", 225),
                "control wires smaller than 18 AWG are only for programmable inputs and outputs and for devices without moving parts."),
            .. rules.Issues(controls.Where(w => StandardRules.IsAwg(w.Placed, 28, 30) && StandardRules.IsElectronic(w.Net)).Select(w => w.Placed), IssueSeverity.Warning, At("table 38.1", 225),
                "28 and 30 AWG are allowed only inside a jacketed cable."),
            .. rules.Protection(At("38.2", 225), Ampacities.OfUlControl, ""),
            .. rules.Loads(At("66.5.5 and table 28.1", 225), Ampacities.OfUl),
            .. rules.Issues(rules.Wires.Select(w => w.Placed).Where(w => w.Wire is { Circuit: Power, Number: "" }), IssueSeverity.Warning, At("66.5.2", 234),
                "a power wire needs a mark at its ends that agrees with the diagram."),
            .. rules.Unknown(), rules.Limits(WiringStandards.Ul508A.NotChecked),
        ];
    }
}

internal static class Nfpa79Rules
{
    private static StandardRules.Clause At(string number, int page) => StandardRules.FromGuide(number, "2012", page);
    private static StandardRules.Clause Report(string number, string edition, string revision, int page) => new(number, edition, $"NFPA {revision}, page {page}");

    public static IEnumerable<ProjectIssue> Check(ProjectIndex index)
    {
        var rules = new StandardRules(index, "NFPA 79");
        var usual = Report("13.2.4.3", "2021", "public input 7-NFPA 79-2021", 130);
        var grounded = Report("13.2.3.2", "2024", "first revision 68-NFPA 79-2022", 87);
        var live = Report("13.2.4.1", "2024", "second revision 12-NFPA 79-2023", 26);
        string[] orange = ["OG", "OGBU"];
        const string others = " Clause 13.2.4.4 lets other colors identify a wire.";
        var controls = rules.Wires.Where(w => w.Placed.Wire.Circuit is AcControl or DcControl).ToList();
        return
        [
            .. rules.Color(ProtectiveEarth, ["GN", "GNYE"], At("13.2", 234), true),
            .. rules.Color(Neutral, ["WH", "GY"], Report("13.2.3.1", "2021", "public input 4-NFPA 79-2021", 126), true, " Three white stripes are right too."),
            .. rules.Color(DcGrounded, ["WHBU"], grounded, true),
            .. rules.Color(ExternallyPoweredNeutral, ["WHOG"], grounded, true),
            .. rules.Color(ExternallyPowered, ["OG"], live, true),
            .. rules.Color(ExternallyPoweredDc, ["OGBU"], live, true),
            .. rules.Issues(rules.Wires.Select(w => w.Placed).Where(w => orange.Contains(StandardRules.ColorOf(w)) && w.Wire.Circuit is (Power or AcControl or DcControl)), IssueSeverity.Error, live, "orange is reserved for wires that stay live when the disconnect is off."),
            .. rules.Color(Power, ["BK"], usual, false, others, orange),
            .. rules.Color(AcControl, ["RD"], usual, false, others, orange),
            .. rules.Color(DcControl, ["BU"], usual, false, others, orange),
            .. rules.SmallPower(At("12.6.1", 228), Report("12.6.1.1 and 12.6.1.2", "2024", "second revisions 9 and 10-NFPA 79-2023", 21)),
            .. rules.Issues(controls.Where(w => StandardRules.IsSmaller(w.Placed, 18) && !StandardRules.IsElectronic(w.Net)).Select(w => w.Placed), IssueSeverity.Error, At("12.6.2 to 12.6.4", 232),
                "control wires smaller than 18 AWG are only for electronic inputs, outputs and control devices."),
            .. rules.Issues(controls.Where(w => StandardRules.IsAwg(w.Placed, 18) && !StandardRules.IsElectronic(w.Net)).Select(w => w.Placed), IssueSeverity.Info, At("12.6.2 and 12.6.3", 232),
                "18 AWG control wires need 16 AWG where they run in a raceway. The guide gives 18 AWG for jacketed cable, and names enclosures and operating stations with it."),
            .. rules.Issues(controls.Where(w => StandardRules.IsSmaller(w.Placed, 24) && StandardRules.IsElectronic(w.Net)).Select(w => w.Placed), IssueSeverity.Warning, At("12.6.4", 232),
                "wires smaller than 24 AWG are allowed only in special cases, such as inside a jacketed cable."),
            .. rules.Issues(rules.Wires.Select(w => w.Placed).Where(w => w.Wire.Circuit == ProtectiveEarth && StandardRules.IsSmaller(w, 16)), IssueSeverity.Warning,
                Report("table 8.2.2.4", "2024", "first revision 62-NFPA 79-2022", 67), "a grounding wire smaller than 16 AWG is allowed only where the wires that supply the equipment are that small too."),
            .. rules.Protection(Report("7.2.4.2.1", "2024", "first revision 72-NFPA 79-2022", 51), Ampacities.OfNfpa, " Clauses 7.2.4.2.2 to 7.2.4.2.6 have exceptions for motor circuits and transformers."),
            .. rules.Loads(new("12.5 and table 12.5.1", "2021", "NFPA first revision 38-NFPA 79-2019, page 45; Siemens guide, page 227"), Ampacities.OfNfpa),
            .. rules.Issues(rules.Wires.Select(w => w.Placed).Where(w => w.Wire is { Circuit: AcControl, Voltage: > 120 }), IssueSeverity.Error, At("9.1.2.1", 144), "AC control circuits may have at most 120 V."),
            .. rules.Issues(rules.Wires.Select(w => w.Placed).Where(w => w.Wire is { Circuit: DcControl, Voltage: > 250 }), IssueSeverity.Error, At("9.1.2.2", 144), "DC control circuits may have at most 250 V."),
            .. rules.Issues(rules.Wires.Select(w => w.Placed).Where(w => w.Wire.Number == ""), IssueSeverity.Warning, At("13.2.1.1", 234), "a wire needs a mark at its ends that agrees with the diagram."),
            .. rules.Unknown(), rules.Limits(WiringStandards.Nfpa79.NotChecked),
        ];
    }
}
