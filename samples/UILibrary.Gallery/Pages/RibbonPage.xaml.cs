using System.Windows;
using System.Windows.Controls;

namespace UILibrary.Gallery.Pages;

public partial class RibbonPage : UserControl
{
    public RibbonPage() => InitializeComponent();

    private void OnClick(object sender, RoutedEventArgs e)
    {
        var text = e.OriginalSource switch
        {
            MenuItem item => item.Header,
            ContentControl { TemplatedParent: null } button => button.Content,
            _ => null,
        };
        if (text is string name) Last.Text = $"{name} was chosen.";
    }
}
