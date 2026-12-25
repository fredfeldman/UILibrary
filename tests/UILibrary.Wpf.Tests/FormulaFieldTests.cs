using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Formulas;

namespace UILibrary.Wpf.Tests;

public class FormulaFieldTests
{
    private sealed class Device : INotifyPropertyChanged
    {
        private string _rule = "";
        public string Rule { get => _rule; set { _rule = value; PropertyChanged?.Invoke(this, new(nameof(Rule))); } }
        public event PropertyChangedEventHandler? PropertyChanged;
    }

    private static UiFormulaField Show(Window window, string text = "", bool focus = true)
    {
        var field = new UiFormulaField
        {
            Label = "Rule", Width = 400, HorizontalAlignment = HorizontalAlignment.Left, Text = text,
            Names = new ObservableCollection<FormulaName> { new("Load", 12.5m, "In A"), new("Loss", 2), new("Cable length", null, "In m") },
        };
        window.Content = new StackPanel { Children = { field, new TextBox() } };
        Wpf.Settle();
        if (focus) Assert.True(field.Focus() && field.IsKeyboardFocused);
        field.CaretIndex = field.Text.Length;
        return field;
    }

    private static void Type(UiFormulaField field, string text)
    {
        foreach (var letter in text) TextCompositionManager.StartComposition(new TextComposition(InputManager.Current, field, letter.ToString()));
        Wpf.Settle();
    }

    private static bool Press(UIElement target, Key key)
    {
        var e = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(target)!, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
        target.RaiseEvent(e);
        Wpf.Settle();
        return e.Handled;
    }

    private static string[] Lines(UiFormulaField field) => field.IsDropDownOpen ? [.. field.Suggestions.Select(s => s.Label)] : [];
    private static ListBox List(UiFormulaField field) => (ListBox)field.Template.FindName("PART_List", field);
    private static FieldChrome Chrome(UiFormulaField field) => (FieldChrome)field.Template.FindName("Chrome", field);

    [Fact]
    public void The_result_follows_the_text_and_the_values() => Wpf.Run(window =>
    {
        var field = Show(window, "Load * 2", focus: false);
        Assert.Equal((25.0, "= 25"), (field.Result, field.ResultText));
        var names = (ObservableCollection<FormulaName>)field.Names!;
        names[0].Value = 4;
        Assert.Equal(8.0, field.Result);
        field.ResultFormat = "0.00";
        field.Unit = "A";
        Assert.Equal("= 8.00 A", field.ResultText);
        field.Text = "[Cable length] * 2";
        Assert.Equal((null, null, null), (field.Result, field.ResultText, field.Mistake));
        Assert.NotNull(field.Formula);
        names[2].Value = 5;
        Assert.Equal(10.0, field.Result);
        names.RemoveAt(2);
        Assert.Contains("Cable length", field.MistakeText);
        Assert.Null(field.Formula);
        field.Text = "Load > 3";
        Assert.Equal("= true", field.ResultText);
        field.ShowResult = false;
        Assert.Equal((true, null), (field.Result, field.ResultText));
        field.Text = " ";
        Assert.Equal((null, null, null), (field.Formula, field.Result, field.Mistake));
    });

    [Fact]
    public void A_mistake_shows_under_the_field_after_an_error_of_the_app() => Wpf.Run(window =>
    {
        var field = Show(window, "Load / 0", focus: false);
        field.HelperText = "Help";
        Assert.Equal((true, "A division by zero has no result."), (Chrome(field).HasError, Chrome(field).Message));
        Assert.Equal("A division by zero has no result.", AutomationProperties.GetItemStatus(field));
        field.ErrorText = "From the app";
        Assert.Equal("From the app", Chrome(field).Message);
        field.ErrorText = null;
        field.Text = "Load";
        Assert.Equal((false, "Help"), (Chrome(field).HasError, Chrome(field).Message));
        Assert.Equal("= 12.5", AutomationProperties.GetItemStatus(field));
        field.ResultKind = FormulaResultKind.Text;
        Assert.Contains("has to be a text", Chrome(field).Message);
        field.Text = "\"a\"";
        Assert.False(Chrome(field).HasError);
        // A name is wrong also in the way that is not taken.
        field.Text = "IF(TRUE, \"a\", Nobody)";
        Assert.Contains("Nobody", Chrome(field).Message);
    });

    [Fact]
    public void While_typing_it_does_not_complain_about_what_is_only_not_finished() => Wpf.Run(window =>
    {
        var field = Show(window);
        Type(field, "Load * ");
        Assert.True(field.Mistake!.IsUnfinished);
        Assert.Null(field.MistakeText);
        Type(field, "Lo"); // may get to be Loss
        Assert.NotNull(field.Mistake);
        Assert.Null(field.MistakeText);
        Type(field, "x + 1");
        Assert.Contains("Lox", field.MistakeText);
        field.Text = "Load *";
        ((StackPanel)window.Content).Children[1].Focus();
        Wpf.Settle();
        Assert.Contains("missing", field.MistakeText);
    });

