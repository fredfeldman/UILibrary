using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using UILibrary.Data;
using UILibrary.Data.Modbus;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Instruments;
using UILibrary.Wpf.Projects;

namespace UILibrary.Wpf.Tests;

public class ServiceTests
{
    private static T Show<T>(Window window, T control, double width = 680, double height = 420) where T : FrameworkElement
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

    // ---- Panel heat ----

    private static readonly PanelBox Box = new(800, 2000, 400);

    // The formulas that makers of enclosures print for each way to stand, in meters.
    [Fact]
    public void The_surface_is_that_of_the_known_formulas()
    {
        const double w = 0.8, h = 2, d = 0.4;
        Assert.Equal(1.8 * h * (w + d) + 1.4 * w * d, Box.Surface, 9);
        Assert.Equal(1.4 * w * (h + d) + 1.8 * d * h, (Box with { IsAgainstWall = true }).Surface, 9);
        Assert.Equal(1.4 * d * (h + w) + 1.8 * w * h, (Box with { CoveredSides = 1 }).Surface, 9);
        Assert.Equal(1.8 * w * h + 1.4 * w * d + d * h, (Box with { CoveredSides = 2 }).Surface, 9);
        Assert.Equal(1.4 * w * h + 0.7 * w * d + d * h, (Box with { CoveredSides = 2, IsAgainstWall = true, IsTopCovered = true }).Surface, 9);
    }

    [Fact]
    public void The_walls_give_off_what_the_devices_make()
    {
        var heat = new PanelHeat(Box, 35, 50, new HeatSource("Drive", 200), new HeatSource("Contactor", 10) { Count = 4, Load = 50 });
        Assert.Equal(220, heat.Watts);
        Assert.Equal(35 + 220 / (5.5 * Box.Surface), heat.Inside, 9);
        Assert.Equal(220, heat.WattsThroughWalls, 9);
        Assert.Equal((0, 0, 0), (heat.NeededCooling, heat.NeededAirflow, heat.NeededHeating));
        Assert.Empty(heat.Check());
        Assert.Equal(heat.Inside + 100 / heat.WallTransfer, new PanelHeat(Box, 35, 50, heat.Sources) { Sun = 100 }.Inside, 9);
    }

    [Fact]
    public void What_it_asks_for_is_just_enough()
    {
        HeatSource[] sources = [new("Drive", 600)];
        var heat = new PanelHeat(Box, 35, 45, sources);
        Assert.True(heat.Inside > 45);
        Assert.Equal(45, new PanelHeat(Box, 35, 45, sources) { Airflow = heat.NeededAirflow }.Inside, 6);
        Assert.Equal(45, new PanelHeat(Box, 35, 45, sources) { Cooling = heat.NeededCooling }.Inside, 6);
        // A cooler does not go below what is wanted, and one that is too small does what it can.
        Assert.Equal(45, new PanelHeat(Box, 35, 45, sources) { Cooling = 5000 }.Inside, 6);
        Assert.InRange(new PanelHeat(Box, 35, 45, sources) { Cooling = heat.NeededCooling / 2 }.Inside, 45.5, heat.Inside - 0.5);
        // One that is not needed changes nothing.
        Assert.Equal(new PanelHeat(Box, 20, 45, sources).Inside, new PanelHeat(Box, 20, 45, sources) { Cooling = 5000 }.Inside, 6);
        // About 3.1 m³/h for each watt and kelvin is the rule of thumb. More in thin air.
        var needed = heat.NeededAirflow / heat.NeededCooling * 10;
        Assert.InRange(needed, 3, 3.2);
        Assert.InRange(new PanelHeat(Box, 35, 45, sources) { Altitude = 2000 }.NeededAirflow / heat.NeededAirflow, 1.2, 1.35);
        Assert.Equal(double.PositiveInfinity, new PanelHeat(Box, 45, 45, sources).NeededAirflow);
    }

