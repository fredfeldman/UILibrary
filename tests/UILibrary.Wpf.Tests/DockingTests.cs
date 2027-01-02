using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using UILibrary.Wpf.Docking;
using UILibrary.Wpf.Theming;

namespace UILibrary.Wpf.Tests;

public class DockingTests
{
    // a and b are tabs at the left, c is below them; d is at the right, e at the bottom.
    private static UiDockHost Make(params string[] without)
    {
        var host = new UiDockHost { Content = new TextBox { Text = "center" }, FitToScreen = r => r };
        foreach (var pane in new UiDockPane[]
        {
            new() { PaneId = "a", Title = "Alpha", DefaultSize = 200 }, new() { PaneId = "b", Title = "Beta", TabWith = "a" }, new() { PaneId = "c", Title = "Gamma" },
            new() { PaneId = "d", Title = "Delta", DefaultSide = DockSide.Right }, new() { PaneId = "e", Title = "Epsilon", DefaultSide = DockSide.Bottom },
        }.Where(p => !without.Contains(p.PaneId)))
        {
            pane.Content = new TextBox { Text = pane.PaneId };
            host.Panes.Add(pane);
        }
        return host;
    }

    private static UiDockHost Show(Window window, params string[] without)
    {
        var host = Make(without);
        window.Content = host;
        Wpf.Settle();
        return host;
    }

    private static UiDockPane Pane(UiDockHost host, string id) => host.FindPane(id)!;

    /// <summary>What is on screen, such as "Left: a b | c; Right: d". The pane in front is marked when there are several.</summary>
    private static string Screen(UiDockHost host)
    {
        static string Names(DockGroup group) => string.Join(" ", group.Panes.Select(p => p.Id + (group.Items.Count > 1 && p == group.SelectedPane ? "*" : "")));
        var parts = Enum.GetValues<DockSide>().Where(s => host.Area![s] is not null).Select(s => $"{s}: " + string.Join(" | ", host.Area![s]!.Groups.Select(Names))).ToList();
        parts.AddRange(Wpf.Descendants(host).OfType<DockEdge>().Where(e => e.Tabs.Any()).Select(e => $"{e.Tabs.First().Side} edge: " + string.Join(" ", e.Tabs.Select(t => t.Pane.Id))));
        parts.AddRange(host.Windows.Values.Select(w => "Window: " + Names(w.Group)));
        return string.Join("; ", parts);
    }

    private const string Start = "Left: a* b | c; Right: d; Bottom: e";

    private static readonly Rect Away = new(-9000, 100, 300, 250);

    [Fact]
    public void Panes_start_at_their_side_and_the_center_gets_the_rest() => Wpf.Run(window =>
    {
        var host = Show(window);
        Assert.Equal(Start, Screen(host));
        Assert.All(host.Panes, p => Assert.Equal((true, DockPaneState.Docked), (p.IsOpen, p.State)));
        Assert.Equal(200, host.Area![DockSide.Left]!.ActualWidth);
        Assert.Equal(260, host.Area[DockSide.Right]!.ActualWidth);
        Assert.Equal(180, host.Area[DockSide.Bottom]!.ActualHeight);
        var center = (FrameworkElement)host.Area.Center!;
        Assert.Equal((host.ActualWidth - 460 - 12, host.ActualHeight - 186), (center.ActualWidth, center.ActualHeight));
        // What is in a pane fills it.
        Assert.Equal(200 - 2 - 20, ((TextBox)Pane(host, "a").Content).ActualWidth, 1.0);
    });

    [Fact]
    public void Panes_move_between_sides_groups_and_windows() => Wpf.Run(window =>
    {
        var host = Show(window);
        var changes = 0;
        host.LayoutChanged += (_, _) => changes++;
        void Check(string expected, Action action)
        {
            changes = 0;
            action();
            Wpf.Settle();
            Assert.Equal(expected, Screen(host));
            Assert.True(changes > 0);
        }
        Check("Left: a | c; Right: d | b; Bottom: e", () => host.Dock(Pane(host, "b"), DockSide.Right));
        Check("Left: a | c; Right: b d*; Bottom: e", () => host.DockAsTab(Pane(host, "d"), Pane(host, "b")));
        Check("Left: d | a | c; Right: b; Bottom: e", () => host.DockBeside(Pane(host, "d"), Pane(host, "a"), after: false));
        Check("Left: d | a; Right: b; Top: c; Bottom: e", () => host.Dock(Pane(host, "c"), DockSide.Top));
        Check("Left: d; Right: b; Top: c; Bottom: e; Window: a", () => host.Float(Pane(host, "a"), Away));
        Assert.Equal(DockPaneState.Floating, Pane(host, "a").State);
        Check("Left: d; Right: b; Top: c; Window: a e*", () => host.DockAsTab(Pane(host, "e"), Pane(host, "a")));
        Assert.Equal(Away, host.Windows.Values.Single().Group.Node.Bounds);
        Check("Left: d; Right: b; Top: c; Bottom: e; Window: a", () => host.Dock(Pane(host, "e")));
        Check("Left: d | a; Right: b; Top: c; Bottom: e", () => host.Dock(Pane(host, "a")));
        Check(Start, host.ResetLayout);
    });

