using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Projects;

namespace UILibrary.Wpf.Tests;

/// <summary>Kept wire numbers, lone contacts, places, the whole parts list, and rails and ducts of any length.</summary>
public class ProjectPlateTests
{
    private static readonly DeviceLibrary Library = DeviceLibrary.CreateDefault();
    private static DiagramDevice Add(ProjectSheet sheet, string id, double x, double y = 200, string? tag = null) => sheet.Document.AddDevice(Library.Find(id)!, new(x, y), tag);

    // ---- Wire numbers ----

    /// <summary>Fuses in a row, each with a wire to a lamp below it.</summary>
    private static (WiringProject Project, WiringDocument Document) Wires(int count)
    {
        var project = new WiringProject(Library);
        var sheet = project.AddSheet("One");
        for (var i = 0; i < count; i++)
        {
            var (fuse, lamp) = (Add(sheet, "fuse", 100 + i * 100), Add(sheet, "lamp", 100 + i * 100, 400));
            sheet.Document.Connect(new(fuse.Id, "2"), new(lamp.Id, "X1"));
        }
        return (project, sheet.Document);
    }
    private static string[] Numbers(WiringDocument document) => [.. document.Wires.Select(w => w.Number)];

    [Fact]
    public void Renumbering_leaves_chosen_numbers_and_does_not_give_them_out()
    {
        var (project, document) = Wires(4);
        document.UpdateWire("w1", w => w with { Number = "24V", KeepsNumber = true });
        document.UpdateWire("w3", w => w with { Number = "2", KeepsNumber = true });
        project.RenumberWires();
        Assert.Equal(["24V", "1", "2", "3"], Numbers(document));
        project.RenumberWires();
        Assert.Equal(["24V", "1", "2", "3"], Numbers(document));
        // By sheet too, where 101 is taken.
        document.UpdateWire("w3", w => w with { Number = "101" });
        project.SetNumbering(WireNumbering.BySheet);
        project.RenumberWires();
        Assert.Equal(["24V", "102", "101", "103"], Numbers(document));
        project.SetNumbering(default);
        project.RenumberWires(keepChosen: false);
        Assert.Equal(["1", "2", "3", "4"], Numbers(document));
        Assert.All(document.Wires, w => Assert.False(w.KeepsNumber));
    }

