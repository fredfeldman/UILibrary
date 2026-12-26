using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using UILibrary.Data;
using UILibrary.Wpf.Instruments;
using UILibrary.Wpf.LiveData;
using UILibrary.Wpf.Theming;

namespace UILibrary.Wpf.Tests;

public class QualityTests
{
    private static T Show<T>(Window window, T control, double width = 640, double height = 300) where T : FrameworkElement
    {
        (control.Width, control.Height) = (width, height);
        window.Content = control;
        Wpf.Settle();
        return control;
    }

    private static void Press(UIElement control, Key key)
    {
        control.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(control)!, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
        Wpf.Settle();
    }

    // ---- Control limits ----

    [Fact]
    public void Limits_come_from_the_differences_of_neighbors()
    {
        var limits = ControlLimits.FromValues([1, 3, 1, 3])!;
        Assert.Equal((2, 2 / 1.128), (limits.Center, limits.Sigma));
        Assert.Equal(2 + 6 / 1.128, limits.Upper, 9);
        Assert.Equal(2 - 6 / 1.128, limits.Lower, 9);
        Assert.Null(ControlLimits.FromValues([1]));
        Assert.Null(ControlLimits.FromValues([1, double.NaN, 3])); // no two next to each other
        // A drift does not make them wide.
        Assert.Equal(1 / 1.128, ControlLimits.FromValues(Enumerable.Range(0, 100).Select(i => (double)i))!.Sigma, 9);
    }