    [Fact]
    public void It_finds_what_is_wrong()
    {
        HeatSource[] sources = [new("Drive", 600)];
        Assert.Equal([Tone.Danger, Tone.Accent], new PanelHeat(Box, 35, 45, sources).Check().Select(f => f.Tone));
        Assert.Contains("too warm outside", new PanelHeat(Box, 50, 45, sources).Check()[1].Text);
        Assert.Contains("Close to the limit", Assert.Single(new PanelHeat(Box, 20, 45, sources).Check()).Text);
        Assert.Contains("fan blows", Assert.Single(new PanelHeat(Box, 35, 45, sources) { Airflow = 50, Cooling = 500 }.Check()).Text);
        Assert.Contains("dew point", Assert.Single(new PanelHeat(Box, 38, 25, sources) { Humidity = 70, Cooling = 2000 }.Check()).Text);
    }

    [Fact]
    public void A_heater_keeps_it_dry_or_free_of_frost()
    {
        var damp = new PanelHeat(Box, 25, 45) { Humidity = 60, ColdestOutside = 10 };
        Assert.Equal(16.7, damp.DewPoint, 0.1);
        Assert.Contains("condense", Assert.Single(damp.Check()).Text);
        var heated = new PanelHeat(Box, 25, 45) { Humidity = 60, ColdestOutside = 10, Heating = damp.NeededHeating };
        Assert.Equal(15, heated.ColdestInside, 6); // the cold air holds less water than the warm one
        Assert.Empty(heated.Check());
        // Dry air needs less, or nothing.
        var dry = new PanelHeat(Box, 25, 45) { Humidity = 30, ColdestOutside = 10 };
        Assert.Equal((dry.DewPoint + 5 - 10) * dry.WallTransfer, dry.NeededHeating, 6);
        Assert.Equal(0, new PanelHeat(Box, 25, 45) { Humidity = 20, ColdestOutside = 10 }.NeededHeating);
        // Devices that stay on do a part of it.
        Assert.Equal(damp.NeededHeating - 40, new PanelHeat(Box, 25, 45) { Humidity = 60, ColdestOutside = 10, WattsWhenCold = 40 }.NeededHeating, 6);
        var frost = new PanelHeat(Box, 25, 45) { MinimumInside = 5, ColdestOutside = -10 };
        Assert.Equal(15 * frost.WallTransfer, frost.NeededHeating, 6);
        Assert.Contains("Too cold", Assert.Single(frost.Check()).Text);
        Assert.Equal(0, new PanelHeat(Box, 25, 45) { Humidity = 60 }.NeededHeating); // nobody said how cold it gets
    }

    [Fact]
    public void It_refuses_what_cannot_be()
    {
        Assert.Throws<ArgumentException>(() => new PanelHeat(new(0, 2000, 400), 35, 45));
        Assert.Throws<ArgumentException>(() => new PanelHeat(Box, double.NaN, 45));
        Assert.Contains("Drive", Assert.Throws<ArgumentException>(() => new PanelHeat(Box, 35, 45, new HeatSource("Drive", -1))).Message);
    }

    [Fact]
    public void The_control_says_what_it_shows() => Wpf.Run(window =>
    {
        var control = Show(window, new UiPanelHeat { Label = "Panel" });
        Assert.Equal("No data", control.Description);
        control.Heat = new PanelHeat(Box, 35, 45, new HeatSource("Drive", 600));
        Assert.StartsWith("57.9 °C inside, with 600 W of heat and 35.0 °C outside. Too warm inside", control.Description);
        control.Units = ChartUnits.UnitedStates;
        Assert.StartsWith("136.2", control.Description);
        Assert.Contains(" cfm ", control.Description);
        control.Measured = 50;
        Assert.Contains("sensor", control.Findings[0].Text);
        foreach (var (width, height) in new[] { (60.0, 40.0), (200, 120), (300, 900) }) Show(window, control, width, height);
    });

