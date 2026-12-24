# Compare two revisions

[All documentation](README.md)

`UiCompareTable` is a read-only [table](table.md) that shows what is different between two revisions of a list, such as the wires or the parts of a panel.

```xml
<ui:UiCompareTable Title="Revision A to B" Before="{Binding WiresOfA}" After="{Binding WiresOfB}" KeyPath="Number">
  <ui:UiCompareTable.Columns>
    <ui:UiChangeColumn Header="Change" Width="120" />
    <DataGridTextColumn Header="Wire" Binding="{Binding Number}" />
    <DataGridTextColumn Header="Size" Binding="{Binding Size}" />
    <ui:UiNumberColumn Header="Length" Binding="{Binding Length, StringFormat=N1}" />
    <ui:UiChangeColumn Header="Details" Width="*" Content="Details" />
  </ui:UiCompareTable.Columns>
</ui:UiCompareTable>
```

| | Looks like |
|---|---|
| Added row | Green |
| Removed row | Red, at the place where it was |
| Changed cell | Amber, with the later value. The tooltip has the earlier one |

A `UiChangeColumn` says it in words: "Added", "Removed" or "Changed", or with `Content="Details"` what changed, such as `Size: 1.5 → 2.5`. These columns can be searched, filtered, printed
and exported. The footer counts the changes.

A box in the toolbar can hide the rows without a difference:

```xml
<ui:UiCompareTable x:Name="Revisions">
  <ui:UiCompareTable.ToolbarContent>
    <CheckBox Content="Unchanged rows" IsChecked="{Binding ShowUnchanged, ElementName=Revisions}" />
  </ui:UiCompareTable.ToolbarContent>
</ui:UiCompareTable>
```

## Which rows belong together

`KeyPath` names the property that stays the same between revisions, such as a wire number, or several: `KeyPath="Device, Terminal"`. For anything else, set `KeySelector` in code.

- A row whose key changed is one removed and one added row.
- If a key is there twice, the first belongs to the first and the second to the second.
- Rows with an empty key, and all rows without a `KeyPath`, belong together only when every column is the same.

## What is compared

- The values of all columns that show a property, also hidden ones. Empty text and no value are the same. `ui:UiCompareTable.IgnoreChanges="True"` on a column leaves it out.
- Not the order. A row that only moved is unchanged, and stands at its later place.
- `Before` and `After` need different objects. If a program changes the wires it has loaded, both lists show the new values, so load the earlier revision from its file.

## From code

```csharp
revisions.ShowUnchanged = false;                              // only what differs
var added = revisions.Changes.Where(c => c.Kind == RowChangeKind.Added).Select(c => c.After);
RowChange? change = revisions.ChangeOf(wire);                 // change.Cells has each column with both texts
revisions.Compare();                                          // for lists that do not tell of changes
```
