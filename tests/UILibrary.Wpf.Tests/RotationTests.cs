using System.IO;
using System.Windows;
using System.Windows.Input;
using UILibrary.Wpf.Diagrams;

namespace UILibrary.Wpf.Tests;

public class RotationTests
{
    private static readonly DeviceLibrary Library = Gallery.DemoDevices.CreateLibrary();
    private static DiagramDevice Now(WiringDocument document, DiagramDevice device) => document.State.FindDevice(device.Id)!;

    [Fact]
    public void Terminals_stay_on_the_edge_they_turn_to_for_every_device()
    {
        foreach (var definition in Library.Definitions)
        {
            var document = new WiringDocument();
            var device = document.AddDevice(definition, new Point(400, 400));
            for (var turn = 1; turn <= 4; turn++)
            {
                document.Rotate([device.Id], 90);
                var now = Now(document, device);
                Assert.Equal(turn * 90 % 360, now.Rotation);
                foreach (var terminal in definition.Terminals)
                {
                    var (at, box) = (now.PositionOf(terminal), now.Bounds);
                    var (edge, value) = now.SideOf(terminal) switch
                    {
                        TerminalSide.Top => (box.Top, at.Y), TerminalSide.Bottom => (box.Bottom, at.Y), TerminalSide.Left => (box.Left, at.X), _ => (box.Right, at.X),
                    };
                    Assert.Equal(edge, value, 6);
                    Assert.True(box.Contains(at), $"{definition.Id}:{terminal.Id}");
                }
            }
            Assert.Equal(device, Now(document, device)); // a full turn ends where it began
        }
    }

    [Fact]
    public void A_quarter_turn_is_clockwise()
    {
        var document = new WiringDocument();
        var fuse = document.AddDevice(Library.Find("fuse")!, new Point(200, 200));
        var top = fuse.Definition.Terminals.First(t => t.Side == TerminalSide.Top);
        document.Rotate([fuse.Id], 90);
        Assert.Equal(TerminalSide.Right, Now(document, fuse).SideOf(top));
        document.Rotate([fuse.Id], -180);
        Assert.Equal((270, TerminalSide.Left), (Now(document, fuse).Rotation, Now(document, fuse).SideOf(top)));
        Assert.Throws<ArgumentOutOfRangeException>(() => document.Rotate([fuse.Id], 45));
        Assert.Throws<ArgumentOutOfRangeException>(() => fuse with { Rotation = 45 });
    }

    [Fact]
    public void Wires_follow_and_leave_on_the_new_side_also_after_a_half_turn()
    {
        foreach (var degrees in new[] { 90, 180, 270 })
        {
            var document = new WiringDocument();
            var (a, b) = (document.AddDevice(Library.Find("fuse")!, new Point(200, 200)), document.AddDevice(Library.Find("fuse")!, new Point(600, 600)));
            var wire = document.Connect(new(a.Id, "2"), new(b.Id, "1"));
            _ = WireRouter.RoutesOf(document.State); // later routes may reuse this one
            document.Rotate([a.Id], degrees);
            var turned = Now(document, a);
            var route = WireRouter.RoutesOf(document.State)[wire.Id];
            var start = turned.PositionOf(a.Definition.FindTerminal("2")!);
            Assert.Equal(start, route[0]);
            var leaves = route[1] - route[0];
            Assert.Equal(turned.SideOf(a.Definition.FindTerminal("2")!), Math.Abs(leaves.X) > Math.Abs(leaves.Y)
                ? leaves.X > 0 ? TerminalSide.Right : TerminalSide.Left : leaves.Y > 0 ? TerminalSide.Bottom : TerminalSide.Top);
            Assert.Equal(WireRouter.Route(document.State, null)[wire.Id], route);
        }
    }

    [Fact]
    public void Rotation_is_one_undo_step_and_is_saved()
    {
        var document = new WiringDocument();
        var (a, b) = (document.AddDevice(Library.Find("fuse")!, new Point(200, 200)), document.AddDevice(Library.Find("contactor-3p") ?? Library.Find("breaker-3p")!, new Point(400, 200)));
        document.Rotate([a.Id, b.Id], 270);
        var json = DiagramJson.Save(document);
        Assert.Equal(document.Devices, DiagramJson.Load(json, Library).Devices);
        Assert.Throws<InvalidDataException>(() => DiagramJson.Load(json.Replace("\"rotation\": 270", "\"rotation\": 45"), Library));
        document.Undo();
        Assert.All(document.Devices, d => Assert.Equal(0, d.Rotation));
        Assert.DoesNotContain("rotation", DiagramJson.Save(document));
    }

    [Fact]
    public void Inspector_and_command_turn_the_selected_device() => Wpf.Run(window =>
    {
        var diagram = new UiWiringDiagram { Library = Library };
        window.Content = diagram;
        Wpf.Settle();
        var drive = diagram.AddDevice(Library.Find("demo-drive")!);
        diagram.Selection.Rotation = 270;
        Assert.Equal(270, Now(diagram.Document, drive).Rotation);
        UiWiringDiagram.RotateCommand.Execute(null, diagram);
        Assert.Equal(0, diagram.Selection.Rotation);
        diagram.Select();
        Assert.False(UiWiringDiagram.RotateCommand.CanExecute(null, diagram));
    });
}