    [Fact]
    public void A_project_tells_what_gets_warm()
    {
        var library = DeviceLibrary.CreateDefault();
        var project = new WiringProject(library);
        var sheet = project.AddSheet("One");
        DiagramDevice Add(string id, string tag, double x) => sheet.Document.AddDevice(library.Find(id)!, new Point(x, 100), tag);
        var (fuse, breaker, lamp) = (Add("fuse", "-F1", 100), Add("breaker-1p", "-Q1", 300), Add("compressor-3ph", "-M1", 500));
        project.SetPart($"{sheet.Id}/{fuse.Id}", new PartInfo { HeatLoss = 7.5 });
        project.SetPart($"{sheet.Id}/{lamp.Id}", new PartInfo { HeatLoss = 900 }); // out on the machine
        var heat = ProjectHeat.Of(project.Index);
        Assert.StartsWith("-F1", Assert.Single(heat.Sources).Name);
        Assert.Equal(7.5, heat.Sources[0].Total);
        Assert.Equal("-Q1", Assert.Single(heat.Unknown).Tag);
        project.SetPart($"{sheet.Id}/{breaker.Id}", new PartInfo { HeatLoss = 0 });
        Assert.Empty(ProjectHeat.Of(project.Index).Unknown); // 0 is known
        Assert.NotEqual(new PartInfo { HeatLoss = 1 }, new PartInfo());
    }

    // ---- Manifold gauge ----

    private static UiManifoldGauge Gauge(double low = -10, double high = 40, string name = "R134a")
    {
        var r = Refrigerant.Get(name);
        return new() { Refrigerant = r, LowPressure = r.DewPressure(low), HighPressure = r.BubblePressure(high) };
    }

    [Fact]
    public void The_gauge_calculates_superheat_and_subcooling() => Wpf.Run(window =>
    {
        var gauge = Gauge();
        (gauge.SuctionTemperature, gauge.LiquidTemperature) = (-2, 35);
        Show(window, gauge);
        Assert.Equal((-10, 40, 8, 5), (Math.Round(gauge.EvaporatingTemperature, 6), Math.Round(gauge.CondensingTemperature, 6), Math.Round(gauge.Superheat, 6), Math.Round(gauge.Subcooling, 6)));
        Assert.Empty(gauge.Findings);
        // The same as the cycle on the diagram.
        var cycle = new RefrigerationCycle(gauge.Refrigerant!, gauge.LowPressure, gauge.HighPressure, -2, 35);
        Assert.Equal((cycle.Superheat, cycle.Subcooling), (gauge.Superheat, gauge.Subcooling));
        // Shown without the pressure of the air, 2.01 and 10.17 bar absolute.
        Assert.Contains("0.99 bar(g), -10.0 °C", gauge.Description);
        gauge.Reference = PressureReference.Absolute;
        Assert.Contains("2.01 bar(a)", gauge.Description);
        (gauge.Units, gauge.Reference) = (ChartUnits.UnitedStates, PressureReference.Gauge);
        Assert.Contains("psig, 14.0 °F", gauge.Description);
        Assert.Contains("Superheat 14.4 °F", gauge.Description);
    });

    [Fact]
    public void The_gauge_finds_what_is_wrong()
    {
        Wpf.Run(_ =>
        {
            var gauge = Gauge();
            gauge.SuctionTemperature = -10.5;
            Assert.Equal(Tone.Danger, Assert.Single(gauge.Findings).Tone);
            (gauge.SuctionTemperature, gauge.SuperheatFrom, gauge.SuperheatTo) = (-7, 5, 10);
            Assert.Contains("too low", Assert.Single(gauge.Findings).Text);
            gauge.SuctionTemperature = 5;
            Assert.Contains("too high", Assert.Single(gauge.Findings).Text);
            (gauge.SuctionTemperature, gauge.LiquidTemperature) = (-3, 41);
            Assert.Contains("No subcooling", Assert.Single(gauge.Findings).Text);
            (gauge.LowPressure, gauge.HighPressure) = (gauge.HighPressure, gauge.LowPressure);
            Assert.Contains("wrong way", Assert.Single(gauge.Findings).Text);
            gauge.HighPressure = gauge.LowPressure;
            Assert.Contains("stands still", Assert.Single(gauge.Findings).Text);
            gauge.LowPressure = double.NaN;
            Assert.Contains("No signal", gauge.Description);
            Assert.DoesNotContain(gauge.Findings, f => f.Text.Contains("superheat", StringComparison.OrdinalIgnoreCase));
        });
    }

