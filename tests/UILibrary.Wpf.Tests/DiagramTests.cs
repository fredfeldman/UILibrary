using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using UILibrary.Wpf.Diagrams;

namespace UILibrary.Wpf.Tests;

public class DiagramTests
{
    private static readonly DeviceLibrary Library = Gallery.DemoDevices.CreateLibrary();

    private static DeviceDefinition Def(string id) => Library.Find(id) ?? throw new ArgumentException(id);

    private static (WiringDocument Document, DiagramDevice A, DiagramDevice B, DiagramWire Wire) TwoContacts()
    {
        var document = new WiringDocument();
        var a = document.AddDevice(Def("contact-no"), new Point(0, 0));
        var b = document.AddDevice(Def("contact-no"), new Point(200, 200));
        return (document, a, b, document.Connect(new(a.Id, "14"), new(b.Id, "13")));
    }

    // ---- Snapping ----

    [Fact]
    public void Devices_snap_to_the_grid_when_added_and_moved()
    {
        var document = new WiringDocument();
        var device = document.AddDevice(Def("lamp"), new Point(14, -16));
        Assert.Equal(new Point(10, -20), device.Position);
        document.MoveDevices([device.Id], new Vector(7, 4));
        Assert.Equal(new Point(20, -20), document.Devices[0].Position);

        document.SnapToGrid = false;
        document.MoveDevices([device.Id], new Vector(3, 4));
        Assert.Equal(new Point(23, -16), document.Devices[0].Position);
    }

    [Fact]
    public void Every_library_terminal_is_on_the_grid_and_on_its_own_spot()
    {
        foreach (var definition in Library.Definitions)
        {
            var spots = definition.Terminals.Select(definition.PositionOf).ToList();
            Assert.All(spots, p => Assert.True(p.X % 10 == 0 && p.Y % 10 == 0, $"{definition.Id} {p}"));
            Assert.Equal(spots.Count, spots.Distinct().Count());
            if (definition.Symbol is { } symbol) Assert.True(new Rect(definition.Size).Contains(Geometry.Parse(symbol).Bounds), definition.Id);
        }
    }

    [Fact]
    public void A_copy_of_a_definition_gets_its_own_layout()
    {
        var definition = Def("demo-supply");
        Assert.Equal(180, definition.Size.Height);
        Assert.Equal(300, (definition with { Height = 300 }).Size.Height);
    }

    // ---- Routing ----

    private static void AssertRouted(DiagramState state, Dictionary<string, Point[]> routes)
    {
        foreach (var wire in state.Wires)
        {
            var route = routes[wire.Id];
            Point At(TerminalRef end) => state.FindDevice(end.DeviceId)!.PositionOf(state.FindTerminal(end)!);
            Assert.Equal(At(wire.From), route[0]);
            Assert.Equal(At(wire.To), route[^1]);
            for (var i = 1; i < route.Length; i++)
            {
                Assert.True(route[i].X == route[i - 1].X || route[i].Y == route[i - 1].Y, "right angles only");
                foreach (var device in state.Devices)
                {
                    var inside = Rect.Inflate(device.Bounds, -1, -1);
                    Assert.False(inside.IntersectsWith(new Rect(route[i - 1], route[i])), $"{wire.Id} crosses {device.Tag}");
                }
            }
        }
    }

    [Fact]
    public void Wires_run_at_right_angles_and_go_around_devices()
    {
        var (document, _, _, wire) = TwoContacts();
        AssertRouted(document.State, WireRouter.Route(document.State));
        // A controller across the direct way.
        document.AddDevice(Def("demo-controller"), new Point(-200, 90));
        document.MoveDevices(["d2"], new Vector(0, 200));
        AssertRouted(document.State, WireRouter.Route(document.State));
        Assert.True(WireRouter.Route(document.State)[wire.Id].Length > 3);
    }

    [Fact]
    public void Routes_follow_moved_devices_on_and_off_the_grid()
    {
        var (document, _, b, _) = TwoContacts();
        document.MoveDevices([b.Id], new Vector(-300, 60));
        AssertRouted(document.State, WireRouter.Route(document.State));
        document.SnapToGrid = false;
        foreach (var delta in new Vector[] { new(3.3, 4.7), new(-8.1, 1.2), new(151.9, -333.3) })
        {
            document.MoveDevices([b.Id], delta);
            AssertRouted(document.State, WireRouter.Route(document.State));
        }
    }

    [Fact]
    public void Parallel_wires_do_not_share_a_line()
    {
        var document = new WiringDocument();
        var a = document.AddDevice(Def("terminal-strip-10"), new Point(0, 0));
        var b = document.AddDevice(Def("terminal-strip-10"), new Point(400, 300));
        for (var n = 1; n <= 10; n++) document.Connect(new(a.Id, $"{n}b"), new(b.Id, $"{n}a"));
        var routes = WireRouter.Route(document.State);
        AssertRouted(document.State, routes);

        var edges = new HashSet<(Point, Point)>();
        foreach (var route in routes.Values)
            for (var i = 1; i < route.Length; i++)
            {
                var step = route[i] - route[i - 1];
                var count = (int)Math.Round(step.Length / 10);
                for (var k = 0; k < count; k++)
                {
                    Point p = route[i - 1] + step * k / count, q = route[i - 1] + step * (k + 1) / count;
                    Assert.True(edges.Add(p.X + p.Y < q.X + q.Y ? (p, q) : (q, p)), $"shared at {p}");
                }
            }
    }

    // ---- Wires ----

    [Fact]
    public void A_wire_gets_the_next_number_or_that_of_its_potential()
    {
        var (document, a, b, wire) = TwoContacts();
        Assert.Equal("1", wire.Number);
        var c = document.AddDevice(Def("lamp"), new Point(400, 0));
        Assert.Equal("1", document.Connect(new(b.Id, "13"), new(c.Id, "X1")).Number);
        Assert.Equal("2", document.Connect(new(b.Id, "14"), new(c.Id, "X2")).Number);

        document.UpdateWire(wire.Id, w => w with { Number = "24V", ColorOverride = "BU", Size = WireSize.Mm2(2.5) });
        Assert.Equal(("24V", "BU", WireSize.Mm2(2.5)), (document.Wires[0].Number, document.Wires[0].ColorOverride, document.Wires[0].Size));
        Assert.Throws<ArgumentException>(() => document.UpdateWire(wire.Id, w => w with { ColorOverride = "Blue" }));
        Assert.Throws<ArgumentException>(() => document.UpdateWire(wire.Id, w => w with { Size = default(WireSize) }));
        Assert.Throws<ArgumentException>(() => document.UpdateWire(wire.Id, w => w with { Voltage = double.NaN }));
        Assert.Equal("BU", document.Wires[0].ColorOverride);
    }

    [Fact]
    public void Impossible_connections_are_refused()
    {
        var (document, a, b, _) = TwoContacts();
        Assert.NotNull(document.WhyNotConnect(new(b.Id, "13"), new(a.Id, "14"))); // same wire, other way round
        Assert.NotNull(document.WhyNotConnect(new(a.Id, "13"), new(a.Id, "13")));
        Assert.NotNull(document.WhyNotConnect(new(a.Id, "13"), new(a.Id, "99")));
        var controller = document.AddDevice(Def("demo-controller"), new Point(0, 500));
        Assert.NotNull(document.WhyNotConnect(new(a.Id, "13"), new(controller.Id, "BUS-R")));
        Assert.Throws<InvalidOperationException>(() => document.Connect(new(a.Id, "13"), new(controller.Id, "BUS-R")));
    }

    [Fact]
    public void Color_follows_the_profile_unless_the_wire_overrides_it()
    {
        var (document, _, b, wire) = TwoContacts();
        Assert.Equal("BK", document.State.ColorOf(document.Wires[0]));
        document.UpdateWire(wire.Id, w => w with { Circuit = CircuitType.Neutral, Voltage = 230 });
        document.ColorProfile = new WireColorProfile("Test", new Dictionary<CircuitType, string> { [CircuitType.Neutral] = "PK" });
        Assert.Equal(("PK", false), (document.WireList[0].Color, document.WireList[0].IsColorOverridden));
        document.UpdateWire(wire.Id, w => w with { ColorOverride = "WH" });
        Assert.Equal(("WH", true), (document.WireList[0].Color, document.WireList[0].IsColorOverridden));

        // Another wire on the same potential is the same circuit, but keeps to the profile.
        var lamp = document.AddDevice(Def("lamp"), new Point(400, 0));
        var next = document.Connect(new(b.Id, "13"), new(lamp.Id, "X1"));
        Assert.Equal((CircuitType.Neutral, 230.0, "PK"), (next.Circuit, next.Voltage!.Value, document.State.ColorOf(next)));
        Assert.Throws<ArgumentException>(() => new WireColorProfile("Bad", new Dictionary<CircuitType, string>(), "Blue"));
    }

