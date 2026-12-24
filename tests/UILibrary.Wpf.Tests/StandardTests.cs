using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Projects;

namespace UILibrary.Wpf.Tests;

public class StandardTests
{
    private static readonly DeviceLibrary Library = Gallery.DemoDevices.CreateLibrary();

    /// <summary>A project with one wire between two devices.</summary>
    private static WiringProject One(WiringStandard standard, Func<DiagramWire, DiagramWire> wire, string from = "fuse", string a = "2", string to = "lamp", string b = "X1", double? fromAmps = null, double? toAmps = null)
    {
        var project = new WiringProject(Library);
        var sheet = project.AddSheet("One");
        var (x, y) = (sheet.Document.AddDevice(Library.Find(from)!, new(200, 200)), sheet.Document.AddDevice(Library.Find(to)!, new(600, 500)));
        var id = sheet.Document.Connect(new(x.Id, a), new(y.Id, b)).Id;
        sheet.Document.UpdateWire(id, w => wire(w with { Number = "1" }));
        foreach (var (device, amps) in new[] { (x, fromAmps), (y, toAmps) })
            if (amps is not null) project.SetPart($"{sheet.Id}/{device.Id}", new PartInfo { RatedCurrent = amps });
        project.SetStandards([standard]);
        return project;
    }

    private static List<ProjectIssue> Found(WiringProject project) =>
        [.. ProjectChecks.Run(project).Where(i => i.Area is "UL 508A" or "NFPA 79" or "IEC 60204-1" && !i.Message.StartsWith("Only wire colors", StringComparison.Ordinal))];

    private static WiringStandard[] NorthAmerican => [WiringStandards.Ul508A, WiringStandards.Nfpa79];
    private static WiringStandard Of(string id) => WiringStandards.Find(id)!;

    private static (IssueSeverity, string)? Only(WiringProject project) => Found(project) switch { [] => null, [var i] => (i.Severity, i.Reference?.Clause ?? ""), var many => throw new Exception(string.Join("\n", many)) };

    [Fact]
    public void Nothing_is_compared_until_a_standard_is_chosen_and_then_the_limits_are_always_stated()
    {
        var project = One(WiringStandards.Ul508A, w => w with { Circuit = CircuitType.Power, Size = WireSize.Awg(14), ColorOverride = "BK" });
        Assert.Empty(Found(project));
        Assert.Contains(ProjectChecks.Run(project), i => i.Area == "UL 508A" && i.Message.Contains("Not checked"));
        project.SetStandards([]);
        Assert.DoesNotContain(ProjectChecks.Run(project), i => i.Area == "UL 508A");
    }

    [Theory]
    [InlineData("ul-508a")]
    [InlineData("nfpa-79")]
    [InlineData("iec-60204-1")]
    public void The_colors_of_a_standard_pass_its_own_checks(string id)
    {
        foreach (var circuit in CircuitTypes.All.Where(c => c.Type != CircuitType.Unspecified))
        {
            var project = One(Of(id), w => w with { Circuit = circuit.Type, Size = id == "iec-60204-1" ? WireSize.Mm2(1.5) : WireSize.Awg(14) });
            project.SetColors(Of(id).Colors!);
            Assert.Empty(Found(project));
        }
    }

    [Theory]
    [InlineData("nfpa-79", CircuitType.Power, "OG", IssueSeverity.Error, "13.2.4.1")]          // reserved
    [InlineData("nfpa-79", CircuitType.Power, "BN", IssueSeverity.Warning, "13.2.4.3")]        // others are possible
    [InlineData("nfpa-79", CircuitType.AcControl, "BK", IssueSeverity.Warning, "13.2.4.3")]
    [InlineData("nfpa-79", CircuitType.ExternallyPoweredDc, "OG", IssueSeverity.Error, "13.2.4.1")]
    [InlineData("nfpa-79", CircuitType.DcGrounded, "WH", IssueSeverity.Error, "13.2.3.2")]
    [InlineData("ul-508a", CircuitType.Power, "GN", IssueSeverity.Error, "17.3, 66.5 and 66.9.1")] // green is for grounding
    [InlineData("ul-508a", CircuitType.ProtectiveEarth, "BK", IssueSeverity.Error, "17.3, 66.5 and 66.9.1")]
    public void A_wrong_color_is_found_with_its_clause(string id, CircuitType circuit, string color, IssueSeverity severity, string clause)
    {
        var issue = Assert.Single(Found(One(Of(id), w => w with { Circuit = circuit, Size = WireSize.Awg(14), ColorOverride = color })));
        Assert.Equal((severity, clause), (issue.Severity, issue.Reference!.Clause));
        Assert.Contains(clause, issue.Source);
        Assert.Contains("Wire 1:", issue.Message);
        Assert.Single(issue.ItemIds!);
    }

