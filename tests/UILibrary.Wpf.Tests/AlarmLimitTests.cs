using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using UILibrary.Data;
using UILibrary.Wpf.Instruments;
using UILibrary.Wpf.LiveData;

namespace UILibrary.Wpf.Tests;

public class AlarmLimitTests
{
    /// <summary>A clock that the test moves, with its timers.</summary>
    private sealed class Clock : TimeProvider
    {
        private readonly List<Timer> _timers = [];
        private DateTimeOffset _now = new(2027, 1, 14, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        public int Waiting => _timers.Count;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new Timer(this, () => callback(state), _now + dueTime);
            _timers.Add(timer);
            return timer;
        }

        public void Go(double seconds)
        {
            _now += TimeSpan.FromSeconds(seconds);
            foreach (var timer in _timers.Where(t => t.Due <= _now).ToArray())
            {
                _timers.Remove(timer);
                timer.Action();
            }
            Wpf.Settle(); // they come through the user interface thread
        }

        private sealed class Timer(Clock clock, Action action, DateTimeOffset due) : ITimer
        {
            public Action Action { get; } = action;
            public DateTimeOffset Due { get; } = due;
            public bool Change(TimeSpan dueTime, TimeSpan period) => false;
            public void Dispose() => clock._timers.Remove(this);
            public ValueTask DisposeAsync() { Dispose(); return default; }
        }
    }

    [Fact]
    public void A_short_peak_raises_nothing() => Wpf.Run(_ =>
    {
        var clock = new Clock();
        var alarm = new AlarmItem("Hot", clock: clock) { RaiseDelay = TimeSpan.FromSeconds(10), ClearDelay = TimeSpan.FromSeconds(5) };
        alarm.Condition = true;
        clock.Go(9);
        Assert.False(alarm.IsActive);
        alarm.Condition = false;
        clock.Go(20);
        Assert.Equal((false, 0), (alarm.IsActive, clock.Waiting));
        alarm.Condition = true;
        clock.Go(10);
        Assert.True(alarm.IsActive);
        alarm.Condition = false;
        clock.Go(4);
        alarm.Condition = true;
        clock.Go(20);
        Assert.Equal((true, 1), (alarm.IsActive, alarm.Count));
        alarm.Condition = false;
        clock.Go(5);
        Assert.Equal(AlarmState.Cleared, alarm.State);
        // Setting it goes at once, and ends what was waiting.
        alarm.Condition = true;
        alarm.IsActive = false;
        clock.Go(20);
        Assert.False(alarm.IsActive);
        alarm.IsActive = true;
        Assert.True(alarm.Condition);
        Assert.Throws<ArgumentOutOfRangeException>(() => new AlarmItem("X") { RaiseDelay = TimeSpan.FromSeconds(-1) });
    });

    [Theory, InlineData(false, 1), InlineData(true, -1)]
    public void A_deadband_keeps_a_value_at_the_limit_quiet(bool isLow, int sign)
    {
        // The low limit is the mirror image.
        var alarm = new AlarmItem("Pressure") { Limit = sign * 25, IsLowLimit = isLow, Deadband = 2, Unit = "bar" };
        var steps = new (double Value, bool IsActive)[] { (24, false), (25, false), (25.1, true), (24, true), (23.1, true), (23, false), (24.9, false), (26, true), (double.NaN, true), (22, false) };
        foreach (var (value, isActive) in steps)
        {
            alarm.Value = sign * value;
            Assert.True(alarm.IsActive == isActive, $"at {value}");
        }
        Assert.Equal((isLow ? "below -25 bar" : "above 25 bar", isLow ? "-22 bar" : "22 bar"), (alarm.LimitText, alarm.ValueText));
        alarm.Limit = sign * 20;
        Assert.True(alarm.IsActive);
        Assert.Contains("22 bar", alarm.Detail);
        Assert.Throws<ArgumentOutOfRangeException>(() => new AlarmItem("X") { Deadband = -1 });
    }

    [Fact]
    public void A_shelved_alarm_asks_for_nothing_until_its_time() => Wpf.Run(_ =>
    {
        var clock = new Clock();
        var alarm = new AlarmItem("Filter", clock: clock) { IsActive = true };
        var steps = new List<string>();
        alarm.Occurred += (_, e) => steps.Add($"{e.Kind} {e.By}".Trim());
        alarm.Shelve(TimeSpan.FromMinutes(15), " Kim ");
        Assert.Equal((AlarmState.Shelved, false, true, false), (alarm.State, alarm.NeedsAcknowledge, alarm.IsActive, alarm.Acknowledge()));
        Assert.StartsWith("Shelved until 12:15", alarm.StateText);
        clock.Go(15 * 60);
        Assert.Equal((AlarmState.New, true, (string?)null), (alarm.State, alarm.NeedsAcknowledge, alarm.ShelvedBy));
        Assert.Equal(["Shelved Kim", "Unshelved"], steps);

        // Cleared meanwhile: nothing is left to do.
        alarm.Shelve(TimeSpan.FromMinutes(15), "Kim");
        alarm.IsActive = false;
        Assert.Equal((AlarmState.Shelved, "Kim"), (alarm.State, alarm.AcknowledgedBy));
        alarm.Shelve(TimeSpan.FromMinutes(30), "Kim"); // longer
        clock.Go(15 * 60);
        Assert.True(alarm.IsShelved);
        Assert.True(alarm.Unshelve("Lee"));
        Assert.False(alarm.Unshelve());
        Assert.Equal((AlarmState.Normal, "Unshelved Lee", 0), (alarm.State, steps[^1], clock.Waiting));

        // Raised while it is shelved, and still there.
        alarm.Shelve(TimeSpan.FromMinutes(15));
        alarm.IsActive = true;
        Assert.False(alarm.NeedsAcknowledge);
        clock.Go(15 * 60);
        Assert.Equal((AlarmState.New, 1), (alarm.State, alarm.Count));
        Assert.Throws<ArgumentOutOfRangeException>(() => alarm.Shelve(TimeSpan.Zero));
    });