    [Fact]
    public void The_gauge_knows_the_critical_point() => Wpf.Run(window =>
    {
        var r = Refrigerant.Get("R744");
        var gauge = Show(window, new UiManifoldGauge { Refrigerant = r, LowPressure = 28, HighPressure = 92, SuctionTemperature = 0, LiquidTemperature = 34 });
        Assert.True(double.IsNaN(gauge.Subcooling));
        Assert.Contains("critical", Assert.Single(gauge.Findings).Text);
        Assert.True(gauge.ScaleOf(false).Max > 91);
    });

    [Fact]
    public void Every_refrigerant_has_scales_that_hold_the_usual_pressures() => Wpf.Run(window =>
    {
        foreach (var r in Refrigerant.All)
            foreach (var units in Enum.GetValues<ChartUnits>())
            {
                var gauge = Show(window, new UiManifoldGauge { Refrigerant = r, Units = units, LowPressure = r.DewPressure(-30), HighPressure = r.BubblePressure(28) }, 520, 380);
                var factor = units == ChartUnits.UnitedStates ? 14.503774 : 1;
                var (low, high) = (gauge.ScaleOf(true), gauge.ScaleOf(false));
                Assert.InRange((gauge.LowPressure - MoistAir.SeaLevel) * factor, low.Min, low.Max);
                Assert.InRange((gauge.HighPressure - MoistAir.SeaLevel) * factor, high.Min, high.Max);
                Assert.True(high.Max > low.Max, r.Name);
            }
    });

    [Fact]
    public void The_gauge_draws_at_any_size() => Wpf.Run(window =>
    {
        Assert.Contains("No refrigerant", Show(window, new UiManifoldGauge()).Description);
        foreach (var (width, height) in new[] { (40.0, 30.0), (150, 100), (900, 200), (200, 900) }) Show(window, Gauge(), width, height);
    });

    // ---- Registers ----

    private static RegisterBlock Block(ushort second = 0x41AC) => new(ModbusArea.HoldingRegister, 100, 0x0000, second, 215, 0xFFFE, 1, 2) { Unit = 5 };

    [Fact]
    public void The_viewer_chooses_with_keys_and_clicks() => Wpf.Run(window =>
    {
        var viewer = Show(window, new UiRegisterViewer { Block = Block() });
        Assert.Equal("unit 5 holding 100 uint16", viewer.SelectedAddress!.ToText());
        Press(viewer, Key.Down);
        Press(viewer, Key.Right);
        Assert.Equal("unit 5 holding 101 uint16 byteswapped", viewer.SelectedAddress.ToText());
        Press(viewer, Key.Home);
        viewer.Choose(Center(viewer.Cells.Single(c => c.Address.ToText() == "unit 5 holding 100 float32 swapped").Place));
        Assert.Contains("holding 100 float32 swapped: 21.5", viewer.Description);
        viewer.Choose(Center(viewer.Rows.Single(r => r.Number == 102).Place));
        Assert.Equal("unit 5 holding 102 float32 swapped", viewer.SelectedAddress.ToText());
        // The last register has no room for two.
        Press(viewer, Key.End);
        Assert.Equal("unit 5 holding 105 uint16", viewer.SelectedAddress.ToText());
        Press(viewer, Key.Down);
        Press(viewer, Key.Left);
        Assert.Equal("unit 5 holding 105 uint16", viewer.SelectedAddress.ToText());

        static Point Center(Rect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);
    });

