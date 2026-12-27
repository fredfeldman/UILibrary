using System.IO;
using System.Windows;
using System.Windows.Input;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Wpf.Tests;

public class RecordTests
{
    private static T Show<T>(Window window, T control, double width = 760, double height = 480) where T : FrameworkElement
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

    // ---- Temperature record ----

    private static readonly DateTime Start = new(2026, 1, 10);
    private static readonly DateOnly First = new(2026, 1, 10);

    /// <summary>Readings every ten minutes. The value depends on the hours since the start.</summary>
    private static TemperatureRecord Record(double hours, Func<double, double> value, double minimum = 0, double maximum = 5)
    {
        var record = new TemperatureRecord("Room", minimum, maximum);
        record.AddRange(Enumerable.Range(0, (int)(hours * 6) + 1).Select(i => new TrendPoint(Start.AddMinutes(10 * i), value(i / 6.0))));
        return record;
    }

    [Fact]
    public void A_day_has_its_figures()
    {
        // From 2 to 4 °C and on to 2 again.
        var record = Record(30, h => h <= 12 ? 2 + h / 6 : h <= 24 ? 4 - (h - 12) / 6 : 2);
        var day = record[First];
        Assert.Equal((RecordState.Good, 2, 4, TimeSpan.Zero, TimeSpan.FromHours(24)), (day.State, day.Lowest, day.Highest, day.Outside, day.Known));
        Assert.Equal(3, day.Mean, 6);
        Assert.Equal((RecordState.Running, TimeSpan.FromHours(6)), (record[First.AddDays(1)].State, record[First.AddDays(1)].Known));
        Assert.Equal((RecordState.NoData, double.NaN), (record[First.AddDays(-1)].State, record[First.AddDays(-1)].Lowest));
        Assert.Equal((First, First.AddDays(1)), (record.FirstDay, record.LastDay));
        Assert.Empty(record.Deviations);
    }

    [Fact]
    public void The_mean_counts_the_time_and_not_the_readings()
    {
        var record = new TemperatureRecord("Room", 0, 5);
        // Many readings in the first hour, few in the second.
        record.AddRange(Enumerable.Range(0, 61).Select(i => new TrendPoint(Start.AddMinutes(i), 1)));
        record.Add(Start.AddMinutes(60), 3);
        record.Add(Start.AddMinutes(120), 3);
        Assert.Equal(2, record[First].Mean, 6);
    }

    [Fact]
    public void Too_long_outside_is_a_deviation()
    {
        // Above 5 °C from 10:15 to 11:45, up to 8.
        var record = Record(24, h => h is >= 10 and <= 12 ? 8 - Math.Abs(h - 11) * 4 : 4);
        var deviation = Assert.Single(record.Deviations);
        Assert.Equal((Start.AddHours(10.25), Start.AddHours(11.75), true, 8), (deviation.From, deviation.To, deviation.IsTooWarm, deviation.Extreme));
        Assert.Equal(TimeSpan.FromMinutes(90), deviation.Duration);
        Assert.Equal((RecordState.Deviation, TimeSpan.FromMinutes(90)), (record[First].State, record[First].Outside));

        // The same for less than half an hour is allowed, but counted.
        var defrost = Record(24, h => h is >= 10 and <= 10.3 ? 6 : 4);
        Assert.Empty(defrost.Deviations);
        Assert.Equal(RecordState.Good, defrost[First].State);
        Assert.Equal(20, defrost[First].Outside.TotalMinutes, 6);
        Assert.False(Assert.Single(Record(24, h => h > 20 ? -1 : 4).Deviations).IsTooWarm);
        Assert.Empty(Record(24, h => h > 20 ? -1 : 4, double.NaN).Deviations);
    }

    [Fact]
    public void One_that_goes_on_is_known_at_once()
    {
        var record = Record(23, h => h < 22 ? 4 : 9);
        var going = Assert.Single(record.Deviations);
        Assert.Null(going.To);
        Assert.Equal(RecordState.Deviation, record[First].State);
        // Over midnight it belongs to both days, and not to the next.
        record.AddRange([new(Start.AddHours(23.9), 9), new(Start.AddHours(24.5), 9), new(Start.AddHours(25), 3), new(Start.AddHours(26), 3)]);
        Assert.Equal([RecordState.Deviation, RecordState.Deviation, RecordState.NoData], record.DaysBetween(First, First.AddDays(2)).Select(d => d.State));
        Assert.NotNull(Assert.Single(record.Deviations).To);
    }

