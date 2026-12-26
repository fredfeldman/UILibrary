using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Instruments;
using UILibrary.Wpf.Reports;

namespace UILibrary.Wpf.Tests;

public class AlarmAnalysisTests
{
    private static readonly DateTime Start = new(2026, 3, 10, 8, 0, 0);

    private static T Show<T>(Window window, T control, double width = 760, double height = 380) where T : FrameworkElement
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

    private sealed class FixedClock : TimeProvider
    {
        public DateTime Now = Start;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        public override DateTimeOffset GetUtcNow() => new(Now, TimeSpan.Zero);
    }

    // ---- Pareto ----

    [Fact]
    public void Things_are_sorted_and_added_up()
    {
        var all = new ParetoAnalysis([new("a", 10), new("b", 60), new("nothing", 0), new("less", -5), new("unknown", double.NaN), new("c", 30)]);
        Assert.Equal((100, 3), (all.Total, all.Count));
        Assert.Equal(["b", "c", "a"], all.Columns.Select(c => c.Name));
        Assert.Equal([0.6, 0.9, 1], all.Columns.Select(c => c.RunningShare));
        Assert.Equal([0.6, 0.3, 0.1], all.Columns.Select(c => c.Share));
    }

    [Fact]
    public void The_smallest_go_into_one_column_at_the_end()
    {
        var all = new ParetoAnalysis(Enumerable.Range(1, 12).Select(i => new ParetoItem("i" + i, i)), 4);
        Assert.Equal(["i12", "i11", "i10", "9 others"], all.Columns.Select(c => c.Name));
        Assert.Equal([false, false, false, true], all.Columns.Select(c => c.IsRest));
        Assert.Equal((45, 1, 12), (all.Columns[3].Value, all.Columns[3].RunningShare, all.Count)); // larger than the first, and still last
        Assert.Equal(4, new ParetoAnalysis([new("a", 1), new("b", 1), new("c", 1), new("d", 1)], 4).Columns.Count(c => !c.IsRest));
    }

    [Theory]
    [InlineData(0.6, 1)]
    [InlineData(0.61, 2)]
    [InlineData(0.9, 2)]
    [InlineData(1, 3)]
    [InlineData(0, 1)]
    public void It_knows_how_many_make_a_share(double share, int count) => Assert.Equal(count, new ParetoAnalysis([new("a", 60), new("b", 30), new("c", 10)]).CountFor(share));

    [Fact]
    public void A_hundred_percent_takes_all_also_with_broken_numbers() => Assert.Equal(10, new ParetoAnalysis(Enumerable.Repeat(new ParetoItem("a", 0.1), 10)).CountFor(1));

    [Fact]
    public void Nothing_gives_nothing()
    {
        var none = new ParetoAnalysis([]);
        Assert.Equal((0, 0, 0), (none.Total, none.Count, none.CountFor(0.8)));
        Assert.Empty(none.Columns);
    }

    [Fact]
    public void Names_are_counted() => Assert.Equal([new ParetoItem("a", 2), new ParetoItem("b", 1)], ParetoItem.Count(["a", "b", "a"]));

    [Fact]
    public void The_chart_says_what_matters_and_can_be_selected() => Wpf.Run(window =>
    {
        var chart = Show(window, new UiParetoChart { Label = "Stops", MaximumColumns = 3, Items = [new("Jam", 60), new("Film", 25), new("Door", 10), new("Other", 5)] });
        Assert.Equal("2 of 4 make 80 %. Jam 60, Film 25, 2 others 15", chart.Description);
        Assert.False(chart.Plot.IsEmpty);
        Assert.Equal((0, 100), chart.Axis);
        Press(chart, Key.Right);
        Assert.Equal(0, chart.Pointed);
        Press(chart, Key.Enter);
        Assert.Equal("Jam", chart.SelectedName);
        Press(chart, Key.Enter);
        Assert.Null(chart.SelectedName);
        for (var i = 0; i < 5; i++) Press(chart, Key.Right);
        Assert.Equal(2, chart.Pointed);
        Press(chart, Key.Enter);
        Assert.Null(chart.SelectedName); // the sum of the others is none of them
        chart.Items = null;
        Wpf.Settle();
        Assert.Equal("No data", chart.Description);
    });

