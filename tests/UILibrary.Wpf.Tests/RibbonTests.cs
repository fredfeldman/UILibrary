using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Ribbon;

namespace UILibrary.Wpf.Tests;

public class RibbonTests
{
    private static T With<T>(T control, RibbonSize size, string? glyph = Glyphs.Save, string? keys = null) where T : DependencyObject
    {
        UiRibbon.SetSize(control, size);
        UiIcon.SetGlyph(control, glyph);
        UiRibbon.SetKeyTip(control, keys);
        return control;
    }

    private static UiRibbonGroup Group(string name, params UIElement[] items)
    {
        var group = new UiRibbonGroup { Header = name };
        foreach (var item in items) group.Items.Add(item);
        return group;
    }

    private static UiRibbonTab Tab(string name, params UiRibbonGroup[] groups)
    {
        var tab = new UiRibbonTab { Header = name };
        foreach (var group in groups) tab.Groups.Add(group);
        return tab;
    }

    private static UiRibbonGroup Buttons(string name) => Group(name,
        With(new Button { Content = "First one" }, RibbonSize.Large), With(new Button { Content = "Second" }, RibbonSize.Small),
        With(new Button { Content = "Third" }, RibbonSize.Small), With(new Button { Content = "Fourth" }, RibbonSize.Small),
        With(new Button { Content = "Fifth" }, RibbonSize.Large), With(new Button { Content = "Sixth" }, RibbonSize.Large),
        With(new Button { Content = "Seventh" }, RibbonSize.Small), With(new Button { Content = "Eighth" }, RibbonSize.Small), With(new Button { Content = "Ninth" }, RibbonSize.Small));

    private static (UiRibbon Ribbon, TextBox Work) Show(Window window, params UiRibbonTab[] tabs)
    {
        var ribbon = new UiRibbon();
        foreach (var tab in tabs) ribbon.Items.Add(tab);
        DockPanel.SetDock(ribbon, Dock.Top);
        var work = new TextBox { Text = "Some work" };
        window.Content = new DockPanel { Children = { ribbon, work } };
        Wpf.Settle();
        return (ribbon, work);
    }

    private static void Click(Button button) => ((IInvokeProvider)new ButtonAutomationPeer(button)).Invoke();

