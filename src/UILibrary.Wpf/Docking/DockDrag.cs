using System.Windows;
using System.Windows.Media;

namespace UILibrary.Wpf.Docking;

/// <summary>What a marker of the drop hints stands for.</summary>
internal enum DockMarkerKind { Left, Right, Top, Bottom, Tab, Above, Below, Before, After }

/// <summary>A marker, relative to the element that the hints are over.</summary>
internal sealed record DockHint(DockMarkerKind Kind, Rect Place, bool IsHot);

/// <summary>What is under the mouse during a drag.</summary>
/// <param name="Over">The host, or a floating group.</param>
/// <param name="Preview">The place that the panes would take.</param>
/// <param name="Drop">Puts the panes there. Null where nothing takes them.</param>
internal sealed record DockHover(FrameworkElement Over, IReadOnlyList<DockHint> Hints, Rect? Preview = null, Action<IReadOnlyList<string>>? Drop = null);

/// <summary>One drag of a pane or a group. Nothing changes before the drop, except that a floating window follows the mouse.</summary>
internal sealed class DockDrag
{
    private const double MarkerSize = 36, Gap = 4, EdgeInset = 12;

    private readonly UiDockHost _host;
    private readonly DockGroup _source;
    private readonly IReadOnlyList<UiDockPane> _panes;
    private readonly Point _start;
    private readonly DockWindow? _window;
    private readonly Rect _bounds;
    private DockHintWindow? _hints;
    private DockLabelWindow? _label;
    private Point _at;

    /// <param name="start">Where the button went down, in pixels of the screen. So are all other points.</param>
    public DockDrag(UiDockHost host, DockGroup source, IReadOnlyList<UiDockPane> panes, Point start)
    {
        (_host, _source, _panes, _start, _at) = (host, source, panes, start, start);
        if (source.Placement != DockPlacement.Floating || panes.Count != source.Items.Count) return;
        _window = host.Windows.GetValueOrDefault(source.Node);
        _bounds = source.Node.Bounds;
    }

    /// <summary>What a drop would do now.</summary>
    public DockHover? Hover { get; private set; }

    public void Move(Point screen)
    {
        _at = screen;
        var moved = _host.FromScreen(screen) - _host.FromScreen(_start);
        if (_window is not null) (_window.Left, _window.Top) = (_bounds.X + moved.X, _bounds.Y + moved.Y);
        else
        {
            _label ??= new DockLabelWindow(_host, string.Join(", ", _panes.Select(p => p.Title)));
            _label.MoveTo(_host.FromScreen(screen) + new Vector(14, 14));
        }
        Hover = Find(screen);
        if (Hover is null) _hints?.Hide();
        else (_hints ??= new DockHintWindow(_host)).Show(Hover, _host.FromScreen(Hover.Over.PointToScreen(new Point(0, 0))));
    }

    public void Drop()
    {
        End();
        if (Hover?.Drop is { } drop) _host.Change(_panes, drop);
        else if (_window is null && _panes.All(p => p.CanFloat) && !IsOverItself())
            // The header of the new window comes under the mouse.
            _host.FloatTogether(_panes, new Rect(_host.FromScreen(_at) - new Vector(48, 14), _host.FloatSize(_panes[0])));
        else return;
        _host.FocusLater(_panes);
    }

    public void Cancel()
    {
        End();
        if (_window is not null) (_window.Left, _window.Top) = (_bounds.X, _bounds.Y);
    }

    private void End()
    {
        _hints?.Close();
        _label?.Close();
        (_hints, _label) = (null, null);
    }

    // A short slip of the mouse on a tab moves nothing.
    private bool IsOverItself() => _source.Header is { IsVisible: true } header && Local(header, _at, out var at) && new Rect(header.RenderSize).Contains(at);

    private static bool Local(Visual element, Point screen, out Point local)
    {
        local = default;
        if (PresentationSource.FromVisual(element) is null) return false;
        local = element.PointFromScreen(screen);
        return true;
    }

    private DockHover? Find(Point screen)
    {
        // Windows are in front of the host.
        foreach (var window in _host.Windows.Values)
        {
            if (window == _window || !Local(window.Group, screen, out var at) || !new Rect(window.Group.RenderSize).Contains(at)) continue;
            var over = window.Group;
            if (OverTabs(over, over, screen) is { } tabs) return tabs;
            if (over == _source) return null;
            var all = new Rect(over.RenderSize);
            return new(over, [new(DockMarkerKind.Tab, Centered(all, 0, 0), true)], all, ids => _host.Layout.AddTabs(ids, over.Node));
        }
        if (_host.Area is not { } area || !Local(_host, screen, out var point) || !new Rect(_host.RenderSize).Contains(point)) return null;
        return OverHost(area, screen, point);
    }

