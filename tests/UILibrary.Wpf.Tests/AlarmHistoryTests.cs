using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Threading;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Wpf.Tests;

public class AlarmHistoryTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private static UiAlarmHistory Show(Window window, AlarmLog log)
    {
        var history = new UiAlarmHistory { Records = log.Records, Width = 1200, Height = 400 };
        window.Content = history;
        Wpf.Settle();
        return history;
    }

    [Fact]
    public void Each_occurrence_is_recorded_with_its_times_and_operator()
    {
        var clock = new Clock();
        var alarm = new AlarmItem("Oil", clock: clock);
        var log = new AlarmLog();
        log.Watch(alarm);
        log.Watch(alarm); // twice does no harm
        var changes = 0;
        log.RecordChanged += (_, _) => changes++;
        alarm.IsActive = true;
        clock.Now += TimeSpan.FromSeconds(10);
        alarm.Acknowledge(" J. Doe ");
        clock.Now += TimeSpan.FromSeconds(20);
        alarm.IsActive = false;
        var record = Assert.Single(log.Records);
        Assert.Equal(("J. Doe", "Closed", "00:00:30", 3), (record.AcknowledgedBy, record.StateText, record.DurationText, changes));
        Assert.Equal(new DateTime(2026, 1, 1, 12, 0, 10), record.AcknowledgedAt);
    }

    [Fact]
    public void One_acknowledgement_covers_all_unseen_occurrences()
    {
        var alarm = new AlarmItem("Oil");
        var log = new AlarmLog();
        log.Watch(alarm);
        foreach (var on in new[] { true, false, true }) alarm.IsActive = on;
        Assert.Equal(["New", "Cleared, not acknowledged"], log.Records.Select(r => r.StateText));
        alarm.Acknowledge("A");
        Assert.Equal(["Acknowledged", "Closed"], log.Records.Select(r => r.StateText));
        alarm.IsActive = false;
        Assert.All(log.Records, r => Assert.True(r.IsClosed));
    }

    [Fact]
    public void An_alarm_that_is_already_up_is_recorded()
    {
        var alarm = new AlarmItem("Oil") { IsActive = true };
        alarm.Acknowledge("A");
        var log = new AlarmLog();
        log.Watch(alarm, new AlarmItem("Quiet"));
        alarm.IsActive = false;
        Assert.Equal(("Closed", "A"), (Assert.Single(log.Records).StateText, log.Records[0].AcknowledgedBy));
        log.Unwatch(alarm);
        alarm.IsActive = true;
        Assert.Single(log.Records);
    }

    [Fact]
    public void A_full_log_drops_the_oldest_closed_record_first()
    {
        AlarmItem open = new("Open"), other = new("Other");
        var log = new AlarmLog(3);
        log.Watch(open, other);
        open.IsActive = true;
        for (var i = 0; i < 6; i++) { other.IsActive = true; other.Acknowledge(i.ToString()); other.IsActive = false; }
        Assert.Equal(["Other 5", "Other 4", "Open "], log.Records.Select(r => $"{r.Name} {r.AcknowledgedBy}"));
        for (var i = 0; i < 5; i++) { open.IsActive = false; open.IsActive = true; } // all unacknowledged
        Assert.Equal(3, log.Records.Count);
        open.Acknowledge();
        open.IsActive = false;
        Assert.All(log.Records, r => Assert.True(r.IsClosed));
    }

    [Fact]
    public void The_table_follows_the_log_and_its_filters_follow_changes() => Wpf.Run(window =>
    {
        AlarmItem oil = new("Oil"), fan = new("Fan", AlarmSeverity.Warning);
        var log = new AlarmLog(5);
        log.Watch(oil, fan);
        var history = Show(window, log);
        oil.IsActive = true;
        fan.IsActive = true;
        Wpf.Settle();
        Assert.Equal(["Fan", "Oil"], history.Items.Cast<AlarmRecord>().Select(r => r.Name));

        history.RowFilter = r => ((AlarmRecord)r).AcknowledgedAt is null;
        Wpf.Settle();
        oil.Acknowledge();
        Wpf.Settle();
        Assert.Equal(["Fan"], history.Items.Cast<AlarmRecord>().Select(r => r.Name));
        history.RowFilter = null;
        history.SearchText = "Oil";
        Wpf.Settle();
        Assert.Equal(["Oil"], history.Items.Cast<AlarmRecord>().Select(r => r.Name));
        history.SearchText = "";
        for (var i = 0; i < 12; i++) { fan.IsActive = !fan.IsActive; fan.Acknowledge(); Wpf.Settle(); }
        Assert.Equal(log.Records, history.Items.Cast<AlarmRecord>());
        history.Records = [new AlarmRecord("Stored", AlarmSeverity.Alarm, DateTime.Now)];
        Wpf.Settle();
        Assert.Single(history.Items);
    });

    [Fact]
    public void Two_tables_on_one_log_filter_separately_and_do_not_leak() => Wpf.Run(window =>
    {
        var oil = new AlarmItem("Oil");
        var log = new AlarmLog();
        log.Watch(oil);
        oil.IsActive = true;
        var first = Show(window, log);
        first.SearchText = "nothing";
        var second = new UiAlarmHistory { Records = log.Records };
        Wpf.Settle();
        Assert.Equal((0, 1), (first.Items.Count, second.Items.Count));

        [MethodImpl(MethodImplOptions.NoInlining)]
        WeakReference Make() => new(new UiAlarmHistory { Records = log.Records });
        var gone = Make();
        for (var i = 0; i < 5 && gone.IsAlive; i++) { Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle); GC.Collect(); GC.WaitForPendingFinalizers(); }
        Assert.False(gone.IsAlive);
    });

    [Fact]
    public void The_panel_records_its_operator() => Wpf.Run(_ =>
    {
        var oil = new AlarmItem("Oil") { IsActive = true };
        var panel = new UiAlarmPanel { Operator = "J. Doe" };
        panel.Alarms.Add(oil);
        panel.AcknowledgeAll();
        Assert.Equal("J. Doe", oil.AcknowledgedBy);
    });
}
