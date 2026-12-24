# Tiles, cards, navigation pane and date range

[All documentation](README.md)

![Tiles in a navigation pane](images/overview.png)

## Navigation pane

`UiNavigationPane` has the pages of an app in a list on the left. A button narrows the list to its icons.

```xml
<ui:UiNavigationPane PaneHeader="Pump station" IsOpen="{Binding IsPaneOpen}">
  <ui:UiNavigationItem Header="Overview" Icon="{x:Static ui:Glyphs.List}">
    <TextBlock Text="The first page" />
  </ui:UiNavigationItem>
  <ui:UiNavigationItem Header="Checks" Icon="{x:Static ui:Glyphs.Check}" Badge="{Binding Findings}" Section="Panel A1">
    <TextBlock Text="The second page" />
  </ui:UiNavigationItem>
</ui:UiNavigationPane>
```

- It is a `TabControl`: `SelectedIndex`, `SelectedItem`, `ItemsSource` and the keys work as they do there. The arrow keys go through the list.
- Give each item an icon, or it is empty while the list is narrow. Its name is then a tooltip, and its badge a dot. A screen reader still gets both.
- `Section` puts a heading above an item, for it and those after it.
- `PaneHeader` is beside the button at the top, and `PaneFooter` at the bottom of the list. The footer stays while the list is narrow, so it should fit in 40 units.
- `ShowContent="False"` leaves out the page, for an app that shows its own. `ShowToggle="False"` takes the button away.

## Tiles

`UiTileBoard` is for a first page: numbers, small charts and ways on, in columns that fill the width.

```xml
<ui:UiTileBoard x:Name="Board" AllowMove="True" TileWidth="180" TileHeight="120">
  <ui:UiTile TileId="checks" Header="Checks" Value="3" Detail="2 errors, 1 warning" Tone="Danger" Command="{Binding ShowChecks}" />
  <ui:UiTile TileId="cost" Header="Cost of parts" Value="1,284.50" Columns="2">
    <ProgressBar Value="85.6" />
  </ui:UiTile>
</ui:UiTileBoard>
```

- `Columns` and `Rows` make a tile larger. Each tile goes to the first place where it fits, so a small one can fill a gap before a large one.
- A tile is a button, with `Click` and `Command`. `IsClickable="False"` is for one that only shows something.
- `Tone` colors the edge, the icon and the value. Say the same in `Detail`, since not everybody sees colors.
- `AllowMove` lets the user drag tiles, or move the one with the focus with Alt and an arrow key. Esc ends a drag and puts the tile back.
- The order is kept with an id for each tile, which must never change:

```csharp
Board.LayoutChanged += (_, _) => settings.Tiles = Board.SaveLayout();
if (settings.Tiles is { } saved) Board.LoadLayout(saved);
```

A tile that the saved order does not have comes after the others. The board has no scroll bar: put it in a `ScrollViewer`.

## Cards

![Cards, with a date range above them](images/cards.png)

`UiCardList` shows rows as cards, for things that one looks at one by one. To compare values or to edit them, a [table](table.md) is better.

```xml
<ui:UiCardList ItemsSource="{Binding Orders}" SelectedItem="{Binding Order}" TitlePath="Number" SubtitlePath="Maker">
  <ui:UiCardList.Fields>
    <ui:UiCardField Header="Ordered" Path="Ordered" Format="d" />
    <ui:UiCardField Header="Price" Path="Price" Format="N2" />
    <ui:UiCardField Header="State" Path="State">
      <ui:UiCardField.Template>
        <DataTemplate>
          <ui:UiBadge Content="{Binding}" />
        </DataTemplate>
      </ui:UiCardField.Template>
    </ui:UiCardField>
  </ui:UiCardList.Fields>
</ui:UiCardList>
```

- It is a `ListBox`, so the selection works as it does there. The arrow keys go to the next card in their direction.
- `CardWidth` is the least width. The cards grow to fill the row. All have one height, that of the tallest seen so far, or `CardHeight`.
- An `ItemTemplate` replaces the whole card, and the fields then do nothing.
- Only the cards in view exist, so 100,000 rows are no problem. That needs a height: in a `StackPanel` or a `ScrollViewer` all cards are made.
- For groups, sorting, filters, printing and export, use a table for the same rows. The cards have none of these.

## Date range

`UiDateRangeField` is a field for a first and a last day.

![The drop-down](images/date-range.png)

```xml
<ui:UiDateRangeField Label="Ordered" Placeholder="At any time" Start="{Binding From}" End="{Binding To}" />
```

- Two clicks in the calendar choose a range, in any order. Dragging and Shift do as well, and both days can be typed.
- Without `Start` the range goes back without end, and without `End` it goes on without end. Delete in the field clears both.
- `End` is the last day that belongs to the range. For values with a time, ask `Contains`, which counts all of that day.
- `SetRange` sets both days with one `RangeChanged`. `Start` and `End` on their own raise it once each.
- `Minimum` and `Maximum` limit what the user can choose.
- `Presets` has the usual ranges, such as "Last 7 days". Clear it, add to it, or hide it with `ShowPresets="False"`:

```csharp
Period.Presets.Add(new UiDatePreset("Since the last release", today => (released, today)));
Rows.ItemsSource = orders.Where(o => Period.Contains(o.Ordered)).ToList();
```