    [Theory]
    [InlineData("1.5 mm²", 1.5, WireSizeUnit.SquareMillimeter, "1.5 mm²")]
    [InlineData("0.75", 0.75, WireSizeUnit.SquareMillimeter, "0.75 mm²")]
    [InlineData("14AWG", 14, WireSizeUnit.Awg, "14 AWG")]
    [InlineData("1/0 AWG", 0, WireSizeUnit.Awg, "1/0 AWG")]
    [InlineData("4/0 awg", -3, WireSizeUnit.Awg, "4/0 AWG")]
    [InlineData("250 kcmil", 250, WireSizeUnit.Kcmil, "250 kcmil")]
    public void Wire_sizes_keep_their_unit(string text, double value, WireSizeUnit unit, string shown)
    {
        var size = WireSize.Parse(text);
        Assert.Equal(new WireSize(value, unit), size);
        Assert.Equal(shown, size.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("-1.5")]
    [InlineData("14.5 AWG")]
    [InlineData("0 AWG")]
    [InlineData("5/0 AWG")]
    [InlineData("NaN")]
    public void Texts_that_are_not_sizes_are_rejected(string text) => Assert.Throws<FormatException>(() => WireSize.Parse(text));

    // ---- Undo ----

    [Fact]
    public void Undo_and_redo_restore_every_kind_of_edit()
    {
        var document = new WiringDocument();
        var states = new List<DiagramState> { document.State };
        void Did() => states.Add(document.State);
        var a = document.AddDevice(Def("contact-no"), new Point(0, 0)); Did();
        var b = document.AddDevice(Def("lamp"), new Point(100, 100)); Did();
        var wire = document.Connect(new(a.Id, "14"), new(b.Id, "X1")); Did();
        document.MoveDevices([a.Id, b.Id], new Vector(50, 0)); Did();
        document.SetTag(b.Id, "-P9"); Did();
        document.UpdateWire(wire.Id, w => w with { ColorOverride = "RD" }); Did();
        document.ColorProfile = new WireColorProfile("Test", new Dictionary<CircuitType, string>()); Did();
        document.SymbolStyle = SymbolStyle.NorthAmerican; Did();
        document.Delete([a.Id]); Did();
        Assert.Empty(document.Wires); // went with the device

        for (var i = states.Count - 2; i >= 0; i--)
        {
            document.Undo();
            Assert.Same(states[i], document.State);
        }
        Assert.False(document.CanUndo);
        document.Undo();
        for (var i = 1; i < states.Count; i++)
        {
            document.Redo();
            Assert.Same(states[i], document.State);
        }
        Assert.False(document.CanRedo);
    }

    [Fact]
    public void Edits_that_change_nothing_add_no_undo_step_and_a_new_edit_clears_redo()
    {
        var (document, a, _, _) = TwoContacts();
        document.ClearHistory();
        document.MoveDevices([a.Id], new Vector(2, 2)); // snaps back
        document.SetTag(a.Id, a.Tag);
        document.Delete(["nothing"]);
        Assert.False(document.CanUndo);
        document.MoveDevices([a.Id], new Vector(20, 0));
        document.Undo();
        document.SetTag(a.Id, "-K9");
        Assert.False(document.CanRedo);
    }

    // ---- JSON ----

    [Fact]
    public void Json_round_trip_keeps_everything()
    {
        var document = new WiringDocument
        {
            GridSize = 5, SymbolStyle = SymbolStyle.NorthAmerican,
            ColorProfile = new WireColorProfile("Test", new Dictionary<CircuitType, string> { [CircuitType.Neutral] = "PK" }, "WH", isExample: true),
        };
        foreach (var definition in Library.Definitions) document.AddDevice(definition, new Point(5, 1000.0 * document.Devices.Count));
        var lamp = document.Devices.First(d => d.Definition.Id == "lamp");
        var supply = document.Devices.First(d => d.Definition.Id == "supply-24v");
        var wire = document.Connect(new(supply.Id, "+"), new(lamp.Id, "X1"));
        document.UpdateWire(wire.Id, w => w with { Number = "L+ \"é\"", ColorOverride = "GNYE", Circuit = CircuitType.DcControl, Voltage = 24, Size = WireSize.Mm2(0.75), Length = 1.25 });
        document.Connect(new(supply.Id, "-"), new(lamp.Id, "X2"));
        document.UpdateWire(document.Wires[1].Id, w => w with { Circuit = CircuitType.Neutral, Size = WireSize.Awg(-1) });

        var json = DiagramJson.Save(document);
        var loaded = DiagramJson.Load(json, Library);
        Assert.Equal(document.Devices, loaded.Devices);
        Assert.Equal(document.Wires, loaded.Wires);
        Assert.Equal(5, loaded.GridSize);
        Assert.Equal(("PK", SymbolStyle.NorthAmerican, true), (loaded.State.ColorOf(loaded.Wires[1]), loaded.SymbolStyle, loaded.ColorProfile.IsExample));
        Assert.False(loaded.CanUndo);
        Assert.Equal(json, DiagramJson.Save(loaded));

        // New ids do not collide with loaded ones.
        loaded.AddDevice(Def("lamp"), new Point(500, 0));
        Assert.Equal(loaded.Devices.Count, loaded.Devices.Select(d => d.Id).Distinct().Count());
    }

    [Fact]
    public void Bad_files_are_rejected_with_the_reason()
    {
        var (document, _, _, _) = TwoContacts();
        var json = DiagramJson.Save(document);
        void Rejects(string text, string reason) =>
            Assert.Contains(reason, Assert.Throws<InvalidDataException>(() => DiagramJson.Load(text, Library)).Message);
        Rejects("not json", "not a wiring diagram");
        Rejects("{}", "not a wiring diagram");
        Rejects("null", "not a wiring diagram");
        Rejects(json.Replace("\"version\": 1", "\"version\": 7"), "version 7");
        Rejects(json.Replace("\"contact-no\"", "\"acme-x\""), "acme-x");
        Rejects(json.Replace("\"14\"", "\"99\""), "99");
        Rejects(json.Replace("\"BK\"", "\"XX\""), "XX");
        Rejects(json.Replace("\"unspecified\"", "\"wrong\""), "not a wiring diagram");
        Rejects(json.Replace("\"d2\"", "\"d1\""), "d1");
    }

    // ---- Refrigeration panel symbols ----

    [Fact]
    public void Refrigeration_symbols_are_complete_in_both_styles()
    {
        foreach (var definition in RefrigerationSymbols.All)
        {
            // Generic parts must not look like a product.
            Assert.Null(definition.Manufacturer);
            Assert.StartsWith("Generic symbol. Check the terminal marks", definition.Notes);
        }
        foreach (var definition in GenericSymbols.All.Concat(RefrigerationSymbols.All).Concat(Contactors.All).Concat(MotorProtection.All)
            .Concat(ControlRelays.All).Concat(TimeRelays.All).Concat(PowerSupplies.All).Concat(FuseHolders.All).Concat(TerminalBlocks.All).Concat(CircuitBreakers.All).Concat(SurgeProtectors.All).Concat(Gallery.DemoDevices.All))
        {
            Assert.Same(definition, Library.Find(definition.Id));
            foreach (var style in Enum.GetValues<SymbolStyle>())
            {
                if (definition.DrawingFor(style) is not { } drawing) continue;
                var lines = Geometry.Parse(drawing.Path);
                Assert.True(new Rect(definition.Size).Contains(lines.Bounds), $"{definition.Id} {style}");
                // Each terminal has a line that reaches it.
                var pen = new Pen(Brushes.Black, 1);
                Assert.All(definition.Terminals, t => Assert.True(lines.StrokeContains(pen, definition.PositionOf(t)), $"{definition.Id} {style} {t.Id}"));
            }
        }
    }

    [Theory]
    [InlineData("pressure-switch-nc", "21 22")]
    [InlineData("pressure-switch-no", "13 14")]
    [InlineData("pressure-switch-co", "12 14 11")]
    [InlineData("current-transformer", "P1 P2 S2 S1")]
    [InlineData("current-transformer-3ph", "1P1 1P2 1S2 1S1 2P1 2P2 2S2 2S1 3P1 3P2 3S2 3S1")]
    [InlineData("pressure-transducer", "V+ OUT COM")]
    [InlineData("overload-3p", "1 2 3 4 5 6 95 96 97 98")]
    public void Refrigeration_symbols_have_their_terminals(string id, string terminals) =>
        Assert.Equal(terminals, string.Join(" ", Def(id).Terminals.Select(t => t.Id)));

    /// <summary>Anything else must have a North American drawing, so a new symbol needs a decision.</summary>
    [Fact]
    public void Only_these_symbols_look_the_same_in_both_styles()
    {
        var same = GenericSymbols.All.Concat(RefrigerationSymbols.All)
            .Where(d => d.Symbol is not null && d.DrawingFor(SymbolStyle.Iec)!.Path == d.DrawingFor(SymbolStyle.NorthAmerican)!.Path).Select(d => d.Id);
        Assert.Equal((string[])
        [
            "terminal", "terminal-strip-10", "terminal-pe", "transformer", "supply-24v", "motor-3ph",
            "pressure-transmitter", "pressure-difference-transmitter", "temperature-transmitter", "level-transmitter", "flow-transmitter",
            "vibration-transmitter", "pressure-transducer", "level-probe", "humidity-temperature-sensor", "thermocouple",
            "current-transformer", "current-transformer-3ph", "current-transformer-core-balance", "current-transducer", "current-switch",
            "terminal-ct-shorting", "expansion-valve-stepper", "valve-actuator-modulating", "valve-actuator-3point",
            "motor-1ph", "motor-6-leads", "horn", "beacon", "surge-protector-3p", "solid-state-relay", "line-reactor-3p", "battery", "earth-bar",
        ], same);
        Assert.Equal("M 3~", Def("compressor-3ph").DrawingFor(SymbolStyle.NorthAmerican)!.Text);
        Assert.Equal("TON", Def("timer-coil-on").DrawingFor(SymbolStyle.NorthAmerican)!.Text);
    }

    // ---- Contactors of named makes: the lists in docs/wiring-devices.md ----

    [Theory]
    [InlineData("schneider-lc1d09-d38", "A1 A2 1/L1 2/T1 3/L2 4/T2 5/L3 6/T3 13 14 21 22")]
    [InlineData("abb-af09-af16-30-10", "A1 A2 1L1 2T1 3L2 4T2 5L3 6T3 13 14")]
    [InlineData("abb-af09-af16-30-01", "A1 A2 1L1 2T1 3L2 4T2 5L3 6T3 21 22")]
    [InlineData("abb-af26-af96-30-00", "A1 A2 1L1 2T1 3L2 4T2 5L3 6T3")]
    [InlineData("abb-af26-af38-30-11", "A1 A2 1L1 2T1 3L2 4T2 5L3 6T3 13 14 21 22")]
    [InlineData("abb-af09-af96-30-22", "A1 A2 1L1 2T1 3L2 4T2 5L3 6T3 13 14 21 22 31 32 43 44")]
    [InlineData("siemens-3rt2016-1bb41", "A1 A2 1/L1 2/T1 3/L2 4/T2 5/L3 6/T3 13 14")]
    [InlineData("siemens-3rt2016-1bb42", "A1 A2 1/L1 2/T1 3/L2 4/T2 5/L3 6/T3 21 22")]
    [InlineData("siemens-3rt2026-1bb40", "A1 A2 1/L1 2/T1 3/L2 4/T2 5/L3 6/T3 13 14 21 22")]
    [InlineData("siemens-3rt2024-1an24", "A1 A2 1/L1 2/T1 3/L2 4/T2 5/L3 6/T3 13 14 21 22 31 32 43 44")]
    [InlineData("allen-bradley-100-c09-c23-10", "A1 A2 1 2 3 4 5 6 13 14")]
    [InlineData("allen-bradley-100-c09-c23-01", "A1 A2 1 2 3 4 5 6 21 22")]
    [InlineData("allen-bradley-100-c30-c97-00", "A1 A2 1 2 3 4 5 6")]
    public void Contactors_have_the_marks_of_their_maker(string id, string labels)
    {
        var contactor = Def(id);
        Assert.Equal(labels, string.Join(" ", contactor.Terminals.Select(t => t.Label)));
        foreach (var auxiliary in contactor.Terminals.Where(t => t.Signal == SignalType.Relay))
            Assert.Equal(auxiliary.Id[1] is '1' or '2' ? "Normally closed" : "Normally open", auxiliary.Description);
        // A diagram drawn with the generic contactor fits every make.
        Assert.All(Def("contactor-3p").Terminals, t => Assert.Equal(t.Id, contactor.FindTerminal(t.Id)?.Id));
        Assert.NotEqual(contactor.DrawingFor(SymbolStyle.Iec), contactor.DrawingFor(SymbolStyle.NorthAmerican));
    }

    // N.O. and N.C. are part of the expected text: a wrong one here would be a wrong trip circuit in a panel.
    [Theory]
    [InlineData("schneider-lrd", "1 2 3 4 5 6 95:NC 96:NC 97:NO 98:NO")]
    [InlineData("schneider-lr9d", "1/L1 2/T1 3/L2 4/T2 5/L3 6/T3 95:NC 96:NC 97:NO 98:NO")]
    [InlineData("abb-tf42-tf96", "1L1 2T1 3L2 4T2 5L3 6T3 95:NC 96:NC 97:NO 98:NO")]
    [InlineData("siemens-3ru2116", "1/L1 2/T1 3/L2 4/T2 5/L3 6/T3 95:NC 96:NC 97:NO 98:NO A2 14/22")]
    [InlineData("allen-bradley-193-e100", "L1/1 T1/2 L2/3 T2/4 L3/5 T3/6 95:NC 96:NC 97:NO 98:NO")]
    [InlineData("schneider-gv2-gv3p", "1/L1 2/T1 3/L2 4/T2 5/L3 6/T3")]
    [InlineData("schneider-gv2-gv3p-gvae11", "1/L1 2/T1 3/L2 4/T2 5/L3 6/T3 13:NO 14:NO 21:NC 22:NC")]
    [InlineData("schneider-gv2-gv3p-gvan11", "1/L1 2/T1 3/L2 4/T2 5/L3 6/T3 31:NC 32:NC 43:NO 44:NO")]
    [InlineData("schneider-gv2-gv3p-gvad1010", "1/L1 2/T1 3/L2 4/T2 5/L3 6/T3 97:trip NO 98:trip NO 53:NO 54:NO")]
    [InlineData("abb-ms116-ms132", "1L1 2T1 3L2 4T2 5L3 6T3")]
    [InlineData("abb-ms116-ms132-hkf1-11", "1L1 2T1 3L2 4T2 5L3 6T3 13:NO 14:NO 21:NC 22:NC")]
    [InlineData("abb-ms116-ms132-hk1-11", "1L1 2T1 3L2 4T2 5L3 6T3 33:NO 34:NO 41:NC 42:NC")]
    [InlineData("abb-ms116-ms132-sk1-11", "1L1 2T1 3L2 4T2 5L3 6T3 57:trip NO 58:trip NO 65:trip NC 66:trip NC")]
    [InlineData("siemens-3rv2011-a15", "1/L1 2/T1 3/L2 4/T2 5/L3 6/T3 13:NO 14:NO 21:NC 22:NC")]
    [InlineData("allen-bradley-140mp", "1L1 2T1 3L2 4T2 5L3 6T3")]
    [InlineData("allen-bradley-140mp-afa11", "1L1 2T1 3L2 4T2 5L3 6T3 13:NO 14:NO 21:NC 22:NC")]
    [InlineData("allen-bradley-140mp-asa11", "1L1 2T1 3L2 4T2 5L3 6T3 33:NO 34:NO 41:NC 42:NC")]
    [InlineData("allen-bradley-140mp-asar11", "1L1 2T1 3L2 4T2 5L3 6T3 57:trip NO 58:trip NO 65:trip NC 66:trip NC")]
    public void Motor_protection_has_the_marks_of_its_maker(string id, string expected)
    {
        static string Mark(TerminalDefinition t) => t.Label + t.Description switch
        {
            "Normally open" or "Trip, normally open" => ":NO", "Normally closed" or "Trip, normally closed" => ":NC",
            "Trip signal, normally open" => ":trip NO", "Trip signal, normally closed" => ":trip NC", _ => "",
        };
        var device = Def(id);
        Assert.Equal(expected, string.Join(" ", device.Terminals.Select(Mark)));
        // A diagram drawn with the generic symbol fits every make.
        var generic = Def(device.Category == "Overload relays" ? "overload-3p" : "motor-breaker-3p");
        Assert.All(generic.Terminals, t => Assert.Equal((t.Side, t.Offset), (device.FindTerminal(t.Id)!.Side, device.FindTerminal(t.Id)!.Offset)));
        Assert.NotEqual(device.DrawingFor(SymbolStyle.Iec), device.DrawingFor(SymbolStyle.NorthAmerican));
    }

    // Terminals are checked by id: wire lists print the id, so it must be the mark on the socket.
    [Theory]
    [InlineData("finder-55-32", "A1 A2 12:NC 14:NO 11:C 42:NC 44:NO 41:C")]
    [InlineData("finder-55-33", "A1 A2 12:NC 14:NO 11:C 22:NC 24:NO 21:C 32:NC 34:NO 31:C")]
    [InlineData("finder-55-34", "A1 A2 12:NC 14:NO 11:C 22:NC 24:NO 21:C 32:NC 34:NO 31:C 42:NC 44:NO 41:C")]
    [InlineData("finder-40-31", "A1 A2 12:NC 14:NO 11:C")]
    [InlineData("finder-40-52", "A1 A2 12:NC 14:NO 11:C 22:NC 24:NO 21:C")]
    [InlineData("finder-38-51", "A1 A2 12:NC 14:NO 11:C")]
    [InlineData("finder-38-52", "A1 A2 12:NC 14:NO 11:C 22:NC 24:NO 21:C")]
    [InlineData("schneider-rxm4ab2bd", "A1 A2 12:NC 14:NO 11:C 22:NC 24:NO 21:C 32:NC 34:NO 31:C 42:NC 44:NO 41:C")]
    [InlineData("phoenix-plc-rsc-24dc-21-21-ms", "A1 A2 12:NC 14:NO 11:C 22:NC 24:NO 21:C")]
    [InlineData("allen-bradley-700-hc22", "A1 A2 12:NC 14:NO 11:C 42:NC 44:NO 41:C")]
    [InlineData("allen-bradley-700-hc22-hn128", "13 14 1:NC 5:NO 9:C 4:NC 8:NO 12:C")]
    [InlineData("allen-bradley-700-hc4", "A1 A2 12:NC 14:NO 11:C 22:NC 24:NO 21:C 32:NC 34:NO 31:C 42:NC 44:NO 41:C")]
    [InlineData("allen-bradley-700-hc4-hn128", "13 14 1:NC 5:NO 9:C 2:NC 6:NO 10:C 3:NC 7:NO 11:C 4:NC 8:NO 12:C")]
    [InlineData("omron-my2n", "13 14 1:NC 5:NO 9:C 4:NC 8:NO 12:C")]
    [InlineData("omron-my4n", "13 14 1:NC 5:NO 9:C 2:NC 6:NO 10:C 3:NC 7:NO 11:C 4:NC 8:NO 12:C")]
    [InlineData("siemens-3rh2122-1fb40-1aa0", "A1 A2 13:NO 14:NO 21:NC 22:NC 31:NC 32:NC 43:NO 44:NO")]
    public void Control_relays_have_the_marks_of_their_socket(string id, string expected)
    {
        var relay = Def(id);
        Assert.Equal(expected, string.Join(" ", relay.Terminals.Select(t =>
            t.Id + t.Description switch { "Normally open" => ":NO", "Normally closed" => ":NC", "Common" => ":C", _ => "" })));
        Assert.All(relay.Terminals, t => Assert.Equal(t.Id, t.Label));
        Assert.NotEqual(relay.DrawingFor(SymbolStyle.Iec), relay.DrawingFor(SymbolStyle.NorthAmerican));
        // 11-12-14 relays fit the generic one in the same places. A numbered socket must not: its 12 and 14 mean something else.
        var generic = Def("relay-co").Terminals;
        var fits = generic.All(g => relay.FindTerminal(g.Id) is { } t && (t.Side, t.Offset, t.Description) == (g.Side, g.Offset, g.Description));
        Assert.Equal(relay.FindTerminal("11")?.Description == "Common" && relay.FindTerminal("A1") is not null, fits);
    }

    [Theory]
    [InlineData("finder-80-01", "A1 A2 B1:A1 16:NC 18:NO 15:C")]
    [InlineData("finder-80-11", "A1 A2 16:NC 18:NO 15:C")]
    [InlineData("finder-80-21", "A1 A2 16:NC 18:NO 15:C")]
    [InlineData("finder-80-41", "A1 A2 B1:A1 16:NC 18:NO 15:C")]
    [InlineData("finder-80-61", "A1 A2 16:NC 18:NO 15:C")]
    [InlineData("finder-80-91", "A1 A2 B1:A1 16:NC 18:NO 15:C")]
    [InlineData("finder-80-82", "A1 A2 17:C 18:NO 28:NO")]
    [InlineData("siemens-3rp2505-1bw30", "A1 A2 B1:A1 16:NC 18:NO 15:C 22/26:NC 24/28:NO 21/25:C")]
    [InlineData("siemens-3rp2505-1rw30", "A1 A2 B1:A1 16:NC 18:NO 15:C 26:NC 28:NO 25:C")]
    [InlineData("abb-ct-ers-21", "A1 A2 16:NC 18:NO 15:C 26:NC 28:NO 25:C")]
    [InlineData("abb-ct-mvs-21", "A1 A2 Y1/B1:A1 Z1:pot Z2:pot 16:NC 18:NO 15:C 26/22:NC 28/24:NO 25/21:C")]
    [InlineData("abb-ct-mfs-21", "A1 A2 Y1:Z2 X1:Z2 Z1:pot Z2:common 16:NC 18:NO 15:C 26/22:NC 28/24:NO 25/21:C")]
    [InlineData("abb-ct-sds-22", "A1 A2 17:C 18:NO 28:NO")]
    [InlineData("schneider-re17ramu", "A1 A2 Y1:A1 16:NC 18:NO 15:C")]
    [InlineData("schneider-re22r1mymr", "A1 A2 X1:A1 Y1:A1 Z1:pot Z2:pot 16:NC 18:NO 15:C")]
    [InlineData("schneider-re22r2mymr", "A1 A2 X1:A1 Y1:A1 Z1:pot Z2:pot 16:NC 18:NO 15:C 26/22:NC 28/24:NO 25/21:C")]
    [InlineData("schneider-re22r2qtmr", "A1 A2 16:NC 18:NO 15:C 26:NC 28:NO 25:C")]
    [InlineData("omron-h3dt-n2", "A1 A2 B1:A1 16:NC 18:NO 15:C 26/22:NC 28/24:NO 25/21:C")]
    public void Time_relays_have_the_marks_of_their_maker(string id, string expected)
    {
        var relay = Def(id);
        Assert.Equal(expected, string.Join(" ", relay.Terminals.Select(t => t.Id + t.Description switch
        {
            "Normally open" => ":NO", "Normally closed" => ":NC", "Common" => ":C", "Control input, switched from A1" => ":A1",
            "Control input, volt-free contact to Z2" => ":Z2", "Remote potentiometer" => ":pot", { } text when text.StartsWith("Common of") => ":common", _ => "",
        })));
        Assert.All(relay.Terminals, t => Assert.Equal(t.Id, t.Label));
        Assert.NotEqual(relay.DrawingFor(SymbolStyle.Iec), relay.DrawingFor(SymbolStyle.NorthAmerican));
    }

    [Theory]
    [InlineData("siemens-sitop-psu100s", "L1:L N:N PE:PE 13:OK 14:OK +:+ +2:+ -:- -2:-")]
    [InlineData("phoenix-quint-ps-1ac-24dc-10-co", "L (+):L N (−):N PE:PE 13:OK 14:OK I<IN:signal DC OK:signal +:+ +2:+ +3:+ -:- -2:- -3:-")]
    [InlineData("puls-cp10-241", "N:N L:L PE:PE 13:OK 14:OK +:+ +2:+ -:- -2:- -3:-")]
    [InlineData("meanwell-ndr-240", "TB1-1:PE TB1-2:N TB1-3:L TB2-1:- TB2-2:- TB2-3:+ TB2-4:+")]
    [InlineData("meanwell-sdr-240", "TB1-1:PE TB1-2:N TB1-3:L TB2-1:OK TB2-2:OK TB2-3:+ TB2-4:+ TB2-5:- TB2-6:-")]
    [InlineData("siemens-sitop-psu300s", "L1:L1 L2:L2 L3:L3 PE:PE 13:OK 14:OK +:+ +2:+ -:- -2:-")]
    [InlineData("siemens-sitop-modular-3ph", "L1:L1 L2:L2 L3:L3 PE:PE +:+ +2:+ -:- -2:-")]
    [InlineData("phoenix-quint-ps-3ac-24dc-20", "L1 (+):L1 L2:L2 L3 (−):L3 PE:PE 13:OK 14:OK I<IN:signal DC OK:signal +:+ +2:+ -:- -2:- -3:-")]
    [InlineData("puls-ct10-241", "L1:L1 L2:L2 L3:L3 PE:PE +:+ +2:+ -:- -2:-")]
    [InlineData("allen-bradley-1606-xl240e-3", "L1:L1 L2:L2 L3:L3 PE:PE +:+ +2:+ -:- -2:-")]
    [InlineData("meanwell-tdr-240", "TB1-1:L1 TB1-2:L2 TB1-3:L3 TB1-4:PE TB2-1:+ TB2-2:+ TB2-3:- TB2-4:- TB2-5:OK TB2-6:OK")]
    [InlineData("meanwell-tdr-480", "TB1-1:PE TB1-2:L3 TB1-3:L2 TB1-4:L1 TB2-1:+ TB2-2:+ TB2-3:- TB2-4:-")]
    [InlineData("meanwell-tdr-960", "TB1-1:PE TB1-2:L3 TB1-3:L2 TB1-4:L1 TB2-1:+ TB2-2:+ TB2-3:+ TB2-4:- TB2-5:- TB2-6:- CN205-1:signal CN205-2:signal CN205-3:OK CN205-4:OK")]
    public void Power_supplies_have_the_marks_of_their_maker(string id, string expected)
    {
        var supply = Def(id);
        Assert.Equal(expected, string.Join(" ", supply.Terminals.Select(t => t.Id + ":" + t.Description switch
        {
            "Mains, L" => "L", "Mains, L1" => "L1", "Mains, L2" => "L2", "Mains, L3" => "L3", "Mains, N" => "N", "Protective earth" => "PE", "+24 V DC" => "+", "0 V" => "-", "DC OK, normally open" => "OK", _ => "signal",
        })));
        // Only repeated marks have an id of their own; the label is always the mark.
        Assert.All(supply.Terminals, t => Assert.Equal(t.Id[0] switch { '+' => "+", '-' => "−", _ => t.Id }, t.Label));
        Assert.Equal("24 V DC", supply.DrawingFor(SymbolStyle.NorthAmerican)!.Text);
    }

    /// <summary>Terminals from left to right as top-bottom; the label is in brackets where it is not the id.</summary>
    private static string Columns(DeviceDefinition device) => string.Join(" ", device.Terminals.GroupBy(t => device.PositionOf(t).X).OrderBy(g => g.Key)
        .Select(g => string.Join("-", g.OrderBy(t => device.PositionOf(t).Y).Select(t => t.Label == t.Id ? t.Id : $"{t.Id}({t.Label})"))));

    [Theory]
    [InlineData("abb-e90-1p", "1-2")]
    [InlineData("abb-e90-1p-n", "1-2 N-N2()")]
    [InlineData("abb-e90-2p", "1-2 3-4")]
    [InlineData("abb-e90-3p", "1-2 3-4 5-6")]
    [InlineData("abb-e90-3p-n", "1-2 3-4 5-6 N-N2()")]
    [InlineData("abb-e90-4p", "1-2 3-4 5-6 7-8")]
    [InlineData("schneider-df-1p", "1()-2()")]
    [InlineData("schneider-df-1p-n", "N-N2() 1-2")]
    [InlineData("schneider-df-2p", "1-2 3-4")]
    [InlineData("schneider-df-3p", "1-2 3-4 5-6")]
    [InlineData("schneider-df-3p-n", "N-N2() 1-2 3-4 5-6")]
    public void Fuse_holders_have_the_marks_of_their_maker(string id, string expected)
    {
        Assert.Equal(expected, Columns(Def(id)));
        Assert.NotEqual(Def(id).DrawingFor(SymbolStyle.Iec), Def(id).DrawingFor(SymbolStyle.NorthAmerican));
    }

    // A changeover contact reads: closed as drawn, common, open.
    [Theory]
    [InlineData("abb-s201", "1-2")]
    [InlineData("abb-s201-na", "1-2 3N-4N")]
    [InlineData("abb-s202", "1-2 3-4")]
    [InlineData("abb-s203", "1-2 3-4 5-6")]
    [InlineData("abb-s203-na", "1-2 3-4 5-6 7N-8N")]
    [InlineData("abb-s204", "1-2 3-4 5-6 7-8")]
    [InlineData("abb-s201-h6r", "1-2 12 11 14")]
    [InlineData("abb-s203-h6r", "1-2 3-4 5-6 12 11 14")]
    [InlineData("abb-s203-s-h6r", "1-2 3-4 5-6 98 95 96")]
    [InlineData("siemens-5sy-1p", "1-2")]
    [InlineData("siemens-5sy-1p-n", "1-2 N-N2(N)")]
    [InlineData("siemens-5sy-2p", "1-2 3-4")]
    [InlineData("siemens-5sy-3p", "1-2 3-4 5-6")]
    [InlineData("siemens-5sy-3p-n", "1-2 3-4 5-6 N-N2(N)")]
    [InlineData("siemens-5sy-4p", "1-2 3-4 5-6 7-8")]
    [InlineData("siemens-5sy5-1p", "1-2")]
    [InlineData("siemens-5sy5-2p", "1-2 3-4")]
    [InlineData("siemens-5sy-1p-5st3010", "1-2 13-14 21-22")]
    [InlineData("siemens-5sy-3p-5st3010", "1-2 3-4 5-6 13-14 21-22")]
    [InlineData("siemens-5sy-3p-5st3020", "1-2 3-4 5-6 13-14 21-22")]
    [InlineData("siemens-5sj4-hg-1p", "1-2")]
    [InlineData("siemens-5sj4-hg-2p", "1-2 3-4")]
    [InlineData("siemens-5sj4-hg-3p", "1-2 3-4 5-6")]
    [InlineData("siemens-5sj4-hg-3p-5st3010", "1-2 3-4 5-6 13-14 21-22")]
    [InlineData("siemens-5sj4-hg-3p-5st3020", "1-2 3-4 5-6 13-14 21-22")]
    [InlineData("schneider-ic60n-1p", "1-2")]
    [InlineData("schneider-ic60n-2p", "1-2 3-4")]
    [InlineData("schneider-ic60n-3p", "1-2 3-4 5-6")]
    [InlineData("schneider-ic60n-4p", "1-2 3-4 5-6 7-8")]
    [InlineData("schneider-ic60n-1p-iof", "1-2 12 11 14")]
    [InlineData("schneider-ic60n-3p-iof", "1-2 3-4 5-6 12 11 14")]
    [InlineData("schneider-ic60n-3p-isd", "1-2 3-4 5-6 92 91 94")]
    [InlineData("schneider-ic60n-3p-iof-sd-of", "1-2 3-4 5-6 12 11 14 92 91 94")]
    public void Circuit_breakers_have_the_marks_of_their_maker(string id, string expected)
    {
        var breaker = Def(id);
        Assert.Equal(expected, Columns(breaker));
        Assert.NotEqual(breaker.DrawingFor(SymbolStyle.Iec), breaker.DrawingFor(SymbolStyle.NorthAmerican));
        Assert.Equal(id.EndsWith("5st3020", StringComparison.Ordinal) || id.EndsWith("s-h6r", StringComparison.Ordinal) || id.EndsWith("isd", StringComparison.Ordinal) || id.EndsWith("sd-of", StringComparison.Ordinal),
            breaker.Terminals.Any(t => t.Description?.StartsWith("Trip", StringComparison.Ordinal) == true));
    }

    [Fact]
    public void The_dc_breaker_has_its_polarity()
    {
        Assert.Equal("Minus Plus Plus Minus", string.Join(" ", Def("siemens-5sy5-2p").Terminals.Select(t => t.Description)));
        Assert.Equal("Minus Plus", string.Join(" ", Def("siemens-5sy5-1p").Terminals.Select(t => t.Description)));
    }

    [Theory]
    [InlineData("phoenix-val-ms-230-1-1-fm", "L1-PE(⏚) N-PE2(⏚) 12 11 14")]
    [InlineData("phoenix-val-ms-230-3-1", "L1 L2 L3-PE(⏚) N-PE2(⏚)")]
    [InlineData("phoenix-val-ms-320-3-1-fm", "L1 L2 L3-PE(⏚) N-PE2(⏚) 12 11 14")]
    [InlineData("phoenix-val-ms-t1-t2-175-1-1", "L1-PE(⏚) N-PE2(⏚)")]
    [InlineData("phoenix-val-ms-60", "L-N/PEN")]
    [InlineData("dehn-dg-m-tn-275", "L-PE2(⏚) N-PE")]
    [InlineData("dehn-dg-m-tnc-275", "L1 L2-PE2(⏚) L3-PEN")]
    [InlineData("dehn-dg-m-tnc-275-fm", "L1 L2-PE2(⏚) L3-PEN 12 11 14")]
    [InlineData("dehn-dg-m-tns-275-fm", "L1 L2 L3-PE2(⏚) N-PE 12 11 14")]
    [InlineData("dehn-dg-m-tt-275", "L1 L2 L3-PE2(⏚) N-PE")]
    [InlineData("dehn-dg-m-tt-275-fm", "L1 L2 L3-PE2(⏚) N-PE 12 11 14")]
    [InlineData("schneider-iprd-r-1p-n", "N-PE(⏚) 1() 12 11 14")]
    [InlineData("schneider-iprd-r-3p-n", "N-PE(⏚) 1() 2() 3() 12 11 14")]
    [InlineData("schneider-iprd-r-3p", "1-PE(⏚) 2 3 12 11 14")]
    [InlineData("schneider-iprd-r-4p", "1-PE(⏚) 2 3 4 12 11 14")]
    public void Surge_protectors_have_the_marks_of_their_maker(string id, string expected)
    {
        Assert.Equal(expected, Columns(Def(id)));
        Assert.All(Def(id).Terminals.Where(t => t.Side == TerminalSide.Bottom && t.Id != "11"), t => Assert.Equal(SignalType.Earth, t.Signal));
    }

    [Theory]
    [InlineData("phoenix-ut-4", "1")]
    [InlineData("phoenix-uttb-4", "1 2")]
    [InlineData("phoenix-ut-4-hesiled-24", "1:fuse+light")]
    [InlineData("phoenix-ut-4-l-hesiled-24", "1 2:fuse+light")]
    [InlineData("wago-2002-1201", "1")]
    [InlineData("wago-2002-1207", "PE")]
    [InlineData("wago-2002-2201", "1 2")]
    [InlineData("wago-2002-2209", "1=2")]
    [InlineData("wago-2002-1611", "1:fuse")]
    [InlineData("wago-2002-1911-1000-867", "1:fuse+light")]
    [InlineData("allen-bradley-1492-p4", "1")]
    [InlineData("allen-bradley-1492-pg4", "PE")]
    [InlineData("allen-bradley-1492-pd4", "1 2")]
    [InlineData("allen-bradley-1492-pd4c", "1=2")]
    [InlineData("allen-bradley-1492-pdg4", "PE 2")]
    [InlineData("allen-bradley-1492-pdg4c", "PE=PE2")]
    [InlineData("allen-bradley-1492-pkd4", "1:open")]
    [InlineData("allen-bradley-1492-pfb4", "1:fuse")]
    [InlineData("allen-bradley-1492-pfb4-light", "1:fuse+light")]
    public void Terminal_blocks_draw_the_circuit_of_their_maker(string id, string expected)
    {
        var block = Def(id);
        // The drawing is what tells the reader which points are joined, so test the lines and not the notes.
        var lines = Geometry.Parse(block.DrawingFor(SymbolStyle.Iec)!.Path);
        var pen = new Pen(Brushes.Black, 1);
        bool Line(double x, double y) => lines.StrokeContains(pen, new Point(x, y));
        var levels = block.Terminals.Where(t => t.Id.EndsWith('a')).Select(t => (Name: t.Id[..^1], block.PositionOf(t).X)).ToList();
        Assert.Equal(levels.SelectMany(l => new[] { l.Name + "a", l.Name + "b" }), block.Terminals.Select(t => t.Id));
        var actual = string.Join(levels.Count == 2 && Line(40, 32) ? "=" : " ", levels.Select(l => l.Name
            + (!Line(l.X, 32.5) ? ":open" : Line(l.X + 5, 45) ? ":fuse" : "") + (Line(l.X + 20, 30) && Line(l.X + 20, 50) ? "+light" : "")));
        Assert.Equal(expected, actual);
        Assert.Equal(expected.Contains("fuse"), block.AlternativeSymbols is not null);
        Assert.StartsWith("The maker prints no terminal numbers.", block.Notes);
        // The data must say the same as the drawing.
        var through = levels.Where(l => Line(l.X, 32.5) && !Line(l.X + 5, 45)).Select(l => $"{l.Name}a {l.Name}b").ToList();
        Assert.Equal(expected.Contains('=') ? [string.Join(" ", through)] : through, block.JoinedTerminals.Select(g => string.Join(" ", g)));
        Assert.All(block.Terminals, t => Assert.Equal(t.Id.StartsWith("PE"), t.Signal == SignalType.Earth));
    }

    [Fact]
    public void Devices_of_named_makes_say_where_their_terminals_come_from()
    {
        Assert.Equal(13, Contactors.All.Count);
        Assert.Equal(5, MotorProtection.OverloadRelays.Count);
        Assert.Equal(13, MotorProtection.Breakers.Count);
        Assert.Equal(16, ControlRelays.All.Count);
        Assert.Equal(18, TimeRelays.All.Count);
        Assert.Equal(13, PowerSupplies.All.Count);
        Assert.Equal(11, FuseHolders.All.Count);
        Assert.Equal(19, TerminalBlocks.All.Count);
        Assert.Equal(33, CircuitBreakers.All.Count);
        Assert.Equal(15, SurgeProtectors.All.Count);
        Assert.All(Contactors.All.Concat(MotorProtection.All).Concat(ControlRelays.All).Concat(TimeRelays.All).Concat(PowerSupplies.All).Concat(FuseHolders.All).Concat(TerminalBlocks.All).Concat(CircuitBreakers.All).Concat(SurgeProtectors.All), d =>
        {
            Assert.Same(d, Library.Find(d.Id));
            Assert.All([d.Manufacturer, d.PartNumber, d.Source, d.Notes], text => Assert.False(string.IsNullOrWhiteSpace(text)));
        });
    }

    [Fact]
    public void Field_switches_have_a_north_american_drawing()
    {
        var switches = Library.Definitions.Where(d => d.Category == "Field switches").ToList();
        Assert.Equal(15, switches.Count);
        Assert.All(switches, d => Assert.NotEqual(d.DrawingFor(SymbolStyle.Iec), d.DrawingFor(SymbolStyle.NorthAmerican)));
        Assert.Equal(15, switches.Select(d => d.DrawingFor(SymbolStyle.NorthAmerican)!.Path).Distinct().Count() + 1); // pressure and differential pressure look alike
    }

    [Fact]
    public void Current_transformers_warn_about_an_open_secondary() =>
        Assert.All(new[] { "current-transformer", "current-transformer-3ph", "terminal-ct-shorting", "power-meter" },
            id => Assert.Contains("Never leave the secondary open", Def(id).Notes));

    // ---- Expansion rules ----

    /// <summary>Chains modules to a controller in order: "5" and "X" are I/O modules, of which a supply feeds four and three, and "P" is a supply.</summary>
    private static WiringDocument Chain(int maxModules, string modules)
    {
        var document = new WiringDocument();
        var controller = Def("demo-controller");
        var previous = document.AddDevice(controller with { Expansion = controller.Expansion! with { MaxModules = maxModules } }, new Point(0, 0));
        foreach (var module in modules)
        {
            var next = document.AddDevice(Def(module switch { '5' => "demo-io-8", 'X' => "demo-io-14", _ => "demo-supply" }), new Point(0, 0));
            document.Connect(new(previous.Id, "BUS-R"), new(next.Id, "BUS-L"));
            previous = next;
        }
        return document;
    }

    [Theory]
    [InlineData(1, "")]
    [InlineData(1, "5")]
    [InlineData(1, "X")]
    [InlineData(7, "5P5555")]
    [InlineData(7, "XPXXXPX")]
    [InlineData(20, "5P5555P5555P5555P555")]
    [InlineData(20, "XPXXXPXXXPXXXPXXXPXX")]
    [InlineData(7, "5P55X")]
    public void Systems_within_the_limits_have_no_issues(int maxModules, string modules) =>
        Assert.Empty(new ExpansionRule().Check(Chain(maxModules, modules).State));

    [Theory]
    [InlineData(1, "5P", "at most 1 expansion module,")]
    [InlineData(7, "55", "needs 1 SP-20")]
    [InlineData(7, "5P55555", "needs 2 SP-20")]
    [InlineData(7, "XPXXXX", "needs 2 SP-20")]
    [InlineData(7, "5P5555P5", "at most 7 expansion modules")]
    [InlineData(20, "5P5555P5555P5555P5555", "at most 20 expansion modules")]
    public void Systems_over_the_limits_are_errors(int maxModules, string modules, string message)
    {
        var issue = Assert.Single(new ExpansionRule().Check(Chain(maxModules, modules).State), i => i.Severity == IssueSeverity.Error);
        Assert.Contains(message, issue.Message);
    }

    [Fact]
    public void Misplaced_supplies_long_cables_and_loose_modules_are_reported()
    {
        Assert.Equal(IssueSeverity.Warning, Assert.Single(new ExpansionRule().Check(Chain(7, "5555P").State)).Severity);

        var document = Chain(7, "5");
        document.UpdateWire(document.Wires[0].Id, w => w with { Length = 2.5 });
        Assert.Contains("longer than 2 m", Assert.Single(new ExpansionRule().Check(document.State)).Message);

        document.Delete([document.Wires[0].Id]);
        Assert.Contains("not connected", Assert.Single(new ExpansionRule().Check(document.State)).Message);
    }

    [Fact]
    public void An_expansion_connector_takes_one_module()
    {
        var document = Chain(7, "5");
        var loose = document.AddDevice(Def("demo-io-8"), new Point(0, 0));
        Assert.NotNull(document.WhyNotConnect(new("d1", "BUS-R"), new(loose.Id, "BUS-L")));
        Assert.Null(document.WhyNotConnect(new("d2", "BUS-R"), new(loose.Id, "BUS-L")));
    }

    // ---- Control ----

    private static (UiWiringDiagram Diagram, WiringDiagramSurface Surface) Show(Window window, WiringDocument? document = null)
    {
        var diagram = new UiWiringDiagram { Document = document ?? new WiringDocument() };
        window.Content = diagram;
        Wpf.Settle();
        return (diagram, Wpf.Descendants(diagram).OfType<WiringDiagramSurface>().Single());
    }

    [Fact]
    public void Commands_edit_the_document_and_the_selection_follows() => Wpf.Run(window =>
    {
        var (diagram, surface) = Show(window, TwoContacts().Document);
        diagram.Select("d1");
        Assert.Equal("-K1", diagram.Selection.Tag);
        ApplicationCommands.Delete.Execute(null, surface);
        Assert.Equal(("d2", 0, 0), (Assert.Single(diagram.Document.Devices).Id, diagram.Document.Wires.Count, diagram.Selection.Count));
        ApplicationCommands.Undo.Execute(null, surface);
        Assert.Equal(2, diagram.Document.Devices.Count);
        Assert.Single(surface.Routes);
        ApplicationCommands.SelectAll.Execute(null, surface);
        Assert.Equal(3, diagram.Selection.Count);
    });

    [Fact]
    public void Dragging_previews_the_move_with_its_wires_and_leaves_the_document_alone() => Wpf.Run(window =>
    {
        var (diagram, surface) = Show(window, TwoContacts().Document);
        var before = (diagram.Document.State, End: surface.Routes["w1"][0]);
        diagram.Select("d1");
        surface.PreviewMove(new Vector(52, 0));
        Assert.Equal(before.End + new Vector(50, 0), surface.Routes["w1"][0]);
        Assert.Same(before.State, diagram.Document.State);
    });

    [Fact]
    public void Zoom_keeps_the_point_under_the_mouse_and_hits_still_land() => Wpf.Run(window =>
    {
        var (diagram, surface) = Show(window, TwoContacts().Document);
        var mouse = surface.ToView(new Point(20, 60)); // terminal 14 of -K1
        surface.ZoomAt(mouse, 1.7);
        Assert.Equal(20, surface.ToDiagram(mouse).X, 6);
        Assert.Equal(60, surface.ToDiagram(mouse).Y, 6);
        Assert.Equal(new TerminalRef("d1", "14"), surface.TerminalAt(surface.ToDiagram(mouse)));
        Assert.Equal("d2", surface.DeviceAt(new Point(210, 230))?.Id);
        var route = surface.Routes["w1"];
        Assert.Equal("w1", surface.WireAt(route[1] + (route[2] - route[1]) / 2)?.Id);
        diagram.Zoom = 1000;
        Assert.Equal(UiWiringDiagram.MaxZoom, diagram.Zoom);
    });

    [Fact]
    public void Inspector_edits_are_undoable_and_reach_the_document() => Wpf.Run(window =>
    {
        var (diagram, surface) = Show(window, TwoContacts().Document);
        diagram.Document.ClearHistory();
        diagram.Select("w1");
        Wpf.Settle();
        var color = Wpf.Descendants(diagram).OfType<UILibrary.Wpf.Controls.UiComboField>().Single(c => c.Label == "Color");
        color.SelectedValue = "RD";
        diagram.Selection.Size = "14 awg";
        Assert.Equal(("RD", WireSize.Awg(14)), (diagram.Document.Wires[0].ColorOverride, diagram.Document.Wires[0].Size));
        diagram.Document.Undo();
        diagram.Document.Undo();
        Assert.False(diagram.Document.CanUndo);
        Assert.Equal("", color.SelectedValue);
        Assert.Throws<FormatException>(() => diagram.Selection.Size = "thick");

        // Showing other things in the inspector must not edit them.
        diagram.Select("d1");
        Wpf.Settle();
        diagram.Select("w1", "d1");
        Wpf.Settle();
        diagram.Select();
        Wpf.Settle();
        Assert.False(diagram.Document.CanUndo);
    });

    [Fact]
    public void A_diagram_loaded_while_hidden_is_fitted_when_shown() => Wpf.Run(window =>
    {
        var document = new WiringDocument();
        document.AddDevice(Def("demo-io-14"), new Point(3000, 3000));
        var diagram = new UiWiringDiagram { Document = document, Visibility = Visibility.Collapsed };
        window.Content = diagram;
        Wpf.Settle();
        diagram.Visibility = Visibility.Visible;
        Wpf.Settle();
        var surface = Wpf.Descendants(diagram).OfType<WiringDiagramSurface>().Single();
        Assert.True(new Rect(surface.RenderSize).Contains(new Rect(surface.ToView(new Point(3000, 3000)), surface.ToView(document.Devices[0].Bounds.BottomRight))));
    });

    [Fact]
    public void Added_devices_do_not_overlap_and_issues_show() => Wpf.Run(window =>
    {
        var (diagram, _) = Show(window);
        for (var i = 0; i < 4; i++) diagram.AddDevice(Def("demo-io-8"));
        var bounds = diagram.Document.Devices.Select(d => d.Bounds).ToList();
        for (var i = 0; i < 4; i++)
            for (var j = 0; j < i; j++) Assert.False(bounds[i].IntersectsWith(bounds[j]));
        Assert.Equal(4, diagram.Issues.Count);
        diagram.DeviceSearch = "3RT2016-1BB41";
        Assert.Equal("Siemens SIRIUS contactor, 1 NO", Assert.Single(diagram.DeviceList!.Cast<DeviceDefinition>()).Name);
    });

    // ---- Terminals joined inside a device ----

    [Fact]
    public void Only_these_devices_have_joined_terminals()
    {
        var joined = Library.Definitions.Where(d => d.JoinedTerminals.Count > 0).ToList();
        Assert.All(joined, d =>
        {
            Assert.All(d.JoinedTerminals, g => Assert.True(g.Count > 1, d.Id));
            var ids = d.JoinedTerminals.SelectMany(g => g).ToList();
            Assert.Equal(ids.Count, ids.Distinct().Count());
            Assert.All(ids, id => Assert.NotNull(d.FindTerminal(id)));
        });
        // A new device with joined terminals needs a source that says so.
        Assert.Equal((string[])
        [
            "terminal", "terminal-strip-10", "current-transformer", "current-transformer-3ph", "current-transformer-core-balance", "current-transducer",
            "current-switch", "terminal-ct-shorting", "earth-bar", "demo-drive",
        ], joined.Except(PowerSupplies.All).Except(TerminalBlocks.All).Except(SurgeProtectors.All).Select(d => d.Id));
        Assert.Equal(["phoenix-ut-4-hesiled-24", "wago-2002-1611", "wago-2002-1911-1000-867", "allen-bradley-1492-pkd4", "allen-bradley-1492-pfb4", "allen-bradley-1492-pfb4-light"],
            TerminalBlocks.All.Except(joined).Select(d => d.Id));
        // The others have one terminal for the earth.
        Assert.Equal(["phoenix-val-ms-60", "schneider-iprd-r-1p-n", "schneider-iprd-r-3p-n", "schneider-iprd-r-3p", "schneider-iprd-r-4p"], SurgeProtectors.All.Except(joined).Select(d => d.Id));
    }

    [Theory]
    [InlineData("terminal-strip-10", "1a 1b|2a 2b|3a 3b|4a 4b|5a 5b|6a 6b|7a 7b|8a 8b|9a 9b|10a 10b")]
    [InlineData("earth-bar", "1 2 3 4 5 6 7 8")]
    [InlineData("current-transformer-3ph", "1P1 1P2|2P1 2P2|3P1 3P2")]
    [InlineData("demo-drive", "1 2")]
    [InlineData("siemens-sitop-psu100s", "+ +2|- -2")]
    [InlineData("puls-cp10-241", "+ +2|- -2 -3")]
    [InlineData("meanwell-ndr-240", "TB2-1 TB2-2|TB2-3 TB2-4")]
    [InlineData("phoenix-ut-4-l-hesiled-24", "1a 1b")]
    [InlineData("wago-2002-2209", "1a 1b 2a 2b")]
    [InlineData("allen-bradley-1492-pdg4c", "PEa PEb PE2a PE2b")]
    [InlineData("abb-e90-1p-n", "")]
    [InlineData("contact-nc", "")]
    [InlineData("temperature-rtd-3w", "")]
    public void Joined_terminals_are_the_ones_the_source_shows(string id, string expected) =>
        Assert.Equal(expected, string.Join("|", Def(id).JoinedTerminals.Select(g => string.Join(" ", g))));

    [Fact]
    public void A_potential_goes_through_joined_terminals_but_not_through_a_fuse()
    {
        var document = new WiringDocument();
        DiagramDevice Add(string id) => document.AddDevice(Def(id), new Point(200 * document.Devices.Count, 0));
        var (supply, fuse, block, lamp) = (Add("siemens-sitop-psu100s"), Add("allen-bradley-1492-pfb4"), Add("wago-2002-2209"), Add("lamp"));
        var before = document.Connect(new(supply.Id, "+2"), new(fuse.Id, "1a"));
        var after = document.Connect(new(fuse.Id, "1b"), new(block.Id, "1a"));
        document.UpdateWire(after.Id, w => w with { Number = "24F", Circuit = CircuitType.DcControl, Voltage = 24 });
        // Another level and side of the block, where no wire is yet.
        var far = document.Connect(new(block.Id, "2b"), new(lamp.Id, "X1"));
        Assert.Equal(("24F", CircuitType.DcControl, 24.0), (far.Number, far.Circuit, far.Voltage));
        Assert.Equal("1", before.Number);

        var potentials = document.State.FindPotentials();
        string Of(DiagramDevice device, string terminal) =>
            string.Join(" ", Assert.Single(potentials, p => p.Terminals.Contains(new(device.Id, terminal))).Terminals.Select(document.State.NameOf));
        Assert.Equal("-G1:+ -G1:+2 -X1:1a", Of(supply, "+"));
        Assert.Equal("-X1:1b -X2:1a -X2:1b -X2:2a -X2:2b -P1:X1", Of(lamp, "X1"));
        Assert.Equal("-P1:X2", Of(lamp, "X2"));
        Assert.Equal([after.Id, far.Id], Assert.Single(potentials, p => p.Terminals.Contains(new(lamp.Id, "X1"))).Wires.Select(w => w.Id));
        Assert.Equal(document.Devices.Sum(d => d.Definition.Terminals.Count), potentials.Sum(p => p.Terminals.Count));

        Assert.Equal("1b, 2a, 2b", document.TerminalList.Single(t => t.Device == "-X2" && t.Terminal == "1a").JoinedTo);
        Assert.Equal("", document.TerminalList.Single(t => t.Device == "-X1" && t.Terminal == "1a").JoinedTo);

        // A saved diagram stores the device's id only, so old files get the joined terminals too.
        var loaded = DiagramJson.Load(DiagramJson.Save(document), Library);
        Assert.Equal(potentials.Count, loaded.State.FindPotentials().Count);
    }

    [Fact]
    public void Potentials_ignore_expansion_connectors_and_unknown_ids()
    {
        var document = new WiringDocument();
        var a = document.AddDevice(Library.Definitions.First(d => d.Expansion?.Role == ExpansionRole.Controller), new Point(0, 0));
        var b = document.AddDevice(Library.Definitions.First(d => d.Expansion?.Role == ExpansionRole.IoModule), new Point(900, 0));
        document.Connect(new(a.Id, "BUS-R"), new(b.Id, "BUS-L"));
        document.AddDevice(Def("terminal") with { Id = "own", JoinedTerminals = [["1a", "9"], []] }, new Point(0, 600));
        var potentials = document.State.FindPotentials();
        Assert.All(potentials, p => { Assert.Single(p.Terminals); Assert.Empty(p.Wires); });
        Assert.DoesNotContain(potentials, p => p.Terminals[0].TerminalId.StartsWith("BUS"));
    }

    [Fact]
    public void Lists_bind_to_a_table_follow_edits_and_cannot_be_written() => Wpf.Run(window =>
    {
        var document = TwoContacts().Document;
        var table = new UILibrary.Wpf.Table.UiTable { DataContext = document };
        table.SetBinding(System.Windows.Controls.ItemsControl.ItemsSourceProperty, nameof(WiringDocument.WireList));
        window.Content = table;
        Wpf.Settle();
        var row = Assert.Single(table.Items.Cast<WireListEntry>());
        Assert.Equal(("-K1:14", "-K2:13", "1"), (row.From, row.To, row.Number));
        Assert.All(table.Columns, c => Assert.True(c.IsReadOnly));

        document.SetTag("d1", "-K7");
        Wpf.Settle();
        Assert.Equal("-K7:14", Assert.Single(table.Items.Cast<WireListEntry>()).From);
        document.Undo();
        Wpf.Settle();
        Assert.Equal("-K1:14", Assert.Single(table.Items.Cast<WireListEntry>()).From);

        Assert.Equal(["-K1", "-K2"], document.DeviceList.Select(d => d.Tag));
        Assert.Equal(["-K1:13 ", "-K1:14 1", "-K2:13 1", "-K2:14 "], document.TerminalList.Select(t => $"{t.Device}:{t.Terminal} {t.WireNumbers}"));
        foreach (var type in new[] { typeof(DeviceListEntry), typeof(WireListEntry), typeof(TerminalListEntry) })
            Assert.DoesNotContain(type.GetProperties(), p => p.CanWrite);
    });

    // A coil with an earth inside and one outside, of which only one may be used.
    private static DeviceDefinition TwoEarths() => Def("solenoid-valve") is var valve ? valve with
    {
        Id = "own-solenoid", Terminals = [.. valve.Terminals, new("PE EXT", "PE EXT", "", TerminalSide.Bottom, SignalType.Earth) { Offset = 60 }], TerminalChoices = [["PE", "PE EXT"]],
    } : null!;

    [Fact]
    public void Only_one_terminal_of_a_choice_gets_a_wire()
    {
        var document = new WiringDocument();
        var valve = document.AddDevice(TwoEarths(), new Point(0, 0));
        var relay = document.AddDevice(Def("solenoid-valve"), new Point(300, 0));
        IReadOnlyList<DiagramIssue> Issues() => [.. new TerminalChoiceRule().Check(document.State)];
        Assert.Empty(Issues()); // no wires yet

        document.Connect(new(valve.Id, "A1"), new(relay.Id, "A1"));
        var issue = Assert.Single(Issues());
        Assert.Equal((IssueSeverity.Warning, valve.Id), (issue.Severity, Assert.Single(issue.ItemIds)));
        Assert.EndsWith("has no wire on PE or PE EXT. One of them is needed.", issue.Message);

        document.Connect(new(relay.Id, "PE"), new(valve.Id, "PE EXT"));
        Assert.Empty(Issues());
        document.Connect(new(valve.Id, "PE"), new(relay.Id, "PE"));
        issue = Assert.Single(Issues());
        Assert.Equal(IssueSeverity.Error, issue.Severity);
        Assert.EndsWith("has wires on PE and PE EXT. Only one of them may be used.", issue.Message);

        document.Delete([document.Wires[1].Id]);
        Assert.Empty(Issues()); // only PE is left
    }

    [Fact]
    public void Terminal_choices_are_checked_in_the_editor() => Wpf.Run(window =>
    {
        Assert.All(Library.Definitions, d => Assert.All(d.TerminalChoices.SelectMany(g => g), id => Assert.NotNull(d.FindTerminal(id))));

        var document = new WiringDocument();
        var valve = document.AddDevice(TwoEarths(), new Point(100, 100));
        document.Connect(new(valve.Id, "PE"), new(valve.Id, "PE EXT"));
        var (diagram, _) = Show(window, document);
        Assert.Contains("Only one of them may be used", Assert.Single(diagram.Issues).Message);
    });

    private sealed class TagRule(string required) : IDiagramRule
    {
        public string Required { get; set; } = required;
        public IEnumerable<DiagramIssue> Check(DiagramState state) => state.Devices.Where(d => !d.Tag.StartsWith(Required))
            .Select(d => new DiagramIssue(IssueSeverity.Info, "Tag", [d.Id]) { Reference = new("House rules", Clause: "7") });
    }

    [Fact]
    public void An_app_can_add_and_remove_rules() => Wpf.Run(window =>
    {
        var (diagram, _) = Show(window, TwoContacts().Document);
        Assert.Empty(diagram.Issues);
        var rule = new TagRule("=");
        diagram.Rules.Add(rule);
        Wpf.Settle();
        Assert.Equal(2, diagram.Issues.Count);
        Assert.Equal("House rules, 7", diagram.Issues[0].Reference!.ToString());
        diagram.Document.SetTag("d1", "=K1");
        Assert.Equal(["d2"], Assert.Single(diagram.Issues).ItemIds);
        rule.Required = "-";
        diagram.RunRules();
        Assert.Equal(["d1"], Assert.Single(diagram.Issues).ItemIds);
        diagram.Rules.Remove(rule);
        Assert.Empty(diagram.Issues);
    });

    [Fact]
    public void Symbol_styles_share_terminals_and_fall_back()
    {
        var contact = Def("contact-no");
        Assert.NotEqual(contact.DrawingFor(SymbolStyle.Iec), contact.DrawingFor(SymbolStyle.NorthAmerican));
        Assert.Equal(Def("motor-3ph").DrawingFor(SymbolStyle.Iec), Def("motor-3ph").DrawingFor(SymbolStyle.NorthAmerican));
        Assert.Null(Def("demo-supply").DrawingFor(SymbolStyle.NorthAmerican));
        foreach (var definition in Library.Definitions.Where(d => d.AlternativeSymbols is not null))
            Assert.All(definition.AlternativeSymbols!.Values, s => Assert.True(new Rect(definition.Size).Contains(Geometry.Parse(s.Path).Bounds)));
    }

    [Fact]
    public void An_app_can_register_a_device_while_the_editor_is_open() => Wpf.Run(window =>
    {
        var (diagram, _) = Show(window);
        diagram.Library!.Add(new DeviceDefinition("acme", "Acme relay", "Acme", [new("A1", "A1", "Coil", TerminalSide.Top, SignalType.Coil)]));
        Wpf.Settle();
        Assert.Contains(diagram.DeviceList!.Cast<DeviceDefinition>(), d => d.Id == "acme");
        diagram.AddDevice(diagram.Library.Find("acme")!);
        Assert.Equal("acme", DiagramJson.Load(DiagramJson.Save(diagram.Document), diagram.Library).Devices[0].Definition.Id);
    });

    [Fact]
    public void Every_wire_color_has_a_palette_brush() => Wpf.Run(window =>
    {
        foreach (var color in WireColors.All.Where(c => c.Code.Length == 2))
            Assert.IsType<SolidColorBrush>(window.TryFindResource("Ui.Brush.Wire." + color.Code));
    });
}
