# Gantt chart, flow chart and organization chart

[All documentation](README.md)

| | |
|---|---|
| [`UiGantt`](#gantt-chart) | When each part of a job is done, and what waits for what |
| [`UiFlowChart`](#flow-chart) | The steps of some work, with its decisions |
| [`UiOrganizationChart`](#organization-chart) | Who or what belongs under whom |

## Gantt chart

![A plan for a control panel: groups of tasks, bars with arrows between them, and one red arrow](images/gantt.png)

```xml
<ui:UiGantt x:Name="Plan" Title="Control panel" Tasks="{Binding Tasks}" SelectedTask="{Binding Selected}" ShowPrintButton="True" />
```

```csharp
var plate = new GanttTask("Drill and mount the plate", new DateTime(2027, 1, 25), days: 4) { Progress = 0.6, Note = "Workshop" };
var wiring = new GanttTask("Wiring", new DateTime(2027, 2, 1), days: 8);
wiring.After.Add(plate);
var shipped = GanttTask.Milestone("Shipped", new DateTime(2027, 2, 16));
Plan.Tasks = new ObservableCollection<GanttTask> { new("Build", [plate, wiring]), shipped };
```

- A task takes whole days. `End` is its last day and counts, so a task from Monday to Friday has five `Days`. Saturdays and Sundays count too. `IsDayOff` says which days have a gray background, and
  changes nothing else.
- A task with `Items` is a group. Its dates and its progress come from the tasks in it, and moving it moves them all.
- `After` holds the tasks that have to be done first. The chart draws an arrow from each. It is red when the task starts too early, and the tooltip and a screen reader say so in words. **Nothing moves by
  itself**: the user or the app decides what to do.
- `Note` stands on the bar, or next to it where no arrow leaves. If there is no room, it is in the tooltip only. `Tone` gives the bar its color.
- Every change of a task shows at once.

| To | Mouse | Keys, in the chart |
|---|---|---|
| Choose a task | Click | Up, Down, Home, End |
| Move it | Drag the bar | Alt+Left, Alt+Right |
| Change its length | Drag the right end | Alt+Shift+Left, Alt+Shift+Right |
| Open and close a group | Its arrow in the table | Space |
| Scroll through the days | Drag the background, or Shift+wheel | Left, Right |
| Zoom | Ctrl+wheel | Ctrl+Plus, Ctrl+Minus, Ctrl+0 for the whole plan |
| Break off a drag | | Escape |

The scale changes from days to weeks, months and quarters by itself. `DayWidth` is the zoom, and `Fit()`, `ScrollTo(day)` and `Reveal(task)` move the view from code.

`Table` is the [tree list](tree-list.md) on the left, with the tasks as its rows. Use it for more columns, a filter, export to Excel, and to hear of changes. Dates that are typed there, and drags in the
chart, are the same kind of edit: Ctrl+Z takes back either.

```csharp
Plan.Table.Columns.Add(new UiNumberColumn { Header = "Days", Binding = new Binding("Days") });
Plan.Table.CellsEdited += (_, _) => Save();
```

Printing puts the tasks shown on as many pages as they need. All days share the width of a page, whatever the zoom on screen is.

## Flow chart

![From an order to its delivery, with three decisions and two ways back](images/flow-chart.png)

Say which step leads where. The steps find their places by themselves:

```xml
<ui:UiFlowChart x:Name="Flow" Label="Test of a panel" />
```

```csharp
var test = new FlowStep("Test the panel", detail: "Workshop");
var passed = new FlowStep("Test passed?", FlowShape.Decision);
test.Then(passed).Then(new FlowStep("Ship it", FlowShape.Terminal), "Yes");
passed.Then(new FlowStep("Repair the fault"), "No").Then(test);
Flow.Steps.Add(test);
Flow.BoxOpened += (_, e) => ShowDetails(e.Box);
```

- `Then` adds a way on and gives the step it leads to, so calls can follow one another. A way back to an earlier step goes around the chart at the right.
- Only the first step has to be in `Steps`. The others come along.
- `Shape` is `Step`, `Decision`, `Terminal` for a start or an end, or `Data`. `Tone` colors a step, such as `Success` for one that is done.
- The user cannot move or draw steps. For a drawing that the user makes, there is the [wiring diagram](wiring-diagram.md).

## Organization chart

![The people of a panel shop, in four rows](images/organization-chart.png)

```xml
<ui:UiOrganizationChart x:Name="People" Label="Panel shop" StacksLast="True" />
```

```csharp
People.Roots.Add(new OrganizationBox("Jo Berg", "Manager",
[
    new("Chris Dahl", "Workshop", [new("Toni Falk", "Mounting"), new("Lee Strand", "Wiring")]),
    new("Mika Sund", "Purchasing"),
]));
```

- A click on the circle below a box, or Space, closes what is under it. The circle then says how many boxes are hidden. `IsExpanded` does it from code, and `ExpandAll()` and `CollapseAll()` for the whole chart.
- `StacksLast` puts the last boxes of a branch in a column. A wide chart gets narrower with it.

## In both box charts

- The user zooms with Ctrl+wheel or Ctrl+Plus and Ctrl+Minus, and drags the view. `Fit()` or Ctrl+0 shows the whole chart again.
- The arrow keys go from box to box. A double-click or Enter raises `BoxOpened`. `SelectedBox` can be bound.
- `Tag` holds an object of the app, to find it again when a box is opened.
- `Label` is the name for screen readers and the heading in print. A screen reader finds every box, with where it leads or what is below it.
- A [print button](reports.md#buttons) puts the whole chart on one page, and an export button saves it as a picture. Closed boxes stay closed.
