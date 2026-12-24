using System.Windows;
using System.Windows.Controls;
using UILibrary.Wpf.Diagrams;

namespace UILibrary.Gallery.Pages;

public partial class PipingPage : UserControl
{
    public PipingPage()
    {
        InitializeComponent();
        Diagram.Library = DemoDevices.CreatePiping();
        Diagram.Document = SampleCircuit(Diagram.Library);
    }

    /// <summary>A small direct expansion circuit. It shows the editor; it is not a design to build from.</summary>
    internal static WiringDocument SampleCircuit(DeviceLibrary library)
    {
        var document = new WiringDocument
        {
            Sheet = new DiagramSheet(PaperSizes.Find("A3")!),
            Legend = new ProjectLegend { Details = ProjectLegend.EmptyDetails.SetItem(0, new("Project", "Sample cold room")).SetItem(2, new("Revision", "A")) },
        };
        DiagramDevice Add(string type, double x, double y, int rotation = 0)
        {
            var device = document.AddDevice(library.Find("pipe-" + type)!, new Point(x, y));
            document.Rotate([device.Id], rotation);
            return document.Devices.First(d => d.Id == device.Id);
        }
        void Pipe(DiagramDevice a, string from, DiagramDevice b, string to, string? size = null, PipeService? service = null)
        {
            var pipe = document.Connect(new(a.Id, from), new(b.Id, to));
            document.UpdateWire(pipe.Id, w => w with { PipeSize = size ?? w.PipeSize, Service = service ?? w.Service });
        }

        // Both rows flow to the right: compressor to condenser above, receiver to evaporator below.
        var accumulator = Add("accumulator", 120, 200);
        var suctionTee = Add("tee", 260, 220, 180);
        var transmitter = Add("instrument-pt", 260, 140);
        var compressor = Add("compressor-screw", 380, 200);
        var separator = Add("oil-separator", 560, 200);
        var check = Add("valve-check", 720, 220);
        var gaugeTee = Add("tee", 860, 220, 180);
        var gauge = Add("instrument-pi", 860, 140);
        var condenser = Add("condenser-air", 1000, 200);
        var receiver = Add("receiver", 180, 500);
        var relief = Add("valve-safety", 270, 410);
        var vent = Add("vent", 400, 380);
        var stop = Add("valve-ball", 400, 620);
        var drier = Add("filter-drier", 540, 620);
        var glass = Add("sight-glass", 680, 620);
        var solenoid = Add("demo-solenoid", 820, 600);
        var expansion = Add("valve-expansion-electronic", 960, 600);
        var cooler = Add("air-cooler", 1140, 560);

        Pipe(accumulator, "OUT", suctionTee, "2", "2 1/8 in");
        Pipe(suctionTee, "3", transmitter, "1", "1/4 in");
        Pipe(suctionTee, "1", compressor, "IN", "2 1/8 in");
        Pipe(compressor, "OUT", separator, "IN", "1 5/8 in");
        Pipe(separator, "OIL", compressor, "OIL", "3/8 in");
        Pipe(separator, "OUT", check, "IN", "1 5/8 in");
        Pipe(check, "OUT", gaugeTee, "2");
        Pipe(gaugeTee, "3", gauge, "1", "1/4 in");
        Pipe(gaugeTee, "1", condenser, "IN", "1 5/8 in");
        Pipe(condenser, "OUT", receiver, "IN", "1 1/8 in");
        Pipe(receiver, "PSV", relief, "IN", "3/4 in");
        Pipe(relief, "OUT", vent, "1", "1 in");
        Pipe(receiver, "OUT", stop, "1", "7/8 in");
        Pipe(stop, "2", drier, "IN");
        Pipe(drier, "OUT", glass, "1");
        Pipe(glass, "2", solenoid, "IN");
        Pipe(solenoid, "OUT", expansion, "IN");
        Pipe(expansion, "OUT", cooler, "IN", "1 1/8 in", PipeService.LowPressureLiquid);
        Pipe(cooler, "OUT", accumulator, "IN", "2 1/8 in");
        document.ClearHistory();
        return document;
    }

    /// <summary>Every component of a library, with its name.</summary>
    internal static WiringDocument Catalog(DeviceLibrary library)
    {
        var document = new WiringDocument();
        var (x, y, tallest) = (0.0, 0.0, 0.0);
        foreach (var definition in library.Definitions)
        {
            if (x > 1500) (x, y, tallest) = (0, y + tallest + 60, 0);
            document.AddDevice(definition, new Point(x, y));
            x += definition.Size.Width + 80;
            tallest = Math.Max(tallest, definition.Size.Height);
        }
        document.ClearHistory();
        return document;
    }
}
