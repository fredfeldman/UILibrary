# Pump curves, setpoint programs, energy flow and the power meter

[All documentation](README.md)

| Part | Answers |
|---|---|
| `UiPumpCurve`, `PumpCurve` | Does the pump work where it should? |
| `UiSetpointProgram`, `SetpointProgram`, `ProgramRun` | Where in its program is the room or the oven, and when does it end? |
| `UiEnergyFlow`, `EnergyFlow` | Where does the energy go? |
| `UiPowerMeter`, `PowerReadings`, `PowerDemand` | What does the supply give now, and is it as it should be? |

They show and calculate. They start, stop and protect nothing.

## Pump curve

![A pump at 90 % speed against its pipes, and the program of a thawing room](images/pump-and-program.png)

```xml
<ui:UiPumpCurve x:Name="Pump" Label="Glycol pump P1" Speed="0.9" Detail="Power" />
```

```csharp
Pump.Pump = new PumpCurve("P1",
[
    new(0, 24)  { Power = 1.1, Efficiency = 0,    NpshRequired = 1.4 },      // flow and head, from the data sheet
    new(30, 22.3) { Power = 2.45, Efficiency = 0.74, NpshRequired = 1.9 },
    new(65, 10.2) { Power = 3.1, Efficiency = 0.58, NpshRequired = 5.2 },
]);
Pump.Pipes = new SystemCurve(staticHead: 4, flow: 45, head: 19);             // 4 m without flow, 19 m at 45 m³/h
Pump.OtherSpeeds = [0.6, 0.8, 1];
Pump.Flow = 38.5;                                                            // as measured, if there is a meter
```

- **The working point** is the measured `Flow` and `Head`. Without a flow it is where the pump and the pipes meet.
- Take five points or more from the data sheet. The line goes through all of them and does not swing between them. Outside of them the chart shows nothing.
- `Speed` is a part of the speed of the data sheet, such as the frequency divided by 50 Hz. 0 is a pump that stands still, and NaN is no signal.
- `Detail` chooses the small chart: efficiency, power or the NPSH that the pump needs.

`Findings` has what is worth a look, and the chart shows it below:

| Finding | When |
|---|---|
| Flow below or above the preferred range | Outside of 70 to 120 % of the flow with the best efficiency. Change it with `PreferredFrom` and `PreferredTo` |
| NPSH too low | `NpshAvailable` is not above what the pump needs. Set it with the margin that you want already taken off |
| Head below or above the curve | The measured head is more than 10 % off. Change it with `HeadTolerance`. A worn pump, air in it, or a wrong speed can be the reason, and so can the sensors |
| The working point is not on the curve | The flow is outside of the points, or the curves do not meet |

> 70 to 120 % is a common choice, and not right for every pump. The maker of the pump knows its range.

Without the control:

```csharp
var pumps = pump.InParallel(2).AtSpeed(0.8);          // two of them, at 80 %
PumpPoint? point = pumps.WorkingPoint(pipes);         // null when the curves do not meet
var useful = PumpCurve.HydraulicPower(point!.Flow, point.Head, density: 1035);     // kW, from m³/h and m
```

Other speeds follow the affinity laws. They keep the efficiency, which is too good at low speeds. For the NPSH they are only a rough guide.

## Setpoint program

```xml
<ui:UiSetpointProgram x:Name="Room" Label="Thawing room" Unit="°C" Format="0.0" />
```

```csharp
var program = new SetpointProgram("Thaw fish", start: -18,
    new ProgramSegment("Warm up", TimeSpan.FromMinutes(40), 8) { WaitsForValue = true },   // in a straight line to 8
    new ProgramSegment("Thaw", TimeSpan.FromMinutes(90)),                                  // stays at 8
    new ProgramSegment("Keep cold", TimeSpan.FromHours(1), 1) { IsJump = true });          // to 1 at once
```

**When the controller goes through the program**, show where it is:

```csharp
(Room.Program, Room.Elapsed, Room.Actual) = (program, TimeSpan.FromMinutes(52), 7.8);
```

