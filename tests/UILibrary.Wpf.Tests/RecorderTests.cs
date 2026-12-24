using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Wpf.Tests;

public class RecorderTests
{
    private static readonly DateTime Midnight = new(2026, 1, 7); // a Wednesday

    private static UiChartRecorder Show(Window window, RecorderPaper paper, params TrendSeries[] pens)
    {
        var recorder = new UiChartRecorder { Paper = paper, Minimum = 0, Maximum = 100, Width = 400, Height = 440 };
        foreach (var pen in pens) recorder.Series.Add(pen);
        window.Content = recorder;
        Wpf.Settle();
        return recorder;
    }

    private static TrendSeries Hourly(string name, int hours, Func<int, double> value)
    {
        var series = new TrendSeries(name);
        for (var i = 0; i <= hours; i++) series.Add(Midnight.AddHours(i), value(i));
        return series;
    }

    private static void Press(UIElement target, Key key)
    {
        target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(target)!, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
        Wpf.Settle();
    }

    private static Color PixelAt(UiChartRecorder recorder, Point at)
    {
        var bitmap = new RenderTargetBitmap((int)recorder.ActualWidth, (int)recorder.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen()) context.DrawRectangle(new VisualBrush(recorder) { Stretch = Stretch.None }, null, new Rect(recorder.RenderSize));
        bitmap.Render(visual);
        var bytes = new byte[4];
        bitmap.CopyPixels(new Int32Rect((int)at.X, (int)at.Y, 1, 1), bytes, 4, 0);
        return Color.FromRgb(bytes[2], bytes[1], bytes[0]);
    }

    [Fact]
    public void Round_paper_runs_clockwise_from_the_top_with_low_values_inside() => Wpf.Run(window =>
    {
        var recorder = Show(window, RecorderPaper.Round, Hourly("A", 23, _ => 50));
        Point center = new(recorder.Plot.Left + recorder.Plot.Width / 2, recorder.Plot.Top + recorder.Plot.Height / 2);
        var radius = recorder.Plot.Width / 2;
        void Near(Point expected, Point actual) => Assert.True((expected - actual).Length < 0.01, $"{expected} / {actual}");
        Near(center + new Vector(0, -radius), recorder.Place(Midnight, 100));
        Near(center + new Vector(radius, 0), recorder.Place(Midnight.AddHours(6), 100));
        Near(center + new Vector(0, radius), recorder.Place(Midnight.AddHours(12), 100));
        Assert.True((recorder.Place(Midnight, 0) - center).Length < radius / 2);
        Near(recorder.Place(Midnight, 100), recorder.Place(Midnight, 250)); // stops at the edge
    });

    [Fact]
    public void Strip_paper_has_the_newest_reading_at_the_top() => Wpf.Run(window =>
    {
        var recorder = Show(window, RecorderPaper.Strip, Hourly("A", 48, _ => 50));
        Assert.Equal((Midnight.AddHours(24), Midnight.AddHours(48)), recorder.Shown);
        Assert.Equal(recorder.Plot.Top, recorder.Place(Midnight.AddHours(48), 0).Y, 3);
        Assert.Equal(recorder.Plot.Bottom, recorder.Place(Midnight.AddHours(24), 0).Y, 3);
        Assert.Equal(recorder.Plot.Left + recorder.Plot.Width / 4, recorder.Place(Midnight, 25).X, 3);
    });

    [Theory]
    [InlineData(RecorderPaper.Strip)]
    [InlineData(RecorderPaper.Round)]
    public void A_steady_pen_leaves_its_ink_along_the_whole_line(RecorderPaper paper) => Wpf.Run(window =>
    {
        // Readings hours apart: on a round chart the line has to follow the circle between them.
        var pen = new TrendSeries("A") { { Midnight, 63 }, { Midnight.AddHours(10), 63 }, { Midnight.AddHours(23.9), 63 } };
        var recorder = Show(window, paper, pen);
        var ink = ((SolidColorBrush)recorder.FindResource("Ui.Brush.Pen.1")).Color;
        for (var hour = 1.3; hour < 23; hour += 1.7)
        {
            var at = recorder.Place(Midnight.AddHours(hour), 63);
            var close = from dx in Enumerable.Range(-1, 3) from dy in Enumerable.Range(-1, 3) select PixelAt(recorder, at + new Vector(dx, dy));
            Assert.Contains(close, c => Math.Abs(c.R - ink.R) + Math.Abs(c.G - ink.G) + Math.Abs(c.B - ink.B) < 90);
        }
    });

