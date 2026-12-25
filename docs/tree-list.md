# Tree list

[All documentation](README.md)

`UiTreeList` is a [table](table.md) whose rows can have rows below them. Set `Roots` instead of `ItemsSource`, and name the property with the objects below
each one in `ChildrenPath`.

```xml
<ui:UiTreeList Title="Parts" Roots="{Binding Assemblies}" ChildrenPath="Parts" AutoExpandLevels="1">
  <ui:UiTreeList.Columns>
    <DataGridTextColumn Header="Part" Width="*" Binding="{Binding Name}" />
    <ui:UiNumberColumn Header="Weight" Binding="{Binding Weight, StringFormat=N1}" ui:UiColumn.Summary="Sum" />
  </ui:UiTreeList.Columns>
</ui:UiTreeList>
```

To sum up a flat list by its properties instead, take a [pivot table](numbers.md#pivot-table). For tasks with dates, the [Gantt chart](planning.md#gantt-chart) has a tree list with bars next to it.

The first column shows the tree. It keeps the chevrons when it is dragged elsewhere, and the user cannot hide it. Columns, editing, printing and export are those of
the table.

## Objects

- For objects of several types, set `ChildrenSelector` in code: `tree.ChildrenSelector = o => (o as Assembly)?.Parts;`
- Collections with `INotifyCollectionChanged`, such as `ObservableCollection`, are followed. For others, and after a property got another collection, call `Reload()`.
- The whole tree is read at once, so it does not suit a source without an end, such as a disk.
- An object has one place in the tree. Where it is found twice, the last one counts. To move it, change the two collections in either order; it stays open when it is
  added before it is removed.

## Open and close

In the tree column, Right opens a row, and Left closes it or goes to the row above. The menu of the headers has **Expand all** and **Collapse all**, which are also
the commands `UiTreeList.ExpandAllCommand` and `CollapseAllCommand` for your own buttons.

```csharp
tree.Expand(assembly);
tree.Reveal(part);              // opens what is above it, selects it and scrolls to it
var above = tree.ParentOf(part);
```

## What differs from a table

| | In a tree list |
|---|---|
| Search and filters | Also look in closed rows. They show what they find with the rows above it, and afterwards the rows are open as before |
| Sorting | Sorts the rows below each row, by one column |
| Totals and the footer | Count closed rows too, but not a row that shows only because of one below it |
| Grouping, adding and deleting rows | Not there. Change your collections instead |
| Print, Excel and Word | Have the rows on show, with their indent. CSV has no indent |

A `CellStyle` of your own needs `BasedOn="{StaticResource Ui.TreeList.Cell}"`, or the chevrons are gone.
