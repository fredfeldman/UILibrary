# Temperature records, defrosts and the refrigerant log

[All documentation](README.md)

| Part | Answers |
|---|---|
| `UiTemperatureRecord`, `TemperatureRecord` | Was the cold room cold enough, on each day, and who looked at it? |
| `UiDefrostView`, `DefrostLog` | Do the defrosts end as they should, and does the room get cold again? |
| `UiRefrigerantLog`, `RefrigerantLog` | How much refrigerant is lost in a year, is that allowed, and what is due? |

Each has a class that calculates, and a control that shows it. The classes keep nothing on disk: save the readings, signatures and entries yourself, and add them again at the start.

## Temperature record

![A month of temperatures](images/temperature-record.png)

```xml
<ScrollViewer><ui:UiTemperatureRecord x:Name="Month" Label="Cold room 1" /></ScrollViewer>
```

```csharp
var record = new TemperatureRecord("Cold room 1", minimum: 0, maximum: 5) { AllowedTime = TimeSpan.FromMinutes(30) };   // °C, NaN for no limit
Month.Record = record;

record.AddRange(saved);                                   // the readings of the past, in the order of time
record.Add(DateTime.Now, 3.4);                            // and each new one
record.Sign(day, "M. Berg", "Door left open, goods checked");

record.CreateReport(first, last).Print();                 // or SaveWord("march.docx")
UiExport.SaveExcel([record.ToTable(first, last)], "march.xlsx");
```

| State of a day | When |
|---|---|
| Good | All limits were kept, and at most `AllowedMissing`, an hour, is not known |
| Outside the limits | It was too warm or too cold for longer than `AllowedTime` at a time |
| Readings missing, no readings | Too much of it is not known |
| Not over yet | The day of the newest reading |

- **Allowed time:** short peaks, such as from a defrost, are counted in the column "Outside", but do not make a bad day. `Deviations` has those that were too long, also while one is still going on.
- **Gaps:** when readings are further apart than `LongestGap`, an hour, nothing is known between them. If it was too warm before and after a gap, it counts as too warm all the time.
- **Mean:** each reading counts for as long as it lasted.
- **Keys:** up and down choose a day, Page Up and Page Down another month. `SelectedDay` is the day to sign.

> What has to be recorded, how often, and how long to keep it depends on your food safety plan and your country. The signature is a name, and no electronic signature in the sense of a law.

## Defrosts

![A defrost that ended by time, and the leak rates of a circuit](images/defrost-and-refrigerant.png)

```xml
<ui:UiDefrostView x:Name="Defrosts" Label="Freezer, cooler 2" />
```

```csharp
var log = new DefrostLog(endTemperature: 8, longestHeating: TimeSpan.FromMinutes(30)) { RoomMaximum = -14 };           // as set in the controller
Defrosts.Log = log;
log.Add(DateTime.Now, DefrostPhase.Heating, coil: 2.5, room: -18.2);       // every few seconds, also while the cooler cools
```

The log finds the start and the end of each defrost by itself. Tell it all the time what the controller does, and not only during a defrost: then it knows how cold the room was before, and when it is cold again.

| It says | Because |
|---|---|
| Ended by time | The cooler did not get warm enough before the longest time was over. There may be ice left. After three in a row it says so in red |
| Took longer than usual | More than one and a half times the usual time: more ice, or a heater that does not work |
| Little ice each time | Four in a row took less than a fifth of the longest time, so fewer defrosts may be enough |
| The room got too warm | Above `RoomMaximum` |

- The faint lines are the defrosts before it. `CompareCount` sets how many.
- Click a column at the bottom, or press Page Up and Page Down, to see another defrost. The newest one follows what comes in.
- `Phase` is what your controller reports. Map its own states to the five of `DefrostPhase`.

## Refrigerant log

```xml
<ui:UiRefrigerantLog x:Name="Circuit" />
```

```csharp
var rack = new RefrigerantLog("Rack A", "R448A", fullCharge: 160, LeakRules.UnitedStates(ApplianceKind.CommercialRefrigeration))       // kg
{
    Method = LeakRateMethod.RollingAverage,                       // or Annualized
};
rack.Add(new(new DateOnly(2026, 5, 18), RefrigerantWork.Addition, 12) { Person = "J. Lund", Remark = "Flare nut at the receiver" });
rack.Add(new(new DateOnly(2026, 5, 18), RefrigerantWork.FirstTest));
Circuit.Log = rack;

foreach (var task in rack.Tasks(today)) Remind(task.Text, task.Due);
UiExport.SaveExcel([rack.ToTable()], "rack-a.xlsx");
```

| Way | Leak rate |
|---|---|
| `Annualized` | What was added ÷ full charge × 365 ÷ days since the last addition, at most 365 |
| `RollingAverage` | All that was added in 365 days, or since the last `FollowUpTest`, ÷ full charge |

- **What counts:** `Addition`. The first charge, a change of refrigerant, and what comes back after the season do not count. If more comes back than was taken out, or after more than a year, it does.
- **Same leak:** set `IsSameLeak` when refrigerant was added a second time for the leak of the addition before. Those of one day are one anyway.
- **Order:** entries sort themselves by date. Those of one day stay in the order in which you add them.
- **Tests:** enter `FirstTest` and `FollowUpTest` only when the repair was tight.

### Rules

`LeakRules.UnitedStates` follows 40 CFR 84.106 and 84.102, read in December 2026:

| | |
|---|---|
| Limit in a year | 20 % for commercial refrigeration, 30 % for industrial processes, 10 % for comfort cooling and others |
| From | A charge of 15 lb, and January 1, 2026. For the first rate after that day, 365 days or all since that day are taken |
| Repair and first test | Within 30 days |
| Second test | Within 10 days of the first |
| Look for leaks | For a year after the repair: once, or every three months from 500 lb in refrigeration |
| Report | 125 % of the charge lost in a calendar year, until March 1 |

It leaves out:

- longer times, such as 120 days when an industrial process has to be shut down, and those that the authority allows,
- plans to change or retire a plant, and plants that watch for leaks by themselves,
- the question whether the rule is meant for a plant. It is for HFCs and other substitutes with a global warming potential above 53. Small air conditioners are left out, and road and container transport too.

For other countries make your own: `new LeakRules(Limit: 10) { RepairDays = 14 }`. The European rules ask for checks by the CO₂ equivalent of the charge and not by a leak rate, and are not in it.

> This helps to keep the book. It is no legal advice, and rules change: check them before you rely on a date or a limit.
