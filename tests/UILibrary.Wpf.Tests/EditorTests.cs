using System.Collections.ObjectModel;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Tests;

public class EditorTests
{
    private static T Show<T>(Window window, T control) where T : Control
    {
        window.Content = control;
        Wpf.Settle();
        return control;
    }

    private static T Part<T>(Control control, string name) => (T)control.Template.FindName(name, control);
    private static void Click(ButtonBase button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));

    // Masked field

    [Theory]
    [InlineData("000-0000", "5551234", "555-1234", "5551234", true)]
    [InlineData("000-0000", "555-12", "555-12__", "55512", false)]
    [InlineData("000-0000", "5x5", "55_-____", "55", false)]
    [InlineData(">LL-00", "ab12", "AB-12", "AB12", true)]
    [InlineData("+1 (000)", "+1 (415)", "+1 (415)", "415", true)]
    public void Mask_takes_what_fits(string mask, string typed, string text, string value, bool complete) => Wpf.Run(window =>
    {
        var field = Show(window, new UiMaskedField { Mask = mask });
        Assert.Equal("", field.Text); // so that the placeholder shows
        field.Type(typed);
        Assert.Equal((text, value, complete), (field.Text, field.Value, field.IsComplete));
    });

    [Fact]
    public void Mask_goes_to_the_next_part_on_its_separator_and_reads_its_own_value_back() => Wpf.Run(window =>
    {
        var field = Show(window, new UiMaskedField { Mask = "099.099.099.099", IncludeLiterals = true });
        field.Type("10.0.12.7");
        var (text, value) = (field.Text, field.Value);
        Assert.Equal("10_.0__.12_.7__", text);
        field.Value = "";
        Assert.Equal("", field.Text);
        field.Value = value;
        Assert.Equal(text, field.Text);
        Assert.True(field.IsComplete);
    });

    [Fact]
    public void Mask_keeps_a_gap_in_its_value() => Wpf.Run(window =>
    {
        var field = Show(window, new UiMaskedField { Mask = "000-000", Value = "123456" });
        field.CaretIndex = 2;
        field.Erase(forward: false);
        Assert.Equal("1_3-456", field.Text);
        var gap = field.Value;
        field.Value = "";
        field.Value = gap;
        Assert.Equal("1_3-456", field.Text);
        Assert.False(field.IsComplete);
    });

    [Fact]
    public void Mask_erases_a_selection_and_types_over_it() => Wpf.Run(window =>
    {
        var field = Show(window, new UiMaskedField { Mask = "000-000", Value = "123456" });
        field.Select(1, 4);
        field.Type("9");
        Assert.Equal("19_-_56", field.Text);
        Assert.Equal(2, field.CaretIndex);
        field.IsReadOnly = true;
        field.Type("8");
        Assert.Equal("19_-_56", field.Text);
    });

    [Fact]
    public void Text_set_from_outside_is_fitted_into_the_mask() => Wpf.Run(window =>
    {
        var field = Show(window, new UiMaskedField { Mask = "000-000" });
        field.Text = "a12b3";
        Assert.Equal(("123-___", "123"), (field.Text, field.Value));
        var plain = Show(window, new UiMaskedField());
        plain.Text = "any";
        Assert.Equal("any", plain.Value);
    });

    // Range slider

    [Fact]
    public void Range_keeps_its_order_and_its_limits_in_any_order_of_setting() => Wpf.Run(window =>
    {
        var slider = Show(window, new UiRangeSlider { LowerValue = 250, UpperValue = 300, Minimum = 200, Maximum = 400 });
        Assert.Equal((250, 300), (slider.LowerValue, slider.UpperValue));
        slider.UpperValue = 220;
        Assert.Equal((220, 220), (slider.LowerValue, slider.UpperValue));
        slider.UpperValue = 900;
        Assert.Equal((250, 400), (slider.LowerValue, slider.UpperValue));
    });

    [Fact]
    public void Range_moves_by_steps_and_not_past_the_other_end() => Wpf.Run(window =>
    {
        var slider = Show(window, new UiRangeSlider { Minimum = -40, Maximum = 60, Step = 5, LowerValue = -10, UpperValue = 40 });
        var changes = 0;
        slider.RangeChanged += (_, _) => changes++;
        slider.Move(false, 13);
        Assert.Equal(15, slider.LowerValue);
        slider.Move(false, 55);
        Assert.Equal(40, slider.LowerValue);
        slider.Move(true, 0);
        Assert.Equal(40, slider.UpperValue);
        Assert.Equal(2, changes);
    });

    [Fact]
    public void Range_thumbs_follow_a_drag_and_can_leave_the_far_end() => Wpf.Run(window =>
    {
        var slider = Show(window, new UiRangeSlider { Width = 216, UpperValue = 50 }); // two pixels for one, with thumbs of 16
        var (lower, upper) = (Part<Thumb>(slider, "PART_Lower"), Part<Thumb>(slider, "PART_Upper"));
        Assert.Equal(100, upper.Margin.Left, 1.0);
        upper.RaiseEvent(new DragDeltaEventArgs(20, 0) { RoutedEvent = Thumb.DragDeltaEvent });
        Assert.Equal(60, slider.UpperValue);
        Assert.Equal(120, upper.Margin.Left, 1.0);
        slider.UpperValue = slider.LowerValue = 100;
        Assert.True(Panel.GetZIndex(lower) > Panel.GetZIndex(upper));
    });

    // Multi-select

    [Fact]
    public void Multi_select_changes_the_bound_list_and_follows_it() => Wpf.Run(window =>
    {
        var chosen = new ObservableCollection<string> { "UL" };
        var field = Show(window, new UiMultiSelectField { ItemsSource = new[] { "CE", "UL", "CSA" }, SelectedItems = chosen });
        Assert.Equal([false, true, false], field.Choices.Select(c => c.IsSelected));
        field.Choices[0].IsSelected = true;
        Assert.Equal(["UL", "CE"], chosen);
        Wpf.Settle();
        var remove = Wpf.Descendants(Part<ItemsControl>(field, "PART_Tags")).OfType<Button>().First();
        Click(remove);
        Assert.Equal(["CE"], chosen);
        chosen.Add("CSA");
        Assert.Equal(["CE", "CSA"], field.SelectedChoices.Select(c => c.Text));
        Assert.True(field.Choices[2].IsSelected);
    });

    [Fact]
    public void Multi_select_searches_and_selects_what_is_found() => Wpf.Run(window =>
    {
        var field = Show(window, new UiMultiSelectField { DisplayMember = nameof(Uri.Host), ItemsSource = new[] { new Uri("http://one.test"), new Uri("http://two.test"), new Uri("http://stone.test") } });
        field.SearchText = "ONE";
        field.SelectAll();
        Assert.Equal(["one.test", "stone.test"], field.SelectedChoices.Select(c => c.Text));
        field.SearchText = "";
        Assert.Equal([true, false, true], field.Choices.Select(c => c.IsSelected));
        field.Clear();
        Assert.Empty(field.SelectedItems!);
    });

    [Fact]
    public void Multi_select_leaves_a_fixed_list_alone() => Wpf.Run(window =>
    {
        var field = Show(window, new UiMultiSelectField { ItemsSource = new[] { "CE", "UL" }, SelectedItems = new[] { "CE" } });
        field.Choices[1].IsSelected = true;
        Assert.False(field.Choices[1].IsSelected);
        Assert.Equal(["CE"], field.SelectedChoices.Select(c => c.Text));
    });

    [Fact]
    public void Drop_downs_open_with_working_templates() => Wpf.Run(window =>
    {
        var choice = new UiMultiSelectField { ItemsSource = new[] { "CE", "UL" }, ShowSearch = true };
        var color = new UiColorField { Value = Colors.Red };
        window.Content = new StackPanel { Children = { choice, color } };
        Wpf.Settle();
        choice.IsDropDownOpen = true;
        Wpf.Settle();
        var box = Wpf.Descendants(Part<Popup>(choice, "PART_Popup").Child).OfType<CheckBox>().First();
        box.IsChecked = true;
        Assert.Equal("CE", choice.SelectedItems![0]);
        choice.IsDropDownOpen = false;
        color.IsDropDownOpen = true;
        Wpf.Settle();
        Click(Wpf.Descendants(Part<ItemsControl>(color, "PART_Palette")).OfType<Button>().First());
        Assert.Equal(Colors.Black, color.Value);
        Assert.False(color.IsDropDownOpen);
    });

    // Color

    [Theory]
    [InlineData("#2a6fdb", "#FF2A6FDB")]
    [InlineData("2A6FDB", "#FF2A6FDB")]
    [InlineData("#f00", "#FFFF0000")]
    [InlineData(" teal ", "#FF008080")]
    [InlineData("nothing", null)]
    [InlineData("#12", null)]
    [InlineData("Transparent", null)]
    [InlineData("ContextColor file.icc 1.0", null)]
    public void Color_reads_codes_and_names(string text, string? expected) =>
        Assert.Equal(expected, UiColorField.TryParse(text, out var color) ? color.ToString() : null);

    [Fact]
    public void Color_goes_through_hsv_unchanged()
    {
        foreach (var color in UiColorField.DefaultPalette.Concat([Colors.Red, Colors.Lime, Colors.Blue, Colors.Olive, Colors.White]))
        {
            var (h, s, v) = UiColorField.ToHsv(color);
            Assert.Equal(color, UiColorField.FromHsv(h, s, v));
        }
        Assert.Equal(UiColorField.DefaultPalette.Count, UiColorField.DefaultPalette.Distinct().Count());
    }

    [Fact]
    public void Color_reverts_bad_text_and_keeps_the_hue_through_grey() => Wpf.Run(window =>
    {
        var field = Show(window, new UiColorField { Value = Colors.Blue });
        var text = Part<TextBox>(field, "PART_Text");
        text.Text = "blurple";
        field.Commit();
        Assert.Equal((Colors.Blue, "#0000FF"), (field.Value, text.Text));
        var saturation = Part<Slider>(field, "PART_Saturation");
        saturation.Value = 0;
        Assert.Equal(Colors.White, field.Value);
        saturation.Value = 100;
        Assert.Equal(Colors.Blue, field.Value);
        text.Text = "";
        field.Commit();
        Assert.Null(field.Value);
    });

    // Accordion

    [Fact]
    public void Accordion_keeps_one_section_open() => Wpf.Run(window =>
    {
        var inner = new Expander { Header = "Inner" };
        UiAccordionItem a = new() { Header = "A", IsExpanded = true, Content = inner }, b = new() { Header = "B", IsExpanded = true }, c = new() { Header = "C" };
        var accordion = Show(window, new UiAccordion { Items = { a, b, c } });
        Assert.Equal([true, false, false], new[] { a, b, c }.Select(s => s.IsExpanded));
        inner.IsExpanded = true;
        Assert.True(a.IsExpanded);
        c.IsExpanded = true;
        Assert.Equal([false, false, true], new[] { a, b, c }.Select(s => s.IsExpanded));
        accordion.AllowMultiple = true;
        a.IsExpanded = true;
        Assert.True(c.IsExpanded);
        accordion.AllowMultiple = false;
        Assert.Equal([true, false, false], new[] { a, b, c }.Select(s => s.IsExpanded));
    });

    [Fact]
    public void Accordion_makes_sections_from_a_source() => Wpf.Run(window =>
    {
        var accordion = Show(window, new UiAccordion { ItemsSource = new[] { "One", "Two" } });
        var section = (UiAccordionItem)accordion.ItemContainerGenerator.ContainerFromIndex(1);
        Assert.Equal(("Two", "Two"), (section.Header, section.Content));
    });

    // Property grid

    private enum Mode { Off, On }

    private sealed class Device : INotifyPropertyChanged, IDataErrorInfo
    {
        private string _tag = "-K1";
        [Category("Name"), DisplayName("Device tag")] public string Tag { get => _tag; set => _tag = value.StartsWith('-') ? value : throw new ArgumentException("Start with a hyphen"); }
        [Category("Data")] public int Poles { get; set; } = 3;
        [Category("Data"), Range(0, 10)] public double Current { get; set; } = 9.5;
        [Category("Data")] public double? Limit { get; set; } = 1;
        [Category("Data")] public Mode Mode { get; set; }
        [Category("Data")] public bool Live { get; set; }
        [Category("Data")] public Color Color { get; set; } = Colors.Red;
        [Category("Data")] public DateTime Date { get; set; } = new(2027, 1, 14);
        [Category("Data")] public TimeSpan Delay { get; set; } = TimeSpan.FromSeconds(5);
        [Category("Data")] public string Twice => Poles * 2 + "";
        [Browsable(false)] public int Hidden { get; set; }
        [Browsable(false)] public string Error => "";
        public string this[string column] => column == nameof(Poles) && Poles == 7 ? "Odd choice" : "";
        public event PropertyChangedEventHandler? PropertyChanged;
        public void Tell(string name) => PropertyChanged?.Invoke(this, new(name));
    }

    private static UiPropertyItem Item(UiPropertyGrid grid, string name) => grid.Groups.SelectMany(g => g.Items).Single(i => i.Name == name);

    [Fact]
    public void Property_grid_has_an_editor_for_each_type_that_writes_back() => Wpf.Run(window =>
    {
        var device = new Device();
        var grid = Show(window, new UiPropertyGrid { SelectedObject = device });
        Assert.Equal(["Name", "Data"], grid.Groups.Select(g => g.Name));
        Assert.DoesNotContain(grid.Groups.SelectMany(g => g.Items), i => i.Name == nameof(Device.Hidden));
        T Editor<T>(string name) where T : Control => Wpf.Descendants(grid).OfType<T>().First(c => (c.DataContext as UiPropertyItem)?.Name == name);
        Editor<UiNumericField>("Poles").Value = 4;
        Editor<UiNumericField>("Current").Value = 25; // held to the range
        Editor<UiNumericField>("Limit").Value = null;
        Editor<UiComboField>("Mode").SelectedItem = Mode.On;
        Editor<UiToggleSwitch>("Live").IsChecked = true;
        Editor<UiColorField>("Color").Value = Colors.Lime;
        Editor<UiDateField>("Date").SelectedDate = new DateTime(2027, 2, 1);
        var delay = Editor<TextBox>("Delay");
        delay.Text = "00:01:00";
        delay.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        Assert.Equal((4, 10.0, null, Mode.On, true, Colors.Lime, new DateTime(2027, 2, 1), TimeSpan.FromMinutes(1)),
            (device.Poles, device.Current, device.Limit, device.Mode, device.Live, device.Color, device.Date, device.Delay));
        Assert.Equal("8", Editor<TextBox>("Twice").Text); // follows Poles, although the object told nothing
        Assert.True(Editor<TextBox>("Twice").IsReadOnly);
    });

    [Fact]
    public void Property_grid_shows_why_a_value_was_refused_and_keeps_the_old_one() => Wpf.Run(window =>
    {
        var device = new Device();
        var grid = Show(window, new UiPropertyGrid { SelectedObject = device });
        var edits = new List<string>();
        grid.PropertyValueChanged += (_, e) => edits.Add($"{e.Item.Name} {e.OldValue} {e.NewValue}");
        var tag = Item(grid, "Tag");
        tag.Text = "K2";
        Assert.Equal(("-K1", "Start with a hyphen"), (tag.Text, tag.Error));
        tag.Text = "-K2";
        Assert.Equal(("-K2", null), (device.Tag, tag.Error));
        var poles = Item(grid, "Poles");
        poles.Number = 2.5m;
        Assert.NotNull(poles.Error);
        poles.Number = null;
        Assert.NotNull(poles.Error);
        poles.Number = 7;
        Assert.Equal((7, "Odd choice"), (device.Poles, poles.Error));
        Item(grid, "Delay").Text = "soon";
        Assert.NotNull(Item(grid, "Delay").Error);
        Assert.Equal(["Tag -K1 -K2", "Poles 3 7"], edits);
    });

    [Fact]
    public void Property_grid_follows_the_object_and_lets_go_of_the_last_one() => Wpf.Run(window =>
    {
        var device = new Device();
        var grid = Show(window, new UiPropertyGrid { SelectedObject = device });
        var field = Wpf.Descendants(grid).OfType<UiNumericField>().First(f => ((UiPropertyItem)f.DataContext).Name == "Poles");
        device.Poles = 5;
        device.Tell(nameof(Device.Poles));
        Assert.Equal(5, field.Value);
        grid.SelectedObject = null;
        Assert.Empty(grid.Groups);
        device.Tell("");
    });

    [Fact]
    public void Property_grid_searches_and_remembers_closed_groups() => Wpf.Run(window =>
    {
        var grid = Show(window, new UiPropertyGrid { SelectedObject = new Device() });
        grid.Groups[1].IsExpanded = false;
        grid.SearchText = "pol";
        Assert.Equal("Poles", Assert.Single(Assert.Single(grid.Groups).Items).Name);
        Assert.True(grid.Groups[0].IsExpanded);
        grid.SearchText = "";
        grid.SelectedObject = new Device();
        Assert.Equal([true, false], grid.Groups.Select(g => g.IsExpanded));
        grid.ShowCategories = false;
        Wpf.Settle();
        Assert.Null(Assert.Single(grid.Groups).Name);
        Assert.Contains(Wpf.Descendants(grid).OfType<UiNumericField>(), f => f.IsVisible);
        grid.IsReadOnly = true;
        Item(grid, "Poles").Number = 9;
        Assert.Equal(3m, Item(grid, "Poles").Number);
    });

    [Fact]
    public void Property_grid_takes_editors_of_the_app() => Wpf.Run(window =>
    {
        var template = new DataTemplate { VisualTree = new FrameworkElementFactory(typeof(Slider)) };
        template.VisualTree.SetBinding(RangeBase.ValueProperty, new Binding("Number"));
        var grid = Show(window, new UiPropertyGrid { SelectedObject = new Device(), Editors = { new UiPropertyEditor { PropertyName = "Current", Template = template } } });
        Assert.Equal(9.5, Assert.Single(Wpf.Descendants(grid).OfType<Slider>()).Value);
    });
}
