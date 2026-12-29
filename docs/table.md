# Table

[All documentation](README.md)

`UiTable` is a `DataGrid` with search, column filters, grouping, a summary row and a status footer.

```xml
<ui:UiTable Title="Orders" ItemsSource="{Binding Orders}" AutoGenerateColumns="False" GroupBy="Region">
  <ui:UiTable.Columns>
    <DataGridTextColumn Header="Customer" Binding="{Binding Customer}" />
    <ui:UiNumberColumn Header="Amount" Binding="{Binding Amount, StringFormat=C2}" ui:UiColumn.Summary="Sum" />
    <ui:UiStatusColumn Header="Status" Binding="{Binding Status}">
      <ui:StatusRule Value="Shipped" Tone="Success" />
    </ui:UiStatusColumn>
    <ui:UiProgressColumn Header="Done" Binding="{Binding Percent, StringFormat={}{0:0}%}" />
  </ui:UiTable.Columns>
</ui:UiTable>
```

Everything of a `DataGrid` keeps working, such as frozen columns, editing and your own column types.

## Columns

| Column | Shows |
|---|---|
| `UiNumberColumn` | A number at the right, in the format of the binding; editing uses the plain number |
| `UiStatusColumn` | The value as a colored badge, by its `StatusRule` list. Read-only |
| `UiProgressColumn` | A bar with its text, from `Minimum` to `Maximum`. Read-only |
| `UiSparklineColumn` | A small chart of a list of numbers in each row. Read-only |
| `UiBarcodeColumn` | The text as a [barcode](barcodes.md#in-a-table). Read-only |
| `UiComboColumn`, `UiSuggestColumn`, `UiDateColumn`, `UiColorColumn`, `UiToggleColumn`, `UiButtonColumn` | [Columns with fields](table-editing.md#columns-with-fields) |
| `UiDetailsColumn`, `UiDragColumn` | [An arrow that opens the row, and a grip that moves it](table-rows.md) |
| Any `DataGrid` column | As usual, with the theme's look |

Options for any column:

| Property | Does |
|---|---|
| `ui:UiColumn.Summary` | `Sum`, `Average`, `Count`, `Min` or `Max` in the summary row, over the rows that pass the filters |
| `ui:UiColumn.SummaryFormat` | Another format for it than the column's |
| `ui:UiColumn.AllowFilter` | `False` takes the filter button away |
| `ui:UiColumn.Alignment` | Alignment of the header and the summary |
| `ui:UiColumn.Band` | [Heading over neighboring columns](table-rows.md#headings-over-several-columns) |
| `ui:UiColumn.Id` | Name of the column in filter rules and saved layouts. Without it, the property that the column shows |

## Sparklines

```xml
<ui:UiTable Title="Cold rooms" ItemsSource="{Binding Rooms}" AutoGenerateColumns="False">
  <ui:UiTable.Columns>
    <DataGridTextColumn Header="Room" Binding="{Binding Name}" />
    <ui:UiSparklineColumn Header="Last 24 hours" Binding="{Binding Temperatures}" Unit="°C" Minimum="-30" Maximum="0" NormalTo="-15"
                          ClipboardContentBinding="{Binding Latest}" SortMemberPath="Latest" CanUserSort="True" />
  </ui:UiTable.Columns>
</ui:UiTable>
```

Each row has its own scale unless `Minimum` and `Maximum` are set. The other options are those of a [`UiSparkline`](instruments.md#sparklines).

A list is no single value, so search, filters, groups and totals skip the column. It is printed, but copies and Excel, Word or CSV files leave it out. `ClipboardContentBinding`
gives them a value instead, and `SortMemberPath` with `CanUserSort` lets the user sort by one.

## Search, filter and group

Right-click a header to sort, group or hide its column. The search keeps rows in which every word is found in some visible column, as displayed. Numbers in a text count when sorting, so W2 comes before W10. From code:

```csharp
ordersTable.SearchText = "north shipped";
ordersTable.SetColumnFilter(ordersTable.Columns[1], ["Contoso", "Fabrikam"]);   // null removes it
ordersTable.RowFilter = row => row is Order { Archived: false };                // your own, together with the others
ordersTable.GroupBy = "Region,Status";
ordersTable.SortBy(ordersTable.Columns[0], ListSortDirection.Descending);
ordersTable.ClearFilters();
```

`ShowGroupSummaries="True"` shows the totals of `UiColumn.Summary` in the heading of each group too, on screen, on paper and in Word.

## Conditions and rules

The drop-down of a header has a condition above the list of values, such as "contains", "at least", "between" or "is blank". What it offers depends on whether the column holds
texts, numbers, dates or a yes or no. A condition and a list for the same column count together.

```csharp
ordersTable.SetColumnFilter(amount, FilterOperator.Between, 100, 500);
ordersTable.SetColumnFilter(customer, FilterOperator.Blank);
ordersTable.SetColumnFilter(customer, null);                                    // removes the list and the condition

ordersTable.AdvancedFilter = FilterGroup.Any(
    new FilterCondition("Amount", FilterOperator.Greater, 1000),
    FilterGroup.All(new FilterCondition("Region", FilterOperator.Equals, "North"), new FilterCondition("Ordered", FilterOperator.Less, new DateTime(2026, 6, 1))));
```

`AdvancedFilter` has rules over several columns. `ShowFilterBuilderButton="True"` lets the user make them in a drop-down, and a `UiFilterBuilder` with its `Table` set can stand
beside the table instead.

- Texts compare as the cell shows them, and ignore case. A date without a time means the whole day.
- An empty cell is neither greater nor less than anything. It does pass "does not equal" and "does not contain".
- A rule for a column that is gone hides nothing.

## Layouts and views

```csharp
if (File.Exists(path)) wiresTable.LoadLayout(File.ReadAllText(path));
File.WriteAllText(path, wiresTable.SaveLayout());                               // when the window closes
```

`SaveLayout` gives JSON with the order, widths and visibility of the columns, and with sorting, groups, filters and the search. `LoadLayout` can come before the rows. Text that
is no layout gives an `InvalidDataException`, and the table stays as it is. Catch it, because users can change files.

`ShowViewsButton="True"` adds a menu where the user gives layouts a name, such as "Without a number", and goes back to them. The views are part of `SaveLayout`; `ViewsChanged` tells when
to save at once. From code:

```csharp
wiresTable.SaveView("Without a number");
wiresTable.ShowView("Without a number");
wiresTable.ResetLayout();                                                       // as the table started
```

- The start is how the table is when it is first shown, or when one of these methods is first called. To make a view in code before that, call `ResetLayout()` first.
- Columns are found by their `UiColumn.Id`. Set it where the property of a column may get another name later.
- A list of ticked values is kept as text, in the format of the column. Conditions keep numbers and dates as such, so prefer them in views for users of several countries.

## Toolbar and footer

`ToolbarContent` puts your own buttons left of the search box. `ShowToolbar`, `ShowFooter`, `AllowFiltering` and `AllowGrouping` take parts
away, `EmptyText` is shown without rows, and `ShowPrintButton` and `ShowExportButton` add the buttons of [Reports, printing and export](reports.md).

```xml
<ui:UiTable Title="Orders" ItemsSource="{Binding Orders}" ShowPrintButton="True" ShowExportButton="True">
  <ui:UiTable.ToolbarContent>
    <Button Content="Add order" Style="{DynamicResource Ui.Button.Primary}" />
  </ui:UiTable.ToolbarContent>
</ui:UiTable>
```

## Screen readers

A row is named by the texts of its visible cells in their order, such as "Contoso, $1,200.00, Shipped". A check mark or a switch that is on gives its header. A row with nothing in it names its cells, such as "Note: blank, Stocked: No". To choose the name yourself:

```xml
<ui:UiTable Title="Orders" ItemsSource="{Binding Orders}">
  <ui:UiTable.RowStyle>
    <Style TargetType="DataGridRow" BasedOn="{StaticResource {x:Type DataGridRow}}">
      <Setter Property="AutomationProperties.Name" Value="{Binding Customer}" />
    </Style>
  </ui:UiTable.RowStyle>
</ui:UiTable>
```

A cell gives the text it shows. One without text gives its value or its header, such as "Stocked: Yes", "Note: blank" or what a sparkline says. `CellStyle`, of the table or of one column, can
set another name in the same way.

A property that throws counts as empty. When only an object inside of the row changes, call `RefreshSummaries()` for a new name.

Names are made only for rows in view, and only once a program asks for the table through UI Automation.

## Limits

- Filters and groups apply to the source's collection view. If two tables share a collection, give each its own `ListCollectionView`.
- The order is not in `Items.SortDescriptions`; read the `SortDirection` of the columns, or `SaveLayout`. A `DataTable` sorts by itself, and W10 comes before W2 there.
- `DataTable`/`DataView` sources can be shown, sorted and edited, but not searched or filtered.
- Changing a row's value in code does not update the summary row; call `RefreshSummaries()`. It looks at the [colors](table-rows.md#colors-by-condition) and the names for screen readers again too.
- All rows are in memory. [Speed](speed.md) has measurements for 100,000 rows.
