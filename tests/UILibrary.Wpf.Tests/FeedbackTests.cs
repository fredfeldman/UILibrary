using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Tests;

public class FeedbackTests
{
    private static readonly TimeSpan Soon = TimeSpan.FromMilliseconds(80);

    /// <summary>Lets timers run until the condition holds, or for a generous time.</summary>
    private static bool Within(Func<bool> condition, int milliseconds = 5000)
    {
        var clock = Stopwatch.StartNew();
        while (!condition() && clock.ElapsedMilliseconds < milliseconds) { Thread.Sleep(5); Wpf.Settle(); }
        return condition();
    }

    private sealed class Command(Action action) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => action();
    }

    private static void Click(Button button) =>
        ((System.Windows.Automation.Provider.IInvokeProvider)new System.Windows.Automation.Peers.ButtonAutomationPeer(button)).Invoke();

    private static (UiBusyCover Cover, TextBox Box, Button Save) ShowCover(Window window, TimeSpan delay)
    {
        var (box, save) = (new TextBox(), new Button { Content = "_Save", IsDefault = true });
        var cover = new UiBusyCover { Delay = delay, Content = new StackPanel { Children = { box, save } } };
        window.Content = new DockPanel { Children = { cover } };
        Wpf.Settle();
        return (cover, box, save);
    }

    private static bool Shows(UiBusyCover cover, string text) => Wpf.Descendants(cover).OfType<TextBlock>().Any(t => t.IsVisible && t.Text == text);

    [Fact]
    public void The_cover_blocks_at_once_and_shows_after_its_delay() => Wpf.Run(window =>
    {
        var (cover, box, save) = ShowCover(window, Soon);
        cover.Message = "Reading";
        var inBox = box.TranslatePoint(new Point(5, 5), cover);
        Assert.True(box.IsAncestorOf((DependencyObject)cover.InputHitTest(inBox)));
        cover.IsBusy = true;
        Wpf.Settle();
        Assert.False(box.IsAncestorOf((DependencyObject)cover.InputHitTest(inBox)));
        Assert.True(Within(() => cover.IsCovering));
        Wpf.Settle();
        Assert.True(Shows(cover, "Reading"));
        Assert.False(box.IsEnabled || save.IsEnabled);
        cover.IsBusy = false;
        Wpf.Settle();
        Assert.False(cover.IsCovering || Shows(cover, "Reading"));
        Assert.True(box.IsEnabled && save.IsEnabled);
        Assert.True(box.IsAncestorOf((DependencyObject)cover.InputHitTest(inBox)));
    });

    [Fact]
    public void Short_work_shows_no_cover() => Wpf.Run(window =>
    {
        var (cover, box, _) = ShowCover(window, Soon);
        cover.IsBusy = true;
        cover.IsBusy = false;
        Assert.False(Within(() => cover.IsCovering || !box.IsEnabled, 300));
    });

    [Fact]
    public void Keys_do_not_reach_the_content_before_the_cover_shows() => Wpf.Run(window =>
    {
        var (cover, box, save) = ShowCover(window, TimeSpan.FromMinutes(1));
        var clicks = 0;
        save.Click += (_, _) => clicks++;
        bool Press(Key key)
        {
            var e = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(box)!, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            box.RaiseEvent(e);
            return e.Handled;
        }
        void Enter() => AccessKeyManager.ProcessKey(PresentationSource.FromVisual(box), "\r", false);
        Assert.False(Press(Key.A));
        Enter();
        Assert.Equal(1, clicks);
        cover.IsBusy = true;
        Assert.True(Press(Key.A));
        Enter(); // the default button
        Assert.Equal(1, clicks);
        cover.IsBusy = false;
        Enter();
        Assert.Equal(2, clicks);
    });

    [Theory]
    [InlineData(0)]
    [InlineData(80)]
    public void The_focus_returns_unless_the_user_went_elsewhere(int delay) => Wpf.Run(window =>
    {
        var (cover, box, _) = ShowCover(window, TimeSpan.FromMilliseconds(delay));
        var other = new TextBox();
        ((DockPanel)window.Content).Children.Insert(0, other);
        Wpf.Settle();
        box.Focus();
        cover.IsBusy = true;
        Assert.True(Within(() => cover.IsCovering));
        Wpf.Settle();
        Assert.NotSame(box, FocusManager.GetFocusedElement(window));
        cover.IsBusy = false;
        Wpf.Settle();
        Assert.Same(box, FocusManager.GetFocusedElement(window));
        cover.IsBusy = true;
        Assert.True(Within(() => cover.IsCovering));
        other.Focus();
        cover.IsBusy = false;
        Wpf.Settle();
        Assert.Same(other, FocusManager.GetFocusedElement(window));
    });

    [Fact]
    public void The_cover_shows_progress_and_cancels() => Wpf.Run(window =>
    {
        var cancelled = 0;
        var cover = new UiBusyCover { Delay = TimeSpan.Zero, IsBusy = true, Content = new Button() }; // busy from the start
        window.Content = cover;
        Wpf.Settle();
        var bar = Wpf.Descendants(cover).OfType<ProgressBar>().Single();
        var cancel = Wpf.Descendants(cover).OfType<Button>().Single(b => b != cover.Content);
        Assert.False(((Button)cover.Content).IsEnabled);
        Assert.Equal((true, false), (bar.IsIndeterminate, cancel.IsVisible));
        cover.Progress = 40;
        cover.CancelCommand = new Command(() => cancelled++);
        Wpf.Settle();
        Assert.Equal((false, 40.0, true, true), (bar.IsIndeterminate, bar.Value, cancel.IsVisible, cancel.IsEnabled));
        Click(cancel);
        Wpf.Settle();
        Assert.Equal(1, cancelled);
    });

    private static UiNotifications ShowHost(Window window, UIElement? below = null)
    {
        var host = new UiNotifications();
        var grid = new Grid();
        if (below is not null) grid.Children.Add(below);
        grid.Children.Add(host);
        window.Content = grid;
        Wpf.Settle();
        return host;
    }

    private static List<Button> Buttons(UiNotifications host) => Wpf.Descendants(host).OfType<Button>().Where(b => b.IsVisible).ToList();

    [Fact]
    public void A_message_closes_by_itself_and_a_problem_stays() => Wpf.Run(window =>
    {
        var host = ShowHost(window);
        Assert.Equal([5, 5, 5, 0, 0], Enum.GetValues<Tone>().Select(t => new Notification { Tone = t }.TimeOnShow.TotalSeconds));
        Assert.Equal(10, new Notification { ActionText = "Undo" }.TimeOnShow.TotalSeconds);
        var error = host.Show("No connection", Tone.Danger);
        host.Show("Saved", Tone.Success).Duration = Soon;
        Wpf.Settle();
        Assert.Equal(2, host.Shown.Count);
        Assert.True(Within(() => host.Messages!.Count == 1));
        Assert.Same(error, host.Shown.Single());
        // It goes too once it is changed to something that does not stay.
        (error.Tone, error.Duration) = (Tone.Success, Soon);
        Assert.True(Within(() => host.Messages!.Count == 0));
    });

    [Fact]
    public void No_time_runs_out_unseen() => Wpf.Run(window =>
    {
        var host = ShowHost(window);
        host.Visibility = Visibility.Collapsed;
        host.Show("Saved").Duration = Soon;
        Assert.False(Within(() => host.Messages!.Count == 0, 300));
        host.Visibility = Visibility.Visible;
        Assert.True(Within(() => host.Messages!.Count == 0));
    });

    [Fact]
    public void The_same_message_is_counted() => Wpf.Run(window =>
    {
        var host = ShowHost(window);
        var first = host.Show("No answer", Tone.Warning, "Drive 1");
        Assert.Same(first, host.Show("No answer", Tone.Warning, "Drive 1"));
        Assert.NotSame(first, host.Show("No answer", Tone.Warning, "Drive 2"));
        host.Show("Deleted", actionText: "Undo");
        host.Show("Deleted", actionText: "Undo"); // each undoes something else
        Wpf.Settle();
        Assert.Equal((2, 4), (first.Count, host.Shown.Count));
        Assert.Single(Wpf.Descendants(host).OfType<UiBadge>(), b => b.IsVisible);
    });

    [Fact]
    public void The_newest_show_and_the_others_are_counted() => Wpf.Run(window =>
    {
        var host = ShowHost(window);
        for (var i = 1; i <= 6; i++) host.Show("Problem " + i, Tone.Danger);
        Wpf.Settle();
        Assert.Equal((2, "Problem 3 Problem 4 Problem 5 Problem 6"), (host.HiddenCount, string.Join(" ", host.Shown.Select(n => n.Text))));
        Assert.Contains(Wpf.Descendants(host).OfType<TextBlock>(), t => t.IsVisible && t.Text == "2 more");
        Click(Buttons(host).Last()); // closes the newest
        Wpf.Settle();
        Assert.Equal((1, "Problem 2 Problem 3 Problem 4 Problem 5"), (host.HiddenCount, string.Join(" ", host.Shown.Select(n => n.Text))));
        Click(Buttons(host).Single(b => b.Content as string == "Close all"));
        Wpf.Settle();
        Assert.Equal((0, 0), (host.Messages!.Count, host.HiddenCount));
        Assert.Empty(Buttons(host));
    });

    [Fact]
    public void The_action_runs_once_the_message_is_closed() => Wpf.Run(window =>
    {
        var host = ShowHost(window);
        var open = -1;
        host.Show("Device deleted", actionText: "Undo", action: () => open = host.Messages!.Count);
        Wpf.Settle();
        Click(Buttons(host).Single(b => b.Content as string == "Undo"));
        Wpf.Settle();
        Assert.Equal(0, open);
    });

    [Fact]
    public void The_mouse_goes_through_beside_the_messages() => Wpf.Run(window =>
    {
        var below = new Border { Background = Brushes.Transparent };
        var host = ShowHost(window, below);
        var grid = (Grid)window.Content;
        var corner = new Point(grid.ActualWidth - 100, grid.ActualHeight - 40);
        Assert.Same(below, grid.InputHitTest(corner));
        host.Show("Saved");
        Wpf.Settle();
        Assert.NotSame(below, grid.InputHitTest(corner));
        Assert.Same(below, grid.InputHitTest(new Point(corner.X, 100)));
        // Between the edge of the control and the message.
        Assert.Same(below, grid.InputHitTest(new Point(grid.ActualWidth - 10, corner.Y)));
    });

    [Fact]
    public void Escape_closes_the_message_with_the_focus_and_gives_the_focus_back() => Wpf.Run(window =>
    {
        var box = new TextBox { VerticalAlignment = VerticalAlignment.Top };
        var host = ShowHost(window, box);
        box.Focus();
        host.Show("Saved").Duration = Soon;
        Wpf.Settle();
        Assert.Same(box, Keyboard.FocusedElement); // a message does not take it
        Buttons(host).Single().Focus();
        Assert.False(Within(() => host.Messages!.Count == 0, 300)); // stays while the user is at it
        var e = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(host)!, 0, Key.Escape) { RoutedEvent = Keyboard.KeyDownEvent };
        Buttons(host).Single().RaiseEvent(e);
        Wpf.Settle();
        Assert.True(e.Handled);
        Assert.Empty(host.Messages!);
        Assert.Same(box, Keyboard.FocusedElement);
    });

    [Fact]
    public void The_list_of_a_view_model_shows() => Wpf.Run(window =>
    {
        var list = new NotificationList();
        list.Show("Before", Tone.Danger);
        var host = ShowHost(window);
        var own = host.Messages!;
        host.Messages = list;
        own.Show("Elsewhere");
        list.Show("After", Tone.Danger);
        Wpf.Settle();
        Assert.Equal(["Before", "After"], host.Shown.Select(n => n.Text));
        list.RemoveAt(0);
        list[0] = new Notification { Text = "Instead", Tone = Tone.Danger };
        Assert.Equal(["Instead"], host.Shown.Select(n => n.Text));
    });

    // Not in a window: once a screen reader or Windows itself asks a window for its elements, WPF keeps those of any ItemsControl for a while.
    [Fact]
    public void The_list_of_a_view_model_does_not_hold_the_control() => Wpf.Run(_ =>
    {
        var list = new NotificationList();
        WeakReference Attach()
        {
            var host = new UiNotifications { Messages = list };
            list.Show("Problem", Tone.Danger);
            Assert.Single(host.Shown);
            return new WeakReference(host);
        }
        var gone = Attach();
        Assert.True(Within(() => { GC.Collect(); GC.WaitForPendingFinalizers(); return !gone.IsAlive; }));
        list.Show("Still works");
    });
}
