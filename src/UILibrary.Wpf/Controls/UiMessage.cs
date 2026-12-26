using System.Media;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using UILibrary.Wpf.Theming;

namespace UILibrary.Wpf.Controls;

/// <summary>Messages and questions in a window with the theme of the app, instead of the message box of Windows. They wait for the answer.</summary>
public static class UiMessage
{
    /// <summary>Shows a message with an OK button.</summary>
    /// <param name="owner">A control or window that asks. The message is over its window and has its theme. Null for none.</param>
    /// <param name="tone">The icon and its color. Neutral has no icon.</param>
    public static void Show(DependencyObject? owner, string text, string title, Tone tone = Tone.Neutral) => Ask(owner, text, title, [UiTexts.Get("OK")], tone);

    /// <summary>Asks for a yes. False when the user cancels or closes the window.</summary>
    /// <param name="action">What the user agrees to, such as "Remove sheet".</param>
    public static bool Confirm(DependencyObject? owner, string text, string title, string action = "OK", string cancel = "Cancel", Tone tone = Tone.Neutral) =>
        Ask(owner, text, title, [action == "OK" ? UiTexts.Get("OK") : action, cancel == "Cancel" ? UiTexts.Get("Cancel") : cancel], tone) == 0;

    /// <summary>Asks a question with buttons of its own, and gives the index of the one chosen.</summary>
    /// <param name="buttons">The texts, with what is asked for first. The last one counts as cancel: Escape and closing the window choose it.</param>
    /// <param name="defaultButton">The index of the button that Enter chooses. Take the last one where a mistake cannot be undone.</param>
    public static int Ask(DependencyObject? owner, string text, string title, IReadOnlyList<string> buttons, Tone tone = Tone.Neutral, int defaultButton = 0)
    {
        var window = new MessageWindow(text, title, buttons, tone, defaultButton);
        if ((owner is null ? null : owner as Window ?? Window.GetWindow(owner)) is { } parent)
        {
            ThemeManager.Share(owner as FrameworkElement ?? parent, window);
            // A window that is not on screen cannot own another.
            if (parent.IsVisible) (window.Owner, window.WindowStartupLocation) = (parent, WindowStartupLocation.CenterOwner);
        }
        if (tone is Tone.Warning or Tone.Danger) SystemSounds.Exclamation.Play();
        window.ShowDialog();
        return window.Answer;
    }
}

internal sealed class MessageWindow : UiWindow
{
    private readonly string _copy;

    public MessageWindow(string text, string title, IReadOnlyList<string> buttons, Tone tone, int defaultButton)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentOutOfRangeException.ThrowIfZero(buttons.Count, nameof(buttons));
        ArgumentOutOfRangeException.ThrowIfNegative(defaultButton);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(defaultButton, buttons.Count);
        // The first window of an app becomes its main window, and closing that can end the app.
        if (Application.Current is { } app && app.Dispatcher == Dispatcher && app.MainWindow == this) app.MainWindow = null;

        Answer = buttons.Count - 1;
        Title = title;
        _copy = $"{title}\n\n{text}\n\n{string.Join("   ", buttons)}";
        (MinWidth, MaxWidth, SizeToContent, ResizeMode, ShowInTaskbar) = (320, 560, SizeToContent.WidthAndHeight, ResizeMode.NoResize, false);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var row = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
        for (var i = 0; i < buttons.Count; i++)
        {
            var index = i;
            var button = new Button { Content = buttons[i], MinWidth = 90, Margin = new Thickness(8, 4, 0, 0), IsDefault = i == defaultButton, IsCancel = i == buttons.Count - 1 };
            if (i == 0) button.SetResourceReference(StyleProperty, tone == Tone.Danger && buttons.Count > 1 ? "Ui.Button.Danger" : "Ui.Button.Primary");
            button.Click += (_, _) =>
            {
                Answer = index;
                Close();
            };
            // A screen reader reads the button with the focus, and the message with it.
            AutomationProperties.SetHelpText(button, i == defaultButton ? text : "");
            row.Children.Add(button);
            if (i == defaultButton) FocusManager.SetFocusedElement(this, button);
        }
        var words = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
        var scroll = new ScrollViewer
        {
            Content = words, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = Math.Max(120, SystemParameters.WorkArea.Height * 0.5), VerticalAlignment = VerticalAlignment.Center,
        };
        // Only text that scrolls is a stop for the Tab key.
        scroll.SetBinding(FocusableProperty, new Binding(nameof(ScrollViewer.ScrollableHeight)) { Source = scroll, Converter = new IsPositive() });

        var body = new DockPanel { Margin = new Thickness(20, 8, 20, 20) };
        DockPanel.SetDock(row, Dock.Bottom);
        body.Children.Add(row);
        if (IconOf(tone) is var (glyph, brush))
        {
            var icon = new TextBlock { Text = glyph, Margin = new Thickness(0, 0, 14, 0) };
            icon.SetResourceReference(StyleProperty, "Ui.Icon");
            icon.SetResourceReference(TextBlock.ForegroundProperty, brush);
            (icon.FontSize, icon.VerticalAlignment) = (24, VerticalAlignment.Top);
            body.Children.Add(icon);
        }
        body.Children.Add(scroll);
        Content = body;
        CommandBindings.Add(new CommandBinding(ApplicationCommands.Copy, (_, _) => Copy()));
    }

    /// <summary>The index of the button chosen. The last one until then.</summary>
    public int Answer { get; private set; }

    private static (string Glyph, string Brush)? IconOf(Tone tone) => tone switch
    {
        Tone.Accent => (Glyphs.Info, "Ui.Brush.AccentText"),
        Tone.Success => (Glyphs.Check, "Ui.Brush.Success"),
        Tone.Warning => (Glyphs.Warning, "Ui.Brush.Warning"),
        Tone.Danger => (Glyphs.Error, "Ui.Brush.Danger"),
        _ => null,
    };

    // As in the message box of Windows, Ctrl+C copies all of it, for a report.
    private void Copy()
    {
        try { Clipboard.SetText(_copy); }
        catch (ExternalException) { } // another program has the clipboard
    }

    private sealed class IsPositive : IValueConverter
    {
        public object Convert(object value, Type type, object? parameter, System.Globalization.CultureInfo culture) => value is > 0.0;
        public object ConvertBack(object value, Type type, object? parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
    }
}
