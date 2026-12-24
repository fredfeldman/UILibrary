using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using UILibrary.Wpf.Diagrams;

namespace UILibrary.Gallery.Pages;

public partial class DiagramPage : UserControl
{
    private const string FileFilter = "Wiring diagram (*.json)|*.json";

    // Arbitrary colors that only show how a profile works. A real one comes from the standard an app designs to.
    private static readonly WireColorProfile ExampleColors = new("Gallery colors", new Dictionary<CircuitType, string>
    {
        [CircuitType.Power] = "OG", [CircuitType.AcControl] = "VT", [CircuitType.DcControl] = "TQ",
        [CircuitType.Neutral] = "GY", [CircuitType.ExternallyPowered] = "PK",
    }, isExample: true);

    public DiagramPage()
    {
        InitializeComponent();
        Diagram.Library = DemoDevices.CreateLibrary();
        Diagram.Document = SamplePanel(Diagram.Library);
    }

    /// <summary>A pump starter and a compressor drive with a controller, of an invented maker. It shows the editor; it is not a design to build from.</summary>
    private static WiringDocument SamplePanel(DeviceLibrary library)
    {
        var document = new WiringDocument
        {
            ColorProfile = ExampleColors, Sheet = new DiagramSheet(PaperSizes.Find("A3")!),
            Watermark = new DiagramWatermark { Text = new("DRAFT") },
            Legend = new ProjectLegend { Details = ProjectLegend.EmptyDetails.SetItem(0, new("Project", "Sample pump panel")).SetItem(2, new("Revision", "A")) },
        };
        // The devices below are placed around the origin, and the page starts there.
        var margin = new Vector(220, 160);
        DiagramDevice Add(string type, double x, double y, string tag) => document.AddDevice(library.Find(type)!, new Point(x, y) + margin, tag);
        void Wire(DiagramDevice a, string from, DiagramDevice b, string to, CircuitType circuit, double? volts, WireSize size, string? color = null)
        {
            var wire = document.Connect(new(a.Id, from), new(b.Id, to));
            document.UpdateWire(wire.Id, w => w with { Circuit = circuit, Voltage = volts, Size = size, ColorOverride = color });
        }

        var x1 = Add("terminal-strip-10", 60, -80, "-X1");
        var q1 = Add("breaker-3p", 60, 60, "-Q1");
        var k1 = Add("contactor-3p", 20, 220, "-K1");
        var m1 = Add("motor-3ph", 60, 380, "-M1");
        var f1 = Add("breaker-1p", 260, 60, "-F1");
        var g1 = Add("supply-24v", 260, 200, "-G1");
        var f2 = Add("fuse", 270, 340, "-F2");
        var a1 = Add("demo-controller", 480, 160, "-A1");
        var a2 = Add("demo-io-8", 560, 500, "-A2");
        var s1 = Add("button-no", 1040, 20, "-S1");
        var p1 = Add("lamp", 460, 420, "-P1");
        var q2 = Add("breaker-3p", -120, 60, "-Q2");
        var t1 = Add("demo-drive", -120, 560, "-T1");
        var m2 = Add("demo-compressor", 600, 790, "-M2");

        var (thick, thin, signal) = (WireSize.Mm2(2.5), WireSize.Mm2(1.5), WireSize.Mm2(0.5));
        foreach (var (strip, breaker) in new[] { ("1b", "1"), ("2b", "3"), ("3b", "5") }) Wire(x1, strip, q1, breaker, CircuitType.Power, 400, thick);
        foreach (var (breaker, contactor) in new[] { ("2", "1"), ("4", "3"), ("6", "5") }) Wire(q1, breaker, k1, contactor, CircuitType.Power, 400, thick);
        foreach (var (contactor, motor) in new[] { ("2", "U"), ("4", "V"), ("6", "W") }) Wire(k1, contactor, m1, motor, CircuitType.Power, 400, thick);
        Wire(x1, "10b", m1, "PE", CircuitType.ProtectiveEarth, null, thick, color: "GNYE");
        Wire(x1, "6b", f1, "1", CircuitType.Power, 230, thin);
        Wire(f1, "2", g1, "L", CircuitType.Power, 230, thin);
        Wire(x1, "7b", g1, "N", CircuitType.Neutral, 230, thin);
        Wire(x1, "9b", g1, "PE", CircuitType.ProtectiveEarth, null, thin, color: "GNYE");
        Wire(g1, "+", f2, "1", CircuitType.DcControl, 24, thin);
        Wire(f2, "2", a1, "1", CircuitType.DcControl, 24, thin);
        Wire(g1, "-", a1, "2", CircuitType.DcControl, 24, thin);
        Wire(f2, "2", a1, "31", CircuitType.DcControl, 24, thin);
        Wire(a1, "32", k1, "A1", CircuitType.DcControl, 24, thin);
        Wire(k1, "A2", g1, "-", CircuitType.DcControl, 24, thin);
        Wire(f2, "2", a1, "33", CircuitType.DcControl, 24, thin);
        Wire(a1, "34", p1, "X1", CircuitType.DcControl, 24, thin);
        Wire(p1, "X2", g1, "-", CircuitType.DcControl, 24, thin);
        Wire(a1, "13", s1, "13", CircuitType.DcControl, null, signal);
        Wire(s1, "14", a1, "11", CircuitType.DcControl, null, signal);
        // The controller starts the drive and sets its speed. The drive's stop input is left for the designer.
        foreach (var (strip, breaker, drive) in new[] { ("1b", "1", "L1"), ("2b", "3", "L2"), ("3b", "5", "L3") })
        {
            Wire(x1, strip, q2, breaker, CircuitType.Power, 400, thick);
            Wire(q2, (int.Parse(breaker) + 1).ToString(), t1, drive, CircuitType.Power, 400, thick);
        }
        Wire(x1, "10b", t1, "PE", CircuitType.ProtectiveEarth, null, thick, color: "GNYE");
        foreach (var (drive, motor) in new[] { ("U", "U"), ("V", "V"), ("W", "W") }) Wire(t1, drive, m2, motor, CircuitType.Power, 400, thick);
        Wire(t1, "MPE", m2, "PE", CircuitType.ProtectiveEarth, null, thick, color: "GNYE");
        Wire(t1, "1", a1, "35", CircuitType.DcControl, 24, signal);
        Wire(a1, "36", t1, "3", CircuitType.DcControl, 24, signal);
        Wire(a1, "41", t1, "6", CircuitType.DcControl, 10, signal);
        Wire(a1, "42", t1, "7", CircuitType.DcControl, 10, signal);
        document.Connect(new(a1.Id, "BUS-R"), new(a2.Id, "BUS-L"));
        void Note(double x, double y, double width, string text)
        {
            var note = document.AddText(text, new Point(x, y) + margin, width);
            document.UpdateText(note.Id, t => t with { HasFrame = true });
        }
        Note(-110, 820, 260, "The stop input of -T1 is left open. The designer decides how the drive is stopped.");
        document.ClearHistory();
        return document;
    }

    private void OnSymbols(object sender, RoutedEventArgs e) =>
        Diagram.Document.SymbolStyle = Diagram.Document.SymbolStyle == SymbolStyle.Iec ? SymbolStyle.NorthAmerican : SymbolStyle.Iec;

    private void OnSave(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog { Filter = FileFilter, FileName = "panel.json" };
        if (dialog.ShowDialog() != true) return;
        try { File.WriteAllText(dialog.FileName, DiagramJson.Save(Diagram.Document)); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { Report(error); }
    }

    private void OnOpen(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = FileFilter };
        if (dialog.ShowDialog() != true) return;
        try { Diagram.Document = DiagramJson.Load(File.ReadAllText(dialog.FileName), Diagram.Library!); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException) { Report(error); }
    }

    private static void Report(Exception error) => MessageBox.Show(error.Message, "Wiring diagram", MessageBoxButton.OK, MessageBoxImage.Warning);
}