    [Fact]
    public void A_gap_hides_nothing()
    {
        var record = new TemperatureRecord("Room", 0, 5);
        record.AddRange([new(Start, 3), new(Start.AddHours(1), 3), new(Start.AddHours(9), 3), new(Start.AddHours(10), double.NaN), new(Start.AddHours(10.5), 3), new(Start.AddHours(24.5), 3)]);
        Assert.Equal((RecordState.Incomplete, TimeSpan.FromHours(1)), (record[First].State, record[First].Known));
        // Too warm before and after: nobody can say that it was cold between.
        var warm = new TemperatureRecord("Room", 0, 5);
        warm.AddRange([new(Start, 7), new(Start.AddHours(5), 6), new(Start.AddHours(8), 3)]);
        Assert.Equal((Start, Start.AddHours(5), 7), (warm.Deviations[0].From, warm.Deviations[0].To!.Value, warm.Deviations[0].Extreme));
    }

    [Fact]
    public void The_clock_may_go_back_by_an_hour_and_no_more()
    {
        var record = Record(3, _ => 3);
        record.Add(Start.AddHours(2), 3);
        record.Add(Start.AddHours(2.5), 3);
        Assert.Equal(3.5, record[First].Known.TotalHours, 6);
        Assert.Throws<ArgumentException>(() => record.Add(Start.AddHours(1), 3));
        Assert.Throws<ArgumentException>(() => new TemperatureRecord("Room", 5, 5));
    }

    [Fact]
    public void A_record_goes_to_paper_and_excel() => Wpf.Run(_ =>
    {
        var record = Record(60, h => h is > 30 and < 32 ? 9 : 4);
        record.Sign(First, "Ann", "Checked", new(2026, 1, 11, 8, 0, 0));
        var table = record.ToTable(First, First.AddDays(2), ChartUnits.UnitedStates);
        Assert.Equal(3, table.Rows.Count);
        Assert.Equal(table.Headers.Count, table.Rows[0].Length);
        Assert.Equal(39.2, table.Rows[0][1]);
        Assert.Equal(("Ann", "Outside the limits"), (table.Rows[0][7], table.Rows[1][6]));
        using var word = new MemoryStream();
        record.CreateReport(First, First.AddDays(2)).WriteWord(word);
        Assert.True(word.Length > 1000);
        Assert.NotEmpty(record.CreateReport(First, First.AddDays(40)).CreateDocument().Pages);
    });

    [Fact]
    public void The_month_is_chosen_with_keys_and_clicks() => Wpf.Run(window =>
    {
        var record = Record(24 * 30, h => h is > 100 and < 102 ? 9 : 4);
        var control = Show(window, new UiTemperatureRecord { Record = record, Label = "Room" });
        Assert.Equal((new DateOnly(2026, 2, 1), 9), (control.ShownMonth, control.Days.Count));
        Press(control, Key.PageUp);
        Assert.Equal((new DateOnly(2026, 1, 1), 22, First), (control.ShownMonth, control.Days.Count, control.Days[0].Date));
        Assert.Equal("January 2026: 1 day outside the limits, 22 days not signed", control.Description);
        Press(control, Key.PageUp);
        Assert.Equal(1, control.ShownMonth.Month);
        Press(control, Key.Home);
        Press(control, Key.Down);
        Assert.Equal(First.AddDays(1), control.SelectedDay);
        for (var i = 0; i < 3; i++) Press(control, Key.Down);
        Assert.Contains("Outside the limits, 4.0 °C to 9.0 °C", control.Description);
        record.Sign(control.SelectedDay!.Value, "Ann");
        Assert.EndsWith("signed by Ann", control.Description);
        control.Choose(new Point(100, 90));
        Assert.True(control.SelectedDay < First.AddDays(4));
        control.Units = ChartUnits.UnitedStates;
        Assert.Contains("39.2 °F", control.Description);
        foreach (var (width, height) in new[] { (40.0, 30.0), (200, 200), (420, 300), (1300, 900) }) Show(window, control, width, height);
        control.Record = null;
        Assert.Equal("No readings", control.Description);
    });