    [Theory]
    [InlineData(150)]
    [InlineData(400)]
    public void A_hundred_percent_is_at_the_top(double height) => Wpf.Run(window =>
    {
        // Round numbers would go up to 100 here.
        var chart = Show(window, new UiParetoChart { Items = [new("a", 51), new("b", 9)] }, 700, height);
        Assert.Equal((0, 60), chart.Axis);
        Assert.StartsWith("1 of 2 makes 80 %", chart.Description);
        chart.Limits.Add(new ChartLimit { Name = "Last year", Value = 75 });
        Wpf.Settle();
        Assert.Equal(75, chart.Axis.Max);
    });

    [Theory]
    [InlineData(40, 40)]
    [InlineData(120, 90)]
    [InlineData(1200, 60)]
    public void The_charts_bear_any_size(double width, double height) => Wpf.Run(window =>
    {
        Show(window, new UiParetoChart { Items = [new("Jam", 60), new("Film", 25)] }, width, height);
        Show(window, new UiAlarmStatistics { End = Start.AddHours(5), Records = [new("a", AlarmSeverity.Alarm, Start.AddHours(1))] }, width, height);
    });

    // ---- Statistics ----

    private static AlarmRecord Record(string name, double minute, double? length = 1) => new(name, AlarmSeverity.Alarm, Start.AddMinutes(minute)) { ClearedAt = length is { } l ? Start.AddMinutes(minute + l) : null };
    private static AlarmStatistics Of(double minutes, params AlarmRecord[] records) => new(records, Start, Start.AddMinutes(minutes));

    [Fact]
    public void Alarms_are_counted_in_steps_of_ten_minutes()
    {
        var s = Of(30, Record("a", 0), Record("a", 9.99), Record("b", 10), Record("late", 30), Record("early", -5, 1));
        Assert.Equal([2, 1, 0], s.Steps);
        Assert.Equal((3, 1.0, 2), (s.Count, s.Average, s.Busiest));
        Assert.Equal(["a", "b"], s.Alarms.Select(a => a.Name));
        Assert.Equal(2 / 3.0, s.Alarms[0].Share, 9);
        Assert.Equal([new ParetoItem("a", 2), new ParetoItem("b", 1)], s.Pareto);
    }

    [Fact]
    public void A_flood_goes_on_until_ten_minutes_with_few_alarms()
    {
        // 11, 5, 4, 10 in the steps
        int[] counts = [0, 11, 5, 4, 10, 0];
        var s = Of(60, [.. counts.SelectMany((n, step) => Enumerable.Range(0, n).Select(i => Record("a" + i, step * 10 + i * 0.5)))]);
        var flood = Assert.Single(s.Floods);
        Assert.EndsWith(", 1 flood", s.CountText);
        Assert.Equal((Start.AddMinutes(10), Start.AddMinutes(30), 16), (flood.From, flood.To, flood.Count));
        Assert.Equal(20 / 60.0, s.FloodShare, 9);
        // One that does not end is cut at the end of the period.
        var open = Of(15, [.. Enumerable.Range(0, 12).Select(i => Record("a", 10 + i * 0.1))]);
        Assert.Equal(Start.AddMinutes(15), Assert.Single(open.Floods).To);
        Assert.Equal(5 / 15.0, open.FloodShare, 9);
    }

    [Fact]
    public void Chattering_counts_each_alarm_once()
    {
        // Four within 90 seconds, of which each three are within a minute, and two that are alone
        var s = Of(60, Record("a", 0, 0.1), Record("a", 0.5, 0.1), Record("a", 1, 0.1), Record("a", 1.5, 0.1), Record("a", 20), Record("a", 20.5), Record("b", 1));
        Assert.Equal(4, s.Alarms.Single(a => a.Name == "a").ChatterCount);
        Assert.Equal(1, s.ChatteringCount);
    }

