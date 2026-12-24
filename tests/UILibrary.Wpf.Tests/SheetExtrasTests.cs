using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using UILibrary.Wpf.Diagrams;

namespace UILibrary.Wpf.Tests;

/// <summary>The watermark, the project legend and the inspector that edits them and the sheet.</summary>
public class SheetExtrasTests
{
    private static readonly DeviceLibrary Library = Gallery.DemoDevices.CreateLibrary();
    private static readonly DiagramSheet A3 = new(PaperSizes.Find("A3")!);

    private static DeviceDefinition Def(string id) => Library.Find(id) ?? throw new ArgumentException(id);

    private static WiringDocument Sample()
    {
        var document = new WiringDocument { Sheet = A3 };
        document.AddDevice(Def("contact-no"), new Point(100, 100));
        document.AddDevice(Def("contact-no"), new Point(200, 100));
        document.AddDevice(Def("lamp"), new Point(200, 300));
        document.Connect(new("d1", "14"), new("d3", "X1"));
        document.Connect(new("d2", "14"), new("d3", "X2"));
        document.UpdateWire("w1", w => w with { Circuit = CircuitType.Power });
        document.UpdateWire("w2", w => w with { Circuit = CircuitType.Neutral, ColorOverride = "BU" });
        document.ClearHistory();
        return document;
    }

    private static byte[] Image(int width, int height, bool png = true)
    {
        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, new byte[width * height * 4], width * 4);
        BitmapEncoder encoder = png ? new PngBitmapEncoder() : new JpegBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    // ---- Watermark ----

    [Fact]
    public void Ready_made_texts_are_listed_and_an_app_can_add_its_own() => Wpf.Run(window =>
    {
        Assert.Equal(["BUSINESS PURPOSE", "CONFIDENTIAL", "PROPRIETARY", "INTERNAL USE ONLY", "DRAFT", "PRELIMINARY", "FOR REVIEW",
            "FOR APPROVAL", "NOT FOR CONSTRUCTION", "AS BUILT", "VOID", "COPY"], WatermarkTexts.All);
        var diagram = new UiWiringDiagram { Document = Sample() };
        diagram.WatermarkTexts.Add("ACME ONLY");
        diagram.Document.Watermark = new DiagramWatermark { Text = new("free text") };
        Assert.Null(diagram.SheetEditor.Preset);
        diagram.SheetEditor.Preset = "ACME ONLY";
        Assert.Equal(("ACME ONLY", "ACME ONLY"), (diagram.Document.Watermark!.Text!.Text, diagram.SheetEditor.Preset));
        Assert.DoesNotContain("ACME ONLY", WatermarkTexts.All);
    });

    public static TheoryData<bool, bool, WatermarkLayout, double?, double?, int, int> Marks()
    {
        var data = new TheoryData<bool, bool, WatermarkLayout, double?, double?, int, int>();
        foreach (var layout in Enum.GetValues<WatermarkLayout>())
            foreach (var (text, logo) in new[] { (true, false), (false, true), (true, true) })
                foreach (var (angle, size) in new (double?, double?)[] { (null, null), (null, 1), (-30, 1), (90, 1) })
                    foreach (var (width, height) in new[] { (640, 240), (60, 900), (1000, 20) }) data.Add(text, logo, layout, angle, size, width, height);
        return data;
    }

    private static Rect Bounds(DiagramWatermark.Placement place)
    {
        var turned = DiagramWatermark.Turned(place.Size, place.Angle);
        return new Rect(place.Center - (Vector)turned / 2, turned);
    }

