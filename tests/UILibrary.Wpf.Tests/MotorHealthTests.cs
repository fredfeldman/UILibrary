using System.Windows;
using System.Windows.Input;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Wpf.Tests;

public class MotorHealthTests
{
    private static readonly DateTime Start = new(2026, 3, 1, 8, 0, 0);

    private static T Show<T>(Window window, T control, double width = 640, double height = 460) where T : FrameworkElement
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

    // ---- Thermal load ----

    private static MotorThermalModel Model() => new(20, TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(30)) { Overload = 1, StartingCurrent = 120, StartTime = TimeSpan.FromSeconds(5), MaximumStarts = 2 };

    [Fact]
    public void A_motor_warms_up_and_cools_down_slower()
    {
        var model = Model();
        model.Add(Start, 20);
        model.Add(Start.AddMinutes(10), 20);
        Assert.Equal(100 * (1 - Math.Exp(-1)), model.Level, 6); // after one time constant
        model.Add(Start.AddMinutes(200), 0);
        Assert.Equal(100, model.Level, 3);
        model.Add(Start.AddMinutes(230), 0);
        Assert.Equal(100 * Math.Exp(-1), model.Level, 3);
        Assert.False(model.IsRunning);
    }

    [Fact]
    public void How_often_it_reads_makes_no_difference()
    {
        var (few, many) = (Model(), Model());
        few.Add(Start, 30);
        few.Add(Start.AddMinutes(4), 30);
        for (var i = 0; i <= 240; i++) many.Add(Start.AddSeconds(i), 30);
        Assert.Equal(few.Level, many.Level, 6);
    }

    [Fact]
    public void The_time_to_a_trip_is_when_it_gets_to_the_end()
    {
        var model = Model();
        // From cold at twice the current: 10 min × ln(4 / 3).
        Assert.Equal(10 * Math.Log(4 / 3.0), model.TimeToTrip(40)!.Value.TotalMinutes, 6);
        Assert.Null(model.TimeToTrip(20));
        model.Add(Start, 15);
        model.Add(Start.AddHours(5), 40);
        var warm = model.TripsIn!.Value;
        Assert.True(warm < TimeSpan.FromMinutes(2)); // sooner than from cold
        Assert.Equal(100, model.LevelAfter(warm, 40), 3);
        model.Add(Start.AddHours(5) + warm, 40);
        Assert.Equal(100, model.Level, 3);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(20)]
    public void A_trip_class_gives_its_time_at_its_current(double seconds)
    {
        var model = MotorThermalModel.FromTripTime(16, seconds);
        Assert.Equal(seconds, model.TimeToTrip(16 * 7.2)!.Value.TotalSeconds, 3);
        Assert.Null(model.TimeToTrip(16 * 1.05));
        Assert.NotNull(model.TimeToTrip(16 * 1.2));
        Assert.Equal(3, model.CoolingTime / model.HeatingTime, 6);
    }

    [Fact]
    public void A_warm_motor_has_to_wait_before_the_next_start()
    {
        var model = Model();
        // The start itself adds about 29 %.
        Assert.InRange(model.HighestLevelToStart, 69, 72);
        model.Add(Start, 20);
        model.Add(Start.AddHours(3), 0);
        var wait = model.CanStartIn!.Value;
        Assert.Equal(model.HighestLevelToStart, model.LevelAfter(wait, 0), 3);
        Assert.Contains(model.Check(), f => f.Text.StartsWith("Too warm to start"));
        model.Add(Start.AddHours(3) + wait + TimeSpan.FromSeconds(1), 0);
        Assert.Equal(TimeSpan.Zero, model.CanStartIn);
        Assert.Empty(model.Check());

        var weak = new MotorThermalModel(20, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(3)) { StartingCurrent = 140, StartTime = TimeSpan.FromSeconds(20) };
        Assert.Null(weak.CanStartIn);
        Assert.Contains(weak.Check(), f => f is { Tone: Tone.Danger, Text: "Such a start trips even when the motor is cold" });
        Assert.Null(new MotorThermalModel(20, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(3)).CanStartIn);
    }

    [Fact]
    public void Starts_of_the_last_hour_are_counted()
    {
        var model = Model();
        model.Add(Start, 10); // runs already
        for (var i = 1; i <= 3; i++)
        {
            model.Add(Start.AddMinutes(i * 10), 0);
            model.Add(Start.AddMinutes(i * 10 + 5), 10);
        }
        Assert.Equal(3, model.StartsInHour);
        Assert.Contains(model.Check(), f => f.Text == "3 starts in the last hour, and 2 are allowed");
        model.Add(Start.AddMinutes(80), 10);
        Assert.Equal(2, model.StartsInHour); // those of minute 25 and 35
    }

