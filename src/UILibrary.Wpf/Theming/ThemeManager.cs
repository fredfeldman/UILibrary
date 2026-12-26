using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace UILibrary.Wpf.Theming;

/// <summary>Registers themes and applies them to an application, a window or any element subtree.</summary>
public static class ThemeManager
{
    public const string ModernDark = "ModernDark";
    public const string ModernLight = "ModernLight";
    public const string Paper = "Paper";
    /// <summary>Like the desktop tools that engineers program controllers with: white panes, a dark title bar and blue devices, small and square.</summary>
    public const string Workbench = "Workbench";
    /// <summary>Calm gray for operator screens. Only warnings and alarms have a strong color.</summary>
    public const string ControlRoom = "ControlRoom";
    /// <summary>Like the front panel of a radio on the screen: gray panels, dark blue displays and bright blue buttons.</summary>
    public const string RadioConsole = "RadioConsole";
    /// <summary>For screens where a live signal matters most, such as a radio receiver: black displays, quiet charcoal panels and one blue.</summary>
    public const string Spectrum = "Spectrum";
    /// <summary>Like the computer screens of a television starship: black, with solid blocks of orange and lavender and round ends.</summary>
    public const string Starship = "Starship";
    /// <summary>Like the holographic screens of a police station in a near future: blue-black glass, ice-blue letters and thin bright lines.</summary>
    public const string Hologram = "Hologram";
    /// <summary>Like the bright bridge of an exploration ship: pale panels, white displays, a deep blue bar and soft round shapes.</summary>
    public const string Bridge = "Bridge";
    /// <summary>White on black with bright lines, for weak eyesight and for screens in bright light.</summary>
    public const string HighContrastDark = "HighContrastDark";
    /// <summary>Black on white for reports. Apply it to the report only, and the app keeps its own theme.</summary>
    public const string Print = "Print";

    internal static readonly Uri SharedControlStyles = LibraryUri("Themes/Controls.xaml");

    private static readonly Dictionary<string, ThemeDefinition> Registry = new(StringComparer.OrdinalIgnoreCase);

    static ThemeManager()
    {
        Register(new ThemeDefinition(ModernDark, LibraryUri("Themes/ModernDark/Palette.xaml")));
        Register(new ThemeDefinition(ModernLight, LibraryUri("Themes/ModernLight/Palette.xaml")));
        Register(new ThemeDefinition(Paper, LibraryUri("Themes/Paper/Palette.xaml")));
        Register(new ThemeDefinition(Workbench, LibraryUri("Themes/Workbench/Palette.xaml")));
        Register(new ThemeDefinition(ControlRoom, LibraryUri("Themes/ControlRoom/Palette.xaml")));
        Register(new ThemeDefinition(RadioConsole, LibraryUri("Themes/RadioConsole/Palette.xaml")));
        Register(new ThemeDefinition(Spectrum, LibraryUri("Themes/Spectrum/Palette.xaml")));
        Register(new ThemeDefinition(Starship, LibraryUri("Themes/Starship/Palette.xaml")));
        Register(new ThemeDefinition(Hologram, LibraryUri("Themes/Hologram/Palette.xaml")));
        Register(new ThemeDefinition(Bridge, LibraryUri("Themes/Bridge/Palette.xaml")));
        Register(new ThemeDefinition(HighContrastDark, LibraryUri("Themes/HighContrastDark/Palette.xaml")));
        Register(new ThemeDefinition(Print, LibraryUri("Themes/Print/Palette.xaml")));
    }

    public static IReadOnlyCollection<ThemeDefinition> Themes => Registry.Values;

    /// <summary>Adds a theme, or replaces the one with the same name.</summary>
    public static void Register(ThemeDefinition theme) => Registry[theme.Name] = theme;

    public static ThemeDefinition Get(string name) =>
        Registry.TryGetValue(name, out var theme)
            ? theme
            : throw new ArgumentException(
                $"Unknown theme '{name}'. Registered themes: {string.Join(", ", Registry.Keys)}.", nameof(name));

    /// <summary>Applies a theme to the whole application. A null accent uses the theme's own.</summary>
    public static void Apply(Application application, string theme, Color? accent = null) =>
        Apply(application.Resources, theme, accent);

    /// <summary>Applies a theme to one element and everything below it.</summary>
    public static void Apply(FrameworkElement element, string theme, Color? accent = null)
    {
        Apply(element.Resources, theme, accent);
        SetTextDefaults(element);
    }

    /// <summary>Whether Windows shows apps dark now.</summary>
    public static bool IsWindowsDark => WindowsTheme.Read().IsDark;

    /// <summary>Gives the application one theme while Windows shows apps light and another while it shows them dark, also when the user changes that. <see cref="Apply(Application,string,Color?)"/> ends it.</summary>
    /// <param name="highContrast">While a contrast theme of Windows is on. Null keeps to the other two.</param>
    public static void FollowWindows(Application application, string light = ModernLight, string dark = ModernDark, string? highContrast = null, Color? accent = null) =>
        FollowWindows(application.Resources, light, dark, highContrast, accent);

