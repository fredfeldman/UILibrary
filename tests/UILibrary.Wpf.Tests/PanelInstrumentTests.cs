using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Input;
using System.Windows.Threading;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Wpf.Tests;

public class PanelInstrumentTests
{
    private static T Show<T>(Window window, T control, double width = 700, double height = 400) where T : FrameworkElement
    {
        (control.Width, control.Height) = (width, height);
        window.Content = control;
        Wpf.Settle();
        return control;
    }

    private static void Press(UIElement element, Key key) => element.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(element)!, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
    private static void PointAt(UiChart chart, double x, double y) => typeof(UiChart).GetMethod("PointAt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(chart, [new Point(x, y)]);
    private static string ReadOut(UIElement element) => ((IValueProvider)UIElementAutomationPeer.CreatePeerForElement(element).GetPattern(PatternInterface.Value)).Value;

    /// <summary>Sizes from nothing to large, none of which may throw.</summary>
    private static void TrySizes(Window window, FrameworkElement control)
    {
        foreach (var (width, height) in new[] { (0.0, 0.0), (9, 9), (40, 30), (120, 60), (60, 300), (300, 50), (250, 180), (900, 560) }) Show(window, control, width, height);
    }

    // ---- Logarithmic scales ----

    [Fact]
    public void Logarithmic_ticks_have_numbers_where_there_is_room()
    {
        static double[] Named(double min, double max, int count) => [.. Scale.LogTicks(min, max, count).Where(t => t.HasText).Select(t => Math.Round(t.Value, 9))];
        Assert.Equal([1, 10, 100, 1000], Named(1, 1000, 5));
        Assert.Equal(28, Scale.LogTicks(1, 1000, 5).Count);
        Assert.Equal([1, 2, 5, 10], Named(1, 10, 5));
        Assert.Equal([0.001, 0.1, 10, 1000], Named(0.001, 1000, 4)); // every second one
        Assert.Equal([3, 4], Named(2.5, 4.5, 5));
        Assert.True(Named(3.1, 3.9, 4).Length >= 2); // no round power near
        Assert.Empty(Named(0, 10, 5));
        Assert.Empty(Named(5, 5, 5));
        Assert.Equal((0.5, 50), Scale.RoundLog(0.7, 31));
        Assert.Equal((1, 100), Scale.RoundLog(1, 100));
        Assert.True(Scale.RoundLog(7, 7) is { Min: < 7, Max: > 7 });
        Assert.Equal(["0.001", "2", "10K"], new[] { 0.001, 2, 10000 }.Select(Scale.LogText));
    }

    [Fact]
    public void An_xy_chart_can_have_logarithmic_axes() => Wpf.Run(window =>
    {
        var chart = new UiXYChart { XIsLogarithmic = true, IsLogarithmic = true };
        var line = new XYSeries("Line", [new(-1, 5), new(0, 5), new(1, 1), new(100, 10_000), new(1000, 0)]);
        chart.Series.Add(line);
        Show(window, chart);
        // The same factor is the same distance.
        Assert.Equal(chart.X(10) - chart.X(1), chart.X(100) - chart.X(10), 6);
        Assert.Equal(chart.Y(1) - chart.Y(10), chart.Y(100) - chart.Y(1000), 6);
        // Halfway on the screen is the root of the product.
        PointAt(chart, (chart.X(1) + chart.X(100)) / 2, (chart.Y(1) + chart.Y(10_000)) / 2);
        Assert.Equal(10, chart.Pointed!.Value.Value.X, 6);
        Assert.Equal(100, chart.Pointed.Value.Value.Y, 6);
        // What is not above zero is skipped, with the keyboard too.
        chart.HidePointer();
        Press(chart, Key.Right);
        Assert.Equal(new Point(1, 1), chart.Pointed!.Value.Value);
        chart.Limits.Add(new ChartLimit { Name = "Zero", Value = 0 });
        chart.Limits.Add(new ChartLimit { Name = "High", Value = 500 });
        (chart.XMinimum, chart.Minimum) = (0, -5); // have no place, and are ignored
        Wpf.Settle();
        Assert.Single(chart.LimitNames);
        Assert.True(double.IsFinite(chart.X(10)));
        line.Clear();
        line.AddRange([new(-1, 1)]);
        Wpf.Settle();
        Assert.Equal("No data", chart.Description);
        line.Add(5, 5);
        TrySizes(window, chart);
    });

    // ---- Trip curves ----

    private static TripCurve Breaker() => TripCurve.FromMultiples("Q1", 10, [new(1, 1000), new(5, 10), new(5, 0.01), new(100, 0.01)], [new(1.5, 1000), new(10, 20), new(10, 0.02), new(80, 0.02)]);

    [Fact]
    public void A_trip_curve_gives_the_earliest_and_the_latest_time()
    {
        var curve = Breaker();
        Assert.Equal((double.PositiveInfinity, double.PositiveInfinity), curve.TimesAt(9));
        Assert.Equal("Not within 16.7 min", curve.TextAt(9));
        Assert.Equal((1000, double.PositiveInfinity), curve.TimesAt(10));
        Assert.Equal("Not before 16.7 min", curve.TextAt(10));
        // Straight on logarithmic scales: halfway between 10 and 50 A is the root of their product.
        Assert.Equal(100, curve.TimesAt(Math.Sqrt(500)).Earliest, 6);
        // Both ends of an upright part belong to it.
        Assert.Equal(0.01, curve.TimesAt(50).Earliest, 9);
        Assert.Equal(20, curve.TimesAt(100).Latest, 9);
        Assert.Equal((0.01, 0.02), curve.TimesAt(500));
        Assert.Equal("0.01 s to 0.02 s", curve.TextAt(500));
        Assert.Equal("Not before 0.01 s", curve.TextAt(900)); // the latest curve ends at 800 A
        Assert.Equal((double.NaN, double.NaN), curve.TimesAt(1001));
        Assert.Equal("Not in the curve", curve.TextAt(1001));
        Assert.Equal("Not in the curve", curve.TextAt(double.NaN));
        var one = new TripCurve("F1", [new(10, 100), new(100, 1)]);
        Assert.Equal("10 s", one.TextAt(Math.Sqrt(1000)));
    }

    [Fact]
    public void Curves_and_loads_that_make_no_sense_are_refused()
    {
        Assert.Throws<ArgumentException>(() => new TripCurve("A", [new(1, 1)]));
        Assert.Throws<ArgumentException>(() => new TripCurve("A", [new(2, 1), new(1, 1)]));
        Assert.Throws<ArgumentException>(() => new TripCurve("A", [new(0, 1), new(1, 1)]));
        Assert.Throws<ArgumentException>(() => new TripCurve("A", [new(1, 1), new(2, double.NaN)]));
        Assert.Throws<ArgumentException>(() => new TripCurve(" ", [new(1, 1), new(2, 1)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => TripCurve.FromMultiples("A", 0, [new(1, 1), new(2, 1)]));
        Assert.Throws<ArgumentException>(() => new LoadCurve("M"));
        Assert.Throws<ArgumentException>(() => new LoadCurve("M", new LoadStep(5, 2), new LoadStep(3, 1)));
        Assert.Throws<ArgumentException>(() => new LoadCurve("M", new LoadStep(-5, 2)));
    }

    [Fact]
    public void The_trip_chart_reads_all_curves_at_one_current() => Wpf.Run(window =>
    {
        var chart = Show(window, new UiTripCurveChart());
        Assert.Equal("No curves", ReadOut(chart));
        chart.Curves.Add(Breaker());
        chart.Loads.Add(LoadCurve.Motor("M1", 8, 48, 2));
        Wpf.Settle();
        Assert.Equal("Q1, M1", chart.Description);
        chart.FaultCurrent = 500;
        Wpf.Settle();
        Assert.Equal("At 500 A: Q1 0.01 s to 0.02 s", ReadOut(chart));
        PointAt(chart, chart.X(200), 100);
        Assert.Equal(200, chart.Pointed!.Value, 6);
        Press(chart, Key.Right);
        Assert.Equal(Math.Pow(10, 47 / 20.0), chart.Pointed!.Value, 6);
        Press(chart, Key.Escape);
        Assert.Null(chart.Pointed);
        Assert.True(chart.X(8) > chart.Plot.Left - 0.01 && chart.X(1000) <= chart.Plot.Right + 0.01);
        chart.FaultCurrent = -5;
        TrySizes(window, chart);
        chart.Curves.Clear();
        chart.Loads.Clear();
        Wpf.Settle();
        for (var i = 0; i < UiTripCurveChart.MaxCurves; i++) chart.Curves.Add(Breaker());
        Assert.Throws<InvalidOperationException>(() => chart.Loads.Add(LoadCurve.Motor("M1", 8, 48, 2)));
    });

    // ---- The week schedule ----

    private static SchedulePeriod Period(double from, double to, double value = 1) => new(TimeSpan.FromHours(from), TimeSpan.FromHours(to), value);
    private static readonly DateTime Wednesday = new(2026, 12, 16);

    [Fact]
    public void A_schedule_knows_what_counts_when()
    {
        var schedule = new WeekSchedule();
        schedule.Set([DayOfWeek.Wednesday, DayOfWeek.Thursday], Period(20, 24), Period(6, 8, 2), Period(8, 10, 2));
        Assert.Equal([6.0, 8, 20], schedule[DayOfWeek.Wednesday].Periods.Select(p => p.From.TotalHours));
        Assert.Null(schedule.PeriodAt(Wednesday.AddHours(5.99)));
        Assert.Equal(2, schedule.PeriodAt(Wednesday.AddHours(6))!.Value);
        Assert.Null(schedule.PeriodAt(Wednesday.AddHours(10)));
        Assert.Equal(1, schedule.PeriodAt(Wednesday.AddHours(23.99))!.Value);
        Assert.Equal(Wednesday.AddHours(6), schedule.NextChange(Wednesday));
        Assert.Equal(Wednesday.AddHours(10), schedule.NextChange(Wednesday.AddHours(6))); // at 8:00 the value stays the same
        Assert.Equal(Wednesday.AddDays(1), schedule.NextChange(Wednesday.AddHours(20))); // midnight
        Assert.Equal(Wednesday.AddDays(7).AddHours(6), schedule.NextChange(Wednesday.AddDays(2)));

        schedule.Exceptions.Add(new ScheduleException("Shut", DateOnly.FromDateTime(Wednesday), DateOnly.FromDateTime(Wednesday.AddDays(1))));
        Assert.Null(schedule.PeriodAt(Wednesday.AddHours(7)));
        Assert.Equal(Wednesday.AddDays(7).AddHours(6), schedule.NextChange(Wednesday));
        schedule.Exceptions.Add(new ScheduleException("Open", DateOnly.FromDateTime(Wednesday), periods: [Period(12, 13)]));
        Assert.Equal("Open", schedule.DayFor(Wednesday.AddHours(3)).Name);
        Assert.Null(new WeekSchedule().NextChange(Wednesday));
    }

    [Fact]
    public void A_schedule_refuses_overlaps_and_reports_changes()
    {
        var schedule = new WeekSchedule();
        var changes = 0;
        schedule.Changed += (_, _) => changes++;
        var day = schedule[DayOfWeek.Monday];
        day.Periods = [Period(1, 2), Period(2, 3)];
        day.Periods = [Period(1, 2), Period(2, 3)];
        Assert.Equal(1, changes);
        Assert.Throws<ArgumentException>(() => day.Periods = [Period(1, 3), Period(2, 4)]);
        Assert.Equal(2, day.Periods.Count);
        Assert.Throws<ArgumentException>(() => Period(3, 3));
        Assert.Throws<ArgumentException>(() => Period(23, 25));
        Assert.Throws<ArgumentException>(() => Period(1, 2, double.NaN));
        Assert.Equal(TimeSpan.FromDays(1), new SchedulePeriod(new TimeOnly(22, 0), new TimeOnly(0, 0)).To);
        var open = new ScheduleException("Open", new DateOnly(2027, 1, 1));
        schedule.Exceptions.Add(open);
        open.Periods = [Period(1, 2)];
        Assert.Equal(3, changes);
        schedule.Exceptions.Remove(open);
        open.Periods = [];
        Assert.Equal(4, changes);
    }

    private static (UiWeekSchedule View, ScheduleDay Monday) Schedule(Window window, params SchedulePeriod[] periods)
    {
        var schedule = new WeekSchedule();
        schedule[DayOfWeek.Monday].Periods = periods;
        var view = Show(window, new UiWeekSchedule { Schedule = schedule, HasValues = true, Unit = "°C", NewValue = 21 });
        return (view, schedule[DayOfWeek.Monday]);
    }

    private static string Text(ScheduleDay day) => string.Join(" ", day.Periods.Select(p => $"{p.From.TotalHours}-{p.To.TotalHours}={p.Value}"));

    [Fact]
    public void Periods_can_be_dragged() => Wpf.Run(window =>
    {
        var (view, monday) = Schedule(window, Period(6, 8, 20), Period(10, 12, 19));
        var edits = 0;
        view.Edited += (_, _) => edits++;
        Point At(double hour) => new(view.X(TimeSpan.FromHours(hour)), view.RowTop(1) + view.RowHeight / 2); // en-US weeks start on Sunday
        void Drag(double from, double to, double nudge = 0) { view.StartDrag(At(from) + new Vector(nudge, 0)); view.DragTo(At(to) + new Vector(nudge, 0)); view.EndDrag(true); }

        Drag(7, 7.6);
        Assert.Equal("6.5-8.5=20 10-12=19", Text(monday)); // on a quarter of an hour
        Assert.Equal(20, view.SelectedValue);
        Drag(8.5, 11, -1); // the end stops at the next period
        Assert.Equal("6.5-10=20 10-12=19", Text(monday));
        Drag(6.5, 20, 1); // and the start leaves one step
        Assert.Equal("9.75-10=20 10-12=19", Text(monday));
        Drag(3, 1.1); // new, also backward
        Assert.Equal("1-3=21 9.75-10=20 10-12=19", Text(monday));
        Drag(4, 23); // new, up to the next one
        Assert.Equal("1-3=21 4-9.75=21 9.75-10=20 10-12=19", Text(monday));
        Assert.Equal(5, edits);
        // A click selects and changes nothing, nor does a drag that is broken off.
        Drag(11, 11);
        view.StartDrag(At(11));
        view.DragTo(At(20));
        Assert.True(view.Press(Key.Escape, ModifierKeys.None));
        view.EndDrag(true);
        Assert.Equal(5, edits);
        Assert.Equal(19, view.SelectedPeriod!.Value);

        for (var i = 0; i < 5; i++) view.Undo();
        Assert.Equal("6-8=20 10-12=19", Text(monday));
        Assert.False(view.CanUndo);
        view.Redo();
        Assert.Equal("6.5-8.5=20 10-12=19", Text(monday));
        // The app's own change makes older steps useless.
        monday.Periods = [Period(1, 2)];
        view.Undo();
        Assert.Equal("1-2=1", Text(monday));
        Assert.False(view.CanUndo || view.CanRedo);

        view.IsReadOnly = true;
        Drag(1.5, 6);
        Assert.Equal("1-2=1", Text(monday));
        Assert.Equal(1, view.SelectedPeriod!.Value);
        Assert.Null(view.HitAt(new Point(2, 2)));
    });

    [Fact]
    public void A_schedule_works_with_the_keyboard() => Wpf.Run(window =>
    {
        var (view, monday) = Schedule(window, Period(6, 8, 20), Period(10, 12, 19));
        Assert.Equal("Sunday, all day Off", ReadOut(view));
        Press(view, Key.Down);
        Assert.Equal("Monday, 6:00 AM to 8:00 AM 20 °C, 10:00 AM to 12:00 PM 19 °C", ReadOut(view));
        Press(view, Key.Right);
        Assert.Equal("Monday, 6:00 AM to 8:00 AM 20 °C", ReadOut(view));
        view.Press(Key.Right, ModifierKeys.Control);
        view.Press(Key.Right, ModifierKeys.Shift);
        view.Press(Key.Left, ModifierKeys.Control | ModifierKeys.Shift);
        Assert.Equal("6-8.5=20 10-12=19", Text(monday));
        Press(view, Key.Add);
        Press(view, Key.Add);
        Press(view, Key.Subtract);
        Assert.Equal(20.5, view.SelectedValue);
        view.SelectedValue = 23; // from a field beside it
        Assert.Equal("6-8.5=23 10-12=19", Text(monday));
        Press(view, Key.Insert);
        Assert.Equal("6-8.5=23 8.5-9.5=21 10-12=19", Text(monday));
        Press(view, Key.Insert);
        Assert.Equal("6-8.5=23 8.5-9.5=21 9.5-10=21 10-12=19", Text(monday)); // half an hour was left
        view.Delete();
        Assert.Null(view.SelectedPeriod);
        Assert.True(double.IsNaN(view.SelectedValue));
        view.SelectedValue = 5; // none is selected
        Assert.True(double.IsNaN(view.SelectedValue));
        view.CopyDay();
        Press(view, Key.Down);
        view.PasteDay();
        Assert.Equal(Text(monday), Text(view.Schedule![DayOfWeek.Tuesday]));
        view.CopyToWeek();
        Assert.All(Enum.GetValues<DayOfWeek>(), d => Assert.Equal(Text(monday), Text(view.Schedule[d])));
        Assert.Equal("Tuesday", view.SelectedDay!.Name);
        // A day without room gets no more.
        monday.Periods = [Period(0, 24)];
        view.Select(monday, monday.Periods[0]);
        view.Insert();
        Assert.Equal("0-24=1", Text(monday));
        view.Schedule = null;
        Wpf.Settle();
        Assert.Equal("No schedule", view.Description);
        view.Insert();
        view.CopyDay();
        view.Undo();
    });

    [Fact]
    public void A_schedule_shows_exceptions_and_survives_any_size() => Wpf.Run(window =>
    {
        var (view, monday) = Schedule(window, Period(0, 0.1), Period(23.9, 24));
        var before = view.DesiredSize.Height;
        var open = new ScheduleException("Open", new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 20), [Period(9, 12, 22)]);
        view.Schedule!.Exceptions.Add(open);
        view.Now = Wednesday.AddHours(10);
        Wpf.Settle();
        Assert.Equal(8, view.Rows.Count);
        view.Select(open, open.Periods[0]);
        Assert.Equal("Open, 12/14/2026 to 12/20/2026, 9:00 AM to 12:00 PM 22 °C", view.Description);
        Assert.Throws<ArgumentException>(() => view.Select(new ScheduleException("Other", new DateOnly(2026, 1, 1))));
        TrySizes(window, view);
        view.Schedule.Exceptions.Clear();
        Assert.Equal("Sunday", view.SelectedDay!.Name);
        Assert.Null(view.SelectedPeriod);
        view.Select(monday, monday.Periods[1]);
        Assert.EndsWith("12:00 AM 1 °C", view.Description);
    });

    // ---- Phasors ----

    private static Phasor[] Three(double a = 230, double b = 230, double c = 230, int turn = -120) => [new("L1", a, 0), new("L2", b, turn), new("L3", c, -turn)];

    [Fact]
    public void Three_phases_have_an_order_and_an_unbalance()
    {
        var u = Three();
        Assert.Equal(PhaseOrder.Forward, ThreePhase.Order(u[0], u[1], u[2]));
        Assert.Equal(0, ThreePhase.Unbalance(u[0], u[1], u[2]), 9);
        u = Three(turn: 120);
        Assert.Equal(PhaseOrder.Reverse, ThreePhase.Order(u[0], u[1], u[2]));
        Assert.Equal(0, ThreePhase.Unbalance(u[0], u[1], u[2]), 9);
        // One phase of 200 instead of 230: the parts are 220 and 10.
        u = Three(200);
        Assert.Equal(10 / 220.0 * 100, ThreePhase.Unbalance(u[0], u[1], u[2]), 9);
        // One phase alone has as much of both orders.
        u = Three(230, 0, 0);
        Assert.Equal(PhaseOrder.Unknown, ThreePhase.Order(u[0], u[1], u[2]));
        Assert.True(double.IsNaN(ThreePhase.Unbalance(u[0], u[1], u[2])));
        Assert.Equal(PhaseOrder.Unknown, ThreePhase.Order(u[0], u[1], new Phasor("L3")));
        Assert.Equal(0.5, ThreePhase.PowerFactor(new("U", 230, 10), new("I", 5, -50, true)), 9);
        Assert.True(double.IsNaN(ThreePhase.PowerFactor(new("U", 230, 10), new("I", 0, -50, true))));
        Assert.Equal([180, 180, -90, 0, 10], new[] { 180, -180, 270, 720, -350.0 }.Select(Phasor.Turn));
    }

    [Fact]
    public void The_phasor_diagram_shows_and_says_what_it_has() => Wpf.Run(window =>
    {
        var diagram = Show(window, new UiPhasorDiagram());
        Assert.Equal("No data", diagram.Description);
        foreach (var phasor in Three()) diagram.Phasors.Add(phasor);
        var current = new Phasor("I1", 10, -30, isCurrent: true);
        diagram.Phasors.Add(current);
        Wpf.Settle();
        Assert.Equal("L1 230 V, 0°, L2 230 V, -120°, L3 230 V, 120°, I1 10 A, -30°. Phase order: L1, L2, L3. Unbalance of the voltages: 0.0 %. Power factor, I1: 0.87 lagging", ReadOut(diagram));
        var center = new Point(diagram.Plot.X + diagram.Plot.Width / 2, diagram.Plot.Y + diagram.Plot.Height / 2);
        Assert.Equal(diagram.Plot.Right, diagram.TipOf(diagram.Phasors[0]).X, 6);
        Assert.Equal(diagram.Plot.Width / 2 * 0.75, (diagram.TipOf(current) - center).Length, 6); // currents have their own scale
        Assert.True(diagram.TipOf(current).Y > center.Y); // a negative angle is down
        PointAt(diagram, diagram.TipOf(current).X, diagram.TipOf(current).Y);
        Assert.Same(current, diagram.Pointed);
        Press(diagram, Key.Right);
        Assert.Same(diagram.Phasors[0], diagram.Pointed);
        current.Set(10, 30);
        Assert.Contains("0.87 leading", diagram.Description);
        current.Set(10, 180);
        Assert.EndsWith("-1.00", diagram.Description);
        (diagram.Phasors[1].Angle, diagram.Phasors[2].Angle) = (120, -120);
        Assert.Contains("Reverse: L1, L3, L2", diagram.Description);
        current.Magnitude = double.NaN;
        Assert.Contains("I1 No signal", diagram.Description);
        TrySizes(window, diagram);
        foreach (var phasor in diagram.Phasors) phasor.Magnitude = 0;
        TrySizes(window, diagram);
    });

    // ---- Harmonics ----

    [Fact]
    public void Harmonics_come_out_of_samples()
    {
        // Three periods with a constant part, a fifth and a seventh.
        var samples = Enumerable.Range(0, 600).Select(i => 2 * Math.PI * 3 * i / 600.0).Select(t => 4 + 10 * Math.Sin(t) + 3 * Math.Cos(5 * t + 1) + 4 * Math.Sin(7 * t)).ToArray();
        var found = Harmonics.FromSamples(samples, periods: 3, orders: 10);
        Assert.Equal([10, 0, 0, 0, 3, 0, 4, 0, 0, 0], found.Select(a => Math.Round(a, 9)));
        Assert.Equal(50, Harmonics.Distortion(found), 9);
        Assert.Equal(25, Harmonics.Distortion(found, reference: 20), 9);
        Assert.True(double.IsNaN(Harmonics.Distortion([])));
        Assert.True(double.IsNaN(Harmonics.Distortion([0, 1])));
        Assert.Throws<ArgumentException>(() => Harmonics.FromSamples(new double[50], 1, 25));
    }

    [Fact]
    public void The_harmonics_chart_finds_what_is_above_a_limit() => Wpf.Run(window =>
    {
        var chart = Show(window, new UiHarmonicsChart());
        Assert.Equal("No data", chart.Description);
        chart.Amplitudes = [20, 0, 1, double.NaN, 8, 0, 6];
        chart.OrderLimits.Add(new HarmonicLimit(5, 40)); // just reached
        chart.OrderLimits.Add(new HarmonicLimit(7, 14));
        chart.OrderLimits.Add(new HarmonicLimit(49, 1)); // not measured
        chart.DistortionLimit = 48;
        Wpf.Settle();
        Assert.Equal([7], chart.OrdersAboveLimit);
        Assert.Equal("Total distortion 50.2 %, above the limit of 48.0 %. Above their limit: order 7, 30.0 %", ReadOut(chart));
        chart.Reference = 60;
        Assert.Equal("Total distortion 16.7 %. No order above its limit", chart.Description);
        Press(chart, Key.Right);
        Assert.Equal(2, chart.Pointed);
        PointAt(chart, chart.Plot.Right - 1, 100);
        Assert.Equal(7, chart.Pointed);
        chart.Amplitudes = [20, 1];
        Wpf.Settle(); // the order pointed at is gone
        chart.Amplitudes = [.. Enumerable.Range(1, 50).Select(n => 10.0 / n)];
        TrySizes(window, chart);
        (chart.Reference, chart.Amplitudes) = (double.NaN, [0, 1]);
        Wpf.Settle();
        Assert.Equal("No data", chart.Description);
    });

    // ---- Moist air ----

    [Theory] // from CoolProp 8.1.0
    [InlineData(20, 50, 1.01325, 7.2937, 38.62, 9.27, 13.78, 0.83986)]
    [InlineData(32, 40, 1.01325, 11.9635, 62.81, 16.72, 21.60, 0.88081)]
    [InlineData(-10, 80, 1.01325, 1.2843, -6.87, -12.49, -10.65, 0.74646)]
    [InlineData(45, 90, 1.01325, 58.2617, 195.72, 42.97, 43.22, 0.98517)]
    [InlineData(25, 60, 0.8, 15.2024, 63.91, 16.70, 19.06, 1.09557)]
    [InlineData(5, 95, 1.01325, 5.1512, 17.95, 4.27, 4.65, 0.79405)]
    public void Moist_air_agrees_with_real_gas_data(double temperature, double humidity, double pressure, double water, double enthalpy, double dewPoint, double wetBulb, double volume)
    {
        var air = MoistAir.FromHumidity(temperature, humidity, pressure);
        Assert.InRange(air.Water, water * 0.99, water * 1.01);
        Assert.InRange(air.Enthalpy, enthalpy - Math.Max(0.3, enthalpy * 0.01), enthalpy + Math.Max(0.3, enthalpy * 0.01));
        Assert.InRange(air.DewPoint, dewPoint - 0.05, dewPoint + 0.05);
        Assert.InRange(air.WetBulb, wetBulb - 0.1, wetBulb + 0.1);
        Assert.InRange(air.Volume, volume * 0.998, volume * 1.002);
        // And back again.
        Assert.Equal(humidity, air.Humidity, 6);
        Assert.Equal(humidity, MoistAir.FromWater(temperature, air.Water, pressure).Humidity, 6);
        Assert.Equal(humidity, MoistAir.FromWetBulb(temperature, air.WetBulb, pressure).Humidity, 4);
    }

    [Fact]
    public void Moist_air_mixes_and_knows_its_limits()
    {
        MoistAir warm = MoistAir.FromHumidity(30, 50), cold = MoistAir.FromHumidity(10, 50);
        var mixed = MoistAir.Mix(warm, 1, cold, 3)!;
        Assert.Equal((warm.Water + 3 * cold.Water) / 4, mixed.Water, 9);
        Assert.Equal((warm.Enthalpy + 3 * cold.Enthalpy) / 4, mixed.Enthalpy, 9);
        Assert.InRange(mixed.Temperature, 14.9, 15.1);
        Assert.Equal(warm.Temperature, MoistAir.Mix(warm, 1, cold, 0)!.Temperature, 9);
        Assert.Null(MoistAir.Mix(MoistAir.FromHumidity(30, 100), 1, MoistAir.FromHumidity(-10, 100), 1)); // fog
        Assert.Throws<ArgumentException>(() => MoistAir.Mix(warm, 0, cold, 0));
        Assert.Throws<ArgumentException>(() => MoistAir.Mix(warm, 1, MoistAir.FromHumidity(10, 50, 0.9), 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MoistAir.FromHumidity(20, 101));
        Assert.Throws<ArgumentOutOfRangeException>(() => MoistAir.FromWater(0, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => MoistAir.FromWetBulb(20, 21));
        Assert.Throws<ArgumentOutOfRangeException>(() => MoistAir.FromWetBulb(40, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => MoistAir.FromHumidity(double.NaN, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => MoistAir.FromHumidity(85, 10, 0.5));
        var dry = MoistAir.FromHumidity(20, 0);
        Assert.Equal((0, 0), (dry.Water, dry.Humidity));
        Assert.True(double.IsNaN(dry.DewPoint));
        Assert.InRange(dry.WetBulb, 5, 7);
        Assert.Equal(100, MoistAir.FromHumidity(20, 100).Humidity, 9);
        Assert.Equal(20, MoistAir.FromHumidity(20, 100).WetBulb, 3);
        Assert.InRange(MoistAir.PressureAt(1500), 0.845, 0.846);
        // Ice and water meet at 0 °C.
        Assert.Equal(MoistAir.SaturationPressure(-1e-9), MoistAir.SaturationPressure(0), 6);
    }

    [Fact]
    public void The_psychrometric_chart_shows_the_way_of_the_air() => Wpf.Run(window =>
    {
        var chart = Show(window, new UiPsychrometricChart());
        Assert.Equal("No points", chart.Description);
        chart.Points.Add(new AirPoint("Outside", MoistAir.FromHumidity(32, 40)));
        chart.Points.Add(new AirPoint("Supply", MoistAir.FromHumidity(14, 90)));
        Wpf.Settle();
        Assert.Equal("Outside 32.0 °C 40 %, Supply 14.0 °C 90 %", ReadOut(chart));
        Press(chart, Key.Right);
        Press(chart, Key.Right);
        Assert.Equal(14, chart.Pointed!.Value.Temperature);
        PointAt(chart, chart.X(32) + 3, chart.Y(chart.Points[0].Air.Water) + 3); // near enough
        Assert.Equal(32, chart.Pointed!.Value.Temperature);
        PointAt(chart, chart.X(0), chart.Plot.Top + 5); // more water than fits
        Assert.Equal(0, chart.Pointed!.Value.Temperature, 6);
        Wpf.Settle();
        chart.Points.RemoveAt(0);
        Assert.Null(chart.Pointed);
        chart.Points.Add(new AirPoint("Hot", MoistAir.FromHumidity(80, 90)));
        TrySizes(window, chart);
        (chart.TemperatureMinimum, chart.TemperatureMaximum, chart.Pressure) = (20, 300, 0.5);
        TrySizes(window, chart);
        PointAt(chart, chart.Plot.Right, 100);
        Wpf.Settle();
        chart.TemperatureMaximum = 20;
        Wpf.Settle();
    });

    // ---- The counter and the position ----

    [Fact]
    public void The_run_counter_knows_when_service_is_due() => Wpf.Run(window =>
    {
        var counter = Show(window, new UiRunCounter());
        Assert.Equal("No signal", ReadOut(counter));
        (counter.Hours, counter.Starts) = (7680.9, 4182);
        Assert.Equal("7,680 h, 4,182 starts", ReadOut(counter));
        (counter.LastService, counter.ServiceInterval) = (6000, 2000);
        Assert.Equal((Tone.Success, "Service in 319 h"), (counter.Tone, counter.ServiceText));
        counter.Hours = 7800;
        Assert.Equal(Tone.Warning, counter.Tone);
        counter.WarnBefore = 100;
        Assert.Equal(Tone.Success, counter.Tone);
        counter.Hours = 8000;
        Assert.Equal((Tone.Danger, "Service due"), (counter.Tone, counter.ServiceText));
        counter.Hours = 8112;
        Assert.Equal("8,112 h, 4,182 starts, service overdue by 112 h", ReadOut(counter));
        TrySizes(window, counter);
        counter.LastService = 8112;
        Assert.Equal(2000, counter.HoursLeft);
        counter.ServiceInterval = 0;
        Assert.Equal((Tone.Neutral, ""), (counter.Tone, counter.ServiceText));
    });

    [Fact]
    public void A_position_that_does_not_follow_is_found() => Wpf.Run(window =>
    {
        var valve = Show(window, new UiPositionIndicator { ResponseTime = TimeSpan.FromMilliseconds(600) });
        var states = new List<PositionState>();
        valve.StateChanged += (_, _) => states.Add(valve.State);
        Assert.Equal("No signal", ReadOut(valve));
        valve.Position = 40;
        Assert.Equal("40 % open, No command known", ReadOut(valve));
        valve.Command = 42;
        Assert.Equal("40 % open, In place", ReadOut(valve));
        valve.Command = 65;
        Assert.Equal("40 % open, Opening, command 65 %", ReadOut(valve));
        // It moves on slowly, longer than the time. Each step has room for a busy computer.
        for (var position = 42; position <= 50; position += 2) { Wait(150); valve.Position = position; }
        Assert.Equal(PositionState.Moving, valve.State);
        // Then it stops. A command that changes all the time does not hide that.
        for (var i = 0; i < 14; i++) { Wait(50); valve.Command = 70 + i % 2 * 5; }
        Assert.Equal(PositionState.Stuck, valve.State);
        Assert.Equal("50 % open, Does not follow, command 75 %", ReadOut(valve));
        valve.Position = 52;
        Assert.Equal(PositionState.Moving, valve.State);
        valve.Position = 75;
        Assert.Equal([PositionState.InPlace, PositionState.Moving, PositionState.Stuck, PositionState.Moving, PositionState.InPlace], states);
        (valve.Command, valve.Position) = (0, 0);
        Assert.Equal("0 % open, Closed", ReadOut(valve));
        valve.Position = double.NaN;
        Assert.Equal(PositionState.Unknown, valve.State);
        TrySizes(window, valve);
        (valve.Kind, valve.Position, valve.Command) = (ActuatorKind.Damper, 130, -20);
        TrySizes(window, valve);

        static void Wait(int milliseconds)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(milliseconds), DispatcherPriority.Background, (_, _) => frame.Continue = false, Dispatcher.CurrentDispatcher);
            Dispatcher.PushFrame(frame);
            timer.Stop();
        }
    });
}
