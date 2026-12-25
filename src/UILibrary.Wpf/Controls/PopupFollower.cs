using System.Windows;
using System.Windows.Controls.Primitives;

namespace UILibrary.Wpf.Controls;

/// <summary>Keeps an open list at its field while the page scrolls or the window moves.</summary>
internal sealed class PopupFollower(FrameworkElement owner, Func<Popup?> popup)
{
    private Window? _window;
    private Point _place;

    public bool IsOn
    {
        set
        {
            owner.LayoutUpdated -= Follow;
            if (_window is not null) _window.LocationChanged -= Follow;
            _window = null;
            if (!value) return;
            _place = Place();
            owner.LayoutUpdated += Follow;
            _window = Window.GetWindow(owner);
            if (_window is not null) _window.LocationChanged += Follow;
        }
    }

    private Point Place() => PresentationSource.FromVisual(owner) is null ? default : owner.PointToScreen(new Point(0, owner.ActualHeight));

    /// <summary>A popup stays where it opened. A new offset makes it look for its place again.</summary>
    private void Follow(object? sender, EventArgs e)
    {
        var place = Place();
        if (popup() is not { } open || place == _place) return;
        _place = place;
        var offset = open.HorizontalOffset;
        open.SetCurrentValue(Popup.HorizontalOffsetProperty, offset + 1);
        open.SetCurrentValue(Popup.HorizontalOffsetProperty, offset);
    }
}
