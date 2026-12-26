using System.Windows;
using System.Windows.Controls;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Gallery.Pages;

public partial class PanelPage : UserControl
{
    public PanelPage()
    {
        InitializeComponent();
        // Shapes like those of real devices, with numbers that belong to none.
        Point[] earliest = [new(1.15, 7200), new(1.5, 60), new(2.5, 9), new(4, 3), new(6, 1.4), new(6, 0.012), new(200, 0.008)];
        Point[] latest = [new(1.4, 7200), new(2, 200), new(3, 45), new(5, 12), new(10, 4), new(10, 0.025), new(200, 0.015)];
        Trips.Curves.Add(TripCurve.FromMultiples("Breaker Q1, 32 A", 32, earliest, latest));
        Trips.Curves.Add(new TripCurve("Fuse F0, 100 A", [new(170, 7200), new(220, 600), new(300, 100), new(450, 14), new(700, 1.8), new(1000, 0.35), new(1600, 0.05), new(3000, 0.01)],
            [new(200, 7200), new(260, 600), new(360, 100), new(540, 14), new(840, 1.8), new(1200, 0.35), new(1950, 0.05), new(3700, 0.01)]));
        Trips.Loads.Add(LoadCurve.Motor("Motor M1", ratedCurrent: 24, startingCurrent: 150, startSeconds: 1.2));

        string[] phases = ["L1", "L2", "L3"];
        double[] volts = [230, 226, 233], amperes = [23.5, 21.8, 24.6];
        for (var i = 0; i < 3; i++) Supply.Phasors.Add(new Phasor("U " + phases[i], volts[i], -120 * i + i));
        for (var i = 0; i < 3; i++) Supply.Phasors.Add(new Phasor("I " + phases[i], amperes[i], -120 * i - 32 - i * 2, isCurrent: true));

        var amplitudes = new double[25];
        amplitudes[0] = 31;
        foreach (var (order, share) in new[] { (3, 0.012), (5, 0.36), (7, 0.17), (11, 0.075), (13, 0.045), (17, 0.031), (19, 0.024), (23, 0.017), (25, 0.013) }) amplitudes[order - 1] = share * 31;
        Drive.Amplitudes = amplitudes;
        foreach (var limit in new[] { new HarmonicLimit(5, 40), new HarmonicLimit(7, 15), new HarmonicLimit(11, 10), new HarmonicLimit(13, 8) }) Drive.OrderLimits.Add(limit);

        MoistAir outside = MoistAir.FromHumidity(33, 45), back = MoistAir.FromHumidity(25, 50);
        Air.Points.Add(new AirPoint("Outside", outside));
        Air.Points.Add(new AirPoint("Mixed", MoistAir.Mix(outside, 1, back, 2)!));
        Air.Points.Add(new AirPoint("Cooler", MoistAir.FromHumidity(12, 95)));
        Air.Points.Add(new AirPoint("Heater", MoistAir.FromWater(17, MoistAir.FromHumidity(12, 95).Water)));
        Air.Points.Add(new AirPoint("Room", back));

        SchedulePeriod Period(int from, int to, double value = 1) => new(TimeSpan.FromHours(from), TimeSpan.FromHours(to), value);
        DayOfWeek[] work = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday];
        var rooms = new WeekSchedule();
        rooms.Set(work, Period(6, 8, 20), Period(8, 17, 21.5), Period(17, 20, 19));
        rooms.Set([DayOfWeek.Saturday], Period(9, 13, 20));
        rooms.Exceptions.Add(new ScheduleException("Christmas", new DateOnly(2026, 12, 25), new DateOnly(2026, 12, 26)));
        rooms.Exceptions.Add(new ScheduleException("Open day", new DateOnly(2027, 1, 16), periods: [Period(8, 18, 21.5)]));
        Rooms.Schedule = rooms;
        Rooms.OffText = "15 °C";
        Rooms.Now = new DateTime(2026, 12, 16, 10, 40, 0);
        Rooms.Select(rooms[DayOfWeek.Thursday], rooms[DayOfWeek.Thursday].Periods[1]);

        var defrost = new WeekSchedule();
        defrost.Set(Enum.GetValues<DayOfWeek>(), new[] { 4, 10, 16, 22 }.Select(hour => new SchedulePeriod(TimeSpan.FromHours(hour), TimeSpan.FromHours(hour) + TimeSpan.FromMinutes(40))));
        Defrost.Schedule = defrost;
        Defrost.Now = Rooms.Now;
    }
}