    [Fact]
    public void Without_a_signal_it_goes_on_with_the_last_current()
    {
        var model = Model();
        model.Add(Start, 20);
        model.Add(Start.AddMinutes(5), double.NaN);
        model.Add(Start.AddMinutes(10), double.NaN);
        Assert.Equal(100 * (1 - Math.Exp(-1)), model.Level, 6);
        Assert.False(model.HasSignal);
        Assert.Equal("No current. The last one is used", Assert.Single(model.Check()).Text);
    }

    [Fact]
    public void A_model_refuses_nonsense_and_forgets_what_is_old()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MotorThermalModel(0, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MotorThermalModel(1, TimeSpan.Zero, TimeSpan.FromMinutes(1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => MotorThermalModel.FromTripTime(1, 0));
        var model = Model();
        model.Add(Start, 10);
        Assert.Throws<ArgumentException>(() => model.Add(Start.AddSeconds(-1), 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => model.SetLevel(-1));
        for (var i = 1; i < 600; i++) model.Add(Start.AddMinutes(i), 10);
        Assert.InRange(model.History.Count, 120, 140);
        model.SetLevel(55);
        Assert.Equal(55, model.Level, 6);
    }

    [Fact]
    public void The_load_is_shown_with_its_future() => Wpf.Run(window =>
    {
        var view = Show(window, new UiThermalLoad { Label = "M1" });
        Assert.Equal("No data", view.Description);
        var model = Model();
        view.Model = model;
        model.Add(Start, 26);
        model.Add(Start.AddMinutes(3), 26);
        Wpf.Settle();
        Assert.StartsWith("44 % of the way to a trip, Current 26 A, 130 %", view.Description);
        Assert.Contains("if the current stays", Assert.Single(view.Findings).Text);
        Assert.False(view.Plot.IsEmpty);
        Press(view, Key.Right);
        Assert.Equal(1, view.Pointed!.Value, 6);
        Press(view, Key.Left);
        Press(view, Key.Left);
        Assert.Equal(-1, view.Pointed!.Value, 6);
        view.Height = 60; // too low for a chart, but no error
        Wpf.Settle();
    });

    // ---- Starts ----

    private static readonly TripCurve Curve = new("F1", [new(12, 100), new(60, 10)]);

    /// <summary>A start each hour, with a reading every tenth of a second.</summary>
    private static void Add(MotorStartLog log, double seconds, double highest = 60, double after = 9, double calm = 3)
    {
        var at = Start.AddHours(log.Starts.Count);
        log.Add(at.AddSeconds(-1), 0);
        log.AddRange(Enumerable.Range(0, (int)Math.Round((seconds + calm) * 10) + 1).Select(i => new TrendPoint(at.AddSeconds(i / 10.0), i / 10.0 < seconds ? highest : after)));
        log.Add(at.AddMinutes(30), 0);
    }

    [Fact]
    public void Readings_become_starts()
    {
        var log = new MotorStartLog(10);
        Add(log, 4);
        Add(log, 2, after: 0);
        var (good, stopped) = (log.Starts[0], log.Starts[1]);
        Assert.Equal((MotorStartResult.Running, 60, Start), (good.Result, good.Highest, good.Start));
        Assert.Equal(4, good.RunUpTime.TotalSeconds, 3);
        Assert.InRange(good.Readings[^1].Seconds, 5, 7.1); // and a little more
        Assert.Equal(MotorStartResult.Stopped, stopped.Result);
        Assert.Equal(2, stopped.RunUpTime.TotalSeconds, 3);
        Assert.Equal("Switched off after 2.0 s, before it ran", Assert.Single(log.Check()).Text);
    }

    [Fact]
    public void One_that_ran_before_is_no_start_and_a_short_dip_is_no_end()
    {
        var log = new MotorStartLog(10);
        log.Add(Start, 9);
        log.Add(Start.AddSeconds(1), 9);
        Assert.Empty(log.Starts);
        log.Add(Start.AddSeconds(2), 0);
        // Star, a dip while it is switched over, and delta.
        log.AddRange(Enumerable.Range(0, 80).Select(i => new TrendPoint(Start.AddSeconds(10 + i / 10.0), i is >= 30 and < 33 ? 5 : i < 50 ? 25 : 9)));
        Assert.Equal(5, Assert.Single(log.Starts).RunUpTime.TotalSeconds, 3);
    }

    [Fact]
    public void One_that_never_gets_there_has_stalled()
    {
        var log = new MotorStartLog(10) { LongestStart = TimeSpan.FromSeconds(8) };
        Add(log, 20);
        Assert.Equal(MotorStartResult.Stalled, Assert.Single(log.Starts).Result);
        Assert.Contains("did not go down", Assert.Single(log.Check()).Text);
    }

    [Fact]
    public void A_start_uses_a_part_of_the_time_to_trip()
    {
        var log = new MotorStartLog(10) { Protection = Curve };
        Add(log, 5);
        // 5 of the 10 seconds at 60 A, and the last step half way down.
        Assert.InRange(log.Starts[0].UsedOf(Curve), 49, 50.5);
        Assert.Empty(log.Check());
        Add(log, 9);
        Assert.StartsWith("The start uses 89 %", Assert.Single(log.Check(), f => f.Tone == Tone.Warning).Text);
        // Above the end of the curve it counts as at its end.
        Add(log, 5, highest: 90);
        Assert.InRange(log.Starts[2].UsedOf(Curve), 49, 51);
    }

    [Fact]
    public void A_start_is_compared_with_the_ones_before()
    {
        var log = new MotorStartLog(10);
        for (var i = 0; i < 4; i++) Add(log, 3);
        Assert.Empty(log.Check());
        Add(log, 5, 80);
        var found = log.Check();
        Assert.Contains(found, f => f.Text.StartsWith("Took 5.0 s to start, and 3.0 s is usual"));
        Assert.Contains(found, f => f.Text == "The current got up to 80 A, and 60 A is usual");
        Add(log, 3);
        Assert.Empty(log.Check());
    }

    [Fact]
    public void Old_starts_go_and_nonsense_does_not_come_in()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MotorStartLog(double.NaN));
        var log = new MotorStartLog(10) { Capacity = 1 };
        log.Add(Start, 0);
        log.Add(Start.AddSeconds(1), double.NaN);
        Assert.Throws<ArgumentException>(() => log.Add(Start.AddSeconds(-1), 0));
        log.Add(Start.AddSeconds(1), 50);
        log.Add(Start.AddSeconds(2), 0);
        log.Add(Start.AddSeconds(3), 40);
        Assert.Equal(40, Assert.Single(log.Starts).Highest);
    }