    [Fact]
    public void Turns_start_at_midnight_and_weeks_on_monday() => Wpf.Run(window =>
    {
        var recorder = Show(window, RecorderPaper.Round, Hourly("A", 30, _ => 50));
        Assert.Equal((Midnight.AddDays(1), Midnight.AddDays(2)), recorder.Shown);
        recorder.Span = TimeSpan.FromDays(7);
        Assert.Equal((DayOfWeek.Monday, Midnight.AddDays(-2)), (recorder.Shown.From.DayOfWeek, recorder.Shown.From));
    });

    [Theory]
    [InlineData(RecorderPaper.Strip)]
    [InlineData(RecorderPaper.Round)]
    public void Paging_goes_back_to_the_oldest_and_forward_to_live(RecorderPaper paper) => Wpf.Run(window =>
    {
        var recorder = Show(window, paper, Hourly("A", 70, i => i));
        var live = recorder.Shown;
        for (var i = 0; i < 10; i++) Press(recorder, Key.PageUp);
        Assert.True(recorder.Shown.From <= Midnight && recorder.Shown.To > Midnight);
        var pages = 0;
        while (recorder.ViewTime is not null && pages++ < 10) Press(recorder, Key.PageDown);
        Assert.Equal(live, recorder.Shown);
        Assert.InRange(pages, 2, 3);
        Press(recorder, Key.PageUp);
        Press(recorder, Key.End);
        Assert.Null(recorder.ViewTime);
        Press(recorder, Key.PageDown);
        Assert.Null(recorder.ViewTime);
    });

    [Fact]
    public void Looking_back_stays_put_while_new_readings_arrive() => Wpf.Run(window =>
    {
        var pen = Hourly("A", 30, i => i);
        var recorder = Show(window, RecorderPaper.Round, pen);
        recorder.ShowPrevious();
        var shown = recorder.Shown;
        pen.Add(Midnight.AddHours(31), 5);
        pen.Add(Midnight.AddHours(50), 5);
        Assert.Equal(shown, recorder.Shown);
        recorder.ShowLive();
        Assert.Equal(Midnight.AddDays(2), recorder.Shown.From);
    });

    [Fact]
    public void Arrow_keys_read_values_within_the_shown_paper() => Wpf.Run(window =>
    {
        var recorder = Show(window, RecorderPaper.Round, Hourly("A", 30, i => i));
        Press(recorder, Key.Left);
        Assert.Equal(Midnight.AddHours(30), recorder.Pointer);
        for (var i = 0; i < 20; i++) Press(recorder, Key.Left);
        Assert.Equal(Midnight.AddHours(24), recorder.Pointer);
        recorder.ShowPrevious();
        Assert.Null(recorder.Pointer);
    });

    [Fact]
    public void It_takes_four_pens_and_each_keeps_its_color() => Wpf.Run(_ =>
    {
        var recorder = new UiChartRecorder();
        for (var i = 0; i < 4; i++) recorder.Series.Add(new TrendSeries("P" + i));
        Assert.Throws<InvalidOperationException>(() => recorder.Series.Add(new TrendSeries("fifth")));
        recorder.Series.RemoveAt(0);
        Assert.Equal([1, 2, 3], recorder.Series.Select(recorder.SlotOf));
    });

    [Fact]
    public void A_line_is_cut_at_the_ends_of_the_paper()
    {
        var pen = new TrendSeries("A") { { Midnight, 0 }, { Midnight.AddHours(10), 100 }, { Midnight.AddHours(20), 0 } };
        double Along(DateTime t) => (t - Midnight).TotalHours * 10;
        var bounds = TrendLines.Build(pen, Midnight.AddHours(5), Midnight.AddHours(15), Along, (t, v) => new Point(Along(t), v)).Bounds;
        Assert.Equal(new Rect(new Point(50, 50), new Point(150, 100)), bounds);
        Assert.True(TrendLines.Build(pen, Midnight.AddDays(3), Midnight.AddDays(4), Along, (t, v) => new Point(Along(t), v)).IsEmpty());
    }
}
