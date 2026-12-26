using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Threading;
using UILibrary.Data;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Instruments;
using UILibrary.Wpf.LiveData;

namespace UILibrary.Wpf.Tests;

public class PlantTests
{
    private static T Show<T>(Window window, T control, double width = 600, double height = 320) where T : FrameworkElement
    {
        (control.Width, control.Height) = (width, height);
        window.Content = control;
        Wpf.Settle();
        return control;
    }

    // ---- Capacity stages ----

    private static UiCapacityStages Pack(params CapacityStage[] stages)
    {
        var pack = new UiCapacityStages { Label = "Pack" };
        foreach (var stage in stages) pack.Stages.Add(stage);
        return pack;
    }

    [Fact]
    public void The_stages_add_up() => Wpf.Run(_ =>
    {
        CapacityStage drive = new("C1", 40) { IsRunning = true, Output = 75 }, second = new("C2", 30) { IsRunning = true }, third = new("C3", 30) { IsRunning = false };
        var pack = Pack(drive, second, third);
        pack.Requested = 65;
        Assert.Equal((60, 100, 100, false), (pack.Running, pack.Total, pack.Available, pack.IsShort));
        Assert.Equal("60 kW of 100 kW. 65 kW asked for. C1 75 %, C2 On, C3 Off", pack.Description);
        third.IsLocked = true;
        second.IsLocked = true; // it runs, so the lock is only for its next start
        Assert.Equal((70, "Locked", "On"), (pack.Available, third.StateText, second.StateText));
        drive.Fault = "Overload";
        Assert.True(pack.IsShort);
        Assert.Contains("65 kW asked for, only 30 kW available. C1 Overload", pack.Description);
        second.IsRunning = null;
        Assert.True(double.IsNaN(pack.Running));
        Assert.StartsWith("Output not known", pack.Description);
        pack.Stages.Clear();
        Assert.Equal("No stages", pack.Description);
    });

    [Fact]
    public void A_stage_needs_a_size() => Assert.All([0, -1, double.NaN], size => Assert.Throws<ArgumentOutOfRangeException>(() => new CapacityStage("C1", size)));

    [Fact]
    public void Columns_are_as_high_as_their_size_and_output() => Wpf.Run(window =>
    {
        var pack = Show(window, Pack(new CapacityStage("C1", 40) { IsRunning = true, Output = 50 }, new CapacityStage("C2", 20) { IsRunning = true }, new CapacityStage("C3", 20) { IsRunning = false }), 400, 240);
        Assert.Equal(3, pack.Bars.Count);
        Assert.Equal(pack.Bars[0].Box.Height, pack.Bars[1].Box.Height * 2, 6);
        Assert.Equal(pack.Bars[0].Fill.Height, pack.Bars[1].Fill.Height, 6);
        Assert.Equal(pack.Bars[1].Box, pack.Bars[1].Fill);
        Assert.True(pack.Bars[2].Fill.IsEmpty);
        Assert.True(double.IsNaN(pack.RequestMark));
        pack.Requested = 40;
        Wpf.Settle();
        Assert.Equal(200, pack.RequestMark, 6);
        var peer = (IValueProvider)UIElementAutomationPeer.CreatePeerForElement(pack)!;
        Assert.Contains("C2 On", peer.Value);
        foreach (var size in new[] { (30.0, 20.0), (90.0, 90.0), (9.0, 300.0) }) Show(window, pack, size.Item1, size.Item2); // too small, and still no error
    });

    // ---- Heat exchangers ----

    [Fact]
    public void The_mean_difference_of_straight_lines_is_the_logarithmic_one()
    {
        // 80 to 60 against 20 to 40: 40 K at both ends. In parallel 60 and 20 K.
        HeatStream hot = new("Hot", 80, 60), cold = new("Cold", 20, 40);
        Assert.Equal(40, new HeatExchange(hot, cold).MeanDifference, 9);
        var parallel = new HeatExchange(hot, cold, HeatFlow.Parallel);
        Assert.Equal(40 / Math.Log(3), parallel.MeanDifference, 9);
        Assert.Equal((1, 20), (parallel.Pinch.Share, parallel.Pinch.Difference));
        Assert.Equal(100 / (40 / Math.Log(3)), parallel.Conductance(100), 9);
        Assert.Equal(20 / Math.Log(2), HeatExchange.LogMean(40, 20), 9);
        Assert.Equal(20 / Math.Log(2), HeatExchange.LogMean(20, 40), 9);
        Assert.True(double.IsNaN(HeatExchange.LogMean(5, 0)));
    }

