using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Docking;

/// <summary>Where a <see cref="DockGroup"/> is shown.</summary>
internal enum DockPlacement { Docked, Flyout, Floating }

/// <summary>Shows the panes of one <see cref="DockNode"/>: a header with tabs and buttons, and the pane in front.</summary>
internal sealed class DockGroup : TabControl
{
    private bool _syncing;
    private Point? _pressed;
    private IReadOnlyList<UiDockPane> _pressedPanes = [];
    private DockDrag? _drag;

    static DockGroup() => DefaultStyleKeyProperty.OverrideMetadata(typeof(DockGroup), new FrameworkPropertyMetadata(typeof(DockGroup)));

    public DockGroup(UiDockHost host, DockNode node)
    {
        (Host, Node) = (host, node);
        AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(OnButton));
        AddHandler(Keyboard.GotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler((_, e) => host.OnInside(e, this)), handledEventsToo: true);
        AddHandler(Mouse.MouseDownEvent, new MouseButtonEventHandler((_, e) => host.OnInside(e, this)), handledEventsToo: true);
    }

    public static readonly DependencyProperty PlacementProperty = DependencyProperty.Register(nameof(Placement), typeof(DockPlacement), typeof(DockGroup), new PropertyMetadata(DockPlacement.Docked));
    public static readonly DependencyProperty SideProperty = DependencyProperty.Register(nameof(Side), typeof(DockSide), typeof(DockGroup), new PropertyMetadata(DockSide.Left));
    public static readonly DependencyProperty CanCloseProperty = DependencyProperty.Register(nameof(CanClose), typeof(bool), typeof(DockGroup), new PropertyMetadata(true));
    public static readonly DependencyProperty CanCollapseProperty = DependencyProperty.Register(nameof(CanCollapse), typeof(bool), typeof(DockGroup), new PropertyMetadata(true));

    public DockPlacement Placement { get => (DockPlacement)GetValue(PlacementProperty); set => SetValue(PlacementProperty, value); }
    public DockSide Side { get => (DockSide)GetValue(SideProperty); set => SetValue(SideProperty, value); }
    public bool CanClose { get => (bool)GetValue(CanCloseProperty); set => SetValue(CanCloseProperty, value); }
    public bool CanCollapse { get => (bool)GetValue(CanCollapseProperty); set => SetValue(CanCollapseProperty, value); }

    public UiDockHost Host { get; }
    public DockNode Node { get; }
    /// <summary>The handle between this group and the next one.</summary>
    public DockSplitter Splitter { get; } = new();
    public IEnumerable<DockTab> Tabs => Items.OfType<DockTab>();
    public IReadOnlyList<UiDockPane> Panes => [.. Tabs.Select(t => t.Pane)];
    public UiDockPane? SelectedPane => (SelectedItem as DockTab)?.Pane;
    public FrameworkElement? Header => GetTemplateChild("PART_Header") as FrameworkElement;

    /// <summary>Lets go of panes that belong elsewhere now, so that another group can take them.</summary>
    public void Release(IReadOnlyCollection<UiDockPane> keep)
    {
        _syncing = true;
        foreach (var tab in Tabs.Where(t => !keep.Contains(t.Pane)).ToList())
        {
            tab.Release();
            Items.Remove(tab);
        }
        _syncing = false;
    }

    public void Show(IReadOnlyList<UiDockPane> panes, UiDockPane? active)
    {
        _syncing = true;
        for (var i = 0; i < panes.Count; i++)
        {
            if (i < Items.Count && ((DockTab)Items[i]).Pane == panes[i]) continue;
            var tab = Tabs.FirstOrDefault(t => t.Pane == panes[i]);
            if (tab is null) tab = new DockTab(panes[i]);
            else Items.Remove(tab);
            Items.Insert(i, tab);
        }
        SelectedItem = Tabs.FirstOrDefault(t => t.Pane == active) ?? Tabs.FirstOrDefault();
        _syncing = false;
        UpdateSelected();
    }

    public void UpdateSelected()
    {
        CanClose = SelectedPane?.CanClose == true;
        // The center has no edge.
        CanCollapse = Node.Side != DockSide.Center && Panes.All(p => p.CanCollapse);
        AutomationProperties.SetName(this, SelectedPane?.Title ?? "");
        AutomationProperties.SetName(Splitter, UiTexts.Fill($"Size of {SelectedPane?.Title}"));
        if (Window.GetWindow(this) is DockWindow window) window.Title = SelectedPane?.Title ?? "";
    }

    protected override void OnSelectionChanged(SelectionChangedEventArgs e)
    {
        base.OnSelectionChanged(e);
        if (_syncing) return;
        UpdateSelected();
        if (SelectedPane is { } pane) Host.OnSelected(Node, pane);
    }

    private void OnButton(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is not FrameworkElement button || button.TemplatedParent != this || SelectedPane is not { } pane) return;
        e.Handled = true;
        switch (button.Name)
        {
            case "PART_Close": Host.CloseByUser(pane); break;
            case "PART_Collapse": Host.ToggleCollapsed(this); break;
            case "PART_Menu": OpenMenu(pane, button); break;
        }
    }

    public void OpenMenu(UiDockPane pane, UIElement at)
    {
        var menu = Host.MakeMenu(pane);
        (menu.PlacementTarget, menu.Placement) = (at, PlacementMode.Bottom);
        menu.IsOpen = true;
    }

    protected override void OnContextMenuOpening(ContextMenuEventArgs e)
    {
        base.OnContextMenuOpening(e);
        if (e.Handled || e.OriginalSource is not DependencyObject source || !IsInHeader(source)) return;
        var tab = DockTree.Ancestor<DockTab>(source) ?? SelectedItem as DockTab;
        if (tab is null) return;
        e.Handled = true;
        OpenMenu(tab.Pane, tab);
    }

    private bool IsInHeader(DependencyObject source) => Header is { } header && DockTree.IsWithin(source, header);

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    /// <summary>A tab control tells screen readers of its tabs only; the buttons have to be added.</summary>
    private sealed class Peer(DockGroup group) : TabControlAutomationPeer(group)
    {
        protected override List<AutomationPeer> GetChildrenCore() => [.. base.GetChildrenCore() ?? [],
            .. new[] { "PART_Menu", "PART_Collapse", "PART_Close" }.Select(name => group.GetTemplateChild(name)).OfType<Button>()
                .Where(b => b.IsVisible).Select(CreatePeerForElement)];
    }

    // Dragging: a tab moves its pane, and the free part of the header moves the group.

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseLeftButtonDown(e);
        if (e.OriginalSource is DependencyObject source) e.Handled = Press(source, e.GetPosition(this), e.ClickCount);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        e.Handled = Drag(e.GetPosition(this), e.LeftButton == MouseButtonState.Pressed);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        e.Handled = Release();
    }

    internal bool Press(DependencyObject source, Point at, int clicks)
    {
        _pressed = null;
        if (!IsInHeader(source) || DockTree.Ancestor<ButtonBase>(source) is not null) return false;
        var tab = DockTree.Ancestor<DockTab>(source);
        if (clicks == 2)
        {
            Host.ToggleFloating(tab is null ? Panes : [tab.Pane]);
            return true;
        }
        _pressed = at;
        _pressedPanes = tab is null ? Panes : [tab.Pane];
        if (tab is null && SelectedPane is { } pane) Host.Focus(pane);
        return false;
    }

    internal bool Drag(Point at, bool isPressed)
    {
        if (_drag is { } drag)
        {
            drag.Move(PointToScreen(at));
            return true;
        }
        if (!isPressed) _pressed = null;
        if (_pressed is not { } from || Math.Abs(at.X - from.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(at.Y - from.Y) < SystemParameters.MinimumVerticalDragDistance) return false;
        _pressed = null;
        if (!CaptureMouse()) return false;
        _drag = new DockDrag(Host, this, _pressedPanes, PointToScreen(from));
        _drag.Move(PointToScreen(at));
        return true;
    }

    internal bool Release()
    {
        _pressed = null;
        if (_drag is not { } drag) return false;
        _drag = null;
        ReleaseMouseCapture();
        drag.Drop();
        return true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (e.OriginalSource == this) CancelDrag();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (_drag is null || e.Key != Key.Escape) return;
        e.Handled = true;
        CancelDrag();
        ReleaseMouseCapture();
    }

    private void CancelDrag()
    {
        var drag = _drag;
        _drag = null;
        drag?.Cancel();
    }
}