    [Theory]
    [MemberData(nameof(Marks))]
    public void The_parts_stay_inside_the_margins_on_every_sheet(bool text, bool logo, WatermarkLayout layout, double? angle, double? size, int width, int height)
    {
        var image = WatermarkImage.FromBytes(Image(width, height));
        foreach (var words in new[] { "X", "INTERNAL USE ONLY" })
            foreach (var paper in PaperSizes.All)
                foreach (var orientation in Enum.GetValues<SheetOrientation>())
                {
                    var sheet = new DiagramSheet(paper, orientation);
                    var (t, l) = new DiagramWatermark
                    {
                        Text = new(words) { IsOn = text, Angle = angle, Size = size }, Logo = new(image) { IsOn = logo, Angle = angle, Size = size }, Layout = layout,
                    }.PlaceOn(sheet);
                    Assert.Equal((text, logo), (t is not null, l is not null));
                    var frame = Rect.Inflate(sheet.Frame, 0.01, 0.01);
                    if (t is { } a) Assert.True(frame.Contains(Bounds(a)));
                    if (l is { } b)
                    {
                        Assert.True(frame.Contains(Bounds(b)));
                        Assert.Equal((double)width / height, b.Size.Width / b.Size.Height, 6);
                    }
                    if (layout == WatermarkLayout.Stacked && t is { } lower && l is { } upper)
                        Assert.True(Bounds(upper).Bottom < Bounds(lower).Top);
                }
    }

    [Fact]
    public void Text_crosses_an_upright_logo_or_stands_upright_below_it()
    {
        var middle = new Point(840, 594);
        var diagonal = Math.Atan2(277, 400) * 180 / Math.PI;
        var both = new DiagramWatermark { Text = new("DRAFT"), Logo = new(WatermarkImage.FromBytes(Image(30, 20))) };
        var (text, logo) = both.PlaceOn(A3);
        Assert.Equal((middle, middle, 0.0), (text!.Value.Center, logo!.Value.Center, logo.Value.Angle));
        Assert.Equal(diagonal, text.Value.Angle, 6);

        var stacked = both with { Layout = WatermarkLayout.Stacked };
        (text, logo) = stacked.PlaceOn(A3);
        Assert.Equal((0.0, 0.0, middle.X, middle.X), (text!.Value.Angle, logo!.Value.Angle, text.Value.Center.X, logo.Value.Center.X));
        // Alone, a part takes the middle again.
        Assert.Equal(diagonal, (stacked with { Logo = null }).PlaceOn(A3).Text!.Value.Angle, 6);
        Assert.Equal(middle, (stacked with { Text = both.Text! with { IsOn = false } }).PlaceOn(A3).Logo!.Value.Center);
        Assert.Null((both with { Text = new("  ") }).PlaceOn(A3).Text);

        // Each has its own angle.
        (text, logo) = (both with { Text = new("X") { Angle = 5 }, Logo = both.Logo! with { Angle = 12 } }).PlaceOn(A3);
        Assert.Equal((5.0, 12.0), (text!.Value.Angle, logo!.Value.Angle));
    }

    private static Color[] Render(WiringDocument document, params Point[] points)
    {
        Color[] colors = [];
        Wpf.Run(window =>
        {
            var diagram = new UiWiringDiagram { Document = document, ShowDevices = false };
            window.Content = diagram;
            Wpf.Settle();
            diagram.ZoomToFit();
            Wpf.Settle();
            var surface = Wpf.Descendants(diagram).OfType<WiringDiagramSurface>().Single();
            var bitmap = new RenderTargetBitmap((int)diagram.ActualWidth, (int)diagram.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(diagram);
            var place = surface.TransformToAncestor(diagram);
            colors = [.. points.Select(p =>
            {
                var at = place.Transform(surface.ToView(p));
                var pixel = new byte[4];
                bitmap.CopyPixels(new Int32Rect((int)at.X, (int)at.Y, 1, 1), pixel, 4, 0);
                return Color.FromRgb(pixel[2], pixel[1], pixel[0]);
            })];
        });
        return colors;
    }

    [Fact]
    public void Text_is_drawn_over_the_logo_and_both_over_devices()
    {
        // A solid green logo under a wide red text; a device body hides neither.
        var pixels = Enumerable.Range(0, 100).SelectMany(_ => new byte[] { 0, 255, 0, 255 }).ToArray();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(10, 10, 96, 96, PixelFormats.Bgra32, null, pixels, 40)));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        var document = new WiringDocument { Sheet = A3 };
        var mark = new DiagramWatermark
        {
            Text = new("—") { Opacity = 1, Angle = 0, Size = 1, Color = "#FF0000" }, Logo = new(WatermarkImage.FromBytes(stream.ToArray())) { Opacity = 1, Size = 1 },
        };
        document.Watermark = mark with { Text = null };
        var logoSpot = new Point(840, 200);
        Point[] column = [logoSpot, .. Enumerable.Range(0, 60).Select(i => new Point(840, 400 + i * 8))];
        Assert.All(Render(document, column), c => Assert.Equal(Color.FromRgb(0, 255, 0), c));
        document.Watermark = mark;
        var colors = Render(document, column);
        Assert.Equal(Color.FromRgb(0, 255, 0), colors[0]);
        Assert.Contains(Color.FromRgb(255, 0, 0), colors);

