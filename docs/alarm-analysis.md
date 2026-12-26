# Alarm analysis: statistics, the Pareto chart and the sequence of events

[All documentation](README.md)

These parts look back at what happened.

| Part | Answers |
|---|---|
| `UiAlarmStatistics`, `AlarmStatistics` | Do so many alarms come that nobody can follow them? |
| `UiParetoChart`, `ParetoAnalysis` | Which few things make most of it? |
| `UiEventSequence`, `EventSequence` | What came first in a trip, and what followed? |

The [alarm panel and its history](instruments.md#alarms) are in another guide.

## Alarm statistics

![Alarm statistics over two days with one flood, and a Pareto chart of the alarms](images/alarm-statistics.png)

```xml
<ui:UiAlarmStatistics x:Name="Statistics" Label="Alarms of the cold store" Period="7.00:00:00" />
```

```csharp
var log = new AlarmLog(capacity: 50_000);       // keep one for as long as the app runs
log.Watch(alarms);
Statistics.Log = log;
```

For stored history set `Records` and `End` in place of `Log`. The records have to reach back over the whole period, and also have those that were still active when it began.

| Number | Good, to begin with |
|---|---|
| Mean in 10 minutes | Up to 1, and at most 2 |
| Busiest 10 minutes | At most 10 |
| Time in floods | Less than 1 % |
| Ten most frequent | Not judged. With few different alarms they always make most |
| Chattering alarms | None. An alarm chatters when it comes 3 times within a minute |
| Stale alarms | Fewer than 5. A stale alarm is active for longer than a day |

- A flood begins with more than 10 alarms in 10 minutes, and ends before 10 minutes with fewer than 5. The 10 minutes are counted from the start of the period.
- The goals are for **one operator**, so give the statistics the alarms of one place of work.
- The longer the period, the more the numbers say. 30 days are often asked for.
- A log that is younger than the period, or that was full, begins later: see `AlarmLog.CompleteSince`. The statistics take that into account, so the mean is not too low.
- In a long period one column stands for more than 10 minutes. It shows the most that came in 10 minutes, and not their sum.

Set your own goals with `Goals`:

```csharp
Statistics.Goals = new AlarmGoals { Good = 0.5, ChatterCount = 4, StaleAfter = TimeSpan.FromHours(8) };
```

> The goals to begin with were taken from descriptions of EEMUA 191, ANSI/ISA-18.2 and IEC 62682, not from the documents themselves. Those descriptions differ in places. The rule for chattering is only a common choice. Before you report against a standard, compare the goals with your own edition.

Without the control:

```csharp
var month = new AlarmStatistics(records, from, to);
month.Alarms[0].Name;                                    // the most frequent, with its count, chattering and time active
month.MiddleAnswer;                                      // half of the acknowledgements took longer
UiExport.SaveExcel(month.ToTables(), "alarms.xlsx");
```

The times are local times, as in the records. On the two days when the clock changes, durations can be wrong by an hour.

## Pareto chart

```xml
<ui:UiParetoChart x:Name="Stops" Label="Stops" Unit="min" MaximumColumns="8" SelectedName="{Binding Reason}" />
```

```csharp
Stops.Items = [new("Film torn", 42), new("Jam", 118), new("Door open", 12)];         // in any order
Stops.Items = ParetoItem.Count(faults.Select(f => f.Reason));                        // or count names
Statistics.StatisticsChanged += (_, _) => Stops.Items = Statistics.Statistics?.Pareto;   // or the alarms
```

- The columns and the line have the same scale: the total is at 100 %.
- The columns that make 80 % together have the strong color. Change it with `MarkedShare`, or set 0 for none.
- What is too much for `MaximumColumns` becomes one column at the end, which may be larger than the others.
- A click, or Enter, selects a column. Use `SelectedName` to filter a table by it.
- What is not above zero is left out.

Often is not the same as important. For stops, compare the minutes and not only how often they came.

## Sequence of events

![The events around a trip, where the clocks are too inexact to tell which trip came first](images/event-sequence.png)

```xml
<ui:UiEventSequence x:Name="Trip" ShowExportButton="True" />
```

```csharp
var pack = new SequenceSource("Compressor pack") { Uncertainty = TimeSpan.FromMilliseconds(5) };
var fans = new SequenceSource("Ventilation") { Uncertainty = TimeSpan.FromMilliseconds(40), ClockAhead = TimeSpan.FromMilliseconds(120) };

var events = new EventSequence();
events.Add(new SequenceEvent(time, "High pressure", "Tripped", pack) { Tag = "-B1", IsTrip = true });
Trip.Sequence = events;
```

- Events can come late and in any order. The sequence sorts them.
- The times count from the first trip. **Count from here** counts from the selected event, and once more from the first trip again. In code it is `Zero`.
- **`IsTrip`** is for what stops something, and so can be the reason of what follows.
- **`ClockAhead`** puts the clock of a controller right. It can be changed later, when you know how far it was off.
- **`Uncertainty`** says how far the times of a source can be off. When two events of different sources are closer than that, the table shows ≈. When more than one trip may have been the first, it says so and does not choose one.
- Two events with the same time in one source have no certain order either: the controller saw them in the same cycle.

> **The times can only be as good as their source.** Use the times that the controller or a recorder wrote down. `events.Watch(alarms)` notes the alarms of the app with the clock of the computer. That is good for minutes and seconds, and not to tell which contact opened first.

The first trip is only the first in time. Whether it was the cause is for a person to find out.

For paper and Excel use the buttons of the [table](table.md), with `ShowPrintButton` and `ShowExportButton`.
