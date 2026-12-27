# Instruments

[All documentation](README.md)

| Control | Shows |
|---|---|
| `UiRadialGauge` | One value on a dial |
| `UiLinearGauge` | One value on a straight scale, horizontal or vertical |
| `UiBulletGraph` | One value against a target, on shaded ranges |
| `UiTankGauge` | A level in a vessel |
| `UiLedBar` | One value as a row of lamps, with an optional held peak |
| `UiLed` | One on/off state as a lamp, round or square, optionally flashing |
| `UiReadout` | One value as a large number |
| `UiTrendChart` | Up to eight lines over time, live or recorded |
| `UiBarChart` | One measure compared across items |
| `UiPieChart` | Parts of a whole, as a pie or a ring |
| `UiTreemap` | Many parts of a whole, also within each other, as rectangles |
| `UiSparkline` | How a value moved, small and without axes, for a table row or beside a number |
| `UiChartRecorder` | A paper chart recorder with up to four pens, on a strip or a round chart |
| `UiCompressorEnvelope` | A compressor's operating envelope with up to 15 zones, their limits, and the operating point |
| `UiSpectrum` | The level at each frequency, live, with an average, held peaks, markers and the filter |
| `UiWaterfall` | The same over time, as colors |
| `UiFrequencyReadout` | A frequency as large digits that can be changed one by one |
| `UiSignalMeter` | The strength of a received signal, with a needle |
| `UiKnob` | A knob to turn, for a volume or for tuning |
| `UiScope` | Up to four fast signals like an oscilloscope, with a trigger and two cursors |
| `UiHeatMap` | A grid of values as colors |
| `UiStateTimeline` | When each motor or valve was on, off or in fault |
| `UiXYChart` | One value against another, such as a pump curve with the working point |
| `UiPressureEnthalpyDiagram` | A refrigeration cycle on the diagram of its refrigerant |
| `UiSetpointScale` | A straight gauge with a setpoint and limits to drag |
| `UiFaceplate` | One control loop: measured value, setpoint, output, Auto and Manual |
| `UiSelectorSwitch` | A switch such as Hand-Off-Auto, checked against what the machine does |
| `UiPushButton` | A push button with a lamp, checked in the same way |
| `UiAlarmPanel` | Alarm tiles that flash until acknowledged |
| `UiAlarmHistory` | A table of when each alarm was raised, acknowledged and cleared |

