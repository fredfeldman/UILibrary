using System.Windows.Controls;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Gallery.Pages;

public partial class MotorHealthPage : UserControl
{
    private readonly Random _random = new(5);

    public MotorHealthPage()
    {
        InitializeComponent();
        Load.Model = Compressor();
        Stop.Click += (_, _) => Go(0);
        Run.Click += (_, _) => Go(20);
        Overload.Click += (_, _) => Go(29);
        Starts.Log = Fans();
        Good.Click += (_, _) => Start(Starts.Log, 4, 66);
        Heavy.Click += (_, _) => Start(Starts.Log, 7.5, 68);
        Drive.Trend = Bearing("Pump 2, drive end", 0.021, "New bearing");
        Fan.Trend = Bearing("Fan 3, far end", 0, "Balanced");
    }

    /// <summary>Two starts, a time at the rated current, and then too much load.</summary>
    private MotorThermalModel Compressor()
    {
        var model = new MotorThermalModel(22, TimeSpan.FromMinutes(12), TimeSpan.FromMinutes(36)) { StartingCurrent = 132, StartTime = TimeSpan.FromSeconds(4), MaximumStarts = 6 };
        var at = new DateTime(2026, 3, 4, 9, 0, 0);
        for (var second = 0; second <= 45 * 60; second += 2)
        {
            var minute = second / 60.0;
            var isOn = minute is > 2 and < 14 or > 19;
            var isStarting = isOn && (minute - 2 < 0.07 || minute is > 19 and < 19.07);
            model.Add(at.AddSeconds(second), !isOn ? 0 : isStarting ? 132 : (minute < 41.5 ? 20 : 26.5) + _random.NextDouble() * 0.6);
        }
        return model;
    }

    private void Go(double current)
    {
        var model = Load.Model!;
        var from = model.Time!.Value;
        var isStart = current > 0 && !model.IsRunning;
        for (var second = 2; second <= 120; second += 2) model.Add(from.AddSeconds(second), isStart && second <= 4 ? 132 : current);
    }

    private MotorStartLog Fans()
    {
        var log = new MotorStartLog(11) { Protection = TripCurve.FromMultiples("F3, class 10", 11, [new(1.2, 600), new(1.5, 110), new(2, 52), new(3, 24), new(4, 15), new(6, 8.6), new(7.2, 7)]) };
        for (var i = 0; i < 22; i++) Start(log, 3.7 + _random.NextDouble() * 0.5, 64 + _random.NextDouble() * 3);
        Start(log, 6.4, 66);
        return log;
    }

    private void Start(MotorStartLog log, double seconds, double highest)
    {
        var at = log.Starts.Count == 0 ? new DateTime(2026, 3, 1, 6, 0, 0) : log.Starts[^1].Start.AddHours(5);
        log.Add(at.AddSeconds(-0.05), 0);
        // The current stays high until the motor is close to its speed.
        log.AddRange(Enumerable.Range(0, (int)((seconds * 1.4 + 2) / 0.05)).Select(i => i * 0.05).Select(s =>
            new TrendPoint(at.AddSeconds(s), s < 0.05 ? highest * 0.6 : 9.4 + (highest - 9.4) * (1 - 0.12 * s / seconds) / (1 + Math.Exp((s - seconds * 0.93) * 9 / Math.Sqrt(seconds))) + _random.NextDouble() * 0.5)));
        log.Add(at.AddHours(3), 0);
    }

    private VibrationTrend Bearing(string name, double perDay, string repair)
    {
        var trend = new VibrationTrend(name, VibrationZones.Of(MachineSize.Medium, isFlexible: false));
        var start = new DateTime(2025, 9, 1, 8, 0, 0);
        trend.AddRange(Enumerable.Range(0, 92).Select(i => new TrendPoint(start.AddDays(2 * i),
            (i < 38 ? 1.7 + i * i * 0.0014 : 0.9 + Math.Max(i - 58, 0) * 2 * perDay) + _random.NextDouble() * 0.14)));
        trend.AddRepair(start.AddDays(75), repair);
        return trend;
    }
}
