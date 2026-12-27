using System.Windows.Controls;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Gallery.Pages;

public partial class RecordsPage : UserControl
{
    public RecordsPage()
    {
        InitializeComponent();
        Record.Record = Room();
        Record.SelectedDay = new(2026, 3, 11);
        Sign.Click += (_, _) =>
        {
            if (Record.SelectedDay is { } day) Record.Record!.Sign(day, "You", Remark.Text.Length > 0 ? Remark.Text : null);
        };
        Print.Click += (_, _) => Record.Record!.CreateReport(Record.ShownMonth, Record.Days[^1].Date).Print();
        Defrosts.Log = Cooler();
        Refrigerant.Today = new(2026, 6, 10);
        Refrigerant.Log = Circuit();
        Added.Click += (_, _) => Refrigerant.Log.Add(new(Refrigerant.Today.Value, RefrigerantWork.Addition, 3));
        Tested.Click += (_, _) => Refrigerant.Log.Add(new(Refrigerant.Today.Value, RefrigerantWork.FirstTest));
    }

    /// <summary>A month with two defrosts a day, a door that stayed open, and a logger that was off.</summary>
    private static TemperatureRecord Room()
    {
        var random = new Random(3);
        var record = new TemperatureRecord("Cold room 1", 0, 5);
        var start = new DateTime(2026, 3, 1);
        record.AddRange(Enumerable.Range(0, 288 * 22 + 170).Select(i => start.AddMinutes(5 * i)).Where(t => t.Day != 17 || t.Hour is < 6 or > 13).Select(t =>
        {
            var value = 2.6 + 0.5 * Math.Sin(t.TimeOfDay.TotalHours * 5) + random.NextDouble() * 0.3;
            var minutes = t.TimeOfDay.TotalMinutes % 720 - 150; // since the last defrost
            if (minutes >= 0) value += 3.1 * Math.Exp(-minutes / 14);
            var open = (t - new DateTime(2026, 3, 11, 13, 40, 0)).TotalMinutes;
            if (open >= 0) value += open < 95 ? open / 95 * 6.5 : 6.5 * Math.Exp((95 - open) / 40);
            return new TrendPoint(t, value);
        }));
        for (var day = 1; day <= 20; day++)
            if (day != 11) record.Sign(new(2026, 3, day), day % 7 < 3 ? "M. Berg" : "J. Lund", day == 17 ? "Logger without power" : null, start.AddDays(day).AddHours(8));
        return record;
    }

    /// <summary>Two weeks with four defrosts a day. The last one did not get warm enough.</summary>
    private static DefrostLog Cooler()
    {
        var random = new Random(8);
        var log = new DefrostLog(endTemperature: 8, longestHeating: TimeSpan.FromMinutes(30)) { RoomMaximum = -14 };
        var start = new DateTime(2026, 3, 1, 2, 0, 0);
        for (var n = 0; n < 26; n++)
        {
            var at = start.AddHours(6 * n);
            var isLast = n == 25;
            double coil = -27, room = -20.5, ice = isLast ? 26 : 9 + random.NextDouble() * 5, heating = 0, waiting = 0;
            var phase = DefrostPhase.Cooling;
            for (var minute = -10.0; minute < 75; minute += 0.5)
            {
                phase = minute < 0 ? DefrostPhase.Cooling : minute < 2 ? DefrostPhase.PumpDown
                    : phase is DefrostPhase.PumpDown or DefrostPhase.Heating && coil < 8 && heating < 30 ? DefrostPhase.Heating
                    : (waiting += 0.5) <= 4 ? DefrostPhase.Dripping : waiting <= 6.5 ? DefrostPhase.FanDelay : DefrostPhase.Cooling;
                log.Add(at.AddMinutes(minute), phase, coil + random.NextDouble() * 0.2, room + random.NextDouble() * 0.15);
                if (phase == DefrostPhase.Heating)
                {
                    heating += 0.5;
                    // The ice melts at 0 °C, and takes most of the heat.
                    if (coil < -0.5) coil += isLast ? 1.5 : 2.6; else if (ice > 0) (ice, coil) = (ice - (isLast ? 0.45 : 1), Math.Min(coil + 0.04, 0.6)); else coil += 0.9;
                    room += 0.11;
                }
                else if (phase is DefrostPhase.Dripping or DefrostPhase.PumpDown) room += 0.06;
                else if (phase == DefrostPhase.FanDelay) coil += (-24 - coil) * 0.25;
                else (coil, room) = (coil + (-27 - coil) * 0.12, room + (-20.5 - room) * 0.045);
            }
        }
        return log;
    }

    private static RefrigerantLog Circuit()
    {
        var log = new RefrigerantLog("Rack A", "R448A", 160, LeakRules.UnitedStates(ApplianceKind.CommercialRefrigeration));
        log.Add(new(new(2025, 4, 8), RefrigerantWork.Installation, 160) { Person = "M. Berg" });
        log.Add(new(new(2025, 11, 20), RefrigerantWork.Addition, 9) { Person = "M. Berg" });
        log.Add(new(new(2026, 2, 16), RefrigerantWork.Addition, 14) { Person = "J. Lund" });
        log.Add(new(new(2026, 5, 18), RefrigerantWork.Addition, 12) { Person = "J. Lund", Remark = "Flare nut at the receiver" });
        return log;
    }
}