    [Fact]
    public void An_alarm_that_stays_is_stale_and_counts_with_its_time()
    {
        var s = Of(600, Record("old", -1200, null), Record("gone", -3000, 3100), Record("short", 100, 30), Record("before", -3000, 2000), Record("new", 0, null));
        Assert.Equal(["gone", "old"], s.Alarms.Where(a => a.IsStale).Select(a => a.Name).Order());
        Assert.Equal(TimeSpan.FromMinutes(600), s.Alarms.Single(a => a.Name == "old").ActiveTime);
        Assert.Equal(TimeSpan.FromMinutes(100), s.Alarms.Single(a => a.Name == "gone").ActiveTime);
        Assert.Equal(0, s.Alarms.Single(a => a.Name == "old").Count);
        Assert.DoesNotContain(s.Alarms, a => a.Name == "before");
        Assert.Equal(2, s.Count);
    }

    [Fact]
    public void Half_of_the_answers_took_longer()
    {
        AlarmRecord Answered(double seconds) => new("a", AlarmSeverity.Alarm, Start) { AcknowledgedAt = Start.AddSeconds(seconds) };
        Assert.Null(Of(60, Record("a", 0)).MiddleAnswer);
        Assert.Equal(TimeSpan.FromSeconds(20), Of(60, Answered(10), Answered(600), Answered(20)).MiddleAnswer);
        Assert.Equal(TimeSpan.FromSeconds(15), Of(60, Answered(10), Answered(20)).MiddleAnswer);
    }

    [Fact]
    public void Figures_are_compared_with_the_goals()
    {
        var calm = Of(100, Record("a", 0));
        Assert.Equal([Tone.Success, Tone.Success, Tone.Success, Tone.Neutral, Tone.Success, Tone.Success], calm.Figures.Select(f => f.Tone));
        var busy = Of(20, [.. Enumerable.Range(0, 30).Select(i => Record("a", i * 0.1))]);
        Assert.Equal([Tone.Danger, Tone.Danger, Tone.Danger, Tone.Neutral, Tone.Warning, Tone.Success], busy.Figures.Select(f => f.Tone));
        Assert.Equal("15", busy.Figures[0].Value);
        Assert.Equal(Tone.Success, new AlarmStatistics([.. Enumerable.Range(0, 30).Select(i => Record("a", i * 0.1))], Start, Start.AddMinutes(20), new() { Good = 20 }).Figures[0].Tone);
        Assert.True(double.IsNaN(Of(5, Record("a", 0)).Average)); // too short for a mean
        Assert.Throws<ArgumentException>(() => Of(0));
    }

    [Fact]
    public void Statistics_go_to_Excel()
    {
        var tables = Of(60, Record("a", 0), Record("b", 1)).ToTables();
        Assert.Equal(2, tables.Count);
        Assert.All(tables, t => Assert.All(t.Rows, r => Assert.Equal(t.Headers.Count, r.Length)));
        using var target = new System.IO.MemoryStream();
        UiExport.WriteExcel(tables, target);
        Assert.True(target.Length > 0);
    }

    [Fact]
    public void A_log_says_how_far_back_it_is_complete()
    {
        var clock = new FixedClock();
        var log = new AlarmLog(2, clock);
        Assert.Equal(Start, log.CompleteSince);
        var alarm = new AlarmItem("a", clock: clock);
        log.Watch(alarm);
        for (var i = 1; i <= 3; i++)
        {
            clock.Now = Start.AddMinutes(i);
            alarm.IsActive = true;
            alarm.Acknowledge();
            alarm.IsActive = false;
        }
        Assert.Equal(2, log.Records.Count);
        Assert.Equal(Start.AddMinutes(1).AddTicks(1), log.CompleteSince);
    }

    [Fact]
    public void The_view_follows_a_log_and_begins_with_it() => Wpf.Run(window =>
    {
        var clock = new FixedClock();
        var log = new AlarmLog(100, clock);
        var alarm = new AlarmItem("a", clock: clock);
        log.Watch(alarm);
        var view = new UiAlarmStatistics { Clock = clock, Log = log };
        Show(window, view);
        Assert.Null(view.Statistics); // it has only just begun
        Assert.Equal("No data", view.Description);
        clock.Now = Start.AddMinutes(20);
        var changes = 0;
        view.StatisticsChanged += (_, _) => changes++;
        for (var i = 0; i < 4; i++) { alarm.IsActive = true; alarm.IsActive = false; }
        clock.Now = Start.AddMinutes(40);
        Wpf.Settle();
        Assert.Equal(1, changes);
        Assert.Equal((Start, Start.AddMinutes(40), 4), (view.Statistics!.From, view.Statistics.To, view.Statistics.Count));
        Assert.StartsWith("4 alarms, 0 floods. In 10 minutes, mean 1 (up to 1, at most 2)", view.Description);
        clock.Now = Start.AddDays(3);
        view.Refresh();
        Assert.Equal((Start.AddDays(2), 0), (view.Statistics.From, view.Statistics.Count)); // no longer than the period
    });

