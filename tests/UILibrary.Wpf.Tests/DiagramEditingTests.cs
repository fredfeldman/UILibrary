using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Xml.Linq;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Projects;
using UILibrary.Wpf.Reports;

namespace UILibrary.Wpf.Tests;

/// <summary>Copying, reconnecting, inserting, lining up, finding, read-only drawings and drawing files.</summary>
public class DiagramEditingTests
{
    private static readonly DeviceLibrary Library = DeviceLibrary.CreateDefault();
    private static DiagramDevice Add(WiringDocument document, string id, double x, double y, string? tag = null) => document.AddDevice(Library.Find(id)!, new(x, y), tag);

    /// <summary>A coil and contact of one relay with a lamp: coil A2 to lamp X2, contact 14 to lamp X1.</summary>
    private static WiringDocument Relay(out DiagramDevice coil, out DiagramDevice contact, out DiagramDevice lamp)
    {
        var document = new WiringDocument();
        coil = Add(document, "relay-coil", 100, 100, "-K1");
        contact = Add(document, "contact-no", 300, 100, "-K1");
        lamp = Add(document, "lamp", 300, 300, "-P1");
        document.Connect(new(contact.Id, "14"), new(lamp.Id, "X1"));
        document.Connect(new(coil.Id, "A2"), new(lamp.Id, "X2"));
        document.UpdateWires(w => w with { Size = WireSize.Mm2(1.5), Circuit = CircuitType.DcControl });
        document.ClearHistory();
        return document;
    }

    // ---- Copy and paste ----

    [Fact]
    public void A_copy_gets_free_tags_and_numbers_and_is_one_undo_step()
    {
        var document = Relay(out var coil, out var contact, out var lamp);
        document.MoveWirePart("w1", document.RouteOf("w1").Count / 2 - 1, 0);
        var before = document.State;
        var ids = document.Duplicate([coil.Id, contact.Id, lamp.Id], new(500, 0));
        Assert.Equal((6, 4), (document.Devices.Count, document.Wires.Count));
        Assert.Equal(["-K2", "-K2", "-P2"], document.Devices.Skip(3).Select(d => d.Tag)); // still one relay
        Assert.Equal(["3", "4"], document.Wires.Skip(2).Select(w => w.Number));
        Assert.All(document.Wires, w => Assert.Equal((WireSize.Mm2(1.5), CircuitType.DcControl), (w.Size!.Value, w.Circuit)));
        Assert.Equal(contact.Position + new Vector(500, 0), document.Devices[4].Position);
        Assert.Equal(document.Devices.Skip(3).Select(d => d.Id).Concat(document.Wires.Skip(2).Select(w => w.Id)), ids);
        Assert.Equal(new TerminalRef(document.Devices[4].Id, "14"), document.Wires[2].From);
        document.Undo();
        Assert.Same(before, document.State);
        // A wire that leaves the copied part is not copied.
        document.Duplicate([lamp.Id], new(0, 300));
        Assert.Equal((4, 2), (document.Devices.Count, document.Wires.Count));
        Assert.Empty(document.Duplicate(["w1"], new(0, 0)));
        Assert.Null(document.Copy(["w1", "nothing"]));
    }

    [Fact]
    public void A_wire_moved_by_hand_goes_along_with_the_copy()
    {
        var document = new WiringDocument();
        var (a, b) = (Add(document, "fuse", 100, 100), Add(document, "lamp", 300, 400));
        document.Connect(new(a.Id, "2"), new(b.Id, "X1"));
        var part = Enumerable.Range(0, document.RouteOf("w1").Count - 1).MaxBy(i => (document.RouteOf("w1")[i + 1] - document.RouteOf("w1")[i]).Length);
        document.MoveWirePart("w1", part, 40);
        Assert.NotNull(document.Wires[0].Path);
        document.Duplicate([a.Id, b.Id], new(600, 0));
        Assert.Equal(document.RouteOf("w1").Select(p => p + new Vector(600, 0)), document.RouteOf(document.Wires[1].Id));
    }

