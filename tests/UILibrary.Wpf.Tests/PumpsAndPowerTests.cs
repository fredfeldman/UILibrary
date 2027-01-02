using System.Windows;
using System.Windows.Input;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Wpf.Tests;

public class PumpsAndPowerTests
{
    private static readonly DateTime Start = new(2026, 3, 10, 8, 0, 0);

    private static T Show<T>(Window window, T control, double width = 640, double height = 420) where T : FrameworkElement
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

    private sealed class HandClock : TimeProvider
    {
        private long _ticks;
        public void GoOn(double minutes) => _ticks += TimeSpan.FromMinutes(minutes).Ticks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => _ticks;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        public override DateTimeOffset GetUtcNow() => new(Start.AddTicks(_ticks), TimeSpan.Zero);
    }

    // ---- Pump ----

    // The head is 30 - flow² / 100, and the efficiency is best at 30.
    private static PumpCurve Parabola(bool hasMore = true) => new("P1", Enumerable.Range(0, 11).Select(i => i * 5.0).Select(q => new PumpPoint(q, 30 - q * q / 100)
        { Efficiency = hasMore ? 0.8 - (q - 30) * (q - 30) / 2000 : double.NaN, Power = hasMore ? 1 + q / 50 : double.NaN, NpshRequired = hasMore ? 1 + q * q / 500 : double.NaN }));

    [Fact]
    public void The_curve_goes_through_its_points_and_close_to_the_truth_between()
    {
        var pump = Parabola();
        foreach (var point in pump.Points) Assert.Equal(point.Head, pump.At(point.Flow)!.Head, 9);
        for (var q = 0.5; q < 50; q += 0.7) Assert.Equal(30 - q * q / 100, pump.At(q)!.Head, 0.05);
        Assert.Null(pump.At(-0.1));
        Assert.Null(pump.At(50.1));
        Assert.Equal((30, 50), (pump.BestFlow, pump.LargestFlow));
        Assert.True(double.IsNaN(Parabola(false).BestFlow));
        Assert.True(double.IsNaN(Parabola(false).At(20)!.Power));
    }

    [Fact]
    public void The_curve_does_not_swing_between_points()
    {
        var pump = new PumpCurve("P", [new(0, 20), new(10, 20), new(11, 5), new(30, 4.9)]);
        var heads = Enumerable.Range(0, 301).Select(i => pump.At(i / 10.0)!.Head).ToArray();
        Assert.All(heads.Zip(heads.Skip(1)), p => Assert.True(p.Second <= p.First + 1e-9));
        Assert.InRange(heads.Min(), 4.9 - 1e-9, 4.9 + 1e-9);
    }

    [Fact]
    public void The_speed_follows_the_affinity_laws()
    {
        var half = Parabola().AtSpeed(0.5);
        var point = half.At(15)!; // was 30
        Assert.Equal((21.0 / 4, 1.6 / 8, 0.8), (Math.Round(point.Head, 9), Math.Round(point.Power, 9), Math.Round(point.Efficiency, 9)));
        Assert.Equal(15, half.BestFlow);
    }

    [Fact]
    public void Pumps_add_up_side_by_side_and_one_after_the_other()
    {
        Assert.Equal((60.0, 21.0, 3.2), Parabola().InParallel(2).At(60) is { } p ? (p.Flow, Math.Round(p.Head, 9), Math.Round(p.Power, 9)) : default);
        Assert.Equal((30.0, 42.0, 3.2), Parabola().InSeries(2).At(30) is { } s ? (s.Flow, Math.Round(s.Head, 9), Math.Round(s.Power, 9)) : default);
        Assert.Equal("2 × P1", Parabola().InParallel(2).Name);
    }

    [Fact]
    public void The_pump_works_where_the_curves_meet()
    {
        var at = Parabola().WorkingPoint(new SystemCurve(5, 30, 21))!;
        Assert.Equal((30, 21), (Math.Round(at.Flow, 6), Math.Round(at.Head, 6)));
        Assert.Null(Parabola().WorkingPoint(new SystemCurve(31, 30, 40))); // the pump cannot lift that high
        Assert.Null(Parabola().WorkingPoint(new SystemCurve(0, 100, 1))); // beyond the end of the curve
    }

    [Fact]
    public void Of_two_meeting_points_the_steady_one_counts()
    {
        // The head rises first, so that a flat system curve meets it twice.
        var pump = new PumpCurve("P", [new(0, 10), new(10, 14), new(20, 10), new(30, 2)]);
        Assert.InRange(pump.WorkingPoint(new SystemCurve(11, 20, 11.5))!.Flow, 15, 20);
    }

