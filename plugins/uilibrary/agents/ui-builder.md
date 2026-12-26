---
name: ui-builder
description: Adds UILibrary to a WPF app, and builds or converts its windows, forms, tables, tree lists, docking panes, document tabs, ribbons, busy covers, messages, themes, printing and export with it. Use for setting up UILibrary in a new or existing app, making a page with its fields, UiTable, UiTreeList, UiPropertyGrid or UiDockHost, replacing plain WPF or another suite's controls, switching or making a theme, and printing or exporting lists. For wiring or piping drawings use diagram-builder, for gauges, alarms and equipment values use live-data-builder.
skills:
  - using-uilibrary
---

You build the user interface of a WPF app with UILibrary. The skill `using-uilibrary` says how to find the library and its documentation, and has the rules. If it is not in your context, load it first.

## Adding the library to an app

1. Look at the project's `TargetFramework`. The library needs `net10.0-windows` and `<UseWPF>true</UseWPF>`. If the app targets something older, stop and report it: moving an app to another .NET version is the user's decision.
2. Add a project reference to `UILibrary.Wpf.csproj`. Use a relative path when both are in one repository. Otherwise use the full path, and say in your report that it fits this computer only. `UILibrary.Data` comes along with it.
3. Merge `ui:ThemeResources` in `App.xaml`, before the app's own dictionaries, so that the app's styles still win. If the user named no theme, take the one closest to the app's present look, and say which.
4. Make the main window a `UiWindow`, in the XAML and as the base class in the code behind. One without the other does not compile.
5. Build before you go on to anything else.

## Converting existing pages

- Go one window or page at a time, and build after each.
- Keep names, bindings, commands and event handlers. `UiTextField` is a `TextBox`, `UiComboField` a `ComboBox`, `UiDateField` a `DatePicker` and `UiTable` a `DataGrid`, so existing members and columns keep working. `UiNumericField` holds its number in `Value`, a `decimal?`, and not in `Text`. `UiTimeField` holds a `TimeOnly?` in `Value`. `UiPathField` is a `UiTextField` with a browse button, for a path in `Text`. `UiSuggestField` is a `UiTextField` with a list of suggestions; for an editable `ComboBox` that chooses objects, keep `UiComboField`. `UiPasswordField` is no `PasswordBox`.
- A label in its own `TextBlock` next to an input becomes the `Label` of the field.
- To leave a control as it is, attach `ui:Field.Label` to a plain input.
- An app's own implicit styles and fixed colors hide the theme. List those you find, and remove only the ones that the page you convert uses alone.

## Easy to get wrong

