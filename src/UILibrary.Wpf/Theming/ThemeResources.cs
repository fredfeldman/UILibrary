using System.Windows;
using System.Windows.Media;

namespace UILibrary.Wpf.Theming;

/// <summary>
/// Merge into <c>Application.Resources</c> to theme an app from XAML:
/// <code>&lt;ui:ThemeResources Theme="ModernDark" Accent="#7C5CFF" /&gt;</code>
/// With a theme for light and one for dark, it follows the setting of Windows, also while the app runs:
/// <code>&lt;ui:ThemeResources LightTheme="ModernLight" DarkTheme="ModernDark" /&gt;</code>
/// </summary>
public class ThemeResources : ResourceDictionary
{
    private const int PaletteSlot = 0, AccentSlot = 1, ControlsSlot = 2;

    private string _theme;
    private Color? _accent;
    private string? _light, _dark, _highContrast;

    public ThemeResources()
    {
        var theme = ThemeManager.Get(ThemeManager.ModernDark);
        _theme = theme.Name;
        MergedDictionaries.Add(new ResourceDictionary { Source = theme.Palette });
        MergedDictionaries.Add(new ResourceDictionary());
        MergedDictionaries.Add(new ResourceDictionary { Source = ControlsOf(theme) });
    }

    /// <summary>The theme on show. Setting it ends following Windows.</summary>
    public string Theme
    {
        get => _theme;
        set
        {
            var theme = ThemeManager.Get(value);
            (_light, _dark, _highContrast) = (null, null, null);
            Show(theme);
        }
    }

    private void Show(ThemeDefinition theme)
    {
        if (string.Equals(_theme, theme.Name, StringComparison.OrdinalIgnoreCase)) return;
        _theme = theme.Name;
        MergedDictionaries[PaletteSlot] = new ResourceDictionary { Source = theme.Palette };
        if (MergedDictionaries[ControlsSlot].Source != ControlsOf(theme))
            MergedDictionaries[ControlsSlot] = new ResourceDictionary { Source = ControlsOf(theme) };
        ApplyAccent();
    }

    /// <summary>The theme while Windows shows apps light. It works together with <see cref="DarkTheme"/>.</summary>
    public string? LightTheme { get => _light; set => Follow(ref _light, value); }
    /// <summary>The theme while Windows shows apps dark.</summary>
    public string? DarkTheme { get => _dark; set => Follow(ref _dark, value); }
    /// <summary>The theme while a contrast theme of Windows is on. Without it, those of light and dark stay.</summary>
    public string? HighContrastTheme { get => _highContrast; set => Follow(ref _highContrast, value); }

    /// <summary>Whether the theme changes along with Windows.</summary>
    public bool FollowsWindows => _light is not null && _dark is not null;

    private void Follow(ref string? field, string? value)
    {
        field = value is null ? null : ThemeManager.Get(value).Name;
        if (!FollowsWindows) return;
        WindowsTheme.Follow(this);
        Match();
    }

    /// <summary>Shows the theme that fits Windows now.</summary>
    internal void Match()
    {
        if (!FollowsWindows) return;
        var (isDark, isHighContrast) = WindowsTheme.Read();
        Show(ThemeManager.Get((isHighContrast ? _highContrast : null) ?? (isDark ? _dark! : _light!)));
    }

    /// <summary>The same theme for another window, which follows Windows too when this one does.</summary>
    internal ThemeResources Copy() => FollowsWindows ? new() { HighContrastTheme = _highContrast, LightTheme = _light, DarkTheme = _dark, Accent = _accent } : new() { Theme = _theme, Accent = _accent };

    /// <summary>Overrides the theme's accent. Hover, pressed, text and selection shades are derived from it.</summary>
    public Color? Accent
    {
        get => _accent;
        set
        {
            if (_accent == value) return;
            _accent = value;
            ApplyAccent();
        }
    }

    private void ApplyAccent() => MergedDictionaries[AccentSlot] = OverPalette(_accent, MergedDictionaries[PaletteSlot]);

    /// <summary>What lies over a palette: the colors of an accent, and a color that a palette of an app may not have.</summary>
    internal static ResourceDictionary OverPalette(Color? accent, ResourceDictionary palette)
    {
        if (accent is { } color) return AccentPalette.Create(color, palette);
        var over = new ResourceDictionary();
        // Palettes made before 0.5.0 have one color for all selections.
        if (!palette.Contains("Ui.Brush.SelectedRow")) over["Ui.Brush.SelectedRow"] = palette["Ui.Brush.Selected"];
        return over;
    }

    private static Uri ControlsOf(ThemeDefinition theme) => theme.ControlStyles ?? ThemeManager.SharedControlStyles;
}
