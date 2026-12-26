using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Theming;

namespace UILibrary.Gallery;

public partial class MainWindow : UiWindow
{
    // Null is the theme's own accent.
    private static readonly (string Name, Color? Color)[] AccentChoices =
    [
        ("The theme's own", null),
        ("Violet", Color.FromRgb(0x7C, 0x5C, 0xFF)),
        ("Teal", Color.FromRgb(0x14, 0x9E, 0x8C)),
        ("Amber", Color.FromRgb(0xE0, 0x9A, 0x2B)),
        ("Rose", Color.FromRgb(0xD6, 0x45, 0x7A)),
    ];

    public MainWindow()
    {
        InitializeComponent();
        foreach (var (name, color) in AccentChoices)
        {
            var button = new Button
            {
                Tag = color, ToolTip = name, Padding = new Thickness(7, 0, 7, 0), MinHeight = 26,
                Content = new Ellipse { Width = 12, Height = 12, Fill = color is { } c ? new SolidColorBrush(c) : null },
            };
            button.SetResourceReference(StyleProperty, "Ui.Button.Ghost");
            AutomationProperties.SetName(button, name);
            Accents.Children.Add(button);
        }
        Themes.ItemsSource = ThemeManager.Themes;
        Themes.SelectedValue = ThemeManager.ModernDark;
    }

    private Color? _accent;

    private void OnAccentClick(object sender, RoutedEventArgs e) => ApplyTheme((Color?)((Button)e.OriginalSource).Tag);

    private void OnThemeChanged(object sender, SelectionChangedEventArgs e) => ApplyTheme(_accent);

    private void OnAsWindowsClick(object sender, RoutedEventArgs e)
    {
        if (AsWindows.IsChecked == true) ThemeManager.FollowWindows(Application.Current, accent: _accent);
        else ApplyTheme(_accent);
    }

    internal void ApplyTheme(Color? accent)
    {
        _accent = accent;
        AsWindows.IsChecked = false;
        var theme = (ThemeDefinition)Themes.SelectedItem;
        ThemeManager.Apply(Application.Current, theme.Name, accent);
        var own = (Ellipse)Accents.Children.OfType<Button>().First().Content;
        own.Fill = (Brush)new ResourceDictionary { Source = theme.Palette }["Ui.Brush.Accent"];
    }
}