    [Fact]
    public void Another_start_can_be_looked_at() => Wpf.Run(window =>
    {
        var view = Show(window, new UiMotorStart { Label = "Fan" });
        Assert.Equal("No starts yet", view.Description);
        var log = new MotorStartLog(10) { Protection = Curve };
        for (var i = 0; i < 4; i++) Add(log, 3 + i * 0.1);
        view.Log = log;
        Wpf.Settle();
        Assert.Contains("Time to start 3.3 s, Highest 60 A, 6.0 × rated, Of the time to trip", view.Description);
        Assert.Equal(4, view.Columns.Count);
        Press(view, Key.PageUp);
        Assert.Same(log.Starts[2], view.Selected);
        view.Choose(view.Columns[0].Place.TopLeft + new Vector(2, 2));
        Wpf.Settle();
        Assert.Same(log.Starts[0], view.Shown);
        view.Choose(view.Columns[3].Place.TopLeft + new Vector(2, 2));
        Assert.Null(view.Selected);
        Add(log, 4); // the last one follows
        Assert.Same(log.Starts[4], view.Shown);
        Press(view, Key.Right);
        Assert.True(view.Pointed > 0);
        view.Height = 70;
        Wpf.Settle();
    });

    // ---- Vibration ----

    private static readonly VibrationZones Zones = VibrationZones.Of(MachineSize.Medium, false);

    private static VibrationTrend Trend(int days, Func<int, double> value)
    {
        var trend = new VibrationTrend("Pump", Zones);
        trend.AddRange(Enumerable.Range(0, days).Select(d => new TrendPoint(Start.AddDays(d), value(d))));
        return trend;
    }

    [Fact]
    public void The_zones_are_those_of_the_machine()
    {
        Assert.Equal(new(1.4, 2.8, 4.5), Zones);
        Assert.Equal(new(2.3, 4.5, 7.1), VibrationZones.Of(MachineSize.Medium, true));
        Assert.Equal(new(2.3, 4.5, 7.1), VibrationZones.Of(MachineSize.Large, false));
        Assert.Equal(new(3.5, 7.1, 11), VibrationZones.Of(MachineSize.Large, true));
        Assert.Equal("ABBCD", string.Concat(new[] { 1.4, 1.5, 2.8, 4.5, 4.6 }.Select(Zones.ZoneOf)));
        Assert.Throws<ArgumentException>(() => new VibrationTrend("x", new(2, 1, 3)));
    }

