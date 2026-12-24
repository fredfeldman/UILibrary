using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Xml.Linq;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Projects;
using UILibrary.Wpf.Reports;

namespace UILibrary.Wpf.Tests;

public class ProjectTests
{
    private static readonly DeviceLibrary Library = DeviceLibrary.CreateDefault();

    private static DiagramDevice Add(ProjectSheet sheet, string id, double x, double y = 200, string? tag = null) => sheet.Document.AddDevice(Library.Find(id)!, new(x, y), tag);
    private static void Wire(ProjectSheet sheet, DiagramDevice from, string a, DiagramDevice to, string b) => sheet.Document.Connect(new(from.Id, a), new(to.Id, b));

    private static WiringProject TwoSheets(out DiagramDevice fuse, out DiagramDevice lamp)
    {
        var project = new WiringProject(Library);
        var (one, two) = (project.AddSheet("Power"), project.AddSheet("Control"));
        fuse = Add(one, "fuse", 200);
        lamp = Add(two, "lamp", 200);
        var down = one.Document.AddDevice(OffPageReferences.Down, new(200, 400), "L1");
        var up = two.Document.AddDevice(OffPageReferences.Up, new(200, 100), "L1");
        Wire(one, fuse, "2", down, OffPageReferences.Terminal);
        Wire(two, up, OffPageReferences.Terminal, lamp, "X1");
        return project;
    }

    [Fact]
    public void Kinds_do_not_depend_on_a_heading_that_someone_renames()
    {
        // When a category is renamed or added, look at DeviceKinds.Of, then correct this list.
        string[] other = ["Protection", "Switching", "Supply", "Current transformers", "Drives and starters", "Control and network", "Contactors", "Overload relays", "Motor breakers",
            "Control relays", "Time relays", "Power supplies", "Circuit breakers", "Surge protection"];
        foreach (var d in Library.Definitions.Where(d => d.Kind == DeviceKind.Other)) Assert.Contains(d.Category, other);
        foreach (var kind in Enum.GetValues<DeviceKind>().Except([DeviceKind.Piping, DeviceKind.Controller, DeviceKind.PressureTransmitter])) Assert.Contains(Library.Definitions, d => d.Kind == kind);
        Assert.All(DeviceLibrary.CreatePiping().Definitions, d => Assert.False(d.IsOnPlate, d.Name));
        // The library has none of these two. An app sets the kind of its own.
        Assert.Equal(DeviceKind.Valve, new DeviceDefinition("own", "Own", "Mine", []) { Kind = DeviceKind.Valve }.Kind);
    }

    [Fact]
    public void A_potential_goes_on_through_references()
    {
        var project = TwoSheets(out var fuse, out var lamp);
        var index = project.Index;
        var net = index.NetOf(index.ComponentOf(project.Sheets[0], fuse.Id)!, "2");
        Assert.Contains(net.Ends, e => e.Component.Tag == lamp.Tag && e.Terminal.Id == "X1");
        project.RenumberWires();
        Assert.Equal(["1", "1"], project.Sheets.SelectMany(s => s.Document.Wires).Select(w => w.Number));
        var wire = Assert.Single(ProjectLists.Wires(project.Index)); // drawn in two parts, but one wire
        Assert.Equal((fuse.Tag + ":2", lamp.Tag + ":X1"), (wire.From, wire.To));
        Assert.DoesNotContain(ProjectChecks.Run(project), i => i.Severity == IssueSeverity.Error);

        project.Sheets[1].Document.Delete([lamp.Id]);
        project.Sheets[1].Document.Delete(project.Sheets[1].Document.Devices.Select(d => d.Id));
        Assert.Contains(ProjectChecks.Run(project), i => i.Message.Contains("L1") && i.Message.Contains("leads nowhere"));
    }

    [Fact]
    public void Parts_count_the_same_in_a_project_and_on_a_drawing()
    {
        var project = new WiringProject(Library);
        var sheet = project.AddSheet("All");
        var part = Library.Definitions.First(d => d.PartNumber is not null && d.Category == "Control relays").Id;
        Add(sheet, "terminal", 100, 200, "-X1");
        Add(sheet, "terminal", 200, 200, "-X1");
        Add(sheet, part, 400, 200, "-K1");
        Add(sheet, part, 700, 200, "-K1");
        Add(sheet, "relay-coil", 1000, 200, "-K2");
        Add(sheet, "contact-no", 1100, 200, "-K2");
        sheet.Document.AddDevice(OffPageReferences.Up, new(1200, 400), "L1");
        IEnumerable<(string, int, string)> drawing = sheet.Document.PartsList.Select(p => (p.PartNumber ?? p.Description, p.Quantity, p.Tags)).Order();
        Assert.Equal(drawing, ProjectLists.Bom(project.Index).Select(p => (p.PartNumber != "" ? p.PartNumber : p.Description, p.Quantity, p.Tags)).Order());
        Assert.Contains(ProjectLists.Bom(project.Index), p => p.Quantity == 2 && p.Tags == "-X1");

        // What the user enters for a tag holds for all its terminals.
        project.SetPart(project.Index.Components.Single(c => c.Tag == "-X1").Key, new("Maker", "T-4"));
        Assert.Equal(2, ProjectLists.Bom(project.Index).Single(p => p.PartNumber == "T-4").Quantity);
        project.SetPart(project.Index.Components.Single(c => c.Tag == "-K2").Key, new("Maker", "R-1"));
        Assert.Equal(1, ProjectLists.Bom(project.Index).Single(p => p.PartNumber == "R-1").Quantity);
    }

