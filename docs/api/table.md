# UILibrary.Wpf.Table

Made from the code by `tools/ApiDocs`; do not edit. [All documentation](../README.md)

| Type | About |
|---|---|
| [`CellChange`](#cellchange) | A cell that has another value now. |
| [`CellDifference`](#celldifference) | A cell that is not the same in both revisions, with the texts that the table shows. |
| [`ChangeColumnContent`](#changecolumncontent) |  |
| [`FilterCondition`](#filtercondition) | Compares the cells of one column with a value. |
| [`FilterGroup`](#filtergroup) | Rules that count together. |
| [`FilterMatch`](#filtermatch) | Whether all rules of a `FilterGroup` have to be true, or one of them. |
| [`FilterOperator`](#filteroperator) | How a `FilterCondition` compares. |
| [`FilterRule`](#filterrule) | A `FilterCondition`, or a `FilterGroup` of them. |
| [`FilterValue`](#filtervalue) | One distinct value in a column filter. |
| [`PivotArea`](#pivotarea) | Where a `PivotField` is in a `UiPivotTable`. |
| [`PivotField`](#pivotfield) | A property of the source rows, and what a `UiPivotTable` does with it. |
| [`PivotRow`](#pivotrow) | A row of a `UiPivotTable`: the source rows with the same value in a field. |
| [`RejectedCell`](#rejectedcell) | A cell that did not take its new value. |
| [`RowChange`](#rowchange) | One row of a `UiCompareTable`. |
| [`RowChangeKind`](#rowchangekind) |  |
| [`StatusRule`](#statusrule) | Maps a cell value to a badge tone. |
| [`SummaryCell`](#summarycell) | A computed summary-row cell. |
| [`SummaryKind`](#summarykind) |  |
| [`TableEditKind`](#tableeditkind) | What changed the cells of a `UiTable`. |
| [`TableEditResult`](#tableeditresult) | What an edit of a `UiTable` did, and what it could not do. |
| [`TableFinder`](#tablefinder) | Finds and replaces texts in the rows and columns that a `UiTable` shows. |
| [`TableFormat`](#tableformat) | Colors cells or rows of a `UiTable` that meet a condition, such as a wire without a number. |
| [`TableMatch`](#tablematch) | A cell that a `TableFinder` found. |
| [`UiBarcodeColumn`](#uibarcodecolumn) | Read-only column that shows the value as a `UiBarcode`. |
| [`UiButtonColumn`](#uibuttoncolumn) | Column with a button in each row, for a click or Space. |
| [`UiChangeColumn`](#uichangecolumn) | Column of a `UiCompareTable` that says in words what happened to the row. |
| [`UiColorColumn`](#uicolorcolumn) | Column for a color, shown as a swatch with its code. |
| [`UiColumn`](#uicolumn) | Attached options for any DataGrid column. |
| [`UiComboColumn`](#uicombocolumn) | Column with a choice from a list. |
| [`UiCompareTable`](#uicomparetable) | Shows what is different between two revisions of a list, such as the wires of a panel: added rows, removed rows, and the cells that changed. |
| [`UiDateColumn`](#uidatecolumn) | Column for a date, with a calendar. |
| [`UiDetailsColumn`](#uidetailscolumn) | A narrow column with an arrow that opens the details of a row, which are the RowDetailsTemplate of the table: its terminals in a table of their own, for example. |
| [`UiDragColumn`](#uidragcolumn) | A narrow column with a grip for dragging a row, or all selected ones: to another place in the table, and to other controls with `UiDragColumn.Dragging`. |
| [`UiEditorColumn`](#uieditorcolumn) | What the editor columns share: text that shows the value, and a field that edits it. |
| [`UiFilterBuilder`](#uifilterbuilder) | Lets the user make a filter of several rules for a `UiTable`, with "all of these" and "any of these" in each other. |
| [`UiNumberColumn`](#uinumbercolumn) | Right-aligned number column. |
| [`UiPivotFields`](#uipivotfields) | Lets the user choose which fields of a `UiPivotTable` are in its rows, columns and values, and in what order. |
| [`UiPivotTable`](#uipivottable) | Sums up a list by some of its properties, such as the cost of parts by panel and kind, with a column for each month. |
| [`UiProgressColumn`](#uiprogresscolumn) | Read-only column that shows a number as a data bar with its text beside it. |
| [`UiRowDragEventArgs`](#uirowdrageventargs) | The user starts to drag rows by a `UiDragColumn`. |
| [`UiRowEventArgs`](#uiroweventargs) | The row whose button in a `UiButtonColumn` was pressed. |
| [`UiSparklineColumn`](#uisparklinecolumn) | Read-only column with a `UiSparkline` of the numbers in a list of each row. |
| [`UiStatusColumn`](#uistatuscolumn) | Read-only column that shows the value as a colored badge. |
| [`UiSuggestColumn`](#uisuggestcolumn) | Text column that suggests values while the user types, such as part numbers. |
| [`UiTable`](#uitable) | Data table: a DataGrid with a toolbar, search, per-column filters, grouping, a summary row and a status footer. |
| [`UiTableBandRow`](#uitablebandrow) | Headings over neighboring columns with the same `UiColumn.Band`. |
| [`UiTableFilterPanel`](#uitablefilterpanel) | Contents of the column filter drop-down: a condition, and a searchable checklist of the column's values. |
| [`UiTableGroupSummaryRow`](#uitablegroupsummaryrow) | The totals of a group of a `UiTable`, in its heading. |
| [`UiTableStrip`](#uitablestrip) | A row in the template of a `UiTable` whose parts line up with its columns. |
| [`UiTableSummaryRow`](#uitablesummaryrow) | Summary cells lined up with the columns of the UiTable whose template contains this element. |
| [`UiToggleColumn`](#uitogglecolumn) | Column with a switch for a yes or no. |
| [`UiTreeList`](#uitreelist) | A `UiTable` whose rows can have rows below them. |

## CellChange

`sealed record CellChange`

A cell that has another value now.

| Constructor | About |
|---|---|
| `CellChange(object Row, DataGridColumn Column, object? OldValue, object? NewValue)` | A cell that has another value now. |

| Property | Type | About |
|---|---|---|
| `Column` | `DataGridColumn` |  |
| `NewValue` | `object?` |  |
| `OldValue` | `object?` |  |
| `Row` | `object` |  |


## CellDifference

`sealed record CellDifference`

A cell that is not the same in both revisions, with the texts that the table shows.

| Constructor | About |
|---|---|
| `CellDifference(DataGridColumn Column, string Before, string After)` | A cell that is not the same in both revisions, with the texts that the table shows. |

| Property | Type | About |
|---|---|---|
| `After` | `string` |  |
| `Before` | `string` |  |
| `Column` | `DataGridColumn` |  |


## ChangeColumnContent

`enum ChangeColumnContent`

| Value | About |
|---|---|
| `Kind` | "Added", "Removed" or "Changed" as a badge. |
| `Details` | The changed cells with their values, such as "Size: 1.5 → 2.5". |


## FilterCondition

`sealed record FilterCondition : FilterRule`

Compares the cells of one column with a value. Texts compare as the cell shows them and ignore case; numbers and dates compare as such.

| Constructor | About |
|---|---|
| `FilterCondition(string Column, FilterOperator Operator, object? Value = null, object? Second = null)` | Compares the cells of one column with a value. Texts compare as the cell shows them and ignore case; numbers and dates compare as such. |

| Property | Type | About |
|---|---|---|
| `Column` | `string` | The `UiColumn.Id` of the column, which is the property it shows unless the app sets another. |
| `Operator` | `FilterOperator` |  |
| `Second` | `object?` | The end of `FilterOperator.Between`. |
| `Value` | `object?` | A number, a date or a text. A text for a number or a date is read in the culture of the table. A date without a time means the whole day. |


## FilterGroup

`sealed record FilterGroup : FilterRule`

Rules that count together. Groups can be in groups.

| Constructor | About |
|---|---|
| `FilterGroup(FilterMatch Match, IReadOnlyList<FilterRule> Rules)` | Rules that count together. Groups can be in groups. |

| Property | Type | About |
|---|---|---|
| `Match` | `FilterMatch` |  |
| `Rules` | `IReadOnlyList<FilterRule>` |  |

| Method | About |
|---|---|
| `FilterGroup All(params FilterRule[] rules)` (static) | All of the rules have to be true. |
| `FilterGroup Any(params FilterRule[] rules)` (static) | One of the rules has to be true. |


## FilterMatch

`enum FilterMatch`

Whether all rules of a `FilterGroup` have to be true, or one of them.

| Value | About |
|---|---|
| `All` |  |
| `Any` |  |


## FilterOperator

`enum FilterOperator`

How a `FilterCondition` compares.

| Value | About |
|---|---|
| `Contains` |  |
| `DoesNotContain` |  |
| `StartsWith` |  |
| `EndsWith` |  |
| `Equals` |  |
| `NotEquals` |  |
| `Greater` |  |
| `GreaterOrEqual` |  |
| `Less` |  |
| `LessOrEqual` |  |
| `Between` | From the first value to the second, both included. |
| `Blank` | Has nothing, or only spaces. |
| `NotBlank` |  |


## FilterRule

`abstract record FilterRule`

A `FilterCondition`, or a `FilterGroup` of them.


## FilterValue

`sealed class FilterValue`

One distinct value in a column filter.

| Constructor | About |
|---|---|
| `FilterValue(string text, int count, bool isSelected)` | One distinct value in a column filter. |

| Property | Type | About |
|---|---|---|
| `Count` | `int` |  |
| `Display` | `string` |  |
| `IsSelected` | `bool` |  |
| `Text` | `string` |  |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## PivotArea

`enum PivotArea`

Where a `PivotField` is in a `UiPivotTable`.

| Value | About |
|---|---|
| `None` |  |
| `Row` |  |
| `Column` |  |
| `Value` |  |


## PivotField

`class PivotField`

A property of the source rows, and what a `UiPivotTable` does with it.

| Property | Type | About |
|---|---|---|
| `Area` | `PivotArea` | None keeps the field out of the table, for the user to choose it later. |
| `Format` | `string?` | For a value, how the result is shown. For a row or a column, it also groups: with "yyyy", all days of a year are one. |
| `Header` | `string?` | Name on screen. The path if not set. |
| `Path` | `string?` | Property of a source row. A value that counts can go without, and then counts all rows. |
| `Summary` | `SummaryKind` | What is made of the values. Only for `PivotArea.Value`. |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## PivotRow

`sealed class PivotRow`

A row of a `UiPivotTable`: the source rows with the same value in a field.

| Property | Type | About |
|---|---|---|
| `Children` | `IReadOnlyList<PivotRow>` | The rows below this one, in their own order and without a filter. |
| `Field` | `PivotField?` | The field that this row is about. |
| `Key` | `object?` | The value itself. Where a format puts several together, the lowest one. |
| `Name` | `string` | What the source rows have in common, as text. |
| `Parent` | `PivotRow?` | The row above, or null at the first level. |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## RejectedCell

`sealed record RejectedCell`

A cell that did not take its new value. Row and Column are null where the table has no cell for the text.

| Constructor | About |
|---|---|
| `RejectedCell(object? Row, DataGridColumn? Column, string Text, string Reason)` | A cell that did not take its new value. Row and Column are null where the table has no cell for the text. |

| Property | Type | About |
|---|---|---|
| `Column` | `DataGridColumn?` |  |
| `Reason` | `string` |  |
| `Row` | `object?` |  |
| `Text` | `string` |  |


## RowChange

`sealed record RowChange`

One row of a `UiCompareTable`.

| Constructor | About |
|---|---|
| `RowChange(RowChangeKind Kind, object? Before, object? After, IReadOnlyList<CellDifference> Cells)` | One row of a `UiCompareTable`. |

| Property | Type | About |
|---|---|---|
| `After` | `object?` | Null for a removed row. |
| `Before` | `object?` | Null for an added row. |
| `Cells` | `IReadOnlyList<CellDifference>` | The cells that differ. Empty unless the row is changed. |
| `Kind` | `RowChangeKind` |  |


## RowChangeKind

`enum RowChangeKind`

| Value | About |
|---|---|
| `Unchanged` |  |
| `Added` |  |
| `Removed` |  |
| `Changed` |  |


## StatusRule

`class StatusRule`

Maps a cell value to a badge tone.

| Property | Type | About |
|---|---|---|
| `Tone` | `Tone` |  |
| `Value` | `string` | Compared with the cell value's text, ignoring case. |


## SummaryCell

`sealed record SummaryCell`

A computed summary-row cell.

| Constructor | About |
|---|---|
| `SummaryCell(DataGridColumn Column, string Caption, string Text)` | A computed summary-row cell. |

| Property | Type | About |
|---|---|---|
| `Caption` | `string` |  |
| `Column` | `DataGridColumn` |  |
| `Text` | `string` |  |


## SummaryKind

`enum SummaryKind`

| Value | About |
|---|---|
| `None` |  |
| `Sum` |  |
| `Average` |  |
| `Count` |  |
| `Min` |  |
| `Max` |  |


## TableEditKind

`enum TableEditKind`

What changed the cells of a `UiTable`.

| Value | About |
|---|---|
| `Typing` |  |
| `Paste` |  |
| `Fill` |  |
| `Clear` |  |
| `AddRow` |  |
| `DeleteRows` |  |
| `MoveRows` |  |
| `Undo` |  |
| `Redo` |  |
| `InsertRows` |  |
| `DuplicateRows` |  |
| `Replace` |  |
| `Import` |  |


## TableEditResult

`sealed class TableEditResult : EventArgs`

What an edit of a `UiTable` did, and what it could not do.

| Property | Type | About |
|---|---|---|
| `AddedRows` | `IReadOnlyList<object>` |  |
| `Changes` | `IReadOnlyList<CellChange>` | The changed cells, without those of added rows. |
| `HasChanges` | `bool` | False when nothing is different from before. |
| `Kind` | `TableEditKind` |  |
| `MovedRows` | `IReadOnlyList<object>` |  |
| `Rejected` | `IReadOnlyList<RejectedCell>` |  |
| `RemovedRows` | `IReadOnlyList<object>` |  |
| `UnknownHeaders` | `IReadOnlyList<string>` | Headings of an import for which the table has no column. |


## TableFinder

`sealed class TableFinder`

Finds and replaces texts in the rows and columns that a `UiTable` shows. The bar above the table shows it.

| Property | Type | About |
|---|---|---|
| `CanReplace` | `bool` | Whether the table lets the user replace: it needs AllowBlockEdit, which has undo. |
| `Current` | `TableMatch?` | The match that is selected in the table. |
| `IsOpen` | `bool` | Whether the bar shows. |
| `MatchCase` | `bool` |  |
| `Matches` | `IReadOnlyList<TableMatch>` | Row by row, in the order of the columns. |
| `Message` | `string` | What the last search or replacement did, such as "2 of 5". |
| `Replacement` | `string` |  |
| `Text` | `string` | What to look for, in the texts as the cells show them. Setting it goes to the first match. |
| `WholeCell` | `bool` | Finds only cells that have nothing but the text. |

| Method | About |
|---|---|
| `void FindNext()` |  |
| `void FindPrevious()` |  |
| `void Replace()` | Replaces the text in the selected match, and goes to the next one. |
| `TableEditResult ReplaceAll()` | Replaces the text in every match, as one step of undo. |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## TableFormat

`class TableFormat`

Colors cells or rows of a `UiTable` that meet a condition, such as a wire without a number. All conditions that are set have to be true. Where two formats fit one cell or one row, the first in `UiTable.Formats` counts.

| Property | Type | About |
|---|---|---|
| `Cells` | `string?` | Colors the cells of these columns, by their ids with commas between them, instead of those of `TableFormat.Column`. |
| `Column` | `string?` | The `UiColumn.Id` of the column to compare, which is the property it shows unless the app sets another. |
| `IsBold` | `bool` |  |
| `IsWholeRow` | `bool` | Colors the row instead of cells. Without a `TableFormat.Column` or `TableFormat.Cells`, that is so anyway. |
| `Operator` | `FilterOperator` | How the cells of `TableFormat.Column` are compared. |
| `Rule` | `FilterRule?` | Rules over several columns. |
| `Second` | `object?` | The end of `FilterOperator.Between`. |
| `Test` | `Predicate<object>?` | A condition in code. It gets the row. |
| `Tone` | `Tone` | The color behind the cell or the row. Neutral has none. |
| `ToolTip` | `string?` | Says why, while the mouse rests on it. Not everyone can tell the colors apart. |
| `Value` | `object?` | See `FilterCondition`. |

| Attached property | Type | About |
|---|---|---|
| `TableFormat.AppliedTone` | `Tone` | Set by the table on cells and rows, for the style. |
| `TableFormat.IsRowSelected` | `bool` | Set by the style of the rows for the cells in them. Unlike a binding to the row, it also holds for a cell whose column is just being removed. |


## TableMatch

`sealed record TableMatch`

A cell that a `TableFinder` found.

| Constructor | About |
|---|---|
| `TableMatch(object Row, DataGridColumn Column)` | A cell that a `TableFinder` found. |

| Property | Type | About |
|---|---|---|
| `Column` | `DataGridColumn` |  |
| `Row` | `object` |  |


## UiBarcodeColumn

`class UiBarcodeColumn : DataGridBoundColumn`

Read-only column that shows the value as a `UiBarcode`. Search, filters and exports use its text.

| Property | Type | About |
|---|---|---|
| `BarHeight` | `double` | Height of bars, without the text below them. |
| `Correction` | `QrCorrection` | How much of a QR code may be damaged. |
| `Kind` | `BarcodeKind` |  |
| `ModuleSize` | `double` | Width of the narrowest bar or one small square, in 1/96 inch. The code gets smaller when the column is narrow. |
| `ShowText` | `bool` | Writes the text below bars. |


## UiButtonColumn

`class UiButtonColumn : DataGridColumn`

Column with a button in each row, for a click or Space. `UiButtonColumn.Command` gets the row as its parameter. Reports and exports leave the column out.

| Property | Type | About |
|---|---|---|
| `ButtonStyle` | `string` | Key of the style of the buttons. |
| `Command` | `ICommand?` | Gets the row. Rows for which it cannot run have a dim button. |
| `Content` | `string?` | The caption. |
| `Glyph` | `string?` | An icon before the caption, or alone. See `Glyphs`. |
| `ToolTip` | `string?` | Shown while the mouse rests on the button. Screen readers read it for a button with only an icon. |

| Event | About |
|---|---|
| `Click` |  |


## UiChangeColumn

`class UiChangeColumn : DataGridColumn`

Column of a `UiCompareTable` that says in words what happened to the row. It can be searched, filtered, printed and exported.

| Property | Type | About |
|---|---|---|
| `Content` | `ChangeColumnContent` |  |


## UiColorColumn

`class UiColorColumn : UiEditorColumn`

Column for a color, shown as a swatch with its code. The property is a Color or a text such as #C81E1E. With `UiColorColumn.UseWireCodes` it is a text with a code of `WireColors`, such as BK or GNYE.

| Property | Type | About |
|---|---|---|
| `UseWireCodes` | `bool` | Takes the wire colors of IEC 60757 instead of any color. Their names work in search and when pasting. |


## UiColumn

`static class UiColumn`

Attached options for any DataGrid column.

| Attached property | Type | About |
|---|---|---|
| `UiColumn.Summary` | `SummaryKind` | Aggregate shown in the summary row, over the rows that pass the filters. |
| `UiColumn.SummaryFormat` | `string` | Format of the summary value. Defaults to the column binding's StringFormat. |
| `UiColumn.AllowFilter` | `bool` |  |
| `UiColumn.Alignment` | `HorizontalAlignment` | Alignment of the header and summary. UiNumberColumn sets it to Right. |
| `UiColumn.Id` | `string` | Name of the column in saved layouts and in filter rules. Without it, the property that the column shows, or else its header. |
| `UiColumn.Band` | `string` | Heading over this column and its neighbors with the same one, such as "From" over Device and Terminal. |
| `UiColumn.CanFilter` | `bool` |  |
| `UiColumn.IsFiltered` | `bool` |  |
| `UiColumn.MirrorColumn` | `bool` | Set by the header style: copies Alignment, CanFilter and IsFiltered from the header's column. |
| `UiColumn.AutoStyle` | `bool` | Set by the DataGrid style. DataGrid columns ignore implicit styles for their cell content, so the themed element styles are assigned to every column that has none of its own. |


## UiComboColumn

`class UiComboColumn : UiEditorColumn`

Column with a choice from a list. Without `UiComboColumn.ItemsSource`, a property of an enum type offers its values. Search, filters, copies and exports use the text of the choice, also where the row holds only its key.

| Property | Type | About |
|---|---|---|
| `DisplayMemberPath` | `string?` | Property of a choice to show. Without it, the text of the choice itself. |
| `ItemsSource` | `IEnumerable?` | The choices. A column has no data context, so set this in code or bind it to a resource. |
| `SelectedValuePath` | `string?` | Property of a choice that the row holds. Without it, the row holds the choice itself. |


## UiCompareTable

`class UiCompareTable : UiTable`

Shows what is different between two revisions of a list, such as the wires of a panel: added rows, removed rows, and the cells that changed. Read-only. A removed row stands where it was. Columns, search, filters, printing and export work as in the table.

Set `UiCompareTable.Before` and `UiCompareTable.After` instead of ItemsSource. A row that is in both shows its later values.

| Property | Type | About |
|---|---|---|
| `After` | `IEnumerable?` | The rows of the later revision. They need their own objects, not those of `UiCompareTable.Before` with other values. |
| `Before` | `IEnumerable?` | The rows of the earlier revision. |
| `Changes` | `IReadOnlyList<RowChange>` | Every row with what happened to it, also the unchanged ones, in the order of the table without sorting. |
| `KeyPath` | `string?` | The property that tells which rows belong together, such as a wire number, or several with commas between them. Rows with an empty key, and all rows when this is not set, belong together only when every column is the same. |
| `KeySelector` | `Func<object, object?>?` | Finds the key in another way than by a property. Goes before `UiCompareTable.KeyPath`. |
| `ShowUnchanged` | `bool` | False leaves only the rows that differ. Default: `True`. |

| Attached property | Type | About |
|---|---|---|
| `UiCompareTable.IgnoreChanges` | `bool` | On a column: shows it, but takes no notice of its differences, such as the date of the last edit. |

| Method | About |
|---|---|
| `RowChange? ChangeOf(object row)` | What happened to a row of the table, or null for an object that is not in it. |
| `void Compare()` | Compares again, for lists or rows that do not tell of changes. |

| Event | About |
|---|---|
| `Compared` | After each comparison. |


## UiDateColumn

`class UiDateColumn : UiEditorColumn`

Column for a date, with a calendar. Works with DateTime and DateOnly. Shows the short date unless the binding has a StringFormat.

| Property | Type | About |
|---|---|---|
| `Binding` | `BindingBase` |  |


## UiDetailsColumn

`class UiDetailsColumn : DataGridColumn`

A narrow column with an arrow that opens the details of a row, which are the RowDetailsTemplate of the table: its terminals in a table of their own, for example. Space opens and closes them too.

| Property | Type | About |
|---|---|---|
| `ItemsPath` | `string?` | Property with the collection that the details show. A row where it is empty gets no arrow. Without it, every row has one. |


## UiDragColumn

`class UiDragColumn : DataGridColumn`

A narrow column with a grip for dragging a row, or all selected ones: to another place in the table, and to other controls with `UiDragColumn.Dragging`. In its cells, Alt with the up and down keys moves rows too.

| Property | Type | About |
|---|---|---|
| `CanReorder` | `bool` | False when rows are only dragged to other controls. |

| Event | About |
|---|---|
| `Dragging` | Before the rows leave their place. Add data for other controls, or cancel. |


## UiEditorColumn

`abstract class UiEditorColumn : DataGridBoundColumn`

What the editor columns share: text that shows the value, and a field that edits it.


## UiFilterBuilder

`class UiFilterBuilder : Control`

Lets the user make a filter of several rules for a `UiTable`, with "all of these" and "any of these" in each other. A table shows one from its toolbar with `UiTable.ShowFilterBuilderButton`; put one beside a table to have it always in view.

| Property | Type | About |
|---|---|---|
| `Filter` | `FilterGroup?` | The rules as they are on screen, without unfinished ones. Null when there are none. |
| `Table` | `UiTable?` | The table that gives the columns and takes the filter. |

| Method | About |
|---|---|
| `bool Apply()` | Filters the table. False when a value is not right, which then shows at its field. |
| `void Clear()` | Takes the filter away. |
| `void Reload()` | Shows the filter that the table has, and forgets what was not applied. |

| Event | About |
|---|---|
| `Applied` | After the filter went to the table, by the buttons or by `UiFilterBuilder.Apply`. |


## UiNumberColumn

`class UiNumberColumn : DataGridTextColumn`

Right-aligned number column. The display uses the binding's StringFormat; editing uses the plain number.


## UiPivotFields

`class UiPivotFields : Control`

Lets the user choose which fields of a `UiPivotTable` are in its rows, columns and values, and in what order. Put it beside the table or in a drop-down.

| Property | Type | About |
|---|---|---|
| `Table` | `UiPivotTable?` | The table that has the fields. |


## UiPivotTable

`class UiPivotTable : UiTreeList`

Sums up a list by some of its properties, such as the cost of parts by panel and kind, with a column for each month. The rows open and close, and search, sorting, printing and export work as in a `UiTreeList`.

Set `UiPivotTable.Source` and `UiPivotTable.Fields`. The table makes its rows and columns itself. A source with INotifyCollectionChanged is followed; after a change inside an object, call `UiPivotTable.Reload`.

| Property | Type | About |
|---|---|---|
| `Fields` | `ObservableCollection<PivotField>` | What is in the rows, the columns and the cells. The order counts: the first row field is the outermost. Without a value field, the cells count the source rows. |
| `MaximumColumns` | `int` | The most values of the column fields that get a column. A field such as a serial number would make so many that nobody could read them. The footer tells when some are left out, and totals include them. Default: `100`. |
| `ShowTotalColumn` | `bool` | Has a column at the end with the total of each row. Only when there are column fields. Default: `True`. |
| `ShowTotalRow` | `bool` | Has the total of each column below the rows. With a search or a filter, that of the rows it finds. Default: `True`. |
| `Source` | `IEnumerable?` | The list to sum up. |

| Method | About |
|---|---|
| `IReadOnlyList<object> ItemsOf(PivotRow row, DataGridColumn? column = null)` | The source rows behind a row, or behind one of its cells, for example to list them after a double-click. |

| Event | About |
|---|---|
| `Summarized` | After the source was read, also when it came by a change in the list. |


## UiProgressColumn

`class UiProgressColumn : DataGridBoundColumn`

Read-only column that shows a number as a data bar with its text beside it.

| Property | Type | About |
|---|---|---|
| `Maximum` | `double` |  |
| `Minimum` | `double` |  |


## UiRowDragEventArgs

`sealed class UiRowDragEventArgs : EventArgs`

The user starts to drag rows by a `UiDragColumn`.

| Constructor | About |
|---|---|
| `UiRowDragEventArgs(IReadOnlyList<object> rows, DataObject data)` | The user starts to drag rows by a `UiDragColumn`. |

| Property | Type | About |
|---|---|---|
| `Cancel` | `bool` | Leaves the rows where they are. |
| `Data` | `DataObject` | Add here what the target understands, such as a `DeviceDefinition` for a wiring diagram. |
| `Rows` | `IReadOnlyList<object>` | The row under the mouse, or all selected rows when it is one of them. |


## UiRowEventArgs

`sealed class UiRowEventArgs : EventArgs`

The row whose button in a `UiButtonColumn` was pressed.

| Constructor | About |
|---|---|
| `UiRowEventArgs(object row)` | The row whose button in a `UiButtonColumn` was pressed. |

| Property | Type | About |
|---|---|---|
| `Row` | `object` |  |


## UiSparklineColumn

`class UiSparklineColumn : DataGridBoundColumn`

Read-only column with a `UiSparkline` of the numbers in a list of each row. It has no search, filter or total, and cannot sort unless SortMemberPath and CanUserSort are set. Copies and exports leave it out, unless ClipboardContentBinding gives them a value.

| Property | Type | About |
|---|---|---|
| `ClipboardContentBinding` | `BindingBase?` |  |
| `Format` | `string` | Number format in the tooltip and for screen readers. |
| `Kind` | `SparklineKind` |  |
| `Maximum` | `double` | The value at the upper edge in every row. NaN, the default, fits each row to its own data. |
| `Minimum` | `double` | The value at the lower edge in every row. NaN, the default, fits each row to its own data. |
| `NormalFrom` | `double` | Start of the normal range, drawn as a band. NaN means no lower end. |
| `NormalTo` | `double` | End of the normal range. NaN means no upper end. |
| `ShowExtremes` | `bool` |  |
| `Unit` | `string?` | Unit in the tooltip and for screen readers. |


## UiStatusColumn

`class UiStatusColumn : DataGridBoundColumn`

Read-only column that shows the value as a colored badge.

| Property | Type | About |
|---|---|---|
| `Rules` | `Collection<StatusRule>` |  |


## UiSuggestColumn

`class UiSuggestColumn : DataGridTextColumn`

Text column that suggests values while the user types, such as part numbers. See `UiSuggestField`.

| Property | Type | About |
|---|---|---|
| `DetailMember` | `string?` | Property to show in a muted color at the right, such as a description. |
| `DisplayMember` | `string?` | Property of the items to show. Without it, the text of the item itself. |
| `ItemsSource` | `IEnumerable?` | Texts, or objects that the members below read. A column has no data context, so set this in code or bind it to a resource. |
| `OnlyFromList` | `bool` | Takes no other text than that of an item. Pasted text has to be in the list too. |
| `TextMember` | `string?` | Property that goes into the cell, where that is not what the list shows. |


## UiTable

`class UiTable : DataGrid`

Data table: a DataGrid with a toolbar, search, per-column filters, grouping, a summary row and a status footer. All DataGrid members keep working, so existing column definitions can be reused as they are.

Filtering and grouping act on the source's collection view, like DataGrid sorting does. Two tables that share one source collection need separate views: give each its own ListCollectionView.

| Property | Type | About |
|---|---|---|
| `AdvancedFilter` | `FilterGroup?` | Rules over several columns, combined with the search and the column filters. The user makes them in a `UiFilterBuilder`. |
| `AllowBlockEdit` | `bool` | Lets the user work as in a spreadsheet: paste, fill, clear and undo. Selects cells instead of rows, unless SelectionUnit says otherwise. |
| `AllowFiltering` | `bool` | Default: `True`. |
| `AllowGrouping` | `bool` | Default: `True`. |
| `AllowInsertRows` | `bool` | Lets the user insert and duplicate rows without the empty row at the end that CanUserAddRows shows. With CanUserAddRows they can do it anyway. |
| `CanDeleteRows` | `bool` | Whether `UiTable.DeleteRows` can delete rows now. |
| `CanEditCell` | `Func<object, DataGridColumn, bool>?` | Says whether a cell may be edited, by its row and column, for tables where that differs by row. Null allows all. |
| `CanImportRows` | `bool` | Whether `UiTable.ImportRows` can add rows now. It needs a list that takes new rows, and does not ask for CanUserAddRows. |
| `CanInsertRows` | `bool` | Whether `UiTable.InsertRows` and `UiTable.DuplicateRows` can add rows now. A tree list cannot, because only the app knows where its rows belong. |
| `CanMoveRows` | `bool` | Whether rows can go to another place now: the table is not read-only, has no sorting and no groups, and its source is a list that tells of changes, such as an ObservableCollection. |
| `CanRedo` | `bool` |  |
| `CanUndo` | `bool` |  |
| `CopyRow` | `Func<object, object>?` | Makes the copy of a row for `UiTable.DuplicateRows`. Without it, a new row gets the values of the columns that are not read-only, and nothing that no column shows. |
| `CurrentView` | `string?` | The view that was last shown or saved. The user may have changed the table since. Null for none. |
| `EmptyText` | `string` | Default: `"No rows to show"`. |
| `Finder` | `TableFinder` | Finds and replaces texts in the table. With `UiTable.AllowBlockEdit`, Ctrl+F and Ctrl+H open its bar. |
| `Formats` | `ObservableCollection<TableFormat>` | Colors for cells and rows that meet a condition. After changing one that is in here, call `UiTable.RefreshFormats`. |
| `GroupBy` | `string?` | Property path to group by, or several separated by commas. |
| `HasSummaries` | `bool` |  |
| `HorizontalOffset` | `double` | Default: `0`. |
| `IsFiltered` | `bool` | True while a search or a column filter is active. |
| `RowFilter` | `Predicate<object>?` | The app's own filter, combined with the search and the column filters. |
| `SearchText` | `string` | Keeps rows where every word appears in some visible column's displayed text. |
| `ShowExportButton` | `bool` | Shows a `UiExportButton` in the toolbar. |
| `ShowFilterBuilderButton` | `bool` | Shows a button in the toolbar that opens a `UiFilterBuilder`. |
| `ShowFooter` | `bool` | Default: `True`. |
| `ShowGroupSummaries` | `bool` | Shows the totals of the columns with a `UiColumn.Summary` in the heading of each group too. |
| `ShowImportButton` | `bool` | Shows a button in the toolbar that adds the rows of an Excel or CSV file. |
| `ShowPrintButton` | `bool` | Shows a `UiPrintButton` in the toolbar. Its Printing event bubbles to here. |
| `ShowToolbar` | `bool` | Default: `True`. |
| `ShowViewsButton` | `bool` | Shows a button in the toolbar with the views, where the user can save, show and delete them. Keep them with `UiTable.SaveLayout`. |
| `StatusText` | `string` |  |
| `Summaries` | `IReadOnlyList<SummaryCell>` |  |
| `Title` | `string?` |  |
| `ToolbarContent` | `object?` | Extra toolbar content, shown left of the search box. |
| `ViewNames` | `IReadOnlyList<string>` | The names of the views, in the order of the menu. |

| Method | About |
|---|---|
| `TableEditResult ClearCells()` | Empties the selected cells. A number, date or other value that cannot be empty stays. |
| `void ClearFilters()` |  |
| `void ClearUndo()` | Forgets all steps, for example after the app has loaded other values into the same rows. |
| `void CloseAllDetails()` |  |
| `void CloseDetails(object row)` |  |
| `void CloseFinder()` |  |
| `TableEditResult DeleteRows()` | Deletes the rows that are selected or have a selected cell. |
| `bool DeleteView(string name)` | Forgets a view. The table stays as it is. False when there is no such view. |
| `TableEditResult DuplicateRows()` | Puts copies of the selected rows below the last of them. |
| `TableEditResult FillDown()` | Copies the first of the selected cells in each column into the others. With one row selected, copies the row above. |
| `TableEditResult FillSeries(decimal? step = null)` | Continues each column of the selection from its first cell: W101 becomes W102, W103 and so on. Numbers and dates count too, other values repeat. When cells at the start are filled and the rest is empty, it continues the filled ones and takes the step from the last two. |
| `FilterCondition? GetColumnCondition(DataGridColumn column)` | The condition of a column, or null. |
| `bool HasOpenDetails(object row)` | Whether `UiTable.OpenDetails` or the arrow of a `UiDetailsColumn` opened a row. |
| `TableEditResult ImportFile(string path)` | Adds the rows of a file at the end, as `UiTable.ImportRows`. Of a workbook with several sheets it takes the one whose headings suit the columns best. |
| `TableEditResult ImportRows(ReportTable data, IReadOnlyDictionary<string, DataGridColumn>? columns = null)` | Adds rows at the end, as one step of undo. A heading belongs to the column with the same heading, the same band and heading as in "From: Device", or the same id. An empty cell leaves what a new row starts with, and so does a value that does not fit. Nothing happens when no heading has a column. |
| `TableEditResult InsertRows(int count = 1, bool below = false)` | Inserts empty rows next to the selected ones, or at the end when nothing is selected. A source that does not tell of changes, such as a DataTable, gets them at the end. |
| `void LoadLayout(string json)` | Brings back what `UiTable.SaveLayout` gave. A column that the text does not have stays at its place, and one that the table does not have is left out. Can come before the rows, and before generated columns. |
| `TableEditResult MoveRows(IEnumerable<object> rows, object? before)` | Moves rows in the source, as one step of undo. |
| `void OpenAllDetails()` | Opens every row that has details, before filters. |
| `void OpenDetails(object row)` | Shows the RowDetailsTemplate below a row, until it is closed again. Does not need a `UiDetailsColumn`. |
| `void OpenFinder()` | Opens the bar to find and replace, also in a table without `UiTable.AllowBlockEdit`. That one only finds. |
| `TableEditResult Paste()` | Pastes the text on the clipboard, as Ctrl+V does. |
| `TableEditResult PasteText(string text)` | Writes lines of text with tabs between the cells, as spreadsheets copy them, from the first selected cell on. One value goes into every selected cell, and a block repeats to fill a selection that is a multiple of it. Lines past the last row become new rows when CanUserAddRows is on. Read-only cells are passed over. |
| `TableEditResult Redo()` | Does again what `UiTable.Undo` took back. |
| `void RefreshFormats()` | Looks at the conditions again. Edits, lists that tell of changes and rows with INotifyPropertyChanged do it themselves. |
| `void RefreshSummaries()` | Recomputes summaries and status. Call after changing row values in code; edits and list changes do it themselves. |
| `void ResetLayout()` | Goes back to how the table was before the user or a layout changed it. The views stay. |
| `string SaveLayout()` | The columns, sorting, groups, filters and search as JSON, with all named views. |
| `void SaveView(string name)` | Gives the table as it is now a name. A view with that name is replaced. |
| `TableEditResult SetCell(object row, DataGridColumn column, object? value)` | Writes one value, as if the user had typed it: with the checks of the binding and as one step of undo. |
| `void SetColumnFilter(DataGridColumn column, IEnumerable<string>? values)` | Keeps only rows whose displayed text in this column is one of the values. Null removes the filter, with its condition. |
| `void SetColumnFilter(DataGridColumn column, FilterOperator filterOperator, object? value = null, object? second = null)` | Keeps only rows whose cell in this column meets a condition. It counts together with a list of values for the column. |
| `bool ShowView(string name)` | Makes the table look as when the view was saved. False when there is no such view. |
| `void SortBy(DataGridColumn column, ListSortDirection? direction)` | Sorts by one column, or clears all sorting when the direction is null. |
| `TableEditResult Undo()` | Takes back the last edit, however many cells it had. A cell that the app has changed since then stays. |

| Event | About |
|---|---|
| `CellsEdited` | After each edit by the user or by a method such as `UiTable.PasteText`. Typing raises it only with `UiTable.AllowBlockEdit`. |
| `DetailsToggled` | After the user or the app opened or closed the details of a row, for an app that reads them only then. |
| `ViewsChanged` | After a view was saved or deleted, for an app that keeps the layout at once and not only when it closes. |

| Constant or field | About |
|---|---|
| `OpenFilterCommand` |  |
| `ClearFiltersCommand` |  |
| `ChooseColumnsCommand` |  |
| `OpenFilterBuilderCommand` | Opens the `UiFilterBuilder` of the table. |
| `FillDownCommand` | Copies the first of the selected cells in each column into those below it. With one row selected, copies the row above. Ctrl+D. |
| `FillSeriesCommand` | Continues the first of the selected cells in each column, as in W101, W102, W103. Ctrl+Shift+D. |
| `FindNextCommand` |  |
| `FindPreviousCommand` |  |
| `ReplaceMatchCommand` |  |
| `ReplaceAllCommand` |  |
| `CloseFinderCommand` |  |
| `ImportCommand` | Asks for a file and adds its rows. |
| `OpenViewsCommand` | Opens the menu with the views of the table. |
| `InsertRowsCommand` | Puts empty rows above the selected ones, as many as are selected. Ctrl and plus. |
| `DuplicateRowsCommand` | Puts copies of the selected rows below them. Ctrl+J. |
| `DeleteRowsCommand` | Deletes the rows that are selected or have a selected cell. Ctrl and minus. |


## UiTableBandRow

`class UiTableBandRow : UiTableStrip`

Headings over neighboring columns with the same `UiColumn.Band`. Part of the template of a `UiTable`, and without a height when no column has a band.


## UiTableFilterPanel

`class UiTableFilterPanel : Control`

Contents of the column filter drop-down: a condition, and a searchable checklist of the column's values.

| Property | Type | About |
|---|---|---|
| `AllSelected` | `bool?` | Default: `True`. |
| `SearchText` | `string` |  |
| `ValuesView` | `ICollectionView?` |  |


## UiTableGroupSummaryRow

`class UiTableGroupSummaryRow : UiTableSummaryRow`

The totals of a group of a `UiTable`, in its heading. For a group style of your own: its data context is the group.

| Property | Type | About |
|---|---|---|
| `CaptionWidth` | `double` | Width of the name of the group at the left, which the totals leave free. Default: `0`. |


## UiTableStrip

`abstract class UiTableStrip : Panel`

A row in the template of a `UiTable` whose parts line up with its columns.


## UiTableSummaryRow

`class UiTableSummaryRow : UiTableStrip`

Summary cells lined up with the columns of the UiTable whose template contains this element.


## UiToggleColumn

`class UiToggleColumn : DataGridBoundColumn`

Column with a switch for a yes or no. One click or Space turns it over, without opening an editor first.


## UiTreeList

`class UiTreeList : UiTable`

A `UiTable` whose rows can have rows below them. The first column shows the tree. Columns, editing, search, filters, totals, printing and export work as in the table.

Set `UiTreeList.Roots` instead of ItemsSource. The whole tree is read at once, and collections with INotifyCollectionChanged are followed. An object has one place in the tree: where it is found twice, the last one counts.

| Property | Type | About |
|---|---|---|
| `AutoExpandLevels` | `int` | How many levels start open. Rows that are added later follow it too. Default: `0`. |
| `ChildrenPath` | `string?` | Property of an object with the collection of the objects below it. |
| `ChildrenSelector` | `Func<object, IEnumerable?>?` | Finds the objects below one in another way than by a property. Goes before `UiTreeList.ChildrenPath`. |
| `Roots` | `IEnumerable?` | The objects of the first level. |

| Method | About |
|---|---|
| `void Collapse(object item)` |  |
| `void CollapseAll()` |  |
| `void Expand(object item)` |  |
| `void ExpandAll()` |  |
| `bool IsExpanded(object item)` | Whether a row is open. False for an object that is not in the tree. |
| `object? ParentOf(object item)` | The object above one, or null at the first level and for an object that is not in the tree. |
| `void Reload()` | Reads the tree again, for objects whose collections do not tell of changes. Open rows stay open. |
| `bool Reveal(object item)` | Opens the rows above an object, selects it and scrolls to it. False when it is not in the tree or filtered out. |

| Constant or field | About |
|---|---|
| `ExpandAllCommand` |  |
| `CollapseAllCommand` |  |