    [Theory]
    [InlineData("ul-508a", CircuitType.AcControl, "BK")] // at line voltage
    [InlineData("ul-508a", CircuitType.ExternallyPowered, "YE")]
    [InlineData("nfpa-79", CircuitType.ProtectiveEarth, "GNYE")]
    [InlineData("nfpa-79", CircuitType.Neutral, "GY")]
    public void Other_colors_of_a_standard_are_right_too(string id, CircuitType circuit, string color) =>
        Assert.Null(Only(One(Of(id), w => w with { Circuit = circuit, Size = WireSize.Awg(14), ColorOverride = color })));

    [Fact]
    public void Small_power_wires_depend_on_the_load()
    {
        static DiagramWire Power(DiagramWire w, int awg) => w with { Circuit = CircuitType.Power, Size = WireSize.Awg(awg), ColorOverride = "BK" };
        foreach (var standard in NorthAmerican)
        {
            Assert.Equal(IssueSeverity.Error, Only(One(standard, w => Power(w, 20)))!.Value.Item1);
            Assert.Equal(IssueSeverity.Warning, Only(One(standard, w => Power(w, 16)))!.Value.Item1); // allowed under conditions
            Assert.Equal(IssueSeverity.Warning, Only(One(standard, w => Power(w, 16), to: "motor-3ph", b: "U", toAmps: 8))!.Value.Item1);
            Assert.Equal(IssueSeverity.Error, Only(One(standard, w => Power(w, 16), to: "motor-3ph", b: "U", toAmps: 8.1))!.Value.Item1);
            Assert.Equal(IssueSeverity.Error, Only(One(standard, w => Power(w, 18), to: "motor-3ph", b: "U", toAmps: 5.5))!.Value.Item1);
        }
    }

    [Theory]
    [InlineData("ul-508a", 14, 12, null)]                       // 15 A
    [InlineData("ul-508a", 14, 12.1, IssueSeverity.Error)]
    [InlineData("nfpa-79", 14, 12.1, IssueSeverity.Info)]       // 15 A at 60 °C, 20 A at 75 °C
    [InlineData("nfpa-79", 14, 16.1, IssueSeverity.Error)]
    [InlineData("ul-508a", 8, 40, IssueSeverity.Info)]          // 40 and 50 A
    [InlineData("ul-508a", 0, 120, null)]                       // 1/0 has only a value at 75 °C: 150 A
    [InlineData("ul-508a", 0, 121, IssueSeverity.Error)]
    public void Motor_wires_carry_125_percent(string id, int awg, double amps, IssueSeverity? expected) =>
        Assert.Equal(expected, Only(One(Of(id), w => w with { Circuit = CircuitType.Power, Size = WireSize.Awg(awg), ColorOverride = "BK" }, to: "motor-3ph", b: "U", toAmps: amps))?.Item1);

    [Theory]
    [InlineData("ul-508a", 18, 7, null)]
    [InlineData("ul-508a", 18, 10, "38.2")]
    [InlineData("nfpa-79", 16, 10, null)]
    [InlineData("nfpa-79", 16, 20, "7.2.4.2.1")] // the 2021 edition had an exception for 20 A; the 2024 edition removed it
    public void Control_wires_match_their_fuse(string id, int awg, double amps, string? clause) =>
        Assert.Equal(clause, Found(One(Of(id), w => w with { Circuit = CircuitType.DcControl, Size = WireSize.Awg(awg), ColorOverride = "BU" }, fromAmps: amps)).SingleOrDefault(i => i.Severity != IssueSeverity.Info)?.Reference!.Clause);

