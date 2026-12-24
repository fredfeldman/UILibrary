# Speed

[All documentation](README.md)

Measured in a release build on one computer, before and after the shortcuts below:

| | Before | After |
|---|---|---|
| Table of 100,000 rows with 3 summaries: select a row | 53 ms | 1.4 ms |
| Same table: add 200 rows one at a time | 6.3 s | 0.08 s |
| Diagram of 200 devices and 384 wires: redraw while panning or zooming | 28 ms | 8 ms |
| Same diagram: drop a moved device | 180 ms | 55 ms |

- `UiTable` draws only the rows in view and reuses them while scrolling. Set `ItemsSource` to an `ObservableCollection` to add
  rows without loading everything again.
- From 10,000 rows on, summaries wait between recalculations for five times as long as the last one took. While rows keep coming
  they can lag behind; the row count never does. `RefreshSummaries()` brings them up to date at once.
- Search, filter and sort work on the user interface thread and on rows in memory: about 0.15 to 0.3 s for 100,000 rows. There is
  no loading on demand from a server.
- A diagram keeps its finished drawing and makes it again only after an edit or a new selection.
- After an edit, only wires whose path search touched something that changed are routed again. The result is always the same as
  routing the whole diagram, so a file looks the same when it is opened again. In a crowded diagram more wires are affected.
