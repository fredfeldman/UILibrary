# Motor load, motor starts and vibration

[All documentation](README.md)

| Part | Answers |
|---|---|
| `UiThermalLoad`, `MotorThermalModel` | How warm is the motor, when does its relay trip, and when can it start again? |
| `UiMotorStart`, `MotorStartLog` | Does it start as it always did, and how close is the start to a trip? |
| `UiVibrationTrend`, `VibrationTrend` | Is the vibration of a bearing good, and when will it not be? |

Each has a class that calculates, and a control that shows it. The classes keep nothing on disk: save the values yourself, and add them again at the start.

> They show and foresee. None of them protects a motor: that is for an overload relay, a breaker or a vibration switch.

## Thermal load

![The thermal load of a motor, and its last start](images/motor-load-and-starts.png)

```xml
<ui:UiThermalLoad x:Name="Load" Label="Compressor 1" />
```

```csharp
var model = new MotorThermalModel(ratedCurrent: 22, heatingTime: TimeSpan.FromMinutes(12), coolingTime: TimeSpan.FromMinutes(36))
{
    StartingCurrent = 132, StartTime = TimeSpan.FromSeconds(4),       // to know when it can start again
    MaximumStarts = 6,                                                // in an hour, from the data sheet
};
Load.Model = model;
model.Add(DateTime.Now, current);                                     // in amperes, every second or so, also when it is 0
```

The model warms up and cools down as a thermal relay reckons it. The end that it goes to is (current ÷ (`Overload` × rated current))², and it gets there with a time constant. At 100 % a relay trips.

- **Time constants:** take them from the relay or the data sheet of the motor. When you only know the trip class, use `MotorThermalModel.FromTripTime(22, seconds: 10)`: it trips after that time from cold at 7.2 times the rated current. That is the model of a relay, and a large motor may be slower.
- **Cooling:** a motor that stands still has no fan, so it cools two to four times slower than it warms up.
- **Forecast:** the dashed line is what comes if the current stays as it is. `TripsIn` has the time, and `CanStartIn` how long the motor has to stand still first.
- **Start of the app:** the model begins cold. If the motor was running, set what you saved, or what the relay says, with `SetLevel`.
- **No signal:** add `double.NaN`. The model goes on with the last current and says so.

It has one time constant for the whole motor, and does not know the temperature around it, a dirty fan, or a slow speed at a drive. A sensor in the winding knows more.

## Motor starts

```xml
<ui:UiMotorStart x:Name="Starts" Label="Fan 3" />
```

```csharp
var log = new MotorStartLog(ratedCurrent: 11)
{
    Protection = TripCurve.FromMultiples("F3", 11, [new(1.5, 110), new(3, 24), new(7.2, 7)]),    // from the data sheet
};
Starts.Log = log;
log.AddRange(readings);                       // amperes, about ten a second while it starts
```

The log finds the starts by itself, in readings that go on all the time. A start ends when the current stays below 1.25 times the rated one, `RunningLevel`, for half a second, `CalmTime`.

| It says | Because |
|---|---|
| Took longer to start | A third longer than the middle one of the last ten: more load, a bad bearing, or a low voltage |
| The current got higher | A fifth above the usual one |
| Uses much of the time until a trip | `WarningLevel`, 80 %, or more |
| Switched off before it ran | The current went away, such as by the protection |
| The current did not go down | It took longer than `LongestStart`, a minute |

- **Of the time to trip:** each moment counts for its part of the time that its current may last on the earliest trip curve. A motor that is started again while it is warm trips sooner than that: see the thermal load.
- **Colored ground:** a current that is steady and gets there trips. The current of a start changes, so the number tells more than the picture.
- **Star-delta:** its current goes down for a moment when it is switched over. When that takes longer than half a second, set a longer `CalmTime`.
- Click a column at the bottom, or press Page Up and Page Down, to see another start. The newest one follows what comes in.

A meter that sends an effective value each second is too slow for a start of a few seconds. Take the readings from a soft starter, a drive, or a fast input.

## Vibration trend

![The vibration of two bearings over half a year](images/vibration-trend.png)

```xml
<ui:UiVibrationTrend x:Name="DriveEnd" />
```

```csharp
var trend = new VibrationTrend("Pump 2, drive end", VibrationZones.Of(MachineSize.Medium, isFlexible: false));
DriveEnd.Trend = trend;
trend.AddRange(saved);
trend.Add(DateTime.Now, 1.8);                            // mm/s, the effective value (RMS) of the speed
trend.AddRepair(DateTime.Now, "New bearing");            // the trend begins anew
```

| Zone | Means | Medium, solid | Medium, flexible, or large, solid | Large, flexible |
|---|---|---|---|---|
| A | Like new | up to 1.4 | up to 2.3 | up to 3.5 |
| B | Good to run | up to 2.8 | up to 4.5 | up to 7.1 |
| C | Not for long | up to 4.5 | up to 7.1 | up to 11 |
| D | Damage | above | above | above |

These values in mm/s are widely published for ISO 10816-3 and ISO 20816-3. They were compared with publications and not with the text of the standard, so check them before you rely on them. For other machines, or limits from the maker, use `new VibrationZones(2, 4, 6)`.

- **Medium** is 15 to 300 kW, and **large** is more. Smaller machines and piston compressors have other limits.
- **Change:** it warns when the value moved by more than a quarter of the end of zone B since the machine was new or repaired, also when the zone is still good.
- **Forecast:** a straight line through the last 60 days, `Window`. It is only there when the values clearly go up, and it looks at most half a year ahead, `Horizon`. Damage often grows faster than a line.
- **Same conditions:** compare values of the same speed and load only. With a drive, take them at one speed.
- **Units:** `Units="UnitedStates"` shows in/s, also RMS and not peak.

One number for all frequencies does not say what is wrong. A bearing may be bad long before it shows here: for that, look at the spectrum.