    [Fact]
    public void A_long_time_keeps_its_peaks() => Wpf.Run(window =>
    {
        var records = Enumerable.Range(0, 25).Select(i => Record("a", 5000 + i * 0.1)).ToArray();
        var view = Show(window, new UiAlarmStatistics { Period = TimeSpan.FromDays(30), End = Start.AddDays(20), Records = records });
        Assert.True(view.StepsInColumn > 1);
        Assert.Equal(25, view.Statistics!.Busiest);
        Press(view, Key.Right);
        Assert.Equal(0, view.Pointed);
        for (var i = 0; i < 3; i++) Press(view, Key.Left);
        Assert.Equal(0, view.Pointed);
        Press(view, Key.Escape);
        Assert.Null(view.Pointed);
    });

    [Fact]
    public void A_log_does_not_hold_the_view()
    {
        var log = new AlarmLog();
        var sequence = new EventSequence();
        var weak = new List<WeakReference>();
        Wpf.Run(_ => Make());
        Wpf.Run(_ => { });
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.All(weak, w => Assert.False(w.IsAlive));
        GC.KeepAlive(log);
        GC.KeepAlive(sequence);

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        void Make()
        {
            weak.Add(new(new UiAlarmStatistics { Log = log }));
            weak.Add(new(new UiEventSequence { Sequence = sequence }));
        }
    }

    // ---- Sequence of events ----

    private static SequenceEvent Event(double ms, string name, SequenceSource? source = null, bool isTrip = false) => new(Start.AddMilliseconds(ms), name, "On", source) { IsTrip = isTrip };

    [Fact]
    public void Events_that_come_late_go_to_their_place()
    {
        var sequence = new EventSequence(3);
        var changes = 0;
        sequence.Changed += (_, _) => changes++;
        sequence.Add(Event(10, "b"), Event(30, "d"));
        sequence.Add(Event(20, "c"));
        sequence.Add(Event(20, "c2"));
        Assert.Equal(["c", "c2", "d"], sequence.Events.Select(e => e.Name)); // full, so the oldest went
        Assert.Equal(3, changes);
        sequence.Clear();
        Assert.Equal("No events", sequence.Summary);
    }

    [Fact]
    public void Clocks_are_put_right_and_the_first_trip_changes()
    {
        SequenceSource one = new("A"), two = new("B");
        var sequence = new EventSequence();
        sequence.Add(Event(0, "start", one), Event(100, "high", one, true), Event(150, "fan", two, true));
        Assert.Equal("First trip: high, 8:00:00 AM", sequence.Summary.Replace('\u202f', ' '));
        two.ClockAhead = TimeSpan.FromMilliseconds(80);
        Assert.Equal(["start", "fan", "high"], sequence.Events.Select(e => e.Name));
        Assert.Equal("fan", sequence.FirstTrip!.Name);
        Assert.Equal(Start.AddMilliseconds(150), sequence.FirstTrip.RecordedAt);
        two.Uncertainty = TimeSpan.FromMilliseconds(29);
        Assert.Single(sequence.PossibleFirstTrips);
        two.Uncertainty = TimeSpan.FromMilliseconds(30);
        Assert.Equal("Too close to tell which came first: fan, high", sequence.Summary);
        Assert.Throws<ArgumentOutOfRangeException>(() => two.Uncertainty = TimeSpan.FromMilliseconds(-1));
    }

    [Fact]
    public void The_error_of_a_clock_does_not_matter_within_one_source()
    {
        var one = new SequenceSource("A") { Uncertainty = TimeSpan.FromSeconds(5) };
        Assert.True(Event(0, "a", one).IsSurelyBefore(Event(1, "b", one)));
        Assert.False(Event(0, "a", one).IsSurelyBefore(Event(0, "b", one))); // seen in the same cycle
        Assert.False(Event(0, "a", one).IsSurelyBefore(Event(1, "b")));
        Assert.False(Event(5, "a").IsSurelyBefore(Event(0, "b")));
    }

