using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using UILibrary.Wpf.Diagrams;

namespace UILibrary.Wpf.Tests;

public class SheetTests
{
    private static readonly DeviceLibrary Library = DeviceLibrary.CreateDefault();
    private static readonly PaperSize A3 = PaperSizes.Find("A3")!;

    private static DeviceDefinition Def(string id) => Library.Find(id) ?? throw new ArgumentException(id);

    private static WiringDocument TwoLamps(double x = 200)
    {
        var document = new WiringDocument();
        document.AddDevice(Def("lamp"), new Point(100, 100));
        document.AddDevice(Def("lamp"), new Point(x, 200));
        document.Connect(new("d1", "X2"), new("d2", "X1"));
        return document;
    }

    // ---- Paper sizes ----

    [Fact]
    public void Standard_sizes_are_complete_and_portrait()
    {
        Assert.Equal("A4 210x297, A3 297x420, A2 420x594, A1 594x841, A0 841x1189, "
            + "ANSI A 8.5x11in, ANSI B 11x17in, ANSI C 17x22in, ANSI D 22x34in, ANSI E 34x44in, "
            + "ARCH A 9x12in, ARCH B 12x18in, ARCH C 18x24in, ARCH D 24x36in, ARCH E 36x48in",
            string.Join(", ", PaperSizes.All.Select(s => FormattableString.Invariant($"{s.Name} {s.Width}x{s.Height}{(s.Unit == PaperUnit.Inch ? "in" : "")}"))));
        Assert.All(PaperSizes.All, s => Assert.True(s.Width < s.Height));
    }

    [Theory]
    [InlineData("A4", SheetOrientation.Portrait, 210, 297)]
    [InlineData("A4", SheetOrientation.Landscape, 297, 210)]
    [InlineData("ANSI A", SheetOrientation.Portrait, 215.9, 279.4)]
    [InlineData("ARCH E", SheetOrientation.Landscape, 1219.2, 914.4)]
    public void Pages_have_a_fixed_scale_of_four_units_per_millimeter(string name, SheetOrientation orientation, double widthMm, double heightMm)
    {
        var sheet = new DiagramSheet(PaperSizes.Find(name)!, orientation) { Margins = new(20, 10, 5, 15) };
        Assert.Equal(new Point(0, 0), sheet.Page.TopLeft);
        Assert.Equal(widthMm * 4, sheet.Page.Width, 9);
        Assert.Equal(heightMm * 4, sheet.Page.Height, 9);
        Assert.Equal(80, sheet.Frame.X, 9);
        Assert.Equal(40, sheet.Frame.Y, 9);
        Assert.Equal((widthMm - 25) * 4, sheet.Frame.Width, 9);
        Assert.Equal((heightMm - 25) * 4, sheet.Frame.Height, 9);
        Assert.Equal(5, DeviceDefinition.Pitch * DiagramSheet.MillimetersPerUnit); // the scale the sizes are meant for
    }

    [Fact]
    public void New_sheets_are_landscape_and_the_order_of_the_sides_does_not_matter()
    {
        Assert.Equal(SheetOrientation.Landscape, new DiagramSheet(A3).Orientation);
        Assert.Equal(new DiagramSheet(new("X", 300, 100)).Page, new DiagramSheet(new("X", 100, 300)).Page);
    }

    [Fact]
    public void Impossible_sheets_are_refused()
    {
        var document = new WiringDocument();
        foreach (var size in new PaperSize[] { new("X", 0, 100), new("X", double.NaN, 100), new("X", 100, 6000), new("X", 1, 100, PaperUnit.Inch) })
            Assert.Throws<ArgumentException>(() => document.Sheet = new DiagramSheet(size));
        Assert.Throws<ArgumentException>(() => document.Sheet = new DiagramSheet(A3) { Margins = new(-1) });
        Assert.Throws<ArgumentException>(() => document.Sheet = new DiagramSheet(A3) { Margins = new(200) });
        Assert.Null(document.Sheet);
        Assert.False(document.CanUndo);
    }

    // ---- Document ----

    [Fact]
    public void Changing_the_sheet_is_undoable_observable_and_moves_nothing()
    {
        var document = TwoLamps(x: 3000);
        document.ClearHistory();
        var before = document.State;
        var changes = 0;
        document.Changed += (_, _) => changes++;
        document.Sheet = new DiagramSheet(A3);
        document.Sheet = new DiagramSheet(A3); // equal: no step
        document.Sheet = new DiagramSheet(PaperSizes.Find("ANSI A")!, SheetOrientation.Portrait);
        Assert.Equal(2, changes);
        Assert.Same(before.Devices, document.State.Devices);
        Assert.Same(before.Wires, document.State.Wires);
        document.Undo();
        Assert.Equal(new DiagramSheet(A3), document.Sheet);
        document.Undo();
        Assert.Same(before, document.State);
        document.Redo();
        Assert.Equal(new DiagramSheet(A3), document.Sheet);
        document.Sheet = null;
        Assert.Null(document.Sheet);
    }