    [Fact]
    public void The_viewer_marks_what_fits_and_what_changed() => Wpf.Run(window =>
    {
        var viewer = Show(window, new UiRegisterViewer { Block = Block(), Expected = 21.5 });
        Assert.Contains("unit 5 holding 100 float32 swapped", viewer.Matches.Select(m => m.Address.ToText()));
        Assert.Contains(viewer.Matches, m => m is { Address.Number: 102, Scale: 0.1 });
        Assert.Contains("ways to read give 21.5", viewer.Description);
        viewer.Expected = 9876;
        Assert.Empty(viewer.Matches);
        Assert.Contains("No register gives 9876", viewer.Description);
        viewer.Expected = 0; // nearly everything holds a zero
        Assert.Empty(viewer.Matches);
        Assert.False(viewer.IsMarkedAsChanged(101));
        viewer.SelectedAddress = ModbusAddress.Parse("unit 5 holding 102 int16");
        viewer.Block = Block(0x41AD);
        Assert.True(viewer.IsMarkedAsChanged(101));
        Assert.False(viewer.IsMarkedAsChanged(100));
        Assert.Equal(102, viewer.SelectedAddress.Number);
        // Other registers start anew.
        viewer.Block = new RegisterBlock(ModbusArea.InputRegister, 0, 1);
        Assert.Equal("input 0 uint16", viewer.SelectedAddress.ToText());
        Assert.False(viewer.IsMarkedAsChanged(0));
        viewer.Block = null;
        Assert.Equal("No registers", viewer.Description);
    });

    [Fact]
    public void A_long_list_follows_the_choice() => Wpf.Run(window =>
    {
        var viewer = Show(window, new UiRegisterViewer { Block = new RegisterBlock(ModbusArea.HoldingRegister, 0, Enumerable.Range(0, 200).Select(i => (ushort)i)) });
        Assert.DoesNotContain(viewer.Rows, r => r.Number == 150);
        viewer.SelectedAddress = ModbusAddress.Parse("holding 150");
        Wpf.Settle();
        Assert.Contains(viewer.Rows, r => r.Number == 150);
        Press(viewer, Key.PageUp);
        Assert.Contains(viewer.Rows, r => r.Number == viewer.SelectedAddress.Number);
        foreach (var (width, height) in new[] { (60.0, 40.0), (300, 500), (900, 100) }) Show(window, viewer, width, height);
    });

    // ---- Bus ----

    private static DeviceStatus Device(string key, double milliseconds, int failures = 0, bool isGone = false)
    {
        var device = new DeviceStatus(key);
        for (var i = 0; i < 20; i++)
            if (i < failures) device.AddFailure("Lost"); else device.AddAnswer(TimeSpan.FromMilliseconds(milliseconds));
        if (isGone) device.AddFailure("Gone");
        return device;
    }

    [Fact]
    public void The_bus_judges_each_device() => Wpf.Run(window =>
    {
        ObservableCollection<DeviceStatus> devices = [Device("Unit 1", 20), Device("Unit 2", 20, 3), Device("Unit 3", 400), Device("Unit 4", 20, 0, true), new("Unit 5")];
        var bus = Show(window, new UiBusStatus { Label = "Line", Devices = devices, SlowAfter = 200 });
        Assert.Equal([Tone.Success, Tone.Warning, Tone.Warning, Tone.Danger, Tone.Neutral], devices.Select(d => bus.Judge(d).Tone));
        Assert.Equal("3 of 5 answer. Unit 2: Answers not always. Unit 3: Slow. Unit 4: Gone", bus.Description);
        devices[3].AddAnswer(TimeSpan.FromMilliseconds(5));
        Assert.StartsWith("4 of 5 answer", bus.Description);
        bus.MaximumFailures = 50;
        Assert.DoesNotContain("Unit 2", bus.Description);
        devices.Add(Device("Unit 6", 20));
        Assert.StartsWith("5 of 6 answer", bus.Description);
        devices.Clear();
        Assert.Equal("No devices", bus.Description);
        foreach (var (width, height) in new[] { (40.0, 30.0), (250, 100), (1200, 60) }) Show(window, new UiBusStatus { Devices = [Device("Unit 1", 20), Device("Unit 2", 3, 5)] }, width, height);
    });

    [Fact]
    public void The_bus_is_as_high_as_its_devices() => Wpf.Run(window =>
    {
        ObservableCollection<DeviceStatus> devices = [Device("Unit 1", 20)];
        var bus = new UiBusStatus { Devices = devices, VerticalAlignment = VerticalAlignment.Top };
        window.Content = bus;
        Wpf.Settle();
        var one = bus.ActualHeight;
        for (var i = 2; i < 6; i++) devices.Add(Device($"Unit {i}", 20));
        Wpf.Settle();
        Assert.True(bus.ActualHeight > one * 1.8);
    });
}
