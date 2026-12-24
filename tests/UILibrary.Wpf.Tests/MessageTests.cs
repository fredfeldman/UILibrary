using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Theming;

namespace UILibrary.Wpf.Tests;

public class MessageTests
{
    /// <summary>Asks, and does something with the window while the call waits.</summary>
    private static T While<T>(Func<T> ask, Window owner, Action<Window> act)
    {
        Exception? failure = null;
        var acted = false;
        owner.Dispatcher.BeginInvoke(DispatcherPriority.SystemIdle, () =>
        {
            var message = PresentationSource.CurrentSources.OfType<System.Windows.Interop.HwndSource>().Select(s => s.RootVisual).OfType<MessageWindow>().Single();
            try { act(message); acted = true; }
            catch (Exception e) { failure = e; }
            finally { message.Close(); }
        });
        var answer = ask();
        if (failure is not null) throw new InvalidOperationException("In the message: " + failure.Message, failure);
        Assert.True(acted);
        return answer;
    }

    private static List<Button> Buttons(Window message) => [.. Wpf.Descendants((DependencyObject)message.Content).OfType<Button>()];

    private static void Click(Button button)
    {
        button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void The_button_chosen_is_the_answer(int index) => Wpf.Run(window =>
    {
        var answer = While(() => UiMessage.Ask(window, "Save the changes?", "App", ["Save", "Do not save", "Cancel"]), window, message =>
        {
            Assert.Equal(["Save", "Do not save", "Cancel"], Buttons(message).Select(b => b.Content));
            Assert.Equal([true, false, false], Buttons(message).Select(b => b.IsDefault));
            Assert.Equal([false, false, true], Buttons(message).Select(b => b.IsCancel));
            Assert.Equal("App", message.Title);
            Assert.Same(window, message.Owner);
            Click(Buttons(message)[index]);
        });
        Assert.Equal(index, answer);
    });

    [Fact]
    public void Closing_the_window_is_the_last_button() => Wpf.Run(window =>
    {
        Assert.Equal(2, While(() => UiMessage.Ask(window, "Save?", "App", ["Save", "Do not save", "Cancel"]), window, message => message.Close()));
        Assert.False(While(() => UiMessage.Confirm(window, "Remove?", "App", "Remove"), window, message => message.Close()));
        Assert.True(While(() => UiMessage.Confirm(window, "Remove?", "App", "Remove"), window, message => Click(Buttons(message)[0])));
    });

    [Fact]
    public void Another_button_can_be_the_default() => Wpf.Run(window =>
        While(() => UiMessage.Ask(window, "Replace?", "App", ["Replace", "Cancel"], Tone.Warning, defaultButton: 1), window, message =>
        {
            Assert.Equal([false, true], Buttons(message).Select(b => b.IsDefault));
            Assert.Same(Buttons(message)[1], FocusManager.GetFocusedElement(message));
            Assert.Equal("Replace?", System.Windows.Automation.AutomationProperties.GetHelpText(Buttons(message)[1]));
        }));

    [Fact]
    public void The_window_has_the_theme_of_what_asks() => Wpf.Run(window =>
    {
        ThemeManager.Apply(window, ThemeManager.Paper);
        var button = new Button();
        window.Content = button;
        Wpf.Settle();
        While(() => { UiMessage.Show(button, "Saved", "App", Tone.Success); return 0; }, window, message =>
        {
            Assert.Equal(((SolidColorBrush)window.FindResource("Ui.Brush.Window")).Color, ((SolidColorBrush)message.Background).Color);
            Assert.Contains(Glyphs.Check, Wpf.Descendants(message).OfType<TextBlock>().Select(t => t.Text));
            Assert.Single(Buttons(message));
        });
    });

    [Fact]
    public void Long_text_wraps_and_scrolls_and_short_text_leaves_no_gap() => Wpf.Run(window =>
    {
        var scroll = (Window m) => Wpf.Descendants((DependencyObject)m.Content).OfType<ScrollViewer>().First();
        While(() => { UiMessage.Show(window, string.Join(" ", Enumerable.Repeat("Many words in one message.", 900)), "App"); return 0; }, window, message =>
        {
            Assert.True(message.ActualWidth <= 560 && message.ActualHeight < SystemParameters.WorkArea.Height);
            Assert.True(scroll(message).ScrollableHeight > 0 && scroll(message).Focusable);
            Assert.True(Buttons(message)[0].IsVisible);
        });
        While(() => { UiMessage.Show(window, "Short.", "App"); return 0; }, window, message =>
        {
            Assert.False(scroll(message).Focusable);
            var root = (FrameworkElement)VisualTreeHelper.GetChild(message, 0);
            var bottom = Buttons(message)[0].TranslatePoint(new Point(0, Buttons(message)[0].ActualHeight), root).Y;
            Assert.True(root.ActualHeight - bottom < 24, $"{root.ActualHeight - bottom} below the button");
        });
    });

    [Fact]
    public void A_message_needs_no_owner_but_a_button() => Wpf.Run(window =>
    {
        While(() => { UiMessage.Show(null, "Alone", "App"); return 0; }, window, message => Assert.Null(message.Owner));
        var hidden = new Window();
        While(() => { UiMessage.Show(hidden, "Not on screen yet", "App"); return 0; }, window, message => Assert.Null(message.Owner));
        hidden.Close();
        Assert.Throws<ArgumentOutOfRangeException>(() => UiMessage.Ask(window, "?", "App", []));
        Assert.Throws<ArgumentOutOfRangeException>(() => UiMessage.Ask(window, "?", "App", ["OK"], defaultButton: 1));
    });

    [Fact]
    public void Every_glyph_is_in_the_icon_font()
    {
        var face = Fonts.SystemFontFamilies.First(f => f.Source is "Segoe Fluent Icons" or "Segoe MDL2 Assets").GetTypefaces().First();
        Assert.True(face.TryGetGlyphTypeface(out var glyphs));
        foreach (var field in typeof(Glyphs).GetFields())
            Assert.True(glyphs.CharacterToGlyphMap.ContainsKey(((string)field.GetValue(null)!)[0]), field.Name);
    }
}
