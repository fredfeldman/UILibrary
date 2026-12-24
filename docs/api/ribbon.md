# UILibrary.Wpf.Ribbon

Made from the code by `tools/ApiDocs`; do not edit. [All documentation](../README.md)

| Type | About |
|---|---|
| [`RibbonSize`](#ribbonsize) | How a control looks in a ribbon. |
| [`UiRibbon`](#uiribbon) | Commands of a window in tabs and groups. |
| [`UiRibbonGroup`](#uiribbongroup) | Controls of a `UiRibbonTab` with a name below them. |
| [`UiRibbonTab`](#uiribbontab) | Tab of a `UiRibbon`, with groups of controls. |

## RibbonSize

`enum RibbonSize`

How a control looks in a ribbon.

| Value | About |
|---|---|
| `Large` | The icon above the text, as high as the group. |
| `Small` | The icon before the text. Up to three are under each other. |
| `Icon` | The icon alone. Without an icon, the text. |


## UiRibbon

`class UiRibbon : TabControl`

Commands of a window in tabs and groups. Groups get smaller when the window does.

| Property | Type | About |
|---|---|---|
| `IsDropDownOpen` | `bool` | Whether a minimized ribbon shows its tab over the window. |
| `IsMinimized` | `bool` | Shows only the tabs. A click on one then opens it over the window. |
| `QuickAccess` | `ItemCollection` | Buttons before the tabs, which show in every tab. Those with an icon show no text. |
| `TabRowContent` | `object?` | Content at the right end of the row of tabs. |

| Attached property | Type | About |
|---|---|---|
| `UiRibbon.Size` | `RibbonSize` | The size a control has in its group while there is room. |
| `UiRibbon.KeyTip` | `string` | The keys that choose a tab, group or control after Alt, such as H. Without them, the ribbon takes a free letter of the text. |
| `UiRibbon.ShownSize` | `RibbonSize` | The size a control has now. Styles use it. |

| Constant or field | About |
|---|---|
| `ToggleMinimizedCommand` | Shows only the tabs, or everything again. Ctrl+F1 does the same. |


## UiRibbonGroup

`class UiRibbonGroup : HeaderedItemsControl`

Controls of a `UiRibbonTab` with a name below them. Set `UiRibbon.SizeProperty` on each. Where there is no room, the group becomes one button, with the icon in `UiIcon.GlyphProperty`, that opens it.

| Property | Type | About |
|---|---|---|
| `IsCollapsed` | `bool` | Whether the group is one button now. |
| `IsDropDownOpen` | `bool` | Whether the button of a collapsed group shows its controls. |


## UiRibbonTab

`class UiRibbonTab : TabItem`

Tab of a `UiRibbon`, with groups of controls.

| Property | Type | About |
|---|---|---|
| `Groups` | `ObservableCollection<UiRibbonGroup>` | The groups, from left to right. |
| `IsContextual` | `bool` | Marks a tab that is there only for what is selected. Bind Visibility to show and hide it. |