    [Fact]
    public void Corners_make_the_mean_difference_part_by_part()
    {
        // Half the heat at 10 K, and half from 10 to 30 K, with its own logarithmic mean.
        var hot = new HeatStream("Hot", [new(0, 50), new(0.5, 50), new(1, 70)]);
        Assert.Throws<ArgumentException>(() => new HeatStream("Hot", [new(0, 50), new(0.5, 50), new(0.5, 70), new(1, 70)])); // a jump
        Assert.Equal(1 / (0.5 / 10 + 0.5 / (20 / Math.Log(3))), new HeatExchange(hot, new HeatStream("Cold", 40, 40)).MeanDifference, 6);
    }

    [Fact]
    public void Temperatures_that_cross_are_not_possible()
    {
        var wrong = new HeatExchange(new HeatStream("Hot", 50, 30), new HeatStream("Cold", 20, 45), HeatFlow.Parallel);
        Assert.False(wrong.IsPossible);
        Assert.True(double.IsNaN(wrong.MeanDifference));
        Assert.True(new HeatExchange(wrong.Hot, wrong.Cold).IsPossible); // the same temperatures against each other
        Assert.False(new HeatExchange(new HeatStream("Hot", double.NaN, 30), wrong.Cold).HasSignal);
        Assert.Throws<ArgumentException>(() => new HeatStream("X", [new(0, 1), new(0.5, 2)]));
        Assert.Throws<ArgumentException>(() => new HeatStream("X", [new(0, 1), new(0.6, 2), new(0.4, 2), new(1, 2)]));
    }

    [Fact]
    public void A_condenser_is_closest_where_condensing_starts()
    {
        var r = Refrigerant.Get("R134a");
        var cycle = new RefrigerationCycle(r, r.DewPressure(-10), r.DewPressure(40), -2, 35, 65);
        var hot = HeatStream.Condensing("R134a", cycle);
        Assert.Equal((65, 35), (Math.Round(hot.Inlet, 1), Math.Round(hot.Outlet, 1)));
        var x = new HeatExchange(hot, new HeatStream("Water", 25, 35));
        // The heat until the vapor is down at 40 degrees.
        var share = (cycle.Points[1].Enthalpy - r.VaporEnthalpy(r.DewPressure(40), 40)) / (cycle.Points[1].Enthalpy - cycle.Points[2].Enthalpy);
        Assert.Equal(share, x.Pinch.Share, 3);
        Assert.Equal(40 - (35 - 10 * share), x.Pinch.Difference, 1);

        var evaporating = HeatStream.Evaporating("R134a", cycle);
        Assert.Equal((-10, -2), (Math.Round(evaporating.Inlet, 1), Math.Round(evaporating.Outlet, 1)));
        Assert.Equal(-10, evaporating.At(0.5), 1);
        Assert.False(HeatStream.OfRefrigerant("R134a", r, 500, 200, 400).HasSignal); // outside the table
    }

    [Fact]
    public void Above_the_critical_pressure_the_line_has_no_flat_part()
    {
        var cycle = new RefrigerationCycle(Refrigerant.Get("R744"), 28, 90, 0, 32);
        var cooler = HeatStream.Condensing("R744", cycle);
        Assert.True(cooler.HasSignal);
        Assert.All(cooler.Points.Zip(cooler.Points.Skip(1)), p => Assert.True(p.Second.Y < p.First.Y));
    }