    // ---- Defrost ----

    /// <summary>A defrost that takes a given time to get warm, on a clock of half minutes.</summary>
    private static void Run(DefrostLog log, DateTime at, double minutes, double top = 8, double roomTop = -16)
    {
        for (var m = -10.0; m <= 60; m += 0.5)
        {
            var phase = m < 0 ? DefrostPhase.Cooling : m < 1 ? DefrostPhase.PumpDown : m < 1 + minutes ? DefrostPhase.Heating : m < 4 + minutes ? DefrostPhase.Dripping : m < 6 + minutes ? DefrostPhase.FanDelay : DefrostPhase.Cooling;
            var coil = phase == DefrostPhase.Heating ? -25 + (top + 25) * (m - 0.5) / minutes : phase == DefrostPhase.Dripping ? top - 2 : -25;
            log.Add(at.AddMinutes(m), phase, coil, phase == DefrostPhase.Cooling ? -20 : roomTop);
        }
    }

    private static DefrostLog Log(params (double Minutes, double Top)[] defrosts)
    {
        var log = new DefrostLog(8, TimeSpan.FromMinutes(30)) { RoomMaximum = -15 };
        for (var i = 0; i < defrosts.Length; i++) Run(log, Start.AddHours(6 * i), defrosts[i].Minutes, defrosts[i].Top);
        return log;
    }

    [Fact]
    public void Readings_become_defrosts()
    {
        var log = Log((12, 8), (30, 3), (10, 2));
        Assert.Equal([DefrostEnd.Temperature, DefrostEnd.Time, DefrostEnd.Stopped], log.Defrosts.Select(d => d.End));
        var first = log.Defrosts[0];
        Assert.Equal((Start, TimeSpan.FromMinutes(12), 8, -20, -16), (first.Start, first.HeatingTime, first.CoilHighest, first.RoomBefore, first.RoomHighest));
        Assert.Equal((Start.AddMinutes(18), TimeSpan.FromMinutes(18)), (first.Finish, first.RoomBackAfter));
        Assert.Equal([DefrostPhase.PumpDown, DefrostPhase.Heating, DefrostPhase.Dripping, DefrostPhase.FanDelay, DefrostPhase.Cooling], first.Phases.Select(p => p.Phase));
        Assert.Equal(Start.AddMinutes(-10), first.Readings[0].Time);
        Assert.Throws<ArgumentException>(() => log.Add(Start, DefrostPhase.Cooling, 0, 0));
    }

    [Fact]
    public void One_that_was_seen_in_part_is_not_judged()
    {
        var log = new DefrostLog(8, TimeSpan.FromMinutes(30));
        log.Add(Start, DefrostPhase.Heating, 0, -18);
        log.Add(Start.AddMinutes(1), DefrostPhase.Heating, 9, -18);
        log.Add(Start.AddMinutes(2), DefrostPhase.Cooling, 9, -18);
        Assert.Equal((true, DefrostEnd.Unknown), (log.Defrosts[0].IsPartial, log.Defrosts[0].End));
        Assert.Empty(log.Check());
    }

    [Fact]
    public void Old_defrosts_go()
    {
        var log = new DefrostLog(8, TimeSpan.FromMinutes(30)) { Capacity = 2 };
        for (var i = 0; i < 4; i++) Run(log, Start.AddHours(6 * i), 12);
        Assert.Equal([Start.AddHours(12), Start.AddHours(18)], log.Defrosts.Select(d => d.Start));
    }

    [Fact]
    public void The_log_says_what_is_wrong()
    {
        Assert.Empty(Log((12, 8), (13, 8), (12, 8), (12, 8), (13, 8)).Check());
        Assert.Contains("Ended by time at 3.0 °C, before the cooler had 8.0 °C", Assert.Single(Log((12, 8), (30, 3)).Check()).Text);
        Assert.Equal(Tone.Danger, Assert.Single(Log((30, 3), (30, 3), (30, 3)).Check()).Tone);
        Assert.Contains("12:00 min is usual", Assert.Single(Log((12, 8), (12, 8), (12, 8), (22, 8)).Check()).Text);
        Assert.Contains("Fewer defrosts", Assert.Single(Log((4, 8), (4, 8), (4, 8), (4, 8)).Check()).Text);
        var warm = Log((12, 8));
        Run(warm, Start.AddHours(6), 12, roomTop: -10);
        Assert.Contains("room got up to -10.0 °C", Assert.Single(warm.Check()).Text);
    }

