using System.IO;
using System.Windows;
using System.Windows.Media;
using UILibrary.Wpf.Diagrams;

namespace UILibrary.Wpf.Tests;

public class PipingTests
{
    private static readonly DeviceLibrary Library = MakeLibrary();

    // With the valve of an invented maker, and one with a line for its pilot.
    private static DeviceLibrary MakeLibrary()
    {
        var library = Gallery.DemoDevices.CreatePiping();
        var valve = library.Find("pipe-valve-motor")!;
        library.Add(valve with { Id = "pipe-own-pilot", PipeRun = PipeRun.None, Symbol = valve.Symbol + "M30,0 V5 ",
            Terminals = [.. valve.Terminals.Select(t => t with { Service = PipeService.Suction }), new("PILOT", "PILOT", "", TerminalSide.Top, SignalType.Pipe) { Offset = 30, Flow = PortFlow.In }] });
        return library;
    }

    private readonly WiringDocument _document = new();
    private double _x;

    private DiagramDevice Add(string type) => _document.AddDevice(Library.Find("pipe-" + type)!, new Point(_x += 200, 0));
    private DiagramWire Pipe(DiagramDevice a, string from, DiagramDevice b, string to) => _document.Connect(new(a.Id, from), new(b.Id, to));
    private DiagramWire Now(DiagramWire pipe) => _document.Wires.First(w => w.Id == pipe.Id);
    private List<string> Issues() => [.. new PipeRule().Check(_document.State).Select(i => i.Message)];

    [Fact]
    public void Every_component_has_ports_on_its_edge_that_its_drawing_reaches()
    {
        Assert.True(PipingSymbols.All.Count > 60);
        foreach (var definition in Library.Definitions)
        {
            Assert.True(definition.Width % 20 == 0 && definition.Height % 20 == 0, definition.Id);
            var path = Geometry.Parse(definition.Symbol + " " + definition.SymbolPipe);
            var box = new Rect(definition.Size);
            Assert.True(box.Contains(path.Bounds), $"{definition.Id} is drawn outside its size");
            if (definition.SymbolBody is { } body) Assert.True(box.Contains(Geometry.Parse(body).Bounds), definition.Id);
            Assert.NotEmpty(definition.Terminals);
            foreach (var port in definition.Terminals)
            {
                Assert.Equal(SignalType.Pipe, port.Signal);
                var at = definition.PositionOf(port);
                Assert.True(at.X % 10 == 0 && at.Y % 10 == 0, $"{definition.Id}:{port.Id} is off the grid");
                // The external equalizer of an expansion valve is optional and has no lead of its own.
                if (port.Id == "EQ" && definition.Symbol == Library.Find("pipe-valve-expansion")!.Symbol) continue;
                Assert.True(path.StrokeContains(new Pen(Brushes.Black, 2), at), $"no line reaches {definition.Id}:{port.Id}");
            }
        }
    }

    [Fact]
    public void Piping_and_wiring_components_can_share_a_library()
    {
        var both = DeviceLibrary.CreateDefault();
        Assert.DoesNotContain(both.Definitions, d => d.Terminals.Any(t => t.Signal == SignalType.Pipe));
        foreach (var definition in Library.Definitions) both.Add(definition);
        Assert.NotNull(both.Find("pipe-tee"));
    }

    [Fact]
    public void Hot_gas_of_a_pilot_line_does_not_mark_the_suction_line()
    {
        DiagramDevice valve = Add("own-pilot"), tee = Add("tee"), before = Add("valve"), after = Add("valve");
        var pilot = Pipe(tee, "3", valve, "PILOT");
        _document.UpdateWire(pilot.Id, w => w with { Service = PipeService.HotGas });
        var suction = Pipe(before, "2", valve, "IN");
        var outlet = Pipe(valve, "OUT", after, "1");
        Assert.Equal((PipeService.Suction, PipeService.Suction, PipeService.HotGas), (Now(suction).Service, Now(outlet).Service, Now(pilot).Service));
    }

    [Fact]
    public void Parts_list_and_selection_show_the_maker_of_a_valve_without_a_code_number()
    {
        var valve = Add("demo-solenoid");
        Add("demo-solenoid");
        Add("valve-solenoid");
        Assert.Equal(["Sample Works 2", " 1"], _document.PartsList.OrderByDescending(p => p.Quantity).Select(p => $"{p.Manufacturer} {p.Quantity}"));
        Wpf.Run(window =>
        {
            var diagram = new UiWiringDiagram { Library = Library, Document = _document };
            window.Content = diagram;
            Wpf.Settle();
            diagram.Select([valve.Id]);
            Assert.Equal("Sample Works", diagram.Selection.PartText);
            Assert.StartsWith("Data from Made up", diagram.Selection.Source);
        });
    }

