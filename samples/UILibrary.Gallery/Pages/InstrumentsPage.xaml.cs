using System.Windows.Controls;
using System.Windows.Threading;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Gallery.Pages;

public partial class InstrumentsPage : UserControl
{
    private readonly TrendSeries _discharge = new("Discharge"), _suction = new("Suction"), _oil = new("Oil");
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(0.5) };
    private readonly AlarmItem _pressure, _overload, _level, _load;
    private readonly AlarmLog _log = new();
    private DateTime _time = DateTime.Now.AddMinutes(-2);
    private int _step;

    public InstrumentsPage()
    {
        InitializeComponent();
        foreach (var series in new[] { _discharge, _suction, _oil }) { Trend.Series.Add(series); Strip.Series.Add(series); }
        AddColdRoom();
        SuctionLine.Values = _suction;
        Sensors.ItemsSource = Rooms();
        AddZones();
        foreach (var (name, value) in new[] { ("Compressor", 58.4), ("Condenser fan", 21.7), ("Evaporator fan", 17.2), ("Pump 1", 33.9), ("Pump 2", 12.5) })
            Energy.Items.Add(new BarItem(name, value));
        // Two minutes of history, ending with one tile of each state. The last four alarms follow the simulation.
        var clock = new Clock(this);
        AlarmItem fault = new("Drive fault", clock: clock), filter = new("Filter service due", AlarmSeverity.Warning, clock);
        (_pressure, _overload) = (new("High discharge pressure", clock: clock) { Limit = 25, Unit = "bar", Format = "0.0" }, new("Motor overload", clock: clock));
        (_level, _load) = (new("Low receiver level", AlarmSeverity.Warning, clock), new("High motor load", AlarmSeverity.Warning, clock));
        foreach (var alarm in new[] { new AlarmItem("Emergency stop", clock: clock), fault, filter, new AlarmItem("Phase loss", clock: clock), _pressure, _overload, _level, _load }) Alarms.Alarms.Add(alarm);
        _log.Watch(Alarms.Alarms);
        History.Records = _log.Records;
        for (var i = 0; i < 240; i++)
        {
            Step();
            if (i == 40) filter.IsActive = true;
            if (i is 205 or 215) fault.IsActive = i == 205;
            if (i % 24 == 0 && i < 200) Alarms.AcknowledgeAll();
        }
        _timer.Tick += (_, _) => { if (Live.IsChecked == true) Step(); };
        IsVisibleChanged += (_, _) => _timer.IsEnabled = IsVisible;
    }

    // The simulation's time, so that the history fits the charts.
    private sealed class Clock(InstrumentsPage page) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new DateTimeOffset(page._time).ToUniversalTime();
    }

    // Three days of a cold room with four defrosts a day, up to 17:20 today.
    private void AddColdRoom()
    {
        TrendSeries room = new("Room"), coil = new("Coil");
        for (var time = DateTime.Today.AddDays(-2); time <= DateTime.Today.AddHours(17.34); time = time.AddMinutes(2))
        {
            var hours = (time - DateTime.Today.AddDays(-2)).TotalHours;
            var since = (hours + 3) % 6; // hours since a defrost began
            var heat = since < 0.5 ? since / 0.5 : Math.Exp(-(since - 0.5) * 2.5);
            var cycle = Math.Sin(hours * 9);
            room.Add(time, -20 + 3.5 * heat + 0.7 * cycle + 0.4 * Math.Sin(hours / 5));
            coil.Add(time, -27 + 36 * heat + 1.2 * cycle);
        }
        Round.Series.Add(room);
        Round.Series.Add(coil);
    }

    public sealed record Room(string Name, double[] Temperatures, double[] Energy)
    {
        public double? Now => double.IsFinite(Temperatures[^1]) ? Temperatures[^1] : null;
    }

    // The third room warms up at the end, and the sensor of the fourth was off for a while.
    private static Room[] Rooms() => [.. new[] { "Meat", "Fish", "Ice cream", "Vegetables" }.Select((name, n) => new Room(name,
        [.. Enumerable.Range(0, 96).Select(i => n == 3 && i is > 40 and < 55 ? double.NaN
            : -20 + n * 0.8 + 1.2 * Math.Sin(i * 0.7 + n) + (i % 24 < 3 ? 3 : 0) + (n == 2 && i > 80 ? (i - 80) * 0.6 : 0))],
        [.. Enumerable.Range(0, 24).Select(h => 3 + n * 0.5 + 2 * Math.Sin((h - 8) * Math.PI / 12) + (h % 6 == 0 ? 2.5 : 0))]))];

    // Fifteen made-up zones: five evaporating ranges, each with low, normal and high lift.
    private void AddZones()
    {
        double[][] edges = [[-30, 20, 25, 34, 40], [-20, 20, 28, 44, 54], [-10, 22, 32, 51, 64], [0, 26, 37, 57, 70], [10, 32, 42, 59, 70], [20, 38, 45, 58, 66]];
        string[] ranges = ["Deep freeze", "Low temp.", "Medium temp.", "High temp.", "Air conditioning"], lifts = ["low lift", "normal", "high lift"];
        for (var i = 0; i < 15; i++)
        {
            int column = i % 5, lift = i / 5;
            double[] a = edges[column], b = edges[column + 1];
            var tone = lift == 1 ? Tone.Success : lift == 2 && (column is 0 or 4) ? Tone.Danger : Tone.Warning;
            Envelope.Zones.Add(new EnvelopeZone
            {
                Name = $"{ranges[column]}, {lifts[lift]}", Tone = tone, Points = [new(a[0], a[lift + 1]), new(b[0], b[lift + 1]), new(b[0], b[lift + 2]), new(a[0], a[lift + 2])],
                Limits =
                {
                    new("Speed", lift == 1 ? $"30 to {70 + column * 5} Hz" : lift == 0 ? $"30 to {50 + column * 5} Hz" : $"{50 - column * 2} to {60 + column * 5} Hz"),
                    new("Superheat", $"{5 + lift} to {25 - lift * 5} K"),
                    new("Run time", tone == Tone.Danger ? "max 5 min" : tone == Tone.Warning ? "max 60 min" : "no limit"),
                },
            });
        }
    }

    private void OnPreviousChart(object sender, System.Windows.RoutedEventArgs e) => Round.ShowPrevious();
    private void OnNextChart(object sender, System.Windows.RoutedEventArgs e) => Round.ShowNext();

    // Waves instead of random numbers, so that snapshots stay comparable.
    private void Step()
    {
        var t = _step++ * 0.05;
        _time = _time.AddSeconds(0.5);
        var load = 0.68 + 0.2 * Math.Sin(t * 0.6) + 0.06 * Math.Sin(t * 2.3);
        _discharge.Add(_time, 15 + 14 * load + 0.4 * Math.Sin(t * 7));
        _suction.Add(_time, 7 - 3 * load + 0.2 * Math.Sin(t * 5));
        _oil.Add(_time, 13 + 2 * Math.Sin(t * 0.4));
        Envelope.SetOperatingPoint(-5 + 17 * Math.Sin(t * 0.37), 46 + 16 * Math.Sin(t * 0.23));
        Discharge.Value = 45 + 80 * load;
        Speed.Value = 6000 * load;
        Receiver.Value = 55 - 30 * Math.Sin(t * 0.3);
        Power.Value = 22 * load;
        Load.Value = 100 * load;
        Valve.Value = 50 + 35 * Math.Sin(t * 0.5);
        Alarm.IsOn = _discharge[^1].Value > 25;
        _pressure.Value = _discharge[^1].Value;
        _overload.IsActive = Load.Value > 92;
        _level.IsActive = Receiver.Value < 30;
        _load.IsActive = Load.Value > 85;
    }
}