    private sealed class Mine(DeviceLibrary library) : WiringProject(library)
    {
        public List<string> Moved { get; } = [];
        public override System.Collections.Immutable.ImmutableList<LegendDetail> TitleBlock(string sheet) => [new("Job", "42"), new("Sheet", sheet)];
        protected override void OnComponentsMoved(IReadOnlyDictionary<string, string> keys) => Moved.AddRange(keys.Values);
    }

    [Fact]
    public void An_app_can_add_its_own_data()
    {
        var project = new Mine(Library);
        var (one, two) = (project.AddSheet("One"), project.AddSheet("Two"));
        Assert.Equal(["42", "2  Two"], two.Document.Legend!.Details.Select(d => d.Value));
        var lamp = Add(one, "lamp", 300);
        project.MoveDevices(one, [lamp.Id], two);
        Assert.Equal([project.Index.Components.Single().Key], project.Moved);
        Assert.Throws<ArgumentException>(() => project.Attach(new ProjectSheet(one.Id, "Again", new WiringDocument())));
    }

    [Fact]
    public void Undo_on_a_drawing_never_brings_back_an_old_title_block()
    {
        var project = new WiringProject(Library);
        var (one, two) = (project.AddSheet("Power"), project.AddSheet("Control"));
        string Title(ProjectSheet sheet) => sheet.Document.Legend!.Details.Single(d => d.Name == "Sheet").Value;
        project.RenameSheet(one, "Supply");
        Assert.Equal(("1  Supply", false, false), (Title(one), one.Document.CanUndo, two.Document.CanUndo));

        Add(one, "fuse", 200);
        Add(one, "fuse", 400);
        one.Document.Undo();
        project.MoveSheet(one, 1);
        Assert.Equal(("2  Supply", "1  Control"), (Title(one), Title(two)));
        Assert.True(one.Document.CanRedo); // it was no edit of the drawing
        one.Document.Redo();
        Assert.Equal((2, "2  Supply"), (one.Document.Devices.Count, Title(one)));
        one.Document.Undo();
        one.Document.Undo();
        Assert.Equal((0, "2  Supply", false), (one.Document.Devices.Count, Title(one), one.Document.CanUndo));

        // What the user does with the legend itself is an edit as before.
        one.Document.Legend = null;
        project.RenameSheet(one, "Mains");
        Assert.Null(one.Document.Legend);
        one.Document.Undo();
        Assert.Equal("2  Mains", Title(one));
        Assert.Throws<ArgumentException>(() => one.Document.ReplaceLegendDetails([new(null!)]));
    }

    [Fact]
    public void Undo_on_a_drawing_never_brings_back_old_wire_colors_or_symbols()
    {
        var project = new WiringProject(Library);
        var (one, two) = (project.AddSheet("Power"), project.AddSheet("Control"));
        Add(one, "fuse", 200);
        Add(one, "fuse", 400);
        one.Document.Undo();
        var colors = new WireColorProfile("Project colors", new Dictionary<CircuitType, string>(), "BU");
        var other = project.Convention == DrawingConvention.Iec ? DrawingConvention.NorthAmerican : DrawingConvention.Iec;
        var changes = 0;
        one.Document.Changed += (_, _) => changes++;
        project.SetColors(colors);
        project.SetConvention(other);
        Assert.Equal(2, changes); // the views draw it again
        Assert.False(two.Document.CanUndo);
        Assert.True(one.Document.CanRedo); // it was no edit of the drawing

        void Check(int devices, bool canUndo)
        {
            Assert.Equal((devices, canUndo), (one.Document.Devices.Count, one.Document.CanUndo));
            Assert.All(project.Sheets, s => Assert.Equal((colors, Conventions.SymbolsOf(other)), (s.Document.ColorProfile, s.Document.SymbolStyle)));
        }
        Check(1, true);
        one.Document.Redo();
        Check(2, true);
        one.Document.Undo();
        one.Document.Undo();
        Check(0, false);

        // Set on the document itself, they are edits as before.
        one.Document.ColorProfile = WireColorProfile.Plain;
        one.Document.Undo();
        Check(0, false);
    }