    [Fact]
    public void A_line_says_when_the_next_zone_comes()
    {
        var trend = Trend(31, d => 1 + d * 0.05); // 2.5 mm/s at the end
        var line = trend.Line!.Value;
        Assert.Equal((2.5, 0.05), (Math.Round(line.Value, 6), Math.Round(line.PerDay, 6)));
        Assert.Equal(6, (trend.Reaches(2.8)!.Value - Start.AddDays(30)).TotalDays, 3);
        Assert.Null(trend.Reaches(2)); // there already
        Assert.Null(trend.Reaches(40)); // too far
        var found = trend.Check();
        Assert.Contains(found, f => f is { Tone: Tone.Warning, Text: "Changed from 1.1 mm/s to 2.5 mm/s. Find out why, also when the zone is good" });
        Assert.Contains(found, f => f.Text == "Gets to 2.8 mm/s around 4/6/2026 if it goes on like this");
        Assert.Contains(trend.Check(ChartUnits.UnitedStates), f => f.Text.StartsWith("Gets to 0.11 in/s"));
    }

    [Fact]
    public void Spread_values_have_no_direction()
    {
        Assert.Null(Trend(30, d => 1 + d % 2 * 0.3).Line);
        Assert.Null(Trend(30, _ => 1).Line);
        Assert.Null(Trend(5, d => 1 + d * 0.1).Line);
        Assert.Empty(Trend(30, d => 1 + d % 2 * 0.3).Check());
    }

    [Fact]
    public void After_a_repair_it_begins_anew()
    {
        var trend = Trend(40, d => d < 30 ? 1 + d * 0.1 : 1.2);
        trend.AddRepair(Start.AddDays(29.5), "New bearing");
        Assert.Equal(1.2, trend.Baseline);
        Assert.Null(trend.Line);
        Assert.Empty(trend.Check());
        trend.AddRepair(Start.AddDays(10), "Aligned"); // sorts itself
        Assert.Equal(["Aligned", "New bearing"], trend.Repairs.Select(r => r.Text));
        Assert.Equal(1.2, trend.Baseline);
    }

    [Fact]
    public void Strong_vibration_is_told_first()
    {
        Assert.Equal("So strong that the machine takes damage", Assert.Single(Trend(10, _ => 5).Check()).Text);
        Assert.Equal((Tone.Warning, "Too strong to run on for long. Plan a repair"), Trend(10, _ => 3).Check().Select(f => (f.Tone, f.Text)).Single());
        var trend = Trend(1, _ => 1);
        trend.Add(Start.AddDays(1), double.NaN);
        Assert.Single(trend.Values);
        Assert.Throws<ArgumentException>(() => trend.Add(Start.AddDays(-1), 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => trend.Add(Start.AddDays(2), -1));
    }

    [Fact]
    public void The_trend_is_shown_in_both_units() => Wpf.Run(window =>
    {
        var view = Show(window, new UiVibrationTrend());
        Assert.Equal("No data", view.Description);
        view.Trend = Trend(31, d => 1 + d * 0.05);
        Wpf.Settle();
        Assert.StartsWith("2.5 mm/s, Zone B, good to run. Changed", view.Description);
        view.Units = ChartUnits.UnitedStates;
        Wpf.Settle();
        Assert.StartsWith("0.10 in/s", view.Description);
        Press(view, Key.Right);
        Assert.Equal(30, view.Pointed);
        Press(view, Key.Left);
        Assert.Equal(29, view.Pointed);
        view.Trend.AddRepair(Start.AddDays(31), "New");
        view.Trend.Add(Start.AddDays(32), 1);
        Wpf.Settle();
        Assert.StartsWith("0.04 in/s, Zone A, like new", view.Description);
        view.Height = 50;
        Wpf.Settle();
    });

    [Fact]
    public void Motors_do_not_keep_their_controls() => Wpf.Run(_ =>
    {
        var (model, log, trend) = (Model(), new MotorStartLog(10), Trend(3, _ => 1));
        WeakReference[] gone = [Make(() => new UiThermalLoad { Model = model }), Make(() => new UiMotorStart { Log = log }), Make(() => new UiVibrationTrend { Trend = trend })];
        for (var i = 0; i < 3; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); }
        Assert.DoesNotContain(gone, g => g.IsAlive);
        GC.KeepAlive((model, log, trend));

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static WeakReference Make(Func<object> create) => new(create());
    });
}