    [Fact]
    public void Pasting_in_another_project_keeps_what_is_free_there()
    {
        var text = Relay(out var coil, out var contact, out var lamp).Copy(["d1", "d2", "d3"])!;
        var project = new WiringProject(Library);
        var (one, two) = (project.AddSheet("One").Document, project.AddSheet("Two").Document);
        Add(one, "lamp", 0, 0, "-P1");
        two.Paste(text, Library, new(20, 20));
        Assert.Equal(["-K1", "-K1", "-P2"], two.Devices.Select(d => d.Tag)); // -P1 is on the other sheet
        Assert.Equal(["1", "2"], two.Wires.Select(w => w.Number));
        Assert.Contains("missing", Assert.Throws<InvalidDataException>(() => two.Paste(text.Replace("\"lamp\"", "\"missing\""), Library)).Message);
        Assert.Throws<InvalidDataException>(() => two.Paste("Hello", Library));
        Assert.Equal(3, two.Devices.Count);
    }

    [Fact]
    public void A_copied_reference_still_joins()
    {
        var project = new WiringProject(Library);
        var (one, two) = (project.AddSheet("One").Document, project.AddSheet("Two").Document);
        var fuse = Add(one, "fuse", 200, 100);
        var down = one.AddDevice(OffPageReferences.Down, new(200, 300), "L1");
        one.Connect(new(fuse.Id, "2"), new(down.Id, OffPageReferences.Terminal));
        two.Paste(one.Copy([fuse.Id, down.Id])!, DeviceLibrary.CreateDefault());
        Assert.Equal(("L1", "1"), (two.Devices[1].Tag, two.Wires[0].Number));
        Assert.NotEqual(fuse.Tag, two.Devices[0].Tag);
    }

    // ---- Wires ----

    [Fact]
    public void A_wire_end_moves_with_everything_the_wire_has()
    {
        var document = Relay(out _, out var contact, out var lamp);
        var other = Add(document, "lamp", 500, 300, "-P2");
        document.ClearHistory();
        document.Reconnect("w1", document.Wires[0].From, new(other.Id, "X1"));
        var wire = document.Wires[0];
        Assert.Equal(("w1", new TerminalRef(contact.Id, "14"), new TerminalRef(other.Id, "X1"), "1", (WireSize?)WireSize.Mm2(1.5)), (wire.Id, wire.From, wire.To, wire.Number, wire.Size));
        document.Undo();
        Assert.False(document.CanUndo);
        Assert.NotNull(document.WhyNotReconnect("w1", new(contact.Id, "14"), new(contact.Id, "14")));
        Assert.Null(document.WhyNotReconnect("w1", new(contact.Id, "14"), new(lamp.Id, "X1"))); // where it is
        document.Connect(new(contact.Id, "14"), new(other.Id, "X1"));
        Assert.Throws<InvalidOperationException>(() => document.Reconnect("w1", new(contact.Id, "14"), new(other.Id, "X1")));
        Assert.Throws<ArgumentException>(() => document.Reconnect("w9", new(contact.Id, "14"), new(other.Id, "X1")));
    }

    [Theory]
    [InlineData("fuse", "1", "2", "3")] // another potential beyond it
    [InlineData("terminal", "1", "2", "1")] // joined inside
    public void A_device_goes_into_a_wire(string id, string from, string to, string number)
    {
        var document = Relay(out _, out var contact, out var lamp);
        var second = Add(document, "lamp", 500, 300, "-P2");
        document.Connect(new(lamp.Id, "X1"), new(second.Id, "X1"));
        document.UpdateWire("w1", w => w with { Length = 2 });
        var terminals = Library.Find(id)!.Terminals.Select(t => t.Id).ToList();
        if (!terminals.Contains(to)) (from, to) = (terminals[0], terminals[1]);
        var device = Add(document, id, 300, 200);
        var before = document.State;
        document.InsertInWire("w1", new(device.Id, from), new(device.Id, to));
        Assert.Equal(4, document.Wires.Count);
        var halves = document.Wires.Where(w => w.Touches(device.Id)).ToList();
        Assert.Equal((new TerminalRef(contact.Id, "14"), new TerminalRef(lamp.Id, "X1")), (halves[0].From, halves[1].To));
        Assert.Equal(("1", number), (halves[0].Number, halves[1].Number));
        // What was joined to the far end goes along.
        Assert.Equal(number, document.Wires.Single(w => w.Touches(second.Id)).Number);
        Assert.All(halves, w => Assert.Equal((WireSize.Mm2(1.5), CircuitType.DcControl, (double?)null), (w.Size!.Value, w.Circuit, w.Length)));
        document.Undo();
        Assert.Same(before, document.State);
        Assert.Throws<InvalidOperationException>(() => document.InsertInWire("w1", new(device.Id, from), new(device.Id, from)));
    }

