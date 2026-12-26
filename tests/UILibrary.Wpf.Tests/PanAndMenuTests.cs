using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using UILibrary.Wpf.Diagrams;

namespace UILibrary.Wpf.Tests;

public class PanAndMenuTests
{
    private static (UiWiringDiagram Diagram, WiringDiagramSurface Surface, string First, string Second) Show(Window window)
    {
        var diagram = new UiWiringDiagram();
        window.Content = diagram;
        window.Show();
        Wpf.Settle();
        var relay = diagram.Library!.Definitions.First(d => d.Terminals.Count == 2);
        var first = diagram.Document.AddDevice(relay, new Point(100, 100));
        var second = diagram.Document.AddDevice(relay, new Point(300, 100));
        diagram.Select([]);
        Wpf.Settle();
        var surface = Wpf.Descendants(diagram).OfType<WiringDiagramSurface>().Single();
        // Capturing the mouse reports where the real one is. A disabled element cannot capture it.
        surface.IsEnabled = false;
        return (diagram, surface, first.Id, second.Id);
    }

    private static Point CenterOf(UiWiringDiagram diagram, WiringDiagramSurface surface, string id)
    {
        var bounds = diagram.Document.State.FindDevice(id)!.Bounds;
        return surface.ToView(bounds.TopLeft + (Vector)bounds.Size / 2);
    }

    private static void Click(ContextMenu menu, string header) =>
        menu.Items.OfType<MenuItem>().Single(i => (string)i.Header == header).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

    [Theory]
    [InlineData(MouseButton.Right, false)]
    [InlineData(MouseButton.Middle, false)]
    [InlineData(MouseButton.Left, true)]
    public void Dragging_pans_a_zoomed_diagram_and_edits_nothing(MouseButton button, bool panMode) => Wpf.Run(window =>
    {
        var (diagram, surface, first, _) = Show(window);
        diagram.Zoom = 3;
        diagram.PanMode = panMode;
        var state = diagram.Document.State;
        var from = CenterOf(diagram, surface, first);
        surface.Press(button, from);
        surface.Drag(from + new Vector(60, -40));
        Assert.Null(surface.Release(from + new Vector(60, -40)));
        Assert.Equal(from + new Vector(60, -40), CenterOf(diagram, surface, first));
        Assert.Same(state, diagram.Document.State);
        Assert.Equal((3, 0), (diagram.Zoom, diagram.Selection.Count));
    });

    private static void Resize(Window window, double width, double height)
    {
        (window.Width, window.Height) = (width, height);
        Wpf.Settle();
    }

    [Fact]
    public void A_drawing_shown_whole_stays_whole_when_the_window_is_resized() => Wpf.Run(window =>
    {
        var (diagram, surface, _, _) = Show(window);
        diagram.Document.Sheet = new DiagramSheet(PaperSizes.Find("A3")!);
        Resize(window, 1200, 800);
        diagram.ZoomToFit();
        var zoom = diagram.Zoom;
        foreach (var (width, height) in new[] { (900.0, 600.0), (1500.0, 1000.0), (1500.0, 500.0), (1200.0, 800.0) })
        {
            Resize(window, width, height);
            var page = diagram.Document.Sheet!.Page;
            var shown = new Rect(surface.ToView(page.TopLeft), surface.ToView(page.BottomRight));
            Assert.True(new Rect(surface.RenderSize).Contains(shown), $"{shown} in {surface.RenderSize}");
            Assert.True(shown.Width > surface.ActualWidth * 0.9 || shown.Height > surface.ActualHeight * 0.9, $"{shown} in {surface.RenderSize}");
        }
        Assert.Equal(zoom, diagram.Zoom, 6);
    });

    [Fact]
    public void A_zoomed_drawing_scales_around_the_middle_when_the_window_is_resized() => Wpf.Run(window =>
    {
        var (diagram, surface, first, _) = Show(window);
        diagram.Document.Sheet = new DiagramSheet(PaperSizes.Find("A3")!);
        Resize(window, 1200, 800);
        diagram.ZoomToFit();
        surface.ZoomAt(CenterOf(diagram, surface, first), 1.6);
        surface.Press(MouseButton.Middle, new Point(200, 200));
        surface.Drag(new Point(230, 180));
        surface.Release(new Point(230, 180));
        var (zoom, middle, state) = (diagram.Zoom, surface.ViewCenter, diagram.Document.State);
        Resize(window, 1700, 1100);
        Assert.True(diagram.Zoom > zoom * 1.2, $"{diagram.Zoom} from {zoom}");
        Assert.True((middle - surface.ViewCenter).Length < 1e-6);
        Resize(window, 800, 500);
        Assert.True(diagram.Zoom < zoom);
        Assert.True((middle - surface.ViewCenter).Length < 1e-6);
        Resize(window, 1200, 800);
        Assert.Equal(zoom, diagram.Zoom, 6);
        Assert.Same(state, diagram.Document.State);
        // A pan alone keeps its place too, instead of jumping back to the whole page.
        diagram.ZoomToFit();
        surface.Press(MouseButton.Middle, new Point(200, 200));
        surface.Drag(new Point(300, 200));
        surface.Release(new Point(300, 200));
        middle = surface.ViewCenter;
        Resize(window, 1000, 700);
        Assert.True((middle - surface.ViewCenter).Length < 1e-6);
    });

