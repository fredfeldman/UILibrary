using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Instruments;
using UILibrary.Wpf.Theming;

namespace UILibrary.Wpf.Tests;

public class InstrumentTests
{
    private static readonly DateTime Noon = new(2026, 1, 1, 12, 0, 0);

    private static T WithRanges<T>(T gauge) where T : UiGauge
    {
        gauge.Ranges.Add(new InstrumentRange { To = 70, Tone = Tone.Success, Name = "Normal" });
        gauge.Ranges.Add(new InstrumentRange { From = 70, To = 90, Tone = Tone.Warning, Name = "High" });
        gauge.Ranges.Add(new InstrumentRange { From = 90, Tone = Tone.Danger, Name = "Trip" });
        return gauge;
    }

    private static T Show<T>(Window window, T instrument, double width = 400, double height = 240) where T : UiInstrument
    {
        instrument.Width = width;
        instrument.Height = height;
        window.Content = instrument;
        Wpf.Settle();
        return instrument;
    }

    private static Color[] Pixels(FrameworkElement element)
    {
        var bitmap = new RenderTargetBitmap((int)element.ActualWidth, (int)element.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen()) context.DrawRectangle(new VisualBrush(element) { Stretch = Stretch.None }, null, new Rect(element.RenderSize));
        bitmap.Render(visual);
        var bytes = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
        bitmap.CopyPixels(bytes, bitmap.PixelWidth * 4, 0);
        return [.. Enumerable.Range(0, bytes.Length / 4).Select(i => Color.FromRgb(bytes[i * 4 + 2], bytes[i * 4 + 1], bytes[i * 4]))];
    }

    private static int Count(FrameworkElement element, string brush) => Pixels(element).Count(c => c == ((SolidColorBrush)element.FindResource(brush)).Color);

    [Theory]
    [InlineData(50, Tone.Success, "Normal")]
    [InlineData(70, Tone.Warning, "High")]
    [InlineData(90, Tone.Danger, "Trip")]
    [InlineData(100, Tone.Danger, "Trip")]
    [InlineData(120, Tone.Danger, "Trip, over range")]
    [InlineData(-5, Tone.Success, "Normal, under range")]
    [InlineData(double.NaN, Tone.Neutral, "No signal")]
    [InlineData(double.PositiveInfinity, Tone.Neutral, "No signal")]
    public void A_value_takes_the_state_of_its_range(double value, Tone tone, string state) => Wpf.Run(_ =>
    {
        var gauge = WithRanges(new UiRadialGauge { Value = value });
        Assert.Equal((tone, state), (gauge.Tone, gauge.StateText));
    });

    [Fact]
    public void Moving_a_range_or_the_scale_updates_the_state() => Wpf.Run(_ =>
    {
        var gauge = WithRanges(new UiLinearGauge { Value = 80 });
        gauge.Ranges[1].From = 85;
        gauge.Ranges[0].To = 85;
        Assert.Equal("Normal", gauge.StateText);
        gauge.Maximum = 60;
        Assert.Equal("Normal, over range", gauge.StateText);
        gauge.Ranges.Clear();
        Assert.Equal((Tone.Neutral, "Over range"), (gauge.Tone, gauge.StateText));
    });

    [Fact]
    public void Gauges_do_not_share_ranges() => Wpf.Run(_ => Assert.Empty((WithRanges(new UiTankGauge()), new UiTankGauge()).Item2.Ranges));

