using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using UILibrary.Wpf;

namespace UILibrary.Gallery.Pages;

public partial class TranslationsPage : UserControl
{
    public TranslationsPage()
    {
        InitializeComponent();
        // Your app takes the folder in its source code, and TextScanner.Find(source).Texts.
        Editor.Texts = ["Start again", "{0:N0} drawings in {1}"];
        Editor.Folder = Path.Combine(AppContext.BaseDirectory, "Texts");
        Editor.Saved += (_, _) => Languages.Reload();
    }

    private void OnLanguage(object? sender, EventArgs e) => Again.Visibility = Languages.NeedsRestart ? Visibility.Visible : Visibility.Collapsed;

    private void OnAgain(object sender, RoutedEventArgs e)
    {
        Process.Start(Environment.ProcessPath!);
        Application.Current.Shutdown();
    }
}
