# UILibrary.Wpf.Docking

Made from the code by `tools/ApiDocs`; do not edit. [All documentation](../README.md)

| Type | About |
|---|---|
| [`DockPaneState`](#dockpanestate) | Where a `UiDockPane` is now. |
| [`DockSide`](#dockside) | A side of a `UiDockHost` that panes dock to, or its center. |
| [`UiDockHost`](#uidockhost) | Panes around a center, which is the `Content` or more panes, see `UiDockHost.CenterTakesPanes`. |
| [`UiDockPane`](#uidockpane) | A pane of a `UiDockHost`: a list, a form or any other content with a title, which the user can move. |

## DockPaneState

`enum DockPaneState`

Where a `UiDockPane` is now.

| Value | About |
|---|---|
| `Closed` | Not shown. The pane keeps its place for when it opens again. |
| `Docked` | At a side of the host, or in its center. |
| `Collapsed` | At a side, with only its name on the edge. The pane slides over the center when it is asked for. |
| `Floating` | In a window of its own. |


## DockSide

`enum DockSide`

A side of a `UiDockHost` that panes dock to, or its center.

| Value | About |
|---|---|
| `Left` |  |
| `Right` |  |
| `Top` |  |
| `Bottom` |  |
| `Center` | In the center, in place of the `Content` of the host. Several groups there are below each other. See `UiDockHost.CenterTakesPanes`. |


## UiDockHost

`class UiDockHost : ContentControl`

Panes around a center, which is the `Content` or more panes, see `UiDockHost.CenterTakesPanes`. The user can resize the panes, drag them to another side, group them as tabs, collapse them to an edge, give them a window of their own and close them, with the mouse or the keyboard. `UiDockHost.SaveLayout` and `UiDockHost.LoadLayout` keep the result.

| Property | Type | About |
|---|---|---|
| `CenterTakesPanes` | `bool` | Whether the user can dock panes in the center: as tabs, or above and below each other. They take the place of the `Content`, which shows only while no pane is there. Code can always dock a pane at `DockSide.Center`. |
| `Panes` | `ObservableCollection<UiDockPane>` | All panes, also those that are closed. |

| Method | About |
|---|---|
| `void Activate(UiDockPane pane)` | Shows a pane and moves the keyboard focus into it. |
| `void Close(UiDockPane pane)` | Closes a pane. It keeps its place for when it opens again. |
| `void Collapse(UiDockPane pane)` | Collapses a pane, and the panes it shares tabs with, to the edge of its side. In the center there is no edge, so the pane only docks there and comes to the front. |
| `void Dock(UiDockPane pane, DockSide side)` | Docks a pane at a side or in the center, as the last one there. It opens when it was closed. |
| `void Dock(UiDockPane pane)` | Docks a pane at the side where it was before it floated. |
| `void DockAsTab(UiDockPane pane, UiDockPane other)` | Puts a pane where another one is, as a tab, and in front. |
| `void DockBeside(UiDockPane pane, UiDockPane other, bool after = true)` | Docks a pane at the side of another docked pane, right before or after it. |
| `void Expand(UiDockPane pane)` | Brings a collapsed pane, and the panes it shares tabs with, back beside the center. |
| `UiDockPane? FindPane(string id)` | The pane with this id, or null. |
| `void Float(UiDockPane pane, Rect? bounds = null)` | Gives a pane a window of its own. |
| `bool IsPaneWindow(Window window)` (static) | Whether a window is that of a floating pane. The windows are among the `Window.OwnedWindows` of the app's window, together with its dialogs. |
| `void LoadLayout(string json)` | Puts the panes where they were when the layout was saved. A pane that the layout does not have goes where it starts, and an id that has no pane is skipped. |
| `void ResetLayout()` | Puts all panes where they start. |
| `string SaveLayout()` | The places of all panes as JSON. Ids without a pane, from a layout that was loaded, are kept. |
| `void Show(UiDockPane pane)` | Opens a pane where it was, and brings it to the front. A collapsed one slides out. |

| Event | About |
|---|---|
| `LayoutChanged` | Raised after a pane moved, opened, closed or came to the front, and after a size changed. A good moment to save the layout. |


## UiDockPane

`class UiDockPane : ContentControl`

A pane of a `UiDockHost`: a list, a form or any other content with a title, which the user can move. An icon comes from `ui:UiIcon.Glyph`.

| Property | Type | About |
|---|---|---|
| `CanClose` | `bool` | Whether the user may close the pane. Code always can. Default: `True`. |
| `CanCollapse` | `bool` | Whether the user may collapse the pane to the edge. Code always can. Default: `True`. |
| `CanFloat` | `bool` | Whether the user may give the pane a window of its own. Code always can. Default: `True`. |
| `DefaultSide` | `DockSide` | The side the pane starts at, or the center, when no layout says otherwise. |
| `DefaultSize` | `double` | The width at the left or right side, or the height at the top or bottom, that the pane starts with. NaN takes 260 or 180. |
| `IsModified` | `bool` | Marks unsaved changes with a dot on the tab. |
| `IsOpen` | `bool` | Whether the pane is shown anywhere. Bind a menu item to it, so that the user can open a closed pane again. Default: `True`. |
| `PaneId` | `string?` | The name that a saved layout has for this pane. It must stay the same in later versions of the app. Without one, `x:Name` counts. |
| `StartsCollapsed` | `bool` | Whether the pane starts at the edge, with only its name. |
| `State` | `DockPaneState` | Where the pane is now. Default: `Closed`. |
| `TabWith` | `string?` | The id of another pane that this one starts together with, as a tab. |
| `Title` | `string` | The text on the tab, on the edge and in menus. |

| Event | About |
|---|---|
| `Closing` | Comes before the user closes the pane by its button, its menu or its window. Set Cancel to keep it. Setting `UiDockPane.IsOpen` does not ask. |