    [Fact]
    public void Every_instrument_draws_at_any_size_and_with_odd_values() => Wpf.Run(window =>
    {
        foreach (var type in typeof(UiInstrument).Assembly.GetExportedTypes().Where(t => t.IsSubclassOf(typeof(UiInstrument)) && !t.IsAbstract))
        {
            var instrument = (UiInstrument)Activator.CreateInstance(type)!;
            foreach (var (width, height) in new[] { (0.0, 0.0), (9, 9), (30, 200), (200, 30), (60, 60), (700, 400) })
            {
                Show(window, instrument, width, height);
                if (instrument is UiGauge gauge)
                    foreach (var (min, max, value) in new[] { (0.0, 100.0, 40.0), (5, 5, 5), (10, -10, 0), (0, 1e-9, 1e-9), (-1e12, 1e12, double.NaN), (0, 100, double.NegativeInfinity) })
                    {
                        (gauge.Minimum, gauge.Maximum, gauge.Value, gauge.Setpoint) = (min, max, value, value);
                        if (gauge is UiStraightGauge straight) straight.Orientation = 1 - straight.Orientation;
                        Wpf.Settle();
                    }
                if (instrument is UiTrendChart trend)
                {
                    if (trend.Series.Count == 0) trend.Series.Add(new TrendSeries("A"));
                    trend.Series[0].Clear();
                    foreach (var value in new[] { double.NaN, 5, 5, double.PositiveInfinity, 1e9 }) { trend.Series[0].Add(Noon, value); Wpf.Settle(); }
                }
                if (instrument is UiChartRecorder recorder)
                {
                    recorder.Paper = 1 - recorder.Paper;
                    if (recorder.Series.Count == 0) recorder.Series.Add(new TrendSeries("A"));
                    recorder.Series[0].Clear();
                    foreach (var value in new[] { double.NaN, 5, 5, double.PositiveInfinity, 1e9 }) { recorder.Series[0].Add(Noon, value); Wpf.Settle(); }
                    foreach (var time in new DateTime?[] { DateTime.MinValue, DateTime.MaxValue, null }) { recorder.ViewTime = time; Wpf.Settle(); }
                }
                if (instrument is UiBarChart bars)
                    foreach (var value in new[] { double.NaN, 0, -4, 1e9 }) { bars.Items.Add(new BarItem("Item", value)); Wpf.Settle(); }
                if (instrument is UiPieChart pie)
                    foreach (var value in new[] { double.NaN, 0, -4, 1e9, 1, double.PositiveInfinity }) { pie.Items.Add(new BarItem("Item", value)); pie.Hole = 0.6 - pie.Hole; Wpf.Settle(); }
                if (instrument is UiTreemap map)
                    foreach (var value in new[] { double.NaN, 0, -4, 1e9, 1e-9, 5, double.PositiveInfinity }) { map.Items.Add(new TreemapItem("Item", [new("Part", value), new("Other", 1)])); Wpf.Settle(); }
            }
        }
    });

    [Fact]
    public void The_fill_grows_with_the_value_and_no_signal_draws_none() => Wpf.Run(window =>
    {
        foreach (var gauge in new UiGauge[] { new UiRadialGauge(), new UiLinearGauge(), new UiLinearGauge { Orientation = Orientation.Vertical }, new UiLedBar() })
        {
            Show(window, gauge);
            var fills = new[] { double.NaN, 25, 50, 100 }.Select(v => { gauge.Value = v; Wpf.Settle(); return Count(gauge, "Ui.Brush.AccentText"); }).ToArray();
            Assert.Equal(0, fills[0]);
            Assert.True(fills[0] < fills[1] && fills[1] < fills[2] && fills[2] < fills[3], gauge.GetType().Name + ": " + string.Join(", ", fills));
        }
    });

    [Fact]
    public void Led_bar_lights_in_steps_and_holds_its_peak() => Wpf.Run(_ =>
    {
        var bar = new UiLedBar { Segments = 10, HoldPeak = true, Value = 0 };
        Assert.Equal(0, bar.LitSegments);
        bar.Value = 0.5;
        Assert.Equal(1, bar.LitSegments);
        bar.Value = 80;
        bar.Value = 30;
        Assert.Equal((3, 80.0), (bar.LitSegments, bar.Peak));
        bar.Value = double.NaN;
        Assert.Equal((0, 80.0), (bar.LitSegments, bar.Peak));
        bar.Value = 40;
        bar.ResetPeak();
        Assert.Equal(40, bar.Peak);
        Assert.Throws<ArgumentException>(() => bar.Segments = 0);
    });

    [Fact]
    public void Led_flashes_only_while_on_and_visible() => Wpf.Run(window =>
    {
        var led = Show(window, new UiLed { Label = "Pump", IsBlinking = true });
        Assert.False(led.IsAnimated);
        led.IsOn = true;
        Assert.Equal(SystemParameters.ClientAreaAnimation, led.IsAnimated);
        led.Visibility = Visibility.Collapsed;
        Wpf.Settle();
        Assert.False(led.IsAnimated);
        led.Visibility = Visibility.Visible;
        window.Content = null;
        Wpf.Settle();
        Assert.False(led.IsAnimated);
    });