    // ---- Lining up ----

    [Fact]
    public void Things_line_up_and_get_equal_gaps()
    {
        var document = new WiringDocument();
        string[] ids = [Add(document, "lamp", 100, 100).Id, Add(document, "fuse", 160, 250).Id, Add(document, "lamp", 130, 600).Id];
        IEnumerable<Rect> Bounds() => document.Devices.Select(d => d.Bounds);
        document.Align(ids, DiagramAlignment.Left);
        Assert.All(Bounds(), b => Assert.Equal(100, b.Left));
        document.Undo();
        document.Align(ids, DiagramAlignment.Right);
        Assert.Single(Bounds().Select(b => b.Right).Distinct());
        document.Align(ids, DiagramAlignment.Center);
        Assert.All(document.Devices, d => Assert.Equal(d.Position, document.Snap(d.Position)));
        document.Distribute(ids, Orientation.Vertical);
        var rows = Bounds().ToList();
        Assert.Equal((100, 600), (rows[0].Top, rows[2].Top));
        Assert.InRange(Math.Abs((rows[1].Top - rows[0].Bottom) - (rows[2].Top - rows[1].Bottom)), 0, 10);
        document.Align(ids, DiagramAlignment.Top);
        Assert.All(Bounds(), b => Assert.Equal(100, b.Top));
        document.ClearHistory();
        document.Align(ids[..1], DiagramAlignment.Bottom);
        document.Distribute(ids[..2], Orientation.Horizontal);
        Assert.False(document.CanUndo);
    }

    // ---- Find and replace ----

    [Fact]
    public void Find_and_replace_covers_tags_numbers_and_texts()
    {
        var document = Relay(out _, out _, out _);
        var note = document.AddText("k1 opens at 1 bar", new(0, 0));
        Assert.Equal([DiagramMatchKind.Tag, DiagramMatchKind.Tag, DiagramMatchKind.Text], document.Find("K1").Select(m => m.Kind));
        Assert.Equal(2, document.Find("K1", matchCase: true).Count);
        Assert.Empty(document.Find(""));
        document.ClearHistory();
        Assert.Equal(3, document.Replace("K1", "K7"));
        Assert.Equal(["-K7", "-K7", "-P1"], document.Devices.Select(d => d.Tag));
        Assert.Equal("K7 opens at 1 bar", document.Texts[0].Text);
        document.Undo();
        Assert.False(document.CanUndo);
        Assert.Equal(1, document.Replace("1", "101", ids: ["w1"]));
        Assert.Equal(["101", "2"], document.Wires.Select(w => w.Number));
        // A text cannot be empty.
        Assert.Equal(0, document.Replace("k1 opens at 1 bar", "", ids: [note.Id]));
        Assert.Equal(0, document.Replace("nowhere", "x"));
    }

    // ---- The control ----

    private static (UiWiringDiagram Diagram, WiringDiagramSurface Surface) Show(Window window, WiringDocument document)
    {
        string? clipboard = null;
        var diagram = new UiWiringDiagram { Document = document, ReadClipboard = () => clipboard, WriteClipboard = text => clipboard = text };
        (window.Width, window.Height) = (1300, 800);
        window.Content = diagram;
        Wpf.Settle();
        return (diagram, Wpf.Descendants(diagram).OfType<WiringDiagramSurface>().Single());
    }

    private static void Drag(WiringDiagramSurface surface, Point from, Point to)
    {
        surface.Press(MouseButton.Left, surface.ToView(from));
        surface.Drag(surface.ToView(to));
        surface.Release(surface.ToView(to));
    }

    private static Point End(UiWiringDiagram diagram, TerminalRef end)
    {
        var device = diagram.Document.State.FindDevice(end.DeviceId)!;
        return device.PositionOf(device.Definition.FindTerminal(end.TerminalId)!);
    }