    [Fact]
    public void Another_defrost_can_be_looked_at() => Wpf.Run(window =>
    {
        Assert.Equal("No defrosts yet", Show(window, new UiDefrostView()).Description);
        var log = Log((12, 8), (13, 8), (14, 8), (30, 3));
        var view = Show(window, new UiDefrostView { Log = log, Label = "Cooler" });
        Assert.Contains("Ended by time, Heating 30:00 min", view.Description);
        Assert.Equal(4, view.Columns.Count);
        var first = view.Columns[0].Place;
        view.Choose(new Point(first.X + first.Width / 2, first.Y + first.Height / 2));
        Assert.Same(log.Defrosts[0], view.Selected);
        Wpf.Settle();
        Press(view, Key.PageDown);
        Assert.Same(log.Defrosts[1], view.Selected);
        Press(view, Key.Right);
        Assert.NotNull(view.Pointed);
        Press(view, Key.PageDown);
        Press(view, Key.PageDown);
        // The last one is followed by the next.
        Assert.Null(view.Selected);
        Run(log, Start.AddHours(24), 12);
        Assert.Contains("Heating 12:00 min", view.Description);
        view.Units = ChartUnits.UnitedStates;
        Assert.Contains("Cooler up to 46.4 °F", view.Description);
        foreach (var (width, height) in new[] { (40.0, 30.0), (180, 140), (300, 700), (1200, 260) }) Show(window, view, width, height);
    });

    // ---- Refrigerant ----

    private static RefrigerantLog Circuit(LeakRateMethod method, params RefrigerantEntry[] entries) => Circuit(new LeakRules(20), method, entries);
    private static RefrigerantLog Circuit(LeakRules rules, LeakRateMethod method, params RefrigerantEntry[] entries)
    {
        var log = new RefrigerantLog("Rack", "R448A", 100, rules) { Method = method };
        foreach (var entry in entries) log.Add(entry);
        return log;
    }

    private static DateOnly D(int month, int day, int year = 2027) => new(year, month, day);
    private static RefrigerantEntry In(DateOnly date, double kilograms) => new(date, RefrigerantWork.Addition, kilograms);

    [Fact]
    public void The_annualized_rate_is_what_a_year_would_lose()
    {
        // 73 days after the first charge, a fifth of a year: 5 kg of 100 kg make 25 %.
        var rates = Circuit(LeakRateMethod.Annualized, new(D(1, 1), RefrigerantWork.Installation, 100), In(D(1, 1).AddDays(73), 5), In(D(1, 1).AddDays(73 + 730), 5)).Rates();
        Assert.Equal((73, 25, true), (rates[0].Days, Math.Round(rates[0].Percent, 9), rates[0].IsTooHigh));
        // More than a year counts as one.
        Assert.Equal((365, 5, false), (rates[1].Days, Math.Round(rates[1].Percent, 9), rates[1].IsTooHigh));
        // Nobody knows when it was filled before: then it is a year too.
        Assert.Equal(365, Circuit(LeakRateMethod.Annualized, In(D(1, 1), 5)).Rates()[0].Days);
    }

    [Fact]
    public void Additions_for_one_leak_are_one()
    {
        var rate = Assert.Single(Circuit(LeakRateMethod.Annualized, new(D(1, 1), RefrigerantWork.Installation, 100), In(D(1, 1).AddDays(70), 2), In(D(1, 1).AddDays(70), 1), In(D(1, 1).AddDays(73), 2) with { IsSameLeak = true }).Rates());
        Assert.Equal((5, 73, 25), (rate.Amount, rate.Days, Math.Round(rate.Percent, 9)));
    }

