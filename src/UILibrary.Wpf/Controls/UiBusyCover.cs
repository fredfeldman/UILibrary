using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace UILibrary.Wpf.Controls;

/// <summary>
/// Covers its content while something is under way. The content takes no input from the moment <see cref="IsBusy"/> is set. The Background is what the
/// content fades to: set it to the color below the content when that is not the window.
/// </summary>
[TemplatePart(Name = ContentPart, Type = typeof(UIElement))]
[TemplatePart(Name = CoverPart, Type = typeof(UIElement))]
public class UiBusyCover : ContentControl
{
    private const string ContentPart = "PART_Content";
    private const string CoverPart = "PART_Cover";
    private readonly DispatcherTimer _delay;
    private UIElement? _content;
    private UIElement? _cover;
    private IInputElement? _focusBefore;

    static UiBusyCover()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiBusyCover), new FrameworkPropertyMetadata(typeof(UiBusyCover)));
        FocusableProperty.OverrideMetadata(typeof(UiBusyCover), new FrameworkPropertyMetadata(false));
    }

    public UiBusyCover()
    {
        _delay = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher);
        _delay.Tick += (_, _) => Cover();
        // Another scope takes the buttons of the content out of reach of Enter, Esc and Alt keys.
        AccessKeyManager.AddAccessKeyPressedHandler(this, (_, e) =>
        {
            if (!IsBusy || e.Scope is not null) return;
            e.Scope = this;
            e.Handled = true;
        });
    }

    public static readonly DependencyProperty IsBusyProperty = DependencyProperty.Register(
        nameof(IsBusy), typeof(bool), typeof(UiBusyCover), new PropertyMetadata(false, (d, _) => ((UiBusyCover)d).OnIsBusyChanged()));
    public static readonly DependencyProperty DelayProperty = DependencyProperty.Register(
        nameof(Delay), typeof(TimeSpan), typeof(UiBusyCover), new PropertyMetadata(TimeSpan.FromMilliseconds(300)));
    public static readonly DependencyProperty MessageProperty = DependencyProperty.Register(
        nameof(Message), typeof(string), typeof(UiBusyCover), new PropertyMetadata(null, (d, _) => ((UiBusyCover)d).Announce()));
    public static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(
        nameof(Progress), typeof(double?), typeof(UiBusyCover), new PropertyMetadata(null));
    public static readonly DependencyProperty CancelCommandProperty = DependencyProperty.Register(
        nameof(CancelCommand), typeof(ICommand), typeof(UiBusyCover), new PropertyMetadata(null));
    private static readonly DependencyPropertyKey IsCoveringKey = DependencyProperty.RegisterReadOnly(
        nameof(IsCovering), typeof(bool), typeof(UiBusyCover), new PropertyMetadata(false));
    public static readonly DependencyProperty IsCoveringProperty = IsCoveringKey.DependencyProperty;

    /// <summary>Blocks the content, and covers it after <see cref="Delay"/>.</summary>
    public bool IsBusy { get => (bool)GetValue(IsBusyProperty); set => SetValue(IsBusyProperty, value); }
    /// <summary>Time before the cover shows, so that short work does not flash. 0.3 seconds unless set.</summary>
    public TimeSpan Delay { get => (TimeSpan)GetValue(DelayProperty); set => SetValue(DelayProperty, value); }
    /// <summary>What is under way.</summary>
    public string? Message { get => (string?)GetValue(MessageProperty); set => SetValue(MessageProperty, value); }
    /// <summary>How far it is, from 0 to 100. Null when that is not known.</summary>
    public double? Progress { get => (double?)GetValue(ProgressProperty); set => SetValue(ProgressProperty, value); }
    /// <summary>Shows a Cancel button that runs this.</summary>
    public ICommand? CancelCommand { get => (ICommand?)GetValue(CancelCommandProperty); set => SetValue(CancelCommandProperty, value); }
    /// <summary>Whether the cover is on show.</summary>
    public bool IsCovering => (bool)GetValue(IsCoveringProperty);

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _content = GetTemplateChild(ContentPart) as UIElement;
        _cover = GetTemplateChild(CoverPart) as UIElement;
        if (_cover is not null) _cover.Visibility = IsBusy ? Visibility.Visible : Visibility.Collapsed;
        if (_content is not null) _content.IsEnabled = !IsCovering;
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        // Alt+F4 and the like are for the window.
        if (e.Key != Key.System && BlocksKeys) e.Handled = true;
    }

    protected override void OnPreviewTextInput(TextCompositionEventArgs e)
    {
        base.OnPreviewTextInput(e);
        if (BlocksKeys) e.Handled = true;
    }

    private bool BlocksKeys => IsBusy && _cover?.IsKeyboardFocusWithin != true;

    private void OnIsBusyChanged()
    {
        _delay.Stop();
        if (!IsBusy)
        {
            Uncover();
            return;
        }
        if (_cover is not null) _cover.Visibility = Visibility.Visible; // see-through until it covers
        if (Delay <= TimeSpan.Zero) Cover();
        else
        {
            _delay.Interval = Delay;
            _delay.Start();
        }
    }

    private void Cover()
    {
        _delay.Stop();
        // Before the content is disabled, or the focus would go to the window and not come back.
        if (_content is not null && FocusedElement is Visual focused && _content.IsAncestorOf(focused))
        {
            _focusBefore = (IInputElement)focused;
            _cover?.Focus();
        }
        SetValue(IsCoveringKey, true);
        if (_content is not null) _content.IsEnabled = false;
        Announce();
    }

    private void Uncover()
    {
        var before = _focusBefore;
        _focusBefore = null;
        SetValue(IsCoveringKey, false);
        if (_content is not null) _content.IsEnabled = true;
        // Not when the user went on to something else.
        if (before is not null && (FocusedElement is null || (FocusedElement is Visual now && _cover?.IsAncestorOf(now) == true))) before.Focus();
        if (_cover is not null) _cover.Visibility = Visibility.Collapsed;
    }

    private IInputElement? FocusedElement => FocusManager.GetFocusScope(this) is { } scope ? FocusManager.GetFocusedElement(scope) : null;

    // For screen readers.
    private void Announce()
    {
        if (IsCovering && Message is { Length: > 0 } message && AutomationPeer.ListenerExists(AutomationEvents.Notification))
            UIElementAutomationPeer.CreatePeerForElement(this)?.RaiseNotificationEvent(
                AutomationNotificationKind.Other, AutomationNotificationProcessing.MostRecent, message, nameof(UiBusyCover));
    }
}