        // One spot on the text and one on the logo, then a device under both.
        Point onText = new(520, column[Array.IndexOf(colors, Color.FromRgb(255, 0, 0)) + 2].Y), onLogo = new(520, onText.Y - 70);
        Assert.Equal([Color.FromRgb(255, 0, 0), Color.FromRgb(0, 255, 0)], Render(document, onText, onLogo));
        document.AddDevice(Def("demo-controller"), new Point(500, onText.Y - 110));
        Assert.Equal([Color.FromRgb(255, 0, 0), Color.FromRgb(0, 255, 0)], Render(document, onText, onLogo));

        // Faint marks tint the device and let it show through.
        document.Watermark = null;
        var body = Render(document, onText, onLogo);
        document.Watermark = new DiagramWatermark { Text = mark.Text! with { Opacity = 0.2 }, Logo = mark.Logo! with { Opacity = 0.2 } };
        var tinted = Render(document, onText, onLogo);
        Assert.InRange(tinted[0].R, body[0].R + 20, 150);
        Assert.InRange(tinted[1].G, body[1].G + 20, 150);
    }

    [Fact]
    public void Impossible_watermarks_are_refused()
    {
        var document = Sample();
        var text = new WatermarkText("X");
        var logo = new WatermarkLogo(WatermarkImage.FromBytes(Image(4, 4)));
        foreach (var bad in new[] { text with { Opacity = 1.5 }, text with { Opacity = double.NaN }, text with { Angle = double.NaN }, text with { Size = 0 }, text with { Color = "red" } })
            Assert.Throws<ArgumentException>(() => document.Watermark = new DiagramWatermark { Text = bad });
        foreach (var bad in new[] { logo with { Opacity = -1 }, logo with { Angle = 400 }, logo with { Size = 1.1 } })
            Assert.Throws<ArgumentException>(() => document.Watermark = new DiagramWatermark { Logo = bad });
        Assert.False(document.CanUndo);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Png_and_jpeg_logos_are_read(bool png)
    {
        var logo = WatermarkImage.FromBytes(Image(30, 20, png));
        Assert.Equal((30, 20), (logo.PixelWidth, logo.PixelHeight));
    }

    [Fact]
    public void Bad_and_oversized_logos_are_refused_with_the_reason()
    {
        void Refuses(byte[] data, string reason) =>
            Assert.Contains(reason, Assert.Throws<InvalidDataException>(() => WatermarkImage.FromBytes(data)).Message);
        Refuses([], "not a PNG or JPEG");
        Refuses("<svg xmlns='http://www.w3.org/2000/svg'/>"u8.ToArray(), "not a PNG or JPEG");
        Refuses([0xFF, 0xD8, 0xFF, 0xE0, 0x00], "not a PNG or JPEG");
        Refuses(new byte[WatermarkImage.MaxBytes + 1], "larger than 2 MB");
        Refuses(Image(WatermarkImage.MaxSide + 1, 1), "4097 × 1 pixels");
        Refuses(Image(1, WatermarkImage.MaxSide + 1, png: false), "1 × 4097 pixels");
        var png = Image(30, 20);
        Refuses(png[..40], "damaged");
        // Claims 100000 x 100000 pixels; must be refused from the header alone.
        new byte[] { 0, 1, 0x86, 0xA0, 0, 1, 0x86, 0xA0 }.CopyTo(png, 16);
        Refuses(png, "100000 × 100000 pixels");
    }

    [Fact]
    public void A_logo_file_is_embedded_without_its_path_and_a_bad_one_changes_nothing() => Wpf.Run(window =>
    {
        var diagram = new UiWiringDiagram { Document = Sample() };
        var folder = Directory.CreateTempSubdirectory("uilibrary-logo");
        try
        {
            string good = Path.Combine(folder.FullName, "acme-secret.png"), bad = Path.Combine(folder.FullName, "bad.png");
            File.WriteAllBytes(good, Image(30, 20));
            File.WriteAllText(bad, "no image");
            Assert.False(diagram.SheetEditor.LoadLogo(bad));
            Assert.Contains("not a PNG or JPEG", diagram.SheetEditor.LogoError);
            Assert.False(diagram.SheetEditor.LoadLogo(Path.Combine(folder.FullName, "none.png")));
            Assert.False(diagram.Document.CanUndo);
            Assert.True(diagram.SheetEditor.LoadLogo(good));
            Assert.Null(diagram.SheetEditor.LogoError);
        }
        finally { folder.Delete(recursive: true); }
        var json = DiagramJson.Save(diagram.Document);
        Assert.DoesNotContain("acme-secret", json);
        Assert.Equal(Image(30, 20), DiagramJson.Load(json, Library).Watermark!.Logo!.Image.Data.ToArray());
    });

    [Fact]
    public void Text_and_logo_are_switched_apart_and_keep_their_settings() => Wpf.Run(window =>
    {
        var diagram = new UiWiringDiagram { Document = Sample() };
        window.Content = diagram;
        Wpf.Settle();
        var (document, editor) = (diagram.Document, diagram.SheetEditor);
        editor.HasLogo = true; // no file yet
        Assert.Equal((true, false, false), (editor.HasLogo, editor.HasLogoImage, document.CanUndo));
        editor.HasText = true;
        Assert.Equal(("DRAFT", true), (editor.Text, editor.HasLogo));
        (editor.Text, editor.TextOpacity, editor.TextAngle, editor.TextSize) = ("COPY", 35, 10, 50);
        Assert.Equal(new WatermarkText("COPY") { Opacity = 0.35, Angle = 10, Size = 0.5 }, document.Watermark!.Text);

        var folder = Directory.CreateTempSubdirectory("uilibrary-logo");
        try
        {
            var file = Path.Combine(folder.FullName, "logo.png");
            File.WriteAllBytes(file, Image(30, 20));
            Assert.True(editor.LoadLogo(file));
        }
        finally { folder.Delete(recursive: true); }
        Assert.True(editor.HasBoth);
        editor.LogoOpacity = 60;
        editor.Layout = WatermarkLayout.Stacked;
        var both = document.Watermark;
        Assert.Equal((0.35, 0.6), (both.Text!.Opacity, both.Logo!.Opacity));

        editor.HasText = false;
        Assert.Equal((false, true, false), (editor.HasText, editor.HasLogo, editor.HasBoth));
        editor.HasLogo = false;
        Assert.Equal((null, null), document.Watermark.PlaceOn(A3));
        editor.HasLogo = true;
        editor.HasText = true;
        Assert.Equal(both, document.Watermark);
        Assert.Same(both.Logo.Image, document.Watermark.Logo!.Image); // undo steps share the image
        document.Undo();
        Assert.Equal((false, true), (editor.HasText, editor.HasLogo));
        while (document.CanUndo) document.Undo();
        Assert.Null(document.Watermark);
        Assert.Equal((false, false), (editor.HasText, editor.HasLogo));
        while (document.CanRedo) document.Redo();
        Assert.Equal(both, document.Watermark);
    });

    [Theory]
    [InlineData(true, false, WatermarkLayout.Overlaid)]
    [InlineData(false, true, WatermarkLayout.Stacked)]
    [InlineData(true, true, WatermarkLayout.Overlaid)]
    [InlineData(true, true, WatermarkLayout.Stacked)]
    public void Each_part_and_layout_survives_json(bool text, bool logo, WatermarkLayout layout)
    {
        var document = Sample();
        document.Watermark = new DiagramWatermark
        {
            Text = text ? new("COPY") { Opacity = 0.3, Angle = 7, Size = 0.4, Color = "#C23B3B" } : null,
            Logo = logo ? new(WatermarkImage.FromBytes(Image(30, 20))) { Opacity = 0.6, Angle = -7, Size = 0.9, IsOn = !text } : null, Layout = layout,
        };
        var json = DiagramJson.Save(document);
        var loaded = DiagramJson.Load(json, Library).Watermark!;
        Assert.Equal((document.Watermark.Text, layout), (loaded.Text, loaded.Layout));
        Assert.Equal(document.Watermark.Logo?.Image.Data.ToArray(), loaded.Logo?.Image.Data.ToArray());
        if (logo) Assert.Equal((0.6, -7.0, 0.9, !text), (loaded.Logo!.Opacity, loaded.Logo.Angle, loaded.Logo.Size, loaded.Logo.IsOn));
        Assert.Equal(json, DiagramJson.Save(DiagramJson.Load(json, Library)));
    }

    // ---- Legend ----

    private static string Describe(DiagramState state) => string.Join(" | ", LegendLayout.Contents(state)
        .Select(i => i.Kind == LegendItemKind.Heading ? "#" + i.Text : i.Value == "" ? i.Text : $"{i.Text}: {i.Value}"));

    [Fact]
    public void The_legend_lists_each_symbol_once_and_the_colors_in_use_and_follows_edits()
    {
        var document = Sample();
        Assert.Equal("", Describe(document.State));
        document.Legend = new ProjectLegend { Details = [new("Project", "Pump"), new("Revision")] };
        Assert.Equal("#Project details | Project: Pump | Revision | #Symbols used | Contact, NO | Pilot lamp | "
            + "#Wire colors used | Power: BK | Neutral: BU", Describe(document.State));

        document.ColorProfile = new WireColorProfile("Test", new Dictionary<CircuitType, string> { [CircuitType.Power] = "OG" }, isExample: true);
        document.AddDevice(Def("demo-drive"), new Point(400, 300));
        document.Delete(["d3"]); // the lamp and its wires
        document.Connect(new("d1", "13"), new("d2", "13"));
        document.UpdateWire(document.Wires[0].Id, w => w with { Circuit = CircuitType.Power });
        document.Connect(new("d1", "14"), new("d2", "14"));
        document.UpdateWire(document.Wires[1].Id, w => w with { ColorOverride = "OG" });
        document.Legend = document.Legend with { ShowDetails = false };
        Assert.Equal("#Symbols used | Contact, NO | SD-7 compressor drive | #Wire colors used | Example colors, not from a standard. | Not specified, Power: OG",
            Describe(document.State));
        document.Legend = document.Legend with { ShowSymbols = false, ShowWireColors = false };
        Assert.Equal("", Describe(document.State));
        Assert.True(LegendLayout.Of(document.State).Box.IsEmpty);
    }

    [Fact]
    public void Expansion_cables_have_no_wire_color()
    {
        var document = new WiringDocument { Sheet = A3, Legend = new ProjectLegend { ShowDetails = false } };
        document.AddDevice(Def("demo-controller"), new Point(0, 0));
        document.AddDevice(Def("demo-io-8"), new Point(0, 300));
        document.Connect(new("d1", "BUS-R"), new("d2", "BUS-L"));
        Assert.Equal("#Symbols used | SC-10 controller | SE-8 I/O module", Describe(document.State));
    }

    [Theory]
    [InlineData(SheetCorner.BottomRight)]
    [InlineData(SheetCorner.BottomLeft)]
    [InlineData(SheetCorner.TopRight)]
    [InlineData(SheetCorner.TopLeft)]
    public void The_legend_sits_in_its_corner_inside_the_margins(SheetCorner corner)
    {
        var document = Sample();
        document.Legend = new ProjectLegend { Corner = corner };
        var (box, frame) = (LegendLayout.Of(document.State).Box, A3.Frame);
        var right = corner is SheetCorner.BottomRight or SheetCorner.TopRight;
        var bottom = corner is SheetCorner.BottomRight or SheetCorner.BottomLeft;
        Assert.Equal(right ? frame.Right : frame.Left, right ? box.Right : box.Left, 6);
        Assert.Equal(bottom ? frame.Bottom : frame.Top, bottom ? box.Bottom : box.Top, 6);
        document.Sheet = null;
        Assert.True(LegendLayout.Of(document.State).Box.IsEmpty);
    }

    private static WiringDocument LongLegend(string size, int details) => new()
    {
        Sheet = new DiagramSheet(PaperSizes.Find(size)!),
        Legend = new ProjectLegend { Details = [.. Enumerable.Range(1, details).Select(n => new LegendDetail($"Line {n}", n % 7 == 0 ? new string('x', 120) : "Value"))] },
    };

    private static void AssertTidy(LegendLayout layout, Rect frame)
    {
        Assert.True(Rect.Inflate(frame, 0.01, 0.01).Contains(layout.Box));
        for (var i = 0; i < layout.Items.Count; i++)
        {
            Assert.True(Rect.Inflate(layout.Box, 0.01, 0.01).Contains(layout.Items[i].Area));
            for (var j = 0; j < i; j++)
                Assert.False(Rect.Inflate(layout.Items[i].Area, -0.1, -0.1).IntersectsWith(layout.Items[j].Area));
        }
    }

    [Theory]
    [InlineData("A3", 20, 1)]
    [InlineData("A3", 100, 2)]
    [InlineData("A3", 150, 3)]
    public void A_tall_legend_uses_columns_and_keeps_every_line(string size, int details, int columns)
    {
        var document = LongLegend(size, details);
        var layout = LegendLayout.Of(document.State);
        Assert.Equal(columns, layout.Columns);
        Assert.Equal(details + 1, layout.Items.Count);
        AssertTidy(layout, document.Sheet!.Frame);
        Assert.Empty(new SheetRule().Check(document.State));
    }

    [Fact]
    public void A_legend_that_cannot_fit_says_so_on_the_sheet_and_in_a_warning()
    {
        var document = LongLegend("A4", 400);
        var layout = LegendLayout.Of(document.State);
        AssertTidy(layout, document.Sheet!.Frame);
        var shown = layout.Items.Count(i => i.Kind == LegendItemKind.Detail);
        Assert.InRange(shown, 50, 399);
        Assert.Equal(400, shown + layout.Omitted.Count);
        Assert.Equal($"+ {layout.Omitted.Count} more that do not fit", layout.Items[^1].Text);
        var issue = Assert.Single(new SheetRule().Check(document.State));
        Assert.Equal(IssueSeverity.Warning, issue.Severity);
        Assert.Contains($"does not fit on the sheet. Missing: Line {shown + 1},", issue.Message);

        // No room for even one column.
        document.Sheet = new DiagramSheet(new PaperSize("Label", 50, 50)) { Margins = new(20) };
        Assert.True(LegendLayout.Of(document.State).Box.IsEmpty);
        Assert.Contains("does not fit", Assert.Single(new SheetRule().Check(document.State)).Message);
    }

    [Fact]
    public void Devices_under_the_legend_are_a_warning_and_stay_where_they_are()
    {
        var document = Sample();
        document.Legend = new ProjectLegend { Corner = SheetCorner.TopLeft };
        var issue = Assert.Single(new SheetRule().Check(document.State));
        Assert.Equal((IssueSeverity.Warning, "Under the project legend: -K1, -K2."), (issue.Severity, issue.Message.Replace(", -P1", "")));
        Assert.Equal(new Point(100, 100), document.Devices[0].Position);
        document.Legend = document.Legend with { Corner = SheetCorner.BottomRight };
        Assert.Empty(new SheetRule().Check(document.State));
    }

    // ---- Both ----

    [Fact]
    public void Watermark_and_legend_are_undoable_and_survive_json_and_old_files_have_neither()
    {
        var document = Sample();
        var before = document.State;
        var old = DiagramJson.Save(document);
        Assert.DoesNotContain("watermark", old);
        Assert.DoesNotContain("legend", old);
        Assert.Null(DiagramJson.Load(old, Library).Watermark);
        Assert.Null(DiagramJson.Load(old, Library).Legend);

        var watermark = new DiagramWatermark { Text = new("COPY \"é\"") { Opacity = 0.35, Angle = -12.5, Color = "#C23B3B" } };
        var legend = new ProjectLegend { Details = [new("Project", "Pump"), new("", "")], ShowSymbols = false, Corner = SheetCorner.TopLeft };
        document.Watermark = watermark;
        document.Watermark = watermark with { }; // equal: no step
        document.Legend = legend;
        document.Legend = legend with { Details = [new("Project", "Pump"), new("", "")] };
        var json = DiagramJson.Save(document);
        var loaded = DiagramJson.Load(json, Library);
        Assert.Equal((watermark, legend), (loaded.Watermark, loaded.Legend));
        Assert.Equal(json, DiagramJson.Save(loaded));
        document.Undo();
        Assert.Equal((watermark, null), (document.Watermark, document.Legend));
        document.Undo();
        Assert.Same(before, document.State);
        document.Redo();
        document.Redo();
        Assert.Equal(legend, document.Legend);
    }

    [Theory]
    [InlineData("watermark.text", "opacity", "7")]
    [InlineData("watermark.text", "color", "\"file://x\"")]
    [InlineData("watermark.logo", "size", "2")]
    [InlineData("watermark.logo", "image", "null")]
    [InlineData("watermark.logo", "image", "\"AAAA\"")]
    [InlineData("watermark.logo", "image", "\"C:/logo.png\"")]
    [InlineData("watermark", "layout", "\"beside\"")]
    [InlineData("legend", "details", "[null]")]
    [InlineData("legend", "corner", "\"middle\"")]
    public void Bad_watermarks_and_legends_in_a_file_are_rejected(string part, string property, string value)
    {
        var document = Sample();
        document.Watermark = new DiagramWatermark { Text = new("X"), Logo = new(WatermarkImage.FromBytes(Image(4, 4))) };
        document.Legend = new ProjectLegend();
        var file = JsonNode.Parse(DiagramJson.Save(document))!;
        part.Split('.').Aggregate(file, (node, name) => node[name]!)[property] = JsonNode.Parse(value);
        Assert.Throws<InvalidDataException>(() => DiagramJson.Load(file.ToJsonString(), Library));
    }

    [Fact]
    public void They_do_not_touch_lists_routes_numbers_or_clicks() => Wpf.Run(window =>
    {
        var document = Sample();
        var diagram = new UiWiringDiagram { Document = document };
        window.Content = diagram;
        Wpf.Settle();
        var surface = Wpf.Descendants(diagram).OfType<WiringDiagramSurface>().Single();
        var routes = surface.Routes;
        document.Watermark = new DiagramWatermark { Text = new("DRAFT") { Opacity = 1 }, Logo = new(WatermarkImage.FromBytes(Image(4, 4))) };
        document.Legend = new ProjectLegend();
        Wpf.Settle();
        Assert.Same(routes, surface.Routes);
        Assert.Equal((3, 2, 6), (document.DeviceList.Count, document.WireList.Count, document.TerminalList.Count));
        var box = LegendLayout.Of(document.State).Box;
        foreach (var point in new[] { box.TopLeft + new Vector(20, 20), new Point(840, 594) })
        {
            Assert.Null(surface.DeviceAt(point));
            Assert.Null(surface.WireAt(point));
            Assert.Null(surface.TerminalAt(point));
        }
        Assert.Equal("3", document.Connect(new("d1", "13"), new("d2", "13")).Number);
        diagram.SelectAll();
        Assert.Equal(6, diagram.Selection.Count);
    });

    // ---- Inspector ----

    [Fact]
    public void The_paper_controls_edit_the_sheet() => Wpf.Run(window =>
    {
        var diagram = new UiWiringDiagram { Document = new WiringDocument() };
        window.Content = diagram;
        Wpf.Settle();
        var (document, editor) = (diagram.Document, diagram.SheetEditor);
        diagram.PaperSizes.Add(new PaperSize("Our roll", 300, 900));
        Wpf.Settle();
        var paper = Wpf.Descendants(diagram).OfType<UILibrary.Wpf.Controls.UiComboField>().Single(c => c.Label == "Paper");
        Assert.Equal("No sheet", ((PaperChoice)paper.SelectedItem).Name);
        Assert.False(document.CanUndo); // showing it edits nothing
        paper.SelectedItem = editor.Papers.Single(p => p.Name.StartsWith("Our roll"));
        Assert.Equal(new Size(3600, 1200), document.Sheet!.Page.Size);
        paper.SelectedItem = editor.Papers.Single(p => p.Name.StartsWith("ANSI A"));
        editor.Orientation = SheetOrientation.Portrait;
        Assert.Equal((8.5m, 11m, false), (editor.PageWidth, editor.PageHeight, editor.IsCustom));

        paper.SelectedItem = editor.Papers.Single(p => p.Name == "Custom");
        Assert.True(editor.IsCustom);
        editor.PageWidth = 20;
        Assert.Equal((20m, 11m, SheetOrientation.Landscape), (editor.PageWidth, editor.PageHeight, (SheetOrientation)editor.Orientation!));
        editor.Unit = PaperUnit.Millimeter;
        Assert.Equal((508m, 279.4m), (editor.PageWidth, editor.PageHeight));
        editor.PageHeight = 1;
        Assert.Equal(50m, editor.PageHeight);
        editor.PageHeight = null;
        Assert.Equal(50m, editor.PageHeight);
        while (document.CanUndo) document.Undo();
        Wpf.Settle();
        Assert.Equal("No sheet", ((PaperChoice)paper.SelectedItem).Name);
    });

    [Fact]
    public void Legend_details_are_edited_in_place() => Wpf.Run(window =>
    {
        var diagram = new UiWiringDiagram { Document = Sample() };
        window.Content = diagram;
        diagram.SheetEditor.HasLegend = true;
        Wpf.Settle();
        var row = diagram.SheetEditor.Details[0];
        row.Value = "Pump";
        Assert.Same(row, diagram.SheetEditor.Details[0]); // or tabbing to the next field would lose the focus
        UiWiringDiagram.MoveLegendDetailUpCommand.Execute(diagram.SheetEditor.Details[1], diagram);
        UiWiringDiagram.RemoveLegendDetailCommand.Execute(diagram.SheetEditor.Details[4], diagram);
        UiWiringDiagram.AddLegendDetailCommand.Execute(null, diagram);
        Wpf.Settle();
        Assert.Equal("Drawing no.=, Project=Pump, Revision=, Date=, =", string.Join(", ", diagram.Document.Legend!.Details.Select(d => $"{d.Name}={d.Value}")));
        Assert.False(UiWiringDiagram.MoveLegendDetailUpCommand.CanExecute(row, diagram));

        // Off and on again keeps what was typed; each of these is an undo step.
        diagram.SheetEditor.HasLegend = false;
        diagram.SheetEditor.HasLegend = true;
        Assert.Equal("Pump", diagram.Document.Legend!.Details[1].Value);
        while (diagram.Document.CanUndo) diagram.Document.Undo();
        Assert.Null(diagram.Document.Legend);
        Assert.Empty(diagram.SheetEditor.Details);
    });
}
