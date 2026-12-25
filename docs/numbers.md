# Pivot table, pie chart, bullet graph and treemap

[All documentation](README.md)

## Pivot table

![Cost by panel and kind, with a column for each month](images/pivot-table.png)

`UiPivotTable` sums up a list. Name the properties that make its rows, its columns and its cells:

```xml
<ui:UiPivotTable Title="Cost of parts" Source="{Binding Parts}" AutoExpandLevels="1">
  <ui:UiPivotTable.Fields>
    <ui:PivotField Path="Panel" Area="Row" />
    <ui:PivotField Path="Kind" Area="Row" />
    <ui:PivotField Path="Ordered" Header="Month" Format="yyyy-MM" Area="Column" />
    <ui:PivotField Path="Cost" Format="N2" Area="Value" />
    <ui:PivotField Path="Maker" />
  </ui:UiPivotTable.Fields>
</ui:UiPivotTable>
```

- The order of the fields counts: here, the kinds are below each panel.
- `Summary` of a value is `Sum`, `Average`, `Count`, `Min` or `Max`. A count without a `Path` counts all rows. Without any value field, the table counts rows too.
- `Format` of a row or a column also groups: with `yyyy-MM`, all days of a month are one column. The columns are in the order of the dates, not of their names.
- A field without an `Area` is hidden, for the user to choose it later.
- An empty cell means that there is nothing to sum up. It is not zero.

It is a [tree list](tree-list.md), so rows open and close, a click on a header sorts each level, and search, filters, printing and export are there. What differs:

| | In a pivot table |
|---|---|
| Totals | Come from the list itself, so the total of averages is right. With a search or a filter, they are those of the rows it finds. A row above keeps its full number while some of the rows below it are filtered out |
| Columns | The table makes them. A column that stays after a change keeps its width, sorting and filter |
| Changes | A list that tells of added and removed rows, such as an `ObservableCollection`, is followed. After a change inside an object, call `Reload()` |
| Many columns | At most 100 values get columns, or `MaximumColumns`. The footer says when some are left out. The totals include them |
| Saved layouts | Have widths, sorting and filters, but not the fields. Save `Path`, `Area` and `Summary` of each field yourself |

`ShowTotalColumn` and `ShowTotalRow` take the totals away. To list what is behind a number, for example after a double-click:

```csharp
if (table.CurrentCell is { IsValid: true, Item: PivotRow row } cell)
    ShowParts(table.ItemsOf(row, cell.Column));
```

### Let the user choose the fields

`UiPivotFields` lists the fields with their places. Put it beside the table or in a drop-down:

```xml
<DockPanel>
  <ui:UiPivotFields DockPanel.Dock="Right" Width="300" Table="{Binding ElementName=Costs}" />
  <ui:UiPivotTable x:Name="Costs" Source="{Binding Parts}" />
</DockPanel>
```

## Charts of parts and targets

![A ring chart, two bullet graphs and a treemap](images/numbers.png)

All three show a tooltip or a state in words, so that color is never the only sign, and tell a screen reader their numbers. In the pie chart and the treemap, the arrow keys go from part to
part, and Escape closes the tooltip. Like other charts, they print and export as pictures.

### Pie and ring chart

```xml
<ui:UiPieChart x:Name="Ring" Label="Cost of parts" Hole="0.6" Format="#,0" />
```

```csharp
Ring.Items.Add(new BarItem("Drives", 64350));
```

- `Hole` is the empty part of the radius. A ring has the total in its middle, where there is room.
- With more than eight parts, the smallest ones become "Other". Set `MaximumSlices` for fewer.
- Only values above zero have a slice.
- Shares that are close together are hard to compare in a pie. A `UiBarChart` takes the same items and shows them better.

### Bullet graph

One value against a target and ranges, in less room than a dial:

```xml
<ui:UiBulletGraph Label="Load of the supply" Unit="%" Value="{Binding Load}" Setpoint="80">
  <ui:UiBulletGraph.Ranges>
    <ui:InstrumentRange To="60" Name="Low" />
    <ui:InstrumentRange From="60" To="90" Name="Good" />
    <ui:InstrumentRange From="90" Name="High" Tone="Warning" />
  </ui:UiBulletGraph.Ranges>
</ui:UiBulletGraph>
```

It has the properties of the other [gauges](instruments.md#gauges-and-lamps). `Setpoint` is the target, drawn as a line across. The ranges are shades of gray, and the bar takes the color of the
range it ends in. It starts at zero when the scale has a zero.

### Treemap

The area of each rectangle is its value. It shows many parts at once, and parts within parts:

```xml
<ui:UiTreemap x:Name="Map" Label="Cost of parts by panel" Format="#,0" />
```

```csharp
Map.Items.Add(new TreemapItem("Pump station", [new("Drives", 22915), new("Controllers", 10948)]));
Map.Items.Add(new TreemapItem("Junction box", [new("Controllers", 6208)]));
```

A part with parts of its own is as large as their sum, so its own `Value` does not count. When the first level has such parts, each of its items has a color. A change of a `Value` or of `Items` shows
at once.
