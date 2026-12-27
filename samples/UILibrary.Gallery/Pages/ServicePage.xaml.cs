using System.Windows.Controls;
using UILibrary.Data;
using UILibrary.Data.Modbus;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Gallery.Pages;

public partial class ServicePage : UserControl
{
    public ServicePage()
    {
        InitializeComponent();
        MakeHeat();
        MakeManifold();
        MakeRegisters();
        MakeBus();
    }

    private void MakeHeat()
    {
        Outside.ValueChanged += (_, _) => Show();
        Fan.ValueChanged += (_, _) => Show();
        Show();

        void Show() => Heat.Heat = new PanelHeat(new PanelBox(800, 2000, 400) { IsAgainstWall = true }, Outside.Value, 45,
            new HeatSource("Drive 11 kW", 260), new HeatSource("Power supply 24 V", 38), new HeatSource("Contactor", 6) { Count = 6, Load = 70 },
            new HeatSource("Circuit breaker", 4) { Count = 9, Load = 60 }, new HeatSource("Controller", 12), new HeatSource("I/O module", 4) { Count = 3 })
        { Airflow = Fan.Value, Humidity = 45, ColdestOutside = 5 };
    }

    private void MakeManifold()
    {
        Refrigerant.ItemsSource = UILibrary.Wpf.Instruments.Refrigerant.All;
        Refrigerant.SelectionChanged += (_, _) =>
        {
            if (Refrigerant.SelectedItem is not Refrigerant chosen) return;
            Manifold.Refrigerant = chosen;
            // The same temperatures for each: -6 °C in the evaporator and 40 °C in the condenser.
            Manifold.LowPressure = chosen.DewPressure(-6);
            Manifold.HighPressure = chosen.CriticalTemperature > 45 ? chosen.BubblePressure(40) : 92;
        };
        Refrigerant.SelectedItem = UILibrary.Wpf.Instruments.Refrigerant.Get("R134a");
    }

    private void MakeRegisters()
    {
        var turn = 0;
        Expected.ValueChanged += (_, _) => Registers.Expected = (double?)Expected.Value ?? double.NaN;
        Read.Click += (_, _) => Show();
        Show();
        Registers.Expected = 21.5;
        Registers.SelectedAddress = ModbusAddress.Parse("unit 5 holding 104 float32 swapped");

        // A float with its registers the other way round, as many meters send it.
        void Show()
        {
            var bits = BitConverter.SingleToUInt32Bits(21.5f + turn * 0.3f);
            Registers.Block = new RegisterBlock(ModbusArea.HoldingRegister, 100, 0x4D45, 0x5445, 0x5220, (ushort)(0x0204 + turn), (ushort)bits, (ushort)(bits >> 16), 2304, 0xFFEC, 500, 0,
                0x0001, (ushort)(0x86A0 + turn * 7), 0x8003, 65535, 17, 0) { Unit = 5 };
            turn++;
        }
    }

    private void MakeBus()
    {
        var random = new Random(5);
        var start = new DateTime(2026, 3, 12, 14, 3, 0);
        DeviceStatus Make(string key, string name, double milliseconds, double lost, bool isGone = false)
        {
            var device = new DeviceStatus(key) { Name = name };
            for (var i = 0; i < 60; i++)
                if (random.NextDouble() < lost || isGone && i > 40) device.AddFailure($"{key} does not answer.");
                else device.AddAnswer(TimeSpan.FromMilliseconds(milliseconds * (0.8 + 0.5 * random.NextDouble())), start.AddSeconds(i));
            return device;
        }
        Bus.Devices = [Make("Unit 1", "Compressor pack", 28, 0), Make("Unit 2", "Cold room 1", 45, 0), Make("Unit 3", "Cold room 2", 46, 0.18), Make("Unit 5", "Energy meter", 170, 0), Make("Unit 7", "Gas detector", 40, 0, true)];
    }
}
