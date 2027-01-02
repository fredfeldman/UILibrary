using System.Collections;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using UILibrary.Wpf.Theming;

namespace UILibrary.Wpf.Docking;

/// <summary>
/// Panes around a center, which is the <c>Content</c> or more panes, see <see cref="CenterTakesPanes"/>. The user can resize the panes, drag them to another side, group them as tabs, collapse them to an
/// edge, give them a window of their own and close them, with the mouse or the keyboard. <see cref="SaveLayout"/> and <see cref="LoadLayout"/> keep the result.
/// </summary>
public class UiDockHost : ContentControl
{
    private readonly List<UiDockPane> _known = [];
    private readonly Dictionary<DockNode, DockGroup> _groups = [];
    private readonly Dictionary<DockNode, DockWindow> _windows = [];
    private readonly Dictionary<DockSide, DockEdge> _edges = [];
    private DockArea? _area;
    private DockFlyout? _flyout;
    private DockNode? _open;
    private DockGroup? _active, _lastCenter;
    private RoutedEventArgs? _inside;
    private WeakReference<IInputElement>? _centerFocus;
    private bool _ready, _syncing, _windowsGone, _announcing, _refreshing, _stale;

    static UiDockHost()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiDockHost), new FrameworkPropertyMetadata(typeof(UiDockHost)));
        FocusableProperty.OverrideMetadata(typeof(UiDockHost), new FrameworkPropertyMetadata(false));
        IsTabStopProperty.OverrideMetadata(typeof(UiDockHost), new FrameworkPropertyMetadata(false));
    }

    public UiDockHost()
    {
        Panes.CollectionChanged += (_, _) => OnPanesChanged();
        IsVisibleChanged += (_, _) => Refresh();
        Loaded += (_, _) => { _windowsGone = false; Refresh(); };
        Unloaded += (_, _) => Refresh();
        AddHandler(Keyboard.GotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler(OnFocus), handledEventsToo: true);
        AddHandler(Mouse.MouseDownEvent, new MouseButtonEventHandler((_, e) => { if (e != _inside) CloseFlyout(); }), handledEventsToo: true);
    }

    /// <summary>All panes, also those that are closed.</summary>
    public ObservableCollection<UiDockPane> Panes { get; } = [];

    /// <summary>Whether the user can dock panes in the center: as tabs, or above and below each other. They take the place of the <c>Content</c>, which shows only
    /// while no pane is there. Code can always dock a pane at <see cref="DockSide.Center"/>.</summary>
    public bool CenterTakesPanes { get; set; }

    /// <summary>Raised after a pane moved, opened, closed or came to the front, and after a size changed. A good moment to save the layout.</summary>
    public event EventHandler? LayoutChanged;

    internal DockLayout Layout { get; private set; } = new();
    internal DockArea? Area => _area;
    internal IReadOnlyDictionary<DockNode, DockWindow> Windows => _windows;
    internal DockGroup? OpenFlyout => _flyout?.Group;
    /// <summary>Moves a window from a saved layout to where there is a screen now.</summary>
    internal Func<Rect, Rect> FitToScreen { get; set; } = FitToVirtualScreen;

    internal static double StandardSize(DockSide side) => side is DockSide.Left or DockSide.Right ? 260 : 180;

    /// <summary>Whether a window is that of a floating pane. The windows are among the <see cref="Window.OwnedWindows"/> of the app's window, together with its dialogs.</summary>
    public static bool IsPaneWindow(Window window) => window is DockWindow;

    /// <summary>The pane with this id, or null.</summary>
    public UiDockPane? FindPane(string id) => _known.Find(p => p.Id == id);

    // The panes belong to the host wherever they are shown, also in a window of their own.
    protected override IEnumerator LogicalChildren
    {
        get
        {
            for (var own = base.LogicalChildren; own?.MoveNext() == true;) yield return own.Current;
            foreach (var pane in _known) yield return pane;
        }
    }

    // Not before the template or the first call needs it: XAML adds the panes before it sets their properties, and one pane can name a later one.
    private void Prepare()
    {
        if (_ready) return;
        _ready = true;
        Register(_known);
        Refresh();
    }

    private void OnPanesChanged()
    {
        var gone = _known.Except(Panes).ToList();
        var added = Panes.Except(_known).ToList();
        foreach (var pane in added)
        {
            if (pane.Host is not null) throw new InvalidOperationException($"The pane '{pane.Id}' is already in another UiDockHost.");
            pane.Host = this;
            _known.Add(pane);
            AddLogicalChild(pane);
        }
        foreach (var pane in gone) _known.Remove(pane);
        if (_ready)
        {
            Register(added);
            Refresh();
        }
        foreach (var pane in gone)
        {
            pane.Host = null;
            RemoveLogicalChild(pane);
            pane.State = DockPaneState.Closed;
        }
    }

    private void Register(IReadOnlyList<UiDockPane> panes)
    {
        foreach (var pane in panes)
        {
            if (pane.Id == "") throw new InvalidOperationException($"A pane of a UiDockHost needs a PaneId or a name, for saved layouts. The pane '{pane.Title}' has none.");
            if (_known.Any(p => p != pane && p.Id == pane.Id)) throw new InvalidOperationException($"Two panes of the UiDockHost have the id '{pane.Id}'.");
            pane.StartsOpen = pane.IsOpen;
        }
        Place(panes);
    }

    // Gives the panes that the layout does not have their first place.
    private void Place(IEnumerable<UiDockPane> panes)
    {
        foreach (var pane in panes.OrderBy(p => string.IsNullOrEmpty(p.TabWith) ? 0 : 1))
        {
            if (!Layout.Knows(pane.Id) && !pane.StartsOpen) Layout.Closed.Add(pane.Id);
            if (Layout.FindDocked(pane.Id) is not null) continue;
            if (pane.TabWith is { } mate && Layout.FindDocked(mate) is { } node) node.Panes.Add(pane.Id);
            else Layout.Docked.Add(node = new DockNode { Side = pane.DefaultSide, Panes = [pane.Id], Active = pane.Id, IsCollapsed = pane.StartsCollapsed && pane.DefaultSide != DockSide.Center });
            EnsureSize(node.Side!.Value, pane);
        }
    }

    private void EnsureSize(DockSide side, UiDockPane pane)
    {
        // The center has what the sides leave.
        if (side == DockSide.Center || pane.DefaultSide == DockSide.Center) return;
        static bool IsWide(DockSide s) => s is DockSide.Left or DockSide.Right;
        if (Layout.SizeOf(side) is null && pane.DefaultSize > 0 && IsWide(side) == IsWide(pane.DefaultSide)) Layout.SetSize(side, pane.DefaultSize);
    }

    // What the app can do. The user can do the same with the mouse and in the menu of a pane.

    /// <summary>Docks a pane at a side or in the center, as the last one there. It opens when it was closed.</summary>
    public void Dock(UiDockPane pane, DockSide side) => Change([pane], ids => { EnsureSize(side, pane); Layout.Dock(ids, side); });

    /// <summary>Docks a pane at the side where it was before it floated.</summary>
    public void Dock(UiDockPane pane) => Change([pane], Layout.DockBack);

    /// <summary>Docks a pane at the side of another docked pane, right before or after it.</summary>
    public void DockBeside(UiDockPane pane, UiDockPane other, bool after = true) => Change([pane], ids =>
    {
        if (Layout.FindDocked(Checked(other).Id) is { Side: { } side } node && pane != other) Layout.Dock(ids, side, node, after);
    });

    /// <summary>Puts a pane where another one is, as a tab, and in front.</summary>
    public void DockAsTab(UiDockPane pane, UiDockPane other) => Change([pane], ids =>
    {
        if (pane != other && NodeOf(Checked(other)) is { } node) Layout.AddTabs(ids, node);
    });

    /// <summary>Gives a pane a window of its own.</summary>
    /// <param name="bounds">The place of the window on the screen. Without it, the window goes where the pane last floated, or near to where the pane is.</param>
    public void Float(UiDockPane pane, Rect? bounds = null) => FloatTogether([pane], bounds);

    /// <summary>Collapses a pane, and the panes it shares tabs with, to the edge of its side. In the center there is no edge, so the pane only docks there and comes to the front.</summary>
    public void Collapse(UiDockPane pane) => Change([pane], ids =>
    {
        Layout.DockBack(ids);
        if (Layout.FindDocked(pane.Id) is { } node) node.IsCollapsed = node.Side != DockSide.Center;
        if (_open == Layout.FindDocked(pane.Id)) _open = null;
    });

    /// <summary>Brings a collapsed pane, and the panes it shares tabs with, back beside the center.</summary>
    public void Expand(UiDockPane pane) => Change([pane], _ => { if (Layout.FindDocked(pane.Id) is { } node) node.IsCollapsed = false; });

    /// <summary>Closes a pane. It keeps its place for when it opens again.</summary>
    public void Close(UiDockPane pane)
    {
        Prepare();
        if (Layout.Closed.Add(Checked(pane).Id)) Changed();
    }

    /// <summary>Opens a pane where it was, and brings it to the front. A collapsed one slides out.</summary>
    public void Show(UiDockPane pane) => Change([pane], _ =>
    {
        var node = NodeOf(pane)!;
        node.Active = pane.Id;
        if (node.IsCollapsed) _open = node;
        else if (_windows.TryGetValue(node, out var window)) window.Activate();
    });

    /// <summary>Shows a pane and moves the keyboard focus into it.</summary>
    public void Activate(UiDockPane pane)
    {
        Show(pane);
        Focus(pane);
    }

    /// <summary>Puts all panes where they start.</summary>
    public void ResetLayout() => Replace(new DockLayout());

    /// <summary>The places of all panes as JSON. Ids without a pane, from a layout that was loaded, are kept.</summary>
    public string SaveLayout()
    {
        Prepare();
        return Layout.Save();
    }

    /// <summary>Puts the panes where they were when the layout was saved. A pane that the layout does not have goes where it starts, and an id that has no pane is skipped.</summary>
    /// <exception cref="InvalidDataException">The text is not a layout. The panes stay where they are.</exception>
    public void LoadLayout(string json)
    {
        var layout = DockLayout.Load(json);
        foreach (var node in layout.Floating) node.Bounds = FitToScreen(node.Bounds);
        Replace(layout);
    }

    private void Replace(DockLayout layout)
    {
        Prepare();
        (Layout, _open) = (layout, null);
        Place(_known);
        Changed();
    }

    internal void FloatTogether(IReadOnlyList<UiDockPane> panes, Rect? bounds = null) => Change(panes, ids => Layout.Float(ids, bounds ?? FloatBounds(panes[0])));

    internal void Change(IReadOnlyList<UiDockPane> panes, Action<IReadOnlyList<string>> action)
    {
        Prepare();
        string[] ids = [.. panes.Select(p => Checked(p).Id)];
        Layout.Closed.ExceptWith(ids);
        action(ids);
        Changed();
    }

    private UiDockPane Checked(UiDockPane pane) => pane.Host == this ? pane : throw new ArgumentException($"The pane '{pane.Id}' is not in this UiDockHost.");
    private DockNode? NodeOf(UiDockPane pane) => Layout.FindFloating(pane.Id) ?? Layout.FindDocked(pane.Id);

    private void Changed()
    {
        Refresh();
        OnLayoutChanged();
    }

    internal void OnLayoutChanged() => LayoutChanged?.Invoke(this, EventArgs.Empty);

    /// <summary>Tells once about a window that moves, not for every step.</summary>
    internal void OnWindowMoved()
    {
        if (_announcing) return;
        _announcing = true;
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => { _announcing = false; OnLayoutChanged(); });
    }

    internal void OnIsOpenChanged(UiDockPane pane)
    {
        if (!_ready || _syncing) return;
        if (pane.IsOpen ? Layout.Closed.Remove(pane.Id) : Layout.Closed.Add(pane.Id)) Changed();
    }

    internal void OnSelected(DockNode node, UiDockPane pane)
    {
        node.Active = pane.Id;
        UpdateEdges();
        OnLayoutChanged();
    }

    internal void UpdateButtons()
    {
        foreach (var group in _groups.Values) group.UpdateSelected();
    }

    // From the layout to what is on screen.

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _area?.Detach();
        _flyout?.Show(this, null);
        _area = GetTemplateChild("PART_Area") as DockArea;
        _flyout = GetTemplateChild("PART_Flyout") as DockFlyout;
        _area?.Attach(this);
        _edges.Clear();
        foreach (var side in Enum.GetValues<DockSide>())
            if (GetTemplateChild($"PART_{side}Edge") is DockEdge edge) _edges[side] = edge;
        Prepare();
        Refresh();
    }

    /// <summary>The panes of a group that are to be seen there.</summary>
    private List<UiDockPane> Shown(DockNode node) =>
        [.. node.Panes.Where(id => !Layout.Closed.Contains(id) && (node.Side is null || Layout.FindFloating(id) is null)).Select(FindPane).OfType<UiDockPane>()];

    // Moving a pane can move the focus, and that can close a flyout: then once more from the start, never one inside the other.
    private void Refresh()
    {
        if (!_ready) return;
        _stale = true;
        if (_refreshing) return;
        _refreshing = true;
        try
        {
            while (_stale)
            {
                _stale = false;
                Arrange();
            }
        }
        finally { _refreshing = false; }
    }

    private void Arrange()
    {
        var shown = Layout.Docked.Concat(Layout.Floating).Select(n => (Node: n, Panes: Shown(n))).Where(n => n.Panes.Count > 0).ToDictionary(n => n.Node, n => n.Panes);
        _syncing = true;
        foreach (var pane in _known)
        {
            var node = NodeOf(pane)!;
            pane.State = Layout.Closed.Contains(pane.Id) ? DockPaneState.Closed : node.Side is null ? DockPaneState.Floating : node.IsCollapsed ? DockPaneState.Collapsed : DockPaneState.Docked;
            pane.SetCurrentValue(UiDockPane.IsOpenProperty, pane.State != DockPaneState.Closed);
        }
        _syncing = false;
        if (_open is { IsCollapsed: false } || _open is not null && !shown.ContainsKey(_open)) _open = null;
        if (_area is null || _flyout is null) return;

        // First everything lets go of what it no longer has, then everything takes what it has now.
        foreach (var (node, group) in _groups.ToList())
        {
            group.Release(shown.GetValueOrDefault(node) ?? []);
            if (!shown.ContainsKey(node)) _groups.Remove(node);
        }
        // An app that closes its window closes those of the panes too, and they must not come back.
        var hasWindows = IsLoaded && IsVisible && !_windowsGone;
        foreach (var (node, window) in _windows.ToList())
            if (!hasWindows || !shown.ContainsKey(node))
            {
                _windows.Remove(node);
                window.CloseByHost();
            }
        if (_open is null || _groups.GetValueOrDefault(_open) != _flyout.Group) _flyout.Show(this, null);
        _area.Remove(_groups.Where(g => g.Key is { Side: not null, IsCollapsed: false }).Select(g => g.Value).ToHashSet());

        foreach (var side in Enum.GetValues<DockSide>())
            _area.Show(side, [.. Layout.On(side).Where(n => !n.IsCollapsed && shown.ContainsKey(n)).Select(n => GroupOf(n, DockPlacement.Docked))]);
        if (_open is not null) _flyout.Show(this, GroupOf(_open, DockPlacement.Flyout));
        if (hasWindows)
            foreach (var node in Layout.Floating.Where(shown.ContainsKey))
            {
                var group = GroupOf(node, DockPlacement.Floating);
                if (_windows.ContainsKey(node)) continue;
                var window = _windows[node] = new DockWindow(this, group);
                ThemeManager.Follow(this, window);
                window.Owner = Window.GetWindow(this);
                window.Show();
            }
        foreach (var (side, edge) in _edges) edge.Show(this, [.. Layout.On(side).Where(n => n.IsCollapsed && shown.ContainsKey(n)).Select(n => shown[n])], side);
        UpdateEdges();

        DockGroup GroupOf(DockNode node, DockPlacement placement)
        {
            if (!_groups.TryGetValue(node, out var group)) _groups[node] = group = new DockGroup(this, node);
            group.Placement = placement;
            if (node.Side is { } side) group.Side = side;
            var panes = shown[node];
            group.Show(panes, panes.Find(p => p.Id == node.Active));
            return group;
        }
    }

    private void UpdateEdges()
    {
        foreach (var edge in _edges.Values)
            foreach (var tab in edge.Tabs) tab.IsChecked = _open is not null && _flyout?.Group?.SelectedPane == tab.Pane;
    }

    internal void OnWindowGone(DockWindow window)
    {
        _windows.Remove(window.Group.Node);
        window.Content = null;
        _windowsGone = true;
    }

    internal DockGroup? GroupOf(UiDockPane pane) => NodeOf(pane) is { } node ? _groups.GetValueOrDefault(node) : null;
    internal IEnumerable<DockGroup> DockedGroups => _area is null ? [] : Enum.GetValues<DockSide>().SelectMany(s => _area[s]?.Groups ?? []);

    internal static Rect FitToVirtualScreen(Rect bounds)
    {
        var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        var (width, height) = (Math.Min(bounds.Width, screen.Width), Math.Min(bounds.Height, screen.Height));
        return new Rect(Math.Clamp(bounds.X, screen.Left, screen.Right - width), Math.Clamp(bounds.Y, screen.Top, screen.Bottom - height), width, height);
    }

    internal Size FloatSize(UiDockPane pane)
    {
        if (pane.LastFloat is { } last) return last.Size;
        if (GroupOf(pane) is { ActualWidth: > 0 } group) return new Size(Math.Max(220, group.ActualWidth), Math.Clamp(group.ActualHeight, 160, 480));
        return new Size(300, 320);
    }

    private Rect FloatBounds(UiDockPane pane)
    {
        if (pane.LastFloat is { } last) return FitToScreen(last);
        FrameworkElement near = GroupOf(pane) is { IsVisible: true } group ? group : this;
        var at = PresentationSource.FromVisual(near) is null ? new Point(100, 100) : FromScreen(near.PointToScreen(new Point(32, 32)));
        return FitToScreen(new Rect(at, FloatSize(pane)));
    }

    /// <summary>From pixels of the screen to the units of a window's place.</summary>
    internal Point FromScreen(Point screen) => PresentationSource.FromVisual(this)?.CompositionTarget is { } target ? target.TransformFromDevice.Transform(screen) : screen;

    // What the user does.

    internal void ToggleFloating(IReadOnlyList<UiDockPane> panes)
    {
        if (panes[0].State == DockPaneState.Floating) Change(panes, Layout.DockBack);
        else if (panes.All(p => p.CanFloat)) FloatTogether(panes);
        else return;
        FocusLater(panes);
    }

    internal void ToggleCollapsed(DockGroup group)
    {
        if (group.SelectedPane is not { } pane) return;
        if (group.Placement == DockPlacement.Floating) Change(group.Panes, Layout.DockBack);
        else if (group.Placement == DockPlacement.Flyout) Expand(pane);
        else
        {
            Collapse(pane);
            // The name on the edge is what is left of the pane.
            _edges.GetValueOrDefault(group.Side)?.Tabs.FirstOrDefault(t => t.Pane == pane)?.Focus();
            return;
        }
        FocusLater(pane);
    }

    internal void ToggleFlyout(UiDockPane pane)
    {
        if (_open is { } open && open == NodeOf(pane) && OpenFlyout?.SelectedPane == pane) CloseFlyout();
        else Activate(pane);
    }

    internal void CloseFlyout()
    {
        if (_open is null) return;
        _open = null;
        Refresh();
    }

    internal void CloseByUser(params IReadOnlyList<UiDockPane> panes)
    {
        var closing = panes.Where(p => p.CanClose).ToList();
        if (closing.Count == 0) return;
        // All are asked about before the first one goes.
        foreach (var pane in closing)
        {
            // The user sees what the question is about.
            if (pane.IsModified) Show(pane);
            if (!pane.AllowsClose()) return;
        }
        var hadFocus = closing.Any(p => GroupOf(p)?.IsKeyboardFocusWithin == true);
        foreach (var pane in closing) Close(pane);
        if (hadFocus) FocusCenter();
    }

    /// <summary>The group with the keyboard focus.</summary>
    internal DockGroup? ActiveGroup => _active is not null && _groups.ContainsValue(_active) ? _active : null;

    /// <summary>Hears of a focus or mouse event in a group before the host does. This also covers menus and drop-downs, which are windows of their own.</summary>
    internal void OnInside(RoutedEventArgs e, DockGroup? group)
    {
        if (e.RoutedEvent == Keyboard.GotKeyboardFocusEvent)
        {
            _active = group;
            if (group?.Node.Side == DockSide.Center) _lastCenter = group;
            if (group?.SelectedPane is { } pane && e.OriginalSource is IInputElement and DependencyObject source && DockTree.IsWithin(source, pane)) pane.LastFocus = new((IInputElement)source);
        }
        if (group is null || group.Placement == DockPlacement.Flyout) _inside = e;
    }

    private void OnFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (e.OriginalSource is IInputElement and DependencyObject source && _area?.Center is { } center && DockTree.IsWithin(source, center))
        {
            _active = null;
            _centerFocus = new((IInputElement)source);
        }
        if (e != _inside) CloseFlyout();
    }

    /// <summary>After several panes moved together, the one in front gets the focus.</summary>
    internal void FocusLater(IReadOnlyList<UiDockPane> panes) => FocusLater(panes.FirstOrDefault(p => NodeOf(p)?.Active == p.Id) ?? panes[0]);

    internal void FocusLater(UiDockPane pane) => Dispatcher.BeginInvoke(DispatcherPriority.Input, () => Focus(pane));

    internal void Focus(UiDockPane pane)
    {
        if (NodeOf(pane) is not { } node || pane.State == DockPaneState.Closed) return;
        if (node.IsCollapsed && _open != node || GroupOf(pane)?.SelectedPane != pane) Show(pane);
        if (GroupOf(pane) is not { } group) return;
        group.UpdateLayout();
        if (_windows.TryGetValue(node, out var window)) window.Activate();
        if (pane.IsKeyboardFocusWithin) return;
        if (FocusLast(pane.LastFocus, pane)) return;
        pane.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        if (!pane.IsKeyboardFocusWithin) (group.SelectedItem as DockTab)?.Focus();
    }

    private static bool FocusLast(WeakReference<IInputElement>? last, DependencyObject inside) =>
        last?.TryGetTarget(out var element) == true && element is UIElement { IsVisible: true } visible && DockTree.IsWithin(visible, inside) && visible.Focus();

    internal void FocusCenter()
    {
        if (_area?[DockSide.Center] is { } stack)
        {
            var group = stack.Groups.FirstOrDefault(g => g == _lastCenter) ?? stack.Groups[0];
            if (group.SelectedPane is { } pane) Focus(pane);
            return;
        }
        if (_area?.Center is not FrameworkElement center) return;
        if (Window.GetWindow(this) is { IsActive: false } window) window.Activate();
        if (!center.IsKeyboardFocusWithin && !FocusLast(_centerFocus, center)) center.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled) e.Handled = HandleKey(e.Key == Key.System ? e.SystemKey : e.Key, Keyboard.Modifiers);
    }

    internal bool HandleKey(Key key, ModifierKeys modifiers)
    {
        var pane = ActiveGroup?.SelectedPane;
        switch (key, modifiers)
        {
            case (Key.F6, ModifierKeys.None): FocusNext(1); return true;
            case (Key.F6, ModifierKeys.Shift): FocusNext(-1); return true;
            case (Key.Escape, ModifierKeys.None) when _open is not null:
                CloseFlyout();
                FocusCenter();
                return true;
            case (Key.Escape, ModifierKeys.Shift) when pane is { CanClose: true }: CloseByUser(pane); return true;
            case (Key.OemMinus or Key.Subtract, ModifierKeys.Alt) when pane is not null:
                ActiveGroup!.OpenMenu(pane, (UIElement)ActiveGroup.SelectedItem);
                return true;
            case (Key.Left or Key.Right or Key.Up or Key.Down, ModifierKeys.Alt | ModifierKeys.Shift) when pane is not null:
                Dock(pane, key switch { Key.Left => DockSide.Left, Key.Right => DockSide.Right, Key.Up => DockSide.Top, _ => DockSide.Bottom });
                Focus(pane);
                return true;
            default: return false;
        }
    }

    // The center, then the panes around it, then the names on the edges, then the windows.
    private void FocusNext(int step)
    {
        List<(Action Focus, bool IsHere)> stops = [];
        if (_area?[DockSide.Center] is null) stops.Add((FocusCenter, _area?.Center?.IsKeyboardFocusWithin == true));
        foreach (var group in DockedGroups.OrderBy(g => g.Side == DockSide.Center ? 0 : 1).Concat(_flyout?.Group is { } open ? [open] : []))
            if (group.SelectedPane is { } pane) stops.Add((() => Focus(pane), group.IsKeyboardFocusWithin));
        foreach (var edge in _edges.Values)
            if (edge.Tabs.FirstOrDefault() is { } tab) stops.Add((() => { Window.GetWindow(this)?.Activate(); tab.Focus(); }, edge.IsKeyboardFocusWithin));
        foreach (var window in _windows.Values)
            if (window.Group.SelectedPane is { } pane) stops.Add((() => Focus(pane), window.IsKeyboardFocusWithin));
        var here = stops.FindIndex(s => s.IsHere);
        stops[here < 0 ? 0 : (here + step + stops.Count) % stops.Count].Focus();
    }

    /// <summary>Everything the mouse can do with a pane.</summary>
    internal ContextMenu MakeMenu(UiDockPane pane)
    {
        var menu = new ContextMenu();
        ThemeManager.Follow(this, menu);
        var node = NodeOf(pane)!;
        var panes = Shown(node);

        MenuItem Add(ItemsControl parent, string header, Action? action, bool isEnabled = true, string keys = "")
        {
            var item = new MenuItem { Header = header, IsEnabled = isEnabled, InputGestureText = keys };
            if (action is not null) item.Click += (_, _) => action();
            parent.Items.Add(item);
            return item;
        }
        Action Then(Action action) => () => { action(); FocusLater(pane); };

        var sides = Add(menu, UiTexts.Get("_Move to"), null);
        foreach (var (side, text, key) in new[] { (DockSide.Left, UiTexts.Get("_Left side"), "Left"), (DockSide.Right, UiTexts.Get("_Right side"), "Right"), (DockSide.Top, UiTexts.Get("_Top"), "Up"), (DockSide.Bottom, UiTexts.Get("_Bottom"), "Down") })
            Add(sides, text, Then(() => Dock(pane, side)), keys: UiTexts.Fill($"Alt+Shift+{key}"));
        if (CenterTakesPanes) Add(sides, UiTexts.Get("_Center"), Then(() => Dock(pane, DockSide.Center)));
        var others = Layout.Docked.Concat(Layout.Floating).Where(n => n != node).Select(n => (Node: n, Panes: Shown(n))).Where(n => n.Panes.Count > 0).ToList();
        var tabs = Add(menu, UiTexts.Get("_Tab with"), null, others.Count > 0);
        foreach (var (other, there) in others)
            // An underscore in a title is no access key.
            Add(tabs, string.Join(", ", there.Select(p => p.Title)).Replace("_", "__"), Then(() => Change([pane], ids => { Layout.AddTabs(ids, other); other.IsCollapsed = false; })));

        if (node.Side is { } at && !node.IsCollapsed)
        {
            var row = Layout.On(at).Where(n => !n.IsCollapsed && Shown(n).Count > 0).ToList();
            var place = row.IndexOf(node);
            var isRow = at is DockSide.Top or DockSide.Bottom;
            // One of several tabs gets a group of its own next to them; a group by itself changes places with its neighbor.
            void Step(string text, bool after)
            {
                var beside = panes.Count > 1 ? node : row.ElementAtOrDefault(place + (after ? 1 : -1));
                Add(menu, text, Then(() => Change([pane], ids => Layout.Dock(ids, at, beside, after))), beside is not null);
            }
            Step(isRow ? UiTexts.Get("Move l_eft") : UiTexts.Get("Move _up"), after: false);
            Step(isRow ? UiTexts.Get("Move _right") : UiTexts.Get("Move _down"), after: true);
        }
        if (panes.Count > 1)
        {
            var index = panes.IndexOf(pane);
            Add(menu, UiTexts.Get("Tab _earlier"), Then(() => Change([pane], ids => Layout.AddTabs(ids, node, panes[index - 1].Id))), index > 0);
            Add(menu, UiTexts.Get("Tab _later"), Then(() => Change([pane], ids => Layout.AddTabs(ids, node, panes.ElementAtOrDefault(index + 2)?.Id))), index < panes.Count - 1);
        }

        menu.Items.Add(new Separator());
        if (node.Side is null) Add(menu, UiTexts.Get("D_ock"), Then(() => Dock(pane)));
        else Add(menu, UiTexts.Get("_Float"), Then(() => Float(pane)), pane.CanFloat);
        if (node.IsCollapsed) Add(menu, UiTexts.Get("_Keep open"), Then(() => Expand(pane)));
        else if (node.Side is not null and not DockSide.Center) Add(menu, UiTexts.Get("C_ollapse to the edge"), () => ToggleCollapsed(GroupOf(pane)!), panes.All(p => p.CanCollapse));
        Add(menu, UiTexts.Get("_Close"), () => CloseByUser(pane), pane.CanClose, UiTexts.Get("Shift+Esc"));
        return menu;
    }
}
