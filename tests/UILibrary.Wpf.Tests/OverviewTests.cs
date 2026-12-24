using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using UILibrary.Wpf.Controls;
using Calendar = System.Windows.Controls.Calendar;

namespace UILibrary.Wpf.Tests;

public class OverviewTests
{
    private static T Show<T>(Window window, T control) where T : UIElement
    {
        window.Content = control;
        Wpf.Settle();
        return control;
    }

    private static T Part<T>(Control control, string name) => (T)control.Template.FindName(name, control);
    private static void Click(ButtonBase button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
    private static void Invoke(UIElement button) =>
        ((System.Windows.Automation.Provider.IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(button).GetPattern(PatternInterface.Invoke)).Invoke();

    private static void Press(UIElement on, Key key)
    {
        foreach (var routed in new[] { Keyboard.PreviewKeyDownEvent, Keyboard.KeyDownEvent })
        {
            var e = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(on)!, 0, key) { RoutedEvent = routed };
            on.RaiseEvent(e);
            if (e.Handled) return;
        }
    }

    private static DateTime Day(int month, int day) => new(2026, month, day);
    private static string Text(DateTime day) => day.ToString("d", CultureInfo.CurrentCulture);

    // Date range

    [Fact]
    public void Range_shows_its_days_and_open_ends() => Wpf.Run(window =>
    {
        var field = Show(window, new UiDateRangeField());
        Assert.Equal("", field.Text);
        field.Start = new DateTime(2026, 12, 1, 15, 30, 0);
        Assert.Equal(Day(12, 1), field.Start);
        Assert.Equal($"From {Text(Day(12, 1))}", field.Text);
        field.End = Day(12, 24);
        Assert.Equal($"{Text(Day(12, 1))} – {Text(Day(12, 24))}", field.Text);
        field.Start = null;
        Assert.Equal($"Until {Text(Day(12, 24))}", field.Text);
        field.Start = Day(12, 24);
        Assert.Equal(Text(Day(12, 24)), field.Text);
    });

    [Fact]
    public void Range_is_set_in_any_order_with_one_event() => Wpf.Run(window =>
    {
        var field = Show(window, new UiDateRangeField());
        var raised = 0;
        field.RangeChanged += (_, _) => raised++;
        field.SetRange(Day(12, 24), Day(12, 1));
        Assert.Equal((Day(12, 1), Day(12, 24)), (field.Start, field.End));
        field.SetRange(Day(12, 1), Day(12, 24));
        Assert.Equal(1, raised);
    });

    [Fact]
    public void Range_contains_all_of_its_last_day() => Wpf.Run(_ =>
    {
        var field = new UiDateRangeField { Start = Day(12, 1), End = Day(12, 24) };
        Assert.True(field.Contains(Day(12, 1)));
        Assert.True(field.Contains(Day(12, 24).AddHours(23.9)));
        Assert.False(field.Contains(Day(12, 25)));
        Assert.False(field.Contains(Day(11, 30).AddHours(23)));
        field.End = null;
        Assert.True(field.Contains(DateTime.MaxValue));
    });

    [Fact]
    public void Usual_ranges_know_the_calendar() => Wpf.Run(window =>
    {
        var field = Show(window, new UiDateRangeField { Today = () => Day(3, 15) });
        void Check(string name, DateTime start, DateTime end)
        {
            field.IsDropDownOpen = true;
            field.Choose(field.Presets.First(p => p.Name == name));
            Assert.Equal((start, end), (field.Start, field.End));
            Assert.False(field.IsDropDownOpen);
        }
        Check("Today", Day(3, 15), Day(3, 15));
        Check("Yesterday", Day(3, 14), Day(3, 14));
        Check("Last 7 days", Day(3, 9), Day(3, 15));
        Check("Last 30 days", Day(2, 14), Day(3, 15));
        Check("This month", Day(3, 1), Day(3, 31));
        Check("Last month", Day(2, 1), Day(2, 28));
        Check("This year", Day(1, 1), Day(12, 31));
        field.Maximum = Day(3, 20);
        Check("This month", Day(3, 1), Day(3, 20));
    });

    [Fact]
    public void Two_clicks_choose_a_range() => Wpf.Run(window =>
    {
        var field = Show(window, new UiDateRangeField { IsDropDownOpen = true });
        Wpf.Settle();
        field.ClickDay(Day(12, 20));
        Assert.True(field.IsDropDownOpen);
        Assert.Equal((Day(12, 20), Day(12, 20)), (field.Start, field.End));
        field.ClickDay(Day(12, 3)); // the earlier day second
        Assert.False(field.IsDropDownOpen);
        Assert.Equal((Day(12, 3), Day(12, 20)), (field.Start, field.End));

        // The first click is forgotten when the drop-down closes.
        field.IsDropDownOpen = true;
        field.ClickDay(Day(12, 10));
        field.IsDropDownOpen = false;
        field.IsDropDownOpen = true;
        field.ClickDay(Day(12, 15));
        Assert.Equal((Day(12, 15), Day(12, 15)), (field.Start, field.End));
    });

    [Fact]
    public void Clicks_in_the_calendar_choose_a_range() => Wpf.Run(window =>
    {
        var field = Show(window, new UiDateRangeField { Start = Day(12, 24), End = Day(12, 24), IsDropDownOpen = true });
        Wpf.Settle();
        var calendar = Part<Calendar>(field, "PART_Calendar");
        void ClickOn(DateTime day)
        {
            var button = Wpf.Descendants(calendar).OfType<CalendarDayButton>().Single(b => b.DataContext is DateTime d && d == day);
            foreach (var routed in new[] { Mouse.MouseDownEvent, Mouse.MouseUpEvent })
                button.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = routed });
            Wpf.Settle();
        }
        ClickOn(Day(12, 15));
        Assert.Equal((Day(12, 15), Day(12, 15)), (field.Start, field.End));
        Assert.True(field.IsDropDownOpen);
        ClickOn(Day(12, 9));
        Assert.Equal((Day(12, 9), Day(12, 15)), (field.Start, field.End));
        Assert.False(field.IsDropDownOpen);
        Assert.Null(Mouse.Captured);
    });

    [Fact]
    public void Calendar_marks_the_range_and_gives_one_from_the_keyboard() => Wpf.Run(window =>
    {
        var field = Show(window, new UiDateRangeField { Start = Day(12, 1), End = Day(12, 5), IsDropDownOpen = true });
        Wpf.Settle();
        var calendar = Part<Calendar>(field, "PART_Calendar");
        Assert.Equal(5, calendar.SelectedDates.Count);
        var raised = 0;
        field.RangeChanged += (_, _) => raised++;
        calendar.SelectedDates.Clear();
        calendar.SelectedDates.AddRange(Day(12, 8), Day(12, 10)); // as Shift and an arrow key do
        Assert.Equal((Day(12, 8), Day(12, 10)), (field.Start, field.End));
        Assert.Equal(3, calendar.SelectedDates.Count);
        Assert.Equal(1, raised);
        Assert.True(field.IsDropDownOpen);
        Assert.Equal(Text(Day(12, 8)), Part<TextBox>(field, "PART_From").Text);
    });

    [Fact]
    public void Range_can_be_typed() => Wpf.Run(window =>
    {
        var field = Show(window, new UiDateRangeField { Start = Day(12, 1), End = Day(12, 5), Minimum = Day(2, 1), IsDropDownOpen = true });
        Wpf.Settle();
        var (from, to) = (Part<TextBox>(field, "PART_From"), Part<TextBox>(field, "PART_To"));
        to.Text = Text(Day(12, 9));
        Press(to, Key.Enter);
        Assert.Equal((Day(12, 1), Day(12, 9)), (field.Start, field.End));
        from.Text = "no day";
        Press(from, Key.Enter);
        Assert.Equal(Text(Day(12, 1)), from.Text);
        from.Text = Text(Day(1, 1)); // before the minimum
        Press(from, Key.Enter);
        Assert.Equal(Day(2, 1), field.Start);
        from.Text = "";
        field.IsDropDownOpen = false; // takes the text as well
        Assert.Equal((null, Day(12, 9)), (field.Start, field.End));
    });

    [Fact]
    public void Range_works_with_the_keyboard_and_a_screen_reader() => Wpf.Run(window =>
    {
        var field = Show(window, new UiDateRangeField { Label = "Period" });
        field.SetRange(Day(12, 1), Day(12, 5));
        var peer = UIElementAutomationPeer.CreatePeerForElement(field);
        Assert.Equal(AutomationControlType.ComboBox, peer.GetAutomationControlType());
        Assert.Equal(field.Text, ((IValueProvider)peer.GetPattern(PatternInterface.Value)).Value);
        var expand = (IExpandCollapseProvider)peer.GetPattern(PatternInterface.ExpandCollapse);
        Press(field, Key.Down);
        Assert.Equal(ExpandCollapseState.Expanded, expand.ExpandCollapseState);
        expand.Collapse();
        Assert.False(field.IsDropDownOpen);
        Press(field, Key.Delete);
        Assert.Equal("", field.Text);
        Assert.Null(field.Start);
    });

    // Navigation pane

    private static UiNavigationPane Pane() => new()
    {
        PaneHeader = "Pump station",
        PaneFooter = new Button { Content = "User" },
        Items =
        {
            new UiNavigationItem { Header = "Overview", Icon = Glyphs.Menu, Content = "First page" },
            new UiNavigationItem { Header = "Checks", Icon = Glyphs.Check, Badge = "3", Content = "Second page" },
            new UiNavigationItem { Header = "Parts", Section = "Project", Content = "Third page" },
        },
    };

    [Fact]
    public void Navigation_narrows_to_the_icons() => Wpf.Run(window =>
    {
        var pane = Show(window, Pane());
        var border = Part<Border>(pane, "Pane");
        var checks = (UiNavigationItem)pane.Items[1];
        var parts = (UiNavigationItem)pane.Items[2];
        Visibility Of(UiNavigationItem item, string part) => Part<FrameworkElement>(item, part).Visibility;
        Assert.Equal(pane.OpenWidth, border.ActualWidth);
        Assert.Equal((Visibility.Visible, Visibility.Visible, Visibility.Collapsed), (Of(checks, "Name"), Of(checks, "Badge"), Of(checks, "Dot")));
        Assert.Equal((Visibility.Visible, Visibility.Collapsed), (Of(parts, "Section"), Of(parts, "Rule")));

        Part<ToggleButton>(pane, "Toggle").IsChecked = false;
        Wpf.Settle();
        Assert.False(pane.IsOpen);
        Assert.Equal(53, border.ActualWidth);
        Assert.Equal((Visibility.Collapsed, Visibility.Collapsed, Visibility.Visible), (Of(checks, "Name"), Of(checks, "Badge"), Of(checks, "Dot")));
        Assert.Equal((Visibility.Collapsed, Visibility.Visible), (Of(parts, "Section"), Of(parts, "Rule")));
        Assert.Equal("Checks", Part<Border>(checks, "Back").ToolTip);
        Assert.Equal(Visibility.Collapsed, Of(checks, "Rule"));
    });

    [Fact]
    public void Navigation_shows_the_page_of_the_selected_item() => Wpf.Run(window =>
    {
        var pane = Show(window, Pane());
        Assert.Equal("First page", pane.SelectedContent);
        ((UiNavigationItem)pane.Items[0]).Focus();
        Press((UiNavigationItem)pane.Items[0], Key.Down);
        Wpf.Settle();
        Assert.Equal(1, pane.SelectedIndex);
        Assert.Contains(Wpf.Descendants(pane).OfType<TextBlock>(), t => t.Text == "Second page");
        pane.ShowContent = false;
        Wpf.Settle();
        Assert.Equal(Visibility.Collapsed, Part<FrameworkElement>(pane, "PART_SelectedContentHost").Visibility);
        Assert.Equal(pane.OpenWidth, Part<Border>(pane, "Pane").ActualWidth);
    });

    [Fact]
    public void Navigation_tells_a_screen_reader_names_and_badges() => Wpf.Run(window =>
    {
        var pane = Show(window, Pane());
        pane.IsOpen = false; // the names are not on screen, but still there
        Wpf.Settle();
        var items = UIElementAutomationPeer.CreatePeerForElement(pane).GetChildren().Where(p => p.GetAutomationControlType() == AutomationControlType.TabItem).ToList();
        Assert.Equal(["Overview", "Checks", "Parts"], items.Select(p => p.GetName()));
        Assert.Equal("3", items[1].GetItemStatus());
    });

    [Fact]
    public void Navigation_makes_items_from_data_and_hands_on_the_data_context() => Wpf.Run(window =>
    {
        var footer = new TextBlock();
        var pane = Show(window, new UiNavigationPane { ItemsSource = new[] { "A", "B" }, PaneFooter = footer, DataContext = "Data" });
        Assert.IsType<UiNavigationItem>(pane.ItemContainerGenerator.ContainerFromIndex(1));
        Assert.Equal("Data", footer.DataContext);
        pane.PaneFooter = null;
        Assert.Null(LogicalTreeHelper.GetParent(footer));
    });

    // Tiles

    private static UiTileBoard Board(params UiTile[] tiles)
    {
        var board = new UiTileBoard { TileWidth = 100, TileHeight = 50, Gap = 10, Width = 320, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        foreach (var tile in tiles) board.Items.Add(tile);
        return board;
    }

    private static Rect At(UiTileBoard board, UiTile tile) => new(tile.TranslatePoint(new(), board), tile.RenderSize);
    private static string Order(UiTileBoard board) => string.Concat(board.Tiles.Select(t => t.TileId ?? "?"));
    private static UiTile[] Tiles(string ids) => [.. ids.Select(c => new UiTile { TileId = c.ToString(), Header = c.ToString() })];

    [Fact]
    public void Tiles_fill_the_width_and_the_first_gap() => Wpf.Run(window =>
    {
        var tiles = Tiles("abcd");
        (tiles[1].Columns, tiles[1].Rows, tiles[2].Columns) = (2, 2, 9);
        var board = Show(window, Board(tiles)); // three columns of 100
        Assert.Equal(new Rect(0, 0, 100, 50), At(board, tiles[0]));
        Assert.Equal(new Rect(110, 0, 210, 110), At(board, tiles[1]));
        Assert.Equal(new Rect(0, 120, 320, 50), At(board, tiles[2])); // no wider than the board
        Assert.Equal(new Rect(0, 60, 100, 50), At(board, tiles[3]));
        Assert.Equal(170, board.ActualHeight);
        board.Width = 200; // one column, which grows
        Wpf.Settle();
        Assert.Equal(200, tiles[0].ActualWidth);
        Assert.Equal(new Rect(0, 60, 200, 110), At(board, tiles[1]));
        tiles[0].Visibility = Visibility.Collapsed;
        Wpf.Settle();
        Assert.Equal(0, At(board, tiles[1]).Top);
    });

    [Fact]
    public void Tiles_keep_a_saved_order() => Wpf.Run(window =>
    {
        var board = Show(window, Board(Tiles("abcd")));
        board.Move(board.Tiles[3], 0);
        Assert.Equal("dabc", Order(board));
        var saved = board.SaveLayout();

        var other = Show(window, Board(Tiles("xabcd")));
        other.LoadLayout(saved);
        Assert.Equal("dabcx", Order(other)); // the new one comes last
        Assert.Equal(0, KeyboardNavigation.GetTabIndex(other.Tiles[0]));
        Assert.Throws<InvalidDataException>(() => other.LoadLayout("no layout"));
        Assert.Throws<InvalidDataException>(() => other.LoadLayout("null"));
        Assert.Equal("dabcx", Order(other));
    });

    [Fact]
    public void Tiles_follow_the_items() => Wpf.Run(window =>
    {
        var board = Show(window, Board(Tiles("abc")));
        board.Move(board.Tiles[2], 0);
        board.Items.Insert(1, Tiles("n")[0]);
        Wpf.Settle();
        Assert.Equal("canb", Order(board));
        board.Items.RemoveAt(0);
        Wpf.Settle();
        Assert.Equal("cnb", Order(board));

        var data = new ObservableCollection<string> { "One", "Two" };
        var bound = Show(window, new UiTileBoard { ItemsSource = data });
        Assert.Equal(2, bound.Tiles.Count);
        data.Add("Three");
        Wpf.Settle();
        Assert.Equal("Three", bound.Tiles[2].Content);
    });

    [Fact]
    public void Tile_is_dragged_and_goes_back_with_Escape() => Wpf.Run(window =>
    {
        var board = Show(window, Board(Tiles("abcd")));
        board.AllowMove = true;
        var raised = 0;
        board.LayoutChanged += (_, _) => raised++;
        var a = board.Tiles[0];
        board.BeginDrag(a);
        Assert.True(a.IsDragged);
        board.DragTo(new(270, 25)); // over c
        Wpf.Settle();
        Assert.Equal("bcad", Order(board));
        board.DragTo(new(105, 25)); // in a gap
        Assert.Equal("bcad", Order(board));
        Press(board, Key.Escape);
        Assert.Equal("abcd", Order(board));
        Assert.False(a.IsDragged);
        Assert.Equal(0, raised);
        Wpf.Settle();

        board.BeginDrag(a);
        board.DragTo(new(150, 25));
        board.EndDrag(true);
        Assert.Equal("bacd", Order(board));
        Assert.Equal(1, raised);
        Assert.True(board.MoveBy(a, 1));
        Assert.Equal("bcad", Order(board));
        Assert.False(board.MoveBy(board.Tiles[0], -1));
        Assert.Equal(2, raised);
    });

    [Fact]
    public void Tile_leads_on_only_when_it_can() => Wpf.Run(window =>
    {
        var tile = new UiTile { Header = "Checks", Value = "3", Detail = "2 errors" };
        Show(window, Board(tile));
        var clicks = 0;
        tile.Click += (_, _) => clicks++;
        var peer = UIElementAutomationPeer.CreatePeerForElement(tile);
        Assert.Equal("Checks, 3, 2 errors", peer.GetName());
        Assert.Equal(AutomationControlType.Button, peer.GetAutomationControlType());
        Invoke(tile);
        Wpf.Settle();
        Assert.Equal(1, clicks);
        tile.IsClickable = false;
        Assert.Null(peer.GetPattern(PatternInterface.Invoke));
        Assert.Equal(AutomationControlType.Group, peer.GetAutomationControlType());
    });

    // Cards

    private sealed record PartRow(string Tag, string Name, double Price);

    private static UiCardList Cards(int count) => new()
    {
        TitlePath = "Tag",
        SubtitlePath = "Name",
        Fields = { new() { Header = "Price", Path = "Price", Format = "N2" }, new() { Path = "Name" } },
        CardWidth = 100,
        Gap = 10,
        Width = 330,
        Height = 300,
        ItemsSource = new ObservableCollection<PartRow>(Enumerable.Range(1, count).Select(i => new PartRow($"-K{i}", $"Relay {i}", i))),
    };

    private static List<UiCardListItem> Made(UiCardList list) => [.. Wpf.Descendants(list).OfType<UiCardListItem>()];

    [Fact]
    public void Cards_show_title_and_fields() => Wpf.Run(window =>
    {
        var list = Show(window, Cards(2));
        var texts = Wpf.Descendants(Made(list)[0]).OfType<TextBlock>().Select(t => t.Text).ToList();
        Assert.Equal(["-K1", "Relay 1", "Price", 1.0.ToString("N2", CultureInfo.CurrentCulture), "Name", "Relay 1"], texts);
        list.Fields.RemoveAt(1);
        Wpf.Settle();
        Assert.Equal(4, Wpf.Descendants(Made(list)[0]).OfType<TextBlock>().Count());
        list.ItemTemplate = (DataTemplate)System.Windows.Markup.XamlReader.Parse(
            "<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><TextBlock Text='Own' /></DataTemplate>");
        Wpf.Settle();
        Assert.Equal(["Own"], Wpf.Descendants(Made(list)[0]).OfType<TextBlock>().Select(t => t.Text));
    });

    [Fact]
    public void Only_cards_in_view_exist() => Wpf.Run(window =>
    {
        var list = Show(window, Cards(100_000));
        Assert.InRange(Made(list).Count, 3, 30);
        list.ScrollIntoView(list.Items[^1]);
        Wpf.Settle();
        var made = Made(list);
        Assert.InRange(made.Count, 1, 30);
        var last = made.Single(c => ((PartRow)c.Content).Tag == "-K100000");
        var bottom = last.TranslatePoint(new(0, last.ActualHeight), list).Y;
        Assert.InRange(bottom, 100, 301);
    });

    [Fact]
    public void Cards_have_one_size_in_columns() => Wpf.Run(window =>
    {
        var list = Show(window, Cards(7));
        list.CardHeight = 80;
        Wpf.Settle();
        var made = Made(list);
        Assert.All(made, c => Assert.Equal(80, c.ActualHeight));
        var at = made[4].TranslatePoint(new(), list);
        Assert.Equal(90, at.Y);
        Assert.Equal(made[4].ActualWidth + 10, at.X, 3);
        list.Width = 150;
        Wpf.Settle();
        Assert.Equal(90, Made(list)[1].TranslatePoint(new(), list).Y);
    });

    [Theory]
    [InlineData(Key.Down, 1, 4)]
    [InlineData(Key.Down, 5, 7)] // the last row has fewer cards
    [InlineData(Key.Down, 6, 6)]
    [InlineData(Key.Up, 4, 1)]
    [InlineData(Key.Up, 1, 1)]
    [InlineData(Key.Right, 2, 3)]
    [InlineData(Key.Right, 7, 7)]
    [InlineData(Key.Left, 0, 0)]
    [InlineData(Key.Home, 5, 0)]
    [InlineData(Key.End, 0, 7)]
    [InlineData(Key.PageDown, 1, 7)]
    [InlineData(Key.PageUp, 7, 1)]
    [InlineData(Key.Right, -1, 0)]
    [InlineData(Key.Down, -1, 0)]
    [InlineData(Key.A, 1, null)]
    public void Keys_go_from_card_to_card(Key key, int from, int? to) => Assert.Equal(to, UiCardList.Target(key, from, 8, 3, 2)); // three columns

    [Fact]
    public void Keyboard_selects_cards_out_of_view() => Wpf.Run(window =>
    {
        var list = Show(window, Cards(1000));
        list.GoTo(0);
        Press(Made(list)[0], Key.End);
        Wpf.Settle();
        Assert.Equal(999, list.SelectedIndex);
        Assert.True(((UIElement)list.ItemContainerGenerator.ContainerFromIndex(999)).IsKeyboardFocused);
        Press((UIElement)list.ItemContainerGenerator.ContainerFromIndex(999), Key.Home);
        Wpf.Settle();
        Assert.Equal(0, list.SelectedIndex);
        Assert.True(((UIElement)list.ItemContainerGenerator.ContainerFromIndex(0)).IsKeyboardFocused);
    });

    [Fact]
    public void Cards_follow_their_list() => Wpf.Run(window =>
    {
        var list = Show(window, Cards(5));
        var rows = (ObservableCollection<PartRow>)list.ItemsSource;
        string Shown() { Wpf.Settle(); return string.Join(" ", Made(list).OrderBy(c => list.ItemContainerGenerator.IndexFromContainer(c)).Select(c => ((PartRow)c.Content).Tag)); }
        rows.RemoveAt(1);
        Assert.Equal("-K1 -K3 -K4 -K5", Shown());
        rows.Insert(0, new("-K9", "New", 9));
        Assert.Equal("-K9 -K1 -K3 -K4 -K5", Shown());
        rows.Move(0, 4);
        Assert.Equal("-K1 -K3 -K4 -K5 -K9", Shown());
        rows[0] = new("-K7", "Other", 7);
        Assert.Equal("-K7 -K3 -K4 -K5 -K9", Shown());
        rows.Clear();
        Assert.Equal("", Shown());
        rows.Add(new("-K2", "Again", 2));
        Assert.Equal("-K2", Shown());
    });

    [Fact]
    public void Cards_are_a_list_for_a_screen_reader() => Wpf.Run(window =>
    {
        var list = Show(window, Cards(5));
        var items = UIElementAutomationPeer.CreatePeerForElement(list).GetChildren().Where(p => p.GetAutomationControlType() == AutomationControlType.ListItem).ToList();
        Assert.Equal(5, items.Count);
        Assert.Equal("-K1", items[0].GetName());
    });
}
