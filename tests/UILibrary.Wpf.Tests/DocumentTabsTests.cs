using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Docking;

namespace UILibrary.Wpf.Tests;

public class DocumentTabsTests
{
    private static (UiDocumentTabs Tabs, UiDocumentTab[] All) Show(Window window, params string[] names)
    {
        var all = names.Select(n => new UiDocumentTab { Header = n, Content = new TextBox { Text = n } }).ToArray();
        var tabs = new UiDocumentTabs();
        foreach (var tab in all) tabs.Items.Add(tab);
        window.Content = tabs;
        Wpf.Settle();
        return (tabs, all);
    }

    private static T Part<T>(DependencyObject root, string name) where T : FrameworkElement => Wpf.Descendants(root).OfType<T>().First(e => e.Name == name);

    private static void Middle(UIElement tab, RoutedEvent routed) =>
        tab.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Middle) { RoutedEvent = routed });

    [Fact]
    public void The_button_closes_its_own_tab() => Wpf.Run(window =>
    {
        var (tabs, all) = Show(window, "One", "Two", "Three");
        var closed = new List<object>();
        tabs.TabClosed += (_, e) => closed.Add(e.Item);
        var button = Part<Button>(all[2], "Close");
        Assert.Equal(Visibility.Hidden, button.Visibility); // neither selected nor under the mouse
        UiDocumentTabs.CloseCommand.Execute(null, button);
        Assert.Equal([all[0], all[1]], tabs.Items.Cast<object>());
        Assert.Equal([all[2]], closed);
        Assert.Same(all[0], tabs.SelectedItem);
        Assert.True(Part<Button>(all[0], "Close").IsVisible);
    });

    [Fact]
    public void Ctrl_F4_closes_the_selected_tab_from_its_content() => Wpf.Run(window =>
    {
        var (tabs, all) = Show(window, "One", "Two");
        Assert.Contains(UiDocumentTabs.CloseCommand.InputGestures.OfType<KeyGesture>(), g => g is { Key: Key.F4, Modifiers: ModifierKeys.Control });
        tabs.SelectedIndex = 1;
        Wpf.Settle();
        UiDocumentTabs.CloseCommand.Execute(null, (TextBox)all[1].Content);
        Assert.Equal([all[0]], tabs.Items.Cast<object>());
        UiDocumentTabs.CloseCommand.Execute(null, tabs);
        Assert.Empty(tabs.Items);
        Assert.False(UiDocumentTabs.CloseCommand.CanExecute(null, tabs));
        Assert.True(tabs.CloseAllTabs()); // nothing to ask about
    });

    [Fact]
    public void A_button_of_the_app_follows_the_tabs() => Wpf.Run(window =>
    {
        var tabs = new UiDocumentTabs();
        var button = new Button { Command = UiDocumentTabs.CloseAllCommand, CommandTarget = tabs };
        window.Content = new StackPanel { Children = { button, tabs } };
        Wpf.Settle();
        Assert.False(button.IsEnabled);
        tabs.Items.Add(new UiDocumentTab { Header = "One" });
        Wpf.Settle();
        Assert.Equal(0, tabs.SelectedIndex); // the first document shows
        Assert.True(button.IsEnabled);
        tabs.CloseAllTabs();
        Wpf.Settle();
        Assert.False(button.IsEnabled);
    });

    [Fact]
    public void The_keyboard_goes_to_the_document_that_comes_back() => Wpf.Run(window =>
    {
        var (tabs, all) = Show(window, "One", "Two");
        tabs.SelectedIndex = 1;
        Wpf.Settle();
        window.Activate();
        Assert.True(((TextBox)all[1].Content).Focus());
        UiDocumentTabs.CloseCommand.Execute(null, (TextBox)all[1].Content);
        Wpf.Settle();
        Assert.True(((TextBox)all[0].Content).IsKeyboardFocusWithin);
    });

    [Fact]
    public void The_app_can_keep_a_tab() => Wpf.Run(window =>
    {
        var (tabs, all) = Show(window, "One", "Two", "Three");
        all[1].IsModified = true;
        var asked = new List<object>();
        tabs.TabClosing += (_, e) => { asked.Add(e.Tab.Header); e.Cancel = e.Tab.IsModified; };
        Assert.False(tabs.CloseTab(all[1]));
        Assert.Same(all[1], tabs.SelectedItem); // the one the question is about
        Assert.True(tabs.CloseTab(all[2]));
        asked.Clear();
        Assert.False(tabs.CloseAllTabs());
        Assert.Equal(["One", "Two"], asked);
        Assert.Equal(2, tabs.Items.Count); // none goes when one stays
        all[1].IsModified = false;
        Assert.True(tabs.CloseAllTabs());
        Assert.Empty(tabs.Items);
        Assert.False(tabs.CloseTab(all[1])); // already gone
    });

    [Fact]
    public void The_tab_used_before_comes_back() => Wpf.Run(window =>
    {
        var (tabs, all) = Show(window, "One", "Two", "Three", "Four");
        foreach (var index in new[] { 3, 1, 2 }) tabs.SelectedIndex = index;
        tabs.CloseTab(all[2]);
        Assert.Same(all[1], tabs.SelectedItem);
        tabs.Items.Remove(all[3]);
        tabs.CloseTab(all[1]);
        Assert.Same(all[0], tabs.SelectedItem);
    });

    [Fact]
    public void A_tab_that_must_stay_has_no_button_and_ignores_the_user() => Wpf.Run(window =>
    {
        var (tabs, all) = Show(window, "Start", "Two", "Three");
        all[0].CanClose = false;
        Wpf.Settle();
        Assert.False(Part<Button>(all[0], "Close").IsVisible);
        Assert.False(UiDocumentTabs.CloseCommand.CanExecute(null, all[0]));
        UiDocumentTabs.CloseAllCommand.Execute(null, tabs);
        Assert.Equal([all[0]], tabs.Items.Cast<object>());
        Assert.False(UiDocumentTabs.CloseOthersCommand.CanExecute(null, all[0]));
        Assert.True(tabs.CloseTab(all[0])); // code can
    });

    [Fact]
    public void The_menu_closes_the_tab_it_is_on() => Wpf.Run(window =>
    {
        var (tabs, all) = Show(window, "One", "Two", "Three");
        var items = all[1].MakeMenu().Items.Cast<MenuItem>().ToList();
        Assert.Equal(["Close", "Close others", "Close all"], items.Select(i => i.Header));
        ((RoutedCommand)items[1].Command).Execute(null, items[1].CommandTarget);
        Assert.Equal([all[1]], tabs.Items.Cast<object>());
        ((RoutedCommand)items[0].Command).Execute(null, items[0].CommandTarget);
        Assert.Empty(tabs.Items);
    });

    [Fact]
    public void The_middle_button_closes_only_on_the_tab() => Wpf.Run(window =>
    {
        var (tabs, all) = Show(window, "One", "Two");
        // Without a press on the tab, a release does nothing. The mouse of the tests is not over it either.
        Middle(all[1], Mouse.MouseUpEvent);
        Middle((TextBox)all[0].Content, Mouse.MouseDownEvent);
        Middle((TextBox)all[0].Content, Mouse.MouseUpEvent);
        Assert.Equal(2, tabs.Items.Count);
        all[1].PressMiddle(true);
        all[1].ReleaseMiddle(false); // moved away before the release
        Assert.Equal(2, tabs.Items.Count);
        all[1].PressMiddle(true);
        Assert.True(all[1].ReleaseMiddle(true));
        Assert.Equal([all[0]], tabs.Items.Cast<object>());
    });

    [Fact]
    public void Unsaved_changes_show_as_a_dot_and_to_screen_readers() => Wpf.Run(window =>
    {
        var (tabs, all) = Show(window, "One", "Two");
        var dot = Part<TextBlock>(all[1], "Dot");
        Assert.False(dot.IsVisible);
        all[1].IsModified = true;
        Wpf.Settle();
        Assert.True(dot.IsVisible);
        var peer = UIElementAutomationPeer.CreatePeerForElement(tabs).GetChildren().Single(p => p.GetName() == "Two");
        Assert.Equal("Unsaved changes", peer.GetItemStatus());
        Assert.Equal(["One", "● Two"], tabs.MakeList().Items.Cast<MenuItem>().Select(i => i.Header));
    });

    private sealed class Doc(string name) { public string Name { get; } = name; public bool IsChanged { get; set; } }

    [Fact]
    public void Documents_of_a_view_model_leave_its_list() => Wpf.Run(window =>
    {
        var docs = new ObservableCollection<Doc> { new("First_doc"), new("Second") { IsChanged = true } };
        var style = new Style(typeof(UiDocumentTab), (Style)window.FindResource(typeof(UiDocumentTab)));
        style.Setters.Add(new Setter(UiDocumentTab.IsModifiedProperty, new Binding(nameof(Doc.IsChanged))));
        var tabs = new UiDocumentTabs { ItemsSource = docs, DisplayMemberPath = nameof(Doc.Name), ItemContainerStyle = style };
        window.Content = tabs;
        Wpf.Settle();
        Assert.Equal(["First__doc", "● Second"], tabs.MakeList().Items.Cast<MenuItem>().Select(i => i.Header));
        var (second, item) = (docs[1], (object?)null);
        tabs.TabClosing += (_, e) => item = e.Item;
        Assert.True(tabs.CloseTab(second));
        Assert.Same(second, item);
        Assert.Single(docs);

        // A source that cannot change is for the app.
        tabs.ItemsSource = new[] { new Doc("Fixed") };
        Wpf.Settle();
        var closed = 0;
        tabs.TabClosed += (_, _) => closed++;
        tabs.CloseTab(tabs.Items[0]);
        Assert.Equal((1, 1), (closed, tabs.Items.Count));
    });

    [Fact]
    public void Many_tabs_scroll_and_have_a_list() => Wpf.Run(window =>
    {
        var (tabs, all) = Show(window, [.. Enumerable.Range(1, 30).Select(i => $"Document {i}")]);
        var (list, row) = (Part<Button>(tabs, "PART_AllTabs"), Part<ScrollViewer>(tabs, "PART_Row"));
        Assert.True(list.IsVisible);
        tabs.SelectedItem = all[29];
        Wpf.Settle();
        var place = all[29].TranslatePoint(new Point(), row);
        Assert.True(place.X >= 0 && place.X + all[29].ActualWidth <= row.ActualWidth + 1);
        tabs.MakeList().Items.Cast<MenuItem>().First().RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.Same(all[0], tabs.SelectedItem);
        foreach (var tab in all.Skip(3)) tabs.Items.Remove(tab);
        Wpf.Settle();
        Assert.False(list.IsVisible);
        all[0].Header = new string('w', 200);
        Wpf.Settle();
        Assert.True(all[0].ActualWidth <= 240);
    });

    [Fact]
    public void A_dock_pane_can_refuse_to_close_and_shows_its_changes() => Wpf.Run(window =>
    {
        var (notes, sheets) = (new UiDockPane { PaneId = "notes", Title = "Notes", IsModified = true }, new UiDockPane { PaneId = "sheets", Title = "Sheets", TabWith = "notes" });
        var host = new UiDockHost { Panes = { notes, sheets }, Content = new TextBox() };
        window.Content = host;
        Wpf.Settle();
        Assert.Single(Wpf.Descendants(host).OfType<TextBlock>(), t => t.Name == "Dot" && t.IsVisible);
        var keep = true;
        notes.Closing += (_, e) => e.Cancel = keep;
        host.CloseByUser(sheets, notes);
        Assert.True(notes.IsOpen && sheets.IsOpen); // none goes when one stays
        host.CloseByUser(sheets);
        Assert.False(sheets.IsOpen);
        keep = false;
        host.CloseByUser(notes);
        Assert.False(notes.IsOpen);
        (keep, notes.IsOpen) = (true, true);
        notes.IsOpen = false; // code does not ask
        Assert.Equal(DockPaneState.Closed, notes.State);
        notes.IsOpen = true;
        host.Collapse(notes);
        Wpf.Settle();
        Assert.Single(Wpf.Descendants(host).OfType<TextBlock>(), t => t.Name == "Dot" && t.IsVisible);
    });
}
