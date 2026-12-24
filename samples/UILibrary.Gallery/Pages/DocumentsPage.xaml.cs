using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using UILibrary.Wpf.Controls;

namespace UILibrary.Gallery.Pages;

public partial class DocumentsPage : UserControl
{
    private int _count;

    public DocumentsPage()
    {
        InitializeComponent();
        foreach (var name in new[] { "Pump control", "Alarm handling", "Defrost" }) Open(name);
    }

    internal UiDocumentTab Open(string name)
    {
        var box = new TextBox { AcceptsReturn = true, BorderThickness = new Thickness(0), Text = $"Notes about {name.ToLowerInvariant()}.", VerticalContentAlignment = VerticalAlignment.Top };
        AutomationProperties.SetName(box, name);
        var tab = new UiDocumentTab { Header = name, Content = box };
        box.TextChanged += (_, _) => tab.IsModified = true;
        Documents.Items.Add(tab);
        Documents.SelectedItem = tab;
        return tab;
    }

    private void OnNew(object sender, RoutedEventArgs e) => Open($"Document {++_count}");

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (Documents.SelectedItem is UiDocumentTab tab) tab.IsModified = false;
    }

    private void OnClosing(object? sender, DocumentClosingEventArgs e)
    {
        if (!e.Tab.IsModified) return;
        switch (UiMessage.Ask(this, $"Save the changes to {e.Tab.Header}?", "UILibrary Gallery", ["Save", "Do not save", "Cancel"]))
        {
            case 0: e.Tab.IsModified = false; break; // an app saves here
            case 2: e.Cancel = true; break;
        }
    }
}
