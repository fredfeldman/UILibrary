# Trip curves, power, air, service and week schedules

[All documentation](README.md)

![A trip curve chart, a phasor diagram and the harmonics of a drive](images/panel-electrical.png)

| Control | Shows |
|---|---|
| `UiTripCurveChart` | When breakers and fuses trip, with the current of a motor that starts |
| `UiPhasorDiagram` | Voltages and currents as arrows, with phase order, unbalance and power factor |
| `UiHarmonicsChart` | The harmonics of a current or voltage, against limits |
| `UiPsychrometricChart` | Temperature and water in the air, with its way through coolers and heaters |
| `UiRunCounter` | Running hours and starts, and when the next service is due |
| `UiPositionIndicator` | A valve or damper: where it should be and where it is |
| `UiWeekSchedule` | When something is on in a week, changed by dragging |

All of them print, export as pictures, and tell a screen reader what they show. The charts work as [the others](instruments.md) do: move the mouse or press the left and right arrows to read values.

## Trip curves

```xml
<ui:UiTripCurveChart x:Name="Trips" Label="Feeder of compressor 1" FaultCurrent="4000" />
```

```csharp
// From the data sheet: multiples of the rated current, and seconds
var breaker = TripCurve.FromMultiples("Q1, 32 A", 32,
    earliest: [new(1.15, 7200), new(2.5, 9), new(6, 1.4), new(6, 0.012), new(200, 0.008)],
    latest: [new(1.4, 7200), new(3, 45), new(10, 4), new(10, 0.025), new(200, 0.015)]);
Trips.Curves.Add(breaker);
Trips.Loads.Add(LoadCurve.Motor("Motor M1", ratedCurrent: 24, startingCurrent: 150, startSeconds: 1.2));
var (from, to) = breaker.TimesAt(150);                             // seconds, at a current that stays the same
```

- Both scales are logarithmic, so the curves are straight between two points on such a scale, as on printed ones. The numbers above are made up: take those of the maker.
- The tooltip gives the times of all curves at one current. "Not within 2 h" means that the current is below the start of the curve, and "Not in the curve" that it is above the end. The curve says nothing there.
- `LoadCurve.Motor` has the starting current and the rated current. The first peak of a motor or transformer is not in it. Make a `LoadCurve` with a `LoadStep` for it when you have its size and length.
- Currents and times of a real start change all the time, and temperature, altitude and devices side by side move the curves. So lines that do not cross are no proof.

> **The chart decides nothing.** Whether devices suit, and whether one trips before the other, is for the tables of the maker and for the one who designs the panel.

## Logarithmic scales

A `UiXYChart` can have them too:

```xml
<ui:UiXYChart XIsLogarithmic="True" IsLogarithmic="True" Label="Resistance" Unit="Ω" XLabel="Current" XUnit="A" />
```

Points and limits that are not above zero have no place on such a scale, and are left out.

## Phasors

```xml
<ui:UiPhasorDiagram x:Name="Supply" Label="Supply" />
```

```csharp
var current = new Phasor("I L1", 23.5, angle: -32, isCurrent: true);
foreach (var phasor in new[] { new Phasor("U L1", 230, 0), new Phasor("U L2", 226, -120), new Phasor("U L3", 233, 120), current }) Supply.Phasors.Add(phasor);
current.Set(24.1, -31);                                            // new values from the meter
```

- Angles are in degrees, counterclockwise from the right. In the usual order L2 is at -120.
- Voltages have solid lines, currents dashed ones and a scale of their own. The first voltage belongs to the first current, and so on.
- With three voltages the diagram says in which order the phases come, and warns about the reverse order. `ThreePhase` gives the same numbers in code.
- The unbalance is the negative-sequence part over the positive-sequence part. Some standards and meters use the largest difference from the mean instead, which gives other numbers.
- The power factor is that of the angle. With harmonics the true one is lower.

## Harmonics

```xml
<ui:UiHarmonicsChart x:Name="Drive" Label="Current of the drive" DistortionLimit="48" />
```

```csharp
Drive.Amplitudes = Harmonics.FromSamples(samples, periods: 10);    // or a list from the meter, with the fundamental first
Drive.OrderLimits.Add(new HarmonicLimit(5, 40));                   // order, percent
var tooHigh = Drive.OrdersAboveLimit;
```

- Percent are of the fundamental. Set `Reference` for limits that are of another current, such as the highest load current.
- The library has no limits of its own. Take them from the standard that applies where the panel goes, and mind for which point of the network they are.
- `FromSamples` needs whole periods. Part of a period more shows up as harmonics that are not there.

