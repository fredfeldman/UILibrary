# Edit tables like a spreadsheet

[All documentation](README.md)

With `AllowBlockEdit`, the user of a [`UiTable`](table.md) edits many cells at once, and can take every edit back.

```xml
<ui:UiTable Title="Wires" ItemsSource="{Binding Wires}" AutoGenerateColumns="False" AllowBlockEdit="True">
  <ui:UiTable.Columns>
    <DataGridTextColumn Header="Wire" Binding="{Binding Number}" />
    <ui:UiColorColumn Header="Color" Binding="{Binding Color}" UseWireCodes="True" />
    <ui:UiNumberColumn Header="Length" Binding="{Binding Length, ValidatesOnDataErrors=True}" />
    <ui:UiDateColumn Header="Tested" Binding="{Binding Tested}" />
    <ui:UiToggleColumn Header="Shielded" Binding="{Binding Shielded}" />
  </ui:UiTable.Columns>
</ui:UiTable>
```

It selects cells instead of rows. With `SelectionUnit="FullRow"` set after it, rows stay selected, and the edits go to the column of the current cell.

## What the user can do

| Keys | Does |
|---|---|
| Ctrl+V | Pastes a block, from Excel or from the table. One value fills all selected cells, and a block repeats in a selection that is a multiple of it |
| Ctrl+D | Copies the first selected cell of each column into those below it. With one row selected, copies the row above |
| Ctrl+Shift+D | Numbers on from the first selected cell |
| Delete, Ctrl+X | Empties the selected cells. With whole rows selected, Delete removes them if `CanUserDeleteRows` is on |
| Alt+Up, Alt+Down | In a cell with a grip: [moves the row](table-rows.md#move-rows) |
| Ctrl+Z, Ctrl+Y | Undo and redo, up to 100 steps |

The same is in the menu of the cells, unless the table has a `ContextMenu` of its own.

A series continues the last number in a text, and keeps its zeros: W101, W102 or X1:09, X1:10. Numbers and dates count on too. If the first selected cells are filled and the rest is empty, the
last two filled ones give the step, so W101, W103 goes on with W105. If all are filled, they are numbered again from the first.

Pasted lines past the last row become new rows when `CanUserAddRows` is on.

## What an edit respects

- Read-only cells are passed over: of the table, the column, the binding or the property. `CanEditCell` decides it for each cell: `table.CanEditCell = (row, column) => row is Wire { IsLocked: false };`
- A value that does not fit stays out, and the others go in. That is one of the wrong type, one that the setter throws at, one that a `ValidationRule` refuses, and one that
  `IDataErrorInfo` or `INotifyDataErrorInfo` calls wrong. The footer tells how many and why.
- Texts are read as the column shows them: `1,250.5 m` in a column with the format `{0:N1} m`, or the name of a choice.
- Rows that a filter hides stay as they are. Rows in a closed group do not: they are part of the table.
- Rows keep their place until the next sorting or filtering.

Numbers and dates are read in the culture of the table's `Language`, which WPF sets to en-US. For users whose Excel writes `1.250,5`, set `Language` for the app.

## From code

```csharp
wiresTable.PasteText("W101\tBK\nW102\tBN");
wiresTable.FillSeries(step: 10);
TableEditResult result = wiresTable.ClearCells();                // result.Rejected has what stayed, with the reason
wiresTable.SetCell(wire, lengthColumn, 2.5);                     // checked, and one step of undo
wiresTable.Undo();
wiresTable.CellsEdited += (_, e) => document.IsChanged = true;   // after each edit, also typed ones, undo and redo
```

- Undo writes the old values into the objects. A cell that the app has changed since then stays. After loading other values into the same rows, call `ClearUndo()`; another `ItemsSource` does it too.
- An app with its own undo leaves `AllowBlockEdit` off, or calls the methods and undoes by the `Changes` of the result.
- In a `DataTable`, a row that was deleted or added cannot come back as the same row, so deleting one forgets the steps before it.

## Columns with fields

| Column | Edits with | About |
|---|---|---|
| `UiComboColumn` | A list | `ItemsSource`, `DisplayMemberPath` and `SelectedValuePath` as in a `ComboBox`. For an enum it needs none of them |
| `UiSuggestColumn` | [`UiSuggestField`](fields.md) | For long lists such as part numbers. `OnlyFromList` refuses other texts |
| `UiDateColumn` | `UiDateField` | For `DateTime` and `DateOnly` |
| `UiColorColumn` | `UiColorField` | For a `Color` or a text such as `#C81E1E`. With `UseWireCodes`, for a text with a code of `WireColors` |
| `UiToggleColumn` | A switch | One click or Space, without an editor |
| `UiButtonColumn` | | A button in each row, with `Click` or a `Command` that gets the row. Not printed or exported |

They work in tables without `AllowBlockEdit` too. F4 opens the list of a cell, and typing on a cell starts its field.

Search, filters, copies and exports use the text of a choice, also where the row holds only its key.

A column has no data context, so `{Binding Sizes}` finds nothing for an `ItemsSource`. Set it in code, or use a resource:

```csharp
sizeColumn.ItemsSource = catalog.WireSizes;
partColumn.ItemsSource = catalog.Parts;
```