    [Fact]
    public void Thin_control_wires_are_only_for_electronics()
    {
        static DiagramWire Dc(DiagramWire w, int awg) => w with { Circuit = CircuitType.DcControl, Size = WireSize.Awg(awg), ColorOverride = "BU" };
        var controller = Library.Definitions.First(d => d.Kind == DeviceKind.Controller && d.Terminals.Any(t => t.Signal == SignalType.DigitalInput));
        var input = controller.Terminals.First(t => t.Signal == SignalType.DigitalInput).Id;
        foreach (var standard in NorthAmerican)
        {
            Assert.Equal(IssueSeverity.Error, Only(One(standard, w => Dc(w, 20)))!.Value.Item1);
            Assert.Null(Only(One(standard, w => Dc(w, 22), to: controller.Id, b: input)));
            Assert.Equal(IssueSeverity.Warning, Only(One(standard, w => Dc(w, 28), to: controller.Id, b: input))!.Value.Item1);
        }
    }

    [Fact]
    public void What_cannot_be_compared_is_said()
    {
        Assert.Contains("circuit type", Assert.Single(Found(One(WiringStandards.Ul508A, w => w with { Size = WireSize.Awg(14) }))).Message);
        var metric = Assert.Single(Found(One(WiringStandards.Ul508A, w => w with { Circuit = CircuitType.Power, ColorOverride = "BK", Size = WireSize.Mm2(0.5) })));
        Assert.Equal(IssueSeverity.Info, metric.Severity);
        Assert.Contains("mm²", metric.Message);
    }

    [Fact]
    public void Nfpa_79_limits_control_voltage_and_wants_every_wire_marked()
    {
        DiagramWire Ac(DiagramWire w, double volts) => w with { Circuit = CircuitType.AcControl, Size = WireSize.Awg(14), ColorOverride = "RD", Voltage = volts };
        Assert.Null(Only(One(WiringStandards.Nfpa79, w => Ac(w, 120))));
        Assert.Equal((IssueSeverity.Error, "9.1.2.1"), Only(One(WiringStandards.Nfpa79, w => Ac(w, 230))));
        Assert.Null(Only(One(WiringStandards.Ul508A, w => Ac(w, 230) with { Number = "" })));
        Assert.Equal((IssueSeverity.Warning, "13.2.1.1"), Only(One(WiringStandards.Nfpa79, w => Ac(w, 120) with { Number = "" })));
    }

    private static WiringProject Iec(CircuitType circuit, double mm2, string color, string to = "lamp", string b = "X1", double? fromAmps = null, double? toAmps = null, double? volts = null, string number = "1") =>
        One(WiringStandards.Iec60204, w => w with { Circuit = circuit, Size = WireSize.Mm2(mm2), ColorOverride = color, Voltage = volts, Number = number }, to: to, b: b, fromAmps: fromAmps, toAmps: toAmps);

    [Theory]
    [InlineData(CircuitType.ProtectiveEarth, "GN", IssueSeverity.Error, "13.2.2")] // only in North America
    [InlineData(CircuitType.Power, "GNYE", IssueSeverity.Error, "13.2.2")]
    [InlineData(CircuitType.Neutral, "GNYE", IssueSeverity.Error, "13.2.2")]
    [InlineData(CircuitType.Neutral, "WH", IssueSeverity.Error, "13.2.3")]
    [InlineData(CircuitType.Power, "BN", IssueSeverity.Warning, "13.2.4")]
    [InlineData(CircuitType.Power, "GN", IssueSeverity.Warning, "13.2.4")]         // green may be used
    [InlineData(CircuitType.AcControl, "BK", IssueSeverity.Warning, "13.2.4")]
    [InlineData(CircuitType.DcControl, "RD", IssueSeverity.Warning, "13.2.4")]
    [InlineData(CircuitType.ExternallyPowered, "YE", IssueSeverity.Warning, "13.2.4")]
    public void Iec_60204_has_colors_of_its_own(CircuitType circuit, string color, IssueSeverity severity, string clause) =>
        Assert.Equal((severity, clause), Only(Iec(circuit, 1.5, color)));

