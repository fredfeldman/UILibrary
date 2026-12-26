# Control charts, histograms and the energy calendar

`UiControlChart` tells whether a process is steady. `UiHistogram` tells how well it keeps what is wanted. `UiEnergyCalendar` shows what a building or a machine used on each day of a year.

![A control chart with a drift at its end, and the histogram of the same values](images/quality.png)

## Control chart

```xml
<ui:UiControlChart x:Name="Chart" Label="Filled refrigerant" Unit="g" Format="0.0" BaseCount="25" />
```

```csharp
Chart.Points.Add(new ControlPoint(500.4, "09:30"));
Chart.SignalFound += (_, _) => Tell(Chart.Description);
```

The dashed lines are three sigma from the middle. Chance alone goes over them about 3 times in 1,000 points, so a point outside has a reason most of the time. **They are not the limits that a customer wants.** A steady process can still make bad parts, and one that makes good parts can still change. The wanted limits belong in the histogram.

### Where the limits come from

- Without a setting they come from all points on the chart. That is good for a first look.
- `BaseCount` takes only the first points, such as 25 from a time when all was well. Later points are then compared with them.
- `ControlLimits` sets them. Save them, and use the same ones every day.

`ControlLimits.FromValues` works them out for single values, from the mean difference between each value and the next. `ControlLimits.FromGroups` does it for the means of groups of 2 to 10 values that were taken together:

```csharp
var limits = ControlLimits.FromGroups(groups);            // a list of lists, all of the same size
Chart.ControlLimits = limits;
foreach (var group in groups) Chart.Points.Add(new ControlPoint(group.Average()));
```

Both are the usual formulas of Shewhart charts, as in ISO 7870-2. A test in this repository works out their factors again from the normal distribution.

### Signs of a change

`Rules` chooses what is looked for. The rules are those of L. S. Nelson, "The Shewhart Control Chart: Tests for Special Causes", Journal of Quality Technology 16, 1984.

| Rule | Sign |
|---|---|
| `Outside` | One point outside the limits |
| `OneSide` | Nine points in a row on one side of the middle |
| `Trend` | Six points in a row, each higher than the last, or each lower |
| `UpAndDown` | Fourteen points in a row that go up and down in turn |
| `TwoOfThree` | Two of three points more than two sigma away, on the same side |
| `FourOfFive` | Four of five points more than one sigma away, on the same side |
| `TooQuiet` | Fifteen points in a row within one sigma |
| `NoneInside` | Eight points in a row, none within one sigma |

`Usual`, the default, is the first three. Each rule more finds small changes sooner, and also gives more false signs.

`Signals` has what was found, and `IsSteady` is false while there is something. `ControlCheck.Find` looks for the same without a picture. `ShowLast` shows only the newest points of a long list.

A value that is not known is `NaN`. It ends a run.

## Histogram

```xml
<ui:UiHistogram x:Name="Spread" Label="Filled refrigerant" Unit="g" LowerWanted="494" UpperWanted="506" />
```

```csharp
Spread.Values = values;   // in the order they were measured
```

The columns have round ends. Without `ColumnCount` their width follows the rule of Freedman and Diaconis (1981). The curve is a normal distribution with the same mean and spread. When the columns do not look like it, the numbers below do not mean much.

`ProcessCapability` has the numbers:

| Number | What it is |
|---|---|
| `Cp` | The room between the limits, as a multiple of six sigma |
| `Cpk` | The same for the nearer limit, as the process may not be in the middle |
| `Pp`, `Ppk` | The same with the spread of all values, with slow changes in it |
| `OutsideShare` | The share of the values that were not good |

`Cp` and `Cpk` use the spread over a short time. It comes from the differences between each value and the next, so the order matters. For groups, set `SigmaWithin` to the sigma of the single values: `limits.Sigma * Math.Sqrt(size)`.

The mark turns to a warning when a value is not good, and below `NeededCpk`, which is 1.33 to begin with. Ask your customer for the right number. With only one of the two limits there is a `Cpk`, but no `Cp`.

> Look at the control chart first. For a process that is not steady, `Cpk` says nothing about tomorrow. And with 30 values it can easily be wrong by a quarter.

## Energy calendar

![A year of a cold store by day and by hour, and the hours of one day](images/energy.png)

```xml
<StackPanel>
  <ui:UiEnergyCalendar x:Name="Days" Label="Cold store" Unit="kWh" Format="N0" />
  <ui:UiEnergyCalendar x:Name="Hours" Unit="kWh" Format="0.0" View="Hours" SelectedDay="{Binding SelectedDay, ElementName=Days}" />
</StackPanel>
```

`View="Days"` has a field for each day, with the weeks side by side. `View="Hours"` has a field for each hour, with midnight at the top. In the first you see weekends and seasons. In the second you see what runs at night.

A click or Enter sets `SelectedDay`. `Year` chooses the year. Set `Minimum` and `Maximum` to compare two years with the same colors. The colors are those of the [heat map](instruments.md).

### Feed it from a meter

`EnergyUse` sorts what a meter reads into hours and days:

```csharp
var use = new EnergyUse();
use.AddReading(DateTime.Now, meter.Reading);          // a reading that only goes up
use.Add(start, start.AddMinutes(15), 12.5);           // or an amount that is already worked out
use.Follow(source, "Meter 1");                        // or a point of the live data
Days.Use = Hours.Use = use;
```

It works for water and gas too. For live data, take the point with the **reading in kWh**, and not the one with the power in kW.

- What was used without a signal is not lost. It is spread evenly over that time. When that time was longer than `LongestGap` and went past midnight, the tooltip of the day says so.
- A smaller reading than the last one is taken as a new meter. What was used in between is not known.
- Each known day has an outline, as the ends of the color scale are black and white. Days and hours without readings are crossed out. Of a day that is not over, only a part of the field has a color.
- A day that is not over counts in the total, but not as the day with the least use.
- Times are local. At the end of summer time one hour holds two.
- `EnergyUse` keeps its numbers in memory only. Save the readings in your app, and add them again at the start.

For the bars of one day, see `HoursOf`:

```csharp
var hours = use.HoursOf(new DateOnly(2025, 7, 16));   // 24 numbers, NaN where nothing is known
```

## With the keyboard

The left and right keys walk over the points, the columns or the days, and Escape closes the tooltip. In the calendar the up and down keys go by one day, or by one hour. Screen readers read `Description`.