/// <summary>The tab of a pane.</summary>
internal sealed class DockTab : TabItem
{
    static DockTab() => DefaultStyleKeyProperty.OverrideMetadata(typeof(DockTab), new FrameworkPropertyMetadata(typeof(DockTab)));

    public static readonly DependencyProperty IsModifiedProperty = DependencyProperty.Register(nameof(IsModified), typeof(bool), typeof(DockTab), new PropertyMetadata(false));
    public bool IsModified { get => (bool)GetValue(IsModifiedProperty); set => SetValue(IsModifiedProperty, value); }

    public DockTab(UiDockPane pane)
    {
        Pane = pane;
        SetBinding(HeaderProperty, new Binding(nameof(UiDockPane.Title)) { Source = pane });
        SetBinding(UiIcon.GlyphProperty, new Binding { Source = pane, Path = new PropertyPath(UiIcon.GlyphProperty) });
        SetBinding(IsModifiedProperty, new Binding(nameof(UiDockPane.IsModified)) { Source = pane });
        SetBinding(ToolTipProperty, new Binding(nameof(UiDockPane.Title)) { Source = pane });
        Content = new DockSlot { Child = pane };
    }

    public UiDockPane Pane { get; }

    public void Release() => ((DockSlot)Content).Child = null;
}

/// <summary>Shows a pane without owning it: the pane stays a logical child of the host, and so keeps its data context, its theme and the names around it in every window.</summary>
internal sealed class DockSlot : FrameworkElement
{
    private UIElement? _child;

    public UIElement? Child
    {
        get => _child;
        set
        {
            if (_child == value) return;
            if (_child is not null) RemoveVisualChild(_child);
            _child = value;
            if (value is not null) AddVisualChild(value);
            InvalidateMeasure();
        }
    }

    protected override int VisualChildrenCount => _child is null ? 0 : 1;
    protected override Visual GetVisualChild(int index) => _child ?? throw new ArgumentOutOfRangeException(nameof(index));

    protected override Size MeasureOverride(Size availableSize)
    {
        _child?.Measure(availableSize);
        return _child?.DesiredSize ?? default;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        _child?.Arrange(new Rect(finalSize));
        return finalSize;
    }
}

internal static class DockTree
{
    private static DependencyObject? Parent(DependencyObject node) => (node is Visual ? VisualTreeHelper.GetParent(node) : null) ?? LogicalTreeHelper.GetParent(node);

    public static T? Ancestor<T>(DependencyObject? node) where T : class
    {
        for (; node is not null; node = Parent(node)) if (node is T found) return found;
        return null;
    }

    public static bool IsWithin(DependencyObject? node, DependencyObject ancestor)
    {
        for (; node is not null; node = Parent(node)) if (node == ancestor) return true;
        return false;
    }
}
