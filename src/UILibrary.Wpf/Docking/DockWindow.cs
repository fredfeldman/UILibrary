using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Docking;

/// <summary>The window of a floating group. The header of the group is its title bar.</summary>
internal sealed class DockWindow : UiWindow
{
    private const int WmSysCommand = 0x0112, ScClose = 0xF060;

    private readonly UiDockHost _host;
    private bool _isClosing;

    static DockWindow() => DefaultStyleKeyProperty.OverrideMetadata(typeof(DockWindow), new FrameworkPropertyMetadata(typeof(DockWindow)));

    public DockWindow(UiDockHost host, DockGroup group)
    {
        (_host, Group) = (host, group);
        // The panes share the focus of the app's window, and commands go there by way of the host. As a focus scope, which windows are, this one
        // would also hand an unhandled command to the focused element. When that is in this window, it would go round until the stack overflows.
        FocusManager.SetIsFocusScope(this, false);
        (ShowInTaskbar, ShowActivated, WindowStartupLocation) = (false, false, WindowStartupLocation.Manual);
        var bounds = group.Node.Bounds;
        (Left, Top, Width, Height) = (bounds.X, bounds.Y, bounds.Width, bounds.Height);
        Content = group;
        Title = group.SelectedPane?.Title ?? "";
        LocationChanged += (_, _) => OnMoved();
        SizeChanged += (_, _) => OnMoved();
    }

    public DockGroup Group { get; }

    /// <summary>Keys and commands that the panes do not use go on to the host, and so to the window of the app.</summary>
    protected override DependencyObject GetUIParentCore() => _host;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ((HwndSource)PresentationSource.FromVisual(this)!).AddHook(OnMessage);
    }

    // The user closes the panes. The window itself goes when none is left, or together with the window of the app.
    private nint OnMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message != WmSysCommand || (wParam.ToInt64() & 0xFFF0) != ScClose) return 0;
        handled = true;
        Dispatcher.BeginInvoke(() => _host.CloseByUser(Group.Panes));
        return 0;
    }

    private void OnMoved()
    {
        if (!IsLoaded || _isClosing || WindowState != WindowState.Normal) return;
        var bounds = new Rect(Left, Top, ActualWidth, ActualHeight);
        if (bounds == Group.Node.Bounds) return;
        Group.Node.Bounds = bounds;
        foreach (var pane in Group.Panes) pane.LastFloat = bounds;
        _host.OnWindowMoved();
    }

    public void CloseByHost()
    {
        if (_isClosing) return;
        _isClosing = true;
        Content = null;
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        // Panes in a window that the app closes stay in the layout.
        if (e.Cancel || _isClosing) return;
        _isClosing = true;
        _host.OnWindowGone(this);
    }
}
