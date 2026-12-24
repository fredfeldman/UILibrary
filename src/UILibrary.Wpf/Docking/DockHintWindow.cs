using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using UILibrary.Wpf.Theming;

namespace UILibrary.Wpf.Docking;

/// <summary>A window that only shows something during a drag, in front of all others.</summary>
internal abstract class DockOverlay : Window
{
    protected DockOverlay(UiDockHost host)
    {
        (WindowStyle, AllowsTransparency, Background, ResizeMode) = (WindowStyle.None, true, Brushes.Transparent, ResizeMode.NoResize);
        (ShowInTaskbar, ShowActivated, Topmost, Focusable, IsHitTestVisible) = (false, false, true, false, false);
        WindowStartupLocation = WindowStartupLocation.Manual;
        ThemeManager.Follow(host, this);
        Owner = GetWindow(host);
    }
}

/// <summary>Shows where a dragged pane can go.</summary>
internal sealed class DockHintWindow : DockOverlay
{
    private readonly Canvas _canvas = new();

    public DockHintWindow(UiDockHost host) : base(host) => Content = _canvas;

    public void Show(DockHover hover, Point corner)
    {
        (Left, Top, Width, Height) = (corner.X, corner.Y, hover.Over.ActualWidth, hover.Over.ActualHeight);
        _canvas.Children.Clear();
        if (hover.Preview is { } preview) Add(new DockPreview(), preview);
        foreach (var hint in hover.Hints) Add(new DockMarker { Kind = hint.Kind, IsHot = hint.IsHot }, hint.Place);
        if (!IsVisible) Show();
    }

    private void Add(FrameworkElement element, Rect place)
    {
        (element.Width, element.Height) = (place.Width, place.Height);
        Canvas.SetLeft(element, place.X);
        Canvas.SetTop(element, place.Y);
        _canvas.Children.Add(element);
    }
}

/// <summary>The names of the dragged panes, next to the mouse.</summary>
internal sealed class DockLabelWindow : DockOverlay
{
    public DockLabelWindow(UiDockHost host, string text) : base(host)
    {
        SizeToContent = SizeToContent.WidthAndHeight;
        Content = new DockLabel { Content = text };
    }

    public void MoveTo(Point place)
    {
        (Left, Top) = (place.X, place.Y);
        if (!IsVisible) Show();
    }
}

internal sealed class DockLabel : ContentControl
{
    static DockLabel() => DefaultStyleKeyProperty.OverrideMetadata(typeof(DockLabel), new FrameworkPropertyMetadata(typeof(DockLabel)));
}

/// <summary>The place that a dragged pane would take.</summary>
internal sealed class DockPreview : Control
{
    static DockPreview() => DefaultStyleKeyProperty.OverrideMetadata(typeof(DockPreview), new FrameworkPropertyMetadata(typeof(DockPreview)));
}

/// <summary>A square with a small picture of a place. Dropping a pane on it puts the pane there.</summary>
internal sealed class DockMarker : Control
{
    static DockMarker() => DefaultStyleKeyProperty.OverrideMetadata(typeof(DockMarker), new FrameworkPropertyMetadata(typeof(DockMarker)));

    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(nameof(Kind), typeof(DockMarkerKind), typeof(DockMarker), new PropertyMetadata(DockMarkerKind.Left));
    public static readonly DependencyProperty IsHotProperty = DependencyProperty.Register(nameof(IsHot), typeof(bool), typeof(DockMarker), new PropertyMetadata(false));

    public DockMarkerKind Kind { get => (DockMarkerKind)GetValue(KindProperty); set => SetValue(KindProperty, value); }
    public bool IsHot { get => (bool)GetValue(IsHotProperty); set => SetValue(IsHotProperty, value); }
}