    [Theory]
    [InlineData(CircuitType.Power, 0.75, "BK", null)]
    [InlineData(CircuitType.Power, 0.5, "BK", IssueSeverity.Warning)]
    [InlineData(CircuitType.DcControl, 0.2, "BU", null)]
    [InlineData(CircuitType.DcControl, 0.14, "BU", IssueSeverity.Warning)]
    [InlineData(CircuitType.Neutral, 0.2, "BU", null)]
    [InlineData(CircuitType.Neutral, 0.14, "BU", IssueSeverity.Warning)]
    [InlineData(CircuitType.DcGrounded, 0.14, "BU", IssueSeverity.Warning)]
    public void Iec_60204_has_least_sizes_in_mm2(CircuitType circuit, double mm2, string color, IssueSeverity? expected) =>
        Assert.Equal(expected, Only(Iec(circuit, mm2, color))?.Item1);

    [Theory]
    [InlineData(2.5, 18.3, null)]                       // in a duct
    [InlineData(2.5, 18.4, IssueSeverity.Warning)]      // only laid openly
    [InlineData(2.5, 22.1, IssueSeverity.Error)]
    [InlineData(120, 240.1, IssueSeverity.Error)]
    [InlineData(150, 200, IssueSeverity.Info)]          // not in the source
    public void Iec_60204_motor_wires_carry_the_motor_current(double mm2, double amps, IssueSeverity? expected) =>
        Assert.Equal(expected, Only(Iec(CircuitType.Power, mm2, "BK", "motor-3ph", "U", toAmps: amps))?.Item1);

    [Theory]
    [InlineData(0.5, 6, null)]
    [InlineData(0.5, 10, IssueSeverity.Warning)]
    [InlineData(0.75, 9.5, null)]
    [InlineData(1, 10, null)]
    [InlineData(0.34, 2, IssueSeverity.Info)]
    public void Iec_60204_control_wires_match_their_fuse(double mm2, double amps, IssueSeverity? expected) =>
        Assert.Equal(expected, Only(Iec(CircuitType.DcControl, mm2, "BU", fromAmps: amps))?.Item1);

    [Theory]
    [InlineData(CircuitType.AcControl, "RD", 230, null)]
    [InlineData(CircuitType.AcControl, "RD", 240, IssueSeverity.Info)]
    [InlineData(CircuitType.AcControl, "RD", 278, IssueSeverity.Warning)]
    [InlineData(CircuitType.DcControl, "BU", 220, null)]
    [InlineData(CircuitType.DcControl, "BU", 221, IssueSeverity.Warning)]
    public void Iec_60204_advises_a_control_voltage(CircuitType circuit, string color, double volts, IssueSeverity? expected) =>
        Assert.Equal(expected, Only(Iec(circuit, 1, color, volts: volts))?.Item1);

    [Fact]
    public void Iec_60204_wires_are_identified_by_number_or_color()
    {
        Assert.Equal((IssueSeverity.Warning, "13.2.1"), Only(Iec(CircuitType.Power, 1.5, "BK", number: "")));
        Assert.Null(Only(Iec(CircuitType.ProtectiveEarth, 1.5, "GNYE", number: "")));
        // Blue is then the neutral's alone.
        var project = Iec(CircuitType.Neutral, 1.5, "BU", number: "");
        Assert.Null(Only(project));
        var document = project.Sheets[0].Document;
        var (fuse, lamp) = (document.AddDevice(Library.Find("fuse")!, new(1000, 200)), document.AddDevice(Library.Find("lamp")!, new(1000, 500)));
        document.UpdateWire(document.Connect(new(fuse.Id, "2"), new(lamp.Id, "X1")).Id, w => w with { Circuit = CircuitType.DcControl, Size = WireSize.Mm2(1), ColorOverride = "BU", Number = "2" });
        Assert.Contains("Wire 2:", Assert.Single(Found(project)).Message);
        document.UpdateWire(document.Wires[0].Id, w => w with { Number = "N" });
        Assert.Null(Only(project));
    }