    private static KeyEventArgs Key(UIElement target, Key key, RoutedEvent? routed = null)
    {
        var e = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(target)!, 0, key) { RoutedEvent = routed ?? Keyboard.PreviewKeyDownEvent };
        target.RaiseEvent(e);
        return e;
    }

    private static FrameworkElement Tip(UiRibbon ribbon, string keys) => ribbon.KeyTips.Shown.Single(t => t.Keys == keys).Target;

    [Fact]
    public void Groups_shrink_from_the_right_and_grow_back() => Wpf.Run(window =>
    {
        window.Width = 1300;
        UiRibbonGroup[] groups = [Buttons("One"), Buttons("Two"), Buttons("Three")];
        var (ribbon, _) = Show(window, Tab("Home", groups));
        ribbon.HorizontalAlignment = HorizontalAlignment.Left;
        Assert.All(groups, g => Assert.Equal(RibbonLevel.Full, g.Level));
        var seen = new List<string>();
        for (var width = 1200; width >= 220; width -= 10)
        {
            ribbon.Width = width;
            ribbon.UpdateLayout();
            Assert.True(groups.Sum(g => g.ActualWidth) <= width, $"Too wide at {width}");
            Assert.True(groups[0].Level <= groups[1].Level && groups[1].Level <= groups[2].Level);
            seen.Add(string.Concat(groups.Select(g => (int)g.Level)));
        }
        Assert.Equal(["000", "001", "011", "111", "112", "122", "222", "223", "233", "333"], seen.Distinct());
        var narrow = seen.AsEnumerable().Reverse().ToList();
        for (var i = 0; i < narrow.Count; i++)
        {
            ribbon.Width = 220 + 10 * i;
            ribbon.UpdateLayout();
            Assert.Equal(narrow[i], string.Concat(groups.Select(g => (int)g.Level)));
        }
    });

    [Fact]
    public void Controls_take_the_size_of_the_room_there_is() => Wpf.Run(window =>
    {
        var group = Buttons("One");
        var (ribbon, _) = Show(window, Tab("Home", group, Buttons("Two")));
        var (large, small) = ((Button)group.Items[0], (Button)group.Items[1]);
        Assert.Equal((RibbonSize.Large, RibbonSize.Small), (UiRibbon.GetShownSize(large), UiRibbon.GetShownSize(small)));
        Assert.True(large.ActualHeight > 70 && small.ActualHeight < 27);
        while (group.Level != RibbonLevel.Compact) { ribbon.Width = ribbon.ActualWidth - 20; ribbon.UpdateLayout(); }
        Assert.Equal((RibbonSize.Small, RibbonSize.Small), (UiRibbon.GetShownSize(large), UiRibbon.GetShownSize(small)));
        while (group.Level != RibbonLevel.Icons) { ribbon.Width = ribbon.ActualWidth - 20; ribbon.UpdateLayout(); }
        Assert.Equal((RibbonSize.Icon, RibbonSize.Icon), (UiRibbon.GetShownSize(large), UiRibbon.GetShownSize(small)));
        Assert.Equal("Second", small.ToolTip);
        Assert.True(small.ActualWidth < 40);
    });

    [Fact]
    public void Changed_content_is_measured_again() => Wpf.Run(window =>
    {
        var (first, second) = (Buttons("One"), Buttons("Two"));
        var (ribbon, _) = Show(window, Tab("Home", first, second));
        ribbon.Width = first.ActualWidth + second.ActualWidth + 6;
        Wpf.Settle();
        Assert.Equal(RibbonLevel.Full, second.Level);
        ((Button)first.Items[1]).Content = "A much longer text than before";
        Wpf.Settle();
        Assert.True(first.ActualWidth + second.ActualWidth <= ribbon.ActualWidth);
        Assert.NotEqual(RibbonLevel.Full, second.Level);
        first.Items.RemoveAt(1);
        Wpf.Settle();
        Assert.Equal(RibbonLevel.Full, second.Level);
        UiRibbon.SetSize((Button)second.Items[1], RibbonSize.Large);
        Wpf.Settle();
        Assert.True(first.ActualWidth + second.ActualWidth <= ribbon.ActualWidth);
    });

    [Fact]
    public void A_collapsed_group_opens_with_everything_in_it() => Wpf.Run(window =>
    {
        var (one, two) = (Buttons("One"), Buttons("Two"));
        var clicks = 0;
        ((Button)two.Items[0]).Click += (_, _) => clicks++;
        var (ribbon, _) = Show(window, Tab("Home", one, two));
        two.IsDropDownOpen = true;
        Assert.False(two.IsDropDownOpen); // there is nothing to open while it shows everything
        ribbon.Width = 140;
        Wpf.Settle();
        Assert.True(one.IsCollapsed && two.IsCollapsed);
        one.IsDropDownOpen = true;
        two.IsDropDownOpen = true;
        Wpf.Settle();
        Assert.False(one.IsDropDownOpen); // one at a time
        var large = (Button)two.Items[0];
        Assert.True(large.IsVisible);
        Assert.Equal(RibbonSize.Large, UiRibbon.GetShownSize(large));
        Click(large);
        Wpf.Settle();
        Assert.Equal(1, clicks);
        Assert.False(two.IsDropDownOpen);
        two.IsDropDownOpen = true;
        ribbon.Width = 900;
        Wpf.Settle();
        Assert.False(two.IsDropDownOpen || two.IsCollapsed);
        Assert.True(large.IsVisible);
    });

    [Fact]
    public void A_minimized_ribbon_opens_over_the_window() => Wpf.Run(window =>
    {
        var button = With(new Button { Content = "Do" }, RibbonSize.Large);
        var (ribbon, _) = Show(window, Tab("Home", Group("One", button)), Tab("View", Buttons("Two")));
        var full = ribbon.ActualHeight;
        UiRibbon.ToggleMinimizedCommand.Execute(null, ribbon);
        Wpf.Settle();
        Assert.True(ribbon.IsMinimized && ribbon.ActualHeight < full - 90);
        Assert.False(button.IsVisible);
        var home = (UiRibbonTab)ribbon.Items[0];
        ribbon.OnTabClicked(home, 1);
        Wpf.Settle();
        Assert.True(ribbon.IsDropDownOpen && button.IsVisible);
        ribbon.OnTabClicked((UiRibbonTab)ribbon.Items[1], 1);
        Wpf.Settle();
        Assert.True(ribbon.IsDropDownOpen);
        ribbon.OnTabClicked((UiRibbonTab)ribbon.Items[1], 1);
        Assert.False(ribbon.IsDropDownOpen);
        ribbon.OnTabClicked(home, 1);
        Wpf.Settle();
        Click(button);
        Wpf.Settle();
        Assert.False(ribbon.IsDropDownOpen);
        ribbon.OnTabClicked(home, 2);
        Wpf.Settle();
        Assert.False(ribbon.IsMinimized || ribbon.IsDropDownOpen);
        Assert.True(button.IsVisible);
        ribbon.IsDropDownOpen = true;
        Assert.False(ribbon.IsDropDownOpen);
    });

    [Fact]
    public void Letters_choose_a_tab_and_then_a_control() => Wpf.Run(window =>
    {
        var done = new List<string>();
        var save = With(new Button { Content = "Save" }, RibbonSize.Small);
        var sort = With(new Button { Content = "Sort" }, RibbonSize.Small, keys: "XS");
        var other = With(new Button { Content = "Other" }, RibbonSize.Small, keys: "XO");
        var off = With(new Button { Content = "Off", IsEnabled = false }, RibbonSize.Small);
        var grid = With(new ToggleButton { Content = "Grid" }, RibbonSize.Small);
        var paper = new ComboBox { Items = { "A3" } };
        AutomationProperties.SetName(paper, "Paper");
        foreach (var button in new[] { save, sort, other }) button.Click += (s, _) => done.Add((string)((Button)s).Content);
        grid.Checked += (_, _) => done.Add("Grid");
        var quick = With(new Button { Content = "Undo" }, RibbonSize.Small, keys: "1");
        quick.Click += (_, _) => done.Add("Undo");
        var (ribbon, work) = Show(window, Tab("Home", Buttons("One")), Tab("View", Group("Two", save, sort, other, off, grid, new StackPanel { Children = { paper } })));
        ribbon.QuickAccess.Add(quick);
        Wpf.Settle();
        Assert.False(Key(work, System.Windows.Input.Key.S).Handled);

        void Open()
        {
            Wpf.Settle(); // the command before has finished
            Assert.True(Key(work, System.Windows.Input.Key.F10).Handled);
            Assert.Equal(["1", "H", "V"], ribbon.KeyTips.Shown.Select(t => t.Keys).Order());
            Assert.True(Key(work, System.Windows.Input.Key.V).Handled);
            Wpf.Settle();
            Assert.Equal(1, ribbon.SelectedIndex);
        }

        Open();
        Assert.Equal(["G", "P", "S", "XO", "XS"], ribbon.KeyTips.Shown.Select(t => t.Keys).Order());
        Assert.Same(paper, Tip(ribbon, "P"));
        Key(work, System.Windows.Input.Key.Q); // nothing has it
        Assert.True(ribbon.KeyTips.IsOn);
        Key(work, System.Windows.Input.Key.X);
        Assert.Equal(["XO", "XS"], ribbon.KeyTips.Shown.Select(t => t.Keys).Order());
        Key(work, System.Windows.Input.Key.S);
        Assert.False(ribbon.KeyTips.IsOn);
        Assert.Equal(["Sort"], done);
        Open();
        Key(work, System.Windows.Input.Key.G);
        Assert.True(grid.IsChecked);
        Wpf.Settle();
        Key(work, System.Windows.Input.Key.F10);
        Key(work, System.Windows.Input.Key.D1);
        Assert.Equal(["Sort", "Grid", "Undo"], done);
        Open();
        Key(work, System.Windows.Input.Key.Escape);
        Assert.Equal(3, ribbon.KeyTips.Shown.Count());
        Key(work, System.Windows.Input.Key.Escape);
        Assert.False(ribbon.KeyTips.IsOn);
    });

    [Fact]
    public void Alt_alone_shows_the_letters_and_Alt_with_a_letter_does_not() => Wpf.Run(window =>
    {
        var (ribbon, work) = Show(window, Tab("Home", Buttons("One")));
        Key(work, System.Windows.Input.Key.LeftAlt);
        Assert.True(Key(work, System.Windows.Input.Key.LeftAlt, Keyboard.PreviewKeyUpEvent).Handled);
        Assert.True(ribbon.KeyTips.IsOn);
        Key(work, System.Windows.Input.Key.LeftAlt);
        Key(work, System.Windows.Input.Key.LeftAlt, Keyboard.PreviewKeyUpEvent);
        Assert.False(ribbon.KeyTips.IsOn);
        Key(work, System.Windows.Input.Key.LeftAlt);
        Key(work, System.Windows.Input.Key.F);
        Assert.False(Key(work, System.Windows.Input.Key.LeftAlt, Keyboard.PreviewKeyUpEvent).Handled);
        Assert.False(ribbon.KeyTips.IsOn);
        ribbon.Visibility = Visibility.Collapsed;
        Assert.False(Key(work, System.Windows.Input.Key.F10).Handled);
    });

    [Fact]
    public void Letters_open_a_collapsed_group_and_a_minimized_tab() => Wpf.Run(window =>
    {
        var button = With(new Button { Content = "Do" }, RibbonSize.Large);
        var done = 0;
        button.Click += (_, _) => done++;
        var two = Buttons("Two");
        two.Items.Add(button);
        UiRibbon.SetKeyTip(button, "D");
        var (ribbon, work) = Show(window, Tab("Home", Buttons("One"), two));
        ribbon.Width = 150;
        ribbon.IsMinimized = true;
        Wpf.Settle();
        Key(work, System.Windows.Input.Key.F10);
        Key(work, System.Windows.Input.Key.H);
        Wpf.Settle();
        Assert.True(ribbon.IsDropDownOpen);
        var group = (UiRibbonGroup)Tip(ribbon, "T");
        Assert.True(group.IsCollapsed);
        Key(work, System.Windows.Input.Key.T);
        Wpf.Settle();
        Assert.True(group.IsDropDownOpen);
        Assert.Same(button, Tip(ribbon, "D"));
        Key(work, System.Windows.Input.Key.D);
        Wpf.Settle();
        Assert.Equal(1, done);
        Assert.False(group.IsDropDownOpen || ribbon.IsDropDownOpen || ribbon.KeyTips.IsOn);
    });

    [Fact]
    public void Commands_go_to_what_has_the_focus_in_the_window() => Wpf.Run(window =>
    {
        var delete = With(new Button { Content = "Select all", Command = ApplicationCommands.SelectAll }, RibbonSize.Large);
        var (_, work) = Show(window, Tab("Home", Group("Edit", delete)));
        FocusManager.SetFocusedElement(window, work);
        CommandManager.InvalidateRequerySuggested();
        Wpf.Settle();
        Assert.True(delete.IsEnabled);
        Click(delete);
        Wpf.Settle();
        Assert.Equal("Some work", work.SelectedText);
    });

    [Fact]
    public void A_hidden_tab_does_not_stay_selected() => Wpf.Run(window =>
    {
        var (ribbon, _) = Show(window, Tab("Home", Buttons("One")), Tab("Wire", Buttons("Two")));
        var wire = (UiRibbonTab)ribbon.Items[1];
        ribbon.SelectedIndex = 1;
        wire.Visibility = Visibility.Collapsed;
        Assert.Equal(0, ribbon.SelectedIndex);
        wire.Visibility = Visibility.Visible;
        Assert.Equal(0, ribbon.SelectedIndex);

        var first = Tab("Hidden", Buttons("One"));
        first.Visibility = Visibility.Collapsed;
        (ribbon, _) = Show(window, first, Tab("Home", Buttons("Two")));
        Assert.Equal(1, ribbon.SelectedIndex);
    });

    [Fact]
    public void A_style_of_the_app_and_other_controls_are_kept() => Wpf.Run(window =>
    {
        var style = new Style(typeof(Button));
        var (own, check, paper) = (new Button { Content = "Own", Style = style }, new CheckBox { Content = "Frame" }, new ComboBox { Items = { "A3" }, SelectedIndex = 0 });
        var labelled = new TextBox();
        Field.SetLabel(labelled, "Scale");
        Show(window, Tab("Home", Group("One", own, check, paper, labelled)));
        Assert.Same(style, own.Style);
        Assert.Equal(DependencyProperty.UnsetValue, check.ReadLocalValue(FrameworkElement.StyleProperty));
        Assert.True(paper.ActualHeight is > 18 and <= 26, $"The field is {paper.ActualHeight} high");
        Assert.True(labelled.ActualHeight is > 30 and <= 78, $"The labelled field is {labelled.ActualHeight} high");
    });

    [Fact]
    public void Bindings_reach_the_view_model_and_other_elements() => Wpf.Run(window =>
    {
        window.DataContext = "From the view model";
        var ribbon = (DockPanel)System.Windows.Markup.XamlReader.Parse("""
            <DockPanel xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" xmlns:ui="urn:uilibrary:wpf">
              <ui:UiRibbon DockPanel.Dock="Top">
                <ui:UiRibbon.QuickAccess><Button Content="{Binding}" /></ui:UiRibbon.QuickAccess>
                <ui:UiRibbon.TabRowContent><TextBlock Text="{Binding Text, ElementName=Work}" /></ui:UiRibbon.TabRowContent>
                <ui:UiRibbonTab Header="Home">
                  <ui:UiRibbonGroup Header="One">
                    <Button Content="{Binding}" />
                    <Button Content="{Binding Text, ElementName=Work}" />
                    <ui:UiMenuButton Content="Menu"><ui:UiMenuButton.Menu><ContextMenu><MenuItem Header="{Binding}" /></ContextMenu></ui:UiMenuButton.Menu></ui:UiMenuButton>
                  </ui:UiRibbonGroup>
                </ui:UiRibbonTab>
              </ui:UiRibbon>
              <TextBox x:Name="Work" Text="From the box" />
            </DockPanel>
            """);
        window.Content = ribbon;
        Wpf.Settle();
        var control = (UiRibbon)ribbon.Children[0];
        var items = ((UiRibbonTab)control.Items[0]).Groups[0].Items;
        Assert.Equal("From the view model", ((Button)control.QuickAccess[0]).Content);
        Assert.Equal("From the box", ((TextBlock)control.TabRowContent!).Text);
        Assert.Equal("From the view model", ((Button)items[0]).Content);
        Assert.Equal("From the box", ((Button)items[1]).Content);
        var menu = (UiMenuButton)items[2];
        menu.OpenMenu();
        Wpf.Settle();
        Assert.Equal("From the view model", ((MenuItem)menu.Menu!.Items[0]).Header);
        menu.Menu.IsOpen = false;
    });

    [Fact]
    public void A_menu_button_opens_its_menu_and_a_split_one_does_its_own() => Wpf.Run(window =>
    {
        var clicks = 0;
        var button = new UiMenuButton { Content = "Export", Menu = new ContextMenu { Items = { new MenuItem { Header = "Excel" } } } };
        button.Click += (_, _) => clicks++;
        window.Content = button;
        Wpf.Settle();
        Click(button);
        Wpf.Settle();
        Assert.True(button.Menu.IsOpen);
        var peer = (IExpandCollapseProvider)UIElementAutomationPeer.CreatePeerForElement(button).GetPattern(PatternInterface.ExpandCollapse);
        Assert.Equal(ExpandCollapseState.Expanded, peer.ExpandCollapseState);
        peer.Collapse();
        Wpf.Settle();
        Assert.False(button.Menu.IsOpen);
        button.IsSplit = true;
        Click(button);
        Wpf.Settle();
        Assert.False(button.Menu.IsOpen);
        Assert.Equal(2, clicks);
        Assert.True(Key(button, System.Windows.Input.Key.Down, Keyboard.KeyDownEvent).Handled);
        Assert.True(button.Menu.IsOpen);
        button.Menu.IsOpen = false;
        button.Menu = null;
        button.OpenMenu(); // nothing to open
    });

    [Fact]
    public void Menu_items_send_their_commands_to_the_window() => Wpf.Run(window =>
    {
        var command = new RoutedCommand();
        var ran = 0;
        window.CommandBindings.Add(new CommandBinding(command, (_, _) => ran++));
        var item = new MenuItem { Header = "Excel", Command = command };
        var button = new UiMenuButton { Content = "Export", Menu = new ContextMenu { Items = { item } } };
        Show(window, Tab("Home", Group("One", button)));
        button.OpenMenu();
        Wpf.Settle();
        Assert.True(item.IsEnabled);
        ((IInvokeProvider)new MenuItemAutomationPeer(item)).Invoke();
        Wpf.Settle();
        Assert.Equal(1, ran);
        button.Menu.IsOpen = false;
    });

    [Fact]
    public void Screen_readers_find_every_part() => Wpf.Run(window =>
    {
        var (ribbon, _) = Show(window, Tab("Home", Buttons("Project")));
        ribbon.QuickAccess.Add(new Button { Content = "Undo" });
        ribbon.TabRowContent = new TextBlock { Text = "12 sheets" };
        Wpf.Settle();
        var names = new List<string>();
        void Read(AutomationPeer peer)
        {
            names.Add(peer.GetName());
            foreach (var child in peer.GetChildren() ?? []) Read(child);
        }
        Read(UIElementAutomationPeer.CreatePeerForElement(ribbon));
        foreach (var name in new[] { "Undo", "Home", "Project", "First one", "Fourth", "12 sheets", "Show only the tabs" }) Assert.Contains(name, names);
    });

    [Fact]
    public void The_focus_goes_back_after_a_command_and_with_Escape() => Wpf.Run(window =>
    {
        var button = With(new Button { Content = "Do" }, RibbonSize.Large);
        var (ribbon, work) = Show(window, Tab("Home", Group("One", button)));
        window.Activate();
        Assert.Same(work, Keyboard.Focus(work));
        Keyboard.Focus(button);
        Click(button);
        Wpf.Settle();
        Assert.Same(work, Keyboard.FocusedElement);
        Keyboard.Focus(button);
        Assert.True(Key(button, System.Windows.Input.Key.Escape, Keyboard.KeyDownEvent).Handled);
        Assert.Same(work, Keyboard.FocusedElement);
        Assert.Same(work, FocusManager.GetFocusedElement(window));
    });
}
