# UILibrary.Wpf.Theming

Made from the code by `tools/ApiDocs`; do not edit. [All documentation](../README.md)

| Type | About |
|---|---|
| [`ThemeDefinition`](#themedefinition) | Describes a theme: a palette dictionary, and the control styles that consume it. |
| [`ThemeManager`](#thememanager) | Registers themes and applies them to an application, a window or any element subtree. |
| [`ThemeResources`](#themeresources) | Merge into `Application.Resources` to theme an app from XAML: `<ui:ThemeResources Theme="ModernDark" Accent="#7C5CFF" />` With a theme for light and one for dark, it follows the setting of Windows, also while the app runs: `<ui:ThemeResources LightTheme="ModernLight" DarkTheme="ModernDark" />` |

## ThemeDefinition

`sealed record ThemeDefinition`

Describes a theme: a palette dictionary, and the control styles that consume it.

| Constructor | About |
|---|---|
| `ThemeDefinition(string Name, Uri Palette, Uri? ControlStyles = null)` | Describes a theme: a palette dictionary, and the control styles that consume it. |

| Property | Type | About |
|---|---|---|
| `ControlStyles` | `Uri?` | Pack URI of the control styles. Null uses the library's shared styles. |
| `Name` | `string` | Unique name, e.g. "ModernDark". |
| `Palette` | `Uri` | Pack URI of a dictionary defining every `Ui.*` palette key. |


## ThemeManager

`static class ThemeManager`

Registers themes and applies them to an application, a window or any element subtree.

| Property | Type | About |
|---|---|---|
| `IsWindowsDark` (static) | `bool` | Whether Windows shows apps dark now. |
| `Themes` (static) | `IReadOnlyCollection<ThemeDefinition>` |  |

| Attached property | Type | About |
|---|---|---|
| `ThemeManager.Theme` | `string` |  |

| Method | About |
|---|---|
| `void Apply(Application application, string theme, Color? accent = null)` (static) | Applies a theme to the whole application. A null accent uses the theme's own. |
| `void Apply(FrameworkElement element, string theme, Color? accent = null)` (static) | Applies a theme to one element and everything below it. |
| `void FollowWindows(Application application, string light = "ModernLight", string dark = "ModernDark", string? highContrast = null, Color? accent = null)` (static) | Gives the application one theme while Windows shows apps light and another while it shows them dark, also when the user changes that. `ThemeManager.Apply` ends it. |
| `void FollowWindows(FrameworkElement element, string light = "ModernLight", string dark = "ModernDark", string? highContrast = null, Color? accent = null)` (static) | The same for one window or element. |
| `ThemeDefinition Get(string name)` (static) |  |
| `void Register(ThemeDefinition theme)` (static) | Adds a theme, or replaces the one with the same name. |

| Constant or field | About |
|---|---|
| `ModernDark` | Value: `ModernDark`. |
| `ModernLight` | Value: `ModernLight`. |
| `Paper` | Value: `Paper`. |
| `Workbench` | Like the desktop tools that engineers program controllers with: white panes, a dark title bar and blue devices, small and square. Value: `Workbench`. |
| `ControlRoom` | Calm gray for operator screens. Only warnings and alarms have a strong color. Value: `ControlRoom`. |
| `RadioConsole` | Like the front panel of a radio on the screen: gray panels, dark blue displays and bright blue buttons. Value: `RadioConsole`. |
| `Spectrum` | For screens where a live signal matters most, such as a radio receiver: black displays, quiet charcoal panels and one blue. Value: `Spectrum`. |
| `Starship` | Like the computer screens of a television starship: black, with solid blocks of orange and lavender and round ends. Value: `Starship`. |
| `Hologram` | Like the holographic screens of a police station in a near future: blue-black glass, ice-blue letters and thin bright lines. Value: `Hologram`. |
| `Bridge` | Like the bright bridge of an exploration ship: pale panels, white displays, a deep blue bar and soft round shapes. Value: `Bridge`. |
| `HighContrastDark` | White on black with bright lines, for weak eyesight and for screens in bright light. Value: `HighContrastDark`. |
| `Print` | Black on white for reports. Apply it to the report only, and the app keeps its own theme. Value: `Print`. |


## ThemeResources

`class ThemeResources : ResourceDictionary`

Merge into `Application.Resources` to theme an app from XAML: `<ui:ThemeResources Theme="ModernDark" Accent="#7C5CFF" />` With a theme for light and one for dark, it follows the setting of Windows, also while the app runs: `<ui:ThemeResources LightTheme="ModernLight" DarkTheme="ModernDark" />`

| Property | Type | About |
|---|---|---|
| `Accent` | `Color?` | Overrides the theme's accent. Hover, pressed, text and selection shades are derived from it. |
| `DarkTheme` | `string?` | The theme while Windows shows apps dark. |
| `FollowsWindows` | `bool` | Whether the theme changes along with Windows. |
| `HighContrastTheme` | `string?` | The theme while a contrast theme of Windows is on. Without it, those of light and dark stay. |
| `LightTheme` | `string?` | The theme while Windows shows apps light. It works together with `ThemeResources.DarkTheme`. |
| `Theme` | `string` | The theme on show. Setting it ends following Windows. |

