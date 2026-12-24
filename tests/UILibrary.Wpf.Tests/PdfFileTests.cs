using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media.Imaging;
using UILibrary.Pdf;

namespace UILibrary.Wpf.Tests;

public class PdfFileTests
{
    private static (byte R, byte G, byte B) Pixel(BitmapSource picture, int x, int y)
    {
        var bytes = new byte[4];
        picture.CopyPixels(new Int32Rect(x, y, 1, 1), bytes, 4, 0);
        return (bytes[2], bytes[1], bytes[0]);
    }

    [Fact]
    public void Reads_pages_text_title_and_bookmarks()
    {
        var sample = new SamplePdf { Title = "Drive manual" };
        sample.Pages.Add(new(612, 792, ["Terminal 12 is 24 V"]));
        sample.Pages.Add(new(842, 595, ["Wide page"]));
        sample.Bookmarks.AddRange([("Wiring", 1), (" Terminals", 2), (" Relays", 2), ("Service", 2)]);
        using var file = PdfFile.Open(sample.Stream());
        Assert.Equal((2, "Drive manual", true, true), (file.PageCount, file.Title, file.CanPrint, file.CanCopy));
        Assert.Equal(new Size(816, 1056), file.GetPageSize(1));
        Assert.Equal("Terminal 12 is 24 V", file.GetText(1).Trim());
        Assert.Equal(["Wiring", "Service"], file.Bookmarks.Select(b => b.Title));
        Assert.Equal(["Terminals", "Relays"], file.Bookmarks[0].Children.Select(b => b.Title));
        Assert.Equal(2, file.Bookmarks[0].Children[1].Target!.Page);
        Assert.Equal((792 - 700) * 96 / 72d, file.Bookmarks[0].Target!.Top, 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => file.GetPageSize(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => file.GetText(3));
    }

    [Fact]
    public void Draws_the_whole_page_or_a_part_of_it_the_same()
    {
        using var file = PdfFile.Open(SamplePdf.Of(["Hello"]).Stream());
        var whole = file.Render(1, 2);
        Assert.Equal((1632, 2112), (whole.PixelWidth, whole.PixelHeight));
        Assert.True(whole.IsFrozen);
        Assert.Equal((204, 0, 0), Pixel(whole, 20, 2090));
        Assert.Equal((255, 255, 255), Pixel(whole, 200, 2090));
        var part = file.Render(1, 2, new Int32Rect(150, 150, 300, 100));
        byte[] Bytes(BitmapSource picture, Int32Rect area) { var bytes = new byte[area.Width * area.Height * 4]; picture.CopyPixels(area, bytes, area.Width * 4, 0); return bytes; }
        var expected = Bytes(whole, new(150, 150, 300, 100));
        Assert.Contains(expected, b => b < 100); // there are letters in it
        Assert.Equal(expected, Bytes(part, new(0, 0, 300, 100)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(180)]
    [InlineData(270)]
    public void Letters_are_where_they_are_drawn_also_on_a_turned_page(int turn)
    {
        var sample = new SamplePdf();
        sample.Pages.Add(new(612, 792, ["MMMM"], turn));
        using var file = PdfFile.Open(sample.Stream());
        var picture = file.Render(1);
        var box = file.Read(1).Boxes(0, 4).Aggregate(Rect.Empty, (all, b) => Rect.Union(all, b));
        var dark = new List<Point>();
        for (var y = 0; y < picture.PixelHeight; y += 1)
            for (var x = 0; x < picture.PixelWidth; x += 1)
                if (Pixel(picture, x, y) is { R: < 100, G: < 100, B: < 100 }) dark.Add(new(x, y));
        Assert.NotEmpty(dark);
        box.Inflate(2, 2);
        Assert.All(dark, p => Assert.True(box.Contains(p), $"{p} is not in {box}"));
        Assert.True(box.Width * box.Height < 2500, $"{box}");
    }

    [Fact]
    public void Finds_text_over_line_ends_and_gives_its_place()
    {
        using var file = PdfFile.Open(SamplePdf.Of(["Relay output,", "terminal 01 and Terminal 02"]).Stream());
        var page = file.Read(1);
        Assert.Equal(2, page.Find("TERMINAL").Count());
        var (start, end) = page.Find("output, terminal  01").Single();
        var boxes = page.Boxes(start, end);
        Assert.Equal(2, boxes.Count); // one for each line
        Assert.True(boxes[1].Top > boxes[0].Top);
        Assert.Empty(page.Find("nothing"));
        Assert.Empty(page.Find("  "));
        var place = page.PlaceAt(new(boxes[1].Left + 1, boxes[1].Top + 5));
        var word = page.WordAt(place);
        Assert.Equal("terminal", page.Text[word.Start..word.End]);
        Assert.Equal(0, PageText.Empty.PlaceAt(new(5, 5)));
    }

    [Fact]
    public void Links_lead_to_pages_and_web_addresses_only()
    {
        var sample = SamplePdf.Of(["x"], ["y"]);
        string Link(string rest) => $"<< /Type /Annot /Subtype /Link /Rect [72 700 200 720] {rest} >>";
        sample.Pages[0] = sample.Pages[0] with
        {
            Links = Link($"/Dest [{SamplePdf.PageObject(2)} 0 R /Fit]") + Link("/A << /S /URI /URI (https://example.com/a) >>")
                + Link("/A << /S /URI /URI (file:///c:/windows/notepad.exe) >>") + Link("/A << /S /Launch /F (calc.exe) >>") + Link("/A << /S /JavaScript /JS (app.alert\\(1\\)) >>"),
        };
        using var file = PdfFile.Open(sample.Stream());
        var links = file.Read(1).Links;
        Assert.Equal([2, null], links.Select(l => l.Target?.Page));
        Assert.Equal([null, "https://example.com/a"], links.Select(l => l.Address?.ToString()));
        Assert.Equal((792 - 720) * 96 / 72d, links[0].Box.Top, 1);
    }

    [Fact]
    public void Says_why_a_file_does_not_open()
    {
        Assert.Equal(PdfProblem.Damaged, Assert.Throws<PdfException>(() => PdfFile.Open(new MemoryStream(Encoding.ASCII.GetBytes("no pdf")))).Problem);
        Assert.Equal(PdfProblem.Damaged, Assert.Throws<PdfException>(() => PdfFile.Open(new MemoryStream())).Problem);
        var locked = new SamplePdf { Password = "panel" };
        locked.Pages.Add(new(612, 792, ["Secret"]));
        Assert.Equal(PdfProblem.Password, Assert.Throws<PdfException>(() => PdfFile.Open(locked.Stream())).Problem);
        Assert.Equal(PdfProblem.Password, Assert.Throws<PdfException>(() => PdfFile.Open(locked.Stream(), "wrong")).Problem);
        using (var file = PdfFile.Open(locked.Stream(), "panel")) Assert.Equal("Secret", file.GetText(1).Trim());
        Assert.Throws<FileNotFoundException>(() => PdfFile.Open(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".pdf")));
    }

    [Fact]
    public void Can_be_used_from_many_threads_and_closed_twice()
    {
        var file = PdfFile.Open(SamplePdf.Of([.. Enumerable.Range(1, 12).Select(i => new[] { $"Page {i}" })]).Stream());
        Parallel.For(0, 60, i =>
        {
            var page = i % 12 + 1;
            Assert.Equal($"Page {page}", file.GetText(page).Trim());
            file.Render(page, 0.3);
        });
        file.Dispose();
        file.Dispose();
        Assert.Throws<ObjectDisposedException>(() => file.Render(1));
    }
}
