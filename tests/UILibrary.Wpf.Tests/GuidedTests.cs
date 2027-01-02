using System.Collections.ObjectModel;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Tests;

public class GuidedTests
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

    private static T Editor<T>(DependencyObject root, string name) where T : FrameworkElement =>
        Wpf.Descendants(root).OfType<T>().First(e => AutomationProperties.GetName(e) == name);

    // Steps

    [Fact]
    public void Steps_before_the_current_one_are_done() => Wpf.Run(window =>
    {
        var steps = Show(window, new UiSteps { ItemsSource = new[] { "Draft", "Checked", "Released" }, CurrentIndex = 1 });
        UiStep[] All() => [.. Wpf.Descendants(steps).OfType<UiStep>()];
        Assert.Equal([UiStepState.Done, UiStepState.Current, UiStepState.Upcoming], All().Select(s => s.State));
        Assert.Equal([1, 2, 3], All().Select(s => s.Number));
        Assert.Equal([true, false, false], All().Select(s => s.IsFirst));
        Assert.Equal([false, false, true], All().Select(s => s.IsLast));
        steps.CurrentIndex = 3;
        Assert.All(All(), s => Assert.Equal(UiStepState.Done, s.State));
        steps.CurrentIndex = -1;
        Assert.All(All(), s => Assert.Equal(UiStepState.Upcoming, s.State));
    });

    [Fact]
    public void Steps_follow_their_list_and_direction() => Wpf.Run(window =>
    {
        var names = new ObservableCollection<string> { "A", "B" };
        var steps = Show(window, new UiSteps { ItemsSource = names, CurrentIndex = 1 });
        names.Insert(0, "First");
        steps.Orientation = Orientation.Vertical;
        Wpf.Settle();
        var all = Wpf.Descendants(steps).OfType<UiStep>().ToList();
        Assert.Equal([UiStepState.Done, UiStepState.Current, UiStepState.Upcoming], all.Select(s => s.State));
        Assert.True(all[1].TranslatePoint(new(), all[0]).Y > 20);
        names.RemoveAt(2);
        Wpf.Settle();
        Assert.True(Wpf.Descendants(steps).OfType<UiStep>().Last().IsLast);
    });

    [Fact]
    public void A_step_that_is_done_can_be_chosen_only_when_allowed() => Wpf.Run(window =>
    {
        var steps = Show(window, new UiSteps { ItemsSource = new[] { "A", "B", "C" }, CurrentIndex = 2 });
        UiStep Step(int i) => (UiStep)steps.ItemContainerGenerator.ContainerFromIndex(i);
        Assert.Null(UIElementAutomationPeer.CreatePeerForElement(Step(0)).GetPattern(PatternInterface.Invoke));
        Assert.False(Step(0).Focusable);
        steps.CanGoBack = true;
        Assert.True(Step(0).Focusable);
        Assert.False(Step(2).CanChoose);

        void Stay(object? sender, UiStepClickEventArgs e) => e.Handled = true;
        steps.StepClick += Stay;
        Invoke(Step(1));
        Wpf.Settle();
        Assert.Equal(2, steps.CurrentIndex);
        steps.StepClick -= Stay;
        Invoke(Step(1));
        Wpf.Settle();
        Assert.Equal(1, steps.CurrentIndex);
    });

    [Fact]
    public void A_screen_reader_gets_the_state_of_a_step() => Wpf.Run(window =>
    {
        var steps = Show(window, new UiSteps { CurrentIndex = 1, Items = { new UiStep { Content = "Supply" }, new UiStep { Content = "Load", Description = "Motors" }, new UiStep { Content = "Rules", HasError = true } } });
        var peers = steps.Items.Cast<UiStep>().Select(UIElementAutomationPeer.CreatePeerForElement).ToList();
        Assert.Equal(["Supply", "Load", "Rules"], peers.Select(p => p.GetName()));
        Assert.Equal(["Done", "Current step", "Has an error"], peers.Select(p => p.GetItemStatus()));
        Assert.Equal((2, 3), (peers[1].GetPositionInSet(), peers[1].GetSizeOfSet()));
        Assert.Equal("Motors", peers[1].GetHelpText());
    });

    // Wizard

    private static UiWizard ThreePages() => new()
    {
        Items = { new UiWizardPage { Header = "Name", Content = new TextBox() }, new UiWizardPage { Header = "Supply", Content = new TextBox() }, new UiWizardPage { Header = "Rules", Content = new TextBox() } },
    };

    private static UiWizardPage Page(UiWizard wizard, int index) => (UiWizardPage)wizard.Items[index];

    [Fact]
    public void Wizard_goes_through_its_pages_and_finishes() => Wpf.Run(window =>
    {
        var wizard = ThreePages();
        wizard.FinishText = "Create";
        var (finished, changes) = (0, 0);
        wizard.Finished += (_, _) => finished++;
        wizard.PageChanged += (_, _) => changes++;
        Show(window, wizard);
        var (back, next) = (Part<Button>(wizard, "PART_Back"), Part<Button>(wizard, "PART_Next"));
        Assert.Equal((false, "Next", 0), (back.IsEnabled, next.Content, changes));
        Assert.Equal([true, false, false], Enumerable.Range(0, 3).Select(i => Page(wizard, i).IsVisible));

        Click(next);
        Click(next);
        Wpf.Settle();
        Assert.Equal((2, true, "Create", 2), (wizard.CurrentIndex, back.IsEnabled, next.Content, changes));
        Assert.Equal([false, false, true], Enumerable.Range(0, 3).Select(i => Page(wizard, i).IsVisible));
        Click(back);
        Assert.Equal((1, 0), (wizard.CurrentIndex, finished));
        Click(next);
        Click(next);
        Assert.Equal((2, 1), (wizard.CurrentIndex, finished));
    });

    [Fact]
    public void Wizard_stays_when_told_and_says_where_it_would_go() => Wpf.Run(window =>
    {
        var wizard = Show(window, ThreePages());
        var seen = new List<string>();
        var stay = true;
        wizard.Leaving += (_, e) =>
        {
            seen.Add($"{e.Page.Header} {e.Target?.Header} {e.IsForward}");
            e.Cancel = stay;
        };
        Assert.False(wizard.Next());
        Assert.Equal(0, wizard.CurrentIndex);
        stay = false;
        Assert.True(wizard.Next());
        Assert.True(wizard.Back());
        Assert.False(wizard.Back());
        wizard.CurrentIndex = 2;
        Assert.True(wizard.Next());
        Assert.Equal(["Name Supply True", "Name Supply True", "Supply Name False", "Rules  True"], seen);
    });

    [Fact]
    public void Wizard_leaves_a_page_out_and_takes_it_back() => Wpf.Run(window =>
    {
        var wizard = Show(window, ThreePages());
        var steps = Part<UiSteps>(wizard, "PART_Steps");
        Page(wizard, 1).IsIncluded = false;
        Assert.Equal(["Name", "Rules"], steps.Items.Cast<UiStep>().Select(s => s.Content));
        wizard.Next();
        Assert.Equal((2, 1, "Finish"), (wizard.CurrentIndex, steps.CurrentIndex, Part<Button>(wizard, "PART_Next").Content));
        Page(wizard, 1).IsIncluded = true;
        Assert.Equal((2, 2, 3), (wizard.CurrentIndex, steps.CurrentIndex, steps.Items.Count));
        Page(wizard, 2).IsIncluded = false; // the one on show
        Assert.Equal((1, "Supply"), (wizard.CurrentIndex, wizard.CurrentPage!.Header));
        Page(wizard, 0).IsIncluded = false;
        Assert.False(Part<Button>(wizard, "PART_Back").IsEnabled);
    });

    [Fact]
    public void Wizard_goes_back_with_a_click_on_a_step() => Wpf.Run(window =>
    {
        var wizard = Show(window, ThreePages());
        wizard.CurrentIndex = 2;
        Wpf.Settle();
        var steps = Part<UiSteps>(wizard, "PART_Steps");
        wizard.Leaving += Stay;
        Invoke((UiStep)steps.Items[0]);
        Wpf.Settle();
        Assert.Equal((2, 2), (wizard.CurrentIndex, steps.CurrentIndex));
        wizard.Leaving -= Stay;
        Invoke((UiStep)steps.Items[0]);
        Wpf.Settle();
        Assert.Equal((0, 0), (wizard.CurrentIndex, steps.CurrentIndex));

        static void Stay(object? sender, UiWizardLeavingEventArgs e) => e.Cancel = true;
    });

    [Fact]
    public void Wizard_does_not_go_on_over_an_error_but_back() => Wpf.Run(window =>
    {
        var wizard = ThreePages();
        var field = new UiTextField { ErrorText = "Enter a name." };
        Page(wizard, 1).Content = field;
        Show(window, wizard);
        Assert.True(wizard.Next());
        Wpf.Settle();
        Assert.False(wizard.Next());
        Assert.True(wizard.Back());
        wizard.Next();
        Wpf.Settle();
        field.Visibility = Visibility.Collapsed; // what the user cannot see must not hold them
        Assert.True(wizard.Next());
        wizard.Back();
        Wpf.Settle();
        (field.Visibility, field.ErrorText) = (Visibility.Visible, null);
        Page(wizard, 1).CanGoNext = false;
        Assert.False(Part<Button>(wizard, "PART_Next").IsEnabled);
        Assert.False(wizard.Next());
    });

    [Fact]
    public void Wizard_runs_its_commands_and_follows_whether_they_can() => Wpf.Run(window =>
    {
        var (finish, cancel) = (new TestCommand { Can = false }, new TestCommand());
        var wizard = Show(window, new UiWizard { FinishCommand = finish, CancelCommand = cancel, Items = { new UiWizardPage { Header = "Only" } } });
        var next = Part<Button>(wizard, "PART_Next");
        Assert.False(next.IsEnabled);
        finish.Can = true;
        finish.Tell();
        Assert.True(next.IsEnabled);
        Click(next);
        Click(Part<Button>(wizard, "PART_Cancel"));
        Assert.Equal((1, 1), (finish.Runs, cancel.Runs));
    });

    [Fact]
    public void Wizard_takes_enter_and_escape() => Wpf.Run(window =>
    {
        var wizard = Show(window, ThreePages());
        var canceled = 0;
        wizard.Canceled += (_, _) => canceled++;
        var box = (TextBox)Page(wizard, 0).Content;
        Press(box, Key.Enter);
        Assert.Equal(1, wizard.CurrentIndex);
        Press(wizard, Key.Escape);
        wizard.ShowCancel = false;
        Press(wizard, Key.Escape);
        Assert.Equal(1, canceled);
        Wpf.Settle();
        ((TextBox)Page(wizard, 1).Content).AcceptsReturn = true;
        Press((TextBox)Page(wizard, 1).Content, Key.Enter);
        Assert.Equal(1, wizard.CurrentIndex);
    });

    [Fact]
    public void Wizard_makes_pages_from_objects_and_holds_an_index_set_early() => Wpf.Run(window =>
    {
        var wizard = Show(window, new UiWizard { CurrentIndex = 1, ItemsSource = new[] { "One", "Two" } });
        Assert.Equal("Two", wizard.CurrentPage!.Content);
        Assert.Equal(1, wizard.CurrentIndex);
        wizard.CurrentIndex = 9;
        Assert.Equal((1, "Two"), (wizard.CurrentIndex, wizard.CurrentPage!.Content));
    });

    [Fact]
    public void Wizard_puts_the_focus_on_the_new_page() => Wpf.Run(window =>
    {
        var wizard = Show(window, ThreePages());
        window.Activate();
        Assert.True(((TextBox)Page(wizard, 0).Content).Focus());
        wizard.Next();
        Wpf.Settle();
        Assert.True(((TextBox)Page(wizard, 1).Content).IsKeyboardFocused);
    });

    // Breadcrumb

    private sealed record Place(string Name);

    [Fact]
    public void Breadcrumb_gives_the_item_chosen_and_not_the_last() => Wpf.Run(window =>
    {
        var places = new[] { new Place("Pump panel"), new Place("Sheet 2"), new Place("Motor starter") };
        var command = new TestCommand();
        var way = Show(window, new UiBreadcrumb { DisplayMemberPath = "Name", ItemsSource = places, Command = command });
        var chosen = new List<(object, int)>();
        way.ItemClick += (_, e) => chosen.Add((e.Item, e.Index));
        var items = Wpf.Descendants(way).OfType<UiBreadcrumbItem>().ToList();
        Assert.Equal([false, false, true], items.Select(i => i.IsCurrent));
        Assert.Equal([true, true, false], items.Select(i => i.Focusable));
        Invoke(items[1]);
        Wpf.Settle();
        Assert.Equal([(places[1], 1)], chosen);
        Assert.Equal(places[1], command.Last);
        Assert.Null(UIElementAutomationPeer.CreatePeerForElement(items[2]).GetPattern(PatternInterface.Invoke));
        Assert.False(way.HasOverflow);
    });

    [Fact]
    public void Breadcrumb_puts_the_first_items_in_a_menu_when_there_is_no_room() => Wpf.Run(window =>
    {
        var places = new ObservableCollection<Place>(Enumerable.Range(1, 6).Select(i => new Place($"A rather long place {i}")));
        var way = Show(window, new UiBreadcrumb { DisplayMemberPath = "Name", ItemsSource = places, Width = 420, HorizontalAlignment = HorizontalAlignment.Left });
        var more = Part<UiMenuButton>(way, "PART_More");
        Assert.True(way.HasOverflow && more.IsVisible);
        var items = Wpf.Descendants(way).OfType<UiBreadcrumbItem>().ToList();
        var hidden = items.Count(i => LayoutInformation.GetLayoutSlot(i).Width == 0);
        Assert.InRange(hidden, 1, 5);
        Assert.Equal(hidden, more.Menu!.Items.Count);
        Assert.False(items[0].Focusable);
        Assert.Equal(0, LayoutInformation.GetLayoutSlot(items[0]).Width);
        Assert.True(LayoutInformation.GetLayoutClip(items[0]).Bounds is { Width: 0 } or { IsEmpty: true });
        Assert.True(items[^1].TranslatePoint(new(items[^1].ActualWidth, 0), way).X <= 420.5);
        Assert.Equal(places[0], ((MenuItem)more.Menu.Items[0]!).Header);

        UiBreadcrumbEventArgs? chosen = null;
        way.ItemClick += (_, e) => chosen = e;
        ((MenuItem)more.Menu.Items[0]!).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.Equal((places[0], 0), (chosen!.Item, chosen.Index));

        way.Width = 60; // not even for the last
        Wpf.Settle();
        Assert.Equal(5, more.Menu!.Items.Count);
        Assert.True(items[^1].TranslatePoint(new(items[^1].ActualWidth, 0), way).X <= 60.5);

        way.Width = 420;
        while (places.Count > 2) places.RemoveAt(2);
        Wpf.Settle();
        Assert.False(way.HasOverflow);
        Assert.True(((UiBreadcrumbItem)way.ItemContainerGenerator.ContainerFromIndex(0)).Focusable);
    });

    // Data form

    private enum Kind { Contactor, Relay }

    private class Part1
    {
        private int _ways = 3;

        [Category("Part"), Required(ErrorMessage = "Enter a tag."), StringLength(8)] public string Tag { get; set; } = "-K1";
        [Category("Part")] public Kind Kind { get; set; }
        [Category("Order"), DisplayName("Ways")]
        public int Ways { get => _ways; set => _ways = value < 5 ? value : throw new ArgumentException("There are up to 4."); }
        [Category("Order"), DataType(DataType.MultilineText)] public string Note { get; set; } = "";
        [Category("Order")] public int Clamps => Ways * 2;
        [Browsable(false)] public string Hidden { get; set; } = "x";
    }

    private static UiPropertyItem Field(UiDataForm form, string name) => form.Groups.SelectMany(g => g.Items).First(i => i.Name == name);

    [Fact]
    public void Form_has_a_field_for_each_property_in_its_group() => Wpf.Run(window =>
    {
        var form = Show(window, new UiDataForm { Item = new Part1() });
        Assert.Equal(["Part", "Order"], form.Groups.Select(g => g.Name));
        Assert.Equal(["Tag", "Kind"], form.Groups[0].Items.Select(i => i.Name));
        Assert.True(Editor<TextBox>(form, "Note").AcceptsReturn);
        Assert.True(AutomationProperties.GetIsRequiredForForm(Editor<TextBox>(form, "Tag")));
        Assert.True(Editor<TextBox>(form, "Clamps").IsReadOnly);

        form.Properties = "Kind, Tag, Missing";
        Assert.Null(Assert.Single(form.Groups).Name);
        Assert.Equal(["Kind", "Tag"], form.Groups[0].Items.Select(i => i.Name));
        form.Item = null;
        Assert.Empty(form.Groups);
    });

    [Fact]
    public void Form_puts_the_old_values_back() => Wpf.Run(window =>
    {
        var part = new Part1();
        var form = Show(window, new UiDataForm { Item = part });
        var canceled = 0;
        form.Canceled += (_, e) => canceled += e.Item == part ? 1 : 100;
        form.CancelEdit();
        Assert.Equal(0, canceled);
        var (save, cancel) = (Part<Button>(form, "PART_Save"), Part<Button>(form, "PART_Cancel"));
        Assert.False(save.IsEnabled || cancel.IsEnabled);
        Field(form, "Tag").Text = "-K9";
        Field(form, "Ways").Number = 4;
        Assert.Equal(("-K9", 4, true, true), (part.Tag, part.Ways, form.HasChanges, save.IsEnabled));
        Click(cancel);
        Assert.Equal(("-K1", 3, false, 1), (part.Tag, part.Ways, form.HasChanges, canceled));
        Assert.Equal("-K1", Editor<TextBox>(form, "Tag").Text);
    });

    [Fact]
    public void Form_saves_only_what_is_right() => Wpf.Run(window =>
    {
        var part = new Part1();
        var command = new TestCommand();
        var form = Show(window, new UiDataForm { Item = part, SaveCommand = command });
        var saved = 0;
        form.Saved += (_, _) => saved++;
        Field(form, "Tag").Text = "";
        Assert.Equal("Enter a tag.", Field(form, "Tag").Error);
        Assert.False(form.Save());
        Assert.True(form.HasChanges);
        Field(form, "Tag").Text = "-K2";
        Assert.Null(Field(form, "Tag").Error);

        void Stay(object? sender, UiDataFormEventArgs e) => e.Cancel = true;
        form.Saving += Stay;
        Assert.False(form.Save());
        form.Saving -= Stay;
        Assert.True(form.Save());
        Assert.Equal((1, false, part), (saved, form.HasChanges, command.Last));
        form.CancelEdit();
        Assert.Equal("-K2", part.Tag);
    });

    [Fact]
    public void Form_shows_a_refused_value_before_it_saves_the_old_one() => Wpf.Run(window =>
    {
        var part = new Part1();
        var form = Show(window, new UiDataForm { Item = part });
        Field(form, "Tag").Text = "-K2";
        Field(form, "Ways").Number = 7;
        Assert.Equal((3, "There are up to 4."), (part.Ways, Field(form, "Ways").Error));
        Assert.False(form.Save());
        Assert.NotNull(Field(form, "Ways").Error);
        Assert.True(form.Save()); // the user saw it, and the field has the old value
        Assert.Null(Field(form, "Ways").Error);
    });

    private sealed class Order : IEditableObject, INotifyDataErrorInfo
    {
        public List<string> Calls { get; } = [];
        [Browsable(true)] public int First { get; set; } = 1;
        public int Last { get; set; } = 5;
        public void BeginEdit() => Calls.Add("begin");
        public void EndEdit() => Calls.Add("end");
        public void CancelEdit() => Calls.Add("cancel");
        [Browsable(false)] public bool HasErrors => First > Last;
        public event EventHandler<DataErrorsChangedEventArgs>? ErrorsChanged { add { } remove { } }
        public System.Collections.IEnumerable GetErrors(string? name) => HasErrors ? new[] { "First is after last." } : Array.Empty<string>();
    }

    [Fact]
    public void Form_uses_the_editing_and_the_errors_of_the_object() => Wpf.Run(window =>
    {
        var order = new Order();
        var form = Show(window, new UiDataForm { Item = order, Properties = "First,Last" });
        Field(form, "First").Number = 9;
        Field(form, "First").Number = 8;
        Assert.Equal("First is after last.", Field(form, "First").Error);
        Assert.False(form.Save());
        Assert.NotNull(Field(form, "Last").Error);
        Field(form, "Last").Number = 10; // which mends the other field too
        Assert.Null(Field(form, "First").Error);
        Assert.True(form.Save());
        Field(form, "First").Number = 2;
        form.CancelEdit();
        Assert.Equal(["begin", "end", "begin", "cancel"], order.Calls);
    });

    [Fact]
    public void Form_goes_through_a_list_and_saves_on_the_way() => Wpf.Run(window =>
    {
        var parts = new ObservableCollection<Part1> { new() { Tag = "A" }, new() { Tag = "B" }, new() { Tag = "C" } };
        var form = Show(window, new UiDataForm { ItemsSource = parts });
        Assert.Equal("3 in all", form.PositionText);
        Assert.True(form.Next());
        Assert.Equal((parts[0], "1 of 3"), (form.Item, form.PositionText));
        Assert.False(form.Previous());
        var saved = new List<object>();
        form.Saved += (_, e) => saved.Add(e.Item);
        Field(form, "Tag").Text = "";
        Assert.False(form.Next());
        Assert.Equal(parts[0], form.Item);
        Field(form, "Tag").Text = "A2";
        Click(Part<Button>(form, "PART_Next"));
        Assert.Equal((parts[1], "2 of 3"), (form.Item, form.PositionText));
        Assert.Equal([parts[0]], saved);
        parts.RemoveAt(2);
        Assert.Equal("2 of 2", form.PositionText);
        Assert.False(Part<Button>(form, "PART_Next").IsEnabled);
    });

    [Fact]
    public void Form_keeps_right_edits_and_puts_wrong_ones_back_when_another_object_comes() => Wpf.Run(window =>
    {
        var (a, b) = (new Part1(), new Part1());
        var form = Show(window, new UiDataForm { Item = a });
        Field(form, "Tag").Text = "-K5";
        form.Item = b;
        Assert.Equal(("-K5", false), (a.Tag, form.HasChanges));
        Field(form, "Tag").Text = "far too long for this";
        form.Item = a;
        Assert.Equal("-K1", b.Tag);
    });

    [Fact]
    public void Form_puts_as_many_fields_next_to_each_other_as_fit() => Wpf.Run(window =>
    {
        var form = Show(window, new UiDataForm { Item = new Part1(), ColumnWidth = 200, Width = 450, ShowCategories = false });
        double X(string name) => Math.Round(Editor<FrameworkElement>(form, name).TranslatePoint(new(), form).X);
        double Width(string name) => Editor<FrameworkElement>(form, name).ActualWidth;
        Assert.True(X("Tag") < X("Kind"));
        Assert.Equal(X("Tag"), X("Ways"));
        Assert.True(Width("Note") > 2 * Width("Tag"));
        form.Columns = 1;
        Wpf.Settle();
        Assert.Equal(X("Tag"), X("Kind"));
    });

    [Fact]
    public void Typing_makes_save_ready_and_escape_takes_the_text_back() => Wpf.Run(window =>
    {
        var part = new Part1();
        var form = Show(window, new UiDataForm { Item = part });
        window.Activate();
        var tag = Editor<TextBox>(form, "Tag");
        Assert.True(tag.Focus());
        Assert.False(form.HasChanges);
        tag.Text = "-K7";
        Assert.Equal((true, "-K1"), (form.HasChanges, part.Tag));
        Press(tag, Key.Escape);
        Assert.Equal((false, "-K1"), (form.HasChanges, tag.Text));
        tag.Text = "-K8";
        Assert.True(form.Save());
        Assert.Equal("-K8", part.Tag);
        var ways = Editor<UiNumericField>(form, "Ways");
        ways.Focus();
        Assert.False(form.HasChanges);
        ways.Text = "2";
        Assert.True(form.HasChanges);
        Assert.True(form.Save());
        Assert.Equal(2, part.Ways);
    });

    [Fact]
    public void Wizard_saves_a_form_on_its_page() => Wpf.Run(window =>
    {
        var part = new Part1 { Tag = "" };
        var wizard = ThreePages();
        Page(wizard, 0).Content = new UiDataForm { Item = part, ShowButtons = false };
        Show(window, wizard);
        Assert.False(wizard.Next()); // it was empty from the start
        var form = (UiDataForm)Page(wizard, 0).Content;
        Assert.Equal("Enter a tag.", Field(form, "Tag").Error);
        Field(form, "Tag").Text = "-K1";
        Assert.True(wizard.Next());
        Assert.False(form.HasChanges);
    });

    private sealed class TestCommand : ICommand
    {
        public bool Can { get; set; } = true;
        public int Runs { get; private set; }
        public object? Last { get; private set; }
        public event EventHandler? CanExecuteChanged;
        public void Tell() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        public bool CanExecute(object? parameter) => Can;
        public void Execute(object? parameter) => (Runs, Last) = (Runs + 1, parameter);
    }
}
