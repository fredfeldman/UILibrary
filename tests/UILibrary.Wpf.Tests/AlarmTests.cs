using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Wpf.Tests;

public class AlarmTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    [Fact]
    public void An_alarm_goes_through_its_states()
    {
        var alarm = new AlarmItem("A");
        Assert.False(alarm.Acknowledge());
        alarm.IsActive = true;
        Assert.Equal(AlarmState.New, alarm.State);
        Assert.True(alarm.Acknowledge());
        Assert.Equal(AlarmState.Acknowledged, alarm.State);
        Assert.False(alarm.Acknowledge());
        alarm.IsActive = false;
        Assert.Equal(AlarmState.Normal, alarm.State);
        alarm.IsActive = true;
        Assert.Equal(AlarmState.New, alarm.State);
    }

    [Fact]
    public void A_missed_alarm_stays_until_acknowledged()
    {
        var alarm = new AlarmItem("A") { IsActive = true };
        alarm.IsActive = false;
        Assert.Equal((AlarmState.Cleared, true), (alarm.State, alarm.NeedsAcknowledge));
        alarm.IsActive = true;
        Assert.Equal((AlarmState.New, 2), (alarm.State, alarm.Count));
        alarm.IsActive = false;
        Assert.True(alarm.Acknowledge());
        Assert.Equal((AlarmState.Normal, false), (alarm.State, alarm.IsActive));
    }

    [Fact]
    public void The_detail_tells_when_and_how_often() => Wpf.Run(_ =>
    {
        var clock = new Clock();
        var alarm = new AlarmItem("Oil", AlarmSeverity.Warning, clock);
        Assert.Equal("Oil, warning, Normal", alarm.Description);
        foreach (var on in new[] { true, false, true }) { clock.Now += TimeSpan.FromMinutes(1); alarm.IsActive = on; }
        Assert.Equal(new DateTime(2026, 1, 1, 12, 3, 0), alarm.RaisedAt);
        Assert.StartsWith("12:03:00", alarm.Detail);
        Assert.EndsWith(", 2 times", alarm.Detail);
        clock.Now += TimeSpan.FromDays(1);
        Assert.StartsWith("1/1/2026", alarm.Detail);
        alarm.Acknowledge();
        alarm.IsActive = false;
        alarm.IsActive = true;
        Assert.Equal(1, alarm.Count);
    });

    private static UiAlarmPanel Show(Window window, params AlarmItem[] alarms)
    {
        var panel = new UiAlarmPanel { Alarms = [.. alarms] };
        window.Content = panel;
        Wpf.Settle();
        return panel;
    }

    private static Button[] Tiles(UiAlarmPanel panel) => [.. Wpf.Descendants(panel).OfType<Button>().Where(b => b.DataContext is AlarmItem)];
    private static Button AllButton(UiAlarmPanel panel) => Wpf.Descendants(panel).OfType<Button>().Single(b => b.Command == UiAlarmPanel.AcknowledgeAllCommand);

    private static void Click(Button button)
    {
        ((IInvokeProvider)new ButtonAutomationPeer(button).GetPattern(PatternInterface.Invoke)).Invoke();
        Wpf.Settle();
    }

    [Fact]
    public void A_tile_acknowledges_its_own_alarm_and_the_button_the_rest() => Wpf.Run(window =>
    {
        AlarmItem a = new("A") { IsActive = true }, b = new("B") { IsActive = true }, c = new("C") { IsActive = true }, d = new("D");
        c.IsActive = false;
        var panel = Show(window, a, b, c, d);
        var log = new List<string>();
        panel.Acknowledged += (_, e) => log.Add(string.Join("+", e.Alarms.Select(x => x.Name)));
        Assert.Equal("3 to acknowledge, 2 active", panel.Summary);
        Assert.Equal(4, Tiles(panel).Length);
        Click(Tiles(panel)[0]);
        Click(Tiles(panel)[0]);
        Click(Tiles(panel)[3]);
        Assert.Equal((AlarmState.Acknowledged, AlarmState.New, AlarmState.Cleared), (a.State, b.State, c.State));
        Click(AllButton(panel));
        Assert.Equal((AlarmState.Acknowledged, AlarmState.Normal), (b.State, c.State));
        Assert.Equal(["A", "B+C"], log);
        Assert.Equal("0 to acknowledge, 2 active", panel.Summary);
        Wpf.Settle();
        Assert.False(AllButton(panel).IsEnabled);
        (a.IsActive, b.IsActive) = (false, false);
        Assert.Equal("All normal", panel.Summary);
    });

    [Fact]
    public void Acknowledge_all_can_be_turned_off() => Wpf.Run(window =>
    {
        var panel = Show(window, new AlarmItem("A") { IsActive = true });
        panel.AllowAcknowledgeAll = false;
        Wpf.Settle();
        Assert.False(AllButton(panel).IsVisible);
        Assert.False(UiAlarmPanel.AcknowledgeAllCommand.CanExecute(null, panel));
    });

    [Fact]
    public void Only_unacknowledged_alarms_flash_and_together() => Wpf.Run(window =>
    {
        AlarmItem a = new("A") { IsActive = true }, b = new("B") { IsActive = true }, c = new("C") { IsActive = true };
        c.Acknowledge();
        var panel = Show(window, a, b, c);
        Assert.Equal(SystemParameters.ClientAreaAnimation, panel.IsAnimated);
        panel.BeginAnimation(UiAlarmPanel.FlashProperty, null);
        panel.Flash = 0.4;
        Wpf.Settle();
        double[] Edges() => [.. Tiles(panel).Select(t => ((Border)t.Template.FindName("Edge", t)).Opacity)];
        Assert.Equal([0.4, 0.4, 1], Edges());
        panel.AcknowledgeAll();
        Wpf.Settle();
        Assert.Equal([1.0, 1, 1], Edges());
        Assert.False(panel.IsAnimated);
        a.IsActive = false;
        a.IsActive = true;
        window.Content = null;
        Wpf.Settle();
        Assert.False(panel.IsAnimated);
    });

    [Fact]
    public void The_panel_follows_its_collection() => Wpf.Run(window =>
    {
        AlarmItem a = new("A") { IsActive = true }, b = new("B");
        var panel = Show(window, a);
        panel.Alarms.Add(b);
        b.IsActive = true;
        Assert.Equal(2, panel.Unacknowledged);
        panel.Alarms.Remove(a);
        a.Acknowledge();
        Assert.Equal("1 to acknowledge, 1 active", panel.Summary);
        panel.Alarms = [];
        Assert.Equal("All normal", panel.Summary);
        b.Acknowledge();
        Wpf.Settle();
        Assert.Empty(Tiles(panel));
    });

    [Fact]
    public void Tiles_say_their_state_and_shapes_differ_by_severity() => Wpf.Run(window =>
    {
        var panel = Show(window, new AlarmItem("Trip") { IsActive = true }, new AlarmItem("Filter", AlarmSeverity.Warning));
        var tiles = Tiles(panel);
        Assert.StartsWith("Trip, alarm, New, ", AutomationProperties.GetName(tiles[0]));
        Assert.Equal("Filter, warning, Normal", AutomationProperties.GetName(tiles[1]));
        var marks = tiles.Select(t => ((System.Windows.Shapes.Path)t.Template.FindName("Mark", t)).Data.ToString()).ToArray();
        Assert.NotEqual(marks[0], marks[1]);
        Assert.Equal("Alarms", AutomationProperties.GetName(panel));
    });

    [Fact]
    public void The_wheel_scrolls_the_page_unless_tiles_are_out_of_view() => Wpf.Run(window =>
    {
        var panel = new UiAlarmPanel { Columns = 1, Alarms = [new("A"), new("B"), new("C")] };
        var page = new ScrollViewer { Content = new StackPanel { Children = { panel, new Border { Height = 2000 } } } };
        window.Content = page;
        Wpf.Settle();
        void Turn()
        {
            Tiles(panel)[0].RaiseEvent(new System.Windows.Input.MouseWheelEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, -120) { RoutedEvent = UIElement.MouseWheelEvent });
            Wpf.Settle();
        }
        Turn();
        Assert.True(page.VerticalOffset > 0);
        page.ScrollToTop();
        panel.Height = 150;
        Wpf.Settle();
        Turn();
        Assert.Equal(0, page.VerticalOffset);
        Assert.True(Wpf.Descendants(panel).OfType<ScrollViewer>().First().VerticalOffset > 0);
    });

    [Fact]
    public void Alarms_do_not_keep_a_panel_alive() => Wpf.Run(_ =>
    {
        var alarm = new AlarmItem("A");
        var alarms = new System.Collections.ObjectModel.ObservableCollection<AlarmItem> { alarm };
        var panel = Make();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(panel.IsAlive);
        alarm.IsActive = true;

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        WeakReference Make() => new(new UiAlarmPanel { Alarms = alarms });
    });
}
