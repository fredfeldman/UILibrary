using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using Microsoft.Win32;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Tests;

public sealed class PathAndTimeTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("uilibrary-").FullName;
    private string File1 => Path.Combine(_folder, "panel.dwg");

    public PathAndTimeTests() => File.WriteAllText(File1, "");
    public void Dispose() => Directory.Delete(_folder, true);

    private static T Show<T>(Window window, T control) where T : Control
    {
        window.Content = control;
        Wpf.Settle();
        return control;
    }

    private static T Part<T>(Control control, string name) => (T)control.Template.FindName(name, control);
    private static void Click(ButtonBase button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));

    private static void Press(UIElement target, Key key)
    {
        var source = PresentationSource.FromVisual(target)!;
        var e = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
        target.RaiseEvent(e);
        if (!e.Handled) target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
    }

    /// <summary>The check for a path runs on another thread.</summary>
    private static void WaitFor(Func<bool> done)
    {
        for (var watch = Stopwatch.StartNew(); !done() && watch.Elapsed < TimeSpan.FromSeconds(10);)
        {
            Thread.Sleep(5);
            Wpf.Settle();
        }
        Assert.True(done());
    }

    // Path field

    private sealed class Picker : UiPathField
    {
        public string? Answer;
        public CommonItemDialog? Shown;
        protected override string? ShowDialog(CommonItemDialog dialog)
        {
            Shown = dialog;
            return Answer;
        }
    }

    private sealed class Job
    {
        public string Drawing { get; set; } = "";
        public TimeOnly? Start { get; set; }
    }

    private static void Bind(Picker field, Job job, UpdateSourceTrigger trigger = UpdateSourceTrigger.Default) =>
        field.SetBinding(TextBox.TextProperty, new Binding("Drawing") { Source = job, UpdateSourceTrigger = trigger });

    [Fact]
    public void Browse_button_and_key_write_the_choice_to_the_bound_property_at_once() => Wpf.Run(window =>
    {
        var job = new Job();
        var field = new Picker { Label = "Drawing", Filter = "Drawings (*.dwg)|*.dwg" };
        Bind(field, job);
        Show(window, field);
        Click(Part<Button>(field, "PART_Browse"));
        Assert.Equal("", field.Text); // the dialog was canceled
        Assert.Equal("Drawing", field.Shown!.Title);
        field.Answer = File1;
        Press(field, Key.F4);
        Assert.Equal((File1, File1), (field.Text, job.Drawing));
        field.IsReadOnly = true;
        field.Shown = null;
        field.Browse();
        Assert.Null(field.Shown);
    });

    [Fact]
    public void Explicit_binding_waits_for_the_app() => Wpf.Run(window =>
    {
        var job = new Job();
        var field = new Picker { Answer = File1 };
        Bind(field, job, UpdateSourceTrigger.Explicit);
        Show(window, field).Browse();
        Assert.Equal((File1, ""), (field.Text, job.Drawing));
    });

    [Fact]
    public void Dialog_fits_the_kind_and_starts_at_the_path() => Wpf.Run(window =>
    {
        var field = Show(window, new UiPathField { Text = File1, DialogTitle = "Choose", StartFolder = Path.GetTempPath() });
        var open = Assert.IsType<OpenFileDialog>(field.CreateDialog());
        Assert.Equal((_folder, "panel.dwg", "Choose"), (open.InitialDirectory, open.FileName, open.Title));

        field.Kind = UiPathKind.SaveFile;
        field.Text = Path.Combine(_folder, "gone", "further", "new.dwg"); // the nearest folder that is there
        var save = Assert.IsType<SaveFileDialog>(field.CreateDialog());
        Assert.Equal((_folder, "new.dwg"), (save.InitialDirectory, save.FileName));

        field.Kind = UiPathKind.Folder;
        field.Text = _folder;
        Assert.Equal(_folder, Assert.IsType<OpenFolderDialog>(field.CreateDialog()).InitialDirectory);

        field.Kind = UiPathKind.OpenFile;
        foreach (var text in new[] { "", "panel.dwg", "a<b>|?.dwg", "\"" })
        {
            field.Text = text;
            Assert.Equal(Path.GetTempPath(), field.CreateDialog().InitialDirectory);
        }
    });

    [Fact]
    public void Missing_path_is_an_error_that_leaves_the_error_of_the_app_alone() => Wpf.Run(window =>
    {
        var field = Show(window, new UiPathField { MustExist = true, Text = Path.Combine(_folder, "none.dwg") });
        WaitFor(() => field.ErrorText == "This file does not exist");
        field.Text = File1;
        WaitFor(() => field.ErrorText is null);
        field.Kind = UiPathKind.Folder;
        WaitFor(() => field.ErrorText == "This folder does not exist");
        field.Text = _folder;
        WaitFor(() => field.ErrorText is null);
        field.Kind = UiPathKind.SaveFile;
        field.Text = Path.Combine(_folder, "new.dwg"); // may be new, in a folder that is there
        Thread.Sleep(50);
        Wpf.Settle();
        Assert.Null(field.ErrorText);
        field.Text = Path.Combine(_folder, "none", "new.dwg");
        WaitFor(() => field.ErrorText == "This folder does not exist");
        field.MustExist = false;
        Assert.Null(field.ErrorText);

        field.ErrorText = "Locked by Kim";
        field.MustExist = true;
        Thread.Sleep(50);
        Wpf.Settle();
        Assert.Equal("Locked by Kim", field.ErrorText);
    });

    [Fact]
    public void Quotes_of_a_copied_path_go_away() => Wpf.Run(window =>
    {
        var job = new Job();
        var field = new Picker();
        Bind(field, job);
        Show(window, field).Text = $" \"{File1}\" ";
        Press(field, Key.Enter);
        Assert.Equal((File1, File1), (field.Text, job.Drawing));
    });

    [Fact]
    public void Drop_takes_a_file_or_a_folder_as_the_kind_says() => Wpf.Run(window =>
    {
        var field = Show(window, new UiPathField());
        var data = new DataObject(DataFormats.FileDrop, new[] { _folder, File1 });
        Assert.Equal(File1, field.Dropped(data));
        field.Kind = UiPathKind.Folder;
        Assert.Equal(_folder, field.Dropped(data));
        Assert.Null(field.Dropped(new DataObject(DataFormats.FileDrop, new[] { File1 })));
        field.IsReadOnly = true;
        Assert.Null(field.Dropped(data));
    });

    // Time field

    [Theory]
    [InlineData("9", "09:00:00")]
    [InlineData("930", "09:30:00")]
    [InlineData("0930", "09:30:00")]
    [InlineData("1745", "17:45:00")]
    [InlineData("9:30", "09:30:00")]
    [InlineData(" 9.30 ", "09:30:00")]
    [InlineData("9h30", "09:30:00")]
    [InlineData("9h", "09:00:00")]
    [InlineData("9 pm", "21:00:00")]
    [InlineData("930p", "21:30:00")]
    [InlineData("9:30 P.M.", "21:30:00")]
    [InlineData("9:30:15 am", "09:30:15")]
    [InlineData("12 am", "00:00:00")]
    [InlineData("12 pm", "12:00:00")]
    [InlineData("0:05", "00:05:00")]
    [InlineData("23:59:59", "23:59:59")]
    [InlineData("24:00", null)]
    [InlineData("9:60", null)]
    [InlineData("13 pm", null)]
    [InlineData("0 am", null)]
    [InlineData("93", null)]
    [InlineData("12345", null)]
    [InlineData("noon", null)]
    [InlineData("-1", null)]
    public void Time_reads_short_forms(string text, string? expected)
    {
        foreach (var culture in new[] { "en-US", "de-DE", "fr-FR", "fi-FI", "" })
            Assert.Equal(expected, UiTimeField.TryParse(text, null, CultureInfo.GetCultureInfo(culture), out var time) ? time.ToString("HH:mm:ss", CultureInfo.InvariantCulture) : null);
    }

    [Fact]
    public void Time_reads_what_it_shows_in_every_culture()
    {
        TimeOnly[] times = [new(0, 0), new(9, 5), new(12, 0), new(21, 30)];
        foreach (var culture in CultureInfo.GetCultures(CultureTypes.SpecificCultures))
            foreach (var time in times)
            {
                var text = time.ToString("t", culture);
                Assert.True(UiTimeField.TryParse(text, null, culture, out var read) && read == time, $"{culture.Name}: {text}");
            }
    }

    [Fact]
    public void Time_commits_reverts_and_keeps_hidden_seconds() => Wpf.Run(window =>
    {
        var job = new Job { Start = new(9, 30, 15) };
        var field = new UiTimeField { Format = "HH:mm" };
        field.SetBinding(UiTimeField.ValueProperty, new Binding("Start") { Source = job });
        Show(window, field);
        var changes = new List<TimeOnly?>();
        field.ValueChanged += (_, e) => changes.Add(e.NewValue);
        var text = Part<TextBox>(field, "PART_Text");
        Assert.Equal("09:30", text.Text);
        Press(text, Key.Enter);
        Assert.Equal(new TimeOnly(9, 30, 15), job.Start);
        text.Text = "later";
        Press(text, Key.Enter);
        Assert.Equal(("09:30", new TimeOnly(9, 30, 15)), (text.Text, job.Start));
        text.Text = "7";
        Press(text, Key.Escape);
        Assert.Equal("09:30", text.Text);
        text.Text = "545 pm";
        Press(text, Key.Enter);
        Assert.Equal(("17:45", new TimeOnly(17, 45)), (text.Text, job.Start));
        text.Text = "";
        Press(text, Key.Enter);
        Assert.Null(job.Start);
        Assert.Equal([new TimeOnly(17, 45), null], changes);
    });

    [Fact]
    public void Time_steps_along_the_list_and_stays_in_range() => Wpf.Run(window =>
    {
        var field = Show(window, new UiTimeField { Minimum = new(7, 15), Maximum = new(9, 0), Step = TimeSpan.FromMinutes(30), Value = new(8, 0) });
        TimeOnly? After(Action act) { act(); return field.Value; }
        Assert.Equal(new TimeOnly(8, 15), After(() => field.Move(1)));
        Assert.Equal(new TimeOnly(8, 45), After(() => field.Move(1)));
        Assert.Equal(new TimeOnly(8, 45), After(() => field.Move(1))); // the last one: 9:15 is too late
        Assert.Equal(new TimeOnly(8, 15), After(() => field.Move(-1)));
        field.Value = new(8, 20);
        Assert.Equal(new TimeOnly(8, 15), After(() => field.Move(-1)));
        Assert.Equal(new TimeOnly(9, 0), After(() => field.MoveHours(1)));
        Assert.Equal(new TimeOnly(7, 15), After(() => field.Value = new(3, 0)));
        Assert.Equal(new TimeOnly(7, 15), After(() => field.Move(-1)));

        field = Show(window, new UiTimeField { Value = new(23, 30) });
        field.Move(1);
        field.MoveHours(1);
        Assert.Equal(new TimeOnly(23, 30), field.Value); // never over midnight
        field.Value = null;
        field.Move(1);
        Assert.Equal(0, field.Value!.Value.Minute % 30);
        Assert.Throws<ArgumentException>(() => field.Step = TimeSpan.Zero);
    });

    [Fact]
    public void Time_list_opens_at_the_value_and_takes_the_choice() => Wpf.Run(window =>
    {
        var field = Show(window, new UiTimeField { Format = "HH:mm", Value = new(13, 40) });
        field.IsDropDownOpen = true;
        Wpf.Settle();
        var list = Part<ListBox>(field, "PART_List");
        Assert.Equal(48, list.Items.Count);
        Assert.Equal("13:30", list.SelectedItem.ToString());
        list.SelectedIndex++;
        Press(list, Key.Enter);
        Assert.Equal((new TimeOnly(14, 0), false), (field.Value!.Value, field.IsDropDownOpen));

        field.IsDropDownOpen = true;
        Wpf.Settle();
        var item = (ListBoxItem)list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem);
        item.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseUpEvent });
        Assert.False(field.IsDropDownOpen);

        field = Show(window, new UiTimeField { Minimum = new(10, 0), Maximum = new(9, 0) }); // an empty list
        field.IsDropDownOpen = true;
        Wpf.Settle();
        field.Move(1);
        Assert.Null(field.Value);
    });

    [Fact]
    public void Time_can_be_written_in_xaml() => Wpf.Run(window =>
    {
        var field = (UiTimeField)XamlReader.Parse("""<ui:UiTimeField xmlns:ui="urn:uilibrary:wpf" Value="07:45" Minimum="06:00" Maximum="18:30" Step="0:15" />""");
        Show(window, field);
        Assert.Equal((new TimeOnly(7, 45), new TimeOnly(6, 0), new TimeOnly(18, 30), TimeSpan.FromMinutes(15)), (field.Value!.Value, field.Minimum!.Value, field.Maximum!.Value, field.Step));
    });

    [Fact]
    public void Property_grid_edits_a_time() => Wpf.Run(window =>
    {
        var job = new Job();
        var grid = Show(window, new UiPropertyGrid { SelectedObject = job });
        Wpf.Descendants(grid).OfType<UiTimeField>().Single().Value = new(6, 30);
        Assert.Equal(new TimeOnly(6, 30), job.Start);
    });
}
