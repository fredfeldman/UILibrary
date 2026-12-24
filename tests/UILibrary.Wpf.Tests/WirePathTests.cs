using System.IO;
using System.Windows;
using UILibrary.Wpf.Diagrams;

namespace UILibrary.Wpf.Tests;

public class WirePathTests
{
    private static readonly DeviceLibrary Library = Gallery.DemoDevices.CreateLibrary();

    private static (WiringDocument Document, DiagramDevice A, DiagramDevice B, string Wire) TwoFuses()
    {
        var document = new WiringDocument();
        var (a, b) = (document.AddDevice(Library.Find("fuse")!, new Point(200, 200)), document.AddDevice(Library.Find("fuse")!, new Point(500, 600)));
        return (document, a, b, document.Connect(new(a.Id, "2"), new(b.Id, "1")).Id);
    }

    private static int Horizontal(IReadOnlyList<Point> route) => Enumerable.Range(0, route.Count - 1).First(i => route[i].Y == route[i + 1].Y);
    private static void AssertRightAngles(IReadOnlyList<Point> route) => Assert.All(route.Zip(route.Skip(1)), s => Assert.True(s.First.X == s.Second.X || s.First.Y == s.Second.Y));
    private static bool Has(IReadOnlyList<Point> route, Point a, Point b) => route.Zip(route.Skip(1)).Any(s => new Rect(s.First, s.Second) is var r && r.Contains(a) && r.Contains(b));

    [Fact]
    public void A_part_moves_and_the_wire_stays_connected()
    {
        var (document, a, b, wire) = TwoFuses();
        var before = document.RouteOf(wire);
        var part = Horizontal(before);
        document.MoveWirePart(wire, part, 53);
        var after = document.RouteOf(wire);
        Assert.Equal((before[0], before[^1]), (after[0], after[^1]));
        AssertRightAngles(after);
        Assert.Equal(before[part].Y + 50, after[Horizontal(after)].Y); // on the 10-unit lattice
        document.Undo();
        Assert.Null(document.Wires[0].Path);
        Assert.Equal(before, document.RouteOf(wire));
        document.MoveWirePart(wire, part, 3);
        Assert.True(document.CanRedo); // too little to be an edit, so nothing was lost
    }

    [Fact]
    public void A_straight_wire_can_be_moved_at_its_terminals_and_a_second_part_after_the_first()
    {
        var document = new WiringDocument();
        var (a, b) = (document.AddDevice(Library.Find("fuse")!, new Point(200, 200)), document.AddDevice(Library.Find("fuse")!, new Point(200, 500)));
        var wire = document.Connect(new(a.Id, "2"), new(b.Id, "1")).Id;
        Assert.Equal(2, document.RouteOf(wire).Count);
        document.MoveWirePart(wire, 0, 100);
        var route = document.RouteOf(wire);
        Assert.True(Has(route, new Point(320, 300), new Point(320, 470)), string.Join(" ", route));
        document.MoveWirePart(wire, Horizontal(route), 40);
        var next = document.RouteOf(wire);
        AssertRightAngles(next);
        Assert.True(Has(next, new Point(320, 330), new Point(320, 470)), string.Join(" ", next)); // what was moved first stays
    }

    [Fact]
    public void The_moved_part_stays_when_devices_move_and_goes_along_when_both_do()
    {
        var (document, a, b, wire) = TwoFuses();
        document.MoveWirePart(wire, Horizontal(document.RouteOf(wire)), -60);
        var path = document.Wires[0].Path!;
        document.MoveDevices([a.Id], new Vector(-60, -40));
        document.Rotate([b.Id], 180);
        Assert.Equal(path, document.Wires[0].Path);
        Assert.True(Has(document.RouteOf(wire), path.Points[0], path.Points[1]));
        AssertRightAngles(document.RouteOf(wire));
        document.MoveDevices([a.Id, b.Id], new Vector(100, 30));
        Assert.Equal(path.Points.Select(p => p + new Vector(100, 30)), document.Wires[0].Path!.Points);
        // A device on top of the path: the wire goes around it.
        document.AddDevice(Library.Find("demo-controller")!, document.Wires[0].Path!.Points[0] - new Vector(100, 60));
        var box = Rect.Inflate(document.Devices[^1].Bounds, -1, -1);
        Assert.DoesNotContain(document.RouteOf(wire).Zip(document.RouteOf(wire).Skip(1)), s => box.IntersectsWith(new Rect(s.First, s.Second)));
    }

    [Fact]
    public void Other_wires_make_way()
    {
        var document = new WiringDocument();
        var (a, b) = (document.AddDevice(Library.Find("terminal-strip-10")!, new Point(0, 0)), document.AddDevice(Library.Find("terminal-strip-10")!, new Point(400, 300)));
        for (var n = 1; n <= 5; n++) document.Connect(new(a.Id, $"{n}b"), new(b.Id, $"{n}a"));
        var wire = document.Wires[2].Id;
        document.MoveWirePart(wire, Horizontal(document.RouteOf(wire)), 20);
        var line = document.Wires[2].Path!.Points;
        foreach (var other in document.Wires.Where(w => w.Id != wire))
            Assert.DoesNotContain(document.RouteOf(other.Id).Zip(document.RouteOf(other.Id).Skip(1)), s => s.First.Y == s.Second.Y && s.First.Y == line[0].Y
                && Math.Max(s.First.X, s.Second.X) > Math.Min(line[0].X, line[1].X) && Math.Min(s.First.X, s.Second.X) < Math.Max(line[0].X, line[1].X));
    }

    [Fact]
    public void The_path_is_saved_and_checked()
    {
        var (document, _, _, wire) = TwoFuses();
        Assert.DoesNotContain("path", DiagramJson.Save(document));
        document.MoveWirePart(wire, Horizontal(document.RouteOf(wire)), -40);
        var json = DiagramJson.Save(document);
        var loaded = DiagramJson.Load(json, Library);
        Assert.Equal(document.Wires, loaded.Wires);
        Assert.Equal(document.RouteOf(wire), loaded.RouteOf(wire));
        Assert.Throws<ArgumentException>(() => document.UpdateWire(wire, w => w with { Path = new WirePath() }));
        Assert.Throws<ArgumentException>(() => document.UpdateWire(wire, w => w with { Path = new WirePath(new Point(double.NaN, 0)) }));
        document.ResetWirePaths([wire]);
        Assert.Null(document.Wires[0].Path);
    }

    [Fact]
    public void Dragging_shows_the_result_and_the_command_undoes_it() => Wpf.Run(window =>
    {
        var (document, _, _, wire) = TwoFuses();
        var diagram = new UiWiringDiagram { Library = Library, Document = document };
        window.Content = diagram;
        Wpf.Settle();
        var surface = Wpf.Descendants(diagram).OfType<WiringDiagramSurface>().First();
        var part = Horizontal(document.RouteOf(wire));
        var middle = document.RouteOf(wire)[part] + (document.RouteOf(wire)[part + 1] - document.RouteOf(wire)[part]) / 2;
        Assert.Equal(part, surface.PartAt(document.Wires[0], middle));
        surface.PreviewPart(wire, part, new Vector(500, 70)); // only sideways counts
        var shown = surface.Routes[wire];
        Assert.Null(document.Wires[0].Path);
        document.MoveWirePart(wire, part, 70);
        Assert.Equal(shown, document.RouteOf(wire));
        diagram.Select(wire);
        Assert.True(diagram.Selection.HasPath);
        UiWiringDiagram.ResetWirePathCommand.Execute(null, diagram);
        Assert.False(diagram.Selection.HasPath);
    });
}
