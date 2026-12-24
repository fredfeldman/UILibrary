using System.Windows;
using System.Windows.Media;

namespace UILibrary.Wpf.Theming;

/// <summary>
/// Merge into <c>Application.Resources</c> to theme an app from XAML:
/// <code>&lt;ui:ThemeResources Theme="ModernDark" Accent="#7C5CFF" /&gt;</code>
/// </summary>
public class ThemeResources : ResourceDictionary
{
    private const int PaletteSlot = 0, AccentSlot = 1, ControlsSlot = 2;

    private string _theme;
    private Color? _accent;

    public ThemeResources()
    {
        var theme = ThemeManager.Get(ThemeManager.ModernDark);
        _theme = theme.Name;
        MergedDictionaries.Add(new ResourceDictionary { Source = theme.Palette });
        MergedDictionaries.Add(new ResourceDictionary());
        MergedDictionaries.Add(new ResourceDictionary { Source = ControlsOf(theme) });
    }

    public string Theme
    {
        get => _theme;
        set
        {
            if (string.Equals(_theme, value, StringComparison.OrdinalIgnoreCase)) return;
            var theme = ThemeManager.Get(value);
            _theme = theme.Name;
            MergedDictionaries[PaletteSlot] = new ResourceDictionary { Source = theme.Palette };
            if (MergedDictionaries[ControlsSlot].Source != ControlsOf(theme))
                MergedDictionaries[ControlsSlot] = new ResourceDictionary { Source = ControlsOf(theme) };
            ApplyAccent();
        }
    }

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

    private void ApplyAccent() => MergedDictionaries[AccentSlot] =
        _accent is { } color ? AccentPalette.Create(color, MergedDictionaries[PaletteSlot]) : new ResourceDictionary();

    private static Uri ControlsOf(ThemeDefinition theme) => theme.ControlStyles ?? ThemeManager.SharedControlStyles;
}
