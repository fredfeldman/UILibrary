using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Docking;

/// <summary>The names of collapsed panes along one edge.</summary>
internal sealed class DockEdge : StackPanel
{
    private UiDockHost? _host;

    public DockEdge()
    {
        AddHandler(Keyboard.GotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler((_, e) => _host?.OnInside(e, null)), handledEventsToo: true);
        AddHandler(Mouse.MouseDownEvent, new MouseButtonEventHandler((_, e) => _host?.OnInside(e, null)), handledEventsToo: true);
    }

    public IEnumerable<DockEdgeTab> Tabs => Children.OfType<DockEdgeTab>();

    public void Show(UiDockHost host, IReadOnlyList<IReadOnlyList<UiDockPane>> groups, DockSide side)
    {
        _host = host;
        Visibility = groups.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        List<(UiDockPane Pane, bool IsFirst)> wanted = [.. groups.SelectMany((g, n) => g.Select((p, i) => (p, n > 0 && i == 0)))];
        if (Tabs.Select(t => (t.Pane, t.StartsGroup)).SequenceEqual(wanted)) return;
        Children.Clear();
        foreach (var (pane, isFirst) in wanted) Children.Add(new DockEdgeTab(host, pane, side, isFirst));
    }
}

/// <summary>The name of a collapsed pane. A click slides the pane out, and another one puts it back.</summary>
internal sealed class DockEdgeTab : ToggleButton
{
    private readonly UiDockHost _host;

    static DockEdgeTab() => DefaultStyleKeyProperty.OverrideMetadata(typeof(DockEdgeTab), new FrameworkPropertyMetadata(typeof(DockEdgeTab)));

    public DockEdgeTab(UiDockHost host, UiDockPane pane, DockSide side, bool startsGroup)
    {
        (_host, Pane, Side, StartsGroup) = (host, pane, side, startsGroup);
        SetBinding(ContentProperty, new Binding(nameof(UiDockPane.Title)) { Source = pane });
        SetBinding(UiIcon.GlyphProperty, new Binding { Source = pane, Path = new PropertyPath(UiIcon.GlyphProperty) });
    }

    public UiDockPane Pane { get; }
    public DockSide Side { get; }
    public bool StartsGroup { get; }

    // The host checks and unchecks it, from what is open.
    protected override void OnToggle() => _host.ToggleFlyout(Pane);

    protected override void OnContextMenuOpening(ContextMenuEventArgs e)
    {
        base.OnContextMenuOpening(e);
        if (e.Handled) return;
        e.Handled = true;
        var menu = _host.MakeMenu(Pane);
        (menu.PlacementTarget, menu.Placement) = (this, PlacementMode.Bottom);
        menu.IsOpen = true;
    }
}