    [Fact]
    public void The_history_has_the_value_and_the_limit() => Wpf.Run(window =>
    {
        var log = new AlarmLog();
        var (plain, hot) = (new AlarmItem("Door"), new AlarmItem("Hot") { Limit = 25, Unit = "°C", Format = "0.0" });
        log.Watch(plain, hot);
        var table = new UiAlarmHistory { Records = log.Records };
        window.Content = table;
        window.Show();
        plain.IsActive = true;
        Wpf.Settle();
        DataGridColumn Column(string header) => table.Columns.Single(c => (string)c.Header == header);
        Assert.Equal(Visibility.Collapsed, Column("Value").Visibility);
        hot.Shelve(TimeSpan.FromHours(1));
        hot.Value = 27.31;
        hot.Value = 30;
        Wpf.Settle();
        Assert.Equal(Visibility.Visible, Column("Value").Visibility);
        Assert.Equal(("27.3 °C", "25.0 °C", ""), (log.Records[0].ValueText, log.Records[0].LimitText, log.Records[1].ValueText));
        Assert.Equal(2, log.Records.Count);
        hot.Value = 20;
        Assert.True(log.Records[0].IsClosed);
        Column("Value").Visibility = Visibility.Collapsed; // by the user
        hot.Value = 40;
        Wpf.Settle();
        Assert.Equal((Visibility.Collapsed, 3), (Column("Value").Visibility, log.Records.Count));
        // One that is up and shelved is recorded too.
        var later = new AlarmLog();
        later.Watch(hot);
        Assert.Single(later.Records);
    });

    [Fact]
    public void The_menu_of_a_tile_shelves() => Wpf.Run(window =>
    {
        var alarm = new AlarmItem("Filter") { IsActive = true };
        var panel = new UiAlarmPanel { Alarms = [alarm], AllowShelve = true, Operator = "Kim" };
        window.Content = panel;
        window.Show();
        Wpf.Settle();
        string[] Items() => [.. panel.MenuFor(alarm).Items.Cast<MenuItem>().Select(i => (string)i.Header)];
        Assert.Equal(["Acknowledge", "Shelve for 15 minutes", "Shelve for 1 hour", "Shelve for 8 hours"], Items());
        ((MenuItem)panel.MenuFor(alarm).Items[2]!).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.Equal((true, "Kim"), (alarm.IsShelved, alarm.ShelvedBy));
        Assert.Equal("0 to acknowledge, 1 active, 1 shelved", panel.Summary);
        Assert.Equal("End shelving", Items()[^1]);
        // A click on a shelved tile does nothing.
        Wpf.Descendants(panel).OfType<Button>().Last().RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.True(alarm.IsShelved);
        alarm.Unshelve();
        Assert.Equal("1 to acknowledge, 1 active", panel.Summary);
    });

    [Fact]
    public void A_track_follows_the_names_of_states() => Wpf.Run(_ =>
    {
        var source = new PointSource();
        source.AddConnection(new SimulatedConnection("S") { PollInterval = TimeSpan.FromMilliseconds(50) });
        source.AddPoint(new("Mode", "S", "value 3") { States = new Dictionary<int, string> { [3] = "Defrost" } });
        var track = new StateTrack("Cooler");
        using var following = track.Follow(source, "Mode");
        source.Start();
        for (var i = 0; i < 500 && track.State is null; i++) { Thread.Sleep(10); Wpf.Settle(); }
        Assert.Equal("Defrost", track.State);
        var stopping = source.StopAsync();
        for (var i = 0; i < 500 && track.State is not null; i++) { Thread.Sleep(10); Wpf.Settle(); }
        Assert.Null(track.State);
        Assert.True(stopping.IsCompleted);
    });

    [Fact]
    public void An_alarm_follows_a_point_by_its_limit() => Wpf.Run(_ =>
    {
        var source = new PointSource();
        source.AddConnection(new SimulatedConnection("S"));
        source.AddPoint(new("P", "S", "value 5") { Unit = "bar", Format = "0.0" });
        var alarm = new AlarmItem("High") { Limit = 25 };
        using (alarm.Follow(source, "P")) Assert.Equal("above 25.0 bar", alarm.LimitText);
        Assert.Throws<ArgumentException>(() => new AlarmItem("X").Follow(source, "P"));
    });
}