    private DockHover OverHost(DockArea area, Point screen, Point point)
    {
        foreach (var group in _host.DockedGroups)
            if (OverTabs(group, _host, screen) is { } tabs) return tabs;

        List<DockHint> hints = [];
        (Rect Preview, Action<IReadOnlyList<string>> Drop)? hot = null;
        void Add(DockMarkerKind kind, Rect place, Rect preview, Action<IReadOnlyList<string>> drop)
        {
            // The edge markers come first, and win where a narrow group has its own at the same place.
            var isHot = hot is null && place.Contains(point);
            hints.Add(new(kind, place, isHot));
            if (isHot) hot = (preview, drop);
        }

        var all = area.TransformToAncestor(_host).TransformBounds(new Rect(area.RenderSize));
        foreach (var side in Enum.GetValues<DockSide>().Where(s => s != DockSide.Center))
        {
            var place = side switch
            {
                DockSide.Left => new Rect(all.X + EdgeInset, all.Y + (all.Height - MarkerSize) / 2, MarkerSize, MarkerSize),
                DockSide.Right => new Rect(all.Right - EdgeInset - MarkerSize, all.Y + (all.Height - MarkerSize) / 2, MarkerSize, MarkerSize),
                DockSide.Top => new Rect(all.X + (all.Width - MarkerSize) / 2, all.Y + EdgeInset, MarkerSize, MarkerSize),
                _ => new Rect(all.X + (all.Width - MarkerSize) / 2, all.Bottom - EdgeInset - MarkerSize, MarkerSize, MarkerSize),
            };
            var preview = area.PlaceOf(side, area.RenderSize);
            var others = area[side]?.Groups.Count(g => !IsAllDragged(g)) ?? 0;
            // The new group becomes the last one of the side.
            if (side is DockSide.Left or DockSide.Right) preview = new(preview.X, preview.Y + preview.Height * others / (others + 1), preview.Width, preview.Height / (others + 1));
            else preview = new(preview.X + preview.Width * others / (others + 1), preview.Y, preview.Width / (others + 1), preview.Height);
            preview.Offset(all.X, all.Y);
            Add(Enum.Parse<DockMarkerKind>(side.ToString()), place, preview, ids => _host.Layout.Dock(ids, side));
        }

        foreach (var group in _host.DockedGroups)
        {
            var place = group.TransformToAncestor(_host).TransformBounds(new Rect(group.RenderSize));
            if (!place.Contains(point) || IsAllDragged(group)) continue;
            var (node, side) = (group.Node, group.Side);
            var isRow = side is DockSide.Top or DockSide.Bottom;
            var half = isRow ? new Size(place.Width / 2, place.Height) : new Size(place.Width, place.Height / 2);
            Add(isRow ? DockMarkerKind.Before : DockMarkerKind.Above, isRow ? Centered(place, -1, 0) : Centered(place, 0, -1), new Rect(place.TopLeft, half), ids => _host.Layout.Dock(ids, side, node, after: false));
            Add(isRow ? DockMarkerKind.After : DockMarkerKind.Below, isRow ? Centered(place, 1, 0) : Centered(place, 0, 1), new Rect(place.BottomRight - (Vector)half, half), ids => _host.Layout.Dock(ids, side, node));
            if (group == _source) continue;
            // Anywhere else on the group makes a tab, so the last marker is only a sign.
            hints.Add(new(DockMarkerKind.Tab, Centered(place, 0, 0), hot is null));
            hot ??= (place, ids => _host.Layout.AddTabs(ids, node));
        }
        if (_host.CenterTakesPanes && area[DockSide.Center] is null)
        {
            // No pane is there to make a tab with, so the first one takes all of it.
            var center = area.PlaceOf(DockSide.Center, area.RenderSize);
            center.Offset(all.X, all.Y);
            if (center.Contains(point))
            {
                hints.Add(new(DockMarkerKind.Tab, Centered(center, 0, 0), hot is null));
                hot ??= (center, ids => _host.Layout.Dock(ids, DockSide.Center));
            }
        }
        return new(_host, hints, hot?.Preview, hot?.Drop);
    }

    private bool IsAllDragged(DockGroup group) => group.Panes.All(_panes.Contains);

    private static Rect Centered(Rect place, int column, int row) => new(place.X + (place.Width - MarkerSize) / 2 + column * (MarkerSize + Gap),
        place.Y + (place.Height - MarkerSize) / 2 + row * (MarkerSize + Gap), MarkerSize, MarkerSize);

    /// <summary>Over the tabs of a group, the panes go between two of them.</summary>
    private DockHover? OverTabs(DockGroup group, FrameworkElement over, Point screen)
    {
        if (group.Header is not { } header || IsAllDragged(group) || !Local(header, screen, out var at) || !new Rect(header.RenderSize).Contains(at)) return null;
        string? before = null;
        double x = 0;
        foreach (var tab in group.Tabs)
        {
            var place = tab.TransformToAncestor(header).TransformBounds(new Rect(tab.RenderSize));
            if (at.X < place.X + place.Width / 2)
            {
                (before, x) = (tab.Pane.Id, place.X);
                break;
            }
            x = place.Right;
        }
        var line = header.TransformToVisual(over).TransformBounds(new Rect(Math.Max(0, x - 1.5), 0, 3, header.RenderSize.Height));
        return new(over, [], line, ids => _host.Layout.AddTabs(ids, group.Node, before));
    }
}
