using System.Globalization;
using System.Windows;
using System.Windows.Input;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Wpf.Tests;

public class ProcessChartTests
{
    private static readonly DateTime Noon = new(2026, 1, 1, 12, 0, 0);

    private static T Show<T>(Window window, T control, double width = 700, double height = 400) where T : FrameworkElement
    {
        (control.Width, control.Height) = (width, height);
        window.Content = control;
        Wpf.Settle();
        return control;
    }

    private static void Press(UIElement element, Key key) => element.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(element)!, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });

    // ---- The scope ----

    private const int Rate = 10_000;
    private static float[] Sine(double from, double seconds, double hertz, double size = 1) =>
        Enumerable.Range(0, (int)Math.Round(seconds * Rate)).Select(i => (float)(size * Math.Sin(2 * Math.PI * hertz * (from + i / (double)Rate)))).ToArray();

    [Fact]
    public void The_picture_stands_still_on_the_newest_trigger() => Wpf.Run(window =>
    {
        var channel = new ScopeChannel("A", Rate);
        var scope = Show(window, new UiScope { Channels = { channel }, TimePerDivision = 0.002, TriggerLevel = 0.5 });
        Assert.Equal(ScopeState.Waiting, scope.State);
        channel.Add(Sine(0, 0.1, 50));
        Wpf.Settle();
        Assert.Equal(ScopeState.Triggered, scope.State);
        // A rise through 0.5 comes a twelfth of a turn after each start of the sine. The last one with half a screen after it is at 80 ms.
        Assert.Equal(0.08 + 0.02 / 12, scope.TriggerTime, 5);
        Assert.Equal(0.5, scope.ValueAt(channel, 0), 2);
        Assert.Equal(Math.Sin(2 * Math.PI * (1 / 12.0 + 0.005 / 0.02)), scope.ValueAt(channel, 0.005), 2);
        scope.TriggerSlope = TriggerSlope.Falling;
        Wpf.Settle();
        Assert.Equal(0.08 + 0.02 * 5 / 12, scope.TriggerTime, 5);
        // In small pieces, as they come from equipment.
        for (var i = 0; i < 40; i++) { channel.Add(Sine(0.1 + i * 0.0025, 0.0025, 50)); Wpf.Settle(); }
        Assert.Equal(0.02 * 5 / 12, scope.TriggerTime % 0.02, 4);
        Assert.True(scope.TriggerTime > 0.17);
    });

    [Fact]
    public void Noise_on_a_slow_edge_is_not_a_trigger() => Wpf.Run(window =>
    {
        // It falls slowly through 0, with a little noise that crosses it upwards many times.
        var random = new Random(1);
        var channel = new ScopeChannel("A", Rate);
        var scope = Show(window, new UiScope { Channels = { channel }, TimePerDivision = 0.001, TriggerMode = TriggerMode.Normal });
        channel.Add(Enumerable.Range(0, 2000).Select(i => (float)(1 - i / 1000.0 + 0.04 * (random.NextDouble() - 0.5))).ToArray());
        Wpf.Settle();
        Assert.Equal(ScopeState.Waiting, scope.State);
        channel.Add(Sine(0, 0.1, 50));
        Wpf.Settle();
        Assert.Equal(ScopeState.Triggered, scope.State);
    });

    [Fact]
    public void Without_a_trigger_auto_runs_on_normal_waits_and_single_stops_after_one() => Wpf.Run(window =>
    {
        var channel = new ScopeChannel("A", Rate);
        var scope = Show(window, new UiScope { Channels = { channel }, TimePerDivision = 0.002, TriggerLevel = 5 });
        channel.Add(Sine(0, 0.1, 50));
        Wpf.Settle();
        Assert.Equal((ScopeState.FreeRunning, false), (scope.State, double.IsNaN(scope.TriggerTime)));
        var time = scope.TriggerTime;
        scope.TriggerMode = TriggerMode.Normal;
        channel.Add(Sine(0.1, 0.1, 50));
        Wpf.Settle();
        Assert.Equal((ScopeState.Waiting, time), (scope.State, scope.TriggerTime));

        scope.TriggerMode = TriggerMode.Single;
        scope.TriggerLevel = 0.5;
        channel.Add(Sine(0.2, 0.05, 50));
        Wpf.Settle();
        Assert.Equal((ScopeState.Stopped, false), (scope.State, scope.IsRunning));
        time = scope.TriggerTime;
        channel.Add(Sine(0.25, 0.05, 50));
        Wpf.Settle();
        Assert.Equal(time, scope.TriggerTime);
        // Stopped, it can still be looked at over a longer time.
        scope.TimePerDivision = 0.004;
        Wpf.Settle();
        Assert.Equal((time, false), (scope.TriggerTime, double.IsNaN(scope.ValueAt(channel, -0.015))));
        Press(scope, Key.Space);
        Assert.Equal((ScopeState.Waiting, true), (scope.State, scope.IsRunning)); // the old samples do not count
        channel.Add(Sine(0.3, 0.1, 50));
        Wpf.Settle();
        Assert.True(scope.TriggerTime > time && !scope.IsRunning);
    });

    [Fact]
    public void Cursors_and_the_level_are_dragged_and_time_goes_in_steps_of_1_2_5() => Wpf.Run(window =>
    {
        var channel = new ScopeChannel("A", Rate) { PerDivision = 0.5 };
        var scope = Show(window, new UiScope { Channels = { channel }, TimePerDivision = 0.001, ShowCursors = true, CursorA = -0.002, CursorB = 0.003 });
        channel.Add(Sine(0, 0.1, 50));
        Wpf.Settle();
        Assert.True(scope.StartDrag(new Point(scope.XOf(0.003) + 2, 100)));
        scope.DragTo(new Point(scope.XOf(0.004), 100));
        Assert.Equal((-0.002, 0.004), (scope.CursorA, Math.Round(scope.CursorB, 6)));
        Press(scope, Key.Left);
        Assert.Equal(0.00395, scope.CursorB, 6);
        Assert.False(scope.StartDrag(new Point(scope.XOf(0), 100)));
        Assert.True(scope.StartDrag(new Point(695, 24 + (400 - 24 - 22) / 2.0)));
        scope.DragTo(new Point(695, 24 + (400 - 24 - 22) * 3 / 8.0)); // one division up
        Assert.Equal(0.5, scope.TriggerLevel, 6);
        var steps = new List<double>();
        for (var i = 0; i < 5; i++) { scope.StepTime(1); steps.Add(scope.TimePerDivision); }
        Assert.Equal([0.002, 0.005, 0.01, 0.02, 0.05], steps);
        scope.TimePerDivision = 0.003;
        scope.StepTime(-1);
        Assert.Contains(scope.TimePerDivision, new[] { 0.001, 0.002 });
    });

    [Theory]
    [InlineData(0.00025, "s", "250 µs")]
    [InlineData(1234, "Hz", "1.23 kHz")]
    [InlineData(999.96, "Hz", "1 kHz")]
    [InlineData(-0.0185, "A", "-18.5 mA")]
    [InlineData(0, "V", "0 V")]
    public void Quantities_get_the_prefix_that_suits_them(double value, string unit, string text)
    {
        var before = CultureInfo.CurrentCulture;
        try { CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; Assert.Equal(text, UiScope.Quantity(value, unit)); }
        finally { CultureInfo.CurrentCulture = before; }
    }

    [Fact]
    public void A_scope_draws_odd_samples_and_after_the_memory_is_full() => Wpf.Run(window =>
    {
        var channels = new[] { new ScopeChannel("A", Rate, 500), new ScopeChannel("B", 3 * Rate, 700) { IsShown = false }, new ScopeChannel("C", 7, 2) };
        var scope = new UiScope { TimePerDivision = 0.001 };
        foreach (var channel in channels) scope.Channels.Add(channel);
        foreach (var (width, height) in new[] { (0.0, 0.0), (9, 9), (30, 200), (700, 400) })
        {
            Show(window, scope, width, height);
            foreach (var channel in channels)
            {
                channel.Add([float.NaN, 1, float.PositiveInfinity, -1e30f, 1e30f]);
                channel.Add(Sine(0, 0.2, 50));
                channel.IsShown = !channel.IsShown;
                Wpf.Settle();
            }
            scope.ShowCursors = !scope.ShowCursors;
        }
        channels[0].Clear();
        Wpf.Settle();
        Assert.Equal(3, scope.Channels.Count);
        Assert.Throws<InvalidOperationException>(() => { scope.Channels.Add(new("D", 1)); scope.Channels.Add(new("E", 1)); });
    });

    // ---- The heat map ----

    [Fact]
    public void A_heat_map_names_its_ends_and_can_be_read_field_by_field() => Wpf.Run(window =>
    {
        var map = Show(window, new UiHeatMap { Values = new[,] { { 1, 2, double.NaN }, { 4, 5, 9.0 } }, RowNames = ["Top", "Bottom"], Unit = "°C", Colors = ColorScale.Gray });
        Assert.Equal("Lowest 1 °C at Top, 1, highest 9 °C at Bottom, 3", map.Description);
        Assert.Equal(((byte)0, (byte)255), (map.ColorOf(1).R, map.ColorOf(9).R));
        Assert.Equal(map.ColorOf(9), map.ColorOf(50));
        Press(map, Key.Right);
        Press(map, Key.Down);
        Press(map, Key.Right);
        Assert.Equal((1, 1), map.Pointer);
        Press(map, Key.Escape);
        Assert.Null(map.Pointer);
        foreach (var values in new[] { null, new double[0, 0], new double[3, 0], new[,] { { double.NaN } }, new[,] { { 5.0 } }, new double[200, 300] })
            foreach (var (width, height) in new[] { (0.0, 0.0), (30, 30), (700, 400) }) { map.Values = values; Show(window, map, width, height); Press(map, Key.Right); Wpf.Settle(); }
    });

    // ---- The state timeline ----

    [Fact]
    public void A_track_knows_how_long_and_how_often_a_motor_ran()
    {
        var track = new StateTrack("Motor", 4);
        void Add(double minute, string? state) => track.Add(Noon.AddMinutes(minute), state);
        Add(0, "Off");
        Add(10, "On");
        Add(20, "On"); // still
        Add(30, "Off");
        Add(40, null); // the connection was lost
        Add(50, "On");
        Assert.Equal(TimeSpan.FromMinutes(20), track.TimeIn("On", Noon, Noon.AddHours(1))); // nothing is known after the last one
        Add(55, "On");
        Assert.Equal(TimeSpan.FromMinutes(20), track.TimeIn("On", Noon.AddMinutes(15), Noon.AddHours(1)));
        Assert.Equal((2, 0), (track.TimesInto("On", Noon, Noon.AddHours(1)), track.TimesInto("Fault", Noon, Noon.AddHours(1))));
        Assert.Throws<ArgumentException>(() => Add(54, "Off"));
        for (var i = 0; i < 100; i++) Add(60 + i, i % 2 == 0 ? "Off" : "On");
        Assert.InRange(track.Pieces(Noon, Noon.AddDays(1)).Count(), 3, 5);
        Assert.Equal("On", track.State);
        track.Clear();
        Assert.Empty(track.Pieces(DateTime.MinValue, DateTime.MaxValue));
    }

    [Fact]
    public void A_short_fault_is_never_lost_among_thousands_of_changes() => Wpf.Run(window =>
    {
        var track = new StateTrack("Motor", 100_000);
        for (var i = 0; i < 40_000; i++) track.Add(Noon.AddSeconds(i), i == 20_001 ? "Fault" : i % 2 == 0 ? "On" : "Off");
        var line = Show(window, new UiStateTimeline { Tracks = { track } });
        Assert.Single(line.Bars, b => b.State == "Fault");
        Assert.True(line.Bars.Count < 2100, line.Bars.Count.ToString()); // not one for each change
        Assert.All(line.Bars, b => Assert.True(b.Place.Width >= 1));

        line.Span = TimeSpan.FromSeconds(10);
        Wpf.Settle();
        Assert.InRange(line.Bars.Count, 9, 11);
        Press(line, Key.Down);
        Press(line, Key.Left);
        Assert.Equal((0, Noon.AddSeconds(39_998)), line.Pointer);
        line.Tracks.Add(new StateTrack("Silent"));
        foreach (var (width, height) in new[] { (0.0, 0.0), (30, 30), (700, 20), (60, 400) }) Show(window, line, width, height);
        Assert.Equal("Motor Off, Silent unknown", line.Description);
    });

    // ---- The X-Y chart ----

    [Fact]
    public void The_nearest_place_on_a_curve_is_read_also_between_its_points() => Wpf.Run(window =>
    {
        var chart = new UiXYChart { XUnit = "m³/h", Unit = "m", Mark = new Point(20, 25) };
        var pump = new XYSeries("Pump", [new(0, 30), new(40, 10)]);
        chart.Series.Add(pump);
        chart.Series.Add(new XYSeries("Points", [new(30, 28), new(double.NaN, 1)]) { Style = XYStyle.Points });
        Show(window, chart);
        Assert.Equal("Now 20 m³/h, 25 m", chart.Description);
        void Point(double x, double y) => typeof(UiXYChart).GetMethod("PointAt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(chart, [new Point(chart.X(x), chart.Y(y))]);
        Point(20, 20.2);
        Assert.Equal((pump, 20.0), (chart.Pointed!.Value.Series, Math.Round(chart.Pointed.Value.Value.X)));
        Assert.Equal(30 - chart.Pointed.Value.Value.X / 2, chart.Pointed.Value.Value.Y, 9);
        Point(30.2, 28);
        Assert.Equal(new Point(30, 28), chart.Pointed!.Value.Value);
        Point(2, 12); // nothing near
        Assert.Null(chart.Pointed);
        Press(chart, Key.Right);
        Press(chart, Key.Right);
        Press(chart, Key.Right);
        Assert.Equal(new Point(40, 10), chart.Pointed!.Value.Value);
        Press(chart, Key.Down);
        Assert.Equal(new Point(30, 28), chart.Pointed!.Value.Value);
        // A loop, which goes back to the left, and odd numbers.
        pump.AddRange([new(20, 0), new(double.NaN, 5), new(1e12, -1e12), new(3, double.PositiveInfinity)]);
        foreach (var (width, height) in new[] { (0.0, 0.0), (30, 30), (700, 400) }) Show(window, chart, width, height);
        (chart.XMinimum, chart.XMaximum) = (5, 5);
        Wpf.Settle();
        foreach (var series in chart.Series.ToArray()) series.Clear();
        chart.Mark = null;
        Wpf.Settle();
        Assert.Equal("No data", chart.Description);
        Assert.Null(chart.Pointed);
    });
}