    [Fact]
    public void A_workbook_can_have_many_sheets()
    {
        using var memory = new MemoryStream();
        UiExport.WriteExcel([new("List", ["Tag", "Qty"], [["-K1", 2], [null, 1.5]]), new("list", ["Tag"], []), new(new string('x', 40), ["A"], [["=1+1"]]), new(new string('x', 40), ["A"], [])], memory);
        using var zip = new ZipArchive(memory, ZipArchiveMode.Read);
        XDocument Part(string name) { using var s = zip.GetEntry(name)!.Open(); return XDocument.Load(s); }
        foreach (var entry in zip.Entries) Part(entry.FullName);
        XNamespace main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        var names = Part("xl/workbook.xml").Descendants(main + "sheet").Select(s => (string)s.Attribute("name")!).ToList();
        Assert.Equal(["List", "list (2)", new string('x', 31), new string('x', 27) + " (2)"], names);
        Assert.Equal(["Tag", "Qty", "-K1", "2", "1.5"], Part("xl/worksheets/sheet1.xml").Descendants(main + "c").Select(c => c.Value));
        Assert.Empty(Part("xl/worksheets/sheet3.xml").Descendants(main + "f"));
        Assert.Throws<ArgumentException>(() => UiExport.WriteExcel([], memory));
    }

    [Fact]
    public void Long_tables_go_on_over_pages() => Wpf.Run(_ =>
    {
        var pages = ReportPages.Of(new("Wires", ["No", "Text"], [.. Enumerable.Range(1, 200).Select(n => new object?[] { n, "Text " + n })]), "Wires", "Rev A");
        Assert.InRange(pages.Count, 4, 10);
        Assert.Single(ReportPages.Of(new("Empty", ["No"], []), "Empty"));
    });

    [Fact]
    public void The_plate_can_be_edited_without_a_project() => Wpf.Run(window =>
    {
        var layout = new PanelLayout();
        layout.Commit(LayoutState.Empty with { Items = [new("a", 100, 100, 100, 100) { OnRail = false }] });
        var plate = new UiPanelLayout { Layout = layout, LabelOf = key => new(key, "Own part") };
        window.Content = plate;
        Wpf.Settle();
        plate.Focus();
        plate.Selected = "a";
        plate.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(plate)!, 0, Key.Right) { RoutedEvent = Keyboard.KeyDownEvent });
        Assert.Equal(105, layout.State.Find("a")!.X);
        layout.Undo();
        Assert.Equal(100, layout.State.Find("a")!.X);
    });

    private sealed class Square : UiZoomSurface
    {
        public Point? Clicked;
        protected override Size? FitSize => new(100, 100);
        protected override void DrawContent(DrawingContext context, DrawingPalette palette) => context.DrawRectangle(palette.Fill, null, new(0, 0, 100, 100));
        protected override void Click(Point at) => Clicked = at;
    }

    [Fact]
    public void A_surface_zooms_pans_and_reports_clicks() => Wpf.Run(window =>
    {
        var surface = new Square();
        window.Content = surface;
        Wpf.Settle();
        var fit = surface.Zoom;
        Assert.True(fit > 0);
        surface.ZoomBy(0.5);
        Assert.Equal(fit / 2, surface.Zoom, 6);
        var at = surface.ToView(new(50, 50));
        surface.Press(MouseButton.Left, at);
        surface.Release(MouseButton.Left, at);
        Assert.Equal(50, surface.Clicked!.Value.X, 6);
        surface.Clicked = null;
        surface.Press(MouseButton.Left, at);
        surface.Move(at + new Vector(30, 0));
        surface.Release(MouseButton.Left, at + new Vector(30, 0));
        Assert.Null(surface.Clicked);
        Assert.Equal(at.X + 30, surface.ToView(new(50, 50)).X, 6);
    });

    [Fact]
    public void A_surface_scales_with_its_size() => Wpf.Run(window =>
    {
        var surface = new Square { Width = 400, Height = 300 };
        window.Content = surface;
        Wpf.Settle();
        void Resize(double width, double height) { (surface.Width, surface.Height) = (width, height); Wpf.Settle(); }
        Point Middle() => surface.ToContent(new(surface.ActualWidth / 2, surface.ActualHeight / 2));
        var fit = surface.Zoom;
        Resize(500, 400);
        Assert.Equal((400 - 48) / 100.0, surface.Zoom, 6);
        Resize(400, 300);
        surface.ZoomBy(0.5);
        surface.Press(MouseButton.Left, new(100, 100));
        surface.Move(new(140, 110));
        surface.Release(MouseButton.Left, new(140, 110));
        var middle = Middle();
        Resize(500, 400);
        Assert.Equal((400 - 48) / 200.0, surface.Zoom, 6);
        Assert.True((middle - Middle()).Length < 1e-6);
        Resize(10, 10); // squeezed away and back
        Resize(400, 300);
        Assert.Equal(fit / 2, surface.Zoom, 6);
        Assert.True((middle - Middle()).Length < 1e-6);
    });
}