    [Theory]
    [InlineData(1.5, 1.5)]
    [InlineData(16, 16)]
    [InlineData(25, 16)]
    [InlineData(35, 16)]
    [InlineData(70, 35)] // the example of the source
    public void Iec_60204_protective_conductors_follow_the_line_conductors(double line, double least)
    {
        Assert.Equal(least, Iec60204Rules.ProtectiveFor(line));
        foreach (var (size, isRight) in new[] { (least, true), (least * 0.9, false) })
        {
            var project = Iec(CircuitType.Power, line, "BK", "motor-3ph", "U");
            var document = project.Sheets[0].Document;
            var bar = document.AddDevice(Library.Definitions.First(d => d.Kind == DeviceKind.TerminalBlock && d.Terminals.Any(t => t.Signal == SignalType.Earth)), new(1000, 200));
            var motor = document.Devices.First(d => d.Definition.Id == "motor-3ph");
            var id = document.Connect(new(bar.Id, bar.Definition.Terminals.First(t => t.Signal == SignalType.Earth).Id), new(motor.Id, "PE")).Id;
            document.UpdateWire(id, w => w with { Circuit = CircuitType.ProtectiveEarth, Size = WireSize.Mm2(size), ColorOverride = "GNYE", Number = "PE" });
            Assert.Equal(isRight ? null : (IssueSeverity.Warning, "8.2.2 and table 1"), Only(project));
        }
    }

    [Fact]
    public void Iec_60204_allows_one_protective_conductor_to_a_terminal()
    {
        var project = new WiringProject(Library);
        project.SetStandards([WiringStandards.Iec60204]);
        var document = project.AddSheet("One").Document;
        var motors = Enumerable.Range(0, 3).Select(n => document.AddDevice(Library.Find("motor-3ph")!, new(200 + 300 * n, 300))).ToList();
        void Earth(int from, int to) => document.UpdateWire(document.Connect(new(motors[from].Id, "PE"), new(motors[to].Id, "PE")).Id, w => w with { Circuit = CircuitType.ProtectiveEarth, ColorOverride = "GNYE" });
        Earth(0, 1);
        Assert.Null(Only(project));
        Earth(1, 2);
        Assert.Equal((IssueSeverity.Warning, "13.1.1"), Only(project));
    }

    [Fact]
    public void Iec_60204_does_not_compare_AWG()
    {
        var issue = Assert.Single(Found(One(WiringStandards.Iec60204, w => w with { Circuit = CircuitType.Power, ColorOverride = "BK", Size = WireSize.Awg(20) })));
        Assert.Equal(IssueSeverity.Info, issue.Severity);
        Assert.Contains("does not convert AWG", issue.Message);
        Assert.Same(WiringStandards.Iec60204, WiringStandards.Find("iec-60204-1"));
    }

    [Fact]
    public void An_app_can_add_a_standard_of_its_own()
    {
        var own = new WiringStandard("shop", "Shop rules", "2026", index => [new(IssueSeverity.Warning, "Shop rules", $"{index.Components.Count} devices")]);
        Assert.Contains(ProjectChecks.Run(One(own, w => w)), i => i.Message == "2 devices");
    }

    [Fact]
    public void Striped_wires_are_drawn_in_both_colors() => Wpf.Run(window =>
    {
        foreach (var (code, ground, stripe) in new[] { ("WHBU", "WH", "BU"), ("OGBU", "OG", "BU"), ("GNYE", "GN", "YE") })
        {
            Assert.Equal((ground, stripe), WireColors.StripeOf(code));
            Assert.All(new[] { ground, stripe }, c => Assert.NotNull(window.TryFindResource("Ui.Brush.Wire." + c)));
        }
        var project = One(WiringStandards.Nfpa79, w => w with { Circuit = CircuitType.DcGrounded, ColorOverride = "WHBU" });
        var diagram = new UiWiringDiagram { Document = project.Sheets[0].Document };
        window.Content = diagram;
        Wpf.Settle();
        var copy = DiagramJson.Load(DiagramJson.Save(diagram.Document), Library);
        Assert.Equal((CircuitType.DcGrounded, "WHBU"), (copy.Wires[0].Circuit, copy.Wires[0].ColorOverride));
    });
}