## Air

![The way of the air through a cooler and a heater, running hours, a valve and a damper](images/panel-air.png)

```xml
<ui:UiPsychrometricChart x:Name="Air" Label="Air handling unit 1" />
```

```csharp
MoistAir outside = MoistAir.FromHumidity(33, 45), room = MoistAir.FromHumidity(25, 50);    // °C, percent
Air.Points.Add(new AirPoint("Outside", outside));
Air.Points.Add(new AirPoint("Mixed", MoistAir.Mix(outside, 1, room, 2)!));                 // null when it is fog
Air.Points.Add(new AirPoint("Cooler", MoistAir.FromWetBulb(12.5, 12)));
var kilowatts = 1.5 * (outside.Enthalpy - room.Enthalpy);                                 // for 1.5 kg/s of dry air
```

- `MoistAir` knows the water, dew point, wet bulb, enthalpy and volume. It works from -60 to 90 °C and from 0.5 to 2 bar absolute.
- `Units="UnitedStates"` shows °F, grains and Btu for each pound of dry air. What you give the chart stays in °C and g/kg. Enthalpy then counts from 0 °F, as in American tables.
- High above the sea, set `Pressure` of the chart and of each point to `MoistAir.PressureAt(meters)`.
- Water is in grams, and enthalpy and volume are for each kilogram of **dry** air.
- It treats air as an ideal gas. Next to [CoolProp](https://github.com/CoolProp/CoolProp), the tests allow 1 % for the water and the enthalpy, or 0.3 kJ/kg where that is more, 0.05 K for the dew point and 0.1 K for the wet bulb, from -10 to 45 °C.
- The arrows go straight from point to point. The real way through a cooler is a curve.

## Running hours and positions

```xml
<ui:UiRunCounter Label="Compressor 1" Hours="{Binding Hours}" Starts="{Binding Starts}" LastService="6000" ServiceInterval="2000" />
<ui:UiPositionIndicator Label="Chilled water valve" Command="{Binding Valve}" Position="{Binding Measured}" />
<ui:UiPositionIndicator Kind="Damper" Label="Outside air" Command="{Binding Damper}" Position="{Binding Opening}" ResponseTime="0:1:0" />
```

- The counter shows what it is told and counts nothing. The controller has to count, because the app is not always running.
- It warns when a tenth of the interval is left. Set `WarnBefore` for another number of hours.
- A valve that stands still for `ResponseTime`, 30 seconds to begin with, and is not where it should be, does not follow. `State` is then `Stuck`. Differences up to `Tolerance`, 3 percent, are in place.
- A valve without a position signal gets no `Position`. The indicator then says that there is none, and never that it is in place.

## Week schedule

![A week with setpoints and two exceptions, and one with defrost times](images/panel-schedule.png)

```xml
<ui:UiWeekSchedule x:Name="Rooms" Label="Setpoint of the offices" HasValues="True" Unit="°C" NewValue="21" OffText="15 °C" />
```

```csharp
var week = new WeekSchedule();
week.Set([DayOfWeek.Monday, DayOfWeek.Tuesday], new SchedulePeriod(new TimeOnly(6, 0), new TimeOnly(18, 0), 21.5));
week.Exceptions.Add(new ScheduleException("Holidays", new DateOnly(2026, 12, 25), new DateOnly(2026, 12, 26)));    // without periods: off
Rooms.Schedule = week;
Rooms.Edited += (_, _) => Save(week);
var wanted = week.PeriodAt(DateTime.Now)?.Value ?? 15;
var next = week.NextChange(DateTime.Now);
```

| To | Do |
|---|---|
| Add a period | Drag in an empty place, or press Insert |
| Move it, or change one end | Drag it, or its end. Ctrl+left and right move it, Shift moves the end, Ctrl+Shift the start |
| Change its value | + and -, or a field bound to `SelectedValue` |
| Delete it | Delete |
| Choose another day or period | Up and down, left and right |
| Copy a day | Ctrl+C and Ctrl+V, or **Copy day to the whole week** in the menu of the right mouse button |
| Undo and redo | Ctrl+Z and Ctrl+Y |

- Without `HasValues` a period is just on, and `OnText` says what that means, such as "Defrost".
- Periods of a day cannot overlap, and end at midnight at the latest. A night shift is one period in the evening and one the next morning.
- The user changes the periods of an exception, but your app adds and removes the exceptions.
- Times are those of the wall clock. On the day when the clock changes, an hour comes twice or not at all.
- It switches nothing. The controller should have the schedule, so that it goes on when the app is closed.