    [Fact]
    public void Alarms_can_be_watched()
    {
        var clock = new FixedClock();
        AlarmItem trip = new("High pressure", clock: clock), hint = new("Filter", AlarmSeverity.Warning, clock);
        var sequence = new EventSequence();
        sequence.Watch(trip, hint, trip);
        hint.IsActive = true;
        clock.Now = Start.AddSeconds(1);
        trip.IsActive = true;
        trip.Acknowledge();
        trip.IsActive = false;
        Assert.Equal(["Filter Raised", "High pressure Raised", "High pressure Cleared"], sequence.Events.Select(e => $"{e.Name} {e.State}"));
        Assert.Equal("High pressure", Assert.Single(sequence.Events, e => e.IsTrip).Name);
        sequence.Unwatch(trip);
        trip.IsActive = true;
        Assert.Equal(3, sequence.Events.Count);
    }

    [Fact]
    public void The_table_counts_from_the_first_trip() => Wpf.Run(window =>
    {
        var source = new SequenceSource("Fans") { Uncertainty = TimeSpan.FromMilliseconds(10) };
        var sequence = new EventSequence();
        sequence.Add(Event(0, "warm"), Event(4000, "trip", null, true), Event(4005, "fan", source), Event(70_000, "reset"));
        var table = Show(window, new UiEventSequence { Sequence = sequence });
        SequenceRow[] Rows() => [.. table.Items.Cast<SequenceRow>()];
        Assert.Equal(["−4.000 s", "0", "+0.005 s", "+1:06.000"], Rows().Select(r => r.AfterText));
        Assert.Equal(["", "4.000 s", "≈ 0.005 s", "1:05.995"], Rows().Select(r => r.GapText));
        Assert.Equal([null, "First trip", null, null], Rows().Select(r => r.Mark));
        Assert.Equal("08:00:04.000", Rows()[1].TimeText);
        Assert.Single(Wpf.Descendants(table).OfType<UiBadge>(), b => b.IsVisible); // none for those without words
        Assert.StartsWith("First trip: trip", table.Summary);
        Assert.Equal(Visibility.Visible, table.Columns.Single(c => (string)c.Header == "Source").Visibility);
        Assert.Equal(Visibility.Collapsed, table.Columns.Single(c => (string)c.Header == "Tag").Visibility);

        var button = Wpf.Descendants(table).OfType<Button>().Single(b => b.Content as string == "Count from here");
        Assert.False(button.IsEnabled);
        table.SelectedIndex = 2;
        Assert.True(button.IsEnabled);
        button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Assert.Equal("0", Rows()[2].AfterText);
        // One that comes late keeps the selection and what the times count from.
        sequence.Add(Event(3000, "late"));
        Wpf.Settle();
        Assert.Equal(["warm", "late", "trip", "fan", "reset"], Rows().Select(r => r.Event.Name));
        Assert.Equal("fan", table.ChosenEvent!.Name);
        Assert.Equal("0", Rows()[3].AfterText);
        table.CountFromSelected();
        Assert.Null(table.Zero);
        Assert.Equal("0", Rows()[2].AfterText);
        source.ClockAhead = TimeSpan.FromMilliseconds(5);
        Wpf.Settle();
        Assert.Equal("≈ 0.000 s", Rows()[3].GapText);
        sequence.Clear();
        Wpf.Settle();
        Assert.Empty(table.Items);
        table.Sequence = null;
        Assert.Equal("", table.Summary);
    });

    [Fact]
    public void Dates_are_shown_when_the_events_are_of_different_days() => Wpf.Run(window =>
    {
        var sequence = new EventSequence();
        var same = Event(0, "a");
        sequence.Add(same, same, Event(26 * 3_600_000.0, "b"));
        var table = Show(window, new UiEventSequence { Sequence = sequence });
        var last = (SequenceRow)table.Items[2];
        Assert.Equal(("3/11/2026 10:00:00.000", "+1 d 2:00:00.000"), (last.TimeText, last.AfterText));
        sequence.Add(Event(-1, "earlier"));
        Wpf.Settle();
        Assert.Equal(4, table.Items.Count);
        Assert.Null(((SequenceRow)table.Items[0]).Mark);
    });
}