    [Fact]
    public void A_port_only_takes_one_pipe_and_no_wire()
    {
        DiagramDevice valve = Add("valve"), other = Add("valve"), third = Add("valve");
        var lamp = _document.AddDevice(DeviceLibrary.CreateDefault().Find("lamp")!, new Point(0, 300));
        Assert.Equal("A pipe port only joins another pipe port.", _document.WhyNotConnect(new(valve.Id, "2"), new(lamp.Id, "X1")));
        Pipe(valve, "2", other, "1");
        Assert.StartsWith("A port takes one pipe.", _document.WhyNotConnect(new(valve.Id, "2"), new(third.Id, "1")));
        Assert.Throws<InvalidOperationException>(() => Pipe(valve, "2", third, "1"));
    }

    [Fact]
    public void Tags_have_the_piping_form_and_fittings_have_none()
    {
        Assert.Equal(["SV-1", "SV-2", "PSV-1", ""], new[] { Add("valve-solenoid"), Add("valve-solenoid"), Add("valve-safety"), Add("tee") }.Select(d => d.Tag));
    }

    [Fact]
    public void A_pipe_flows_from_outlet_to_inlet_whichever_end_it_is_drawn_from()
    {
        DiagramDevice compressor = Add("compressor"), condenser = Add("condenser-air"), valve = Add("valve");
        var pipe = Pipe(condenser, "IN", compressor, "OUT");
        Assert.Equal((compressor.Id, condenser.Id), (pipe.From.DeviceId, pipe.To.DeviceId));
        Assert.Equal(PipeService.Discharge, pipe.Service);
        Assert.Equal(compressor.Id, Pipe(valve, "2", compressor, "IN").To.DeviceId);
        Assert.Equal(condenser.Id, Pipe(valve, "1", condenser, "OUT").From.DeviceId);
    }

    [Fact]
    public void A_line_keeps_number_and_size_through_a_valve_and_only_its_fluid_through_a_tee()
    {
        DiagramDevice receiver = Add("receiver"), valve = Add("valve"), drier = Add("filter-drier"), tee = Add("tee"), gauge = Add("instrument-pi");
        var first = Pipe(receiver, "OUT", valve, "1");
        _document.UpdateWire(first.Id, w => w with { PipeSize = "7/8 in" });
        var second = Pipe(valve, "2", drier, "IN");
        var third = Pipe(drier, "OUT", tee, "1");
        var branch = Pipe(tee, "3", gauge, "1");
        Assert.Equal((first.Number, "7/8 in", PipeService.Liquid), (second.Number, second.PipeSize, second.Service));
        Assert.Equal(first.Number, third.Number);
        Assert.NotEqual(first.Number, branch.Number);
        Assert.Equal((null, PipeService.Liquid), (branch.PipeSize, branch.Service));
    }

    [Fact]
    public void Pipes_drawn_before_their_fluid_is_known_get_it_later_in_one_step()
    {
        DiagramDevice valve = Add("valve"), tee = Add("tee"), other = Add("valve"), evaporator = Add("air-cooler"), beyond = Add("valve");
        DiagramWire a = Pipe(valve, "2", tee, "1"), b = Pipe(tee, "2", other, "1"), c = Pipe(beyond, "2", evaporator, "IN");
        Assert.All(new[] { a, b, c }, p => Assert.Equal(PipeService.Unspecified, p.Service));
        Pipe(evaporator, "OUT", valve, "1");
        Assert.Equal((PipeService.Suction, PipeService.Suction), (Now(a).Service!.Value, Now(b).Service!.Value));
        Assert.Equal(PipeService.Unspecified, Now(c).Service); // the other side of the evaporator
        _document.Undo();
        Assert.Equal(PipeService.Unspecified, Now(a).Service);
        Assert.Equal(3, _document.Wires.Count);
    }

    [Fact]
    public void Reversing_turns_the_arrow_and_keeps_the_way_it_was_drawn()
    {
        DiagramDevice a = Add("valve"), b = Add("valve");
        var pipe = Pipe(a, "2", b, "1");
        _document.MoveWirePart(pipe.Id, 0, 80);
        Assert.NotNull(Now(pipe).Path);
        var route = _document.RouteOf(pipe.Id);
        _document.ReversePipes([pipe.Id]);
        Assert.Equal((b.Id, a.Id), (Now(pipe).From.DeviceId, Now(pipe).To.DeviceId));
        Assert.Equal(route.Reverse(), _document.RouteOf(pipe.Id));
        _document.Undo();
        Assert.Equal(a.Id, Now(pipe).From.DeviceId);
    }

