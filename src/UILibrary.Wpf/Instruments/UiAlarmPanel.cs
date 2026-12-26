using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media.Animation;

namespace UILibrary.Wpf.Instruments;

public sealed class AlarmsAcknowledgedEventArgs(IReadOnlyList<AlarmItem> alarms) : EventArgs
{
    public IReadOnlyList<AlarmItem> Alarms { get; } = alarms;
}

/// <summary>
/// Alarm tiles in fixed places. An alarm flashes until it is acknowledged, by its tile or all at once. For display only:
/// acknowledging resets nothing in the equipment.
/// </summary>
[TemplatePart(Name = "PART_Summary", Type = typeof(TextBlock))]
public class UiAlarmPanel : Control
{
    /// <summary>Acknowledges every alarm that needs it.</summary>
    public static readonly RoutedCommand AcknowledgeAllCommand = new(nameof(AcknowledgeAllCommand), typeof(UiAlarmPanel));

    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(nameof(Label), typeof(string), typeof(UiAlarmPanel), new PropertyMetadata(UiTexts.Get("Alarms")));
    public static readonly DependencyProperty ColumnsProperty = DependencyProperty.Register(nameof(Columns), typeof(int), typeof(UiAlarmPanel), new PropertyMetadata(4), v => (int)v is >= 1 and <= 50);
    public static readonly DependencyProperty AllowAcknowledgeAllProperty = DependencyProperty.Register(nameof(AllowAcknowledgeAll), typeof(bool), typeof(UiAlarmPanel),
        new PropertyMetadata(true, (_, _) => CommandManager.InvalidateRequerySuggested()));
    public static readonly DependencyProperty OperatorProperty = DependencyProperty.Register(nameof(Operator), typeof(string), typeof(UiAlarmPanel), new PropertyMetadata(null));
    public static readonly DependencyProperty AlarmsProperty = DependencyProperty.Register(nameof(Alarms), typeof(ObservableCollection<AlarmItem>), typeof(UiAlarmPanel),
        new PropertyMetadata(null, (d, e) => ((UiAlarmPanel)d).OnAlarmsReplaced((ObservableCollection<AlarmItem>?)e.OldValue)));
    public static readonly DependencyProperty AllowShelveProperty = DependencyProperty.Register(nameof(AllowShelve), typeof(bool), typeof(UiAlarmPanel), new PropertyMetadata(false));
    private static readonly DependencyPropertyKey SummaryKey = DependencyProperty.RegisterReadOnly(nameof(Summary), typeof(string), typeof(UiAlarmPanel), new PropertyMetadata(""));
    public static readonly DependencyProperty SummaryProperty = SummaryKey.DependencyProperty;
    /// <summary>Strength of the flashing parts, 0 to 1. One value for the panel, so that its tiles flash together.</summary>
    public static readonly DependencyProperty FlashProperty = DependencyProperty.Register(nameof(Flash), typeof(double), typeof(UiAlarmPanel), new PropertyMetadata(1.0));

