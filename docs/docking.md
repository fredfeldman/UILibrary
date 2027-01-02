# Docking

[All documentation](README.md)

`UiDockHost` puts panes around a center, such as the lists and forms around a drawing. The user can resize the panes, drag them to another side, group them as tabs,
collapse them to an edge, give them a window of their own, close them and open them again.

```xml
<ui:UiDockHost>
  <ui:UiDockHost.Panes>
    <ui:UiDockPane x:Name="DevicesPane" PaneId="devices" Title="Devices" DefaultSize="280">
      <TreeView />
    </ui:UiDockPane>
    <ui:UiDockPane PaneId="sheets" Title="Sheets" TabWith="devices">
      <ListBox />
    </ui:UiDockPane>
    <ui:UiDockPane PaneId="findings" Title="Findings" DefaultSide="Bottom" StartsCollapsed="True" ui:UiIcon.Glyph="{x:Static ui:Glyphs.Search}">
      <ListBox />
    </ui:UiDockPane>
  </ui:UiDockHost.Panes>
  <ui:UiWiringDiagram Title="Pump panel" />
</ui:UiDockHost>
```

What is not a pane is the center. It is always there, and panes do not go into it unless [the host allows it](#panes-in-the-center). For several drawings at once, put [document tabs](document-tabs.md) there.

The left and right sides have the full height; the top and bottom are between them. Several groups at one side share its length.

## Panes in the center

With `CenterTakesPanes="True"` the user can also dock panes in the center: as tabs, or above and below the panes that are there. Give the main pane `DefaultSide="Center"`.

```xml
<ui:UiDockHost CenterTakesPanes="True">
  <ui:UiDockHost.Panes>
    <ui:UiDockPane PaneId="drawing" Title="Drawing" DefaultSide="Center"> ... </ui:UiDockPane>
    <ui:UiDockPane PaneId="sheets" Title="Sheets"> ... </ui:UiDockPane>
  </ui:UiDockHost.Panes>
</ui:UiDockHost>
```

The center gets what the sides leave, so its panes have no `DefaultSize`, and they cannot collapse to an edge. The content of the host shows only while no pane is in the center.
A layout that was saved before the center had panes still loads, and the new pane goes to the center.

## Panes

| Property | For |
|---|---|
| `PaneId` | The name in saved layouts. Without one, `x:Name` counts. Never change it |
| `Title`, `ui:UiIcon.Glyph` | What the tab shows |
| `DefaultSide`, `DefaultSize`, `TabWith`, `StartsCollapsed` | Where the pane starts. `TabWith` is the id of another pane. `DefaultSize` is the width at the left or right, and the height at the top or bottom; the first pane of a side decides |
| `IsOpen` | Whether the pane is shown. It can be bound both ways |
| `CanClose`, `CanFloat`, `CanCollapse` | What the user may do. Code can do everything |
| `IsModified` | Marks unsaved changes with a dot on the tab |
| `State` | `Docked`, `Collapsed`, `Floating` or `Closed`, to read |

A closed pane has no button of its own, so give the user a menu to open it again:

```xml
<Menu>
  <MenuItem Header="_View">
    <MenuItem Header="_Devices" IsCheckable="True" IsChecked="{Binding IsOpen, ElementName=DevicesPane}" />
  </MenuItem>
</Menu>
```

`Closing` comes before the user closes a pane. Set `Cancel` to keep it, for example after a question about unsaved changes. When a window with several panes closes, all of them
stay if one has to. `IsOpen` and `Close` from code do not ask.

A pane stays part of the host in every window: its data context, its theme, `ElementName` bindings and the commands of the app's window keep working. For the same reason,
`Window.GetWindow` in a floating pane gives the window of the app. The windows of panes are among the `OwnedWindows` of the app's window; `UiDockHost.IsPaneWindow` tells them
from dialogs.

## Mouse

- Drag a tab to move one pane, or the free part of the header to move the whole group.
- Dropped anywhere on another pane, it becomes a tab there and comes to the front. Over the tabs, a line shows between which tabs it goes. This also changes the order of tabs.
- Markers show the other places: the four at the edges give it a side, and those next to the middle of a group put it before or after that group.
- Dropped on a center that takes no panes, on the group it is in, or outside the app, the pane gets a window of its own. A window docks the same way, by its header. Escape ends a drag without a change.
- Two clicks on a tab or header float it, or dock it again.
- The handles between the parts resize them.
- A click on a name at an edge slides the pane out. It goes back at a click elsewhere.

## Keyboard

| Key | Does |
|---|---|
| F6, Shift+F6 | Goes to the next or previous part: the center, the panes, the names at the edges, the windows |
| Alt+Minus | Opens the menu of the pane. It has everything that the mouse can do: move, order, tab with another pane, float, dock, collapse and close |
| Alt+Shift+arrow | Docks the pane at that side |
| Shift+Escape | Closes the pane |
| Escape | Puts a pane that slid out back at its edge |
| Tab, then arrows | Reaches the tabs, the buttons and the handles. Arrows change the tab, and move a handle by 10 |
| Alt+Space | In a window of a pane: the menu of Windows, with Move and Size |

A key that the content of a pane or the center uses itself does not get to the host.

## Save the layout

```csharp
File.WriteAllText(path, host.SaveLayout());
if (File.Exists(path)) host.LoadLayout(File.ReadAllText(path));
```

`SaveLayout` gives JSON with the places by pane id: sides, sizes, order, tabs, windows and what is closed or collapsed. `LayoutChanged` tells after each change; saving when the
app closes is enough. Loading can come before the host is shown.

- A pane that the file does not have, such as one that is new in this version of the app, goes where it starts.
- An id that has no pane is skipped, and saved again. When the pane is added to `Panes` later, it gets its place.
- A window that was on a screen that is gone comes back into view.
- Text that is no layout, or a layout of a later version, gives an `InvalidDataException`, and the panes stay where they are. Catch it, because users can change files.

`ResetLayout` puts everything back to where it starts.

## Move panes from code

```csharp
host.Dock(pane, DockSide.Right);             // the last one at that side
host.DockBeside(pane, other, after: false);  // before another pane, at its side
host.DockAsTab(pane, other);
host.Float(pane);                            // with a Rect, at that place
host.Dock(pane);                             // back to where it was
host.Collapse(pane);
host.Expand(pane);
host.Close(pane);
host.Show(pane);                             // opens it, and slides it out when it is at an edge
host.Activate(pane);                         // the same, with the keyboard focus
```

All members are in the [reference](api/docking.md).