    [Fact]
    public void The_clipboard_commands_copy_cut_paste_and_duplicate() => Wpf.Run(window =>
    {
        var (diagram, surface) = Show(window, Relay(out _, out _, out _));
        Assert.False(ApplicationCommands.Copy.CanExecute(null, surface));
        ApplicationCommands.Paste.Execute(null, surface);
        Assert.Contains("clipboard", diagram.StatusText);
        diagram.SelectAll();
        ApplicationCommands.Copy.Execute(null, surface);
        ApplicationCommands.Paste.Execute(null, surface);
        Assert.Equal((6, 5), (diagram.Document.Devices.Count, diagram.Selection.Count)); // the copy is selected
        Assert.NotEqual(diagram.Document.Devices[0].Position, diagram.Document.Devices[3].Position);
        ApplicationCommands.Paste.Execute(null, surface);
        Assert.Equal(9, diagram.Document.Devices.Select(d => d.Position).Distinct().Count());
        ApplicationCommands.Cut.Execute(null, surface);
        Assert.Equal(6, diagram.Document.Devices.Count);
        Assert.True(diagram.Paste(new Point(1000, 40)));
        Assert.Equal((1000.0, 40.0), (diagram.Document.Devices.Skip(6).Min(d => d.Position.X), diagram.Document.Devices.Skip(6).Min(d => d.Position.Y)));
        UiWiringDiagram.DuplicateCommand.Execute(null, surface);
        Assert.Equal(12, diagram.Document.Devices.Count);
        // Out of view, it comes into view.
        diagram.Zoom = 2;
        diagram.WriteClipboard(diagram.Document.Copy(["d1"])!);
        diagram.GoTo(diagram.Document.Devices.MaxBy(d => d.Position.X)!.Id);
        Assert.True(diagram.Paste());
        Assert.True(surface.IsInView(diagram.Selection.Device!.Bounds));
        diagram.WriteClipboard("{}");
        Assert.False(diagram.Paste());
        Assert.StartsWith("This cannot go on the drawing", diagram.StatusText);
        diagram.WriteClipboard = _ => throw new System.Runtime.InteropServices.COMException();
        var count = diagram.Document.Devices.Count;
        ApplicationCommands.Cut.Execute(null, surface);
        Assert.Equal(count, diagram.Document.Devices.Count); // not lost
    });

    [Fact]
    public void Dragging_the_handle_of_a_wire_moves_its_end_and_a_terminal_still_begins_a_new_wire() => Wpf.Run(window =>
    {
        var document = Relay(out _, out var contact, out var lamp);
        var other = Add(document, "lamp", 600, 300, "-P2");
        var (diagram, surface) = Show(window, document);
        diagram.Select("w1");
        var route = surface.Routes["w1"];
        var handle = route[^1] + (route[^2] - route[^1]) / (route[^2] - route[^1]).Length * 15;
        Assert.Equal(("w1", false), (surface.EndHandleAt(handle)!.Value.Wire.Id, surface.EndHandleAt(handle)!.Value.IsFrom));
        // A mistake says why, and changes nothing.
        Drag(surface, handle, End(diagram, new(contact.Id, "14")));
        Assert.Equal(("A wire needs two different terminals.", new TerminalRef(lamp.Id, "X1")), (diagram.StatusText, document.Wires[0].To));
        Drag(surface, handle, End(diagram, new(other.Id, "X1")));
        Assert.Equal((2, new TerminalRef(other.Id, "X1")), (document.Wires.Count, document.Wires[0].To));
        Assert.Equal(["w1"], diagram.Selection.Ids);
        Drag(surface, End(diagram, new(other.Id, "X1")), End(diagram, new(lamp.Id, "X1")));
        Assert.Equal(3, document.Wires.Count);
        diagram.Select("d1");
        Assert.Null(surface.EndHandleAt(handle));
    });