    [Fact]
    public void The_rolling_rate_is_all_of_a_year_or_since_the_test()
    {
        RefrigerantEntry[] entries = [In(D(1, 1), 10), In(D(6, 1), 8), In(D(1, 1, 2028), 3)];
        Assert.Equal([10.0, 18, 11], Circuit(LeakRateMethod.RollingAverage, entries).Rates().Select(r => Math.Round(r.Percent, 9)));
        Assert.Equal([10.0, 18, 3], Circuit(LeakRateMethod.RollingAverage, [.. entries, new(D(7, 1), RefrigerantWork.FollowUpTest)]).Rates().Select(r => Math.Round(r.Percent, 9)));
    }

    [Fact]
    public void What_comes_back_after_the_season_is_no_leak()
    {
        static int Count(double back, DateOnly when) => Circuit(LeakRateMethod.Annualized, new(D(5, 1), RefrigerantWork.SeasonalRemoval, 10), new(when, RefrigerantWork.SeasonalAddition, back)).Rates().Count;
        Assert.Equal(0, Count(10, D(10, 1)));
        Assert.Equal(1, Count(10.5, D(10, 1)));
        Assert.Equal(1, Count(10, D(5, 2, 2028)));
        // Twice the same amount does not come back.
        Assert.Single(Circuit(LeakRateMethod.Annualized, new(D(5, 1), RefrigerantWork.SeasonalRemoval, 10), new(D(10, 1), RefrigerantWork.SeasonalAddition, 10), new(D(10, 5), RefrigerantWork.SeasonalAddition, 10)).Rates());
    }

    [Fact]
    public void The_first_rate_of_the_rules_of_the_United_States_is_of_its_own()
    {
        var rules = LeakRules.UnitedStates(ApplianceKind.CommercialRefrigeration);
        RefrigerantEntry[] entries = [In(D(12, 1, 2025), 9), In(D(2, 1, 2026), 6), In(D(3, 1, 2026), 6)];
        // 28 days of February for the second one.
        Assert.Equal([365, 365, 28], Circuit(rules, LeakRateMethod.Annualized, entries).Rates().Select(r => r.Days));
        Assert.Equal([9.0, 6, 21], Circuit(rules, LeakRateMethod.RollingAverage, entries).Rates().Select(r => Math.Round(r.Percent, 9)));
        // Before the rules nothing is too high.
        Assert.False(Circuit(rules, LeakRateMethod.Annualized, In(D(1, 1, 2025), 90)).Rates()[0].IsTooHigh);
        Assert.Equal([20.0, 30, 10], Enum.GetValues<ApplianceKind>().Select(k => LeakRules.UnitedStates(k).Limit));
        Assert.True(new RefrigerantLog("A", "R448A", 15 / 2.2046226, rules).IsCovered);
        Assert.False(new RefrigerantLog("A", "R448A", 6.7, rules).IsCovered);
    }

    [Fact]
    public void It_says_what_is_due()
    {
        var log = Circuit(LeakRateMethod.RollingAverage, In(D(1, 1), 25));
        Assert.Equal(D(1, 31), Assert.Single(log.Tasks(D(1, 2))).Due);
        Assert.Equal(Tone.Warning, Assert.Single(log.Check(D(1, 31))).Tone);
        Assert.Equal(Tone.Danger, Assert.Single(log.Check(D(2, 1))).Tone);
        // A second one gives no more time.
        log.Add(In(D(1, 20), 1));
        Assert.Equal(D(1, 31), Assert.Single(log.Tasks(D(1, 21))).Due);
        log.Add(new(D(1, 25), RefrigerantWork.FirstTest));
        Assert.Equal(D(2, 4), Assert.Single(log.Tasks(D(1, 26))).Due);
        log.Add(new(D(2, 2), RefrigerantWork.FollowUpTest));
        Assert.Equal(D(2, 2, 2028), Assert.Single(log.Tasks(D(2, 3))).Due);
        log.Add(new(D(2, 2, 2028), RefrigerantWork.Inspection));
        Assert.Empty(log.Tasks(D(2, 3, 2028)));
        // What is still to come does not count.
        Assert.Empty(log.Tasks(D(1, 1, 2026)));
    }

