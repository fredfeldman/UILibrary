using System.Collections.Immutable;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using UILibrary.Wpf.CodeEditing;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Formulas;
using UILibrary.Wpf.Instruments;
using UILibrary.Wpf.Projects;

namespace UILibrary.Wpf.Tests;

/// <summary>Small mistakes that a review of the code found.</summary>
public class SmallBugTests
{
    private static readonly DeviceLibrary Library = DeviceLibrary.CreateDefault();
    private static DiagramDevice Add(ProjectSheet sheet, string id, double x, double y = 200, string? tag = null) => sheet.Document.AddDevice(Library.Find(id)!, new(x, y), tag);
    private static bool Press(UIElement target, Key key)
    {
        var e = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(target)!, 0, key) { RoutedEvent = Keyboard.KeyDownEvent };
        target.RaiseEvent(e);
        Wpf.Settle();
        return e.Handled;
    }

    // ---- Formulas ----

    [Theory]
    [InlineData("\"Lo", false)]
    [InlineData("“Lo", false)]
    [InlineData("“a” & “Lo", false)]
    [InlineData("“a” & Lo", true)]
    [InlineData("“a\" & Lo", true)]
    public void Names_are_not_suggested_inside_a_text(string text, bool isOpen) => Wpf.Run(window =>
    {
        var field = new UiFormulaField { Width = 400, Text = text, Names = [new("Load", 1), new("Loss", 2)] };
        window.Content = field;
        Wpf.Settle();
        Assert.True(field.Focus());
        field.CaretIndex = text.Length;
        field.Suggest(true);
        Assert.Equal(isOpen, field.Suggestions.Any());
    });

    [Theory]
    [InlineData("IF(Known, 10 / Zero, 1)", null)]
    [InlineData("IF(Known, 1, 10 / Zero)", null)]
    [InlineData("IFEMPTY(3, 10 / Zero)", 3.0)]
    [InlineData("IFEMPTY(Known, 4)", 4.0)]
    public void Only_the_values_that_are_needed_are_worked_out(string text, object? result) =>
        Assert.Equal(result, Formula.Parse(text).Evaluate(name => name == "Zero" ? 0.0 : null));

    // ---- Code ----

    private static List<CodeLine> Read(string language, string text)
    {
        var document = new CodeDocument();
        document.SetText(text);
        var scanner = new CodeScanner(document);
        scanner.Reset(CodeLanguage.Find(language));
        scanner.ReadTo(int.MaxValue);
        return document.Lines;
    }

    [Fact]
    public void Comments_of_structured_text_can_be_in_each_other()
    {
        var line = Read("Structured Text", "(* a (* b *) IF *) x := 1;")[0];
        Assert.Equal((0, 18, CodeKind.Comment), (line.Tokens[0].Start, line.Tokens[0].Length, line.Tokens[0].Kind));
        Assert.Empty(line.Signs);
        var lines = Read("Structured Text", "(* a (*\nb *) IF\n(*)*) END_IF\n*) IF x THEN\nEND_IF");
        Assert.All(lines.Take(3), l => Assert.Equal((CodeKind.Comment, l.Text.Length), (l.Tokens.Single().Kind, l.Tokens.Single().Length)));
        Assert.Equal((2, 1), (lines[3].Tokens[0].Length, lines[3].Signs.Length));
        Assert.Equal(0, lines[^1].After.Span);
        Assert.NotEqual(0, Read("Structured Text", "(* (* *)")[^1].After.Span);
        // In C# the first end counts.
        Assert.Equal(CodeKind.Keyword, Read("C#", "/* a /* b */ if")[0].Tokens[^1].Kind);
    }

    // ---- Pressure and enthalpy ----

    [Fact]
    public void The_tip_at_a_corner_goes_with_the_cycle() => Wpf.Run(window =>
    {
        var r = Refrigerant.Get("R290");
        var diagram = new UiPressureEnthalpyDiagram { Width = 700, Height = 420, Refrigerant = r, Cycle = new(r, 3.45, 13.7, -2, 35, 65) };
        window.Content = diagram;
        Wpf.Settle();
        diagram.Focus();
        // Escape is only for a tip that shows.
        Assert.True(Press(diagram, Key.Right));
        Assert.True(Press(diagram, Key.Escape));
        Press(diagram, Key.Right);
        diagram.Cycle = new(r, 4, 13.7, 5, 35, 65);
        Wpf.Settle();
        Assert.True(Press(diagram, Key.Escape));
        Press(diagram, Key.Right);
        diagram.Cycle = new(r, 13.7, 3.45, -2, 35, 65);
        Wpf.Settle();
        Assert.False(diagram.Cycle.IsValid);
        Assert.False(Press(diagram, Key.Escape));
    });

    // ---- Mounting plate ----

    private static LayoutLabel? OnlyB(string key) => key == "b" ? new("-F1", "Fuse") : null;

    [Fact]
    public void What_is_no_longer_there_takes_no_room_on_the_plate() => Wpf.Run(window =>
    {
        var layout = new PanelLayout();
        // "a" was deleted. It stays in the layout for undo.
        layout.Commit(layout.State with { Items = [new LayoutItem("b", 100, 100, 100, 100) { OnRail = false }, new LayoutItem("a", 100, 100, 150, 150) { OnRail = false }] });
        var view = new UiPanelLayout { Layout = layout, LabelOf = OnlyB };
        window.Content = view;
        Wpf.Settle();
        var zoom = Math.Min((view.ActualWidth - 56) / 700, (view.ActualHeight - 56) / 900);
        Point At(double x, double y) => new((view.ActualWidth - 700 * zoom) / 2 + x * zoom, (view.ActualHeight - 900 * zoom) / 2 + y * zoom);
        Assert.True(view.Press(At(150, 150)));
        view.Release();
        Assert.Equal("b", view.Selected);
        Assert.False(view.Press(At(230, 230)));

        var danger = ((SolidColorBrush)window.FindResource("Ui.Brush.Danger")).Color;
        Assert.DoesNotContain(danger, Colors(VisualTreeHelper.GetDrawing(view)));
        view.LabelOf = key => new(key, "");
        Wpf.Settle();
        Assert.Contains(danger, Colors(VisualTreeHelper.GetDrawing(view)));

        var item = new LayoutItem("c", 0, 0, 80, 80) { OnRail = false };
        var state = LayoutState.Empty with { Items = [new LayoutItem("a", 0, 0, 700, 900)] };
        Assert.Equal(new Point(0, 0), PanelLayout.Place(state, item).Items[^1].Bounds.TopLeft); // no room
        Assert.Equal(new Point(20, 20), PanelLayout.Place(state, item, OnlyB).Items[^1].Bounds.TopLeft);

        static IEnumerable<Color> Colors(Drawing? drawing) => drawing switch
        {
            DrawingGroup group => group.Children.SelectMany(Colors),
            GeometryDrawing shape => new[] { shape.Brush, shape.Pen?.Brush }.OfType<SolidColorBrush>().Select(b => b.Color),
            _ => [],
        };
    });

    [Fact]
    public void An_arrow_key_moves_a_rail_only_in_its_direction() => Wpf.Run(window =>
    {
        var layout = new PanelLayout();
        layout.Commit(layout.State with { Fixtures = [new Fixture("f1", FixtureKind.Rail, 22.5, 112.5, 400, 35)], Items = [new LayoutItem("a", 50, 80, 50, 100)] });
        var view = new UiPanelLayout { Layout = layout, LabelOf = key => new(key, "") };
        window.Content = view;
        Wpf.Settle();
        view.Focus();
        view.Selected = "f1";
        Press(view, Key.Right);
        Assert.Equal((112.5, 80.0), (layout.State.Fixtures[0].Y, layout.State.Items[0].Y));
        Assert.True(layout.State.Fixtures[0].X > 22.5);
        var x = layout.State.Fixtures[0].X;
        Press(view, Key.Down);
        Assert.Equal(x, layout.State.Fixtures[0].X);
        Assert.True(layout.State.Fixtures[0].Y > 112.5);
    });

    [Fact]
    public void A_loaded_layout_shows_and_its_steps_can_be_cleared()
    {
        var layout = new PanelLayout();
        layout.AddFixture(FixtureKind.Rail);
        layout.AddFixture(FixtureKind.Duct);
        layout.Undo();
        var changes = 0;
        layout.Changed += (_, _) => changes++;
        layout.Restore(LayoutState.Empty with { PlateWidth = 500 });
        Assert.Equal(1, changes);
        layout.ClearHistory();
        Assert.Equal((false, false), (layout.CanUndo, layout.CanRedo));
        layout.Undo();
        Assert.Equal(500, layout.State.PlateWidth);
    }

    // ---- References and wire numbers ----

    private static (ProjectSheet Sheet, DiagramWire Wire) Linked(WiringProject project, string tag)
    {
        var sheet = project.AddSheet("");
        var (link, lamp) = (sheet.Document.AddDevice(OffPageReferences.Up, new(100, 100), tag), Add(sheet, "lamp", 100));
        return (sheet, sheet.Document.Connect(new(link.Id, OffPageReferences.Terminal), new(lamp.Id, "X1")));
    }

    [Fact]
    public void The_name_of_a_reference_is_the_same_in_large_and_small_letters()
    {
        var project = new WiringProject(Library);
        var (one, first) = Linked(project, "Feed");
        var (two, second) = Linked(project, "FEED");
        Assert.Same(project.Index.NetOf(new(one, 1, first)), project.Index.NetOf(new(two, 2, second)));
        Assert.Equal(2, project.Index.Links["feed"].Count());
        Assert.NotNull(project.Index.OtherPlaces(one, one.Document.Devices[0]));
        Assert.DoesNotContain(ProjectChecks.Run(project), i => i.Message.Contains("leads nowhere"));
        project.RenumberWires();
        Assert.Equal(["1", "1"], new[] { one, two }.Select(s => s.Document.Wires[0].Number));
        Assert.Single(ProjectLists.Wires(project.Index));
        // A new one must not join by chance, and copies keep the number of what they join.
        two.Document.AddDevice(OffPageReferences.Up, new(400, 100), "ref1");
        Assert.Equal("REF2", one.Document.AddDevice(OffPageReferences.Up, new(700, 100)).Tag);
        two.Document.SetTag(two.Document.Devices[0].Id, "feed");
        var copies = one.Document.Duplicate(one.Document.Devices.Take(2).Select(d => d.Id).ToArray(), new(300, 0));
        Assert.Equal("1", one.Document.Wires[^1].Number);
        Assert.NotEmpty(copies);
    }

    private static DiagramWire Wire(ProjectSheet sheet, double x)
    {
        var (fuse, lamp) = (Add(sheet, "fuse", x), Add(sheet, "lamp", x, 400));
        return sheet.Document.Connect(new(fuse.Id, "2"), new(lamp.Id, "X1"));
    }

    [Fact]
    public void A_new_wire_gets_a_number_of_its_sheet()
    {
        var project = new WiringProject(Library);
        var (one, two) = (project.AddSheet("One"), project.AddSheet("Two"));
        for (var i = 0; i < 5; i++) Wire(one, 100 + i * 100);
        Assert.Equal("6", Wire(two, 100).Number); // one after the other
        project.SetNumbering(WireNumbering.BySheet);
        project.RenumberWires();
        Assert.Equal("201", two.Document.Wires[0].Number);
        Assert.Equal("106", Wire(one, 700).Number);
        Assert.Equal("202", Wire(two, 200).Number);
        // A copy and the wire behind a new fuse too.
        one.Document.Duplicate(one.Document.Devices.Take(2).Select(d => d.Id).ToArray(), new(0, 400));
        Assert.Equal("107", one.Document.Wires[^1].Number);
        var fuse = Add(one, "fuse", 100, 300);
        one.Document.InsertInWire("w1", new(fuse.Id, "1"), new(fuse.Id, "2"));
        Assert.Equal(["101", "108"], one.Document.Wires.Where(w => w.Touches(fuse.Id)).Select(w => w.Number));
        // The first one of a sheet, and one that was chosen by hand on another.
        two.Document.UpdateWire("w1", w => w with { Number = "301", KeepsNumber = true });
        Assert.Equal("302", Wire(project.AddSheet("Three"), 100).Number);
    }

    [Fact]
    public void Numbers_by_sheet_go_on_after_99()
    {
        var project = new WiringProject(Library);
        project.SetNumbering(WireNumbering.BySheet);
        var one = project.AddSheet("One");
        Assert.Equal("101", Wire(one, 100).Number);
        one.Document.UpdateWire("w1", w => w with { Number = "199" });
        Assert.Equal(["1100", "1101", "1102"], new[] { Wire(one, 200), Wire(one, 300), Wire(one, 400) }.Select(w => w.Number));
        // The other sheets take as many digits, so that sheet 1, wire 101 is not sheet 11, wire 01.
        for (var i = 2; i <= 11; i++) project.AddSheet("");
        Assert.Equal(["11001", "2001", "1103"], new[] { 10, 1, 0 }.Select(i => Wire(project.Sheets[i], 500).Number));
    }

    [Fact]
    public void Rows_after_Z_have_two_letters()
    {
        var zones = new SheetZones(0, 60);
        Assert.Equal(["A", "Z", "AA", "AZ", "BA"], new[] { 0, 25, 26, 51, 52 }.Select(zones.RowLabel));
        Assert.Equal("226", new SheetZones(0, 60, 200).RowLabel(26));
    }
}
