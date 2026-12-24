using System.Windows;
using System.Windows.Controls;
using UILibrary.Wpf.Diagrams;

namespace UILibrary.Gallery.Pages;

public partial class DockingPage : UserControl
{
    // An app writes this to a file, such as one in its folder of user settings.
    private string? _saved;

    public DockingPage()
    {
        InitializeComponent();
        var (document, library) = (new WiringDocument(), Drawing.Library!);
        var breaker = document.AddDevice(library.Find("breaker-3p")!, new Point(60, 40), "-Q1");
        var motor = document.AddDevice(library.Find("motor-3ph")!, new Point(60, 220), "-M1");
        foreach (var (from, to) in new[] { ("2", "U"), ("4", "V"), ("6", "W") }) document.Connect(new(breaker.Id, from), new(motor.Id, to));
        Drawing.Document = document;
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        _saved = Host.SaveLayout();
        LoadButton.IsEnabled = true;
    }

    private void OnLoad(object sender, RoutedEventArgs e) => Host.LoadLayout(_saved!);

    private void OnReset(object sender, RoutedEventArgs e) => Host.ResetLayout();
}
