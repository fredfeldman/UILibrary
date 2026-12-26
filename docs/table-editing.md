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
| Ctrl++ | Inserts empty rows above the selected ones, as many as are selected |
| Ctrl+J | Puts copies of the selected rows below them |
| Ctrl+- | Deletes the rows that are selected or have a selected cell |
| Ctrl+F, Ctrl+H | Opens the bar to [find and replace](#find-and-replace). F3 and Shift+F3 go to the next and the previous match |
| Alt+Up, Alt+Down | In a cell with a grip: [moves the row](table-rows.md#move-rows) |
| Ctrl+Z, Ctrl+Y | Undo and redo, up to 100 steps |

The same is in the menu of the cells, unless the table has a `ContextMenu` of its own.

A series continues the last number in a text, and keeps its zeros: W101, W102 or X1:09, X1:10. Numbers and dates count on too. If the first selected cells are filled and the rest is empty, the
last two filled ones give the step, so W101, W103 goes on with W105. If all are filled, they are numbered again from the first.

Pasted lines past the last row become new rows when `CanUserAddRows` is on.

## Insert and duplicate rows

Rows can be inserted and duplicated when `CanUserAddRows` or `AllowInsertRows` is on, and deleted when `CanUserDeleteRows` is on. `AllowInsertRows` does without the empty row at the end:

```xml
<ui:UiTable ItemsSource="{Binding Wires}" AllowBlockEdit="True" CanUserAddRows="False" AllowInsertRows="True" />
```

- The rows need a list that tells of changes, such as an `ObservableCollection`. Their type needs a constructor without parameters, or the app makes the row in the `AddingNewItem` event.
- In a sorted table a new row stays where the user put it until the next sorting. In a group it gets the values of that group.
- A copy has the values of the columns that are not read-only. For the rest, set `CopyRow`: `table.CopyRow = row => ((Wire)row).Clone();`
- A [tree list](tree-list.md) cannot insert rows, because only the app knows where they belong.

## Find and replace

The bar finds texts as the cells show them, in the rows and columns on show. Replacing follows the rules below for edits, and **Replace all** is one step of undo.

A table without `AllowBlockEdit` only finds, and opens the bar from code:

```csharp
ordersTable.OpenFinder();
wiresTable.Finder.Text = "BK";                                   // goes to the first match
wiresTable.Finder.Replacement = "BN";
TableEditResult replaced = wiresTable.Finder.ReplaceAll();
```

## Import from Excel and CSV

`ShowImportButton="True"` puts a button into the toolbar that adds the rows of a file at the end. It works without `AllowBlockEdit` too, but only with it the user can undo.

```csharp
TableEditResult added = wiresTable.ImportFile("wires.xlsx");     // added.UnknownHeaders has the headings without a column
```

- The first row that is not empty has the headings. A heading finds the column with the same heading, with the same band and heading such as `From: Device`, or with the same `UiColumn.Id`.
- For other headings, read the file with `UiImport.Read` and tell `ImportRows` which column each one means.
- Of a workbook, it takes the sheet whose headings suit the table best.
- A value that does not fit is left out, and the new row keeps what it starts with. A message tells about those and about unknown headings.
- It reads `.xlsx`, `.xlsm`, `.csv`, `.tsv` and `.txt`. Older `.xls` files have to be saved as `.xlsx` first.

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