    [Fact]
    public void A_closed_pane_opens_where_it_was() => Wpf.Run(window =>
    {
        var host = Show(window);
        var (a, b) = (Pane(host, "a"), Pane(host, "b"));
        host.Close(a);
        Assert.Equal("Left: b | c; Right: d; Bottom: e", Screen(host));
        Assert.Equal((false, DockPaneState.Closed), (a.IsOpen, a.State));
        b.IsOpen = false;
        Assert.Equal("Left: c; Right: d; Bottom: e", Screen(host));
        b.IsOpen = true;
        host.Show(a);
        Assert.Equal(Start, Screen(host));

        host.Float(a, Away);
        host.Close(a);
        Assert.Empty(host.Windows);
        host.Show(a);
        Assert.Equal(Away, host.Windows.Values.Single().Group.Node.Bounds);
    });

    [Fact]
    public void A_menu_item_bound_to_IsOpen_opens_and_closes_the_pane() => Wpf.Run(window =>
    {
        var host = Show(window);
        var item = new MenuItem { IsCheckable = true };
        item.SetBinding(MenuItem.IsCheckedProperty, new Binding(nameof(UiDockPane.IsOpen)) { Source = Pane(host, "d") });
        Assert.True(item.IsChecked);
        host.Close(Pane(host, "d"));
        Assert.False(item.IsChecked);
        item.IsChecked = true;
        Assert.Equal(Start, Screen(host));
    });

    [Fact]
    public void A_collapsed_group_is_on_the_edge_and_slides_out() => Wpf.Run(window =>
    {
        var host = Show(window);
        host.Collapse(Pane(host, "b"));
        Wpf.Settle();
        Assert.Equal("Left: c; Right: d; Bottom: e; Left edge: a b", Screen(host));
        Assert.Equal(DockPaneState.Collapsed, Pane(host, "a").State);
        var tab = Wpf.Descendants(host).OfType<DockEdgeTab>().First();
        var toggle = (IToggleProvider)new ToggleButtonAutomationPeer(tab).GetPattern(PatternInterface.Toggle);
        toggle.Toggle();
        Wpf.Settle();
        Assert.Equal((Pane(host, "a"), true), (host.OpenFlyout!.SelectedPane, tab.IsChecked));
        Assert.Equal(200, host.OpenFlyout.ActualWidth);
        toggle.Toggle();
        Wpf.Settle();
        Assert.Equal((null, false), (host.OpenFlyout, tab.IsChecked));

        // A click elsewhere puts it back, and one inside does not.
        host.Show(Pane(host, "b"));
        void Press(UIElement on) => on.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.MouseDownEvent });
        Press((UIElement)Pane(host, "b").Content);
        Assert.NotNull(host.OpenFlyout);
        Press((UIElement)host.Content);
        Assert.Null(host.OpenFlyout);

