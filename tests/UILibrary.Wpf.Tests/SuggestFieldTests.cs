using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Tests;

public class SuggestFieldTests
{
    private sealed record Tag(string Name, string Type, string? Insert = null);

    private sealed class Rung : INotifyPropertyChanged
    {
        private string _operand = "";
        public string Operand { get => _operand; set { _operand = value; PropertyChanged?.Invoke(this, new(nameof(Operand))); } }
        public event PropertyChangedEventHandler? PropertyChanged;
    }

    private static readonly Tag[] Tags = [new("Motor", "BOOL"), new("Speed", "REAL"), new("MotorSpeed", "REAL"), new("TON_1.Q", "BOOL"), new("Alarm", "BOOL")];

    private static UiSuggestField Show(Window window, UiSuggestField field, bool focus = true)
    {
        field.ItemsSource ??= Tags;
        if (field.ItemsSource == Tags) (field.DisplayMember, field.DetailMember) = ("Name", "Type");
        window.Content = new StackPanel { Children = { field, new TextBox() } };
        Wpf.Settle();
        if (focus) Assert.True(field.Focus() && field.IsKeyboardFocused);
        return field;
    }

    private static void Type(UiSuggestField field, string text)
    {
        foreach (var letter in text) TextCompositionManager.StartComposition(new TextComposition(InputManager.Current, field, letter.ToString()));
        Wpf.Settle();
    }

    /// <summary>True when the field kept the key for itself.</summary>
    private static bool Press(UIElement target, Key key)
    {
        var e = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(target)!, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
        target.RaiseEvent(e);
        Wpf.Settle();
        return e.Handled;
    }

    private static T Part<T>(Control control, string name) => (T)control.Template.FindName(name, control);
    private static string[] Lines(UiSuggestField field) => field.IsDropDownOpen ? [.. field.Suggestions.Select(s => s.Label)] : [];

    [Fact]
    public void Typing_filters_and_puts_beginnings_first() => Wpf.Run(window =>
    {
        var field = Show(window, new UiSuggestField());
        Assert.Empty(Lines(field));
        Type(field, "s");
        Assert.Equal(["Speed", "MotorSpeed"], Lines(field));
        Assert.Equal("REAL", field.Suggestions[0].Detail);
        Assert.True(field.IsKeyboardFocused);
        Type(field, "x");
        Assert.Empty(Lines(field));
        EditingCommands.Backspace.Execute(null, field);
        Assert.Equal(2, Lines(field).Length);
        EditingCommands.Backspace.Execute(null, field);
        Assert.Empty(Lines(field)); // nothing typed
        Type(field, "Alarm");
        Assert.Empty(Lines(field)); // only what is there already
    });

    [Fact]
    public void Enter_takes_the_chosen_line_or_else_the_typed_text() => Wpf.Run(window =>
    {
        var rung = new Rung();
        var field = new UiSuggestField();
        field.SetBinding(TextBox.TextProperty, new Binding("Operand") { Source = rung });
        Show(window, field);
        var chosen = new List<object>();
        field.SuggestionChosen += (_, e) => chosen.Add(e.Item);
        Type(field, "mot");
        Assert.False(Press(field, Key.Enter)); // for the default button
        Assert.Equal(("mot", "mot", false), (field.Text, rung.Operand, field.IsDropDownOpen));
        Type(field, "o");
        Press(field, Key.Down);
        Press(field, Key.Down);
        Press(field, Key.Down); // stays on the last
        Assert.True(Press(field, Key.Enter));
        Assert.Equal(("MotorSpeed", "MotorSpeed", false), (field.Text, rung.Operand, field.IsDropDownOpen));
        Assert.Equal([Tags[2]], chosen);
        Assert.Equal(field.Text.Length, field.CaretIndex);
        field.SelectAll();
        Type(field, "mo");
        Press(field, Key.Down);
        Press(field, Key.Up); // back to the typed text
        Press(field, Key.Enter);
        Assert.Equal("mo", rung.Operand);
    });

    [Theory]
    [InlineData(false, false, "mo")]
    [InlineData(true, false, "Motor")]
    [InlineData(false, true, "Motor")]
    public void Tab_takes_the_first_line_only_where_it_should(bool takesFirst, bool onlyFromList, string expected) => Wpf.Run(window =>
    {
        var field = Show(window, new UiSuggestField { TabTakesFirst = takesFirst, OnlyFromList = onlyFromList });
        Type(field, "mo");
        Assert.False(Press(field, Key.Tab)); // the focus goes on
        Assert.Equal(expected, field.Text);
        field.SelectAll();
        Type(field, "mo");
        Press(field, Key.Down);
        Press(field, Key.Down);
        Press(field, Key.Tab);
        Assert.Equal("MotorSpeed", field.Text);
    });

    [Fact]
    public void Escape_closes_and_keys_open_the_whole_list() => Wpf.Run(window =>
    {
        var field = Show(window, new UiSuggestField());
        Type(field, "mo");
        Assert.True(Press(field, Key.Escape));
        Assert.Equal(("mo", false), (field.Text, field.IsDropDownOpen));
        Assert.False(Press(field, Key.Escape)); // closes the dialog
        Press(field, Key.Down);
        Assert.Equal(2, Lines(field).Length);
        Press(field, Key.F4);
        Assert.False(field.IsDropDownOpen);
        field.Text = "Speed";
        Press(field, Key.F4);
        Assert.Equal(5, Lines(field).Length); // the text names an item, so it is no filter
        Assert.Equal("Speed", Part<ListBox>(field, "PART_List").SelectedItem.ToString());
        field.IsDropDownOpen = false;
        field.IsDropDownOpen = true;
        Assert.Equal(5, Lines(field).Length);
        field.IsDropDownOpen = false;
        field.IsReadOnly = true;
        Press(field, Key.F4);
        Assert.False(field.IsDropDownOpen);
    });

