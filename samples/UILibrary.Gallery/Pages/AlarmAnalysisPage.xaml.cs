using System.Windows.Controls;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Gallery.Pages;

public partial class AlarmAnalysisPage : UserControl
{
    public AlarmAnalysisPage()
    {
        InitializeComponent();
        MakeAlarms();
        MakeTrip();
    }

    // Two days of made-up history: a door contact that chatters, a power dip that brings a flood, and one alarm that nobody repairs.
    private void MakeAlarms()
    {
        var random = new Random(4);
        var end = new DateTime(2026, 3, 12, 12, 0, 0);
        var start = end.AddDays(-2);
        var records = new List<AlarmRecord>();
        string[] usual = ["Low suction pressure", "Room too warm", "Defrost took too long", "Condenser fan fault", "High superheat", "Oil level low", "Ice on the evaporator", "Pump P2 tripped", "Battery low", "Filter dirty", "No answer from meter"];
        for (var i = 0; i < 70; i++) Add(usual[(int)(usual.Length * Math.Pow(random.NextDouble(), 1.8))], start.AddMinutes(random.NextDouble() * 2880), random.Next(2, 90));
        foreach (var hour in new[] { 7.3, 15.8, 31.2, 40.5 })
            for (var i = 0; i < 9; i++) Add("Door open too long", start.AddHours(hour).AddSeconds(i * 14), 0.1);
        for (var i = 0; i < 34; i++) Add(i % 4 == 0 ? "Phase missing" : usual[i % usual.Length], start.AddHours(26).AddSeconds(i * 25), 12);
        records.Add(new("Gas sensor out of date", AlarmSeverity.Warning, start.AddHours(5)));

        Statistics.Period = TimeSpan.FromDays(2);
        Statistics.End = end;
        Statistics.Records = records;
        var statistics = Statistics.Statistics!;
        Pareto.Items = statistics.Pareto;
        Details.ItemsSource = statistics.Alarms;

        void Add(string name, DateTime time, double minutes) => records.Add(new(name, AlarmSeverity.Alarm, time) { ClearedAt = time.AddMinutes(minutes) });
    }

    private void MakeTrip()
    {
        SequenceSource pack = new("Compressor pack") { Uncertainty = TimeSpan.FromMilliseconds(5) }, air = new("Ventilation") { Uncertainty = TimeSpan.FromMilliseconds(40) };
        var zero = new DateTime(2026, 3, 12, 14, 3, 7).AddMilliseconds(214);
        SequenceEvent At(double ms, string tag, string name, string state, SequenceSource source, bool isTrip = false) => new(zero.AddMilliseconds(ms), name, state, source) { Tag = tag, IsTrip = isTrip };
        var events = new EventSequence();
        events.Add(
            At(-95_300, "-B7", "Outdoor temperature", "Above 38 °C", air), At(-4_120, "-M21", "Condenser fan 1", "Overload", air), At(-18, "-F21", "Condenser fans", "Tripped", air, true),
            At(0, "-B1", "High pressure", "Tripped", pack, true), At(6, "-K1", "Compressor 1", "Off", pack), At(9, "-K2", "Compressor 2", "Off", pack), At(38, "-Y1", "Liquid line valve", "Closed", pack),
            At(412, "-P1", "Horn", "On", pack), At(2_655, "-B3", "No oil pressure", "Tripped", pack, true), At(31_870, "-S9", "Horn", "Silenced", pack), At(184_020, "-B1", "High pressure", "Reset", pack));
        Sequence.Sequence = events;
        Ahead.ValueChanged += (_, e) => air.ClockAhead = TimeSpan.FromMilliseconds(e.NewValue);
    }
}
