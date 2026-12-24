using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace UILibrary.Wpf.Controls;

/// <summary>Short messages over a window, in the lower right corner unless its alignment is set. Put it last in the grid it lies over.</summary>
[TemplatePart(Name = ItemsPart, Type = typeof(ItemsControl))]
public class UiNotifications : Control
{
    private const string ItemsPart = "PART_Items";
    private readonly ObservableCollection<Notification> _shown = [];
    private readonly Dictionary<Notification, DispatcherTimer> _open = [];
    private ItemsControl? _items;
    private IInputElement? _focusBefore;

    /// <summary>Runs the action of the message in the parameter, and closes it.</summary>
    public static readonly RoutedCommand ActCommand = new(nameof(ActCommand), typeof(UiNotifications));
    /// <summary>Closes the message in the parameter.</summary>
    public static readonly RoutedCommand CloseCommand = new(nameof(CloseCommand), typeof(UiNotifications));
    public static readonly RoutedCommand CloseAllCommand = new(nameof(CloseAllCommand), typeof(UiNotifications));

    static UiNotifications()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiNotifications), new FrameworkPropertyMetadata(typeof(UiNotifications)));
        FocusableProperty.OverrideMetadata(typeof(UiNotifications), new FrameworkPropertyMetadata(false));
    }

    public UiNotifications()
    {
        Shown = new(_shown);
        CommandBindings.Add(new CommandBinding(CloseCommand, (_, e) => Close(e.Parameter as Notification)));
        CommandBindings.Add(new CommandBinding(CloseAllCommand, (_, _) => Messages?.Clear()));
        CommandBindings.Add(new CommandBinding(ActCommand, (_, e) =>
        {
            var notification = e.Parameter as Notification;
            Close(notification);
            notification?.Action?.Invoke();
        }));
        IsVisibleChanged += (_, _) => RestartTimes();
        SetCurrentValue(MessagesProperty, new NotificationList());
    }

    public static readonly DependencyProperty MessagesProperty = DependencyProperty.Register(
        nameof(Messages), typeof(NotificationList), typeof(UiNotifications), new PropertyMetadata(null, (d, e) =>
        {
            var host = (UiNotifications)d;
            // Weakly: the list may belong to a view model that outlives the window.
            if (e.OldValue is NotificationList old) CollectionChangedEventManager.RemoveHandler(old, host.OnMessagesChanged);
            if (e.NewValue is NotificationList now) CollectionChangedEventManager.AddHandler(now, host.OnMessagesChanged);
            host.Update();
        }));
    public static readonly DependencyProperty MaxShownProperty = DependencyProperty.Register(
        nameof(MaxShown), typeof(int), typeof(UiNotifications), new PropertyMetadata(4, (d, _) => ((UiNotifications)d).Update()), value => (int)value > 0);
    private static readonly DependencyPropertyKey HiddenCountKey = DependencyProperty.RegisterReadOnly(
        nameof(HiddenCount), typeof(int), typeof(UiNotifications), new PropertyMetadata(0));
    public static readonly DependencyProperty HiddenCountProperty = HiddenCountKey.DependencyProperty;

    /// <summary>All messages. The control has a list of its own until this is set.</summary>
    public NotificationList? Messages { get => (NotificationList?)GetValue(MessagesProperty); set => SetValue(MessagesProperty, value); }
    /// <summary>How many show at once: the newest. The others are counted above them.</summary>
    public int MaxShown { get => (int)GetValue(MaxShownProperty); set => SetValue(MaxShownProperty, value); }
    /// <summary>How many messages do not fit in <see cref="MaxShown"/>.</summary>
    public int HiddenCount => (int)GetValue(HiddenCountProperty);
    /// <summary>The messages on show.</summary>
    public ReadOnlyObservableCollection<Notification> Shown { get; }

    /// <summary>Shows a message, as <see cref="NotificationList.Show"/> does.</summary>
    public Notification Show(string text, Tone tone = Tone.Neutral, string? title = null, string? actionText = null, Action? action = null)
    {
        if (Messages is null) SetCurrentValue(MessagesProperty, new NotificationList());
        return Messages!.Show(text, tone, title, actionText, action);
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _items = GetTemplateChild(ItemsPart) as ItemsControl;
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);

    protected override void OnMouseEnter(MouseEventArgs e) { base.OnMouseEnter(e); RestartTimes(); }
    protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); RestartTimes(); }

    protected override void OnPreviewGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnPreviewGotKeyboardFocus(e);
        if (!IsKeyboardFocusWithin) _focusBefore = e.OldFocus;
    }

    protected override void OnIsKeyboardFocusWithinChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnIsKeyboardFocusWithinChanged(e);
        RestartTimes();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.Key != Key.Escape || (e.OriginalSource as FrameworkElement)?.DataContext is not Notification notification || !_shown.Contains(notification)) return;
        Close(notification);
        e.Handled = true;
    }

    private void Close(Notification? notification)
    {
        if (notification is not null) Messages?.Remove(notification);
    }

    private void OnMessagesChanged(object? sender, NotifyCollectionChangedEventArgs e) => Update();

    private void OnNotificationChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not Notification notification || !_open.TryGetValue(notification, out var timer)) return;
        Restart(notification, timer);
        if (e.PropertyName is nameof(Notification.Text) or nameof(Notification.Title)) Announce(notification);
    }

    private void Update()
    {
        var messages = Messages ?? [];
        foreach (var gone in _open.Keys.Except(messages).ToList())
        {
            _open.Remove(gone, out var timer);
            timer!.Stop();
            PropertyChangedEventManager.RemoveHandler(gone, OnNotificationChanged, "");
        }
        foreach (var added in messages.Except(_open.Keys).ToList())
        {
            var timer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher);
            timer.Tick += (_, _) => { timer.Stop(); Close(added); };
            _open[added] = timer;
            PropertyChangedEventManager.AddHandler(added, OnNotificationChanged, "");
            Restart(added, timer);
            Announce(added);
        }

        var shown = messages.Distinct().TakeLast(MaxShown).ToList();
        // A message that closes under the focus gives it back to where it came from.
        if (_shown.Except(shown).Any(n => (_items?.ItemContainerGenerator.ContainerFromItem(n) as UIElement)?.IsKeyboardFocusWithin == true)) _focusBefore?.Focus();
        // Change by change, so that the messages that stay keep their elements.
        foreach (var gone in _shown.Except(shown).ToList()) _shown.Remove(gone);
        for (var i = 0; i < shown.Count; i++)
        {
            var at = _shown.IndexOf(shown[i]);
            if (at < 0) _shown.Insert(i, shown[i]);
            else if (at != i) _shown.Move(at, i);
        }
        SetValue(HiddenCountKey, _open.Count - shown.Count);
    }

    private void RestartTimes()
    {
        foreach (var (notification, timer) in _open) Restart(notification, timer);
    }

    // No time runs out while the user is at the messages, or cannot see them.
    private void Restart(Notification notification, DispatcherTimer timer)
    {
        timer.Stop();
        if (notification.TimeOnShow <= TimeSpan.Zero || !IsVisible || IsMouseOver || IsKeyboardFocusWithin) return;
        timer.Interval = notification.TimeOnShow;
        timer.Start();
    }

    // For screen readers.
    private void Announce(Notification notification)
    {
        if (!AutomationPeer.ListenerExists(AutomationEvents.Notification)) return;
        UIElementAutomationPeer.CreatePeerForElement(this)?.RaiseNotificationEvent(AutomationNotificationKind.Other,
            notification.Tone is Tone.Warning or Tone.Danger ? AutomationNotificationProcessing.ImportantAll : AutomationNotificationProcessing.All,
            string.Join(". ", new[] { notification.Title, notification.Text }.Where(t => !string.IsNullOrEmpty(t))), nameof(UiNotifications));
    }
}