    [Fact]
    public void Click_takes_a_line_and_leaves_the_focus() => Wpf.Run(window =>
    {
        var field = Show(window, new UiSuggestField());
        Type(field, "mo");
        var list = Part<ListBox>(field, "PART_List");
        var line = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(1);
        Assert.DoesNotContain(Wpf.Descendants(Part<Popup>(field, "PART_Popup").Child).OfType<UIElement>(), e => e.Focusable);
        line.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseUpEvent });
        Assert.Equal(("MotorSpeed", true, false), (field.Text, field.IsKeyboardFocused, field.IsDropDownOpen));
    });

    [Fact]
    public void Only_from_list_goes_back_or_takes_the_spelling_of_the_list() => Wpf.Run(window =>
    {
        var field = Show(window, new UiSuggestField { OnlyFromList = true, Text = "Alarm" });
        var other = ((StackPanel)window.Content).Children[1];
        void Enter(string text) { field.Focus(); field.SelectAll(); Type(field, text); }
        Enter("moto");
        other.Focus();
        Assert.Equal(("Alarm", false), (field.Text, field.IsDropDownOpen));
        Enter("SPEED");
        other.Focus();
        Assert.Equal("Speed", field.Text);
        Enter("motor");
        Press(field, Key.Enter); // names an item, so not the first line
        Assert.Equal("Motor", field.Text);
        Enter("zz");
        Assert.True(Press(field, Key.Escape));
        Assert.Equal("Motor", field.Text);
        field.Focus();
        field.SelectAll();
        EditingCommands.Delete.Execute(null, field);
        other.Focus();
        Assert.Equal("", field.Text);
    });

    [Fact]
    public void Text_set_by_the_app_opens_nothing_and_is_what_escape_goes_back_to() => Wpf.Run(window =>
    {
        var rung = new Rung { Operand = "Alarm" };
        var field = new UiSuggestField { OnlyFromList = true };
        field.SetBinding(TextBox.TextProperty, new Binding("Operand") { Source = rung });
        Show(window, field);
        rung.Operand = "Mot"; // not in the list, but not typed either
        Wpf.Settle();
        Assert.False(field.IsDropDownOpen);
        field.SelectAll();
        Type(field, "x");
        Press(field, Key.Escape);
        Assert.Equal("Mot", field.Text);
        field.CaretIndex = 0;
        EditingCommands.Delete.Execute(null, field); // typing too, although the caret is at the start
        Assert.Equal("ot", field.Text);
        Assert.True(field.IsDropDownOpen);
    });

    [Fact]
    public void App_can_fill_the_list_itself_also_later() => Wpf.Run(window =>
    {
        var lines = new ObservableCollection<Tag>();
        var field = Show(window, new UiSuggestField { ItemsSource = lines, IsFiltered = false, DisplayMember = "Name", DetailMember = "Type", TextMember = "Insert" });
        Type(field, "mot");
        Assert.False(field.IsDropDownOpen);
        lines.Add(new("Make tag mot", "BOOL", "mot")); // such as from a server
        Assert.Equal(["Make tag mot"], Lines(field));
        object? chosen = null;
        field.SuggestionChosen += (_, e) => chosen = e.Item;
        Press(field, Key.Down);
        Press(field, Key.Enter);
        Assert.Equal(("mot", lines[0]), (field.Text, chosen));
        lines.Add(new("Late", "BOOL", "late"));
        Assert.False(field.IsDropDownOpen); // nobody waits for it any more
    });

    [Fact]
    public void List_follows_the_field() => Wpf.Run(window =>
    {
        (window.Left, window.Top) = (100, 100); // on the screen: a popup never leaves it
        var field = Show(window, new UiSuggestField { Width = 200, HorizontalAlignment = HorizontalAlignment.Left });
        Type(field, "mo");
        var list = Part<ListBox>(field, "PART_List");
        Vector Distance() => list.PointToScreen(default) - field.PointToScreen(default);
        var before = Distance();
        field.Margin = new(60, 40, 0, 0);
        Wpf.Settle();
        Assert.True((Distance() - before).Length < 2, $"{before} {Distance()}");
        window.Left += 50;
        Wpf.Settle();
        Assert.True((Distance() - before).Length < 2, $"{before} {Distance()}");
        Assert.Equal(-8, Part<Popup>(field, "PART_Popup").HorizontalOffset);
    });

    [Fact]
    public void Plain_texts_and_a_long_list_do() => Wpf.Run(window =>
    {
        var field = Show(window, new UiSuggestField { ItemsSource = Enumerable.Range(0, 20000).Select(i => $"DB1.Value{i}").ToArray(), Hint = "Enter: take" });
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Type(field, "value1999");
        Assert.Equal(11, Lines(field).Length);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), $"{watch.Elapsed}");
        Assert.Equal(Visibility.Visible, Part<TextBlock>(field, "Hint").Visibility);
    });
}