    [Fact]
    public void Left_button_still_moves_devices_without_pan_mode() => Wpf.Run(window =>
    {
        var (diagram, surface, first, _) = Show(window);
        var (from, before) = (CenterOf(diagram, surface, first), diagram.Document.State.FindDevice(first)!.Position);
        var by = new Vector(50, 0) * diagram.Zoom;
        surface.Press(MouseButton.Left, from);
        surface.Drag(from + by);
        surface.Release(from + by);
        Assert.Equal(before + new Vector(50, 0), diagram.Document.State.FindDevice(first)!.Position);
    });

    [Fact]
    public void Right_click_selects_the_device_and_offers_rotate_delete_and_zoom() => Wpf.Run(window =>
    {
        var (diagram, surface, first, second) = Show(window);
        ContextMenu Open(string id)
        {
            var at = CenterOf(diagram, surface, id);
            surface.Press(MouseButton.Right, at);
            surface.Drag(at + new Vector(2, 1)); // a hand is never quite still
            return surface.Release(at)!;
        }

        Click(Open(first), "Rotate right");
        Assert.Equal((90, 0), (diagram.Document.State.FindDevice(first)!.Rotation, diagram.Document.State.FindDevice(second)!.Rotation));
        Click(Open(first), "Rotate left");
        Click(Open(first), "Rotate 180°");
        Assert.Equal(180, diagram.Document.State.FindDevice(first)!.Rotation);

        var at = CenterOf(diagram, surface, second);
        var zoom = diagram.Zoom;
        Click(Open(second), "Zoom in");
        Assert.Equal(zoom * 1.25, diagram.Zoom, 6);
        Assert.True((at - CenterOf(diagram, surface, second)).Length < 0.01); // around where the click was
        Click(Open(second), "Zoom out");
        Assert.Equal(zoom, diagram.Zoom, 6);

        diagram.Select([first, second]);
        Click(Open(first), "Delete"); // the click keeps a selection that it is in
        Assert.Empty(diagram.Document.Devices);
        diagram.Document.Undo();
        Assert.Equal(2, diagram.Document.Devices.Count);
    });

    [Fact]
    public void App_adds_its_own_entries_and_makes_several_edits_one_step() => Wpf.Run(window =>
    {
        var (diagram, surface, first, second) = Show(window);
        diagram.DeviceMenu = devices => [new MenuItem { Header = string.Join(" ", devices.Select(d => d.Id)) }];
        ContextMenu Open(string id) => surface.MenuAt(CenterOf(diagram, surface, id));
        Assert.Contains(Open(first).Items.OfType<MenuItem>(), i => (string)i.Header == first);
        Assert.DoesNotContain(surface.MenuAt(surface.ToView(new Point(-500, -500))).Items.OfType<MenuItem>(), i => (string)i.Header == "");

        var document = diagram.Document;
        var before = document.State;
        document.AsOneStep(() => { document.SetTag(first, "A"); document.AsOneStep(() => document.SetTag(second, "B")); document.Delete([second]); });
        document.Undo();
        Assert.Same(before, document.State);
        document.Redo();
        Assert.Equal("A", Assert.Single(document.Devices).Tag);
        var could = document.CanUndo;
        document.AsOneStep(() => { });
        Assert.Equal(could, document.CanUndo);
    });

    [Fact]
    public void Right_click_on_an_empty_place_offers_a_text_and_the_view() => Wpf.Run(window =>
    {
        var (diagram, surface, first, _) = Show(window);
        diagram.Select(first);
        var menu = surface.MenuAt(surface.ToView(new Point(-500, -500)));
        Assert.Equal(["Add text here", "Find and replace", "Zoom in", "Zoom out", "Show the whole diagram"], menu.Items.OfType<MenuItem>().Select(i => (string)i.Header));
        Assert.Equal(0, diagram.Selection.Count);
        diagram.Zoom = UiWiringDiagram.MaxZoom;
        Assert.False(surface.MenuAt(new Point(1, 1)).Items.OfType<MenuItem>().Single(i => (string)i.Header == "Zoom in").IsEnabled);
    });

    [Fact]
    public void Toolbar_has_a_switch_for_pan_mode() => Wpf.Run(window =>
    {
        var (diagram, _, _, _) = Show(window);
        var pan = Wpf.Descendants(diagram).OfType<CheckBox>().Single(c => (c.Content as string) == "Pan");
        pan.IsChecked = true;
        Assert.True(diagram.PanMode);
        diagram.PanMode = false;
        Assert.False(pan.IsChecked);
    });
}