        host.Expand(Pane(host, "b"));
        Assert.Equal("Left: a b* | c; Right: d; Bottom: e", Screen(host));
    });

    [Fact]
    public void A_layout_comes_back_from_json() => Wpf.Run(window =>
    {
        var host = Show(window);
        host.Dock(Pane(host, "c"), DockSide.Top);
        host.Float(Pane(host, "d"), Away);
        host.Show(Pane(host, "b"));
        host.Collapse(Pane(host, "e"));
        host.Close(Pane(host, "c"));
        host.Layout.SetSize(DockSide.Left, 333);
        var (json, screen) = (host.SaveLayout(), Screen(host));
        Assert.Equal("Left: a b*; Bottom edge: e; Window: d", screen);
        host.ResetLayout();
        Assert.Equal(Start, Screen(host));
        Assert.Empty(host.Windows);
        host.LoadLayout(json);
        Wpf.Settle();
        Assert.Equal(screen, Screen(host));
        Assert.Equal(json, host.SaveLayout());
        Assert.Equal(333, host.Area![DockSide.Left]!.ActualWidth);
        Assert.Equal(new Point(Away.X, Away.Y), new Point(host.Windows.Values.Single().Left, host.Windows.Values.Single().Top));

        // The same in another run of the app, before the host is shown.
        var other = Make();
        other.LoadLayout(json);
        Assert.Equal(json, other.SaveLayout());
        window.Content = other;
        Wpf.Settle();
        Assert.Equal(screen, Screen(other));
        Assert.Empty(host.Windows);
    });

    [Fact]
    public void Unknown_and_missing_panes_do_no_harm() => Wpf.Run(window =>
    {
        // Saved with a pane that this app does not have, and before it had d.
        var full = Show(window, "d");
        full.Panes.Add(new UiDockPane { PaneId = "plugin", Title = "Plugin", TabWith = "a" });
        full.Show(full.FindPane("plugin")!);
        var json = full.SaveLayout();

        var host = Show(window);
        host.LoadLayout(json);
        Assert.Equal(Start, Screen(host));
        Assert.Contains("plugin", host.SaveLayout());
        // It has its place when it comes later.
        host.Panes.Add(new UiDockPane { PaneId = "plugin", Title = "Plugin", DefaultSide = DockSide.Top });
        Assert.Equal("Left: a b plugin* | c; Right: d; Bottom: e", Screen(host));
        var plugin = Pane(host, "plugin");
        host.Panes.Remove(plugin);
        Assert.Null(plugin.Parent);
        Assert.Equal(Start, Screen(host));
    });

    [Fact]
    public void A_damaged_layout_keeps_what_makes_sense() => Wpf.Run(window =>
    {
        var host = Show(window);
        host.LoadLayout("""
            { "version": 1, "extra": 5, "closed": [null, "e", "gone"],
              "sides": { "left": { "size": -4, "groups": [null, { "panes": ["a", "a", null], "active": "x", "weight": -1 }, { "panes": null }, { "panes": ["a", "c"] }] },
                         "middle": { "groups": [{ "panes": ["b"] }] }, "right": null, "3": { "groups": [{ "panes": ["d"], "weight": 1e300 }] } },
              "floating": [null, { "panes": [] }, { "x": -9000, "width": 0, "panes": ["d", "gone"] }] }
            """);
        Wpf.Settle();
        Assert.Equal("Left: a* b | c; Window: d", Screen(host));
        Assert.False(Pane(host, "e").IsOpen);
        var before = host.SaveLayout();
        foreach (var bad in new[] { "", "null", "[]", "{}", "{ \"version\": 2 }", "{ \"version\": 1, \"sides\": 4 }" }) Assert.Throws<InvalidDataException>(() => host.LoadLayout(bad));
        Assert.Equal(before, host.SaveLayout());
        host.LoadLayout("""{ "version": 1 }""");
        Assert.Equal(Start, Screen(host));
    });

    [Fact]
    public void A_window_from_a_screen_that_is_gone_comes_back_into_view()
    {
        var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        Assert.True(screen.Contains(UiDockHost.FitToVirtualScreen(new Rect(90000, -90000, 300, 200))));
        Assert.True(screen.Contains(UiDockHost.FitToVirtualScreen(new Rect(0, 0, 10000, 10000))));
    }

    [Fact]
    public void Panes_need_ids_of_their_own() => Wpf.Run(window =>
    {
        void Fails(params UiDockPane[] panes)
        {
            var host = new UiDockHost();
            foreach (var pane in panes) host.Panes.Add(pane);
            Assert.Throws<InvalidOperationException>(host.SaveLayout);
        }
        Fails(new UiDockPane { Title = "No id" });
        Fails(new UiDockPane { PaneId = "x" }, new UiDockPane { Name = "x" });
        Assert.Throws<ArgumentException>(() => Make().Close(new UiDockPane { PaneId = "a" }));
    });

    [Fact]
    public void Splitters_resize_and_leave_room_for_the_center() => Wpf.Run(window =>
    {
        var host = Show(window);
        DockSplitter Splitter(string name) => Wpf.Descendants(host).OfType<DockSplitter>().Single(s => System.Windows.Automation.AutomationProperties.GetName(s) == name);
        void Drag(DockSplitter splitter, double x, double y) => splitter.RaiseEvent(new DragDeltaEventArgs(x, y) { RoutedEvent = Thumb.DragDeltaEvent });
        void Press(DockSplitter splitter, Key key) => splitter.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(splitter)!, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
        var (left, right) = (host.Area![DockSide.Left]!, host.Area[DockSide.Right]!);
        Drag(Splitter("Size of the left side"), 50, 0);
        Press(Splitter("Size of the left side"), Key.Right);
        Press(Splitter("Size of the right side"), Key.Right);
        Assert.Equal((260, 250), (left.ActualWidth, right.ActualWidth));
        Drag(Splitter("Size of the left side"), 5000, 0);
        Assert.Equal(80, ((FrameworkElement)host.Area.Center!).ActualWidth);
        Drag(Splitter("Size of the left side"), -5000, 0);
        Assert.Equal(DockLayout.MinSize, left.ActualWidth);

        var (first, second) = (left.Groups[0], left.Groups[1]);
        Assert.Equal(first.ActualHeight, second.ActualHeight, 1.0);
        var height = first.ActualHeight;
        Press(Splitter("Size of Alpha"), Key.Down);
        Assert.Equal(height + 10, first.ActualHeight, 1.0);
        // A small window squeezes the sides, and they come back.
        host.Layout.SetSize(DockSide.Left, 300);
        host.Width = 300;
        Wpf.Settle();
        Assert.True(left.ActualWidth + right.ActualWidth < 220);
        host.Width = double.NaN;
        Wpf.Settle();
        Assert.Equal(300, left.ActualWidth);
    });

    private static Point At(FrameworkElement element, double x, double y) => element.PointToScreen(new Point(element.ActualWidth * x, element.ActualHeight * y));

    [Fact]
    public void Dragging_onto_a_marker_docks_there() => Wpf.Run(window =>
    {
        var host = Show(window);
        DockHover Drag(string id, FrameworkElement over, DockMarkerKind kind)
        {
            var group = host.GroupOf(Pane(host, id))!;
            var drag = new DockDrag(host, group, [Pane(host, id)], At(group, 0.1, 0.05));
            drag.Move(At(over, 0.5, 0.5));
            var marker = drag.Hover!.Hints.Single(h => h.Kind == kind).Place;
            drag.Move(host.PointToScreen(marker.TopLeft + (Vector)marker.Size / 2));
            Assert.Equal(kind, drag.Hover.Hints.Single(h => h.IsHot).Kind);
            var hover = drag.Hover;
            Assert.NotNull(hover.Preview);
            drag.Drop();
            Wpf.Settle();
            return hover;
        }
        DockGroup Group(string id) => host.GroupOf(Pane(host, id))!;
        var place = Drag("b", (FrameworkElement)host.Area!.Center!, DockMarkerKind.Top).Preview!.Value;
        Assert.Equal("Left: a | c; Right: d; Top: b; Bottom: e", Screen(host));
        Assert.Equal((place.Width, place.Height), (Group("b").ActualWidth, Group("b").ActualHeight));
        Drag("b", Group("c"), DockMarkerKind.Tab);
        Assert.Equal("Left: a | c b*; Right: d; Bottom: e", Screen(host));
        place = Drag("d", Group("a"), DockMarkerKind.Above).Preview!.Value;
        Assert.Equal("Left: d | a | c b*; Bottom: e", Screen(host));
        Assert.Equal(place.Height, Group("d").ActualHeight, 4.0);
        Drag("a", Group("e"), DockMarkerKind.After);
        Assert.Equal("Left: d | c b*; Bottom: e | a", Screen(host));
        // One of two tabs can go below its own group.
        Drag("c", Group("c"), DockMarkerKind.Below);
        Assert.Equal("Left: d | b | c; Bottom: e | a", Screen(host));
        Assert.DoesNotContain(PresentationSource.CurrentSources.OfType<PresentationSource>(), s => s.RootVisual is DockOverlay);
    });

    // m is the pane in the center.
    private static UiDockHost ShowCenter(Window window)
    {
        var host = Make();
        host.CenterTakesPanes = true;
        host.Panes.Add(new UiDockPane { PaneId = "m", Title = "Main", DefaultSide = DockSide.Center, DefaultSize = 999, StartsCollapsed = true, Content = new TextBox { Text = "m" } });
        window.Content = host;
        Wpf.Settle();
        return host;
    }

    private static void DropOn(UiDockHost host, string id, FrameworkElement over, DockMarkerKind kind)
    {
        var group = host.GroupOf(Pane(host, id))!;
        var drag = new DockDrag(host, group, [Pane(host, id)], At(group, 0.1, 0.02));
        drag.Move(At(over, 0.5, 0.5));
        var marker = drag.Hover!.Hints.Single(h => h.Kind == kind).Place;
        drag.Move(host.PointToScreen(marker.TopLeft + (Vector)marker.Size / 2));
        Assert.Equal(kind, drag.Hover.Hints.Single(h => h.IsHot).Kind);
        var side = group.Side;
        var place = drag.Hover.Preview!.Value;
        drag.Drop();
        Wpf.Settle();
        // A side that is empty now gives its height to the center.
        if (host.Area![side] is not null) Assert.Equal(place.Height, host.GroupOf(Pane(host, id))!.ActualHeight, 4.0);
    }

    [Fact]
    public void A_center_that_takes_panes_has_tabs_and_panes_above_and_below() => Wpf.Run(window =>
    {
        var host = ShowCenter(window);
        Assert.Equal(Start + "; Center: m", Screen(host));
        var (main, content) = (host.GroupOf(Pane(host, "m"))!, (FrameworkElement)host.Area!.Center!);
        Assert.False(content.IsVisible);
        Assert.False(main.CanCollapse);
        Assert.Equal((host.ActualWidth - 460 - 12, host.ActualHeight - 186), (main.ActualWidth, main.ActualHeight));
        // The pane in the center is moved around, never taken out of the window.
        var unloaded = 0;
        ((FrameworkElement)Pane(host, "m").Content).Unloaded += (_, _) => unloaded++;

        DropOn(host, "d", main, DockMarkerKind.Above);
        Assert.Equal("Left: a* b | c; Bottom: e; Center: d | m", Screen(host));
        DropOn(host, "e", main, DockMarkerKind.Below);
        Assert.Equal("Left: a* b | c; Center: d | m | e", Screen(host));
        Assert.Equal(0, unloaded);
        DropOn(host, "c", main, DockMarkerKind.Tab);
        Assert.Equal("Left: a* b; Center: d | m c* | e", Screen(host));
        Assert.Same(main, host.GroupOf(Pane(host, "m")));

        var json = host.SaveLayout();
        host.ResetLayout();
        Assert.Equal(Start + "; Center: m", Screen(host));
        host.LoadLayout(json);
        Wpf.Settle();
        Assert.Equal("Left: a* b; Center: d | m c* | e", Screen(host));
        Assert.Equal(json, host.SaveLayout());

        // It has no edge to go to, and only comes to the front.
        host.Collapse(Pane(host, "m"));
        Assert.Equal(DockPaneState.Docked, Pane(host, "m").State);
        Assert.DoesNotContain(host.MakeMenu(Pane(host, "m")).Items.OfType<MenuItem>(), i => (string)i.Header == "C_ollapse to the edge");
        Click(host.MakeMenu(Pane(host, "a")), "Move to", "Center");
        Wpf.Settle();
        Assert.Equal("Left: b; Center: d | m* c | e | a", Screen(host));
    });

    [Fact]
    public void An_empty_center_shows_the_content_and_takes_the_first_pane() => Wpf.Run(window =>
    {
        var host = ShowCenter(window);
        var content = (FrameworkElement)host.Area!.Center!;
        host.Close(Pane(host, "m"));
        Wpf.Settle();
        Assert.True(content.IsVisible);
        DropOn(host, "d", content, DockMarkerKind.Tab);
        Assert.Equal("Left: a* b | c; Bottom: e; Center: d", Screen(host));
        Assert.False(content.IsVisible);
        // The closed one still has its place.
        host.Show(Pane(host, "m"));
        Assert.Equal("Left: a* b | c; Bottom: e; Center: m | d", Screen(host));
    });

    [Fact]
    public void A_layout_from_before_the_center_had_panes_still_loads() => Wpf.Run(window =>
    {
        var json = Show(window).SaveLayout();
        Assert.DoesNotContain("center", json);
        var host = ShowCenter(window);
        host.Dock(Pane(host, "m"), DockSide.Left);
        host.LoadLayout(json);
        Assert.Equal(Start + "; Center: m", Screen(host));
    });

    [Fact]
    public void A_pane_dropped_anywhere_on_another_becomes_a_tab_in_front() => Wpf.Run(window =>
    {
        var host = Show(window);
        DockHover? Drag(string id, Point to)
        {
            var group = host.GroupOf(Pane(host, id))!;
            var drag = new DockDrag(host, group, [Pane(host, id)], At(group, 0.1, 0.02));
            drag.Move(to);
            drag.Drop();
            Wpf.Settle();
            return drag.Hover;
        }
        DockGroup Group(string id) => host.GroupOf(Pane(host, id))!;

        // Near a corner, far from every marker. The whole pane lights up.
        var (corner, target) = (At(Group("c"), 0.9, 0.95), new Size(Group("c").ActualWidth, Group("c").ActualHeight));
        var hover = Drag("d", corner)!;
        Assert.Equal(DockMarkerKind.Tab, hover.Hints.Single(h => h.IsHot).Kind);
        Assert.Equal(target.Width, hover.Preview!.Value.Width, 0.5);
        Assert.Equal(target.Height, hover.Preview.Value.Height, 0.5);
        Assert.Equal("Left: a* b | c d*; Bottom: e", Screen(host));

        // The center takes no panes, and neither does the group that the pane is in.
        Assert.Null(Drag("e", At((FrameworkElement)host.Area!.Center!, 0.3, 0.3))!.Drop);
        Assert.Equal("Left: a* b | c d*; Window: e", Screen(host));
        host.Dock(Pane(host, "e"));
        Assert.Null(Drag("d", At(Group("d"), 0.9, 0.95))!.Drop);
        Assert.Equal("Left: a* b | c; Bottom: e; Window: d", Screen(host));

        // The same in a window.
        host.Float(Pane(host, "d"), new Rect(-9000, 100, 300, 300));
        Wpf.Settle();
        Drag("c", At(Group("d"), 0.9, 0.9));
        Assert.Equal("Left: a* b; Bottom: e; Window: d c*", Screen(host));
    });

    [Fact]
    public void Dragging_over_tabs_orders_them_and_elsewhere_floats() => Wpf.Run(window =>
    {
        var host = Show(window);
        var group = host.GroupOf(Pane(host, "a"))!;
        var tabs = group.Tabs.ToList();
        var drag = new DockDrag(host, group, [Pane(host, "a")], At(tabs[0], 0.5, 0.5));
        drag.Move(At(tabs[1], 0.9, 0.5));
        drag.Drop();
        Assert.Equal("Left: b a* | c; Right: d; Bottom: e", Screen(host));

        // Cancelling leaves everything, and so does a drop on the own header.
        drag = new DockDrag(host, group, [Pane(host, "a")], At(tabs[0], 0.5, 0.5));
        drag.Move(At(host, 0.5, 0.3));
        Assert.NotNull(drag.Hover);
        drag.Cancel();
        Assert.Equal("Left: b a* | c; Right: d; Bottom: e", Screen(host));

        var alone = host.GroupOf(Pane(host, "d"))!;
        drag = new DockDrag(host, alone, [Pane(host, "d")], At(alone, 0.1, 0.02));
        drag.Move(At(alone, 0.2, 0.02));
        drag.Drop();
        Assert.Equal("Left: b a* | c; Right: d; Bottom: e", Screen(host));

        Pane(host, "d").CanFloat = false;
        drag = new DockDrag(host, alone, [Pane(host, "d")], At(alone, 0.1, 0.02));
        drag.Move(new Point(-5000, 50));
        Assert.Null(drag.Hover);
        drag.Drop();
        Assert.Empty(host.Windows);

        // The free part of the header takes the whole group along.
        drag = new DockDrag(host, group, group.Panes, At(group, 0.6, 0.02));
        drag.Move(new Point(-5000, 50));
        drag.Drop();
        Wpf.Settle();
        Assert.Equal("Left: c; Right: d; Bottom: e; Window: b a*", Screen(host));

        // The window follows the mouse, and docks as a whole.
        var floating = host.Windows.Values.Single();
        var (left, top) = (floating.Left, floating.Top);
        drag = new DockDrag(host, floating.Group, floating.Group.Panes, At(floating, 0.6, 0.02));
        drag.Move(At(floating, 0.6, 0.02) + new Vector(30, 0));
        Assert.True(floating.Left > left);
        drag.Cancel();
        Assert.Equal(left, floating.Left, 0.5);
        Assert.Equal(top, floating.Top, 0.5);
        drag = new DockDrag(host, floating.Group, floating.Group.Panes, At(floating, 0.6, 0.02));
        drag.Move(At(host, 0.5, 0.3));
        var marker = drag.Hover!.Hints.Single(h => h.Kind == DockMarkerKind.Right).Place;
        drag.Move(host.PointToScreen(marker.TopLeft + (Vector)marker.Size / 2));
        drag.Drop();
        Wpf.Settle();
        Assert.Equal("Left: c; Right: d | b a*; Bottom: e", Screen(host));
    });

    [Fact]
    public void The_mouse_drags_a_tab_or_the_header_after_a_few_pixels() => Wpf.Run(window =>
    {
        var host = Show(window);
        host.FitToScreen = _ => Away;
        var group = host.GroupOf(Pane(host, "a"))!;
        // The start of a drag moves the mouse capture here, and that reports where the real mouse is. So everything until the drop is one step.
        void Drag(FrameworkElement from, Point to)
        {
            var start = from.TranslatePoint(new Point(from.ActualWidth / 2, from.ActualHeight / 2), group);
            Assert.False(group.Press(from, start, 1));
            Assert.False(group.Drag(start + new Vector(1, 1), true));
            Assert.True(group.Drag(start + new Vector(20, 0), true));
            Assert.True(group.IsMouseCaptured);
            Assert.True(group.Drag(host.TranslatePoint(to, group), true));
            Assert.True(group.Release());
            Assert.False(group.IsMouseCaptured);
            Wpf.Settle();
        }
        Drag(group.Tabs.Last(), new Point(host.ActualWidth / 2, 12 + 18));
        Assert.Equal("Left: a | c; Right: d; Top: b; Bottom: e", Screen(host));
        Drag(group.Header!, new Point(host.ActualWidth - 12 - 18, host.ActualHeight / 2));
        Assert.Equal("Left: c; Right: d | a; Top: b; Bottom: e", Screen(host));

        // Two clicks on a tab float the pane, and dock it again. A press on a button or in the pane drags nothing.
        group = host.GroupOf(Pane(host, "a"))!;
        Assert.True(group.Press(group.Tabs.Single(), default, 2));
        Wpf.Settle();
        Assert.Equal("Left: c; Right: d; Top: b; Bottom: e; Window: a", Screen(host));
        group = host.GroupOf(Pane(host, "a"))!;
        Assert.True(group.Press(group.Tabs.Single(), default, 2));
        Wpf.Settle();
        Assert.Equal("Left: c; Right: d | a; Top: b; Bottom: e", Screen(host));
        group = host.GroupOf(Pane(host, "a"))!;
        foreach (var other in new DependencyObject[] { Wpf.Descendants(group).OfType<Button>().First(), (DependencyObject)Pane(host, "a").Content })
        {
            Assert.False(group.Press(other, default, 2));
            Assert.False(group.Drag(new Point(50, 50), true));
        }
    });

    private static void Click(ItemsControl menu, params string[] path)
    {
        var item = menu.Items.OfType<MenuItem>().Single(i => ((string)i.Header).Replace("_", "") == path[0]);
        Assert.True(item.IsEnabled);
        if (path.Length > 1) Click(item, path[1..]);
        else item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
    }

    [Fact]
    public void The_menu_does_what_the_mouse_does() => Wpf.Run(window =>
    {
        var host = Show(window);
        host.FitToScreen = _ => Away;
        void Check(string id, string expected, params string[] path)
        {
            Click(host.MakeMenu(Pane(host, id)), path);
            Wpf.Settle();
            Assert.Equal(expected, Screen(host));
        }
        Check("b", "Left: b* a | c; Right: d; Bottom: e", "Tab earlier");
        Check("b", "Left: a b* | c; Right: d; Bottom: e", "Tab later");
        Check("b", "Left: a | b | c; Right: d; Bottom: e", "Move down");
        Check("b", "Left: b | a | c; Right: d; Bottom: e", "Move up");
        Check("b", "Left: a | c; Right: d; Top: b; Bottom: e", "Move to", "Top");
        Check("b", "Left: a | c; Right: d b*; Bottom: e", "Tab with", "Delta");
        Check("b", "Left: a | c; Right: d; Bottom: e; Window: b", "Float");
        Check("b", "Left: a | c; Right: d b*; Bottom: e", "Dock");
        Check("b", "Left: a | c; Bottom: e; Right edge: d b", "Collapse to the edge");
        Check("b", "Left: a | c; Right: d b*; Bottom: e", "Keep open");
        Check("b", "Left: a | c; Right: d; Bottom: e", "Close");
        var pane = Pane(host, "a");
        (pane.CanClose, pane.CanFloat, pane.CanCollapse) = (false, false, false);
        Assert.Equal(["Move up", "Float", "Collapse to the edge", "Close"], host.MakeMenu(pane).Items.OfType<MenuItem>().Where(i => !i.IsEnabled).Select(i => ((string)i.Header).Replace("_", "")));
    });

    [Fact]
    public void Keys_reach_every_pane() => Wpf.Run(window =>
    {
        var host = Show(window);
        // Focus needs an active window, so this follows the group that hears of it.
        void Enter(string id) => ((UIElement)Pane(host, id).Content).RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, null, (IInputElement)Pane(host, id).Content) { RoutedEvent = Keyboard.GotKeyboardFocusEvent });
        Assert.False(host.HandleKey(Key.Left, ModifierKeys.Alt | ModifierKeys.Shift));
        Enter("a");
        Assert.Same(Pane(host, "a"), host.ActiveGroup!.SelectedPane);
        Assert.True(host.HandleKey(Key.Right, ModifierKeys.Alt | ModifierKeys.Shift));
        Assert.Equal("Left: b | c; Right: d | a; Bottom: e", Screen(host));
        Enter("a");
        Assert.True(host.HandleKey(Key.Escape, ModifierKeys.Shift));
        Assert.Equal("Left: b | c; Right: d; Bottom: e", Screen(host));
        Assert.False(host.HandleKey(Key.Escape, ModifierKeys.None));
        host.Collapse(Pane(host, "e"));
        host.Show(Pane(host, "e"));
        Assert.NotNull(host.OpenFlyout);
        Assert.True(host.HandleKey(Key.Escape, ModifierKeys.None));
        Assert.Null(host.OpenFlyout);
    });

    [Fact]
    public void F6_goes_round_the_center_the_panes_and_the_edges() => Wpf.Run(window =>
    {
        var host = Show(window);
        host.Collapse(Pane(host, "e"));
        Wpf.Settle();
        ((UIElement)host.Content).Focus();
        // The logical focus of the window is there also while another app is in front.
        List<string> seen = [];
        for (var i = 0; i < 5; i++)
        {
            Assert.True(host.HandleKey(Key.F6, ModifierKeys.None));
            Wpf.Settle();
            seen.Add(FocusManager.GetFocusedElement(window) switch { TextBox box => box.Text, DockEdgeTab tab => tab.Pane.Id + " edge", var other => $"{other}" });
        }
        if (Keyboard.FocusedElement is null) return; // nothing has the keyboard on a machine without a desktop
        Assert.Equal(["a", "c", "d", "e edge", "center"], seen);
    });

    [Fact]
    public void A_floating_pane_keeps_its_data_its_theme_and_the_commands_around_the_host() => Wpf.Run(window =>
    {
        var host = Show(window);
        host.DataContext = "shared";
        var pane = Pane(host, "a");
        var text = new TextBlock();
        text.SetBinding(TextBlock.TextProperty, new Binding());
        text.SetResourceReference(TextBlock.ForegroundProperty, "Ui.Brush.Text");
        pane.Content = text;
        host.Float(pane, Away);
        Wpf.Settle();
        var floating = host.Windows.Values.Single();
        Assert.Equal("shared", text.Text);
        Assert.Same(floating, PresentationSource.FromVisual(text)!.RootVisual);
        Assert.Equal((window, "Alpha"), (floating.Owner, floating.Title));
        ThemeManager.Apply(window, ThemeManager.Paper);
        Wpf.Settle();
        static Color Of(object brush) => ((SolidColorBrush)brush).Color;
        Assert.Equal(Of(window.FindResource("Ui.Brush.Text")), Of(text.Foreground));
        Assert.Equal(Of(window.FindResource("Ui.Brush.Surface")), Of(floating.Background));

        var ran = 0;
        window.CommandBindings.Add(new CommandBinding(ApplicationCommands.Save, (_, _) => ran++));
        ApplicationCommands.Save.Execute(null, text);
        Assert.Equal(1, ran);
    });

    [Fact]
    public void A_command_from_the_focused_element_of_a_floating_pane_ends_at_the_window_of_the_app() => Wpf.Run(window =>
    {
        var host = Show(window);
        var pane = Pane(host, "a");
        var box = (TextBox)pane.Content;
        host.Float(pane, Away);
        Wpf.Settle();
        FocusManager.SetFocusedElement(FocusManager.GetFocusScope(box), box);
        Assert.Same(box, FocusManager.GetFocusedElement(window));
        // Otherwise the next lines overflow the stack, which ends the test run.
        Assert.False(FocusManager.GetIsFocusScope(host.Windows.Values.Single()));

        var command = new RoutedCommand();
        Assert.False(command.CanExecute(null, box));
        window.CommandBindings.Add(new CommandBinding(command, (_, _) => { }));
        Assert.True(command.CanExecute(null, box));
    });

    [Fact]
    public void Windows_go_with_the_host_and_stay_in_the_layout() => Wpf.Run(window =>
    {
        var owner = new Window { Left = -10000, ShowActivated = false, ShowInTaskbar = false };
        ThemeManager.Apply(owner, ThemeManager.ModernDark);
        var host = Make();
        host.Float(Pane(host, "a"), Away);
        Assert.Empty(host.Windows);
        owner.Content = host;
        owner.Show();
        Wpf.Settle();
        var first = host.Windows.Values.Single();
        // As on a page that is not in front.
        host.Visibility = Visibility.Collapsed;
        Wpf.Settle();
        Assert.False(first.IsLoaded);
        Assert.Empty(host.Windows);
        host.Visibility = Visibility.Visible;
        Wpf.Settle();
        host.Windows.Values.Single().Left = -8000;
        Wpf.Settle();
        owner.Close();
        Wpf.Settle();
        Assert.Empty(host.Windows);
        var saved = JsonNode.Parse(host.SaveLayout())!["floating"]![0]!;
        Assert.Equal(("a", -8000.0), ((string?)saved["panes"]![0], (double)saved["x"]!));
        Assert.True(Pane(host, "a").IsOpen);
    });

    [Fact]
    public void Panes_from_xaml_have_names_and_ids() => Wpf.Run(window =>
    {
        var root = (Grid)XamlReader.Parse("""
            <Grid xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" xmlns:ui="urn:uilibrary:wpf">
              <ui:UiDockHost>
                <ui:UiDockHost.Panes>
                  <ui:UiDockPane PaneId="list" Title="List" DefaultSide="Right" DefaultSize="222"><TextBlock Text="{Binding Text, ElementName=Middle}" /></ui:UiDockPane>
                  <ui:UiDockPane x:Name="Closed" Title="Closed" IsOpen="False" />
                </ui:UiDockHost.Panes>
                <TextBox x:Name="Middle" Text="from the center" />
              </ui:UiDockHost>
            </Grid>
            """);
        window.Content = root;
        Wpf.Settle();
        var host = (UiDockHost)root.Children[0];
        Assert.Equal("Right: list", Screen(host));
        Assert.Equal(222, host.Area![DockSide.Right]!.ActualWidth);
        Assert.Equal("from the center", ((TextBlock)Pane(host, "list").Content).Text);
        host.Show(Pane(host, "Closed"));
        Assert.Equal("Left: Closed; Right: list", Screen(host));
        host.ResetLayout();
        Assert.Equal("Right: list", Screen(host));
    });

    [Fact]
    public void Screen_readers_find_what_is_in_a_pane() => Wpf.Run(window =>
    {
        var host = Show(window);
        static IEnumerable<AutomationPeer> All(AutomationPeer peer) => (peer.GetChildren() ?? []).SelectMany(p => All(p).Prepend(p));
        var peers = All(UIElementAutomationPeer.CreatePeerForElement(window)).ToList();
        Assert.Contains(peers, p => p.GetAutomationControlType() == AutomationControlType.TabItem && p.GetName() == "Beta");
        Assert.Contains(peers, p => p is TextBoxAutomationPeer { Owner: TextBox { Text: "a" } });
        Assert.Contains(peers, p => p.GetAutomationControlType() == AutomationControlType.Button && p.GetName() == "Pane menu");
    });

    [Fact]
    public void A_new_template_gets_the_same_panes() => Wpf.Run(window =>
    {
        var host = Show(window);
        host.Collapse(Pane(host, "e"));
        host.Show(Pane(host, "e"));
        var template = host.Template;
        host.Template = null;
        Wpf.Settle();
        host.Template = template;
        Wpf.Settle();
        Assert.Equal("Left: a* b | c; Right: d; Bottom edge: e", Screen(host));
    });
}