    static UiAlarmPanel()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiAlarmPanel), new FrameworkPropertyMetadata(typeof(UiAlarmPanel)));
        FocusableProperty.OverrideMetadata(typeof(UiAlarmPanel), new FrameworkPropertyMetadata(false));
    }

    private readonly HashSet<AlarmItem> _watched = [];
    private int _waiting;

    public UiAlarmPanel()
    {
        Alarms = [];
        CommandBindings.Add(new CommandBinding(AcknowledgeAllCommand, (_, _) => AcknowledgeAll(),
            (_, e) => e.CanExecute = AllowAcknowledgeAll && Unacknowledged > 0));
        AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((_, e) =>
        {
            if (e.OriginalSource is ButtonBase { DataContext: AlarmItem alarm }) Acknowledge(alarm);
        }));
        ContextMenuOpening += OnMenuOpening;
        Loaded += (_, _) => Animate();
        Unloaded += (_, _) => Animate();
        IsVisibleChanged += (_, _) => Animate();
    }

    public string? Label { get => (string?)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public int Columns { get => (int)GetValue(ColumnsProperty); set => SetValue(ColumnsProperty, value); }
    /// <summary>False hides the button, so that each alarm has to be acknowledged on its own.</summary>
    public bool AllowAcknowledgeAll { get => (bool)GetValue(AllowAcknowledgeAllProperty); set => SetValue(AllowAcknowledgeAllProperty, value); }
    /// <summary>Lets the user shelve an alarm for some time, in the right-click menu of its tile. Off by default, as not every site allows it.</summary>
    public bool AllowShelve { get => (bool)GetValue(AllowShelveProperty); set => SetValue(AllowShelveProperty, value); }
    /// <summary>The times to choose from: 15 minutes, 1 hour and 8 hours to begin with.</summary>
    public IList<TimeSpan> ShelveTimes { get; } = [TimeSpan.FromMinutes(15), TimeSpan.FromHours(1), TimeSpan.FromHours(8)];
    /// <summary>Who is at the panel. Recorded with each acknowledgement and shelving; the panel does not check it.</summary>
    public string? Operator { get => (string?)GetValue(OperatorProperty); set => SetValue(OperatorProperty, value); }
    public ObservableCollection<AlarmItem> Alarms { get => (ObservableCollection<AlarmItem>)GetValue(AlarmsProperty); set => SetValue(AlarmsProperty, value); }
    public string Summary => (string)GetValue(SummaryProperty);
    public double Flash { get => (double)GetValue(FlashProperty); set => SetValue(FlashProperty, value); }

    public int Unacknowledged => _watched.Count(a => a.NeedsAcknowledge);
    internal bool IsAnimated { get; private set; }

    /// <summary>Raised after someone acknowledged alarms on this panel, for logging or to pass it on to the controller.</summary>
    public event EventHandler<AlarmsAcknowledgedEventArgs>? Acknowledged;

    public void AcknowledgeAll() => Acknowledge([.. (Alarms ?? []).Distinct()]);

    public void Acknowledge(params IReadOnlyList<AlarmItem> alarms)
    {
        var done = alarms.Where(a => a.Acknowledge(Operator)).ToArray();
        if (done.Length > 0) Acknowledged?.Invoke(this, new(done));
    }

    private void OnMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (!AllowShelve || e.OriginalSource is not FrameworkElement { DataContext: AlarmItem alarm } source) return;
        var menu = MenuFor(alarm);
        (menu.PlacementTarget, menu.Placement) = (source, e.CursorLeft < 0 ? PlacementMode.Bottom : PlacementMode.MousePoint); // -1 is from the keyboard
        menu.IsOpen = true;
        e.Handled = true;
    }

    internal ContextMenu MenuFor(AlarmItem alarm)
    {
        var menu = new ContextMenu();
        if (alarm.NeedsAcknowledge) Add(UiTexts.Get("Acknowledge"), () => Acknowledge(alarm));
        foreach (var time in ShelveTimes) Add(UiTexts.Get("Shelve for ") + Words(time), () => alarm.Shelve(time, Operator));
        if (alarm.IsShelved) Add(UiTexts.Get("End shelving"), () => alarm.Unshelve(Operator));
        return menu;

        void Add(string header, Action action)
        {
            var item = new MenuItem { Header = header };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }

        static string Words(TimeSpan time) => time.TotalDays >= 1 && time.Ticks % TimeSpan.TicksPerDay == 0 ? time.Days == 1 ? UiTexts.Get("1 day") : UiTexts.Fill($"{time.Days} days")
            : time.TotalHours >= 1 && time.Ticks % TimeSpan.TicksPerHour == 0 ? (int)time.TotalHours == 1 ? UiTexts.Get("1 hour") : UiTexts.Fill($"{(int)time.TotalHours} hours")
            : (int)Math.Ceiling(time.TotalMinutes) == 1 ? UiTexts.Get("1 minute") : UiTexts.Fill($"{(int)Math.Ceiling(time.TotalMinutes)} minutes");
    }

    private void OnAlarmsReplaced(ObservableCollection<AlarmItem>? old)
    {
        if (old is not null) CollectionChangedEventManager.RemoveHandler(old, OnAlarmsChanged);
        if (Alarms is not null) CollectionChangedEventManager.AddHandler(Alarms, OnAlarmsChanged);
        OnAlarmsChanged(null, null);
    }

    // Weak, because an app keeps its alarms longer than its panels.
    private void OnAlarmsChanged(object? sender, NotifyCollectionChangedEventArgs? e)
    {
        foreach (var gone in _watched.Except(Alarms ?? []).ToArray())
        {
            _watched.Remove(gone);
            PropertyChangedEventManager.RemoveHandler(gone, OnAlarmChanged, "");
        }
        foreach (var alarm in Alarms ?? [])
            if (_watched.Add(alarm)) PropertyChangedEventManager.AddHandler(alarm, OnAlarmChanged, "");
        Update();
    }

    private void OnAlarmChanged(object? sender, PropertyChangedEventArgs e)
    {
        // A measured value changes all the time, and the state then tells everything.
        if (string.IsNullOrEmpty(e.PropertyName)) Update();
    }

    private void Update()
    {
        var waiting = Unacknowledged;
        var active = _watched.Count(a => a.IsActive);
        var shelved = _watched.Count(a => a.IsShelved);
        SetValue(SummaryKey, (waiting == 0 && active == 0 ? UiTexts.Get("All normal") : UiTexts.Fill($"{waiting} to acknowledge, {active} active")) + (shelved > 0 ? UiTexts.Fill($", {shelved} shelved") : ""));
        Animate();
        CommandManager.InvalidateRequerySuggested();
        // Screen readers announce more alarms, not each acknowledgement.
        if (waiting > _waiting && GetTemplateChild("PART_Summary") is TextBlock summary)
            UIElementAutomationPeer.FromElement(summary)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        _waiting = waiting;
    }

    // Once a second. Without Windows animations the tiles stay lit; their text and border still tell the state.
    private void Animate()
    {
        var animate = IsLoaded && IsVisible && SystemParameters.ClientAreaAnimation && Unacknowledged > 0;
        if (animate == IsAnimated) return;
        IsAnimated = animate;
        BeginAnimation(FlashProperty, !animate ? null : new DoubleAnimationUsingKeyFrames
        {
            Duration = TimeSpan.FromSeconds(1), RepeatBehavior = RepeatBehavior.Forever,
            KeyFrames = { new DiscreteDoubleKeyFrame(1, TimeSpan.Zero), new DiscreteDoubleKeyFrame(0.15, TimeSpan.FromSeconds(0.6)) },
        });
    }
}

/// <summary>Leaves the mouse wheel to the page while all tiles are in view.</summary>
internal sealed class AlarmScroller : ScrollViewer
{
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        if (ScrollableHeight > 0) base.OnMouseWheel(e);
    }
}
