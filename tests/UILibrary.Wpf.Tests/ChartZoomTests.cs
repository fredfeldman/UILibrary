using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Wpf.Tests;

public class ChartZoomTests
{
    private static readonly DateTime Start = new(2027, 1, 14, 8, 0, 0);
    private static DateTime At(double minutes) => Start.AddMinutes(minutes);

    // A reading a minute for ten hours, up to 18:00.
    private static UiTrendChart Trend(double scale = 1, int minutes = 600)
    {
        var chart = new UiTrendChart { Height = 200, Unit = "°C" };
        var series = new TrendSeries("Room");
        series.AddRange(Enumerable.Range(0, minutes + 1).Select(i => new TrendPoint(At(i), scale * (i < 300 ? i % 10 : 100 + i % 10))));
        chart.Series.Add(series);
        return chart;
    }

    private static void Press(UIElement chart, Key key) =>
        chart.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(chart)!, 0, key) { RoutedEvent = UIElement.KeyDownEvent });

    private static T Show<T>(Window window, T content) where T : FrameworkElement
    {
        window.Content = content;
        (window.Width, window.Height) = (700, 600);
        window.Show();
        Wpf.Settle();
        return content;
    }

    [Fact]
    public void Zooming_follows_the_newest_reading_and_looking_back_does_not() => Wpf.Run(window =>
    {
        var chart = Show(window, Trend());
        Assert.Equal((At(0), At(600)), chart.Time);
        Press(chart, Key.Add);
        Wpf.Settle();
        Assert.Equal((At(300), At(600)), chart.Time);
        Assert.Null(chart.ViewTime);
        Assert.True(chart.LiveButton.IsEmpty);
        chart.Series[0].Add(At(610), 105);
        Wpf.Settle();
        Assert.Equal((At(310), At(610)), chart.Time);

        chart.ShowPrevious();
        Wpf.Settle();
        Assert.Equal((At(40), At(340)), chart.Time);
        Assert.False(chart.LiveButton.IsEmpty);
        Assert.Contains("showing", chart.Description);
        chart.Series[0].Add(At(620), 105);
        Wpf.Settle();
        Assert.Equal((At(40), At(340)), chart.Time);
        // No further back than the oldest reading.
        Press(chart, Key.PageUp);
        Wpf.Settle();
        Assert.Equal((At(0), At(300)), chart.Time);
        // The scale fits what is on show.
        Assert.True(chart.Axis.Max < 110 && chart.Axis.Min == 0);
        Press(chart, Key.Add);
        Wpf.Settle();
        Assert.Equal((At(75), At(225)), chart.Time);
        Assert.Equal(10, chart.Axis.Max);
        Press(chart, Key.End);
        Wpf.Settle();
        Assert.Equal((At(470), At(620)), chart.Time);
        Press(chart, Key.D0);
        Wpf.Settle();
        Assert.Equal((TimeSpan.Zero, (DateTime?)null, (At(0), At(620))), (chart.Span, chart.ViewTime, chart.Time));
    });

    [Fact]
    public void The_wheel_zooms_around_the_mouse_and_dragging_moves_the_paper() => Wpf.Run(window =>
    {
        var chart = Show(window, Trend());
        chart.Span = TimeSpan.FromHours(5);
        Wpf.Settle();
        var middle = new Point(chart.Plot.Left + chart.Plot.Width / 2, chart.Plot.Top + 20);
        chart.ZoomAt(middle, 120);
        Wpf.Settle();
        Assert.Equal(240, (chart.Time.To - chart.Time.From).TotalMinutes, 3);
        Assert.Equal(0, (chart.Time.From + (chart.Time.To - chart.Time.From) / 2 - At(450)).TotalMinutes, 1);
        chart.Drag(middle, middle + new Vector(chart.Plot.Width / 4, 0));
        Wpf.Settle();
        Assert.Equal(0, (chart.Time.To - At(510)).TotalMinutes, 1);
        // To the end of the readings, and it follows them again.
        chart.Drag(middle, middle - new Vector(chart.Plot.Width, 0));
        Wpf.Settle();
        Assert.Null(chart.ViewTime);
        // Out to everything, and back to what the app had set.
        for (var i = 0; i < 10; i++) chart.Zoom(2);
        Assert.Equal(TimeSpan.Zero, chart.Span);
        chart.ResetZoom();
        Assert.Equal(TimeSpan.FromHours(5), chart.Span);
        for (var i = 0; i < 60; i++) chart.Zoom(0.5);
        Wpf.Settle();
        Assert.Equal(TimeSpan.FromSeconds(1), chart.Time.To - chart.Time.From);
        chart.Zoom(double.NaN);

        chart.ResetZoom();
        chart.AllowZoom = false;
        Press(chart, Key.Add);
        Assert.Equal(TimeSpan.FromHours(5), chart.Span);
    });

    [Fact]
    public void A_bound_span_stays_bound_and_an_empty_chart_does_not_mind() => Wpf.Run(window =>
    {
        var box = new Slider { Tag = TimeSpan.FromHours(2) };
        var chart = Trend();
        chart.SetBinding(UiTimeChart.SpanProperty, new Binding("Tag") { Source = box, Mode = BindingMode.TwoWay });
        Show(window, chart);
        chart.Zoom(0.5);
        Assert.Equal(TimeSpan.FromHours(1), box.Tag);
        box.Tag = TimeSpan.FromHours(3);
        Assert.Equal(TimeSpan.FromHours(3), chart.Span);
        chart.ResetZoom(); // the app's new value is the one to go back to
        Assert.Equal(TimeSpan.FromHours(3), chart.Span);

        var empty = Show(window, new UiTrendChart());
        foreach (var key in new[] { Key.Add, Key.Subtract, Key.PageUp, Key.PageDown, Key.Home, Key.End, Key.D0, Key.Left }) Press(empty, key);
        empty.Series.Add(new TrendSeries("One") { });
        empty.Series[0].Add(At(0), 5);
        foreach (var key in new[] { Key.Add, Key.PageUp, Key.Home, Key.Subtract }) Press(empty, key);
        Wpf.Settle();
        empty.ViewTime = DateTime.MinValue;
        Wpf.Settle();
        empty.ViewTime = DateTime.MaxValue;
        Wpf.Settle();
    });

    [Fact]
    public void Between_two_readings_the_line_still_shows() => Wpf.Run(window =>
    {
        var chart = new UiTrendChart { Height = 200, Span = TimeSpan.FromMinutes(1), ViewTime = At(30) };
        var series = new TrendSeries("Slow");
        series.AddRange([new(At(0), 100), new(At(60), 200)]);
        chart.Series.Add(series);
        Show(window, chart);
        Assert.Equal((100, 200), chart.Axis);
        Assert.False(chart.LineOf(series).Bounds.IsEmpty);
    });

    [Fact]
    public void Charts_with_one_view_show_the_same_time_in_one_line() => Wpf.Run(window =>
    {
        var view = new ChartTimeView { Span = TimeSpan.FromHours(4) };
        // One has wide numbers, and one stops an hour earlier.
        var (first, second, states) = (Trend(), Trend(1000, 540), new UiStateTimeline { Height = 90 });
        var track = new StateTrack("M1");
        track.Add(At(100), "Off");
        track.Add(At(500), "On");
        track.Add(At(560), "On");
        states.Tracks.Add(track);
        foreach (UiTimeChart chart in new UiTimeChart[] { first, second, states }) chart.TimeView = view;
        var changes = 0;
        view.Changed += (_, _) => changes++;
        Show(window, new StackPanel { Children = { first, second, states } });
        UiTimeChart[] all = [first, second, states];
        Assert.All(all, c => Assert.Equal((At(360), At(600)), c.Time));
        Assert.All(all, c => Assert.Equal((first.Plot.Left, first.Plot.Right), (c.Plot.Left, c.Plot.Right)));

        Press(second, Key.Add);
        Wpf.Settle();
        Assert.All(all, c => Assert.Equal((At(480), At(600)), c.Time));
        states.ShowPrevious();
        Wpf.Settle();
        Assert.All(all, c => Assert.Equal((At(372), At(492)), c.Time));
        Assert.Equal(2, changes);
        Press(first, Key.Left);
        Assert.Equal(view.Pointer, second.Pointer);
        Assert.NotNull(view.Pointer);
        Press(first, Key.Escape);
        Assert.Null(second.Pointer);
        first.ResetZoom();
        Assert.Equal((TimeSpan.FromHours(4), (DateTime?)null), (view.Span, view.ViewTime));

        // A reading in one moves all, and a chart that is not on show does not count.
        first.Series[0].Add(At(660), 1);
        Wpf.Settle();
        Assert.All(all, c => Assert.Equal(At(660), c.Time.To));
        first.Visibility = Visibility.Collapsed;
        Wpf.Settle();
        Assert.Equal(At(560), second.Time.To);
        second.TimeView = null;
        Wpf.Settle();
        Assert.Equal((At(0), At(540)), second.Time);
    });

    [Fact]
    public void A_view_does_not_keep_its_charts() => Wpf.Run(_ =>
    {
        var view = new ChartTimeView();
        var chart = Make();
        for (var i = 0; i < 5 && chart.IsAlive; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); Wpf.Settle(); }
        Assert.False(chart.IsAlive);
        view.Span = TimeSpan.FromHours(1);

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        WeakReference Make() => new(new UiTrendChart { TimeView = view });
    });
}