    [Fact]
    public void Wrong_curves_are_refused()
    {
        Assert.Throws<ArgumentException>(() => new PumpCurve("P", [new(0, 10)]));
        Assert.Throws<ArgumentException>(() => new PumpCurve("P", [new(5, 10), new(5, 9)]));
        Assert.Throws<ArgumentException>(() => new PumpCurve("P", [new(-1, 10), new(5, 9)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Parabola().AtSpeed(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SystemCurve(5, 10, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SystemCurve(5, 0, 6));
    }

    [Fact]
    public void Lifting_water_takes_the_known_power() => Assert.Equal(2.724, PumpCurve.HydraulicPower(100, 10), 0.001);

    [Fact]
    public void The_pump_chart_says_where_the_pump_works() => Wpf.Run(window =>
    {
        var chart = Show(window, new UiPumpCurve { Label = "Pump", Pump = Parabola(), Pipes = new SystemCurve(5, 30, 21), OtherSpeeds = [0.6, 0.8] });
        Assert.Equal("P1, 30 m³/h, 21 m, Efficiency 80 %, Pump power 1.6 kW", chart.Description);
        Assert.Empty(chart.Findings);
        Assert.False(chart.DetailPlot.IsEmpty);
        Assert.True(chart.DetailPlot.Top > chart.Plot.Bottom);
        Press(chart, Key.Right);
        Assert.Equal(30, chart.Pointed!.Value, 6);

        chart.Flow = 12;
        Assert.Equal("Flow below the preferred range: 40 % of the best", Assert.Single(chart.Findings).Text);
        chart.Flow = 48;
        Assert.StartsWith("Flow above the preferred range", Assert.Single(chart.Findings).Text);
        (chart.Flow, chart.Head) = (30, 16.8);
        Assert.Equal("Head 20 % below the curve", Assert.Single(chart.Findings).Text);
        (chart.Head, chart.NpshAvailable) = (21, 2);
        Assert.Equal((Tone.Danger, "NPSH too low: 2 m, and the pump needs 2.8 m"), (Assert.Single(chart.Findings).Tone, chart.Findings[0].Text));
        chart.NpshAvailable = double.NaN;
        chart.Flow = 60;
        Assert.Equal("The working point is not on the curve", Assert.Single(chart.Findings).Text);
        Wpf.Settle();
        chart.Speed = 0;
        Wpf.Settle();
        Assert.Equal("P1: Stands still", chart.Description);
        chart.Speed = double.NaN;
        Assert.Equal("P1: No signal", chart.Description);
        chart.Pump = null;
        Wpf.Settle();
        Assert.Equal("No data", chart.Description);
    });

    [Fact]
    public void The_small_chart_needs_its_points() => Wpf.Run(window =>
    {
        var chart = Show(window, new UiPumpCurve { Pump = Parabola(false), Flow = 10 });
        Assert.True(chart.DetailPlot.IsEmpty);
        Assert.False(chart.Plot.IsEmpty);
        chart.Pump = Parabola();
        foreach (var detail in Enum.GetValues<PumpDetail>())
        {
            chart.Detail = detail;
            Wpf.Settle();
            Assert.Equal(detail == PumpDetail.None, chart.DetailPlot.IsEmpty);
        }
    });

    // ---- Program ----

    private static SetpointProgram Thaw(bool waits = false) => new("Thaw", -20,
        new ProgramSegment("Warm", TimeSpan.FromMinutes(30), 10) { WaitsForValue = waits }, new ProgramSegment("Hold", TimeSpan.FromMinutes(60)), new ProgramSegment("Cool", TimeSpan.FromMinutes(30), 2) { IsJump = true });

    [Theory]
    [InlineData(-5, -20)]
    [InlineData(0, -20)]
    [InlineData(15, -5)]
    [InlineData(30, 10)]
    [InlineData(89, 10)]
    [InlineData(90, 2)]
    [InlineData(500, 2)]
    public void The_setpoint_follows_the_program(double minutes, double value) => Assert.Equal(value, Thaw().ValueAt(TimeSpan.FromMinutes(minutes)), 9);

    [Fact]
    public void A_program_knows_its_steps()
    {
        var program = Thaw();
        Assert.Equal((120, 0, 1, 2), (program.Duration.TotalMinutes, program.SegmentAt(TimeSpan.Zero), program.SegmentAt(TimeSpan.FromMinutes(30)), program.SegmentAt(TimeSpan.FromHours(9))));
        Assert.Throws<ArgumentException>(() => new SetpointProgram("Empty", 0));
        Assert.Throws<ArgumentException>(() => new SetpointProgram("Nothing", 0, new ProgramSegment("Jump", TimeSpan.Zero, 5)));
    }

    private static void Go(ProgramRun run, HandClock clock, double minutes) { for (var i = 0.0; i < minutes; i += 0.5) { clock.GoOn(0.5); run.Update(); } }

    [Fact]
    public void A_run_goes_through_the_steps_to_the_end() => Wpf.Run(_ =>
    {
        var clock = new HandClock();
        var run = new ProgramRun(Thaw(), clock);
        Assert.Equal((ProgramState.Ready, -20), (run.State, run.Setpoint));
        run.Start();
        Go(run, clock, 15);
        Assert.Equal((-5, 0, 105), (Math.Round(run.Setpoint, 6), run.SegmentIndex, run.Remaining.TotalMinutes));
        run.Hold();
        clock.GoOn(300);
        run.Update();
        Assert.Equal((ProgramState.Held, 15), (run.State, run.Elapsed.TotalMinutes));
        run.Resume();
        Go(run, clock, 75);
        Assert.Equal((2, 2), (run.SegmentIndex, run.Setpoint));
        Go(run, clock, 40);
        Assert.Equal((ProgramState.Finished, 120, 2), (run.State, run.Elapsed.TotalMinutes, run.Setpoint));
        run.Start();
        Assert.Equal((ProgramState.Running, 0, -20), (run.State, run.SegmentIndex, run.Setpoint));
        run.Stop();
        Assert.Equal(ProgramState.Stopped, run.State);
    });

    [Fact]
    public void A_step_can_wait_for_the_value() => Wpf.Run(_ =>
    {
        var clock = new HandClock();
        var run = new ProgramRun(Thaw(waits: true), clock);
        run.Start();
        Go(run, clock, 45); // no signal
        Assert.Equal((ProgramState.Waiting, 0, 30, 10), (run.State, run.SegmentIndex, run.Elapsed.TotalMinutes, run.Setpoint));
        run.Actual = 8.5;
        Go(run, clock, 1);
        Assert.Equal(ProgramState.Waiting, run.State);
        run.Actual = 9.2;
        Go(run, clock, 1);
        Assert.Equal((ProgramState.Running, 1, 30.5), (run.State, run.SegmentIndex, run.Elapsed.TotalMinutes));

        run.Stop();
        run.Actual = double.NaN;
        run.Start();
        Go(run, clock, 31);
        Assert.Equal(ProgramState.Waiting, run.State);
        run.Skip();
        Assert.Equal((ProgramState.Running, 1), (run.State, run.SegmentIndex));
        run.Skip();
        run.Skip();
        Assert.Equal(ProgramState.Finished, run.State);
    });

    [Fact]
    public void A_held_run_that_waited_waits_again() => Wpf.Run(_ =>
    {
        var clock = new HandClock();
        var run = new ProgramRun(Thaw(waits: true), clock);
        run.Start();
        Go(run, clock, 31);
        run.Hold();
        Assert.Equal(ProgramState.Held, run.State);
        run.Resume();
        Go(run, clock, 1);
        Assert.Equal((ProgramState.Waiting, 0), (run.State, run.SegmentIndex));
        run.Stop();
    });

    [Fact]
    public void The_time_that_the_computer_slept_does_not_count() => Wpf.Run(_ =>
    {
        var clock = new HandClock();
        var run = new ProgramRun(Thaw(), clock);
        run.Start();
        Go(run, clock, 10);
        clock.GoOn(200);
        run.Update();
        Assert.Equal((ProgramState.Running, 10), (run.State, run.Elapsed.TotalMinutes));
        run.Stop();
    });

    [Fact]
    public void A_long_run_keeps_a_picture_of_its_values() => Wpf.Run(_ =>
    {
        var clock = new HandClock();
        var run = new ProgramRun(new("Long", 0, new ProgramSegment("On", TimeSpan.FromDays(10), 1)), clock) { Actual = 5 };
        run.Start();
        Go(run, clock, 6000);
        Assert.InRange(run.Trace.Count, 2000, 4001);
        Assert.Equal(TimeSpan.Zero, run.Trace[0].At);
        Assert.Equal(run.Elapsed, run.Trace[^1].At);
        Assert.All(run.Trace.Zip(run.Trace.Skip(1)), p => Assert.True(p.First.At < p.Second.At));
        run.Stop();
    });

    [Fact]
    public void The_program_chart_follows_a_run() => Wpf.Run(window =>
    {
        var clock = new HandClock();
        var run = new ProgramRun(Thaw(waits: true), clock);
        var chart = Show(window, new UiSetpointProgram { Clock = clock, Run = run, Unit = "°C" });
        Assert.Equal("Thaw: Ready, takes 2:00 h", chart.Description);
        run.Start();
        run.Actual = -18;
        Go(run, clock, 15);
        Wpf.Settle();
        Assert.Equal("Thaw: Warm, step 1 of 3. 1:45 h left, ends at 10:00 AM or later. Setpoint -5 °C, Actual -18 °C", chart.Description);
        Go(run, clock, 20);
        Assert.StartsWith("Thaw: Warm, step 1 of 3. Waits for 10 °C.", chart.Description);
        run.Skip();
        Assert.Contains("Hold, step 2 of 3. 1:30 h left, ends at 10:05 AM.", chart.Description);
        run.Hold();
        Assert.Contains("Held, 1:30 h left", chart.Description);
        Wpf.Settle();
        Press(chart, Key.Right);
        Assert.Equal(30, chart.Pointed!.Value.TotalMinutes, 6);
        run.Stop();
        Assert.StartsWith("Thaw: Stopped after 30:00 min", chart.Description);
    });

    [Fact]
    public void The_program_chart_shows_the_place_of_a_controller() => Wpf.Run(window =>
    {
        var chart = Show(window, new UiSetpointProgram { Program = Thaw(), Elapsed = TimeSpan.FromMinutes(45), Actual = 9.5 });
        Assert.Contains("Hold, step 2 of 3", chart.Description);
        Assert.EndsWith("Setpoint 10, Actual 9.5", chart.Description);
        chart.Elapsed = TimeSpan.FromHours(3);
        Assert.Contains("Finished", chart.Description);
        chart.Program = null;
        Wpf.Settle();
        Assert.Equal("No data", chart.Description);
    });

    [Fact]
    public void A_run_does_not_hold_the_chart() => Wpf.Run(_ =>
    {
        var run = new ProgramRun(Thaw());
        var readings = new PowerReadings();
        var demand = new PowerDemand();
        var gone = Make();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.All(gone, g => Assert.False(g.IsAlive));
        GC.KeepAlive((run, readings, demand));

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        WeakReference[] Make() => [new(new UiSetpointProgram { Run = run }), new(new UiPowerMeter { Readings = readings, Demand = demand })];
    });

    // ---- Energy ----

    private static EnergyFlow Site() => new(new("Grid", "Panel", 80), new("Solar", "Panel", 20), new("Panel", "Cooling", 50), new("Panel", "Light", 30), new("Cooling", "Fans", 10), new("Cooling", "Compressor", 40));

    [Fact]
    public void Energy_goes_from_left_to_right()
    {
        var flow = Site();
        Assert.Equal((100, 4), (flow.Total, flow.ColumnCount));
        Assert.Equal([0, 1, 0, 2, 3, 3, 3], flow.Nodes.Select(n => n.Column)); // light is an end, so it is at the right
        Assert.Equal((100, 80, 20), (flow["Panel"]!.In, flow["Panel"]!.Out, flow["Panel"]!.Difference));
        Assert.Equal((0, 0), (flow["Grid"]!.Difference, flow["Light"]!.Difference));
    }

    [Fact]
    public void Links_are_added_up_and_circles_are_refused()
    {
        var flow = new EnergyFlow(new("a", "b", 1), new("a", "b", 2), new("a", "c", 0), new("a", "d", double.NaN));
        Assert.Equal(new EnergyLink("a", "b", 3), Assert.Single(flow.Links));
        Assert.Equal(2, flow.Nodes.Count);
        Assert.Contains("b, c", Assert.Throws<ArgumentException>(() => new EnergyFlow(new("a", "b", 1), new("b", "c", 1), new("c", "b", 1))).Message);
        Assert.Throws<ArgumentException>(() => new EnergyFlow(new EnergyLink("a", "a", 1)));
        Assert.Empty(new EnergyFlow().Nodes);
    }

    [Theory]
    [InlineData(300, 20)]
    [InlineData(40, 30)]
    public void Places_do_not_overlap_and_bands_fill_them(double height, double gap)
    {
        var random = new Random(3);
        var flow = new EnergyFlow(Enumerable.Range(0, 60).Select(_ => (From: random.Next(0, 4), To: random.Next(0, 6), Layer: random.Next(0, 3))).Select(l => new EnergyLink($"{l.Layer}.{l.From}", $"{l.Layer + 1}.{l.To}", random.Next(1, 50))));
        var layout = new EnergyFlowLayout(flow, height, gap);
        foreach (var column in flow.Nodes.GroupBy(n => n.Column))
        {
            var sorted = column.OrderBy(layout.Top).ToArray();
            Assert.All(sorted.Zip(sorted.Skip(1)), p => Assert.True(layout.Top(p.First) + layout.Height(p.First) < layout.Top(p.Second)));
            Assert.InRange(layout.Top(sorted[0]), -1e-6, height);
            Assert.InRange(layout.Top(sorted[^1]) + layout.Height(sorted[^1]), 0, height + 1e-6);
        }
        for (var i = 0; i < flow.Links.Count; i++)
        {
            var (from, to) = (flow[flow.Links[i].From]!, flow[flow.Links[i].To]!);
            var width = flow.Links[i].Value * layout.PerValue;
            Assert.InRange(layout.Bands[i].From, layout.Top(from) - 1e-6, layout.Top(from) + layout.Height(from) - width + 1e-6);
            Assert.InRange(layout.Bands[i].To, layout.Top(to) - 1e-6, layout.Top(to) + layout.Height(to) - width + 1e-6);
        }
    }

    [Fact]
    public void The_energy_chart_can_be_walked_and_selected() => Wpf.Run(window =>
    {
        var chart = Show(window, new UiEnergyFlow { Flow = Site() });
        Assert.StartsWith("Grid to Panel 80 kWh, Solar to Panel 20 kWh", chart.Description);
        Assert.Equal(7, chart.Boxes.Count);
        Press(chart, Key.Right);
        Press(chart, Key.Right);
        Assert.Equal("Panel", ((EnergyNode)chart.Pointed!).Name);
        Press(chart, Key.Enter);
        Assert.Equal("Panel", chart.SelectedName);
        for (var i = 0; i < 20; i++) Press(chart, Key.Right);
        Assert.Equal(new EnergyLink("Cooling", "Compressor", 40), chart.Pointed);
        Press(chart, Key.Enter); // only places can be selected
        Assert.Equal("Panel", chart.SelectedName);
        chart.Flow = new EnergyFlow();
        Wpf.Settle();
        Assert.Equal("No data", chart.Description);
    });

    // ---- Power ----

    private static PowerReadings Meter()
    {
        var meter = new PowerReadings();
        meter.Phases[0].Set(230, 100, 20.7, 10);
        meter.Phases[1].Set(230, 100, 20.7, 10);
        meter.Phases[2].Set(230, 100, 20.7, 10);
        return meter;
    }

    [Fact]
    public void The_phases_add_up()
    {
        var meter = Meter();
        Assert.Equal((62.1, 30, 69, 0.9), (Math.Round(meter.ActivePower, 9), meter.ReactivePower, meter.ApparentPower, Math.Round(meter.PowerFactor, 9)));
        Assert.Equal((0, 0), (meter.VoltageUnbalance, meter.CurrentUnbalance));
        meter.Phases[0].Voltage = 212; // mean 224
        Assert.Equal(12 / 224.0 * 100, meter.VoltageUnbalance, 9);
        meter.Phases[1].ActivePower = double.NaN;
        Assert.True(double.IsNaN(meter.ActivePower) && double.IsNaN(meter.PowerFactor));
        Assert.True(double.IsNaN(new PowerPhase("L1").PowerFactor));
    }

    [Fact]
    public void Readings_are_compared_with_their_limits()
    {
        var limits = new PowerLimits { NominalVoltage = 230, MaximumCurrent = 120, MinimumPowerFactor = 0.85 };
        var meter = Meter();
        Assert.Empty(meter.Check(limits));
        meter.Phases[1].Set(200, 130, 10, 5);
        Assert.Equal(["Current of L2 too high: 130 A", "Voltage of L2 too low: 200 V", "Power factor too low: 0.71"], meter.Check(limits).Select(f => f.Text));
        meter.Phases[1].Set(3, 0, 0, 0);
        Assert.Equal((Tone.Danger, "L2 has no voltage"), meter.Check(limits)[0] is var f ? (f.Tone, f.Text) : default);
        Assert.Empty(new PowerReadings().Check(limits)); // no signal is no fault of the supply
        Assert.DoesNotContain(meter.Check(new()), f => f.Text.Contains("voltage")); // without a nominal voltage it is not judged
    }

    [Fact]
    public void Demand_is_the_mean_of_whole_quarters()
    {
        var demand = new PowerDemand();
        for (var i = -7; i < 15; i++) demand.Add(Start.AddMinutes(i), 100);
        Assert.True(double.IsNaN(demand.Peak)); // it began within a quarter
        for (var i = 15; i <= 30; i++) demand.Add(Start.AddMinutes(i), i < 20 ? 90 : 30);
        Assert.Equal((50, 100, Start), (Math.Round(demand.Last, 9), Math.Round(demand.Peak, 9), demand.PeakAt));
        for (var i = 31; i <= 40; i++) demand.Add(Start.AddMinutes(i), i < 40 ? 30 : 120);
        Assert.Equal((30, 60), (Math.Round(demand.SoFar, 9), Math.Round(demand.Expected, 9)));
        demand.ResetPeak();
        Assert.True(double.IsNaN(demand.Peak));
    }

    [Fact]
    public void A_quarter_with_a_gap_does_not_count()
    {
        var demand = new PowerDemand();
        for (var i = 0; i <= 5; i++) demand.Add(Start.AddMinutes(i), 100);
        demand.Add(Start.AddMinutes(12), 100);
        demand.Add(Start.AddMinutes(13), 100);
        demand.Add(Start.AddMinutes(14), 100);
        demand.Add(Start.AddMinutes(15), 100);
        Assert.True(double.IsNaN(demand.Last));
        demand.Add(Start.AddDays(40), 10);
        demand.Add(Start.AddDays(40).AddMinutes(-1), 999); // from the past
        Assert.Equal(10, demand.Expected);
        for (var i = 1; i <= 15; i++) demand.Add(Start.AddDays(40).AddMinutes(i), double.NaN);
        Assert.True(double.IsNaN(demand.Last) && double.IsNaN(demand.Expected));
        Assert.Throws<ArgumentException>(() => new PowerDemand(TimeSpan.FromMinutes(7)));
    }

    [Fact]
    public void The_meter_says_what_is_wrong() => Wpf.Run(window =>
    {
        var readings = Meter();
        var demand = new PowerDemand();
        demand.Add(Start, 62.1);
        var meter = Show(window, new UiPowerMeter { Label = "Main", Readings = readings, Demand = demand, Limits = new() { NominalVoltage = 230, MaximumDemand = 60 } });
        Assert.Equal("62.1 kW, Power factor 0.90. The mean of this period will be too high: 62.1 kW", meter.Description);
        meter.Demand = null;
        readings.Phases[0].Set(230, 100, -70);
        Wpf.Settle();
        Assert.StartsWith("28.6 kW back to the supply", meter.Description);
        readings.Phases[0].Voltage = double.NaN;
        Assert.StartsWith("28.6 kW", meter.Description);
        readings.Phases[0].ActivePower = double.NaN;
        Wpf.Settle();
        Assert.Equal("No signal", meter.Description);
        meter.Readings = null;
        Assert.Equal("No data", meter.Description);
    });

    [Theory]
    [InlineData(10, 10)]
    [InlineData(40, 40)]
    [InlineData(120, 90)]
    [InlineData(300, 160)]
    [InlineData(1200, 60)]
    [InlineData(90, 700)]
    public void They_bear_any_size(double width, double height) => Wpf.Run(window =>
    {
        var limits = new PowerLimits { NominalVoltage = 200, VoltageTolerance = 5, MaximumCurrent = 50, MaximumDemand = 1 };
        FrameworkElement[] all =
        [
            new UiPumpCurve { Label = "Pump", Pump = Parabola(), Flow = 5, Head = 3, NpshAvailable = 0.1, OtherSpeeds = [0.5, 0, double.NaN] }, new UiSetpointProgram { Program = Thaw(), Elapsed = TimeSpan.FromMinutes(10), Actual = 1 },
            new UiEnergyFlow { Flow = Site() }, new UiPowerMeter { Label = "Main", Readings = Meter(), Limits = limits },
        ];
        foreach (var control in all) Show(window, control, width, height);
    });
}