    /// <summary>The same for one window or element.</summary>
    public static void FollowWindows(FrameworkElement element, string light = ModernLight, string dark = ModernDark, string? highContrast = null, Color? accent = null)
    {
        FollowWindows(element.Resources, light, dark, highContrast, accent);
        SetTextDefaults(element);
    }

    private static void FollowWindows(ResourceDictionary target, string light, string dark, string? highContrast, Color? accent)
    {
        var existing = target as ThemeResources ?? target.MergedDictionaries.OfType<ThemeResources>().FirstOrDefault();
        var theme = existing ?? new ThemeResources();
        (theme.Accent, theme.HighContrastTheme, theme.LightTheme, theme.DarkTheme) = (accent, highContrast, light, dark);
        if (existing is null) target.MergedDictionaries.Insert(0, theme);
    }

    /// <summary>Gives a new window the theme around an element, when that theme is not the application's.</summary>
    internal static void Share(FrameworkElement source, Window window)
    {
        for (DependencyObject? node = source; node is not null; node = (node is Visual ? VisualTreeHelper.GetParent(node) : null) ?? LogicalTreeHelper.GetParent(node))
            if (node is FrameworkElement element && element.Resources.MergedDictionaries.OfType<ThemeResources>().FirstOrDefault() is { } theme)
            {
                Apply(window, theme.Copy());
                return;
            }
    }

    /// <summary>Gives a window or menu the theme around an element, and has it follow when that theme changes.</summary>
    internal static void Follow(FrameworkElement source, FrameworkElement target)
    {
        for (DependencyObject? node = source; node is not null; node = (node is Visual ? VisualTreeHelper.GetParent(node) : null) ?? LogicalTreeHelper.GetParent(node))
            if (node is FrameworkElement element && element.Resources.MergedDictionaries.OfType<ThemeResources>().FirstOrDefault() is { } theme)
            {
                Apply(target, theme);
                return;
            }
    }

    /// <summary>Applies resources that several elements share.</summary>
    internal static void Apply(FrameworkElement element, ThemeResources shared)
    {
        element.Resources.MergedDictionaries.Insert(0, shared);
        SetTextDefaults(element);
    }

    private static void SetTextDefaults(FrameworkElement element)
    {
        if (!InheritsText(element)) return;
        // Plain text takes its color and font from the parents, which may have another theme.
        foreach (var (property, key) in TextDefaults)
        {
            if (element.ReadLocalValue(property) != DependencyProperty.UnsetValue) continue;
            element.SetResourceReference(property, key);
            element.SetValue(TextSetProperty, true);
        }
    }

    // True when Apply set text values that removing the theme has to clear.
    private static readonly DependencyProperty TextSetProperty = DependencyProperty.RegisterAttached("TextSet", typeof(bool), typeof(ThemeManager));

    private static readonly (DependencyProperty Property, string Key)[] TextDefaults =
    [
        (TextElement.ForegroundProperty, "Ui.Brush.Text"), (TextElement.FontFamilyProperty, "Ui.FontFamily"), (TextElement.FontSizeProperty, "Ui.FontSize"),
    ];

    // Other controls and windows get these from their style.
    private static bool InheritsText(FrameworkElement element) => element is not Control or UserControl;

    private static void Apply(ResourceDictionary target, string theme, Color? accent)
    {
        var existing = target as ThemeResources
            ?? target.MergedDictionaries.OfType<ThemeResources>().FirstOrDefault();
        if (existing is null)
        {
            // First, so that the application's own dictionaries can override it.
            target.MergedDictionaries.Insert(0, new ThemeResources { Theme = theme, Accent = accent });
            return;
        }
        existing.Theme = theme;
        existing.Accent = accent;
    }

    public static readonly DependencyProperty ThemeProperty = DependencyProperty.RegisterAttached(
        "Theme", typeof(string), typeof(ThemeManager), new PropertyMetadata(null, OnThemeChanged));

    /// <summary>XAML form of <see cref="Apply(FrameworkElement,string,Color?)"/>.</summary>
    public static void SetTheme(FrameworkElement element, string? value) => element.SetValue(ThemeProperty, value);
    public static string? GetTheme(FrameworkElement element) => (string?)element.GetValue(ThemeProperty);

    private static void OnThemeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element) return;
        if (e.NewValue is string { Length: > 0 } name) Apply(element, name);
        else if (element.Resources.MergedDictionaries.OfType<ThemeResources>().FirstOrDefault() is { } theme)
        {
            element.Resources.MergedDictionaries.Remove(theme);
            if (!(bool)element.GetValue(TextSetProperty)) return;
            element.ClearValue(TextSetProperty);
            // The app's own plain values stay.
            foreach (var (property, _) in TextDefaults)
                if (element.ReadLocalValue(property) is Expression) element.ClearValue(property);
        }
    }

    private static Uri LibraryUri(string path) =>
        new($"pack://application:,,,/UILibrary.Wpf;component/{path}", UriKind.Absolute);
}