    [Fact]
    public void A_device_placed_on_a_wire_goes_into_it() => Wpf.Run(window =>
    {
        var document = new WiringDocument();
        var (top, bottom) = (Add(document, "lamp", 300, 100), Add(document, "lamp", 300, 500));
        document.Connect(new(top.Id, "X2"), new(bottom.Id, "X1"));
        var (diagram, surface) = Show(window, document);
        var middle = surface.Routes["w1"][0] + (surface.Routes["w1"][^1] - surface.Routes["w1"][0]) / 2;
        var added = new List<int>();
        diagram.DeviceAdded += (_, _) => added.Add(document.Wires.Count);
        diagram.StartPlacing(Library.Find("fuse")!);
        surface.Drag(surface.ToView(middle + new Vector(9, 0)));
        Assert.Equal("Goes into wire 1", diagram.StatusText);
        surface.Drag(surface.ToView(middle + new Vector(200, 0)));
        Assert.StartsWith("Click on the drawing", diagram.StatusText);
        surface.Press(MouseButton.Left, surface.ToView(middle + new Vector(9, 0)));
        Assert.Equal((2, 3), (document.Wires.Count, document.Devices.Count));
        Assert.Equal([2], added); // the app hears of it when it is all done
        var fuse = document.Devices[2];
        Assert.Equal((new TerminalRef(fuse.Id, "1"), new TerminalRef(fuse.Id, "2")), (document.Wires[0].To, document.Wires[1].From));
        Assert.Equal(End(diagram, new(top.Id, "X2")).X, End(diagram, new(fuse.Id, "1")).X);
        document.Undo();
        Assert.Equal((1, 2), (document.Wires.Count, document.Devices.Count));
        // Lying across the wire, or drawn as a box, it stays beside it.
        diagram.AddDevice(Library.Find("fuse")!, middle, 90);
        Assert.Single(document.Wires);
        Assert.Null(surface.InsertionFor(new DiagramDevice("", Library.Definitions.First(d => d.DrawingFor(default) is null), middle - new Vector(50, 50), "")).Into);
    });

    [Fact]
    public void Keys_that_somebody_holds_do_not_disturb_the_tests() => Wpf.Run(window =>
    {
        var (_, surface) = Show(window, Relay(out _, out _, out _));
        surface.Focus();
        var keys = new byte[256];
        keys[KeyInterop.VirtualKeyFromKey(Key.Space)] = 0x80;
        Wpf.SetKeyboardState(keys);
        Assert.True(Keyboard.IsKeyDown(Key.Space));
        Wpf.Settle();
        Assert.False(Keyboard.IsKeyDown(Key.Space));
    });

    [Fact]
    public void The_inspector_changes_everything_selected_in_one_step() => Wpf.Run(window =>
    {
        var (diagram, _) = Show(window, Relay(out _, out _, out _));
        diagram.Document.UpdateWire("w2", w => w with { Voltage = 24 });
        diagram.Document.ClearHistory();
        diagram.SelectAll();
        var selection = diagram.Selection;
        Assert.Equal("3 devices, 2 wires", selection.Title);
        Assert.Equal((true, true, false, false, false), (selection.HasDevices, selection.HasWires, selection.HasPipes, selection.HasTexts, selection.HasDevice));
        Assert.Equal(("", "Several values", null, "Several values"), (selection.Tag, selection.Hints.Tag, selection.Voltage, selection.Hints.Voltage));
        Assert.Equal((CircuitType.DcControl, (string?)null, "1.5 mm²", ""), (selection.Circuit, selection.Hints.Circuit, selection.Size, selection.ColorOverride));
        var voltage = Wpf.Descendants(diagram).OfType<UiNumericField>().Single(f => f.IsVisible && (string?)f.Label == "Voltage");
        Assert.Equal("Several values", voltage.Placeholder);
        voltage.Text = "48";
        voltage.Commit();
        Assert.All(diagram.Document.Wires, w => Assert.Equal(48, w.Voltage));
        selection.Size = "14 AWG";
        selection.ColorOverride = "BU";
        selection.Rotation = 90;
        Assert.All(diagram.Document.Wires, w => Assert.Equal((WireSize.Awg(14), "BU"), (w.Size!.Value, w.ColorOverride)));
        Assert.All(diagram.Document.Devices, d => Assert.Equal(90, d.Rotation));
        for (var i = 0; i < 4; i++) diagram.Document.Undo();
        Assert.False(diagram.Document.CanUndo);
        Assert.Throws<FormatException>(() => selection.Size = "thick");
        // Leaving a field that says "Several values" changes nothing.
        selection.Rotation = null;
        selection.Circuit = null;
        Assert.False(diagram.Document.CanUndo);
        var texts = new[] { diagram.Document.AddText("a", new(0, 0)).Id, diagram.Document.AddText("b", new(0, 50)).Id };
        diagram.Select(texts);
        selection.IsTextBold = true;
        Assert.All(diagram.Document.Texts, t => Assert.True(t.IsBold));
        Assert.Equal(["a", "b"], diagram.Document.Texts.Select(t => t.Text));
    });

