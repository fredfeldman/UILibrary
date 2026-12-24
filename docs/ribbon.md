# Ribbon and menu button

[All documentation](README.md)

## Ribbon

`UiRibbon` holds the commands of a window in tabs and groups. Put it at the top, below the title bar.

```xml
<DockPanel>
  <ui:UiRibbon DockPanel.Dock="Top">
    <ui:UiRibbon.QuickAccess>
      <Button Content="Save" Command="ApplicationCommands.Save" ui:UiIcon.Glyph="{x:Static ui:Glyphs.Save}" />
    </ui:UiRibbon.QuickAccess>
    <ui:UiRibbonTab Header="Home">
      <ui:UiRibbonGroup Header="Edit" ui:UiIcon.Glyph="{x:Static ui:Glyphs.Edit}">
        <Button Content="Paste" Command="ApplicationCommands.Paste" ui:UiRibbon.Size="Large" ui:UiIcon.Glyph="{x:Static ui:Glyphs.Edit}" />
        <Button Content="Copy" Command="ApplicationCommands.Copy" ui:UiIcon.Glyph="{x:Static ui:Glyphs.Columns}" />
        <Button Content="Delete" Command="ApplicationCommands.Delete" ui:UiIcon.Glyph="{x:Static ui:Glyphs.Delete}" />
        <Separator />
        <CheckBox Content="Show the grid" />
      </ui:UiRibbonGroup>
    </ui:UiRibbonTab>
  </ui:UiRibbon>
  <TextBox />
</DockPanel>
```

The controls are those of WPF. A `Button`, `ToggleButton`, `RadioButton` or `UiMenuButton` directly in a group gets the look of the ribbon, unless it has a `Style`. One in a
panel of your own needs `Style="{DynamicResource Ui.Ribbon.Button}"`. Use plain text as `Content`: it is also the tooltip where only the icon shows.

| Property | For |
|---|---|
| `ui:UiRibbon.Size` | `Large` is as high as the group. `Small`, the usual, has up to three under each other. `Icon` shows no text |
| `ui:UiIcon.Glyph` | The icon. Give the groups one too, for when they are one button |
| `QuickAccess` | Buttons before the tabs, which are there in every tab |
| `TabRowContent` | What is at the right end of the row of tabs |

A `Separator` draws a line and starts a new column. A field takes one row, and one with a `Label` takes the whole height.

## When the window gets narrower

The groups shrink from the right, all of them one step before any takes the next: large buttons become small, then the texts go, then the group becomes one button that opens it. A
step that saves no room is left out. When even that is too wide, the last groups are cut off, so give the window a `MinWidth`.

A double click on a tab, the arrow at the right or Ctrl+F1 leaves only the tabs. A click on one then opens it over the window, until a command is chosen. Bind `IsMinimized` to
keep the choice.

## Tabs for a selection

```xml
<ui:UiRibbon>
  <ui:UiRibbonTab Header="Home" />
  <ui:UiRibbonTab Header="Wire" IsContextual="True" Visibility="Collapsed" />
</ui:UiRibbon>
```

`IsContextual` colors the tab. Show it with `Visibility` while there is something for it. When a selected tab goes, the first one is selected.

## Focus and keyboard

The work keeps the focus while the ribbon is clicked, and `Cut` or `Delete` act on it. A field in the ribbon takes the focus; Escape gives it back.

| Key | Does |
|---|---|
| Alt or F10, alone | Shows letters over the tabs. A letter opens the tab and shows those of its controls |
| Escape | Goes one step back |
| An arrow, while letters show | Goes to the tabs. From there, Down goes to the controls |
| Ctrl+F1 | Leaves only the tabs, or shows all again |

The ribbon takes a free letter of each text. These can change when you add a control, so set `ui:UiRibbon.KeyTip` where users should learn one. It can have two letters, such as `FS`,
but no other one may then be `F`.

## Menu button

`UiMenuButton` opens a menu, in a ribbon or anywhere else. With `IsSplit`, only the arrow opens it, and the rest is a button with its own `Command` or `Click`.

```xml
<ui:UiMenuButton Content="Export" IsSplit="True" Command="ApplicationCommands.Save">
  <ui:UiMenuButton.Menu>
    <ContextMenu>
      <MenuItem Header="Excel workbook" />
      <MenuItem Header="CSV file" />
    </ContextMenu>
  </ui:UiMenuButton.Menu>
</ui:UiMenuButton>
```

Down, Alt+Down and F4 open the menu too. Its items have the data context of the button, and their commands go on from the button. `ElementName` does not work in them.

All members are in the [reference](api/ribbon.md).