    [Fact]
    public void Sheets_survive_json_and_old_files_have_none()
    {
        var document = TwoLamps();
        var none = DiagramJson.Save(document);
        Assert.DoesNotContain("sheet", none);
        Assert.Null(DiagramJson.Load(none, Library).Sheet);

        foreach (var sheet in new DiagramSheet[]
        {
            new(PaperSizes.Find("ANSI D")!, SheetOrientation.Portrait) { Margins = new(20, 10, 5.5, 15) },
            new(new PaperSize("Our roll", 330.2, 1000)),
        })
        {
            document.Sheet = sheet;
            var json = DiagramJson.Save(document);
            Assert.Contains("\"version\": 1", json); // older versions of the library can still read it
            Assert.Equal(sheet, DiagramJson.Load(json, Library).Sheet);
            Assert.Equal(json, DiagramJson.Save(DiagramJson.Load(json, Library)));
        }

        var file = JsonNode.Parse(DiagramJson.Save(document))!;
        file["sheet"]!["size"]!["width"] = -5;
        Assert.Contains("Sheet", Assert.Throws<InvalidDataException>(() => DiagramJson.Load(file.ToJsonString(), Library)).Message);
        file["sheet"]!["size"] = null;
        Assert.Throws<InvalidDataException>(() => DiagramJson.Load(file.ToJsonString(), Library));
    }

    // ---- Check ----

    [Fact]
    public void Things_outside_the_page_are_a_warning_and_stay_editable()
    {
        var document = TwoLamps(x: 3000);
        Assert.Empty(new SheetRule().Check(document.State));
        document.Sheet = new DiagramSheet(A3);
        var issue = Assert.Single(new SheetRule().Check(document.State));
        Assert.Equal(IssueSeverity.Warning, issue.Severity);
        Assert.Equal(["d2", "w1"], issue.ItemIds);
        Assert.Equal("Outside the A3 sheet: -P2, wire 1.", issue.Message);

        document.MoveDevices(["d2"], new Vector(100, 0));
        Assert.Equal(3100, document.Devices[1].Position.X);
        document.MoveDevices(["d2"], new Vector(-2800, 0));
        Assert.Empty(new SheetRule().Check(document.State));
    }

    [Fact]
    public void Routes_are_reused_only_while_nothing_moves()
    {
        var document = TwoLamps();
        var routes = WireRouter.RoutesOf(document.State);
        document.Sheet = new DiagramSheet(A3);
        document.SetTag("d1", "-P9");
        Assert.Same(routes, WireRouter.RoutesOf(document.State));
        document.MoveDevices(["d1"], new Vector(50, 0));
        Assert.NotSame(routes, WireRouter.RoutesOf(document.State));
        document.Undo();
        Assert.Same(routes, WireRouter.RoutesOf(document.State));
    }

    // ---- Control ----

    private static (UiWiringDiagram Diagram, WiringDiagramSurface Surface) Show(Window window, WiringDocument document)
    {
        var diagram = new UiWiringDiagram { Document = document };
        window.Content = diagram;
        Wpf.Settle();
        return (diagram, Wpf.Descendants(diagram).OfType<WiringDiagramSurface>().Single());
    }

    [Theory]
    [InlineData("A4", 200)]
    [InlineData("ARCH E", 200)]
    [InlineData("A3", 6000)] // a lamp far outside
    public void Fit_shows_the_whole_sheet_and_everything_outside_it(string size, double x) => Wpf.Run(window =>
    {
        var document = TwoLamps(x);
        document.Sheet = new DiagramSheet(PaperSizes.Find(size)!);
        var (diagram, surface) = Show(window, document);
        diagram.ZoomToFit();
        var view = new Rect(surface.RenderSize);
        foreach (var area in document.Devices.Select(d => d.Bounds).Append(document.Sheet.Page))
        {
            Assert.True(view.Contains(surface.ToView(area.TopLeft)));
            Assert.True(view.Contains(surface.ToView(area.BottomRight)));
        }
    });

    [Fact]
    public void An_empty_sheet_can_be_fitted_too() => Wpf.Run(window =>
    {
        var (_, surface) = Show(window, new WiringDocument { Sheet = new DiagramSheet(A3) });
        Assert.True(UiWiringDiagram.ZoomToFitCommand.CanExecute(null, surface));
        Assert.True(new Rect(surface.RenderSize).Contains(surface.ToView(new Point(1680, 1188))));
    });
}
