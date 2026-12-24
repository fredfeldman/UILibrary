using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace UILibrary.Wpf.Controls;

/// <summary>Window with a themed title bar.</summary>
public class UiWindow : Window
{
    private const int DwmUseImmersiveDarkMode = 20;
    private const int SmCxPaddedBorder = 92;

    static UiWindow() =>
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiWindow), new FrameworkPropertyMetadata(typeof(UiWindow)));

    public UiWindow()
    {
        CommandBindings.Add(new CommandBinding(SystemCommands.CloseWindowCommand, (_, _) => SystemCommands.CloseWindow(this)));
        CommandBindings.Add(new CommandBinding(SystemCommands.MinimizeWindowCommand, (_, _) => SystemCommands.MinimizeWindow(this)));
        CommandBindings.Add(new CommandBinding(SystemCommands.MaximizeWindowCommand, (_, _) => SystemCommands.MaximizeWindow(this)));
        CommandBindings.Add(new CommandBinding(SystemCommands.RestoreWindowCommand, (_, _) => SystemCommands.RestoreWindow(this)));
    }

    public static readonly DependencyProperty TitleBarContentProperty = DependencyProperty.Register(
        nameof(TitleBarContent), typeof(object), typeof(UiWindow), new PropertyMetadata(null));
    public static readonly DependencyProperty UseDarkFrameProperty = DependencyProperty.Register(
        nameof(UseDarkFrame), typeof(bool), typeof(UiWindow),
        new PropertyMetadata(false, (d, _) => ((UiWindow)d).UpdateFrame()));
    private static readonly DependencyPropertyKey MaximizedInsetKey = DependencyProperty.RegisterReadOnly(
        nameof(MaximizedInset), typeof(Thickness), typeof(UiWindow), new PropertyMetadata(new Thickness()));
    public static readonly DependencyProperty MaximizedInsetProperty = MaximizedInsetKey.DependencyProperty;

    /// <summary>Content placed in the title bar, left of the window buttons.</summary>
    public object? TitleBarContent { get => GetValue(TitleBarContentProperty); set => SetValue(TitleBarContentProperty, value); }
    /// <summary>Asks Windows for a dark frame. Set by the theme.</summary>
    public bool UseDarkFrame { get => (bool)GetValue(UseDarkFrameProperty); set => SetValue(UseDarkFrameProperty, value); }
    /// <summary>A maximized window extends past the screen by its resize border; the template insets by this much.</summary>
    public Thickness MaximizedInset => (Thickness)GetValue(MaximizedInsetProperty);

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        UpdateFrame();
        UpdateInset();
    }

    protected override void OnStateChanged(EventArgs e)
    {
        UpdateInset();
        base.OnStateChanged(e);
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        UpdateInset();
    }

    private void UpdateInset()
    {
        if (WindowState != WindowState.Maximized)
        {
            SetValue(MaximizedInsetKey, new Thickness());
            return;
        }
        var dpi = VisualTreeHelper.GetDpi(this);
        var padding = GetSystemMetricsForDpi(SmCxPaddedBorder, (uint)dpi.PixelsPerInchX) / dpi.DpiScaleX;
        var border = SystemParameters.WindowResizeBorderThickness;
        SetValue(MaximizedInsetKey, new Thickness(
            border.Left + padding, border.Top + padding, border.Right + padding, border.Bottom + padding));
    }

    private void UpdateFrame()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero) return;
        var value = UseDarkFrame ? 1 : 0;
        // Fails harmlessly on Windows versions without the attribute.
        _ = DwmSetWindowAttribute(handle, DwmUseImmersiveDarkMode, ref value, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int index, uint dpi);
}