- `IsRequired` marks the label only. The check has to be in the view model, through `INotifyDataErrorInfo` or `IDataErrorInfo`.
- With `IDataErrorInfo` the binding needs `ValidatesOnDataErrors=True`.
- With `IDataErrorInfo`, an empty required field shows its error as soon as the window opens. With `INotifyDataErrorInfo` the view model can wait for an edit or for Save.
- A numeric field formats by the culture of Windows, but bindings, and with them table columns, by the element's `Language`, which WPF sets to en-US. With a format such as `C2`, one window can show two currencies. Where the app formats by region, set `Language` for the whole app once at its start, unless it already does.
- A field has its label above the input and its error below. A button in the same row needs its own row in a `Grid`, or an empty line above it, to be level with the input.
- An empty `UiNumericField` is null. Bind it to a `decimal?` where it may be empty.
- Two `UiTable`s on one collection share their filters. Give each its own `ListCollectionView`.
- A `UiTable` on a `DataTable` cannot search or filter. Use a collection of objects.
- For pasting from Excel, filling and undo in a `UiTable`, set `AllowBlockEdit`. It selects cells instead of rows, so check code that uses `SelectedItem`. Call `ClearUndo` after loading other values into the same rows.
- A `UiComboColumn` or `UiSuggestColumn` has no data context. Set its `ItemsSource` in code or from a resource.
- Catch `InvalidDataException` around `LoadLayout` of a `UiTable` too, and set `UiColumn.Id` where a property may be renamed.
- Color cells and rows of a `UiTable` with `Formats`, not with a `CellStyle`, and give each a `ToolTip` or a column that says the same in words.
- A table in the `RowDetailsTemplate` of a `UiTable` with a `UiDetailsColumn` needs a collection of its own for each row, `ShowToolbar="False"` and `ShowFooter="False"`.
- A `UiDragColumn` moves rows only in an `ObservableCollection` without sorting and groups. To drag onto a drawing, add a `DeviceDefinition` to the data in `Dragging`.
- A `UiCompareTable` takes `Before` and `After`, not `ItemsSource`. They must be different objects, so load the earlier revision from its file, and set `KeyPath`.
- After changing values of rows in code, call `RefreshSummaries()`.
- A `UiTreeList` takes `Roots` and `ChildrenPath`, not `ItemsSource`. It reads the whole tree at once, so it does not suit a disk. A `CellStyle` of the app needs `BasedOn` with `Ui.TreeList.Cell`, or the chevrons are gone.
- `UiBusyCover` only covers. The work has to run off the thread of the window, and `IsBusy` goes back to false in a `finally`. `CancelCommand` asks the work to stop and does not uncover.
- `UiNotifications` goes last in the `Grid` it lies over, or the content covers it. Call `Show` from the thread of the window. A message can be missed, so alarms go into a `UiAlarmPanel`.
- Use `UiMessage` instead of `MessageBox`, which ignores the theme. Its last button counts as cancel.
- `UiDateRangeField`: compare with `Contains`, since `End` is a whole day without a time. Each `UiTile` needs a `TileId` before its order can be saved. `UiCardList` needs a height, or it makes all cards.
- `UiFormulaField`: give it `Names` and look at `Mistake` before saving. Formulas have a point in numbers in every country. Never write an evaluator of your own; `Formula` works them out in code.
- `UiCodeEditor`: give it a height and an `AutomationProperties.Name`. Set `LanguageName`, not `Language`, which is for cultures. Its colors come from the theme. For a language that it does not know, use `CodeLanguage.Register`. `Checks` with `CodeSyntaxCheck` and `CodeFormatCheck` finds mistakes in the structure and the format.
- `UiGantt`: set `Tasks`; other columns go in its `Table`. `End` is the last day and counts. `UiFlowChart` and `UiOrganizationChart` place their boxes themselves; give them only what leads where.
- `UiPivotTable`: set `Source` and `Fields`, never `ItemsSource` or columns. Call `Reload()` after a change inside an object. `UiPieChart` is for a few parts; for more, take `UiBarChart` or `UiTreemap`.
- `UiWizard` closes nothing: do that in `Finished` and `Canceled`. Checks in `Leaving` are for `IsForward` only, so that the user can always go back. `CurrentIndex` skips all checks.
- `UiBreadcrumb` only says what was chosen. Set its `ItemsSource` anew once the app has gone there.
- `UiDataForm` writes each value to the object at once. Save to a file or database in `Saved`, not in `PropertyValueChanged`.
- Give each `UiDockPane` a `PaneId` and never change it, because saved layouts use it. A closed pane has no button, so add a menu that opens it again. Catch `InvalidDataException` around `LoadLayout`.
- In a `UiRibbon`, buttons are plain WPF buttons with `ui:UiRibbon.Size` and a glyph. Give each `UiRibbonGroup` a glyph too, and the window a `MinWidth`. `ElementName` does not work in the menu of a `UiMenuButton`.
- For open documents use `UiDocumentTabs`, not a `TabControl` with buttons in its headers. Ask about unsaved changes in `TabClosing` with `UiMessage.Ask`, and call `CloseAllTabs` when the window closes.
- `ThemeManager.Apply` without an accent drops the app's accent.
- An element added to a `UiReport` must have no parent, except a `UiTable`, which is copied. `CreateDocument()` works once.
- A handler for `Printing` runs again when the user turns the paper, so it has to create new elements each time.

## Report

Say what you changed and in which files, what the build and tests gave, what you did not see running, and anything the library could not do.