    [Fact]
    public void A_read_only_drawing_can_be_looked_at_but_not_changed() => Wpf.Run(window =>
    {
        var document = Relay(out var coil, out var contact, out var lamp);
        var text = document.AddText("Note", new(600, 100));
        document.ClearHistory();
        var (diagram, surface) = Show(window, document);
        diagram.StartPlacing(Library.Find("fuse")!);
        diagram.IsReadOnly = true;
        Wpf.Settle();
        Assert.Null(diagram.Placing);
        var state = document.State;
        var middle = lamp.Position + (Vector)lamp.Size / 2;
        Drag(surface, middle, middle + new Vector(100, 50));
        Assert.Equal([lamp.Id], diagram.Selection.Ids);
        Drag(surface, End(diagram, new(coil.Id, "A1")), End(diagram, new(contact.Id, "13")));
        diagram.Select("w1");
        var route = surface.Routes["w1"];
        Drag(surface, route[0] + (route[1] - route[0]) / 2, route[0] + new Vector(80, 80));
        diagram.SelectAll();
        foreach (var command in new RoutedCommand[] { ApplicationCommands.Delete, ApplicationCommands.Cut, ApplicationCommands.Paste, ApplicationCommands.Undo, UiWiringDiagram.RotateCommand, UiWiringDiagram.DuplicateCommand, UiWiringDiagram.AddTextCommand })
        {
            Assert.False(command.CanExecute(null, surface), command.Name);
            command.Execute(null, surface);
        }
        UiWiringDiagram.AlignCommand.Execute(DiagramAlignment.Left, surface);
        foreach (var key in new[] { Key.R, Key.T, Key.Left, Key.F2 })
            surface.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(surface)!, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
        diagram.EditText(text.Id);
        diagram.StartPlacingText();
        Assert.Same(state, document.State);
        Assert.Null(surface.TextEditor);
        Assert.False(diagram.IsPlacingText);
        Assert.True(ApplicationCommands.Copy.CanExecute(null, surface));
        Assert.Equal(["Copy", "Zoom in", "Zoom out", "Show the whole diagram"], surface.MenuAt(surface.ToView(middle)).Items.OfType<MenuItem>().Select(i => (string)i.Header));
        Assert.DoesNotContain(Wpf.Descendants(diagram).OfType<UiTextField>(), f => f.IsVisible && f.IsEnabled);
        document.SetTag(lamp.Id, "-P9"); // the app still can
        Assert.Equal("-P9", document.Devices[2].Tag);
    });

