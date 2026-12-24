# Rows that open, move and have colors

[All documentation](README.md)

These parts of a [`UiTable`](table.md) work alone or together.

```xml
<ui:UiTable Title="Strip X1" ItemsSource="{Binding Terminals}" AutoGenerateColumns="False" CanUserAddRows="False">
  <ui:UiTable.Formats>
    <ui:TableFormat Column="Number" Operator="Blank" Tone="Danger" ToolTip="The terminal has no number" />
    <ui:TableFormat Column="WireCount" Operator="Greater" Value="2" ToolTip="More than two wires" />
  </ui:UiTable.Formats>
  <ui:UiTable.Columns>
    <ui:UiDragColumn />
    <ui:UiDetailsColumn ItemsPath="Wires" />
    <DataGridTextColumn Header="No." Binding="{Binding Number}" />
    <ui:UiNumberColumn Header="Wires" Binding="{Binding WireCount}" />
    <DataGridTextColumn Header="Device" Binding="{Binding FromDevice}" ui:UiColumn.Band="From" />
    <DataGridTextColumn Header="Terminal" Binding="{Binding FromTerminal}" ui:UiColumn.Band="From" />
  </ui:UiTable.Columns>
  <ui:UiTable.RowDetailsTemplate>
    <DataTemplate>
      <ui:UiTable ItemsSource="{Binding Wires}" Margin="74,4,12,12" ShowToolbar="False" ShowFooter="False" AutoGenerateColumns="False" CanUserAddRows="False">
        <ui:UiTable.Columns>
          <DataGridTextColumn Header="Wire" Width="*" Binding="{Binding Number}" />
        </ui:UiTable.Columns>
      </ui:UiTable>
    </DataTemplate>
  </ui:UiTable.RowDetailsTemplate>
</ui:UiTable>
```

## Colors by condition

A `TableFormat` compares a `Column` as a [filter condition](table.md#conditions-and-rules) does, with `Operator`, `Value` and `Second`. `Rule` has rules over several columns, and `Test` is
a condition in code. If more than one of the three is set, all have to be true.

| Property | Does |
|---|---|
| `Tone` | The color: `Warning` unless you say otherwise, `Danger`, `Success`, `Accent`, or `Neutral` for none |
| `Cells` | Colors these columns instead of the one compared: `Cells="Number, Size"` |
| `IsWholeRow` | Colors the row. A format with only a `Rule` or a `Test` does so by itself |
| `IsBold`, `ToolTip` | Bold text, and the reason while the mouse rests on it |

```csharp
wiresTable.Formats.Add(new TableFormat
{
    Test = row => wires.Count(w => w.Number == ((Wire)row).Number) > 1, Cells = "Number", Tone = Tone.Danger, ToolTip = "Another wire has this number",
});
```

- Where two formats fit a cell, the first counts. The same goes for a row. The color of a cell lies over that of its row.
- The colors follow edits, changes of the list, and rows with `INotifyPropertyChanged`. Otherwise call `RefreshFormats()`, also after changing a format that is already in use.
- A format for a column that the table does not have does nothing.
- Reports have the colors. Excel, Word and CSV files do not.
- A `Test` runs for every row in view each time something changes, so keep it quick.
- Not everyone can tell the colors apart, so say the same in a tooltip or a column.

## Rows that open

`UiDetailsColumn` has an arrow that opens the `RowDetailsTemplate` below the row. Space does it too. With `ItemsPath`, a row whose collection is empty has no arrow.

```csharp
stripTable.OpenDetails(terminal);
stripTable.CloseAllDetails();
stripTable.DetailsToggled += (_, e) => LoadWires((Terminal)e.Row);    // for details that are read late
```

- Any number of rows can be open. They stay so while the user sorts, filters and scrolls, until the table gets another `ItemsSource`.
- The details are as wide as the part of the table in view, and do not scroll sideways with the columns.
- Keys and commands in the details belong to them, and so does undo of a table in them.
- Search, filters, reports and exports know the rows of the table only, not what is in the details.
- For rows of one kind on many levels, take a [tree list](tree-list.md).

## Move rows

`UiDragColumn` has a grip. The user drags a row by it, or all selected rows, and a line shows where they go. In a cell of this column, Alt+Up and Alt+Down do the same. Moving is one step of
[undo](table-editing.md) and raises `CellsEdited` with the `MovedRows`.

```csharp
stripTable.MoveRows([terminal], before: otherTerminal);    // null for the end
```

It moves the objects in your collection. That needs an `ObservableCollection`, or another list with `INotifyCollectionChanged`, and a table that is not read-only. While the table is sorted or grouped, the rows have
no place of their own, so nothing moves and the footer says why. With a filter, a row goes next to the one that the user sees there.

To drag rows to another control, add what it takes. A [wiring diagram](wiring-diagram.md) takes a `DeviceDefinition`:

```csharp
partsDrag.Dragging += (_, e) =>
{
    if (e.Rows is [Part { Device: { } device }]) e.Data.SetData(typeof(DeviceDefinition), device);
};
```

`CanReorder="False"` is for lists whose rows only go elsewhere. A table does not take rows of another table.

## Headings over several columns

Neighbors with the same `ui:UiColumn.Band` get one heading above theirs. If the user drags a column in between, both parts keep the heading. So they do at the edge of frozen columns.

The list of columns, the filter builder and files write both, as in "From: Device". Printed tables have the heading as on screen.