    [Fact]
    public void Wires_and_pipes_do_not_take_each_others_values()
    {
        var pipe = Pipe(Add("valve"), "2", Add("valve"), "1");
        Assert.Throws<ArgumentException>(() => _document.UpdateWire(pipe.Id, w => w with { Circuit = CircuitType.Power }));
        Assert.Throws<ArgumentException>(() => _document.UpdateWire(pipe.Id, w => w with { Service = null }));
        Assert.Throws<ArgumentException>(() => _document.UpdateWire(pipe.Id, w => w with { PipeSize = " " }));
    }

    [Fact]
    public void The_check_finds_wrong_directions_wrong_services_and_open_ports()
    {
        DiagramDevice compressor = Add("compressor"), check = Add("valve-check"), other = Add("compressor");
        Assert.Empty(Issues());
        var pipe = Pipe(compressor, "OUT", check, "IN");
        Assert.Equal("Ports without a pipe: C-1:IN, CV-1:OUT.", Assert.Single(Issues()));
        _document.ReversePipes([pipe.Id]);
        Assert.Contains("The arrow from CV-1:IN to C-1:OUT goes against the flow. Reverse the pipe.", Issues());
        _document.ReversePipes([pipe.Id]);
        _document.UpdateWire(pipe.Id, w => w with { Service = PipeService.Liquid });
        Assert.Contains("C-1:OUT is for discharge, but its pipe is marked liquid.", Issues());
        Pipe(check, "OUT", other, "OUT");
        Assert.Contains(Issues(), m => m.EndsWith("are both outlets."));
    }

    [Fact]
    public void Lists_keep_pipes_and_wires_apart()
    {
        DiagramDevice a = Add("valve"), tee = Add("tee");
        Add("tee");
        var pipe = Pipe(a, "2", tee, "1");
        _document.UpdateWire(pipe.Id, w => w with { PipeSize = "DN 25", Length = 3, Service = PipeService.Oil });
        Assert.Empty(_document.WireList);
        Assert.Empty(_document.TerminalList);
        Assert.Empty(_document.State.FindPotentials());
        var row = Assert.Single(_document.PipeList);
        Assert.Equal(("1", "V-1:2", "Oil", "DN 25", 3.0, "BN"), (row.Number, row.From, row.Service, row.Size, row.Length, row.Color));
        Assert.Equal(2, _document.PartsList.Single(p => p.Description == "Tee").Quantity);
    }

    [Fact]
    public void Saving_keeps_pipes()
    {
        var pipe = Pipe(Add("compressor"), "OUT", Add("condenser-air"), "IN");
        _document.UpdateWire(pipe.Id, w => w with { PipeSize = "1 5/8 in", Length = 4, ColorOverride = "OG" });
        var json = DiagramJson.Save(_document);
        Assert.Equal(_document.State.Wires, DiagramJson.Load(json, Library).State.Wires);
        // A pipe without a service would be a wire between pipe ports.
        var broken = json.Replace("\"service\": \"discharge\",", "").Replace("\"pipeSize\": \"1 5/8 in\"", "\"pipeSize\": null");
        Assert.NotEqual(json, broken);
        Assert.Throws<InvalidDataException>(() => DiagramJson.Load(broken, Library));
    }

    [Fact]
    public void The_legend_explains_pipe_colors()
    {
        Pipe(Add("compressor"), "OUT", Add("condenser-air"), "IN");
        _document.Sheet = new DiagramSheet(PaperSizes.Find("A3")!);
        _document.Legend = new ProjectLegend { ShowSymbols = false, ShowDetails = false };
        Assert.Equal(["Pipe colors used", "Discharge"], LegendLayout.Contents(_document.State).Select(i => i.Text));
    }

    [Fact]
    public void The_inspector_edits_a_pipe() => Wpf.Run(window =>
    {
        var pipe = Pipe(Add("compressor"), "OUT", Add("tee"), "1");
        var diagram = new UiWiringDiagram { Library = Library, Document = _document };
        window.Content = diagram;
        Wpf.Settle();
        diagram.Select(pipe.Id);
        Wpf.Settle();
        Assert.True(diagram.Selection is { HasPipe: true, HasWire: false, Title: "Pipe" });
        diagram.Selection.PipeSize = " DN 40 ";
        diagram.Selection.Service = PipeService.HotGas;
        Assert.Equal(("DN 40", PipeService.HotGas), (Now(pipe).PipeSize, Now(pipe).Service!.Value));
        Assert.True(UiWiringDiagram.ReversePipeCommand.CanExecute(null, diagram));
        UiWiringDiagram.ReversePipeCommand.Execute(null, diagram);
        Assert.Equal(pipe.To, Now(pipe).From);
        Wpf.Settle();
    });
}