    [Fact]
    public void Screen_readers_get_the_name_value_and_state() => Wpf.Run(_ =>
    {
        (string, string) Read(UiInstrument instrument)
        {
            var peer = UIElementAutomationPeer.CreatePeerForElement(instrument);
            return (peer.GetName(), ((IValueProvider)peer.GetPattern(PatternInterface.Value)).Value);
        }
        Assert.Equal(("Oil", "95 °C, Trip"), Read(WithRanges(new UiReadout { Label = "Oil", Unit = "°C", Value = 95 })));
        Assert.Equal(("Oil", "No signal"), Read(new UiTankGauge { Label = "Oil" }));
        Assert.Equal(("Fan", "Fault, flashing"), Read(new UiLed { Label = "Fan", IsOn = true, IsBlinking = true, OnText = "Fault" }));
        var chart = new UiTrendChart { Label = "Pressure", Unit = "bar" };
        var series = new TrendSeries("Suction") { { Noon, 4.25 } };
        chart.Series.Add(series);
        Assert.Equal(("Pressure", "Suction 4.25 bar"), Read(chart));
    });

    [Fact]
    public void Theme_changes_reach_instruments() => Wpf.Run(window =>
    {
        var gauge = Show(window, new UiLinearGauge { Value = 50 });
        var before = gauge.AccentBrush;
        ThemeManager.Apply(window, ThemeManager.ModernDark, Color.FromRgb(0xE0, 0x9A, 0x2B));
        Wpf.Settle();
        Assert.NotEqual(((SolidColorBrush)before!).Color, ((SolidColorBrush)gauge.AccentBrush!).Color);
        Assert.True(Count(gauge, "Ui.Brush.AccentText") > 500);
    });

    [Fact]
    public void A_series_keeps_the_newest_points_in_order()
    {
        var series = new TrendSeries("A", capacity: 3);
        for (var i = 0; i < 5; i++) series.Add(Noon.AddSeconds(i), i);
        Assert.Equal([2.0, 3, 4], series.Select(p => p.Value));
        Assert.Throws<ArgumentException>(() => series.Add(Noon, 9));
        Assert.Equal((0, 1, 3), (series.IndexAt(Noon), series.IndexAt(Noon.AddSeconds(2.5)), series.IndexAt(Noon.AddHours(1))));
        Assert.Equal(3, series.Nearest(Noon.AddSeconds(3.4))!.Value.Value);
        series.Clear();
        Assert.Empty(series);
        Assert.Null(series.Nearest(Noon));
    }

    [Fact]
    public void Series_keep_their_color_when_others_leave() => Wpf.Run(_ =>
    {
        var chart = new UiTrendChart();
        var all = Enumerable.Range(0, 8).Select(i => new TrendSeries("S" + i)).ToArray();
        foreach (var series in all) chart.Series.Add(series);
        Assert.Throws<InvalidOperationException>(() => chart.Series.Add(new TrendSeries("ninth")));
        chart.Series.Remove(all[2]);
        Assert.Equal([0, 1, 3, 4, 5, 6, 7], chart.Series.Select(chart.SlotOf));
        chart.Series.Add(new TrendSeries("new"));
        Assert.Equal(2, chart.SlotOf(chart.Series[^1]));
        Assert.Throws<ArgumentException>(() => { chart.Series.RemoveAt(0); chart.Series.Add(all[1]); });
    });

    [Fact]
    public void A_long_trend_keeps_its_peaks_and_draws_few_points() => Wpf.Run(window =>
    {
        var chart = Show(window, new UiTrendChart { Minimum = 0, Maximum = 100 });
        var series = new TrendSeries("A", 200_000);
        series.AddRange(Enumerable.Range(0, 200_000).Select(i => new TrendPoint(Noon.AddSeconds(i), i == 123_456 ? 99 : 10 + i % 5)));
        chart.Series.Add(series);
        Wpf.Settle();
        var line = chart.LineOf(series);
        Assert.Equal(chart.Y(99), line.Bounds.Top, 3);
        var points = PathGeometry.CreateFromGeometry(line).Figures.Sum(f => f.Segments.Sum(s => s is PolyLineSegment p ? p.Points.Count : 1));
        Assert.InRange(points, 300, 4 * 400 + 10);
    });

    [Fact]
    public void A_gap_breaks_the_line_and_the_span_limits_the_window() => Wpf.Run(window =>
    {
        var chart = Show(window, new UiTrendChart { Span = TimeSpan.FromSeconds(10) });
        var series = new TrendSeries("A");
        for (var i = 0; i <= 100; i++) series.Add(Noon.AddSeconds(i), i == 95 ? double.NaN : i);
        chart.Series.Add(series);
        Wpf.Settle();
        Assert.Equal(2, PathGeometry.CreateFromGeometry(chart.LineOf(series)).Figures.Count);
        Assert.Equal((90, 100), chart.Axis);
        series.Add(Noon.AddSeconds(101), 130);
        Wpf.Settle();
        Assert.True(chart.Axis.Max >= 130);
    });