    [Fact]
    public void The_profile_is_drawn_and_read() => Wpf.Run(window =>
    {
        var chart = new UiHeatExchangerProfile { Exchange = new HeatExchange(new HeatStream("Brine", 12, 7), new HeatStream("R410A", 2, 2)), Heat = 100 };
        Show(window, chart);
        Assert.False(chart.Plot.IsEmpty);
        Assert.Contains("Brine from 12.0 °C to 7.0 °C, R410A from 2.0 °C to 2.0 °C. Closest 5.0 K, mean 7.2 K, 13.86 kW/K", chart.Description);
        chart.SmallestDifference = 6;
        Assert.EndsWith("closer than 6.0 K", chart.Description);
        chart.Focus();
        chart.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, PresentationSource.FromVisual(chart), 0, System.Windows.Input.Key.Right) { RoutedEvent = UIElement.KeyDownEvent });
        Assert.Equal(1, chart.Pointed); // starts where they are closest
        Wpf.Settle();
        chart.Exchange = new HeatExchange(new HeatStream("Brine", 12, 1), chart.Exchange.Cold);
        Assert.Contains("warmer than the hot one", chart.Description);
        Wpf.Settle();
        chart.Exchange = null;
        Assert.Equal("No signal", chart.Description);
        Wpf.Settle();
    });

    // ---- Step tests ----

    /// <summary>What a process with one time constant does, by its formula.</summary>
    private static List<TuningSample> Samples(ProcessModel m, double start, double noise = 0, double until = 600, params (double At, double Change)[] steps)
    {
        var random = new Random(7);
        if (steps.Length == 0) steps = [(30, 10)];
        return [.. Enumerable.Range(0, (int)(until / 2) + 1).Select(i => i * 2.0).Select(t => new TuningSample(t, 40 + steps.Where(s => t >= s.At).Sum(s => s.Change),
            start + steps.Where(s => t > s.At + m.DeadTime).Sum(s => m.Gain * s.Change * (1 - Math.Exp(-(t - s.At - m.DeadTime) / m.TimeConstant))) + (random.NextDouble() - 0.5) * noise))];
    }

    [Theory]
    [InlineData(0.8, 60, 15)]
    [InlineData(-0.35, 120, 20)] // cooling
    [InlineData(2, 25, 0)]
    [InlineData(0.5, 20, 90)] // mostly dead time
    public void A_step_test_finds_the_process(double gain, double time, double dead)
    {
        var test = new StepTest(Samples(new(gain, time, dead), 21));
        Assert.Equal(gain, test.Model!.Gain, Math.Abs(gain) * 0.005);
        Assert.Equal(time, test.Model.TimeConstant, time * 0.02);
        Assert.Equal(dead, test.Model.DeadTime, 1.0);
        Assert.Equal(21, test.StartValue, 0.05);
        Assert.True(test.IsGood && test.Fit > 0.999);
        Assert.All(test.Modelled().Zip(test.Samples), p => Assert.Equal(p.Second.Measured, p.First, 0.2));
    }

    [Fact]
    public void Noise_and_more_steps_are_no_problem()
    {
        var process = new ProcessModel(0.8, 60, 15);
        var noisy = new StepTest(Samples(process, 21, noise: 0.8));
        Assert.Equal(60, noisy.Model!.TimeConstant, 6.0);
        Assert.Equal(15, noisy.Model.DeadTime, 4.0);
        Assert.True(noisy.IsGood);
        var twice = new StepTest(Samples(process, 21, 0, 900, (30, 10), (400, -6)));
        Assert.Equal((0.8, 60), (Math.Round(twice.Model!.Gain, 2), Math.Round(twice.Model.TimeConstant)));
    }

    [Fact]
    public void A_bad_test_is_not_called_good()
    {
        var process = new ProcessModel(0.8, 200, 15);
        var early = new StepTest(Samples(process, 21, 0, 150));
        Assert.False(early.IsLongEnough);
        Assert.Null(new StepTest(Samples(process, 21).Where(s => s.Seconds < 30)).Model); // no step
        Assert.Null(new StepTest([]).Model);
        Assert.Null(new StepTest(Samples(process, 21).Select(s => s with { Measured = 21 })).Model); // no answer
        var other = new StepTest(Samples(process, 21).Select(s => s with { Measured = 21 + Math.Sin(s.Seconds / 12) }));
        Assert.False(other.IsGood);
        Assert.Throws<ArgumentException>(() => new StepTest([new(5, 1, 1), new(2, 1, 1)]));
    }

    [Fact]
    public void The_recorder_leaves_out_what_it_cannot_use()
    {
        var recorder = new StepRecorder();
        var start = new DateTime(2026, 1, 1);
        recorder.Add(start, 40, double.NaN);
        recorder.Add(start.AddSeconds(3), 40, 21);
        recorder.Add(start.AddSeconds(5), 50, 21);
        recorder.Add(start.AddSeconds(4), 50, 22);
        Assert.Equal([new(0, 40, 21), new(2, 50, 21)], recorder.Samples);
        Assert.Null(recorder.ToTest().Model);
        recorder.Clear();
        Assert.Empty(recorder.Samples);
    }

    // ---- Tuning ----

    [Fact]
    public void The_rules_give_what_is_published()
    {
        var m = new ProcessModel(2, 100, 20); // dead time over time constant: 0.2
        void Is(TuningRule rule, bool d, double gain, double integral, double derivative, double closed = double.NaN)
        {
            var s = LoopTuning.Propose(rule, m, d, closed)!;
            Assert.Equal((gain, integral, derivative), (Math.Round(s.Gain, 4), Math.Round(s.IntegralTime, 3), Math.Round(s.DerivativeTime, 3)));
        }
        Is(TuningRule.ZieglerNichols, false, 2.25, 66.667, 0);        // 0.9 T/(K L), 3.33 L
        Is(TuningRule.ZieglerNichols, true, 3, 40, 10);               // 1.2 T/(K L), 2 L, 0.5 L
        Is(TuningRule.CohenCoon, false, 2.2917, 47.077, 0);           // T/(K L) (0.9 + 0.2/12), L 30.6/13
        Is(TuningRule.CohenCoon, true, 3.4583, 45.479, 7.018);        // T/(K L) (4/3 + 0.05), L 33.2/14.6, 4 L/11.4
        Is(TuningRule.Simc, false, 1.25, 100, 0);                     // T/(2 K L), the shorter one of T and 8 L
        Is(TuningRule.Simc, false, 1.6667, 100, 0, 10);
        Is(TuningRule.Lambda, false, 0.4167, 100, 0);                 // T/(K (100 + L)), T
        Is(TuningRule.Lambda, true, 1.1, 110, 9.091, 40);             // (T + L/2)/(K (40 + L/2)), T + L/2, T L/(2 T + L)
        Assert.Equal(16, LoopTuning.Propose(TuningRule.Simc, new(1, 100, 2), false, 2)!.IntegralTime, 9);
        Assert.Null(LoopTuning.Propose(TuningRule.Simc, m, true));
        Assert.Null(LoopTuning.Propose(TuningRule.CohenCoon, new(1, 100, 0)));
        Assert.True(LoopTuning.Propose(TuningRule.Simc, new(1, 100, 0))!.IsValid);
        Assert.Equal((true, 1.25), (LoopTuning.Propose(TuningRule.Simc, m with { Gain = -2 })!.IsDirect, LoopTuning.Propose(TuningRule.Simc, m with { Gain = -2 })!.Gain));
        Assert.Null(LoopTuning.Propose(TuningRule.Simc, new(0, 100, 10)));
    }

    [Fact]
    public void The_margin_is_what_theory_says()
    {
        // With the integral time equal to the time constant, the loop is k·e^(-s)/s. SIMC has k = 0.5, and its paper gives Ms = 1.59. The loop swings on from k = π/2.
        var m = new ProcessModel(1, 5, 1);
        LoopResponse With(double k) => new(m, new PidSettings(5 * k, 5));
        Assert.Equal(1.59, With(0.5).Sensitivity, 0.005);
        Assert.InRange(With(0.5).Overshoot, 3, 6);
        Assert.True(With(1.55).IsStable);
        Assert.False(With(1.59).IsStable);
        Assert.True(double.IsNaN(With(1.59).SettlingTime));
    }

    [Fact]
    public void The_response_settles_and_takes_the_load()
    {
        var response = new LoopResponse(new(2, 100, 20), new(1.25, 100), 2400);
        Assert.True(response.IsStable);
        Assert.InRange(response.SettlingTime, 40, 200);
        double At(double seconds) => response.Points.MinBy(p => Math.Abs(p.X - seconds)).Y;
        Assert.Equal((0, 100), (At(15), Math.Round(At(1190)))); // nothing within the dead time
        Assert.True(At(1280) > 105); // the load
        Assert.Equal(100, At(2400), 1.0);
        // Slow enough, the loop does what the formula of a first-order loop says: 63 % after the closed loop time and the dead time.
        var slow = new LoopResponse(new(2, 100, 0), LoopTuning.Propose(TuningRule.Lambda, new(2, 100, 0), false, 100)!, 2400);
        Assert.Equal(63.2, slow.Points.MinBy(p => Math.Abs(p.X - 100)).Y, 1.5);
        Assert.Equal(0, slow.Overshoot, 0.1);
        // The wrong direction never settles.
        Assert.False(new LoopResponse(new(2, 100, 20), new(1.25, 100, 0, IsDirect: true)).IsStable);
        Assert.All(Enum.GetValues<TuningRule>(), rule => Assert.True(LoopTuning.Propose(rule, new(-2, 100, 20), true) is not { } pid || new LoopResponse(new(-2, 100, 20), pid).IsStable));
    }

    [Fact]
    public void The_view_shows_the_test_and_its_proposals() => Wpf.Run(window =>
    {
        var view = Show(window, new UiLoopTuning { Label = "Room", Unit = "°C" }, 900, 600);
        Assert.StartsWith("No step test yet", view.Advice);
        Assert.Empty(view.Proposals);
        Assert.False(UiLoopTuning.UseCommand.CanExecute(null, view));

        view.Test = new StepTest(Samples(new(-0.35, 120, 20), 21));
        view.Current = new PidSettings(2, 300, 0, true);
        Wpf.Settle();
        Assert.Equal(["Now", "SIMC (Skogestad)", "Lambda (IMC)", "Cohen-Coon", "Ziegler-Nichols"], view.Proposals.Select(p => p.Name));
        Assert.Equal((Tone.Success, TuningRule.Simc), (view.AdviceTone, view.Selected!.Rule));
        Assert.Contains("Gain -0.35 °C/%, time constant 120 s, dead time 20 s, fit", view.ModelText);
        var charts = Wpf.Descendants(view).OfType<UiXYChart>().ToList();
        Assert.Equal([2, 2], charts.Select(c => c.Series.Count));
        var list = Wpf.Descendants(view).OfType<ListBox>().Single();
        list.SelectedIndex = 2;
        Assert.Equal(TuningRule.Lambda, view.Selected.Rule);
        Assert.Equal("Lambda (IMC)", charts[1].Series[1].Name);
        var row = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(1);
        Assert.StartsWith("SIMC (Skogestad): gain", view.Proposals[1].ToString()); // what a screen reader says
        Assert.Same(view.FindResource(typeof(ListBoxItem)), row.Style); // the look of the theme

        view.ClosedLoopTime = 60; // the rule stays
        Assert.Equal((TuningRule.Lambda, 4.29), (view.Selected.Rule, Math.Round(view.Selected.Settings.Gain, 2)));
        TuningProposal? used = null;
        view.UseRequested += (_, e) => used = e.Proposal;
        UiLoopTuning.UseCommand.Execute(null, view);
        Assert.Same(view.Selected, used);
        view.WithDerivative = true;
        Assert.DoesNotContain(view.Proposals, p => p.Rule == TuningRule.Simc);
        list.SelectedIndex = 0; // what it has already
        Assert.False(UiLoopTuning.UseCommand.CanExecute(null, view));
        view.CanUse = false;
        list.SelectedIndex = 1;
        Assert.False(UiLoopTuning.UseCommand.CanExecute(null, view));
        view.Test = null;
        Wpf.Settle();
        Assert.Null(view.Selected);
        view.KnownModel = new ProcessModel(1, 50, 5);
        foreach (var (unit, output, words) in new[] { ("°C", "%", "Gain 1 °C/%, "), (null, "%", "Gain 1 1/%, "), ("°C", "", "Gain 1 °C, "), (null, "", "Gain 1, ") })
        {
            (view.Unit, view.OutputUnit) = (unit, output);
            Assert.StartsWith(words, view.ModelText);
        }
        Assert.Equal(("", 4), (view.Advice, view.Proposals.Count));
    });

    // ---- Live data ----

    [Fact]
    public void Stages_and_recordings_follow_points() => Wpf.Run(_ =>
    {
        var source = new PointSource(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        source.AddConnection(new SimulatedConnection("S") { PollInterval = TimeSpan.FromMilliseconds(20) });
        source.AddPoint(new("C1", "S", "value 60"));
        source.AddPoint(new("Room", "S", "value -18"));
        CapacityStage drive = new("C1", 40), fixedSpeed = new("C2", 40);
        var recorder = new StepRecorder();
        using IDisposable a = drive.Follow(source, "C1", isVariable: true), b = fixedSpeed.Follow(source, "C1"), c = recorder.Follow(source, "C1", "Room");
        Assert.Equal((null, null), (drive.IsRunning, fixedSpeed.IsRunning));
        source.Start();
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
        var tries = 0;
        timer.Tick += (_, _) => { if (recorder.Samples.Count >= 2 || ++tries > 200) frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
        timer.Stop();
        Assert.Equal((24, 40), (drive.Running, fixedSpeed.Running));
        Assert.Equal((60, -18), (recorder.Samples[0].Output, recorder.Samples[0].Measured));
        var stop = source.StopAsync();
        while (!stop.IsCompleted) Wpf.Settle();
    });
}
