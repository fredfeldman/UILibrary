using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Wpf.Tests;

public class ReceiverTests
{
    private static readonly DateTime Noon = new(2026, 1, 1, 12, 0, 0);

    private static SpectrumBand Band() => new() { Center = 1000, Span = 1000, Frequency = 1000, Step = 10, MinimumSpan = 10, MinimumFrequency = 0, MaximumFrequency = 5000 };

    private static T Show<T>(Window window, T control, double width = 546, double height = 222) where T : FrameworkElement
    {
        (control.Width, control.Height) = (width, height);
        window.Content = control;
        Wpf.Settle();
        return control;
    }

    private static Color At(FrameworkElement element, double x, double y)
    {
        var bitmap = new RenderTargetBitmap((int)element.ActualWidth, (int)element.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen()) context.DrawRectangle(new VisualBrush(element) { Stretch = Stretch.None }, null, new Rect(element.RenderSize));
        bitmap.Render(visual);
        var bytes = new byte[4];
        bitmap.CopyPixels(new Int32Rect((int)x, (int)y, 1, 1), bytes, 4, 0);
        return Color.FromRgb(bytes[2], bytes[1], bytes[0]);
    }

    private static void Press(UIElement element, Key key) => element.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(element)!, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });

    // ---- The band ----

    [Fact]
    public void Tuning_rounds_to_the_step_stays_in_the_limits_and_takes_the_view_along()
    {
        var band = Band();
        var changes = new List<string?>();
        band.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        band.TuneTo(1234);
        Assert.Equal((1230, 1000), (band.Frequency, band.Center));
        Assert.Equal(["Frequency"], changes);
        band.TuneBy(-3);
        Assert.Equal(1200, band.Frequency);
        band.Frequency = 4000;
        Assert.Equal((4000, 4000), (band.Frequency, band.Center));
        band.Frequency = 9000;
        Assert.Equal(5000, band.Frequency);
        band.MaximumFrequency = 3000;
        Assert.Equal((3000, 3000), (band.Frequency, band.Center));
        Assert.Throws<ArgumentOutOfRangeException>(() => band.Frequency = double.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => band.Step = 0);
        Assert.Throws<ArgumentException>(() => band.SetFilter(5, 5));
        Assert.Equal("7.100.000", SpectrumBand.Text(7_100_000));
        Assert.Equal("0", SpectrumBand.Text(0));
    }

    [Fact]
    public void Zooming_keeps_the_frequency_under_the_mouse_in_place()
    {
        var band = Band();
        double Place(double f) => (f - band.Low) / band.Span;
        var place = Place(1300);
        band.ZoomBy(4, 1300);
        Assert.Equal(250, band.Span);
        Assert.Equal(place, Place(1300), 9);
        band.ZoomBy(1000, 1300);
        Assert.Equal(10, band.Span);
        band.MaximumSpan = 2000;
        band.ZoomBy(0.0001);
        Assert.Equal(2000, band.Span);
    }

    // ---- Sweeps ----

    [Fact]
    public void A_sweep_keeps_the_strongest_level_of_each_point_and_joins_few_levels_with_a_line()
    {
        var levels = new float[1000];
        Array.Fill(levels, -100);
        levels[503] = -20;
        var sweep = new SpectrumSweep(0, 1000, levels);
        levels[503] = 0; // the caller's array again
        var points = new float[10];
        sweep.Sample(0, 1000, points);
        Assert.Equal([-100, -100, -100, -100, -100, -20, -100, -100, -100, -100], points);
        Assert.Equal(-20, sweep.LevelAt(503.5));
        Assert.True(double.IsNaN(sweep.LevelAt(1001)));
        sweep.Sample(-500, 500, points);
        Assert.Equal(5, points.Count(float.IsNaN));

        new SpectrumSweep(0, 2, [0, 10]).Sample(0, 2, points);
        Assert.Equal(points.Order(), points);
        Assert.Equal((0, 10), (points[0], points[^1]));
        Assert.Throws<ArgumentException>(() => new SpectrumSweep(5, 5, [1]));
        Assert.Throws<ArgumentException>(() => new SpectrumSweep(0, 5, []));
    }

    [Fact]
    public void The_average_is_of_the_power_and_peaks_stay_until_reset() => Wpf.Run(window =>
    {
        var band = Band();
        var spectrum = Show(window, new UiSpectrum { Band = band, Averaging = 2, HoldPeak = true });
        band.Add(new(500, 1500, [-20, -60]));
        band.Add(new(500, 1500, [-200, -60]));
        Assert.Equal(-23.01, spectrum.TraceAt(600), 2); // half the power
        Assert.Equal(-60, spectrum.TraceAt(1400), 2);
        Assert.Equal(-20, spectrum.PeakAt(600));
        spectrum.ResetPeak();
        band.Add(new(500, 1500, [-50, float.NegativeInfinity]));
        Assert.Equal(-50, spectrum.PeakAt(600));
        // Levels of other frequencies start anew.
        band.Add(new(0, 1000, [-70, -70]));
        Assert.Equal((-70, -70), (Math.Round(spectrum.TraceAt(600), 3), spectrum.PeakAt(600)));
        Assert.True(double.IsNaN(spectrum.TraceAt(1400)));
        spectrum.HoldPeak = false;
        Assert.True(double.IsNaN(spectrum.PeakAt(600)));
        Wpf.Settle();
    });

    // ---- Tuning with the mouse and the keys ----

    [Fact]
    public void Click_tunes_and_drags_move_the_filter_its_edges_or_the_view() => Wpf.Run(window =>
    {
        foreach (var control in new UiSpectrumBase[] { new UiSpectrum(), new UiWaterfall() })
        {
            var band = Band();
            band.SetFilter(-100, 50);
            control.Band = band;
            Show(window, control);
            Assert.Equal(1300, control.FrequencyAt(control.XOf(1300)), 6);
            void Drag(double from, double to)
            {
                control.StartDrag(control.XOf(from));
                var x = control.XOf(to);
                control.DragTo(x);
                control.EndDrag(x);
            }
            Drag(1301, 1301);
            Assert.Equal((1300, 1000), (band.Frequency, band.Center));
            Drag(1280, 1180);
            Assert.Equal((1200, 1000), (band.Frequency, band.Center));
            Drag(1180, 5000); // it stops at the edge of the view, which stays
            Assert.Equal((1500, 1000), (band.Frequency, band.Center));
            Drag(1450, 1150);
            Assert.Equal(1200, band.Frequency);
            Drag(1100, 1050);
            Assert.Equal((-150, 50), (band.FilterLow, band.FilterHigh));
            Drag(1250, 1400);
            Assert.Equal((-150, 200), (band.FilterLow, band.FilterHigh));
            Drag(1400, 600); // past the other edge
            Assert.True(band.FilterHigh > band.FilterLow);
            Drag(700, 800);
            Assert.Equal((1200, 900), (band.Frequency, band.Center));
        }
    });

    [Fact]
    public void Wheel_and_keys_tune_and_zoom() => Wpf.Run(window =>
    {
        var band = Band();
        var spectrum = Show(window, new UiSpectrum { Band = band });
        spectrum.Turn(120, 100, zooms: false);
        Assert.Equal(1010, band.Frequency);
        for (var i = 0; i < 4; i++) spectrum.Turn(-30, 100, zooms: false); // a fine wheel
        Assert.Equal(1000, band.Frequency);
        spectrum.Turn(120, spectrum.XOf(1200), zooms: true);
        Assert.Equal((800, 1200), (band.Span, Math.Round(spectrum.FrequencyAt(spectrum.XOf(1200)), 6)));
        Press(spectrum, Key.Right);
        Press(spectrum, Key.PageUp);
        Assert.Equal(1110, band.Frequency);
        Press(spectrum, Key.Home);
        Assert.Equal(1110, band.Center);
        Assert.StartsWith("Tuned to 1.110 Hz", spectrum.Description);
    });

    // ---- The waterfall ----

    [Fact]
    public void The_waterfall_has_the_newest_sweep_at_the_top_and_lines_up_with_the_spectrum() => Wpf.Run(window =>
    {
        var band = Band();
        band.Frequency = 510;
        band.SetFilter(-1, 1);
        var waterfall = Show(window, new UiWaterfall { Band = band, Minimum = -100, Maximum = 0, Colors = ColorScale.Gray });
        var spectrum = new UiSpectrum { Band = band, Width = waterfall.Width, Height = 100 };
        spectrum.Measure(new Size(1000, 1000));
        spectrum.Arrange(new Rect(0, 0, waterfall.Width, 100));
        Assert.Equal(spectrum.XOf(1234), waterfall.XOf(1234));

        // In blocks of 20 lines, because a line of the screen is less than a unit when Windows enlarges everything.
        void Add(params float[] levels) { for (var i = 0; i < 20; i++) band.Add(new(500, 1500, levels)); }
        var line = 20 / VisualTreeHelper.GetDpi(waterfall).DpiScaleY;
        Add(-100, 0);
        Add(0, -100);
        Wpf.Settle();
        double left = waterfall.XOf(600), right = waterfall.XOf(1400);
        Assert.Equal((Colors.White, Colors.Black), (At(waterfall, left, line * 0.5), At(waterfall, right, line * 0.5)));
        Assert.Equal((Colors.Black, Colors.White), (At(waterfall, left, line * 1.5), At(waterfall, right, line * 1.5)));
        var field = ((SolidColorBrush)window.FindResource("Ui.Brush.Field")).Color;
        Assert.Equal(field, At(waterfall, left, line * 3)); // nothing measured yet

        // New lines move the picture, and only another view draws it all again.
        var redraws = waterfall.Redraws;
        for (var i = 0; i < 2; i++) { Add(-100, -100); Wpf.Settle(); }
        Assert.Equal(redraws, waterfall.Redraws);
        Assert.Equal(Colors.White, At(waterfall, left, line * 2.5));
        band.Center = 1500;
        Wpf.Settle();
        Assert.Equal(redraws + 1, waterfall.Redraws);
        Assert.Equal(Colors.White, At(waterfall, waterfall.XOf(1400), line * 3.5));
        Assert.Equal(field, At(waterfall, waterfall.XOf(1900), line * 3.5)); // outside the sweeps
        waterfall.Clear();
        Wpf.Settle();
        Assert.Equal((0, field), (waterfall.Rows, At(waterfall, waterfall.XOf(1400), line * 3.5)));
    });

    [Fact]
    public void The_waterfall_forgets_the_oldest_sweeps_and_marks_whole_seconds() => Wpf.Run(_ =>
    {
        var band = Band();
        var waterfall = new UiWaterfall { Band = band, History = 100 };
        for (var i = 0; i < 1000; i++) band.Add(new(0, 1, [-50], Noon.AddSeconds(i * 0.1)));
        Assert.InRange(waterfall.Rows, 100, 125);
        Assert.Equal([(20, 2.0), (40, 4.0), (60, 6.0), (80, 8.0)], waterfall.Times(100, 20).Select(t => (t.Row, t.Age.TotalSeconds)));
    });

    [Fact]
    public void Waterfall_colors_get_steadily_brighter_but_for_the_rainbow()
    {
        static double Light(int color)
        {
            double Part(int shift) { var v = (color >> shift & 255) / 255.0; return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
            return 0.2126 * Part(16) + 0.7152 * Part(8) + 0.0722 * Part(0);
        }
        foreach (var colors in Enum.GetValues<ColorScale>().Where(c => c != ColorScale.Diverging))
        {
            var light = ColorTable.Of(colors).Select(Light).ToList();
            Assert.Equal(256, light.Count);
            Assert.Equal(colors != ColorScale.Rainbow, light.Zip(light.Skip(1)).All(p => p.Second >= p.First - 1e-4));
        }
    }

    [Fact]
    public void Controls_let_go_of_a_band_they_no_longer_show() => Wpf.Run(_ =>
    {
        SpectrumBand first = Band(), second = Band();
        var waterfall = new UiWaterfall { Band = first };
        waterfall.Band = second;
        first.Add(new(0, 1, [0]));
        Assert.Equal(0, waterfall.Rows);
        second.Add(new(0, 1, [0]));
        Assert.Equal(1, waterfall.Rows);
    });

    // ---- The readout ----

    [Fact]
    public void Each_digit_of_the_readout_turns_by_itself_and_carries_over() => Wpf.Run(window =>
    {
        var readout = new UiFrequencyReadout { Maximum = 30_000_000, Value = 7_199_950 };
        Show(window, readout, 500, 60);
        Assert.Equal(8, readout.Digits);
        readout.Turn(2, 1);
        Assert.Equal(7_200_050, readout.Value);
        readout.Turn(7, 5);
        Assert.Equal(30_000_000, readout.Value);
        readout.Value = 7_200_050;
        Press(readout, Key.Home);
        Assert.Equal(7, readout.SelectedDigit);
        Press(readout, Key.D4); // 47 MHz would be over the maximum
        Assert.Equal((7_200_050, 7), (readout.Value, readout.SelectedDigit));
        Press(readout, Key.D1);
        Press(readout, Key.NumPad4);
        Assert.Equal((14_200_050, 5), (readout.Value, readout.SelectedDigit));
        Press(readout, Key.Up);
        Press(readout, Key.Right);
        Press(readout, Key.Down);
        Assert.Equal(14_290_050, readout.Value);

        // Every digit is found where it is drawn, and none beside them.
        var found = Enumerable.Range(0, 500).Select(x => readout.DigitAt(x)).OfType<int>().ToList();
        Assert.Equal([7, 6, 5, 4, 3, 2, 1, 0], found.Distinct());
        Assert.Null(readout.DigitAt(499));
    });

    [Fact]
    public void Readout_dial_and_band_follow_each_other() => Wpf.Run(window =>
    {
        var band = Band();
        Binding To(string path, BindingMode mode = BindingMode.Default) => new(path) { Source = band, Mode = mode };
        var readout = new UiFrequencyReadout();
        var knob = new UiKnob { ChangePerTurn = 100, SmallChange = 10 };
        foreach (var control in new System.Windows.Controls.Primitives.RangeBase[] { readout, knob })
        {
            control.SetBinding(System.Windows.Controls.Primitives.RangeBase.ValueProperty, To("Frequency"));
            control.SetBinding(System.Windows.Controls.Primitives.RangeBase.MaximumProperty, To("MaximumFrequency", BindingMode.OneWay));
        }
        window.Content = new StackPanel { Children = { readout, knob } };
        Wpf.Settle();
        Assert.Equal((1000, 1000), (readout.Value, knob.Value));
        readout.Turn(2, 1);
        Assert.Equal((1100, 1100), (band.Frequency, knob.Value));
        Press(knob, Key.Up);
        Assert.Equal((1110, 1110), (band.Frequency, readout.Value));
        band.Frequency = 2000;
        Assert.Equal((2000, 2000), (readout.Value, knob.Value));
    });

    // ---- The knob ----

    [Fact]
    public void A_knob_turns_with_the_mouse_and_stops_at_its_ends_or_goes_round_and_round() => Wpf.Run(window =>
    {
        var knob = Show(window, new UiKnob { Value = 50 }, 100, 100);
        static Point Mouse(double degrees) => new(50 + 40 * Math.Cos(degrees * Math.PI / 180), 50 + 40 * Math.Sin(degrees * Math.PI / 180));
        void Turn(double from, double to)
        {
            knob.StartTurn(Mouse(from));
            for (var i = 1; i <= 100; i++) knob.TurnTo(Mouse(from + (to - from) * i / 100));
        }
        Assert.Equal(270, knob.Angle);
        Turn(0, 27);
        Assert.Equal(60, knob.Value);
        Turn(0, 720);
        Assert.Equal(100, knob.Value);
        // Past the end, it comes back at once with the hand.
        knob.StartTurn(Mouse(0));
        for (var a = 0; a <= 300; a += 5) knob.TurnTo(Mouse(a));
        for (var a = 300; a >= 273; a--) knob.TurnTo(Mouse(a));
        Assert.Equal(90, knob.Value);

        (knob.Maximum, knob.ChangePerTurn, knob.SmallChange, knob.Value) = (1_000_000, 1000, 10, 500_000);
        Turn(170, 170 + 720);
        Assert.Equal(502_000, knob.Value);
        Turn(-170, -170 - 90);
        Assert.Equal(501_750, knob.Value);
        knob.TurnTo(new Point(50, 51)); // too near the middle to tell
        Assert.Equal(501_750, knob.Value);
    });

    [Fact]
    public void Knob_and_readout_can_be_set_by_assistive_tools() => Wpf.Run(window =>
    {
        foreach (var control in new System.Windows.Controls.Primitives.RangeBase[] { new UiKnob(), new UiFrequencyReadout() })
        {
            Show(window, control, 200, 60);
            var range = (IRangeValueProvider)UIElementAutomationPeer.CreatePeerForElement(control).GetPattern(PatternInterface.RangeValue);
            range.SetValue(42);
            Assert.Equal((42, false), (control.Value, range.IsReadOnly));
        }
    });

    [Fact]
    public void Receiver_controls_draw_at_any_size_and_with_odd_values() => Wpf.Run(window =>
    {
        var band = Band();
        foreach (var control in new FrameworkElement[] { new UiSpectrum { Band = band, HoldPeak = true, Averaging = 3 }, new UiWaterfall { Band = band }, new UiKnob(), new UiFrequencyReadout(), new UiSignalMeter() })
            foreach (var (width, height) in new[] { (0.0, 0.0), (9, 9), (60, 60), (30, 200), (700, 30), (700, 300) })
            {
                Show(window, control, width, height);
                foreach (var levels in new float[][] { [float.NaN], [float.NegativeInfinity, float.PositiveInfinity], [-50, float.NaN, 1e30f], new float[5000] })
                {
                    band.Add(new(200, 1300, levels));
                    Wpf.Settle();
                }
                if (control is UiSpectrumBase { } view) foreach (var (low, high) in new[] { (0.0, 0.0), (10, -10), (-130, -30) }) { (view.Minimum, view.Maximum) = (low, high); Wpf.Settle(); }
                if (control is UiKnob knob) { (knob.Maximum, knob.ChangePerTurn) = (0, 5 - knob.ChangePerTurn); Wpf.Settle(); }
                if (control is UiFrequencyReadout readout) foreach (var most in new[] { 0, 5, 1e18 }) { readout.Maximum = most; readout.Value = most; Wpf.Settle(); }
            }
    });

    // ---- The signal meter ----

    [Theory]
    [InlineData(-73, "S9", 0.6)]
    [InlineData(-79, "S8", 0.5333)]
    [InlineData(-80, "S7", 0.5222)]
    [InlineData(-53, "S9+20", 0.7333)]
    [InlineData(-13, "S9+60", 1.0)]
    [InlineData(-140, "S0", 0.0)]
    [InlineData(double.NaN, "—", null)]
    public void The_signal_meter_has_an_uneven_scale(double level, string text, double? place) => Wpf.Run(_ =>
    {
        var meter = new UiSignalMeter { Value = level };
        Assert.Equal(text, meter.SignalText);
        if (place is { } p) Assert.Equal(p, meter.Place(level), 3);
        meter.S9Level = -93;
        if (level == -73) Assert.Equal(("S9+20", "S9+20, -73 dBm"), (meter.SignalText, meter.Description));
    });

    [Fact]
    public void The_signal_meter_marks_the_strongest_level_for_a_while() => Wpf.Run(_ =>
    {
        var meter = new UiSignalMeter { PeakTime = TimeSpan.FromMilliseconds(300) };
        meter.Value = -60;
        meter.Value = -90;
        Assert.Equal(-60, meter.Peak);
        var frame = new System.Windows.Threading.DispatcherFrame();
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        System.Windows.Threading.Dispatcher.PushFrame(frame);
        Assert.True(double.IsNaN(meter.Peak));
        meter.PeakTime = TimeSpan.Zero;
        meter.Value = -50;
        Assert.True(double.IsNaN(meter.Peak));
    });
}