    [Fact]
    public void The_list_has_names_first_and_takes_with_Tab_or_Enter() => Wpf.Run(window =>
    {
        var field = Show(window);
        Type(field, "2 * lo");
        Assert.Equal(["Load", "Loss", "LOG()", "LOWER()"], Lines(field)[..4]);
        Assert.Equal(0, List(field).SelectedIndex);
        Assert.True(Press(field, Key.Down));
        Assert.True(Press(field, Key.Tab));
        Assert.Equal(("2 * Loss", 8, false), (field.Text, field.CaretIndex, field.IsDropDownOpen));
        Type(field, " + cab");
        Assert.True(Press(field, Key.Enter));
        Assert.Equal("2 * Loss + [Cable length]", field.Text);
        field.Undo();
        Assert.Equal("2 * Loss + cab", field.Text);
        // Nothing to take: the keys do what they always do.
        Press(field, Key.Escape);
        Assert.False(Press(field, Key.Enter));
        Assert.False(Press(field, Key.Tab));
    });

    [Fact]
    public void A_function_comes_with_brackets_and_a_hint() => Wpf.Run(window =>
    {
        var field = Show(window);
        Type(field, "rou");
        Assert.Equal(["ROUND()", "ROUNDDOWN()", "ROUNDUP()"], Lines(field));
        Assert.StartsWith("ROUND(number, [digits])", field.Hint);
        Press(field, Key.Enter);
        Assert.Equal(("ROUND()", 6), (field.Text, field.CaretIndex));
        Assert.True(field.IsDropDownOpen);
        Assert.Empty(field.Suggestions);
        Assert.StartsWith("ROUND(", field.Hint);
        Type(field, "Load, MAX(1, 2");
        Assert.StartsWith("MAX(", field.Hint);
        Type(field, ")");
        Assert.StartsWith("ROUND(", field.Hint);
        field.CaretIndex = field.Text.Length;
        Wpf.Settle();
        Assert.Null(field.Hint);
        Assert.False(field.IsDropDownOpen);
        // The brackets are there already.
        field.Text = "ROUN(1)";
        field.CaretIndex = 4;
        field.Suggest(true);
        Press(field, Key.Enter);
        Assert.Equal(("ROUND(1)", 6), (field.Text, field.CaretIndex));
    });

    [Fact]
    public void No_list_inside_of_texts_and_numbers_and_after_a_whole_name() => Wpf.Run(window =>
    {
        var field = Show(window);
        Type(field, "\"lo");
        Assert.Empty(Lines(field));
        field.Text = "";
        Type(field, "1e");
        Assert.Empty(Lines(field));
        field.Text = "";
        Type(field, "Load");
        Assert.Empty(Lines(field));
        field.Text = "";
        Type(field, "[ca");
        Assert.Equal(["Cable length"], Lines(field));
        Press(field, Key.Tab);
        Assert.Equal("[Cable length]", field.Text);
        // In the middle, the whole name gives way.
        field.Text = "Lo + 1";
        field.CaretIndex = 1;
        field.Suggest(true);
        Press(field, Key.Tab);
        Assert.Equal("Load + 1", field.Text);
    });

    [Fact]
    public void The_list_closes_when_the_caret_or_the_focus_leaves_and_stays_shut_when_read_only() => Wpf.Run(window =>
    {
        var field = Show(window, "1 + ");
        Type(field, "Lo");
        Assert.True(field.IsDropDownOpen);
        field.CaretIndex = 0;
        Wpf.Settle();
        Assert.False(field.IsDropDownOpen);
        Press(field, Key.F4);
        Assert.True(field.IsDropDownOpen);
        ((StackPanel)window.Content).Children[1].Focus();
        Wpf.Settle();
        Assert.False(field.IsDropDownOpen);
        field.Focus();
        field.IsReadOnly = true;
        Press(field, Key.F4);
        Assert.False(field.IsDropDownOpen);
    });

    [Fact]
    public void A_binding_gets_the_text_with_Enter() => Wpf.Run(window =>
    {
        var device = new Device { Rule = "1" };
        var field = Show(window);
        field.SetBinding(TextBox.TextProperty, new Binding(nameof(Device.Rule)) { Source = device });
        field.CaretIndex = 1;
        Type(field, " + ");
        Assert.Equal("1", device.Rule);
        Press(field, Key.Enter);
        Assert.Equal("1 + ", device.Rule);
        Assert.NotNull(field.MistakeText);
    });

    [Fact]
    public void Brackets_at_the_caret_find_each_other() => Wpf.Run(window =>
    {
        var field = Show(window, "MAX((1 + 2), \")\")");
        Assert.Equal((3, 16), field.BracketsAtCaret());
        field.CaretIndex = 5;
        Assert.Equal((4, 10), field.BracketsAtCaret());
        field.CaretIndex = 8;
        Assert.Null(field.BracketsAtCaret());
        field.Text = "(1";
        field.CaretIndex = 0;
        Assert.Null(field.BracketsAtCaret());
    });

    [Fact]
    public void Names_that_outlive_the_field_do_not_keep_it() => Wpf.Run(window =>
    {
        var names = new ObservableCollection<FormulaName> { new("Load", 1) };
        var kept = Make();
        window.Content = null;
        Wpf.Settle();
        for (var i = 0; i < 5 && kept.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            Wpf.Settle();
        }
        Assert.False(kept.IsAlive);
        names[0].Value = 2;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        WeakReference Make()
        {
            var field = new UiFormulaField { Names = names, Text = "Load" };
            window.Content = field;
            Wpf.Settle();
            return new WeakReference(field);
        }
    });
}