    [Fact]
    public void All_wires_of_a_potential_take_the_chosen_number_also_across_sheets_and_for_earth()
    {
        var (project, document) = Wires(2);
        var two = project.AddSheet("Two");
        var down = document.AddDevice(OffPageReferences.Down, new(100, 600), "L1");
        var up = two.Document.AddDevice(OffPageReferences.Up, new(100, 100), "L1");
        var lamp = Add(two, "lamp", 100);
        document.Connect(new(document.Devices[1].Id, "X1"), new(down.Id, OffPageReferences.Terminal));
        two.Document.Connect(new(up.Id, OffPageReferences.Terminal), new(lamp.Id, "X1"));
        two.Document.UpdateWire("w1", w => w with { Number = "L1+", KeepsNumber = true });
        document.UpdateWire("w2", w => w with { Circuit = CircuitType.ProtectiveEarth, Number = "PE7", KeepsNumber = true });
        project.RenumberWires();
        Assert.Equal(["L1+", "PE7", "L1+"], Numbers(document));
        Assert.False(document.Wires[0].KeepsNumber); // only the chosen one is
        // Two choices for one potential both stay, and the check says so.
        document.UpdateWire("w1", w => w with { Number = "X", KeepsNumber = true });
        project.RenumberWires();
        Assert.Equal(("X", "L1+"), (document.Wires[0].Number, two.Document.Wires[0].Number));
        Assert.Contains(ProjectChecks.Run(project), i => i.Message.StartsWith("One potential has the wire numbers"));
        var reopened = DiagramJson.Load(DiagramJson.Save(document), Library);
        Assert.Equal(document.Wires.Select(w => w.KeepsNumber), reopened.Wires.Select(w => w.KeepsNumber));
        Assert.DoesNotContain("keepsNumber", DiagramJson.Save(Wires(1).Document), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void A_typed_number_is_kept_and_a_new_one_after_copy_or_insert_is_not() => Wpf.Run(window =>
    {
        var (_, document) = Wires(2);
        var diagram = new UiWiringDiagram { Document = document };
        window.Content = diagram;
        diagram.Select("w1");
        Wpf.Settle();
        var box = Wpf.Descendants(diagram).OfType<CheckBox>().Single(c => c.IsVisible && c.Content as string == "Keep when renumbering");
        Assert.False(box.IsChecked);
        diagram.Selection.WireNumber = "1"; // as it is: only the focus left the field
        Assert.False(document.Wires[0].KeepsNumber);
        diagram.Selection.WireNumber = "24V";
        Wpf.Settle();
        Assert.True(box.IsChecked);
        Assert.True(document.Wires[0].KeepsNumber);
        box.IsChecked = false;
        Assert.False(document.Wires[0].KeepsNumber);
        diagram.Selection.KeepsWireNumber = true;
        document.Duplicate([document.Devices[0].Id, document.Devices[1].Id], new(600, 0));
        Assert.False(document.Wires[^1].KeepsNumber);
        var fuse = document.AddDevice(Library.Find("fuse")!, new(100, 300));
        document.InsertInWire("w1", new(fuse.Id, "1"), new(fuse.Id, "2"));
        Assert.Equal([("24V", true), ("4", false)], document.Wires.Where(w => w.Touches(fuse.Id)).Select(w => (w.Number, w.KeepsNumber)));
        document.Replace("2", "5", ids: ["w2"]);
        Assert.True(document.Wires.Single(w => w.Id == "w2").KeepsNumber);
        diagram.Select("w1");
        diagram.Selection.WireNumber = "";
        Assert.False(document.Wires[0].KeepsNumber);
    });

    // ---- Contacts and places ----

    [Fact]
    public void A_contact_needs_its_relay()
    {
        var project = new WiringProject(Library);
        var (one, two) = (project.AddSheet("One"), project.AddSheet("Two"));
        var contact = Add(one, "contact-no", 100, tag: "-K5");
        ProjectIssue? Find() => ProjectChecks.Run(project).SingleOrDefault(i => i.Message.Contains("only a contact"));
        Assert.Equal((IssueSeverity.Warning, one.Id, contact.Id), (Find()!.Severity, Find()!.SheetId, Find()!.ItemIds![0]));
        project.SetPart($"{one.Id}/{contact.Id}", new PartInfo(PartNumber: "ABC-1"));
        Assert.Null(Find());
        project.SetPart($"{one.Id}/{contact.Id}", new PartInfo());
        Add(two, "relay-coil", 100, tag: "-K5");
        Assert.Null(Find());
    }

    [Fact]
    public void A_part_is_on_the_plate_the_door_or_in_the_field()
    {
        var project = new WiringProject(Library);
        var sheet = project.AddSheet("One");
        var devices = new[] { "fuse", "lamp", "motor-3ph", "breaker-1p" }.Select((id, i) => Add(sheet, id, 100 + i * 200)).ToArray();
        Component Of(int i) => project.Index.ComponentOf(sheet, devices[i].Id)!;
        Assert.Equal([MountingPlace.Plate, MountingPlace.Door, MountingPlace.Field, MountingPlace.Plate], devices.Select((_, i) => project.Index.PlaceOf(Of(i))));
        void Join(int a, int b) => sheet.Document.Connect(new(devices[a].Id, devices[a].Definition.Terminals[^1].Id), new(devices[b].Id, devices[b].Definition.Terminals[0].Id));
        Join(0, 3); Join(0, 1); Join(1, 2);
        Assert.Equal(["Panel", "Door", "Field"], ProjectLists.Wires(project.Index).Select(w => w.Place));
        project.SetPart(Of(0).Key, new PartInfo { Place = MountingPlace.Door });
        Assert.False(project.Index.IsOnPlate(Of(0)));
        project.Layout.Commit(PanelLayout.Place(project.Layout.State, PhysicalData.ItemFor(Of(0))));
        Assert.Contains(ProjectChecks.Run(project), i => i.Message == $"{devices[0].Tag} is drawn on the mounting plate, but its place is the door.");
        Assert.Contains(Library.Definitions, d => d is { Kind: DeviceKind.Operator, Place: MountingPlace.Door });
        // Old code and files only know plate or not.
        var definition = Library.Find("fuse")!;
        Assert.Equal(MountingPlace.Field, (definition with { IsOnPlate = false }).Place);
        Assert.True((definition with { IsOnPlate = false } with { Place = MountingPlace.Plate }).IsOnPlate);
        Assert.Equal((MountingPlace.Field, false), (new PartInfo { OnPlate = false }.Place, new PartInfo { OnPlate = false }.OnPlate));
        Assert.Equal(MountingPlace.Door, (new PartInfo { Place = MountingPlace.Door } with { OnPlate = false }).Place);
        Assert.Null((new PartInfo { Place = MountingPlace.Door } with { OnPlate = null }).Place);
    }

    [Theory]
    [InlineData("""{"Manufacturer":null,"PartNumber":"A","Description":null,"OnPlate":true,"RatedCurrent":2}""", MountingPlace.Plate)]
    [InlineData("""{"Place":1,"OnPlate":false,"Accessories":null}""", MountingPlace.Door)]
    [InlineData("""{"OnPlate":false,"Place":1}""", MountingPlace.Door)]
    [InlineData("""{"OnPlate":null}""", null)]
    public void What_was_entered_can_be_saved_as_it_is(string json, MountingPlace? place)
    {
        var part = JsonSerializer.Deserialize<PartInfo>(json)!;
        Assert.Equal(place, part.Place);
        Assert.Empty(part.Accessories);
        part = part with { Accessories = [new("Acme", "E1", "End clamp", 2)] };
        var again = JsonSerializer.Deserialize<PartInfo>(JsonSerializer.Serialize(part))!;
        Assert.Equal(part, again);
        Assert.Equal(part.GetHashCode(), again.GetHashCode());
        Assert.NotEqual(part, again with { Accessories = [] });
    }

    // ---- Parts list ----

    [Fact]
    public void The_parts_list_has_accessories_rails_and_ducts()
    {
        var project = new WiringProject(Library);
        var sheet = project.AddSheet("One");
        var (fuse, lamp) = (Add(sheet, "fuse", 100), Add(sheet, "lamp", 300));
        var clamp = new Accessory("Acme", "E1", "End clamp", 2);
        project.SetPart($"{sheet.Id}/{fuse.Id}", new PartInfo { Accessories = [clamp] });
        project.SetPart($"{sheet.Id}/{lamp.Id}", new PartInfo { Accessories = [clamp with { Quantity = 1 }, new(null, null, "Label") { Quantity = 0 }] });
        project.SetPart(WiringProject.PanelKey, new PartInfo { Accessories = [new("Acme", "BOX", "Enclosure")] });
        project.Layout.AddFixture(FixtureKind.Rail);
        project.Layout.AddFixture(FixtureKind.Rail);
        project.Layout.Commit(project.Layout.State with { Fixtures = project.Layout.State.Fixtures.ConvertAll(f => f with { Manufacturer = "Acme", PartNumber = "R35" }) });
        project.Layout.Resize("f2", false, 300);
        project.Layout.AddFixture(FixtureKind.Rail);
        project.Layout.AddFixture(FixtureKind.Duct, isVertical: true);
        var rows = ProjectLists.Bom(project.Index);
        BomRow Row(string description) => rows.Single(r => r.Description == description);
        Assert.Equal((3, "E1", $"{fuse.Tag}, {lamp.Tag}", "Plate, Door"), (Row("End clamp").Quantity, Row("End clamp").PartNumber, Row("End clamp").Tags, Row("End clamp").Place));
        Assert.Equal((1, "", ""), (Row("Enclosure").Quantity, Row("Enclosure").Tags, Row("Enclosure").Place));
        Assert.Equal((2, "R35", "Plate"), (Row("DIN rail, 35 mm wide, 660 mm long").Quantity, Row("DIN rail, 35 mm wide, 660 mm long").PartNumber, Row("DIN rail, 35 mm wide, 660 mm long").Place));
        Assert.Equal(1, Row("DIN rail, 35 mm wide, 280 mm long").Quantity);
        Assert.Equal(1, Row("Wire duct, 40 mm wide, 900 mm long").Quantity);
        Assert.DoesNotContain(rows, r => r.Description == "Label");
        Assert.Equal(7, rows.Count);
        var table = ProjectReports.All(project.Index)[0];
        Assert.Equal(("Place", rows.Count), (table.Headers[^1], table.Rows.Count));
        // What goes with a deleted component is not bought, and comes back with it.
        sheet.Document.Delete([fuse.Id]);
        Assert.Equal(1, ProjectLists.Bom(project.Index).Single(r => r.Description == "End clamp").Quantity);
        sheet.Document.Undo();
        Assert.Equal(3, ProjectLists.Bom(project.Index).Single(r => r.Description == "End clamp").Quantity);
        // And follows it to another sheet.
        project.MoveDevices(sheet, [fuse.Id], project.AddSheet("Two"));
        Assert.Equal(3, ProjectLists.Bom(project.Index).Single(r => r.Description == "End clamp").Quantity);
    }

    [Fact]
    public void Piping_parts_bring_their_accessories_and_place()
    {
        var project = new WiringProject(Library);
        project.AddSheet("One");
        var piping = new WiringDocument();
        var valve = piping.AddDevice(DeviceLibrary.CreatePiping().Find("pipe-valve-solenoid")!, new(100, 100));
        project.SetPart($"piping/{valve.Id}", new PartInfo { Accessories = [new("Acme", "C1", "Coil")] });
        var rows = ProjectLists.Bom(project.Index, piping, "piping");
        Assert.Equal([("Field", valve.Tag), ("Field", valve.Tag)], rows.Select(r => (r.Place, r.Tags)));
        Assert.Contains(rows, r => r.PartNumber == "C1");
    }

    // ---- Rails and ducts ----

    [Fact]
    public void Ducts_turn_and_get_longer_and_shorter_within_the_plate()
    {
        var layout = new PanelLayout();
        var duct = layout.AddFixture(FixtureKind.Duct);
        Assert.Equal((false, 660.0, 40.0), (duct.IsVertical, duct.Length, duct.Breadth));
        layout.Resize(duct.Id, true, 203);
        layout.Resize(duct.Id, false, 2000);
        Fixture Now() => layout.State.Fixtures.Single(f => f.Id == duct.Id);
        Assert.Equal((205.0, 700.0), (Now().X, Now().Bounds.Right));
        layout.Resize(duct.Id, true, 690);
        Assert.Equal(50, Now().Length);
        layout.Turn(duct.Id);
        Assert.Equal((true, 50.0, 40.0), (Now().IsVertical, Now().Length, Now().Breadth));
        layout.Resize(duct.Id, false, 5000);
        layout.Resize(duct.Id, true, -20);
        Assert.Equal((0.0, 900.0), (Now().Y, Now().Bounds.Bottom));
        layout.Turn(duct.Id);
        Assert.Equal((false, 700.0, 0.0), (Now().IsVertical, Now().Length, Now().X));
        for (var i = 0; i < 7; i++) layout.Undo();
        Assert.Equal(duct, Now());
        // A wide duct never gets so short that it counts as turned.
        layout.Commit(layout.State with { Fixtures = [duct with { Height = 120 }] });
        layout.Resize(duct.Id, false, 0);
        Assert.Equal((false, 125.0), (Now().IsVertical, Now().Length));
        var rail = layout.AddFixture(FixtureKind.Rail);
        layout.Turn(rail.Id);
        layout.Resize("nothing", true, 0);
        Assert.Equal(rail, layout.State.Fixtures[^1]);
        Assert.Throws<ArgumentException>(() => layout.AddFixture(FixtureKind.Rail, isVertical: true));
    }

    [Fact]
    public void Vertical_ducts_at_the_edges_stay_when_the_plate_is_arranged()
    {
        var layout = new PanelLayout();
        var left = layout.AddFixture(FixtureKind.Duct, isVertical: true);
        var second = layout.AddFixture(FixtureKind.Duct, isVertical: true);
        Assert.Equal((0.0, 40.0, 900.0), (left.X, second.X, second.Length));
        layout.Commit(layout.State with { Fixtures = [left with { PartNumber = "D40" }, second with { X = 660 }, new("mid", FixtureKind.Duct, 330, 0, 40, 900)] });
        var items = Enumerable.Range(1, 12).Select(i => new LayoutItem("k" + i, 0, 0, 90, 90)).ToList();
        var state = PanelLayout.Arrange(layout.State, items);
        Assert.Equal([0.0, 660.0], state.Fixtures.Where(f => f.IsVertical).Select(f => f.X));
        Assert.All(state.Fixtures.Where(f => !f.IsVertical), f => Assert.Equal((40.0, 660.0), (f.X, f.Bounds.Right)));
        Assert.Equal(state.Fixtures.Count, state.Fixtures.Select(f => f.Id).Distinct().Count());
        Assert.All(state.Fixtures.Where(f => f is { Kind: FixtureKind.Duct, X: < 660 }), f => Assert.Equal("D40", f.PartNumber));
        Assert.DoesNotContain(state.Items, i => state.Fixtures.Any(f => f.Kind == FixtureKind.Duct && PanelLayout.Overlap(f.Bounds, i.Bounds)));
        // Without them it is as before.
        var plain = PanelLayout.Arrange(LayoutState.Empty, items);
        Assert.All(plain.Fixtures, f => Assert.Equal((20.0, 660.0), (f.X, f.Width)));
    }

    [Fact]
    public void An_end_can_be_dragged_and_keys_resize_and_turn() => Wpf.Run(window =>
    {
        var layout = new PanelLayout();
        var rail = layout.AddFixture(FixtureKind.Rail);
        layout.Commit(layout.State with { Items = [new("a", 400, rail.Y, 45, 35)] });
        var view = new UiPanelLayout { Layout = layout };
        window.Content = view;
        Wpf.Settle();
        var zoom = Math.Min((view.ActualWidth - 56) / 700, (view.ActualHeight - 56) / 900);
        Point At(double x, double y) => new((view.ActualWidth - 700 * zoom) / 2 + x * zoom, (view.ActualHeight - 900 * zoom) / 2 + y * zoom);
        var middle = rail.Y + 17.5;
        void Drag(double x, double y, double toX, double toY)
        {
            view.Press(At(x, y));
            view.Drag(At(toX, toY));
            view.Release();
        }
        // Not selected yet, so that the end moves the whole rail, and what is on it.
        Drag(678, middle, 668, middle);
        Assert.Equal((10.0, 660.0, 390.0), (layout.State.Fixtures[0].X, layout.State.Fixtures[0].Width, layout.State.Items[0].X));
        Assert.Equal(rail.Id, view.Selected);
        Drag(670, middle, 302, middle);
        Assert.Equal((10.0, 290.0, 390.0), (layout.State.Fixtures[0].X, layout.State.Fixtures[0].Width, layout.State.Items[0].X));
        Drag(10, middle, 100, middle + 200);
        Assert.Equal((100.0, 200.0, rail.Y), (layout.State.Fixtures[0].X, layout.State.Fixtures[0].Width, layout.State.Fixtures[0].Y));
        layout.Undo();
        Assert.Equal(290, layout.State.Fixtures[0].Width);

        var duct = layout.AddFixture(FixtureKind.Duct, isVertical: true);
        view.Selected = duct.Id;
        Drag(20, 900, 25, 640);
        Assert.Equal((0.0, 640.0), (layout.State.Fixtures[1].X, layout.State.Fixtures[1].Height));
        view.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(view)!, 0, Key.R) { RoutedEvent = Keyboard.KeyDownEvent });
        Assert.False(layout.State.Fixtures[1].IsVertical);
        Assert.False(view.Press(At(500, 850)));
        Assert.Null(view.Selected);
    });
}