    [Fact]
    public void A_double_click_or_Enter_opens_an_item_for_the_app() => Wpf.Run(window =>
    {
        var document = Relay(out _, out _, out var lamp);
        var text = document.AddText("Note", new(600, 100));
        var (diagram, surface) = Show(window, document);
        var middle = lamp.Position + (Vector)lamp.Size / 2;
        Assert.False(surface.Activate(middle)); // nobody listens
        var opened = new List<string>();
        diagram.ItemActivated += (_, e) => opened.Add(e.Id + (e.Device?.Tag ?? e.Wire?.Number ?? e.Text?.Text));
        Assert.True(surface.Activate(middle));
        diagram.Select("w1");
        surface.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(surface)!, 0, Key.Enter) { RoutedEvent = Keyboard.KeyDownEvent });
        Assert.False(surface.Activate(new(-500, -500)));
        Assert.True(surface.Activate(text.Position + new Vector(5, 5)));
        Assert.NotNull(surface.TextEditor); // a text opens for typing
        diagram.IsReadOnly = true;
        Assert.True(surface.Activate(text.Position + new Vector(5, 5)));
        Assert.Equal([lamp.Id + "-P1", "w11", text.Id + "Note"], opened);
    });

    [Fact]
    public void A_check_leads_to_its_place() => Wpf.Run(window =>
    {
        var document = Relay(out var coil, out _, out _);
        var far = Add(document, "lamp", 6000, 4000, "-P9");
        var (diagram, surface) = Show(window, document);
        Assert.True(diagram.Zoom < 0.5);
        diagram.Rules.Clear();
        diagram.Rules.Add(new Rule([far.Id]));
        Wpf.Settle();
        var check = Wpf.Descendants(diagram).OfType<Button>().Single(b => b.DataContext is DiagramIssue && b.CommandParameter is DiagramIssue);
        Assert.True(check.IsEnabled);
        ((System.Windows.Automation.Provider.IInvokeProvider)new System.Windows.Automation.Peers.ButtonAutomationPeer(check)).Invoke();
        Wpf.Settle();
        Assert.Equal([far.Id], diagram.Selection.Ids);
        Assert.Equal(0.8, diagram.Zoom, 6);
        Assert.True((surface.ViewCenter - (far.Position + (Vector)far.Size / 2)).Length < 1);
        // What is in view already does not move.
        var center = surface.ViewCenter;
        diagram.GoTo(far.Id);
        Assert.Equal(center, surface.ViewCenter);
        // Right after the drawing was changed for another, which else would be shown whole.
        diagram.Document = Relay(out _, out _, out _);
        diagram.Document = document;
        diagram.GoTo(coil.Id);
        Wpf.Settle();
        Assert.True(diagram.Zoom >= 0.8 && surface.IsInView(coil.Bounds));
        // Before it is on the screen.
        var early = new UiWiringDiagram { Document = document };
        early.GoTo(far.Id);
        window.Content = early;
        Wpf.Settle();
        var view = Wpf.Descendants(early).OfType<WiringDiagramSurface>().Single();
        Assert.True(early.Zoom >= 0.8 && view.IsInView(far.Bounds) && !view.IsInView(coil.Bounds));
    });

    private sealed class Rule(string[] ids) : IDiagramRule
    {
        public IEnumerable<DiagramIssue> Check(DiagramState state) => [new(IssueSeverity.Warning, "Look here", ids)];
    }

    [Fact]
    public void The_bar_finds_and_replaces_one_after_the_other() => Wpf.Run(window =>
    {
        var document = Relay(out _, out _, out _);
        Add(document, "relay-coil", 600, 100, "-K10");
        var (diagram, surface) = Show(window, document);
        ApplicationCommands.Replace.Execute(null, surface);
        Wpf.Settle();
        var bar = Wpf.Descendants(diagram).OfType<Border>().Single(b => b.Name == "PART_FindBar");
        Assert.True(bar.IsVisible);
        Wpf.Descendants(bar).OfType<UiTextField>().First().Text = "k1";
        var finder = diagram.Finder;
        Assert.Equal(("1 of 3", "d1"), (finder.Message, diagram.Selection.Device?.Id));
        finder.FindPrevious();
        Assert.Equal(("3 of 3", "-K10"), (finder.Message, diagram.Selection.Tag));
        finder.FindNext();
        finder.Replacement = "K1";
        finder.MatchCase = true;
        Assert.Equal("Not found", finder.Message);
        finder.MatchCase = false;
        finder.Replacement = "K2";
        finder.Replace(); // coil and contact together
        Assert.Equal(["-K2", "-K2", "-P1", "-K10"], document.Devices.Select(d => d.Tag));
        Assert.Equal("-K10", diagram.Selection.Tag);
        finder.Replacement = "K";
        finder.ReplaceAll();
        Assert.Equal("1 replaced", finder.Message);
        finder.Text = "K0";
        finder.Replacement = "K2";
        finder.ReplaceAll();
        Assert.Equal("1 replaced. Already in use: -K2", finder.Message);
        document.Undo();
        Assert.Single(finder.Matches);
        finder.Text = "";
        Assert.Equal("", finder.Message);
        UiWiringDiagram.CloseFinderCommand.Execute(null, diagram);
        Wpf.Settle();
        Assert.False(bar.IsVisible);
    });

    // ---- Drawing files ----

    private static WiringDocument OnSheet()
    {
        var document = Relay(out _, out _, out _);
        document.Sheet = new DiagramSheet(PaperSizes.Find("A4")!);
        document.UpdateWire("w1", w => w with { ColorOverride = "GNYE" });
        document.UpdateWire("w2", w => w with { ColorOverride = "RD" });
        document.AddText("Öffner <1> & 1,5 mm²\n50 %%", new(500, 300));
        document.Watermark = new DiagramWatermark { Text = new("DRAFT") };
        document.Legend = new ProjectLegend { Details = [new("Project", "Line 4")] };
        return document;
    }

    [Fact]
    public void An_SVG_file_has_the_size_the_texts_and_the_colors() => Wpf.Run(window =>
    {
        var (diagram, _) = Show(window, OnSheet());
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".svg");
        try
        {
            UiExport.Save(diagram, path);
            var root = XDocument.Load(path).Root!;
            XNamespace svg = "http://www.w3.org/2000/svg";
            Assert.Equal(("297mm", "210mm", "Line 4"), ((string)root.Attribute("width")!, (string)root.Attribute("height")!, (string)root.Element(svg + "title")!));
            Assert.Equal(["Frame", "Legend", "Wires", "Devices", "Numbers", "Texts", "Watermark"], root.Elements(svg + "g").Select(g => (string)g.Attribute("id")!));
            var texts = root.Descendants(svg + "text").Select(t => t.Value).ToList();
            foreach (var text in new[] { "-K1", "-P1", "14", "1 GNYE", "2 RD", "DRAFT", "Line 4" }) Assert.Contains(text, texts);
            Assert.Contains("Öffner <1> & 1,5 mm²", string.Concat(texts));
            var wires = root.Elements(svg + "g").Single(g => (string)g.Attribute("id")! == "Wires").Descendants(svg + "path").ToList();
            Assert.Equal(["#1d8a3a", "#c2a800", "#c81e1e"], wires.Select(w => (string)w.Attribute("stroke")!));
            Assert.NotNull(wires[1].Attribute("stroke-dasharray"));
            Assert.All(root.Descendants(svg + "path"), p => Assert.Matches(@"^M[-0-9.,MLHVCSQTAz ]+$", (string)p.Attribute("d")!));
        }
        finally { File.Delete(path); }
    });

    [Fact]
    public void A_DXF_file_is_in_millimeters_with_layers() => Wpf.Run(_ =>
    {
        var document = OnSheet();
        using var file = new MemoryStream();
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE"); // no decimal commas
            DiagramPrinter.WriteDxf(document, file);
        }
        finally { CultureInfo.CurrentCulture = before; }
        var lines = System.Text.Encoding.ASCII.GetString(file.ToArray()).Split("\r\n");
        var pairs = Enumerable.Range(0, lines.Length / 2).Select(i => (Code: int.Parse(lines[2 * i], CultureInfo.InvariantCulture), Value: lines[2 * i + 1])).ToList();
        Assert.Equal((0, "EOF"), pairs[^1]);
        Assert.Equal(pairs.Count(p => p is (0, "SECTION")), pairs.Count(p => p is (0, "ENDSEC")));
        Assert.Equal(pairs.Count(p => p is (0, "TABLE")), pairs.Count(p => p is (0, "ENDTAB")));
        Assert.Equal(pairs.Count(p => p is (0, "POLYLINE")), pairs.Count(p => p is (0, "SEQEND")));
        // Everything is on a layer of the table.
        var layers = pairs.Select((p, i) => (p, i)).Where(x => x.p is (0, "LAYER")).Select(x => pairs[x.i + 1].Value).ToHashSet();
        Assert.Equal(["0", "WATERMARK", "FRAME", "LEGEND", "WIRES", "DEVICES", "NUMBERS", "TEXTS"], layers); // the watermark lies under the rest
        Assert.DoesNotContain(pairs, p => p.Code == 8 && !layers.Contains(p.Value));
        var texts = pairs.Where(p => p.Code == 1).Select(p => p.Value).ToList();
        Assert.Contains("1 GNYE", texts);
        Assert.Contains(texts, t => t.StartsWith("\\U+00D6ffner <1> & 1,5 mm\\U+00B2"));
        Assert.All(pairs.Where(p => p.Code is >= 10 and < 60), p => Assert.True(double.TryParse(p.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var _), p.Value));
        // The end of the first wire: 1 unit is 0.25 mm, and up is positive.
        var at = pairs.FindIndex(p => p is (8, "WIRES"));
        var x = pairs.Skip(at).First(p => p.Code == 10 && p.Value != "0.0").Value;
        Assert.Equal(document.RouteOf("w1")[0].X * 0.25, double.Parse(x, CultureInfo.InvariantCulture), 2);
        var y = pairs.Skip(at).First(p => p.Code == 20 && p.Value != "0.0").Value;
        Assert.Equal(210 - document.RouteOf("w1")[0].Y * 0.25, double.Parse(y, CultureInfo.InvariantCulture), 2);
        Assert.Contains(pairs.Skip(at).Take(200), p => p is (62, "10") or (62, "12"));
    });

    [Fact]
    public void Only_a_wiring_diagram_becomes_a_drawing_file() => Wpf.Run(_ =>
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".dxf");
        Assert.Throws<ArgumentException>(() => UiExport.Save(new Table.UiTable(), path));
        Assert.False(File.Exists(path));
    });
}
