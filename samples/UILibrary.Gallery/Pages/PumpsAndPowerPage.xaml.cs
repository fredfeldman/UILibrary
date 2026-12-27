using System.Windows.Controls;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Gallery.Pages;

public partial class PumpsAndPowerPage : UserControl
{
    public PumpsAndPowerPage()
    {
        InitializeComponent();
        MakePump();
        MakeProgram();
        MakeEnergy();
        MakeMeters();
    }

    private void MakePump()
    {
        Pump.OtherSpeeds = [0.6, 0.8, 1];
        Pump.NpshAvailable = 4.5;
        Pump.Pump = new PumpCurve("P1", [
            new(0, 24) { Power = 1.1, Efficiency = 0, NpshRequired = 1.4 }, new(15, 23.8) { Power = 1.75, Efficiency = 0.52, NpshRequired = 1.5 }, new(30, 22.3) { Power = 2.45, Efficiency = 0.74, NpshRequired = 1.9 },
            new(42, 19.6) { Power = 2.8, Efficiency = 0.8, NpshRequired = 2.5 }, new(52, 16.2) { Power = 3, Efficiency = 0.765, NpshRequired = 3.4 }, new(65, 10.2) { Power = 3.1, Efficiency = 0.58, NpshRequired = 5.2 }]);
        Detail.ItemsSource = Enum.GetValues<PumpDetail>();
        Valve.ValueChanged += (_, _) => SetPipes();
        SetPipes();

        // A valve that closes makes the same flow cost more head.
        void SetPipes() => Pump.Pipes = new SystemCurve(4, 45 * Valve.Value, 19);
    }

    /// <summary>Thirty times as fast as a real one, so that something happens.</summary>
    private sealed class FastClock : TimeProvider
    {
        private long _ahead;
        public void GoOn(TimeSpan time) => _ahead += (long)(time.TotalSeconds * TimestampFrequency);
        public override long GetTimestamp() => base.GetTimestamp() * 30 + _ahead;
    }

    private void MakeProgram()
    {
        var clock = new FastClock();
        var run = new ProgramRun(new SetpointProgram("Thaw fish", -18,
            new ProgramSegment("Warm up", TimeSpan.FromMinutes(40), 8) { WaitsForValue = true }, new ProgramSegment("Thaw", TimeSpan.FromMinutes(90)),
            new ProgramSegment("Even out", TimeSpan.FromMinutes(45), 4), new ProgramSegment("Keep cold", TimeSpan.FromMinutes(60), 1) { IsJump = true }), clock) { Tolerance = 0.5 };
        Program.Run = run;
        var room = -18.0;
        Start.Click += (_, _) => { run.Stop(); room = -18; run.Start(); };
        Hold.Click += (_, _) => { if (run.State == ProgramState.Held) run.Resume(); else run.Hold(); };
        Skip.Click += (_, _) => run.Skip();

        // A room that follows its setpoint slowly.
        var isBusy = false;
        run.PropertyChanged += (_, _) =>
        {
            Hold.Content = run.State == ProgramState.Held ? "Go on" : "Hold";
            if (isBusy || !run.IsActive || run.State == ProgramState.Held) return;
            isBusy = true;
            room += (run.Setpoint - room) * 0.09;
            run.Actual = room;
            isBusy = false;
        };
        run.Start();
        for (var i = 0; i < 220; i++) { clock.GoOn(TimeSpan.FromSeconds(30)); run.Update(); }
    }

    private void MakeEnergy() => Energy.Flow = new EnergyFlow(
        new("Grid", "Main panel", 41200), new("Solar", "Main panel", 9800),
        new("Main panel", "Refrigeration", 27400), new("Main panel", "Ventilation", 8200), new("Main panel", "Lighting", 6900), new("Main panel", "Bakery", 6300),
        new("Refrigeration", "Compressors", 21500), new("Refrigeration", "Fans", 3600), new("Refrigeration", "Defrost", 2300),
        new("Ventilation", "Supply air", 4900), new("Ventilation", "Exhaust air", 3300));

    private void MakeMeters()
    {
        var limits = new PowerLimits { NominalVoltage = 230, MaximumCurrent = 160, MinimumPowerFactor = 0.9, MaximumDemand = 80 };
        var good = new PowerReadings { Frequency = 50.01, Energy = 184_207 };
        good.Phases[0].Set(231.4, 104.2, 22.9, 7.1);
        good.Phases[1].Set(229.8, 98.7, 21.6, 6.8);
        good.Phases[2].Set(230.9, 110.5, 24.2, 7.7);
        var demand = new PowerDemand();
        for (var i = 0; i <= 200; i++) demand.Add(new DateTime(2026, 3, 12, 9, 0, 0).AddMinutes(i), 62 + 9 * Math.Sin(i / 30.0));
        (Good.Limits, Good.Readings, Good.Demand) = (limits, good, demand);

        var bad = new PowerReadings { Frequency = 49.98 };
        bad.Phases[0].Set(228.1, 61.3, 11.4, 7.9);
        bad.Phases[1].Set(203.6, 74.9, 12.3, 8.8);
        bad.Phases[2].Set(230.2, 58.8, 11.0, 7.7);
        (Bad.Limits, Bad.Readings) = (limits, bad);
    }
}