    [Fact]
    public void A_large_plant_is_looked_at_four_times()
    {
        var log = Circuit(new LeakRules(20) { LargeCharge = 100 }, LeakRateMethod.RollingAverage, In(D(1, 1), 25), new(D(1, 5), RefrigerantWork.FirstTest), new(D(1, 10), RefrigerantWork.FollowUpTest));
        foreach (var due in new[] { D(4, 10), D(7, 10), D(10, 10), D(1, 10, 2028) })
        {
            Assert.Equal(due, Assert.Single(log.Tasks(due)).Due);
            log.Add(new(due, RefrigerantWork.Inspection));
        }
        Assert.Empty(log.Tasks(D(1, 11, 2028)));
    }

    [Fact]
    public void Much_loss_in_a_year_has_to_be_reported()
    {
        var log = Circuit(new LeakRules(20) { ReportFrom = 125 }, LeakRateMethod.RollingAverage, In(D(1, 1), 60), In(D(12, 1), 65), new(D(12, 5), RefrigerantWork.FollowUpTest));
        Assert.Contains("Lost 125 % of the charge in 2027. A report is due until 3/1/2028", log.Check(D(12, 6))[0].Text);
        Assert.Contains(log.Check(D(3, 1, 2028)), f => f.Text.Contains("report"));
        Assert.DoesNotContain(log.Check(D(3, 2, 2028)), f => f.Text.Contains("report"));
    }

    [Fact]
    public void The_book_is_in_order_and_refuses_nonsense()
    {
        var log = Circuit(LeakRateMethod.Annualized, In(D(5, 1), 1), In(D(1, 1), 2), new(D(5, 1), RefrigerantWork.Inspection));
        Assert.Equal([2.0, 1, 0], log.Entries.Select(e => e.Amount));
        Assert.True(log.Remove(log.Entries[0]));
        Assert.Throws<ArgumentException>(() => log.Add(In(D(1, 1), 0)));
        Assert.Throws<ArgumentException>(() => log.Add(In(D(1, 1), double.NaN)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RefrigerantLog("A", "R448A", 0, new(20)));
        var table = log.ToTable(ChartUnits.UnitedStates);
        Assert.Equal((2.2, 1.0, null), (table.Rows[0][2], table.Rows[0][3], table.Rows[1][2]));
    }

    [Fact]
    public void The_log_is_shown_in_words_too() => Wpf.Run(window =>
    {
        Assert.Equal("No data", Show(window, new UiRefrigerantLog()).Description);
        var log = Circuit(LeakRateMethod.RollingAverage, new(D(1, 1), RefrigerantWork.Installation, 100), In(D(6, 1), 25));
        var view = Show(window, new UiRefrigerantLog { Log = log, Today = D(6, 10) });
        Assert.Equal("Leak rate 25 % a year, and 20 % is allowed, Full charge 100 kg, Added within a year 25 kg, Last added 6/1/2027. Repair the leaks and test the repair: until 7/1/2027", view.Description);
        Press(view, Key.Left);
        Assert.Equal(D(6, 1), view.Pointed);
        Press(view, Key.Left);
        Assert.Equal(D(1, 1), view.Pointed);
        view.Units = ChartUnits.UnitedStates;
        Assert.Contains("Full charge 220.46 lb", view.Description);
        log.Add(new(D(6, 5), RefrigerantWork.FirstTest));
        Assert.Contains("normal operation: until 6/15/2027", view.Description);
        foreach (var (width, height) in new[] { (40.0, 30.0), (180, 140), (300, 700), (1200, 200) }) Show(window, view, width, height);
        view.Log = Circuit(LeakRateMethod.Annualized);
        Assert.StartsWith("Nothing had to be added", view.Description);
        Wpf.Settle();
    });

    [Fact]
    public void Records_do_not_keep_their_controls() => Wpf.Run(_ =>
    {
        var (record, defrosts, refrigerant) = (Record(3, _ => 3), Log((12, 8)), Circuit(LeakRateMethod.Annualized));
        WeakReference[] gone = [Make(() => new UiTemperatureRecord { Record = record }), Make(() => new UiDefrostView { Log = defrosts }), Make(() => new UiRefrigerantLog { Log = refrigerant })];
        for (var i = 0; i < 3; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); }
        Assert.DoesNotContain(gone, g => g.IsAlive);
        GC.KeepAlive((record, defrosts, refrigerant));

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static WeakReference Make(Func<object> create) => new(create());
    });
}
