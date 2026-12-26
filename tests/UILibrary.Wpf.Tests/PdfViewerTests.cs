using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using UILibrary.Pdf;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Tests;

public sealed class PdfViewerTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("uilibrary-pdf-").FullName;

    public void Dispose() => Directory.Delete(_folder, true);

    private string Save(SamplePdf pdf, string name = "a.pdf")
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllBytes(path, pdf.Build());
        return path;
    }

    private static SamplePdf Pages(int count) => SamplePdf.Of([.. Enumerable.Range(1, count).Select(i => new[] { $"Page {i}", i % 3 == 0 ? "relay here" : "nothing" })]);

    /// <summary>Files open and pages are drawn on another thread.</summary>
    private static void WaitFor(Func<bool> done, string what = "")
    {
        for (var watch = Stopwatch.StartNew(); !done() && watch.Elapsed < TimeSpan.FromSeconds(15);)
        {
            Thread.Sleep(5);
            Wpf.Settle();
        }
        Assert.True(done(), "waited too long " + what);
    }

    private static T Part<T>(Control control, string name) => (T)control.Template.FindName(name, control);
    private static PdfPages Surface(UiPdfViewer viewer) => Part<PdfPages>(viewer, "PART_Pages");

    private static UiPdfViewer Show(Window window, UiPdfViewer viewer)
    {
        window.Content = viewer;
        Wpf.Settle();
        return viewer;
    }

    private static void WaitForPages(UiPdfViewer viewer) => WaitFor(() => viewer.Status == PdfStatus.Open && !Surface(viewer).IsWorking, "for the pages");

    [Fact]
    public void Opens_a_path_and_does_not_hold_the_file() => Wpf.Run(window =>
    {
        var path = Save(Pages(5));
        var viewer = Show(window, new UiPdfViewer { Source = path, Page = 3 });
        WaitForPages(viewer);
        Assert.Equal((5, 3), (viewer.PageCount, viewer.Page));
        File.Delete(path);
        var first = viewer.Document!;
        viewer.Source = Save(Pages(2), "b.pdf");
        WaitFor(() => viewer.PageCount == 2);
        Assert.Equal(1, viewer.Page);
        WaitFor(() => { try { first.Render(1, 0.1); return false; } catch (ObjectDisposedException) { return true; } }, "for the first file to close");
        viewer.Source = null;
        Assert.Equal((PdfStatus.Empty, 0), (viewer.Status, viewer.PageCount));
    });

    [Fact]
    public void File_of_the_app_stays_open() => Wpf.Run(window =>
    {
        using var file = PdfFile.Open(Pages(2).Stream());
        var viewer = Show(window, new UiPdfViewer { Document = file });
        WaitForPages(viewer);
        viewer.Document = null;
        Wpf.Settle();
        Thread.Sleep(50);
        Assert.Equal(2, file.GetText(2).Split("\r\n").Length);
    });

    [Fact]
    public void Says_what_is_wrong_and_asks_for_the_password() => Wpf.Run(window =>
    {
        var viewer = Show(window, new UiPdfViewer { Source = Path.Combine(_folder, "none.pdf") });
        WaitFor(() => viewer.Status == PdfStatus.Failed);
        Assert.Contains("none.pdf", viewer.Message);
        File.WriteAllText(Path.Combine(_folder, "text.pdf"), "text");
        viewer.Source = Path.Combine(_folder, "text.pdf");
        WaitFor(() => viewer.Status == PdfStatus.Failed && viewer.Message.StartsWith("This is no PDF"));

        var locked = new SamplePdf { Password = "panel" };
        locked.Pages.Add(new(612, 792, ["Secret"]));
        viewer.Source = Save(locked);
        WaitFor(() => viewer.Status == PdfStatus.Password);
        var (password, unlock) = (Part<UiPasswordField>(viewer, "PART_Password"), Part<ButtonBase>(viewer, "PART_Unlock"));
        Assert.True(password.IsVisible);
        password.Password = "wrong";
        unlock.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, unlock));
        WaitFor(() => viewer.Message == "This is not the password.");
        password.Password = "panel";
        unlock.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, unlock));
        WaitForPages(viewer);
        Assert.Equal(("", false), (password.Password, password.IsVisible));
    });

    [Fact]
    public void Goes_to_pages_and_says_which_one_is_read() => Wpf.Run(window =>
    {
        var viewer = Show(window, new UiPdfViewer { Source = Save(Pages(20)) });
        WaitForPages(viewer);
        var pages = Surface(viewer);
        viewer.GoTo(20); // cannot reach the top
        Assert.Equal((20, 19), (viewer.Page, pages.Current));
        Assert.Equal(20m, Part<UiNumericField>(viewer, "PART_Page").Value);
        viewer.GoTo(99);
        Assert.Equal(20, viewer.Page);
        viewer.Page = 4;
        Assert.InRange(pages.PageBox(3).Top, 0, 20);
        pages.SetVerticalOffset(0);
        Assert.Equal(1, viewer.Page);
        NavigationCommands.NextPage.Execute(null, viewer);
        Assert.Equal(2, viewer.Page);
        Part<UiNumericField>(viewer, "PART_Page").Value = 7;
        Assert.Equal(7, viewer.Page);
        WaitForPages(viewer);
        Assert.InRange(pages.Known.Count, 1, 12); // pages far away are forgotten
        Assert.DoesNotContain(0, pages.Known.Keys);
    });

    [Fact]
    public void Fits_the_pages_and_keeps_the_place_when_zooming() => Wpf.Run(window =>
    {
        var viewer = Show(window, new UiPdfViewer { Source = Save(Pages(9)) });
        WaitForPages(viewer);
        var pages = Surface(viewer);
        Assert.Equal(pages.ViewSize.Width - 32, pages.PageBox(0).Width, 0.6);
        viewer.Fit = PdfFit.WholePage;
        Assert.InRange(pages.PageBox(0).Height, pages.ViewSize.Height - 40, pages.ViewSize.Height);
        window.Height = 500;
        Wpf.Settle();
        Assert.InRange(pages.PageBox(0).Height, pages.ViewSize.Height - 40, pages.ViewSize.Height);

        viewer.Zoom = 1;
        Assert.Equal(PdfFit.None, viewer.Fit);
        viewer.GoTo(5);
        var center = new Point(pages.ViewSize.Width / 2, pages.ViewSize.Height / 2);
        double Share() => (center.Y - pages.PageBox(4).Top) / pages.PageBox(4).Height;
        var before = Share();
        viewer.ZoomIn();
        Assert.Equal(1.25, viewer.Zoom);
        Assert.Equal(before, Share(), 2);
        viewer.Zoom = 100;
        Assert.Equal(UiPdfViewer.MaxZoom, viewer.Zoom);
        Assert.False(NavigationCommands.IncreaseZoom.CanExecute(null, viewer));
        Assert.True(NavigationCommands.DecreaseZoom.CanExecute(null, viewer));
    });

    [Fact]
    public void Large_page_is_sharp_where_one_looks() => Wpf.Run(window =>
    {
        var sample = new SamplePdf();
        sample.Pages.Add(new(2384, 1684, ["A1 drawing"])); // at 400 % this has 114 million pixels
        var viewer = Show(window, new UiPdfViewer { Source = Save(sample), Zoom = 4 });
        WaitForPages(viewer);
        var pages = Surface(viewer);
        var drawn = pages.Known[0];
        Assert.InRange(drawn.Whole!.PixelWidth * (double)drawn.Whole.PixelHeight, 5e6, 6.1e6);
        Assert.InRange(drawn.Part!.PixelWidth, pages.ViewSize.Width / 2, pages.ViewSize.Width * 2);
        var area = drawn.PartArea;
        pages.SetVerticalOffset(pages.VerticalOffset + 20);
        WaitForPages(viewer);
        Assert.Equal(area, drawn.PartArea); // still holds what one sees
        pages.SetVerticalOffset(3000);
        WaitForPages(viewer);
        Assert.NotEqual(area, drawn.PartArea);
    });

    [Fact]
    public void Search_starts_at_the_current_page_and_goes_around() => Wpf.Run(window =>
    {
        var viewer = Show(window, new UiPdfViewer { Source = Save(Pages(12)), Page = 5 });
        WaitForPages(viewer);
        viewer.SearchText = "RELAY";
        WaitFor(() => viewer.SearchStatus == "2 of 4", "for the search, not " + viewer.SearchStatus);
        Assert.Equal((6, 4), (viewer.Page, viewer.MatchCount));
        viewer.FindNext();
        viewer.FindNext();
        Assert.Equal(12, viewer.Page);
        viewer.FindNext();
        Assert.Equal(("1 of 4", 3), (viewer.SearchStatus, viewer.Page));
        viewer.FindPrevious();
        Assert.Equal("4 of 4", viewer.SearchStatus);
        var match = Surface(viewer).Match!;
        Assert.True(new Rect(Surface(viewer).ViewSize).Contains(Surface(viewer).Place(match.Index, match.Boxes[0])));
        viewer.SearchText = "zebra";
        WaitFor(() => viewer.SearchStatus == "Not found");
        Assert.False(UiPdfViewer.FindNextCommand.CanExecute(null, viewer));
        viewer.SearchText = "";
        Assert.Equal("", viewer.SearchStatus);
        viewer.Page = 11;
        viewer.SearchText = "Page 2"; // only before the current page
        WaitFor(() => viewer.SearchStatus == "1 of 1");
        Assert.Equal(2, viewer.Page);
    });

    [Fact]
    public void Selected_text_goes_over_pages() => Wpf.Run(window =>
    {
        var viewer = Show(window, new UiPdfViewer { Source = Save(SamplePdf.Of(["one two"], ["three"], ["four five"])) });
        WaitForPages(viewer);
        string Text() { var task = viewer.GetSelectedTextAsync(); WaitFor(() => task.IsCompleted); return task.Result; }
        Assert.Equal("", Text());
        Assert.False(ApplicationCommands.Copy.CanExecute(null, viewer));
        Surface(viewer).Select((new Spot(2, 4), new Spot(0, 4))); // upwards
        Assert.Equal("two\r\n\r\nthree\r\n\r\nfour", Text().Replace("\r\n\r\n\r\n", "\r\n\r\n"));
        Assert.True(ApplicationCommands.Copy.CanExecute(null, viewer));
        ApplicationCommands.SelectAll.Execute(null, viewer);
        Assert.Contains("one two", Text());
        Assert.Contains("four five", Text());
    });

    [Fact]
    public void Bookmarks_lead_to_their_place_and_hide_when_there_are_none() => Wpf.Run(window =>
    {
        var sample = Pages(6);
        sample.Bookmarks.AddRange([("First", 1), ("Wiring", 4), (" Relays", 5)]);
        var viewer = Show(window, new UiPdfViewer { Source = Save(sample), ShowBookmarks = true });
        WaitForPages(viewer);
        var tree = Part<TreeView>(viewer, "PART_Bookmarks");
        Assert.True(tree.IsVisible);
        ((TreeViewItem)tree.ItemContainerGenerator.ContainerFromIndex(1)).IsSelected = true;
        Assert.Equal(4, viewer.Page);
        viewer.Source = Save(Pages(1), "b.pdf");
        WaitForPages(viewer);
        Assert.False(tree.IsVisible);
    });

    [Fact]
    public void App_can_take_a_web_link_itself() => Wpf.Run(window =>
    {
        var viewer = Show(window, new UiPdfViewer { Source = Save(Pages(4)) });
        WaitForPages(viewer);
        Uri? clicked = null;
        viewer.LinkClicked += (_, e) => (clicked, e.Cancel) = (e.Address, true);
        viewer.Follow(new PageLink(default, null, new Uri("https://example.com/")));
        Assert.Equal("example.com", clicked?.Host);
        viewer.Follow(new PageLink(default, new PdfTarget(3, 100), null));
        Assert.Equal(3, viewer.Page);
    });

    [Theory]
    [InlineData(90)]
    [InlineData(180)]
    [InlineData(270)]
    public void Pages_turn_with_their_text_and_links(int turn) => Wpf.Run(window =>
    {
        var sample = SamplePdf.Of(["MMMM", "relay"], ["two"]);
        var viewer = Show(window, new UiPdfViewer { Source = Save(sample), Fit = PdfFit.WholePage });
        WaitForPages(viewer);
        viewer.Rotation = turn - 360;
        Assert.Equal(turn, viewer.Rotation);
        WaitForPages(viewer);
        var pages = Surface(viewer);
        var page = pages.PageBox(0);
        Assert.Equal(turn != 180, page.Width > page.Height);
        // The dark letters in the picture are where the text says.
        var drawn = pages.Known[0];
        var letters = pages.Place(0, drawn.Text!.Boxes(0, 4).Single());
        letters.Inflate(2, 2);
        var picture = drawn.Whole!;
        var pixels = new byte[picture.PixelWidth * picture.PixelHeight * 4];
        picture.CopyPixels(pixels, picture.PixelWidth * 4, 0);
        var scale = page.Width / picture.PixelWidth;
        var inside = 0;
        for (var i = 0; i < pixels.Length; i += 4)
            if (pixels[i] < 80 && pixels[i + 2] < 80 && letters.Contains(new Point(page.X + i / 4 % picture.PixelWidth * scale, page.Y + i / 4 / picture.PixelWidth * scale))) inside++;
        Assert.True(inside > 20, $"{inside} dark points in {letters}");
        viewer.SearchText = "relay";
        WaitFor(() => viewer.SearchStatus == "1 of 1");
        Assert.True(page.Contains(pages.Place(0, pages.Match!.Boxes[0])));
        UiPdfViewer.TurnRightCommand.Execute(null, viewer);
        Assert.Equal((turn + 90) % 360, viewer.Rotation);
        viewer.Source = Save(Pages(1), "b.pdf");
        WaitForPages(viewer);
        Assert.Equal(0, viewer.Rotation);
    });

    [Theory]
    [InlineData(0, 92)]
    [InlineData(90, 0)]
    [InlineData(180, 700)]
    [InlineData(270, 612)]
    public void Bookmarks_find_their_place_on_a_page_that_the_file_turns(int turn, double points) => Wpf.Run(_ =>
    {
        var sample = SamplePdf.Of(["one"], ["two"]);
        sample.Pages[1] = sample.Pages[1] with { Turn = turn };
        sample.Bookmarks.Add(("Two", 2)); // to 0, 700
        using var file = PdfFile.Open(sample.Stream());
        Assert.Equal(points * 96 / 72, file.TopOf(file.Bookmarks[0].Target!), 0);
    });

    [Fact]
    public void Goes_back_after_a_link() => Wpf.Run(window =>
    {
        var viewer = Show(window, new UiPdfViewer { Source = Save(Pages(20)), Page = 3 });
        WaitForPages(viewer);
        Assert.False(UiPdfViewer.GoBackCommand.CanExecute(null, viewer));
        var pages = Surface(viewer);
        pages.SetVerticalOffset(pages.VerticalOffset + 60);
        var before = pages.VerticalOffset;
        viewer.Follow(new PageLink(default, new PdfTarget(12, 0), null));
        viewer.Follow(new PageLink(default, new PdfTarget(18, 0), null));
        viewer.GoBack();
        Assert.Equal(12, viewer.Page);
        viewer.ZoomOut(); // the way back does not depend on the size
        viewer.ZoomIn();
        viewer.GoBack();
        Assert.Equal(3, viewer.Page);
        viewer.GoBack();
        viewer.GoForward();
        Assert.Equal(12, viewer.Page);
        viewer.GoBack();
        viewer.Zoom = pages.Zoom;
        Assert.InRange(pages.VerticalOffset, before - before / 2, before * 2);
        viewer.Document = null;
        Assert.False(UiPdfViewer.GoForwardCommand.CanExecute(null, viewer));
    });

    [Fact]
    public void Whole_words_are_found_alone() => Wpf.Run(window =>
    {
        var viewer = Show(window, new UiPdfViewer { Source = Save(SamplePdf.Of(["arm, alarm", "army K1 K10"])), SearchText = "arm" });
        WaitFor(() => viewer.SearchStatus == "1 of 3");
        viewer.WholeWord = true;
        WaitFor(() => viewer.SearchStatus == "1 of 1");
        viewer.SearchText = "K1";
        WaitFor(() => viewer.SearchStatus == "1 of 1");
        viewer.SearchText = ", al";
        WaitFor(() => viewer.SearchStatus == "Not found");
    });

    [Fact]
    public void Screen_reader_gets_the_text_of_the_page() => Wpf.Run(window =>
    {
        var viewer = Show(window, new UiPdfViewer { Source = Save(Pages(3)) });
        WaitForPages(viewer);
        var peer = UIElementAutomationPeer.CreatePeerForElement(Surface(viewer));
        Assert.Equal(("Page 1 of 3", AutomationControlType.Document), (peer.GetName(), peer.GetAutomationControlType()));
        Assert.StartsWith("Page 1", ((IValueProvider)peer.GetPattern(PatternInterface.Value)).Value);
    });

    [Fact]
    public void Printed_pages_fit_the_paper_and_turn() => Wpf.Run(_ =>
    {
        var sample = Pages(3);
        sample.Pages[1] = new(2384, 1684, ["A1 drawing"]);
        using var file = PdfFile.Open(sample.Stream());
        var paginator = new PdfPaginator(file, 2, 3, new Size(816, 1056));
        Assert.Equal(2, paginator.PageCount);
        foreach (var number in new[] { 0, 1 })
        {
            using var page = paginator.GetPage(number);
            var bounds = ((ContainerVisual)page.Visual).ContentBounds;
            var paper = new Rect(-0.5, -0.5, 817, 1057);
            Assert.True(paper.Contains(bounds), $"{bounds}");
            Assert.True(bounds.Height > 1000, $"{bounds}"); // the wide drawing stands on its side
        }
    });
}
