# Themes

[All documentation](README.md)

## Apply a theme

In `App.xaml`, with `xmlns:ui="urn:uilibrary:wpf"`:

```xml
<ResourceDictionary.MergedDictionaries>
  <ui:ThemeResources Theme="ModernDark" Accent="#7C5CFF" />  <!-- Accent is optional -->
</ResourceDictionary.MergedDictionaries>
```

The themes are `ModernDark`, `ModernLight`, `Paper` (ink on warm cream, with squarer corners), `Workbench` ([below](#workbench)), `ControlRoom` ([below](#control-room)), `RadioConsole` ([below](#radio-console)), `Spectrum` ([below](#spectrum)), `Starship` ([below](#starship)), `Hologram` ([below](#hologram)), `Bridge` ([below](#bridge)), `HighContrastDark` ([below](#high-contrast)) and `Print` (for reports, below). In code, for the app or for one window or element, also while it runs:

```csharp
ThemeManager.Apply(Application.Current, ThemeManager.ModernDark, accent: Colors.Teal);
ThemeManager.Apply(someWindow, ThemeManager.ModernLight);
```

`Apply` without an accent goes back to the theme's own, so pass your accent again when you switch themes.

## Follow Windows

With a theme for light and one for dark, the app follows the setting of Windows, also when the user changes it while the app runs:

```xml
<ResourceDictionary.MergedDictionaries>
  <ui:ThemeResources LightTheme="ModernLight" DarkTheme="ModernDark" HighContrastTheme="HighContrastDark" />
</ResourceDictionary.MergedDictionaries>
```

In code it is `ThemeManager.FollowWindows(Application.Current)`. Setting `Theme`, or a call of `Apply`, ends it.

- `HighContrastTheme` is for while a contrast theme of Windows is on. It is always the theme of the library with this name and does not take over the colors of Windows. Leave it out to keep to the other two.
- `ThemeManager.IsWindowsDark` tells which it is now, such as for a choice of pictures.

## One part of a window

In XAML, `ui:ThemeManager.Theme` gives one part of a window another theme:

```xml
<Border ui:ThemeManager.Theme="Print">
  <TextBlock Text="As it looks on paper" />
</Border>
```

## Workbench

`Workbench` looks like the desktop tools that engineers program controllers with: white panes, a dark gray title bar, blue devices in diagrams, square corners,
and smaller text, fields and rows, so that more fits on the screen.

- The selected row of a table is yellow, and the selected item of a list or tree is gray. With an accent of your own, both have its color.
- The accent is blue. Red is left for errors and for buttons that delete.
- What you put in `TitleBarContent` gets the theme `HighContrastDark`, because the bar is dark. An accent of your own does not reach it.
- The other sizes can move a layout with fixed heights, so look at your windows after a switch.

## Control room

`ControlRoom` is a calm gray for screens that an operator watches for hours, in the manner of ISA-101. A strong color means that something needs attention.

- Only warnings and alarms have one: amber and red. What is normal, such as a running motor or a gauge in its range, is gray.
- A lamp that is on is dark, and one that is off is light. Write the state next to it.
- Buttons that delete are a dull red, so that they do not look like an alarm. The accent is a gray blue; a bright one of your own takes the calm away.
- Wires and chart lines keep their colors, but duller.

The theme gives you the colors only. It does not make a screen comply with ISA-101, which is also about the layout, the alarms and how the screens are tested with operators.

## Radio console

`RadioConsole` is like the front panel of a radio on the screen: gray panels with square corners, a lighter gray title bar, and bright blue buttons.

- Fields, lists, drawings and code are displays of a blue that is almost black. The scales and lamps on the panels are bright green, amber and red.
- The panels are dark enough for white text. On a lighter gray it is hard to read.

## Spectrum

`Spectrum` is for screens where a live signal matters most, such as a radio receiver with a spectrum and a waterfall.

- Fields, lists, drawings and code are pure black, so that weak signals and all colors of a waterfall show.
- The panels are a charcoal without a tint, so that they do not change how those colors look. Corners are rounder than in the other themes.
- Blue is the only accent. Green, amber and red are left for levels and states.

## Starship

`Starship` looks like the computer screens of the starships in a well-known television series: black, with solid blocks of orange and lavender, black letters on them, and round ends.

- Buttons are lavender, and the main one is orange. A toggle has a dark fill, so that one that is on still stands out.
- Readings on gauges and charts are orange as well, and warnings are a clear yellow. For a screen that an operator watches, `ControlRoom` is the better choice.
- The title bar is an orange block. What you put in `TitleBarContent` gets the theme `ControlRoom`, which has dark text.
- The narrow font is Bahnschrift, which comes with Windows 10 and later. Without it, the text is Segoe UI and wider.
- Symbols in diagrams are sand and not orange, because orange is the color of a wire.
- It has no emblem, sound or font of the series.

## Hologram

`Hologram` looks like the glass screens of the police station in a television series about a near future: blue-black panes, ice-blue letters and thin bright lines.

- Almost everything is blue, so amber and red stand out at once. They are only for warnings and alarms, and green is for what runs.
- Corners are nearly square. Buttons are dark glass with bright letters, and the main one is filled.
- Symbols in diagrams are a pale gray blue, so that blue and turquoise wires stay apart from them.
- The panes are not transparent: text over moving content is hard to read. The font is Bahnschrift, or Segoe UI without it, one size smaller because Bahnschrift is wide.

## Bridge

`Bridge` looks like the bright bridge of an exploration ship in a television series. It is a light theme: pale blue-gray panels, white displays, and soft round shapes.

- The title bar is deep blue with round lower corners. What you put in `TitleBarContent` gets the theme `Hologram`, because the bar is dark.
- Buttons are light blue, and the main one is a deeper blue.
- Fields, drawings and code are white, so wires keep nearly their real colors.

## High contrast

`HighContrastDark` is white on black with bright lines, for weak eyesight and for screens in bright light.

- Text has a contrast of at least 7 to 1 on every surface. On the tint of the accent, and in selected code, it is at least 4.5 to 1.
- Lines have at least 3 to 1. Wires and chart lines have at least 4.5 to 1.
- Windows get a line around them, and a selected wire gets bright edges.
- An accent of your own is made lighter until it reaches 7 to 1, so a dark one looks different from what you chose.
- Disabled controls are dimmed as in the other themes, so they do not reach these values.

The library does not follow the contrast setting of Windows. An app can offer the theme when that is on:

```csharp
if (SystemParameters.HighContrast) ThemeManager.Apply(Application.Current, ThemeManager.HighContrastDark);
```

In your own controls, `Ui.IsHighContrast` tells whether such a theme is on, and `Ui.IsDark` whether a dark one is.

## Standard controls

Styled: buttons, check boxes, radio buttons, text inputs, combo box, date picker, calendar, list box, tree view, tabs,
menus, tooltips, expander, group box, slider, progress bar, scroll bars and `DataGrid`. Button variants are
`Ui.Button.Primary`, `.Danger`, `.Ghost` and `.Icon`, used as `Style="{DynamicResource Ui.Button.Primary}"`.

Not styled yet: `ListView`/`GridView`, `ToolBar`, and tabs placed anywhere but the top.

An icon on a button or field comes from `Glyphs`, or is any character of the Segoe icon fonts:

```xml
<Button Content="Add order" Style="{DynamicResource Ui.Button.Primary}" ui:UiIcon.Glyph="{x:Static ui:Glyphs.Add}" />
```

`UiCard` is a raised surface with a header, `UiBadge` a small colored label and `UiToggleSwitch` an on/off switch:

```xml
<ui:UiBadge Content="Overdue" Tone="Danger" />
```

## Use the theme in your own controls

Take colors by `DynamicResource`, so that they follow when the theme changes. A `StaticResource` keeps the old color.

```xml
<Border Background="{DynamicResource Ui.Brush.Surface}" BorderBrush="{DynamicResource Ui.Brush.Border}" BorderThickness="1" CornerRadius="{DynamicResource Ui.CornerRadius}">
  <TextBlock Text="My panel" Foreground="{DynamicResource Ui.Brush.TextSecondary}" />
</Border>
```

| Keys, after `Ui.Brush.` | For |
|---|---|
| `Window`, `Surface`, `SurfaceRaised` | Backgrounds, from back to front |
| `Text`, `TextSecondary`, `TextMuted` | Text, from strong to faint |
| `BorderSubtle`, `Border`, `BorderStrong` | Lines |
| `WindowEdge` | The line around a window. Only high contrast has one; it is transparent in the others |
| `Field`, `Control`, `Hover`, `Pressed`, `Selected`, `Track` | Parts of controls and their states |
| `Accent`, `AccentText`, `AccentSubtle`, `OnAccent` | The accent: as a fill, as text, as a faint background, and text on it |
| `TitleBar`, `TitleBarText` | The title bar of a window. The bar is transparent in most themes |
| `Success`, `Warning`, `Danger`, each also with `Subtle` | States |
| `Signal.Success`, `Signal.Warning`, `Signal.Danger` | Lamps and gauges |
| `Series.1` to `Series.8` | Lines of a chart |
| `Wire.BK`, `Wire.BN` and so on | Wire colors by IEC 60757 code |
| `Code.Keyword`, `Code.Type`, `Code.Number`, `Code.String`, `Code.Comment`, `Code.Address`, `Code.Error` | Parts of code in an editor |

Without `Brush`: `Ui.FontFamily`, `Ui.FontSize`, `Ui.FontSize.Small`, `Ui.FontSize.Title`, `Ui.ControlHeight`, `Ui.RowHeight`,
`Ui.CornerRadius` and `Ui.CornerRadius.Large`. The full list is any `Palette.xaml`, such as `src/UILibrary.Wpf/Themes/ModernDark/Palette.xaml`.

## Colors for code

The [code editor](code-editor.md) uses these colors. For an editor or a view of your own, use `Field` behind the code, `Text` for names and operators, `TextMuted` for line numbers,
`RowAlternate` for the current line and `Selected` for the selection. `Code.Address` is for addresses of a PLC, such as `%IX0.1`.

```xml
<TextBlock FontFamily="Cascadia Mono, Consolas">
  <Run Text="IF" Foreground="{DynamicResource Ui.Brush.Code.Keyword}" />
  <Run Text="Level &gt;" />
  <Run Text="850" Foreground="{DynamicResource Ui.Brush.Code.Number}" />
</TextBlock>
```

They are readable on every surface, and on the selection. With an accent of your own the selection has another color, so check that yourself. Color-blind readers can tell them
apart too. Still underline errors, because `Code.Error` is close to the others for some.

An editor that takes fixed colors instead of resources has to read them again when the theme changes:

```csharp
var keyword = ((SolidColorBrush)editor.FindResource("Ui.Brush.Code.Keyword")).Color;
```

## Add a theme

Control styles contain no colors. Copy the `Palette.xaml` of the closest theme from `Themes/`, change the values, then:

```csharp
ThemeManager.Register(new ThemeDefinition("MyTheme", new Uri("pack://application:,,,/MyApp;component/MyTheme.xaml")));
```

`Ui.TitleBar.Theme` names the theme for the content of a title bar that is dark in a light theme, or light in a dark one. Leave it empty otherwise.

`Ui.Brush.Button` and `Ui.Brush.ButtonText` are for buttons that do something. In most themes they are the same as `Ui.Brush.Control` and `Ui.Brush.Text`, which toggles and drawings use.
`Ui.TitleBar.CornerRadius` rounds the title bar. A palette that you made for an earlier version needs these three keys too.

`Ui.Brush.SelectedRow` marks the selected rows and cells of tables, and `Ui.Brush.Selected` everything else that is selected. A palette without the first uses the second for both.

A theme has to define every key. The tests check this for the built-in ones.