    [Fact]
    public void Limits_of_means_come_from_the_ranges_in_the_groups()
    {
        var limits = ControlLimits.FromGroups([[1, 3], [2, 4]])!;
        Assert.Equal(2.5, limits.Center, 9);
        Assert.Equal(2 / 1.128 / Math.Sqrt(2), limits.Sigma, 9);
        // The factor A2 of the tables, 0.577 for groups of five, is three sigma for a mean range of 1.
        Assert.Equal(0.577, 3 * ControlLimits.FromGroups([[0, 1, 0.5, 0.5, 0.5]])!.Sigma, 3);
        Assert.Null(ControlLimits.FromGroups([]));
        Assert.Throws<ArgumentException>(() => ControlLimits.FromGroups([[1, 2], [1, 2, 3]]));
        Assert.Throws<ArgumentException>(() => ControlLimits.FromGroups([[1.0]]));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    public void The_factors_fit_a_normal_distribution(int size)
    {
        var factor = 1 / (ControlLimits.FromGroups([[1, .. Enumerable.Repeat(0.0, size - 1)]])!.Sigma * Math.Sqrt(size));
        // The mean range of n normal values: the integral of 1 - F^n - (1 - F)^n.
        double sum = 0, f = 0;
        const double step = 0.001;
        for (var x = -8.0; x < 8; x += step)
        {
            f += Math.Exp(-(x + step / 2) * (x + step / 2) / 2) / Math.Sqrt(2 * Math.PI) * step;
            sum += (1 - Math.Pow(f, size) - Math.Pow(Math.Max(1 - f, 0), size)) * step;
        }
        Assert.Equal(factor, sum, 2);
    }

    // ---- Rules ----

    private static string Found(ControlRules rules, params double[] values) => string.Join(" ", ControlCheck.Find(values, new(0, 1), rules).Select(s => $"{s.Rule}:{s.First}-{s.Last}"));
    private static double[] Repeat(int count, params double[] values) => [.. Enumerable.Range(0, count).Select(i => values[i % values.Length])];

    [Fact]
    public void Each_rule_is_met_at_its_length_and_not_before()
    {
        Assert.Equal("Outside:1-1 Outside:2-2", Found(ControlRules.Outside, 3, 3.01, -3.01, 0));
        Assert.Equal("", Found(ControlRules.OneSide, Repeat(8, 0.5)));
        Assert.Equal("OneSide:0-8", Found(ControlRules.OneSide, Repeat(9, 0.5)));
        Assert.Equal("OneSide:0-11", Found(ControlRules.OneSide, Repeat(12, 0.5))); // one sign, that got longer
        Assert.Equal("", Found(ControlRules.OneSide, [.. Repeat(8, 0.5), 0, 0.5])); // a point on the middle ends it
        Assert.Equal("", Found(ControlRules.Trend, 0, 0.1, 0.2, 0.3, 0.4));
        Assert.Equal("Trend:0-5", Found(ControlRules.Trend, 0, 0.1, 0.2, 0.3, 0.4, 0.5));
        Assert.Equal("", Found(ControlRules.Trend, 0, 0.1, 0.2, 0.2, 0.3, 0.4));
        Assert.Equal("", Found(ControlRules.UpAndDown, Repeat(13, 0.5, -0.5)));
        Assert.Equal("UpAndDown:0-13", Found(ControlRules.UpAndDown, Repeat(14, 0.5, -0.5)));
        Assert.Equal("TwoOfThree:0-2", Found(ControlRules.TwoOfThree, 2.1, 0, 2.1, 0));
        Assert.Equal("", Found(ControlRules.TwoOfThree, 2.1, 0, -2.1));
        Assert.Equal("FourOfFive:0-4", Found(ControlRules.FourOfFive, 1.1, 1.1, 0, 1.1, 1.1, 0));
        Assert.Equal("", Found(ControlRules.TooQuiet, Repeat(14, 0.5, -0.4)));
        Assert.Equal("TooQuiet:0-14", Found(ControlRules.TooQuiet, Repeat(15, 0.5, -0.4)));
        Assert.Equal("", Found(ControlRules.NoneInside, Repeat(7, 1.5, -1.5)));
        Assert.Equal("NoneInside:0-7", Found(ControlRules.NoneInside, Repeat(8, 1.5, -1.5)));
        Assert.Equal("", Found(ControlRules.None, 9, 9, 9));
    }

    [Fact]
    public void A_missing_value_ends_a_run()
    {
        Assert.Equal("", Found(ControlRules.All, [.. Repeat(5, 0.5, 0.4), double.NaN, .. Repeat(5, 0.5, 0.4)]));
        Assert.Equal("", Found(ControlRules.Trend, 0, 0.1, 0.2, double.NaN, 0.3, 0.4, 0.5));
        Assert.Equal("", Found(ControlRules.TwoOfThree, 2.1, double.NaN, 2.1));
        Assert.Empty(ControlCheck.Find([], new(0, 1)));
        Assert.Empty(ControlCheck.Find([5], new(double.NaN, 1)));
    }

    [Fact]
    public void Every_rule_has_words() => Assert.All(Enum.GetValues<ControlRules>().Where(r => r is not (ControlRules.None or ControlRules.Usual or ControlRules.All)), r => Assert.NotEmpty(ControlCheck.TextOf(r)));

    // ---- The chart ----

    [Fact]
    public void The_chart_says_whether_the_process_is_steady() => Wpf.Run(window =>
    {
        var chart = new UiControlChart { Label = "Fill", Unit = "kg", ControlLimits = new(10, 1) };
        Assert.Equal("No data", chart.Description);
        var signs = 0;
        chart.SignalFound += (_, _) => signs++;
        foreach (var value in new[] { 10.2, 9.7, 10.4 }) chart.Points.Add(new(value));
        Show(window, chart);
        Assert.True(chart.IsSteady);
        Assert.Equal("Steady. Middle 10 kg, limits 7 kg and 13 kg", chart.Description);
        chart.Points.Add(new(14, "09:30"));
        Assert.Equal(1, signs);
        Assert.False(chart.IsSteady);
        Assert.StartsWith("Outside the limits: 09:30. ", chart.Description);
        for (var i = 0; i < 10; i++) chart.Points.Add(new(10.5 - i % 2 * 0.1));
        Assert.Equal(2, signs); // nine on one side; the ones after make it longer
        Assert.StartsWith("2 signs of a change, the last: Nine or more on one side, 3 to 14. ", chart.Description);
        Assert.Contains("Nine or more", ((IValueProvider)UIElementAutomationPeer.CreatePeerForElement(chart)!).Value);
        foreach (var size in new[] { (40.0, 30.0), (120.0, 90.0), (9.0, 300.0) }) Show(window, chart, size.Item1, size.Item2);
    });

    [Fact]
    public void Limits_can_come_from_the_first_points() => Wpf.Run(_ =>
    {
        var chart = new UiControlChart { BaseCount = 4 };
        chart.Points.Add(new(1));
        Assert.Null(chart.IsSteady);
        Assert.Equal("Too few values", chart.Description);
        foreach (var value in new double[] { 3, 1, 3, 50 }) chart.Points.Add(new(value));
        Assert.Equal(new ControlLimits(2, 2 / 1.128), chart.UsedLimits);
        Assert.Equal(new ControlSignal(ControlRules.Outside, 4, 4), Assert.Single(chart.Signals));
        chart.BaseCount = 0;
        Assert.NotEqual(2, chart.UsedLimits!.Center);
    });

    [Fact]
    public void Keys_walk_over_the_newest_points() => Wpf.Run(window =>
    {
        var chart = new UiControlChart { ShowLast = 5 };
        for (var i = 0; i < 20; i++) chart.Points.Add(new(i % 3));
        Show(window, chart);
        Press(chart, Key.Left);
        Assert.Equal(19, chart.Pointed);
        for (var i = 0; i < 9; i++) Press(chart, Key.Left);
        Assert.Equal(15, chart.Pointed);
        Assert.True(chart.X(15) > chart.Plot.Left && chart.X(19) < chart.Plot.Right);
        Press(chart, Key.Escape);
        Assert.Null(chart.Pointed);
        Press(chart, Key.Left);
        chart.Points.Clear();
        Wpf.Settle();
        Assert.Null(chart.Pointed);
        Press(chart, Key.Left);
    });

    // ---- Capability ----

    [Fact]
    public void Capability_compares_the_spread_with_what_is_wanted()
    {
        double[] values = [9, 11, 9, 11];
        var c = new ProcessCapability(values, 7, 14, sigmaWithin: 1);
        Assert.Equal((10, 7 / 6.0, 1.0), (c.Mean, c.Cp, c.Cpk));
        Assert.Equal(Math.Sqrt(4 / 3.0), c.Sigma, 9);
        Assert.Equal(3 / (3 * c.Sigma), c.Ppk, 9);
        Assert.Equal(7 / (6 * c.Sigma), c.Pp, 9);
        Assert.Equal(0, c.OutsideShare);
        var one = new ProcessCapability(values, upper: 10, sigmaWithin: 1);
        Assert.True(double.IsNaN(one.Cp));
        Assert.Equal((0, 0.5), (one.Cpk, one.OutsideShare));
        Assert.True(double.IsNaN(new ProcessCapability(values).Cpk));
        Assert.True(double.IsNaN(new ProcessCapability([5], 1, 9).Cpk));
        Assert.True(double.IsNaN(new ProcessCapability([5, 5], 1, 9).Cpk)); // no spread
        Assert.Equal(2 / 1.128, new ProcessCapability([9, double.NaN, 11]).SigmaWithin, 9);
        Assert.Throws<ArgumentException>(() => new ProcessCapability(values, 5, 5));
    }

    [Fact]
    public void Columns_have_round_ends_and_hold_every_value() => Wpf.Run(window =>
    {
        var histogram = new UiHistogram { ColumnCount = 5, Values = [0.1, 0.2, 0.3, 0.3, 0.55, double.NaN] };
        Assert.Equal(5, histogram.Columns.Sum(c => c.Count));
        Assert.Equal([1, 1, 2, 0, 1], histogram.Columns.Select(c => c.Count)); // 0.3 is in the column that starts there
        Assert.Equal(0.1, histogram.Columns[0].From, 9);
        histogram.Values = [4, 4, 4];
        Assert.Equal((3.5, 4.5, 3), Assert.Single(histogram.Columns));
        Show(window, histogram);
        histogram.Values = [.. Enumerable.Range(0, 1000).Select(i => i == 0 ? 1e6 : i / 100.0)];
        Assert.InRange(histogram.Columns.Count, 2, 130); // one far away does not make thousands
        Wpf.Settle();
        histogram.Values = [];
        Assert.Equal("No data", histogram.Description);
        Wpf.Settle();
    });

    [Fact]
    public void The_histogram_says_how_well_the_limits_are_kept() => Wpf.Run(window =>
    {
        var histogram = Show(window, new UiHistogram { Unit = "kg", Values = [9, 11, 9, 11], SigmaWithin = 1, LowerWanted = 7, UpperWanted = 14 });
        Assert.Equal("Cp 1.17, Cpk 1.00, 0 % not good. Mean 10 kg, standard deviation 1.15, 4 values", histogram.Description);
        Assert.True(histogram.X(7) > histogram.Plot.Left && histogram.X(14) < histogram.Plot.Right);
        histogram.UpperWanted = 5; // for a moment, when both are set one after the other
        Wpf.Settle();
        Assert.Null(histogram.Capability);
        Assert.Equal("The largest wanted value is not above the smallest", histogram.Description);
        histogram.LowerWanted = 2;
        Assert.StartsWith("Cp 0.50, Cpk -1.67, 100 % not good", histogram.Description);
        Press(histogram, Key.Right);
        Assert.Equal(0, histogram.Pointed);
        foreach (var size in new[] { (40.0, 30.0), (120.0, 90.0), (9.0, 300.0) }) Show(window, histogram, size.Item1, size.Item2);
    });

    // ---- Energy ----

    private static readonly DateOnly Day = new(2025, 3, 10);
    private static DateTime At(double hour, int day = 10) => new DateTime(2025, 3, day).AddHours(hour);

    [Fact]
    public void Readings_are_sorted_into_hours_and_days()
    {
        var use = new EnergyUse();
        use.AddReading(At(9.5), 100);
        Assert.Empty(use.Days);
        use.AddReading(At(10.5), 110);
        use.AddReading(At(10.75), 111);
        use.AddReading(At(11), double.NaN);
        use.AddReading(At(11.75), 115); // what was used without a signal is not lost
        var hours = use.HoursOf(Day);
        Assert.Equal(5, hours[9], 9);
        Assert.Equal(5 + 1 + 1, hours[10], 9);
        Assert.Equal(3, hours[11], 9);
        Assert.True(double.IsNaN(hours[8]));
        var day = use[Day]!.Value;
        Assert.Equal(15, day.Energy, 9);
        Assert.Equal(TimeSpan.FromHours(2.25), day.Covered);
        Assert.False(day.IsComplete || day.IsEstimated);
        use.AddReading(At(12), 3); // a new meter
        use.AddReading(At(13), 5);
        Assert.Equal(17, use[Day]!.Value.Energy, 9);
        use.AddReading(At(12.5), 6); // the clock was set back
        Assert.Equal(18, use[Day]!.Value.Energy, 9);
        use.Clear();
        Assert.Null(use[Day]);
    }

    [Fact]
    public void A_long_time_without_readings_is_spread_and_marked()
    {
        var use = new EnergyUse();
        use.Add(At(0), At(24), 48);
        Assert.True(use[Day] is { IsComplete: true, IsEstimated: false });
        Assert.All(use.HoursOf(Day), h => Assert.Equal(2, h, 9));
        use.Add(At(0, 11), At(24, 12), 96); // two days as one
        Assert.True(use[Day.AddDays(1)] is { IsEstimated: true, Energy: > 47.9 and < 48.1 });
        Assert.Equal(3, use.Days.Count); // and nothing on the day after
        use.Add(At(23.5, 13), At(0.5, 14), 1);
        Assert.False(use[new(2025, 3, 13)]!.Value.IsEstimated);
        Assert.Throws<ArgumentException>(() => use.Add(At(1), At(1), 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => use.Add(At(1), At(2), double.NaN));
    }

    private static EnergyUse Year(int year = 2025)
    {
        var use = new EnergyUse();
        for (var d = new DateTime(year, 1, 1); d.Year == year; d = d.AddDays(1)) use.Add(d, d.AddDays(1), d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? 40 : 100 + d.DayOfYear / 10.0);
        return use;
    }

    [Theory]
    [InlineData(2025)]
    [InlineData(2028)] // a leap year that starts on a Saturday
    public void Every_day_has_a_field_of_its_own(int year) => Wpf.Run(window =>
    {
        var calendar = Show(window, new UiEnergyCalendar { Use = Year(year), Unit = "kWh" }, 760, 220);
        Assert.Equal(year, calendar.ShownYear);
        var fields = Enumerable.Range(0, DateTime.IsLeapYear(year) ? 366 : 365).Select(i => calendar.FieldOf(new DateOnly(year, 1, 1).AddDays(i))).ToList();
        Assert.Equal(fields.Count, fields.Select(f => (Math.Round(f.X, 3), Math.Round(f.Y, 3))).Distinct().Count());
        Assert.All(fields, f => Assert.True(Rect.Inflate(calendar.Plot, 0.01, 0.01).Contains(f)));
        Assert.Contains($"{year}: ", calendar.Description);
        Assert.Contains("least 40 kWh", calendar.Description);
        foreach (var view in Enum.GetValues<EnergyCalendarView>())
        {
            calendar.View = view;
            foreach (var size in new[] { (760.0, 220.0), (40.0, 30.0), (200.0, 90.0), (9.0, 300.0) }) Show(window, calendar, size.Item1, size.Item2);
        }
    });

    [Theory]
    [InlineData(ThemeManager.ModernLight)]
    [InlineData(ThemeManager.ModernDark)]
    public void Days_are_seen_in_any_color(string theme) => Wpf.Run(window =>
    {
        ThemeManager.Apply(window, theme);
        var use = Year();
        // The highest use is white, the lowest is black. Both can be the color behind the calendar.
        var calendar = Show(window, new UiEnergyCalendar { Use = use, Minimum = 0, Maximum = 1 }, 760, 220);
        foreach (var (low, high, color) in new[] { (0.0, 1.0, 255), (1000.0, 1001.0, 0) })
        {
            (calendar.Minimum, calendar.Maximum) = (low, high);
            Wpf.Settle();
            var bitmap = new RenderTargetBitmap(760, 220, 96, 96, PixelFormats.Pbgra32);
            // Without its place in the window.
            var visual = new DrawingVisual();
            using (var context = visual.RenderOpen()) context.DrawRectangle(new VisualBrush(calendar) { Stretch = Stretch.None }, null, new Rect(0, 0, 760, 220));
            bitmap.Render(visual);
            var field = calendar.FieldOf(Day);
            var row = new byte[(int)field.Width * 4];
            bitmap.CopyPixels(new Int32Rect((int)field.X, (int)(field.Y + field.Height / 2), (int)field.Width, 1), row, row.Length, 0);
            var greens = row.Where((_, i) => i % 4 == 1).ToArray();
            Assert.Equal(color, greens[greens.Length / 2]);
            Assert.Contains(greens.Take(4), g => Math.Abs(g - color) > 60); // the outline
        }
    });

    [Fact]
    public void Keys_choose_a_day() => Wpf.Run(window =>
    {
        var calendar = Show(window, new UiEnergyCalendar { Use = Year() }, 760, 220);
        calendar.SelectedDay = Day;
        Press(calendar, Key.Right); // to the chosen one first
        Press(calendar, Key.Right);
        Press(calendar, Key.Down);
        Assert.Equal((Day.AddDays(8), 0), calendar.Pointed);
        Press(calendar, Key.Enter);
        Assert.Equal(Day.AddDays(8), calendar.SelectedDay);
        calendar.View = EnergyCalendarView.Hours;
        Press(calendar, Key.Down);
        Press(calendar, Key.Left);
        Assert.Equal((Day.AddDays(7), 1), calendar.Pointed);
        calendar.Year = 2024;
        Wpf.Settle();
        Assert.Equal("No data", calendar.Description);
        Press(calendar, Key.Left);
        Assert.Null(calendar.Pointed);
    });

    [Fact]
    public void A_day_that_is_not_over_is_not_the_least() => Wpf.Run(_ =>
    {
        var use = new EnergyUse();
        use.Add(At(0), At(24), 48);
        use.Add(At(0, 11), At(2, 11), 1);
        var calendar = new UiEnergyCalendar { Use = use };
        Assert.Contains("49 on 2 days. Most 48 on 3/10/2025, least 48 on 3/10/2025", calendar.Description);
        use.Add(At(0, 12), At(24, 12), 20);
        Assert.Contains("least 20 on 3/12/2025", calendar.Description);
        calendar.Use = null;
        use.Add(At(0, 13), At(24, 13), 5);
        Assert.Equal("No data", calendar.Description);
    });

    [Fact]
    public void Use_follows_a_meter() => Wpf.Run(_ =>
    {
        var source = new PointSource(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        source.AddConnection(new SimulatedConnection("S") { PollInterval = TimeSpan.FromMilliseconds(20) });
        source.AddPoint(new("Meter", "S", "value 1200"));
        var use = new EnergyUse();
        using var following = use.Follow(source, "Meter");
        source.Start();
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
        var tries = 0;
        timer.Tick += (_, _) => { if (use.Days.Count > 0 || ++tries > 200) frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
        timer.Stop();
        var stop = source.StopAsync();
        while (!stop.IsCompleted) Wpf.Settle();
        Assert.All(use.Days, d => Assert.Equal(0, d.Energy)); // the first reading is the start, and not an amount
        Assert.NotEmpty(use.Days);
    });

    [Fact]
    public void A_meter_does_not_keep_a_calendar_alive() => Wpf.Run(_ =>
    {
        var use = new EnergyUse();
        var weak = Make(use);
        for (var i = 0; i < 5 && weak.IsAlive; i++) { Wpf.Settle(); GC.Collect(); GC.WaitForPendingFinalizers(); }
        Assert.False(weak.IsAlive);
        GC.KeepAlive(use);

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static WeakReference Make(EnergyUse use) => new(new UiEnergyCalendar { Use = use });
    });
}