    [Fact]
    public void Limits_stay_in_view_and_columns_start_at_zero() => Wpf.Run(window =>
    {
        var chart = Show(window, new UiBarChart());
        chart.Items.Add(new BarItem("A", 40));
        chart.Items.Add(new BarItem("B", 42));
        chart.Limits.Add(new ChartLimit { Name = "Limit", Value = 95 });
        Wpf.Settle();
        Assert.Equal(0, chart.Axis.Min);
        Assert.True(chart.Axis.Max >= 95);
        chart.Items[0].Value = -20;
        Wpf.Settle();
        Assert.True(chart.Axis.Min <= -20);
    });

    [Fact]
    public void Limit_names_keep_clear_of_the_data_and_each_other() => Wpf.Run(window =>
    {
        var bars = Show(window, new UiBarChart { Items = { new BarItem("A", 58), new BarItem("B", 20), new BarItem("C", 60) } });
        bars.Limits.Add(new ChartLimit { Name = "Target", Value = 45 });
        bars.Limits.Add(new ChartLimit { Name = "Goal", Value = 44 });
        Wpf.Settle();
        var band = bars.Plot.Width / 3;
        Assert.Equal(2, bars.LimitNames.Count);
        var columns = new[] { 58, 20, 60 }.Select((v, i) => new Rect(new Point(bars.Plot.Left + (i + 0.5) * band - 12, bars.Y(0)), new Point(bars.Plot.Left + (i + 0.5) * band + 12, bars.Y(v))));
        Assert.All(bars.LimitNames, n => Assert.DoesNotContain(columns, c => c.IntersectsWith(n)));
        Assert.False(bars.LimitNames[0].IntersectsWith(bars.LimitNames[1]));

        // A line along the limit's first half.
        var trend = Show(window, new UiTrendChart { Minimum = 0, Maximum = 100 });
        trend.Series.Add(new TrendSeries("A") { { Noon, 55 }, { Noon.AddSeconds(50), 55 }, { Noon.AddSeconds(51), 45 }, { Noon.AddSeconds(52), 5 }, { Noon.AddSeconds(100), 5 } });
        trend.Limits.Add(new ChartLimit { Name = "High", Value = 50 });
        Wpf.Settle();
        Assert.True(trend.LimitNames.Single() is var name && (name.Left > trend.Plot.Left + trend.Plot.Width / 2 || name.Top > trend.Y(50)));
    });

    [Fact]
    public void Arrow_keys_move_the_tooltip_and_escape_hides_it() => Wpf.Run(window =>
    {
        void Press(UIElement target, Key key) => target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(target), 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
        var bars = Show(window, new UiBarChart { Items = { new BarItem("A", 1), new BarItem("B", 2) } });
        Press(bars, Key.Right);
        Press(bars, Key.Right);
        Press(bars, Key.Right);
        Assert.Equal(1, bars.Pointer);
        bars.Items.RemoveAt(1);
        Assert.Null(bars.Pointer);

        var trend = Show(window, new UiTrendChart { Series = { new TrendSeries("A") { { Noon, 1 }, { Noon.AddSeconds(1), 2 }, { Noon.AddSeconds(2), 3 } } } });
        Press(trend, Key.Left);
        Press(trend, Key.Left);
        Wpf.Settle();
        Assert.Equal(Noon.AddSeconds(1), trend.Pointer);
        Press(trend, Key.Escape);
        Assert.Null(trend.Pointer);
    });

    [Fact]
    public void A_series_does_not_keep_its_chart_alive() => Wpf.Run(_ =>
    {
        var series = new TrendSeries("A");
        var chart = Make();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(chart.IsAlive);
        series.Add(Noon, 1);

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        WeakReference Make() => new(new UiTrendChart { Series = { series } });
    });

    [Theory]
    [InlineData(0, 100, 5, new double[] { 0, 20, 40, 60, 80, 100 })]
    [InlineData(-40, 60, 5, new double[] { -40, -20, 0, 20, 40, 60 })]
    [InlineData(0, 0.3, 3, new double[] { 0, 0.1, 0.2, 0.3 })]
    [InlineData(5, 5, 5, new double[] { })]
    public void Ticks_are_round(double min, double max, int count, double[] expected)
    {
        var ticks = Scale.Ticks(min, max, count);
        Assert.Equal(expected.Length, ticks.Count);
        Assert.All(ticks.Zip(expected), p => Assert.Equal(p.Second, p.First, 9));
    }
}
