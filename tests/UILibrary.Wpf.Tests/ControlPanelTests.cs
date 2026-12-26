using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using UILibrary.Data;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Instruments;
using UILibrary.Wpf.LiveData;

namespace UILibrary.Wpf.Tests;

public class ControlPanelTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private static void Wait(int milliseconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    private static T Show<T>(Window window, T control, double width = 340, double height = 560) where T : FrameworkElement
    {
        (control.Width, control.Height) = (width, height);
        window.Content = control;
        Wpf.Settle();
        return control;
    }

    private static Button[] Rows<T>(DependencyObject root) => [.. Wpf.Descendants(root).OfType<Button>().Where(b => b.DataContext is T && b.IsVisible)];

    // ---- Conditions ----

    private static (Interlocks List, Clock Clock, InterlockItem Oil, InterlockItem Pressure, InterlockItem Door) Conditions()
    {
        var clock = new Clock();
        InterlockItem oil = new("Oil pressure"), pressure = new("High pressure switch", "-B1"), door = new("Door closed");
        return (new Interlocks(clock) { oil, pressure, door }, clock, oil, pressure, door);
    }

    [Fact]
    public void A_machine_is_ready_when_nothing_is_missing()
    {
        Assert.Equal((null, ""), (new Interlocks().IsReady, new Interlocks().Summary));
        var (list, _, oil, pressure, door) = Conditions();
        Assert.Equal((null, "Not known"), (list.IsReady, list.Summary));
        (oil.IsMet, pressure.IsMet) = (true, false);
        Assert.Equal((false, "1 condition missing"), (list.IsReady, list.Summary)); // whatever the unknown one says
        door.IsMet = false;
        Assert.Equal((2, "2 conditions missing"), (list.Missing, list.Summary));
        (door.IsMet, pressure.IsBypassed) = (true, true);
        Assert.Equal((true, "Ready, 1 bypassed"), (list.IsReady, list.Summary));
        Assert.Empty(list.First); // it was never ready before, so nothing stopped it
    }

    [Fact]
    public void The_first_condition_that_goes_away_is_remembered()
    {
        var (list, clock, oil, pressure, door) = Conditions();
        var stops = 0;
        list.Stopped += (_, _) => stops++;
        foreach (var item in list) item.IsMet = true;
        pressure.IsMet = false;
        clock.Now += TimeSpan.FromSeconds(2);
        oil.IsMet = false; // no oil pressure, because it stopped
        Assert.Equal([pressure], list.First);
        Assert.Equal((1, new DateTime(2026, 1, 1, 12, 0, 0)), (stops, pressure.StoppedAt));
        Assert.StartsWith("Stopped it at 12:00:00", pressure.StopText);

        pressure.IsMet = oil.IsMet = true; // the reason stays to be read
        Assert.Equal([pressure], list.First);
        Assert.True(pressure.IsOpen);
        door.IsMet = false;
        Assert.Equal([door], list.First);
        list.ClearFirst();
        Assert.False(list.HasFirst);
        clock.Now += TimeSpan.FromSeconds(5);
        oil.IsMet = false; // not a stop, as it was not ready
        Assert.Equal((false, 2), (list.HasFirst, stops));
    }

    [Fact]
    public void Conditions_that_go_away_together_are_all_first()
    {
        var (list, clock, oil, pressure, door) = Conditions();
        foreach (var item in list) item.IsMet = true;
        oil.IsMet = false;
        clock.Now += TimeSpan.FromMilliseconds(3); // read in one round
        door.IsMet = false;
        clock.Now += TimeSpan.FromSeconds(1);
        pressure.IsMet = false;
        Assert.Equal([oil, door], list.First);
    }

    [Fact]
    public void A_lost_connection_or_a_bypassed_condition_is_no_stop()
    {
        var (list, _, oil, pressure, door) = Conditions();
        foreach (var item in list) item.IsMet = true;
        foreach (var item in list) item.IsMet = null;
        Assert.Equal((null, false), (list.IsReady, list.HasFirst));
        (oil.IsMet, door.IsMet, pressure.IsMet) = (true, true, false); // and back, with one missing
        Assert.Equal([pressure], list.First);

        list.ClearFirst();
        pressure.IsMet = door.IsBypassed = true;
        door.IsMet = false;
        Assert.Equal((true, false), (list.IsReady, list.HasFirst));
    }

    [Fact]
    public void The_controller_can_say_which_was_first()
    {
        var (list, _, oil, pressure, _) = Conditions();
        foreach (var item in list) item.IsMet = true;
        oil.IsMet = false;
        list.SetFirst(pressure, new DateTime(2026, 1, 1, 11, 59, 58));
        Assert.Equal([pressure], list.First);
        Assert.Throws<ArgumentException>(() => list.SetFirst(new InterlockItem("Other"), DateTime.Now));
        Assert.Throws<ArgumentException>(() => list.Add(pressure));
        list.Remove(pressure);
        Assert.False(list.HasFirst);
        pressure.IsMet = false; // not in the list any more
        Assert.Equal(1, list.Missing);
    }

    [Fact]
    public void The_list_shows_the_conditions() => Wpf.Run(window =>
    {
        var (list, _, _, pressure, door) = Conditions();
        foreach (var item in list) item.IsMet = true;
        var view = Show(window, new UiInterlockList { Label = "Compressor 1", Interlocks = list });
        Assert.Equal(3, Rows<InterlockItem>(view).Length);
        Assert.Contains(Wpf.Descendants(view).OfType<TextBlock>(), t => t.Text == "Ready");
        Assert.False(UiInterlockList.ClearFirstCommand.CanExecute(null, view));

        pressure.IsMet = false;
        view.OnlyOpen = true;
        Wpf.Settle();
        var row = Assert.Single(Rows<InterlockItem>(view));
        Assert.StartsWith("High pressure switch, Missing, Stopped it at ", AutomationProperties.GetName(row));
        InterlockItem? clicked = null;
        view.ItemActivated += (_, e) => clicked = e.Item;
        row.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.Same(pressure, clicked);

        pressure.IsMet = true;
        Wpf.Settle();
        Assert.Single(Rows<InterlockItem>(view)); // the reason is still to be read
        UiInterlockList.ClearFirstCommand.Execute(null, view);
        Wpf.Settle();
        Assert.Empty(Rows<InterlockItem>(view));
        door.IsMet = null;
        Wpf.Settle();
        Assert.Single(Rows<InterlockItem>(view));
        view.Interlocks = null!;
        Wpf.Settle();
        Assert.Empty(Rows<InterlockItem>(view));
    });

    // ---- Inputs and outputs ----

    [Fact]
    public void A_channel_says_what_it_has()
    {
        var input = new IoChannel(IoKind.DigitalInput, "DI1", "-S1, door switch");
        Assert.Equal("DI1, -S1, door switch, No signal", input.Description);
        input.Value = 1;
        Assert.Equal((true, "On", Tone.Success), (input.IsOn, input.ValueText, input.Tone));
        input.IsForced = true;
        Assert.Equal(("DI1, -S1, door switch, On, forced", Tone.Warning), (input.Description, input.Tone));
        var sensor = new IoChannel(IoKind.AnalogInput, "AI1") { Unit = "°C", Format = "0.0", Value = -18.24 };
        Assert.Equal(("-18.2 °C", "Spare"), (sensor.ValueText, sensor.Detail));
        (sensor.Value, sensor.Fault) = (double.NaN, "Broken wire");
        Assert.Equal(("No signal", "Broken wire", Tone.Danger), (sensor.ValueText, sensor.Detail, sensor.Tone));
        input.Fault = "Short circuit";
        Assert.Equal("Short circuit: -S1, door switch", input.Detail);
    }

    [Fact]
    public void The_module_groups_and_counts_its_channels() => Wpf.Run(window =>
    {
        IoChannel output = new(IoKind.DigitalOutput, "DO1", "-K1"), input = new(IoKind.DigitalInput, "DI1"), sensor = new(IoKind.AnalogInput, "AI1");
        var module = new UiIoModule { Label = "-A1", Detail = "Controller" };
        foreach (var channel in new[] { output, input, sensor }) module.Channels.Add(channel);
        Show(window, module, 700, 300);
        Assert.Equal(["Digital inputs", "Digital outputs", "Analog inputs"], module.Groups.Select(g => g.Title));
        Assert.Equal(("", Tone.Neutral, 3), (module.Summary, module.SummaryTone, Rows<IoChannel>(module).Length));

        module.IsOnline = true;
        Assert.Equal(("Online", Tone.Success), (module.Summary, module.SummaryTone));
        output.IsForced = true;
        Assert.Equal(("Online, 1 forced", Tone.Warning), (module.Summary, module.SummaryTone));
        sensor.Fault = "Broken wire";
        Assert.Equal(("Online, 1 fault, 1 forced", Tone.Danger), (module.Summary, module.SummaryTone));
        module.Channels.Remove(sensor);
        Assert.Equal("Online, 1 forced", module.Summary);
        Wpf.Settle();
        Assert.Equal(2, Rows<IoChannel>(module).Length);

        IoChannel? clicked = null;
        module.ChannelActivated += (_, e) => clicked = e.Channel;
        Rows<IoChannel>(module)[0].RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.Same(input, clicked);
    });

    [Fact]
    public void Forcing_is_only_asked_for() => Wpf.Run(_ =>
    {
        var module = new UiIoModule();
        Assert.False(module.AllowForce);
        var asked = new List<(string, double?)>();
        module.ForceRequested += (_, e) => asked.Add((e.Channel.Terminal, e.Value));
        var output = new IoChannel(IoKind.DigitalOutput, "DO1") { Value = 0 };
        var valve = new IoChannel(IoKind.AnalogOutput, "AO1") { Value = 42.5, Unit = "%", IsForced = true };
        string[] Push(IoChannel channel)
        {
            var items = module.MenuFor(channel).Items.OfType<MenuItem>().ToList();
            foreach (var item in items) item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            return [.. items.Select(i => (string)i.Header)];
        }
        Assert.Equal(["Force on", "Force off"], Push(output));
        Assert.Equal(["Hold at 42.5 %", "End forcing"], Push(valve));
        Assert.Empty(Push(new IoChannel(IoKind.AnalogInput, "AI1")));
        Assert.Equal([("DO1", 1), ("DO1", 0), ("AO1", 42.5), ("AO1", null)], asked);
        Assert.Equal((false, 0.0), (output.IsForced, output.Value));
    });

    // ---- The motor ----

    private static ToggleButton ModeButton(UiMotorFaceplate plate, string text) => Wpf.Descendants(plate).OfType<ToggleButton>().Single(b => Equals(b.Content, text));

    [Fact]
    public void The_operator_starts_and_stops_in_hand() => Wpf.Run(window =>
    {
        var plate = Show(window, new UiMotorFaceplate { Label = "Fan 1", IsRunning = false, ResponseTime = TimeSpan.FromMilliseconds(80) });
        Assert.Equal((MotorState.Stopped, true), (plate.State, ModeButton(plate, "Auto").IsChecked));
        Assert.False(UiMotorFaceplate.StartCommand.CanExecute(null, plate));
        ModeButton(plate, "Hand").IsChecked = true;
        Assert.Equal((MotorMode.Hand, false, false), (plate.Mode, ModeButton(plate, "Auto").IsChecked, plate.IsRequested));
        ModeButton(plate, "Hand").IsChecked = false; // pushed again
        Assert.True(ModeButton(plate, "Hand").IsChecked);

        UiMotorFaceplate.StartCommand.Execute(null, plate);
        Assert.Equal((true, MotorState.Starting), (plate.IsRequested, plate.State));
        plate.IsRunning = true;
        Assert.Equal((MotorState.Running, Tone.Success), (plate.State, plate.StateTone));
        UiMotorFaceplate.StopCommand.Execute(null, plate);
        Assert.Equal((false, MotorState.Stopping), (plate.IsRequested, plate.State));
        Wait(200);
        Assert.Equal((MotorState.DoesNotStop, "Does not stop"), (plate.State, plate.StateText));
        plate.IsRunning = false;
        UiMotorFaceplate.StartCommand.Execute(null, plate);
        Wait(200);
        Assert.Equal((MotorState.DoesNotStart, Tone.Danger), (plate.State, plate.StateTone));
        plate.IsRunning = null;
        Assert.Equal(MotorState.NotKnown, plate.State);
    });

    [Fact]
    public void A_running_motor_goes_on_in_hand_and_stops_when_off() => Wpf.Run(window =>
    {
        var plate = Show(window, new UiMotorFaceplate { IsRunning = true });
        ModeButton(plate, "Hand").IsChecked = true;
        Assert.Equal((true, MotorState.Running), (plate.IsRequested, plate.State));
        ModeButton(plate, "Off").IsChecked = true;
        Assert.Equal((MotorMode.Off, false, MotorState.Stopping), (plate.Mode, plate.IsRequested, plate.State));
        plate.IsReadOnly = true;
        ModeButton(plate, "Auto").IsChecked = true;
        Assert.Equal(MotorMode.Off, plate.Mode);
    });

    [Fact]
    public void After_a_trip_nothing_starts_by_itself() => Wpf.Run(window =>
    {
        var plate = Show(window, new UiMotorFaceplate { Mode = MotorMode.Hand, IsRunning = true, IsRequested = true });
        plate.Trip = "Overload";
        Assert.Equal((MotorState.Tripped, "Tripped: Overload", false), (plate.State, plate.StateText, plate.IsRequested));
        plate.IsRunning = false;
        Assert.False(UiMotorFaceplate.StartCommand.CanExecute(null, plate));
        var resets = 0;
        plate.ResetRequested += (_, _) => resets++;
        UiMotorFaceplate.ResetCommand.Execute(null, plate);
        Assert.Equal((1, MotorState.Tripped), (resets, plate.State)); // only the controller says that it is gone
        plate.Trip = null;
        Assert.Equal((MotorState.Stopped, false), (plate.State, plate.IsRequested));
        Assert.False(UiMotorFaceplate.ResetCommand.CanExecute(null, plate));
        Assert.True(UiMotorFaceplate.StartCommand.CanExecute(null, plate));
    });

    [Fact]
    public void A_missing_condition_keeps_the_motor_from_starting() => Wpf.Run(window =>
    {
        var (list, _, oil, _, _) = Conditions();
        foreach (var item in list) item.IsMet = true;
        var plate = Show(window, new UiMotorFaceplate { Mode = MotorMode.Hand, IsRunning = true, IsRequested = true, Interlocks = list });
        Assert.Equal(MotorState.Running, plate.State);
        oil.IsMet = false;
        Assert.Equal((false, MotorState.Stopping), (plate.IsRequested, plate.State));
        plate.IsRunning = false;
        Assert.Equal((MotorState.NotReady, "Not ready: 1 condition missing"), (plate.State, plate.StateText));
        Assert.False(UiMotorFaceplate.StartCommand.CanExecute(null, plate));
        oil.IsMet = null;
        Assert.Equal("Not ready: a condition is not known", plate.StateText);
        Assert.False(UiMotorFaceplate.StartCommand.CanExecute(null, plate));
        oil.IsMet = true;
        Assert.Equal((false, MotorState.Stopped), (plate.IsRequested, plate.State));
        UiMotorFaceplate.StartCommand.Execute(null, plate);
        plate.IsRunning = true;
        oil.IsMet = null; // a lost connection does not stop what runs
        Assert.Equal((true, MotorState.Running), (plate.IsRequested, plate.State));
        (oil.IsMet, plate.IsRequested, plate.IsRunning) = (true, false, false);
        plate.Interlocks = null;
        oil.IsMet = false;
        Assert.Equal(MotorState.Stopped, plate.State);
    });

    private sealed class Drive
    {
        public bool Run { get; set; }
        public MotorMode Mode { get; set; } = MotorMode.Hand;
        public double Wanted { get; set; } = 40;
    }

    [Fact]
    public void The_machine_gets_what_the_operator_asks_for() => Wpf.Run(window =>
    {
        var drive = new Drive { Run = true };
        var plate = new UiMotorFaceplate { IsRunning = true };
        plate.SetBinding(UiMotorFaceplate.IsRequestedProperty, new Binding(nameof(Drive.Run)) { Source = drive });
        plate.SetBinding(UiMotorFaceplate.ModeProperty, new Binding(nameof(Drive.Mode)) { Source = drive });
        plate.SetBinding(UiMotorFaceplate.SpeedSetpointProperty, new Binding(nameof(Drive.Wanted)) { Source = drive });
        Show(window, plate);
        Assert.Equal((true, MotorMode.Hand), (drive.Run, drive.Mode)); // showing it changes nothing
        var scale = Wpf.Descendants(plate).OfType<UiSetpointScale>().Single();
        Assert.False(scale.IsReadOnly);
        scale.SetCurrentValue(UiGauge.SetpointProperty, 45.0);
        Assert.Equal(45, drive.Wanted);
        plate.MinimumSpeed = 30;
        ((IRangeValueProvider)UIElementAutomationPeer.CreatePeerForElement(scale)!).SetValue(10);
        Assert.Equal((30, 0), (drive.Wanted, scale.Minimum)); // a motor that stands still is on the scale
        ModeButton(plate, "Auto").IsChecked = true;
        Assert.Equal((false, MotorMode.Auto), (drive.Run, drive.Mode));
        Assert.True(scale.IsReadOnly);
        plate.Trip = "Overload";
        Assert.NotNull(BindingOperations.GetBinding(plate, UiMotorFaceplate.IsRequestedProperty));
    });

    [Fact]
    public void The_current_is_shown_against_the_rated_one() => Wpf.Run(window =>
    {
        var plate = Show(window, new UiMotorFaceplate { Current = 12.4 });
        Assert.Equal(("12.4 A", false), (plate.LoadText, plate.HasRating));
        plate.RatedCurrent = 10;
        Wpf.Settle();
        Assert.Equal("12.4 A, 124 % of the rated 10 A", plate.LoadText);
        var gauge = Wpf.Descendants(plate).OfType<UiLinearGauge>().Single(g => g.Name == "PART_Load");
        Assert.Equal((12.5, Tone.Warning, "Above the rated current"), (gauge.Maximum, gauge.Tone, gauge.StateText));
        plate.Current = 10;
        Assert.Equal(Tone.Neutral, gauge.Tone);
        plate.Current = double.NaN;
        Assert.Equal("No signal", plate.LoadText);
        plate.HasSpeed = false;
        Wpf.Settle();
        Assert.DoesNotContain(Wpf.Descendants(plate).OfType<UiSetpointScale>(), s => s.IsVisible);
    });

    // ---- Live data ----

    [Fact]
    public void Conditions_and_channels_follow_points() => Wpf.Run(_ =>
    {
        var source = new PointSource();
        source.AddConnection(new SimulatedConnection("S") { PollInterval = TimeSpan.FromMilliseconds(20) });
        source.AddPoint(new("Door", "S", "value 0"));
        source.AddPoint(new("Room", "S", "value -18") { Unit = "°C", Format = "0.0" });
        InterlockItem open = new("Door open"), cold = new("Room is cold");
        var sensor = new IoChannel(IoKind.AnalogInput, "AI1");
        using IDisposable a = open.Follow(source, "Door"), b = cold.Follow(source, "Room", v => v < -10), c = sensor.Follow(source, "Room");
        Assert.Equal((null, null, false), (open.IsMet, cold.IsMet, sensor.HasSignal));
        source.Start();
        for (var i = 0; i < 100 && !(sensor.HasSignal && open.IsMet is not null); i++) Wait(20);
        Assert.Equal((false, true, "-18.0 °C"), (open.IsMet, cold.IsMet, sensor.ValueText));
        var stop = source.StopAsync();
        while (!stop.IsCompleted) Wpf.Settle();
    });
}
