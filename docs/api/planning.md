# UILibrary.Wpf.Planning

Made from the code by `tools/ApiDocs`; do not edit. [All documentation](../README.md)

| Type | About |
|---|---|
| [`ChartBox`](#chartbox) | A box in a `UiFlowChart` or a `UiOrganizationChart`. |
| [`ChartBoxEventArgs`](#chartboxeventargs) | Tells which box the user opened. |
| [`FlowLink`](#flowlink) | A way from one step to another. |
| [`FlowShape`](#flowshape) | The outline of a `FlowStep`. |
| [`FlowStep`](#flowstep) | A step of a `UiFlowChart`. |
| [`GanttTask`](#gantttask) | A line of a `UiGantt`, in whole days. |
| [`OrganizationBox`](#organizationbox) | A person, a department or a part in a `UiOrganizationChart`, with the boxes below it. |
| [`UiBoxChart`](#uiboxchart) | Base of the flow chart and the organization chart: boxes with lines between them, which find their places by themselves. |
| [`UiFlowChart`](#uiflowchart) | The steps of some work with their decisions, from top to bottom. |
| [`UiGantt`](#uigantt) | The tasks of a job in a table, with a bar for each on a scale of days next to it. |
| [`UiOrganizationChart`](#uiorganizationchart) | Who or what belongs under whom: the people of a department, or the parts of a machine. |

## ChartBox

`abstract class ChartBox`

A box in a `UiFlowChart` or a `UiOrganizationChart`.

| Property | Type | About |
|---|---|---|
| `Detail` | `string?` | A smaller text below, such as who does it. |
| `Tag` | `object?` | Whatever the app wants to find here again. |
| `Text` | `string` |  |
| `Tone` | `Tone` | The color, such as Success for a step that is done. |

| Event | About |
|---|---|
| `Changed` | After anything changed that the chart shows. |
| `PropertyChanged` |  |


## ChartBoxEventArgs

`sealed class ChartBoxEventArgs : EventArgs`

Tells which box the user opened.

| Constructor | About |
|---|---|
| `ChartBoxEventArgs(ChartBox box)` | Tells which box the user opened. |

| Property | Type | About |
|---|---|---|
| `Box` | `ChartBox` |  |


## FlowLink

`sealed record FlowLink`

A way from one step to another.

| Constructor | About |
|---|---|
| `FlowLink(FlowStep To, string? Text = null)` | A way from one step to another. |

| Property | Type | About |
|---|---|---|
| `Text` | `string?` | An answer such as "Yes", or nothing. |
| `To` | `FlowStep` |  |


## FlowShape

`enum FlowShape`

The outline of a `FlowStep`.

| Value | About |
|---|---|
| `Step` | Something that is done. |
| `Decision` | A question, with a way on for each answer. |
| `Terminal` | Where the work starts or ends. |
| `Data` | Something that goes in or comes out, such as a drawing or a report. |


## FlowStep

`sealed class FlowStep : ChartBox`

A step of a `UiFlowChart`.

| Constructor | About |
|---|---|
| `FlowStep(string text, FlowShape shape = Step, string? detail = null)` |  |

| Property | Type | About |
|---|---|---|
| `Next` | `ObservableCollection<FlowLink>` | The ways on from here. A way back to an earlier step is drawn around the chart. |
| `Shape` | `FlowShape` |  |

| Method | About |
|---|---|
| `FlowStep Then(FlowStep to, string? text = null)` | Adds a way on, and gives the step it goes to, so that calls can follow one another. |


## GanttTask

`sealed class GanttTask`

A line of a `UiGantt`, in whole days. With tasks of its own it is a group, and its dates and progress come from them.

| Constructor | About |
|---|---|
| `GanttTask(string name, DateTime start, int days = 1)` | `days`: How many days it takes, with the first and the last one. |
| `GanttTask(string name, IEnumerable<GanttTask> items)` | A group. |

| Property | Type | About |
|---|---|---|
| `After` | `ObservableCollection<GanttTask>` | The tasks that have to be done before this one starts. The chart draws an arrow from each, in red where the dates do not fit. |
| `Days` | `int` | How many days it takes, with the first and the last one. |
| `End` | `DateTime` | The last day, which counts. |
| `IsGroup` | `bool` |  |
| `IsMilestone` | `bool` | A diamond on its first day in place of a bar. |
| `Items` | `ObservableCollection<GanttTask>` | The tasks of a group. A task has one place in the plan. |
| `Name` | `string` |  |
| `Note` | `string?` | A few words next to the bar, such as who does it. |
| `Progress` | `double` | What is done, from 0 to 1. In a group long tasks count more. |
| `Start` | `DateTime` | The first day. A task keeps its length when it changes, and a group moves all its tasks. |
| `Tag` | `object?` | Whatever the app wants to find here again. |
| `Tone` | `Tone` |  |

| Method | About |
|---|---|
| `GanttTask Milestone(string name, DateTime day)` (static) | A point in time, such as a delivery. |
| `bool StartsBeforeEndOf(GanttTask first)` | Whether this starts before `first` is done. The day after its last day is in time, and with a milestone the same day too. |

| Event | About |
|---|---|
| `Changed` | After anything changed, here or in a task below. |
| `PropertyChanged` |  |


## OrganizationBox

`sealed class OrganizationBox : ChartBox`

A person, a department or a part in a `UiOrganizationChart`, with the boxes below it.

| Constructor | About |
|---|---|
| `OrganizationBox(string text, string? detail = null)` |  |
| `OrganizationBox(string text, string? detail, IEnumerable<OrganizationBox> items)` |  |

| Property | Type | About |
|---|---|---|
| `IsExpanded` | `bool` | Whether the boxes below are shown. |
| `Items` | `ObservableCollection<OrganizationBox>` | The boxes below. A box has one place in the chart. |


## UiBoxChart

`abstract class UiBoxChart : UiZoomSurface`

Base of the flow chart and the organization chart: boxes with lines between them, which find their places by themselves. The user zooms with Ctrl and the wheel, drags the view, and goes from box to box with the arrow keys.

| Property | Type | About |
|---|---|---|
| `Label` | `string?` | The name for screen readers and for the printed page. |
| `SelectedBox` | `ChartBox?` |  |

| Method | About |
|---|---|
| `void BringIntoView(ChartBox box)` | Moves the view so that a box is in it. |

| Event | About |
|---|---|
| `BoxOpened` | After a double-click on a box, or Enter. |


## UiFlowChart

`class UiFlowChart : UiBoxChart`

The steps of some work with their decisions, from top to bottom. The steps find their places by themselves, so the app only says what leads where.

| Property | Type | About |
|---|---|---|
| `Steps` | `ObservableCollection<FlowStep>` | Where the work can start. The steps that `FlowStep.Next` leads to come along by themselves. |


## UiGantt

`class UiGantt : Control`

The tasks of a job in a table, with a bar for each on a scale of days next to it. The user can drag a bar, or type the dates in the table.

| Property | Type | About |
|---|---|---|
| `DayWidth` | `double` | Pixels for a day, from 0.5 to 80. The scale goes from days to weeks and months by itself. Default: `24`. |
| `IsDayOff` | `Func<DateTime, bool>?` | Days with a gray background: Saturday and Sunday at first. They still count in the length of a task. |
| `IsReadOnly` | `bool` | The user cannot move, edit or resize tasks. |
| `SelectedTask` | `GanttTask?` |  |
| `ShowPrintButton` | `bool` |  |
| `ShowToolbar` | `bool` | Default: `True`. |
| `Table` | `UiTreeList` | The table on the left, for other columns, filters, export and its events. Its rows are the `GanttTask` objects. |
| `TableWidth` | `GridLength` | The user changes it with the line between the table and the chart. |
| `Tasks` | `IEnumerable<GanttTask>?` | The tasks and groups of the first level. An ObservableCollection is followed, and every task tells of its own changes. |
| `Title` | `string?` |  |
| `Today` | `DateTime?` | The day with the dashed line. Null, the default, takes it from the clock of the computer. |

| Method | About |
|---|---|
| `void Fit()` | Makes the scale just small enough for the whole plan. |
| `bool Reveal(GanttTask task)` | Opens the groups around a task, selects it, and scrolls to it and its dates. False when it is not in the plan or filtered out. |
| `void ScrollTo(DateTime day)` | Puts a day at a quarter of the width. |
| `void ZoomBy(double factor)` |  |

| Constant or field | About |
|---|---|
| `FitCommand` | Shows the whole plan. |
| `TodayCommand` | Scrolls to today. |


## UiOrganizationChart

`class UiOrganizationChart : UiBoxChart`

Who or what belongs under whom: the people of a department, or the parts of a machine. The boxes find their places by themselves.

| Property | Type | About |
|---|---|---|
| `Roots` | `ObservableCollection<OrganizationBox>` | The boxes at the top, mostly one. |
| `StacksLast` | `bool` | Puts the last boxes of a branch in a column below one another, which makes a wide chart narrower. |

| Method | About |
|---|---|
| `void CollapseAll()` | Leaves only the boxes at the top. |
| `void ExpandAll()` |  |