**When the app goes through it**, use a `ProgramRun`:

```csharp
var run = new ProgramRun(program) { Tolerance = 0.5 };
run.PropertyChanged += (_, _) => WriteSetpoint(run.Setpoint);       // about each second. The run writes nothing by itself
Room.Run = run;
run.Start();                                                        // and Hold, Resume, Skip, Stop
run.Actual = 6.2;                                                   // each time a new value comes
```

- A step with `WaitsForValue` ends only when the measured value is within `Tolerance` of the target. Without a signal it goes on waiting, and `Skip` ends that.
- While the run waits or is held, its time stands still. Values of that time are above each other in the chart.
- When the computer slept, or the app did not answer for more than a minute, that time does not count. The program goes on from where it was.
- After a stop or the end the setpoint stays as it was last. What has to happen then is for the app to say.

> **A run ends with the app.** Where goods or people depend on it, let the controller go through the program, and use the chart only to show it.

## Energy flow

![Where the energy of a month went, and two power meters, one of them with a low voltage](images/energy-and-power.png)

```xml
<ui:UiEnergyFlow x:Name="Energy" Label="Energy of last month" Format="#,0" SelectedName="{Binding Place}" />
```

```csharp
Energy.Flow = new EnergyFlow(
    new("Grid", "Main panel", 41200), new("Solar", "Main panel", 9800),
    new("Main panel", "Refrigeration", 27400), new("Main panel", "Lighting", 6900),
    new("Refrigeration", "Compressors", 21500), new("Refrigeration", "Fans", 3600));
```

- The bands are as wide as the energy is much. This works for heat, water and money too: set the `Unit`.
- When less goes on from a place than came to it, a part of its edge has no band. The tooltip says how much, and in code it is `EnergyNode.Difference`. Often it is what no meter measures.
- A click, or Enter, selects a place. The arrow keys go through the places and then through the bands.
- Values that are not above zero are left out. For energy that sometimes flows back, use two links with names of their own.
- Energy cannot go around in a circle: `EnergyFlow` refuses it. Give the place where it comes back a name of its own, such as "Recovered heat".

## Power meter

```xml
<ui:UiPowerMeter x:Name="Supply" Label="Main supply" />
```

```csharp
var readings = new PowerReadings();                          // L1, L2 and L3. Or new PowerReadings("L1") for one phase
var demand = new PowerDemand();                              // the mean of each quarter of an hour
(Supply.Readings, Supply.Demand) = (readings, demand);
Supply.Limits = new PowerLimits { NominalVoltage = 230, MaximumCurrent = 160, MinimumPowerFactor = 0.9, MaximumDemand = 80 };

readings.Phases[0].Set(voltage: 231.4, current: 104.2, activePower: 22.9, reactivePower: 7.1);     // V, A, kW, kvar
demand.Add(DateTime.Now, readings.ActivePower);              // at least once a minute
```

- The voltages are those **to the neutral conductor**. For a meter without a neutral conductor the apparent power and the power factor would be wrong.
- Power below zero flows back to the supply, such as from solar panels.
- The power factor is the active power divided by the apparent power, so harmonics are in it. The apparent power is the sum of the phases. With an uneven load, a meter that works it out in another way shows another number.
- The unbalance is how far one voltage is from the mean of all. It needs no angles. For the way of the standards, with angles, see `ThreePhase.Unbalance` in [Phasors](panel-instruments.md).
- Limits that you leave out are not judged. To begin with, a voltage may be 10 % off, and 2 % out of balance.

`PowerDemand` is for the highest mean that the supplier bills:

- `Expected` is where the mean of the period now will end if the power stays as it is. The meter warns when that is above `MaximumDemand`, so that there is time to switch something off.
- A period counts only when nine tenths of it were measured. The first one, that began before the app did, is left out.
- The periods begin with the clock of the computer, and the meter of the supplier may be a little off. For the bill only that meter counts.
- The times should not jump. On the day when the clock goes back, an hour is left out.