The pie chart, the treemap and the bullet graph have [their own guide](numbers.md#charts-of-parts-and-targets).
Trip curves, phasors, harmonics, the psychrometric chart, running hours, valve positions and week schedules are in [another one](panel-instruments.md).
Motor faceplates, interlocks, and inputs and outputs are in [their own guide](motors-and-interlocks.md).
So are [capacity stages, heat exchangers and loop tuning](plant-instruments.md), and [control charts, histograms and the energy calendar](quality-and-energy.md).
Signal conversion, loop checks, causes and effects, and a logic analyzer are in the [guide for commissioning](commissioning.md).
Alarm statistics, the Pareto chart and the sequence of events are in the [guide for alarm analysis](alarm-analysis.md).
Pump curves, setpoint programs, the energy flow and the power meter are in the [guide for pumps and power](pumps-and-power.md).
Panel heat, the manifold gauge, the register viewer and the bus status are in the [guide for service tools](service-tools.md).
The temperature record, the defrost view and the refrigerant log are in the [guide for records](records.md).
The thermal load of a motor, its starts and the vibration trend are in the [guide for the condition of motors](motor-condition.md).

Values can come from your own code, or from equipment over Modbus and BACnet: see [Live data](live-data.md).

## Gauges and lamps

```xml
<ui:UiRadialGauge Label="Discharge temp." Unit="°C" Maximum="150" Setpoint="90" Value="{Binding Discharge}">
  <ui:UiRadialGauge.Ranges>
    <ui:InstrumentRange To="105" Tone="Success" Name="Normal" />
    <ui:InstrumentRange From="105" Tone="Warning" Name="High" />
  </ui:UiRadialGauge.Ranges>
</ui:UiRadialGauge>
<ui:UiLed Label="Compressor" IsOn="{Binding Running}" OnText="Running" OffText="Stopped" />
```

Every gauge has `Minimum`, `Maximum`, `Unit`, `Format`, `Setpoint` and `Ranges`. `StateText` and `Tone` tell the app which range the value is in.

## Charts and recorders

```csharp
var suction = new TrendSeries("Suction", capacity: 7200);   // keeps the newest 7200 points
Trend.Series.Add(suction);
Trend.Span = TimeSpan.FromMinutes(10);
suction.Add(DateTime.Now, 4.2);                             // on the UI thread, in time order
```

```xml
<ui:UiChartRecorder x:Name="Recorder" Paper="Round" Span="1.0:0:0" Label="Cold room" Unit="°C" Minimum="-30" Maximum="20" />
```

A recorder takes the same `TrendSeries` as a trend chart. A round chart makes one turn per `Span`: a day from midnight, or
`7.0:0:0` for a week from Monday. A strip shows the last `Span`, newest at the top. Set `Minimum` and `Maximum`, as printed paper
has a fixed scale; a pen stops at the edge, and the tooltip still gives the true value. Set `ViewTime`, call `ShowPrevious()` and
`ShowNext()`, or press Page Up and Page Down to look at earlier paper; End returns to the newest. Series hold their points in
memory only, so the app stores the records.

### Zoom and look back

In a trend chart and a timeline, the user zooms with Ctrl and the mouse wheel, drags to look back, and double-clicks to return. The keys are + and −, Page Up and Page Down, Home and End, and 0 to return.
A chart that looks back stays there while new readings come, and says so with a button that shows the newest again. `Zoom`, `ShowPrevious`, `ShowNext`, `ShowLive` and `ResetZoom` do the same from code, and `AllowZoom="False"` turns it off.
The scale fits the time on show.

Give charts that belong together one `ChartTimeView`. They zoom and move as one, the line of the mouse goes through all of them, and their left edges are in line:

```csharp
var view = new ChartTimeView { Span = TimeSpan.FromHours(4) };
Pressures.TimeView = Temperatures.TimeView = Timeline.TimeView = view;    // their own Span and ViewTime do not count then
```

Limits are dashed lines with a name:

```xml
<ui:UiTrendChart Label="Suction pressure" Unit="bar">
  <ui:UiTrendChart.Limits>
    <ui:ChartLimit Name="Low alarm" Value="1.5" />
  </ui:UiTrendChart.Limits>
</ui:UiTrendChart>
```

```csharp
Bars.Items.Add(new BarItem("Compressor 1", 42.5));       // a UiBarChart
```

## Sparklines

```xml
<ui:UiSparkline Label="Suction" Unit="bar" Values="{Binding History}" NormalFrom="2" NormalTo="5" />
<ui:UiSparkline Label="Output by hour" Kind="Columns" Values="42 48 51 47 12 0 38" />
```

`Values` takes any list of numbers, oldest first, or a `TrendSeries`. `null` and `NaN` are gaps. An `ObservableCollection` and a series show new values at once; for another
list, set `Values` again.

- **Line or columns:** a line is for something measured all the time, columns are for amounts per hour or month. Columns start at zero.
- **Scale:** each sparkline fits its own values, so a small change can look large. Set `Minimum` and `Maximum` when people compare several.
- **Normal range:** `NormalFrom` and `NormalTo` draw a band. The mark of the latest value turns red outside it.
- **Marks:** `ShowLast` marks the latest value, and is on. `ShowExtremes` marks the lowest and the highest of a line.

There are no numbers in it, so put the latest value next to it. The tooltip and screen readers give the latest, the lowest and the highest, with `Unit` and `Format`.

In a table, use [`UiSparklineColumn`](table.md#sparklines).

## Compressor envelopes

```xml
<ui:UiCompressorEnvelope Evaporating="{Binding Suction}" Condensing="{Binding Discharge}">
  <ui:UiCompressorEnvelope.Zones>
    <ui:EnvelopeZone Name="Normal" Points="-20,28 0,37 0,57 -20,44">
      <ui:ZoneLimit Name="Speed" Text="30 to 80 Hz" />
    </ui:EnvelopeZone>
    <ui:EnvelopeZone Name="High lift" Tone="Warning" Points="-20,44 0,57 0,70 -20,54">
      <ui:ZoneLimit Name="Speed" Text="45 to 60 Hz" />
      <ui:ZoneLimit Name="Run time" Text="max 60 min" />
    </ui:EnvelopeZone>
  </ui:UiCompressorEnvelope.Zones>
</ui:UiCompressorEnvelope>
```

The envelopes a maker publishes can be in the code of an app. `CompressorEnvelope` has the models, refrigerants, supply, source and note, and makes the zones when they are needed:

```csharp
var published = new CompressorEnvelope(["C-10", "C-12"], ["R410A"], "400 V", "Acme guide 5, page 32", "",
    () => [new EnvelopeZone { Name = "Normal", Points = [new(-20, 28), new(0, 37), new(0, 57), new(-20, 44)] }]);
Envelope.ShowZones(published.CreateZones());
```

Points are evaporating, then condensing temperature. Convert pressures to temperatures for your refrigerant first. Where zones
overlap, the later one counts. `CurrentZone`, `IsOutside` and `CurrentZoneChanged` tell the app where the compressor runs;
set both temperatures with `SetOperatingPoint` so that no zone in between is reported. Take
the zones and limits from the compressor's data sheet. The control shows limits; it does not check speed or run time, and it does
not protect the compressor.

## More charts

```xml
<ui:UiHeatMap x:Name="Map" Label="Cold room" Unit="°C" Format="0.0" Colors="Diverging" Minimum="-24" Maximum="-12" />
<ui:UiStateTimeline x:Name="Timeline" Span="8:0:0" />
<ui:UiXYChart x:Name="Pump" Label="Head" Unit="m" XLabel="Flow" XUnit="m³/h" Mark="33,13" />
```

```csharp
Map.Values = new[,] { { -19.5, -18.2 }, { -20.1, double.NaN } };   // rows, then columns. NaN has no signal
var motor = new StateTrack("Compressor");
Timeline.Tracks.Add(motor);
motor.Add(DateTime.Now, "On");                                     // on the UI thread, in time order
var hours = motor.TimeIn("On", from, to);
Pump.Series.Add(new XYSeries("50 Hz", [new(0, 32), new(20, 29.7), new(40, 22.7), new(60, 11.1)]));
```

- In a heat map, `Diverging` has its neutral color in the middle between `Minimum` and `Maximum`. Put the wanted value there.
- A timeline knows nothing about the time after the last `Add`. Add the state again now and then, even when it is the same. Add `null` when the connection is lost, and that time stays empty.
- `States` tells the timeline how to show each state: its color, and with `IsIdle` a thin line. A fault that is too short to see still gets a line of its own.
- An X-Y chart draws straight lines between the points it gets, and invents nothing between them. It can have [logarithmic scales](panel-instruments.md#logarithmic-scales).

## Oscilloscope

```csharp
var current = new ScopeChannel("Current", samplesPerSecond: 100_000) { Unit = "A", PerDivision = 5 };
Scope.Channels.Add(current);
Scope.TimePerDivision = 0.005;                                     // seconds. The screen is ten divisions wide and eight high
current.Add(samples);                                              // on the UI thread, a block at a time
```

| To | Do |
|---|---|
| Move a cursor or the trigger level | Drag it. Or press A or B, then the left and right arrows |
| Change the time per division | Ctrl+wheel, or + and - |
| Stop and go on | Space |

`TriggerMode` is `Auto`, `Normal` or `Single`, as on a real one. Channels may have different sample rates, but their first samples have to be from the same moment. A channel keeps a million samples
unless you give it another `capacity`, and a trigger is looked for in the samples since the last drawing. The scope needs whatever measures the signal: a value read over Modbus a few times a second belongs in a trend chart.

## Operator controls

```xml
<ui:UiFaceplate Label="Cold room 1" Unit="°C" Minimum="-30" Maximum="10" Step="0.5"
                Measured="{Binding Room}" Setpoint="{Binding Wanted}" Output="{Binding Valve}" Mode="{Binding Mode}" />
<ui:UiSetpointScale Label="Suction" Unit="bar" Maximum="10" Step="0.1" Value="{Binding Suction}" Setpoint="{Binding SuctionWanted}" LowLimit="1.5" HighLimit="6" />
<ui:UiSelectorSwitch x:Name="Fan" Label="Fan" Position="{Binding FanAsked}" ConfirmedPosition="{Binding FanReported}" />
<ui:UiPushButton TextOnButton="Start" IsOn="{Binding StartAsked}" IsConfirmed="{Binding Runs}" />
```

```csharp
foreach (var name in new[] { "Hand", "Off", "Auto" }) Fan.Positions.Add(name);
```

- A drag of the setpoint gives your app one new value, when the mouse is let go. Escape gives none, and a click beside the mark does nothing. The setpoint stays between the limits.
- With the keyboard, S, L and H choose the setpoint, the low and the high limit, and the arrows change it.
- `Position` and `IsOn` are what the operator asks for. `ConfirmedPosition` and `IsConfirmed` are what the machine reports. While they differ, the control says Waiting, and after `ResponseTime`, 3 seconds
  to begin with, that the machine did something else. Leave them out when the machine reports nothing.
- The lamp of a button shows what the machine reports, and what was asked only when it reports nothing.
- A `Momentary` button is let go when it loses the focus, is disabled or disappears. But when the program or the connection stops, nothing reaches the machine any more. So the controller itself has to stop a jog when
  no new message comes.
- The faceplate does no control. When someone changes to Manual, the controller should start from the output it has.

> **Never use a control on a screen for an emergency stop or any other safety function.** Those need their own hardware.

## Refrigeration cycle

```xml
<ui:UiPressureEnthalpyDiagram x:Name="Diagram" Refrigerant="R744" />
```

```csharp
var r = Refrigerant.Get("R134a");
Diagram.Refrigerant = r;
Diagram.Cycle = new RefrigerationCycle(r, evaporatingPressure: 2.0, condensingPressure: 10.2, suctionTemperature: -2, liquidTemperature: 35, dischargeTemperature: 68);
var cop = Diagram.Cycle.Cop;                                       // also Superheat, Subcooling and IsentropicEfficiency
var wanted = r.DewPressure(-10);
```

- Pressures are **absolute**, in bar. Most sensors and gauges show the pressure above that of the air: add 1.013.
- There is data for R744, R717, R290, R600a, R134a, R1234yf, R1234ze, R32, R404A, R407C, R410A, R507A, R448A, R449A, R452A, R454C, R455A and R513A.
- `Units="UnitedStates"` shows psia, °F and Btu/lb. What you give the diagram stays in bar, °C and kJ/kg.
- Enthalpy is 200 kJ/kg and entropy 1 kJ/(kg·K) for boiling liquid at 0 °C. Tables with another start have other numbers, but the same differences.
- Without a discharge temperature the compression has no losses. The COP is that of the refrigerant, without motor, fans and pumps.
- `IsValid` is false when the numbers make no cycle, and then none is drawn.

The numbers come from tables that `tools/Refrigerants/make.py` calculates with [CoolProp](https://github.com/CoolProp/CoolProp) 8.1.0 (MIT license). Away from the critical point the tests allow a difference
from CoolProp of 0.3 K, and in enthalpy 0.4 % of the heat of evaporation at 0 °C. Within a quarter of the critical pressure it is 1 K and 1.5 %, and the very top of the dome is an estimate, for the blends from about 0.86 to
0.92 of the critical pressure. For blends, CoolProp itself is an approximation. Use the maker's data for the design of pressure equipment.

## Radio receivers

A `SpectrumBand` has what the parts of a receiver screen share: the range in view, the tuned frequency, the filter and the measurements. Give the same one to all of them, and they
stay in step. The library draws and tunes; it does not talk to a radio, and calculates no spectrum from samples.

```xml
<Grid DataContext="{Binding Band}">
  <Grid.RowDefinitions><RowDefinition Height="Auto" /><RowDefinition /><RowDefinition /></Grid.RowDefinitions>
  <StackPanel Orientation="Horizontal">
    <ui:UiFrequencyReadout Value="{Binding Frequency}" Maximum="30000000" />
    <ui:UiKnob Value="{Binding Frequency}" Maximum="30000000" SmallChange="100" ChangePerTurn="10000" />
    <ui:UiSignalMeter x:Name="Meter" />
  </StackPanel>
  <ui:UiSpectrum Grid.Row="1" Band="{Binding}" Averaging="8" HoldPeak="True" Minimum="-130" Maximum="-30" />
  <ui:UiWaterfall Grid.Row="2" Band="{Binding}" Colors="Heat" Minimum="-125" Maximum="-50" />
</Grid>
```

```csharp
var band = new SpectrumBand { Center = 7_100_000, Span = 192_000, MaximumSpan = 192_000, Frequency = 7_074_000, Step = 100 };
band.SetFilter(200, 3000);                                  // from the tuned frequency, in Hz: the upper sideband
band.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(band.Frequency)) radio.Tune(band.Frequency); };
band.Add(new SpectrumSweep(low, high, levels));             // on the UI thread, levels in dBm from low to high
```

| To | Do |
|---|---|
| Tune | Click, drag the filter, turn the wheel, or press the left and right arrows. Page Up and Page Down go ten steps |
| Change the filter | Drag one of its edges |
| Move the range in view | Drag anywhere else. Home brings the tuned frequency to the middle |
| Zoom | Ctrl+wheel, or + and - |
| Change one digit | Turn the wheel over it. Or click it, then press the up and down arrows or type a number |

- Where several levels fall on one point of the screen, the strongest is shown, so that a narrow signal never disappears.
- `Averaging` averages the power over that many sweeps. Averaged decibels would show noise too low.
- `Minimum` and `Maximum` set the brightness of a waterfall. Put the minimum a little below the noise.
- `Heat`, `Ocean` and `Gray` get steadily brighter with the level. `Rainbow` is what many receivers have, but it shows steps that are not in the signal, and color-blind people
  cannot tell some of its colors apart.
- A waterfall keeps `History` sweeps, 2000 to begin with, to draw them again after a zoom. Each level takes 4 bytes, so 8192 levels take 64 MB.
- `UiSignalMeter` takes dBm. S9 is -73 dBm below 30 MHz and -93 above: set `S9Level`. The meter is as right as the levels you give it.
- `UiKnob` without `ChangePerTurn` has a start and an end, like that of a volume.

The theme `Spectrum` is made for such screens: see [Themes](themes.md#spectrum).

## Alarms

```csharp
var pressure = new AlarmItem("High discharge pressure");    // or AlarmSeverity.Warning
Panel.Alarms.Add(pressure);
pressure.IsActive = true;                                   // from your data
Panel.Acknowledged += (_, e) => Log(e.Alarms);              // logging, or a message to the controller
```

An alarm is `New` until someone clicks its tile or **Acknowledge all**, then `Acknowledged` until its condition ends. One that
ends first stays as `Cleared` until acknowledged, so that nobody misses it. If the condition returns, it is `New` again.
Acknowledging changes the panel only. The panel makes no sound and implements no annunciator standard.

An alarm can also watch a value:

```csharp
var hot = new AlarmItem("Room too warm")
{
    Limit = -15, Deadband = 1, Unit = "°C",                 // raised above -15, and clears at -16. IsLowLimit turns it round
    RaiseDelay = TimeSpan.FromMinutes(10),                  // a door that is open for a moment raises nothing
};
hot.Value = -14.2;                                          // from your data. The tile shows it
```

- The deadband keeps a value that wavers at the limit from raising the alarm again and again.
- `Condition` is for an alarm without a limit: the delays count for it. `IsActive` acts at once.
- The delays run in the app. When it is not running, no alarm is raised, so what matters belongs in the controller.

With `AllowShelve="True"` the user can put an alarm aside for some time, in the right-click menu of its tile, such as while the cause is being repaired. `ShelveTimes` has the times to choose from, and `Shelve` does it from code.
A shelved alarm asks for nothing, and its tile says until when. The history goes on, and `Occurred` tells who shelved it. When the time is over and the alarm is still active, it asks to be acknowledged as before.

```csharp
var log = new AlarmLog(capacity: 5000);                     // keep one for as long as the app runs
log.Watch(Panel.Alarms);
History.Records = log.Records;                              // a UiAlarmHistory
Panel.Operator = "J. Doe";                                  // recorded with each acknowledgement, not checked
log.RecordChanged += (_, e) => Store(e.Record);             // the log is in memory only
```

Each occurrence gets its own row. The columns for the value and the limit come with the first alarm that has them. When the log is full, the oldest closed record goes first. To show stored history, set `Records`
to your own list of `AlarmRecord`. The history is not tamper-proof, so it is no audit trail by itself.

What the history says about the alarms themselves is in the [guide for alarm analysis](alarm-analysis.md).

## Good to know

- `double.NaN` means no signal: gauges say so, and trends leave a gap. A value off the scale is reported as over or under range.
- States always come with words, and lamps are hollow when off, so color is never the only sign. Name your ranges.
- A lamp whose state nobody knows gets `HasSignal="False"`, and says so.
- On a chart, move the mouse or press the left and right arrow keys to read values.
- All lines of a chart share one axis. Put values with different units in separate charts.
- Instruments paint the `Surface` color behind themselves. Set `Background` to match when placing them elsewhere.
- They display values and nothing more, apart from the operator controls and those that tune a receiver. Alarms, trips and interlocks belong in the controller, not in this library.
