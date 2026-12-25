# UILibrary.Wpf.Instruments

Made from the code by `tools/ApiDocs`; do not edit. [All documentation](../README.md)

| Type | About |
|---|---|
| [`AlarmEventArgs`](#alarmeventargs) |  |
| [`AlarmEventKind`](#alarmeventkind) |  |
| [`AlarmItem`](#alarmitem) | One alarm of a `UiAlarmPanel`. |
| [`AlarmLog`](#alarmlog) | Writes down every occurrence of the alarms it watches, newest first. |
| [`AlarmRecord`](#alarmrecord) | One occurrence of an alarm. |
| [`AlarmRecordEventArgs`](#alarmrecordeventargs) |  |
| [`AlarmSeverity`](#alarmseverity) |  |
| [`AlarmState`](#alarmstate) |  |
| [`AlarmsAcknowledgedEventArgs`](#alarmsacknowledgedeventargs) |  |
| [`BarItem`](#baritem) | A named value of a `UiBarChart`. |
| [`ChartLimit`](#chartlimit) | A dashed line across a chart, such as an alarm limit, with its name and number. |
| [`ColorScale`](#colorscale) | The colors for values from low to high, in a `UiWaterfall` or a `UiHeatMap`. |
| [`CompressorEnvelope`](#compressorenvelope) | A published operating envelope: which compressors, refrigerants and supply it is for, and its zones. |
| [`ControllerMode`](#controllermode) |  |
| [`CyclePoint`](#cyclepoint) | A corner of a `RefrigerationCycle`. |
| [`EnvelopeZone`](#envelopezone) | An area of a compressor's operating envelope. |
| [`InstrumentRange`](#instrumentrange) | A named part of a gauge's scale, such as "High" from 80 to 100. |
| [`LedShape`](#ledshape) |  |
| [`PushButtonAction`](#pushbuttonaction) |  |
| [`RecorderPaper`](#recorderpaper) |  |
| [`Refrigerant`](#refrigerant) | The properties of a refrigerant, from tables. |
| [`RefrigerationCycle`](#refrigerationcycle) | A simple refrigeration cycle with one compressor stage, from what a controller measures: evaporator, compressor, condenser or gas cooler, valve. |
| [`RequestState`](#requeststate) | What the machine says about a request. |
| [`ScopeChannel`](#scopechannel) | One input of a `UiScope`. |
| [`ScopeState`](#scopestate) |  |
| [`SparklineKind`](#sparklinekind) |  |
| [`SpectrumBand`](#spectrumband) | What a receiver screen shares: the range in view, the tuned frequency, the filter and the sweeps. |
| [`SpectrumMarker`](#spectrummarker) | A named frequency on a spectrum, such as a station. |
| [`SpectrumSweep`](#spectrumsweep) | The levels of one measurement over a range of frequencies. |
| [`StateTrack`](#statetrack) | The states of one motor or valve over time, for a `UiStateTimeline`. |
| [`TimelineState`](#timelinestate) | How a `UiStateTimeline` shows a state. |
| [`TreemapItem`](#treemapitem) | A part of a `UiTreemap`. |
| [`TrendPoint`](#trendpoint) | A reading. |
| [`TrendSeries`](#trendseries) | A named line of a `UiTrendChart`. |
| [`TriggerMode`](#triggermode) |  |
| [`TriggerSlope`](#triggerslope) |  |
| [`UiAlarmHistory`](#uialarmhistory) | Table of alarm records: when each was raised, acknowledged and cleared. |
| [`UiAlarmPanel`](#uialarmpanel) | Alarm tiles in fixed places. |
| [`UiBarChart`](#uibarchart) | Compares one measure across items, as columns from zero. |
| [`UiBulletGraph`](#uibulletgraph) | A bar for the value on shaded ranges, such as poor, fair and good, with a line across at the target. |
| [`UiChart`](#uichart) | Base of the charts: one value axis, limits, and a tooltip that follows the mouse or the arrow keys. |
| [`UiChartRecorder`](#uichartrecorder) | Paper chart recorder with up to four pens that share one scale. |
| [`UiCompressorEnvelope`](#uicompressorenvelope) | Compressor operating envelope: condensing over evaporating temperature, with up to 15 zones that each have their own limitations, and the operating point. |
| [`UiFaceplate`](#uifaceplate) | Front of one control loop: measured value with setpoint, output, and Auto or Manual. |
| [`UiFrequencyReadout`](#uifrequencyreadout) | A frequency in Hz as large digits. |
| [`UiGauge`](#uigauge) | Base of the instruments that show one value on a scale. |
| [`UiHeatMap`](#uiheatmap) | A grid of values as colors, with the numbers in the fields when there is room, such as the temperatures at the shelves of a cold room. |
| [`UiInstrument`](#uiinstrument) | Base of the gauges, indicators and charts. |
| [`UiKnob`](#uiknob) | A round knob that is turned by dragging, with the wheel or with the arrow keys, in steps of `RangeBase.SmallChange`. |
| [`UiLed`](#uiled) | Single status lamp with a label. |
| [`UiLedBar`](#uiledbar) | Row of lamps that light up to the value. |
| [`UiLinearGauge`](#uilineargauge) | Bar on a straight scale. |
| [`UiOperatorControl`](#uioperatorcontrol) | Base of the switches and buttons that ask a machine for something, and check that it did it. |
| [`UiPieChart`](#uipiechart) | Parts of a whole, as slices of a pie or a ring, with their names and shares beside it. |
| [`UiPressureEnthalpyDiagram`](#uipressureenthalpydiagram) | The pressure-enthalpy diagram of a refrigerant, with a refrigeration cycle on it. |
| [`UiPushButton`](#uipushbutton) | A round push button with a lamp. |
| [`UiRadialGauge`](#uiradialgauge) | Dial over three quarters of a circle, with ranges, ticks and an optional setpoint. |
| [`UiReadout`](#uireadout) | One large number with its unit and state. |
| [`UiScope`](#uiscope) | Oscilloscope for up to four fast signals: ten divisions wide and eight high, with a trigger and two cursors. |
| [`UiSelectorSwitch`](#uiselectorswitch) | A turning switch with two to five positions, such as Hand, Off and Auto. |
| [`UiSetpointScale`](#uisetpointscale) | A straight gauge on which the setpoint and two limits can be dragged. |
| [`UiSignalMeter`](#uisignalmeter) | A needle meter for the strength of a received signal in dBm. |
| [`UiSparkline`](#uisparkline) | A small chart without axes, for a table row or beside a number. |
| [`UiSpectrum`](#uispectrum) | Live spectrum of a receiver: the level at each frequency, with an average, held peaks, markers and the filter. |
| [`UiSpectrumBase`](#uispectrumbase) | Base of the spectrum and the waterfall: frequencies from left to right, the filter at the tuned frequency, and tuning with mouse and keys. |
| [`UiStateTimeline`](#uistatetimeline) | When each motor or valve was in which state, as bars over time, one line for each. |
| [`UiStraightGauge`](#uistraightgauge) | Base of the straight instruments: label, value and state around a horizontal or vertical scale. |
| [`UiTankGauge`](#uitankgauge) | Vessel filled to the value, for levels. |
| [`UiTreemap`](#uitreemap) | Parts of a whole as rectangles, for more of them than a pie can show, and for parts within parts, such as the cost of the devices in each panel. |
| [`UiTrendChart`](#uitrendchart) | Lines over time, for live or recorded values that share one unit. |
| [`UiWaterfall`](#uiwaterfall) | The sweeps of a receiver as lines of color, the newest at the top. |
| [`UiXYChart`](#uixychart) | One value against another, such as the head of a pump over its flow, with the point where it works now. |
| [`XYSeries`](#xyseries) | A curve or a group of points of a `UiXYChart`, in the order given. |
| [`XYStyle`](#xystyle) |  |
| [`ZoneLimit`](#zonelimit) | One limitation inside a zone, such as "Speed", "30 to 60 Hz". |

## AlarmEventArgs

`sealed class AlarmEventArgs : EventArgs`

| Constructor | About |
|---|---|
| `AlarmEventArgs(AlarmEventKind kind, DateTime time, string? by = null)` |  |

| Property | Type | About |
|---|---|---|
| `By` | `string?` | Who acknowledged it, if known. |
| `Kind` | `AlarmEventKind` |  |
| `Time` | `DateTime` |  |


## AlarmEventKind

`enum AlarmEventKind`

| Value | About |
|---|---|
| `Raised` |  |
| `Acknowledged` |  |
| `Cleared` |  |


## AlarmItem

`sealed class AlarmItem`

One alarm of a `UiAlarmPanel`. The app sets `AlarmItem.IsActive` from its data, on the UI thread.

| Constructor | About |
|---|---|
| `AlarmItem(string name, AlarmSeverity severity = Alarm, TimeProvider? clock = null)` |  |

| Property | Type | About |
|---|---|---|
| `AcknowledgedAt` | `DateTime?` | When and by whom it was acknowledged, since it was last raised. |
| `AcknowledgedBy` | `string?` |  |
| `ClearedAt` | `DateTime?` | When it ended, since it was last raised. |
| `Count` | `int` | Times it became active since it was last acknowledged. |
| `Description` | `string` | Everything in words, for screen readers. |
| `Detail` | `string` | When it was raised, and how often: "10:57:40 PM, 3 times". |
| `IsActive` | `bool` | Whether the alarm's condition is present now. |
| `Name` | `string` |  |
| `NeedsAcknowledge` | `bool` |  |
| `RaisedAt` | `DateTime?` | Local time the alarm last became active. |
| `Severity` | `AlarmSeverity` |  |
| `State` | `AlarmState` |  |
| `StateText` | `string` |  |

| Method | About |
|---|---|
| `bool Acknowledge(string? by = null)` | Marks the alarm as seen. False when there was nothing to acknowledge. Does not touch the cause. |

| Event | About |
|---|---|
| `Occurred` | Raised for each step, for logs. `AlarmItem.PropertyChanged` only says that something changed. |
| `PropertyChanged` |  |


## AlarmLog

`sealed class AlarmLog`

Writes down every occurrence of the alarms it watches, newest first. In memory only: use `AlarmLog.RecordChanged` to store them. Keep one log for as long as the app runs, and use it on the UI thread.

| Constructor | About |
|---|---|
| `AlarmLog(int capacity = 1000)` |  |

| Property | Type | About |
|---|---|---|
| `Capacity` | `int` | When full, the oldest closed record goes first. |
| `Records` | `ReadOnlyObservableCollection<AlarmRecord>` |  |

| Method | About |
|---|---|
| `void Unwatch(AlarmItem alarm)` | Stops recording. Records it has stay as they are. |
| `void Watch(params IEnumerable<AlarmItem> alarms)` | Starts recording. An alarm that is already up is recorded with the time it was raised. |

| Event | About |
|---|---|
| `RecordChanged` | A record was added, acknowledged or cleared. |


## AlarmRecord

`sealed class AlarmRecord`

One occurrence of an alarm. Create one yourself to show stored history.

| Constructor | About |
|---|---|
| `AlarmRecord(string name, AlarmSeverity severity, DateTime raisedAt)` | One occurrence of an alarm. Create one yourself to show stored history. |

| Property | Type | About |
|---|---|---|
| `AcknowledgedAt` | `DateTime?` |  |
| `AcknowledgedBy` | `string?` |  |
| `ClearedAt` | `DateTime?` |  |
| `Duration` | `TimeSpan?` | From raised to cleared. Null while active. |
| `DurationText` | `string` |  |
| `IsClosed` | `bool` | Cleared and acknowledged: nothing more will happen to it. |
| `Name` | `string` |  |
| `RaisedAt` | `DateTime` |  |
| `Severity` | `AlarmSeverity` |  |
| `StateText` | `string` | The words the alarm panel uses, and "Closed". |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## AlarmRecordEventArgs

`sealed class AlarmRecordEventArgs : EventArgs`

| Constructor | About |
|---|---|
| `AlarmRecordEventArgs(AlarmRecord record)` |  |

| Property | Type | About |
|---|---|---|
| `Record` | `AlarmRecord` |  |


## AlarmSeverity

`enum AlarmSeverity`

| Value | About |
|---|---|
| `Warning` |  |
| `Alarm` |  |


## AlarmState

`enum AlarmState`

| Value | About |
|---|---|
| `Normal` | Not active, nothing to acknowledge. |
| `New` | Active and not acknowledged. |
| `Acknowledged` | Active and acknowledged. |
| `Cleared` | No longer active, but nobody acknowledged it. Stays until someone does. |


## AlarmsAcknowledgedEventArgs

`sealed class AlarmsAcknowledgedEventArgs : EventArgs`

| Constructor | About |
|---|---|
| `AlarmsAcknowledgedEventArgs(IReadOnlyList<AlarmItem> alarms)` |  |

| Property | Type | About |
|---|---|---|
| `Alarms` | `IReadOnlyList<AlarmItem>` |  |


## BarItem

`sealed class BarItem`

A named value of a `UiBarChart`. `Double.NaN` means no signal.

| Constructor | About |
|---|---|
| `BarItem(string name, double value = NaN)` | A named value of a `UiBarChart`. `Double.NaN` means no signal. |

| Property | Type | About |
|---|---|---|
| `Name` | `string` |  |
| `Value` | `double` |  |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## ChartLimit

`class ChartLimit : Freezable`

A dashed line across a chart, such as an alarm limit, with its name and number.

| Property | Type | About |
|---|---|---|
| `Name` | `string` |  |
| `Value` | `double` | Default: `NaN`. |


## ColorScale

`enum ColorScale`

The colors for values from low to high, in a `UiWaterfall` or a `UiHeatMap`. Heat, Ocean and Gray get steadily brighter.

| Value | About |
|---|---|
| `Heat` | Black, violet, orange and white. |
| `Ocean` | Black, blue, turquoise and white. |
| `Gray` |  |
| `Rainbow` | Black, blue, green, yellow and red, as on many receivers. It shows steps that are not in the values, and some of them look alike to color-blind people. |
| `Diverging` | Blue, white and red, for values below and above a middle, such as a wanted temperature. |


## CompressorEnvelope

`sealed class CompressorEnvelope`

A published operating envelope: which compressors, refrigerants and supply it is for, and its zones.

| Constructor | About |
|---|---|
| `CompressorEnvelope(IReadOnlyList<string> models, IReadOnlyList<string> refrigerants, string supply, string source, string note, Func<IReadOnlyList<EnvelopeZone>> zones)` | `source`: Document number and page. `zones`: Makes new zones each time. |

| Property | Type | About |
|---|---|---|
| `Models` | `IReadOnlyList<string>` |  |
| `Name` | `string` | For a list to choose from. |
| `Note` | `string` |  |
| `Refrigerants` | `IReadOnlyList<string>` |  |
| `Source` | `string` | Document number and page. |
| `Supply` | `string` | The supply voltages the chart is for. |

| Method | About |
|---|---|
| `IReadOnlyList<EnvelopeZone> CreateZones()` | New zones each time, for `UiCompressorEnvelope.ShowZones`. |


## ControllerMode

`enum ControllerMode`

| Value | About |
|---|---|
| `Manual` | The operator sets the output. |
| `Auto` | The controller sets the output, to bring the measured value to the setpoint. |


## CyclePoint

`record struct CyclePoint`

A corner of a `RefrigerationCycle`. The pressure is absolute, in bar.

| Constructor | About |
|---|---|
| `CyclePoint(string Name, double Enthalpy, double Pressure)` | A corner of a `RefrigerationCycle`. The pressure is absolute, in bar. |

| Property | Type | About |
|---|---|---|
| `Enthalpy` | `double` |  |
| `Name` | `string` |  |
| `Pressure` | `double` |  |


## EnvelopeZone

`sealed class EnvelopeZone`

An area of a compressor's operating envelope. To change a zone that is shown, put a new one in its place.

| Property | Type | About |
|---|---|---|
| `Limits` | `Collection<ZoneLimit>` |  |
| `Name` | `string` |  |
| `Number` | `string` | The manufacturer's own number, such as "1.4". Empty, the default, uses the place in the list. |
| `Points` | `PointCollection` | The corners in order: evaporating temperature, condensing temperature. |
| `Tone` | `Tone` | Success for normal operation, Warning for restricted, Danger for short times only or not allowed. |

| Method | About |
|---|---|
| `bool Contains(double evaporating, double condensing)` | True inside and on the edge. |


## InstrumentRange

`class InstrumentRange : Freezable`

A named part of a gauge's scale, such as "High" from 80 to 100. A value on the border belongs to the upper range.

| Property | Type | About |
|---|---|---|
| `From` | `double` | Leave out for "from the start of the scale". Default: `-Infinity`. |
| `Name` | `string` | Shown with the value, so that color is not the only sign. |
| `To` | `double` | Leave out for "to the end of the scale". Default: `Infinity`. |
| `Tone` | `Tone` | Default: `Neutral`. |


## LedShape

`enum LedShape`

| Value | About |
|---|---|
| `Round` |  |
| `Square` |  |


## PushButtonAction

`enum PushButtonAction`

| Value | About |
|---|---|
| `Momentary` | On only while it is held, such as Start or Jog. |
| `Maintained` | One push for on, the next for off. |


## RecorderPaper

`enum RecorderPaper`

| Value | About |
|---|---|
| `Strip` | A strip that feeds down, away from the pens. The newest reading is at the top. |
| `Round` | A round chart, one `UiChartRecorder.Span` per turn, clockwise from the top. |


## Refrigerant

`sealed class Refrigerant`

The properties of a refrigerant, from tables. Pressures are absolute, in bar; temperatures in °C; enthalpy in kJ/kg and entropy in kJ/(kg·K), 200 and 1 for saturated liquid at 0 °C. Outside the tables the answer is NaN. Good for showing and checking, not for the design of pressure equipment.

| Property | Type | About |
|---|---|---|
| `All` (static) | `IReadOnlyList<Refrigerant>` | All that are built in. |
| `CriticalPressure` | `double` |  |
| `CriticalTemperature` | `double` |  |
| `HighestPressure` | `double` |  |
| `LowestPressure` | `double` |  |
| `Name` | `string` |  |

| Method | About |
|---|---|
| `double BubblePressure(double temperature)` |  |
| `double BubbleTemperature(double pressure)` | Where the first vapor bubble forms. For a blend this is below the `Refrigerant.DewTemperature`. NaN above the critical pressure. |
| `double DewPressure(double temperature)` |  |
| `double DewTemperature(double pressure)` | Where the last liquid is gone. |
| `double EnthalpyAtEntropy(double pressure, double entropy)` | The enthalpy at a pressure and an entropy, such as after a compression without losses. |
| `double Entropy(double pressure, double enthalpy)` |  |
| `Refrigerant Get(string name)` (static) |  |
| `double LiquidEnthalpy(double pressure, double temperature)` | Enthalpy of liquid. A temperature above the bubble point gives that of the bubble point. Above the critical pressure it is the same as `Refrigerant.VaporEnthalpy`. |
| `double Quality(double pressure, double enthalpy)` | The share of vapor, from 0 to 1. NaN when it is not wet. |
| `double Temperature(double pressure, double enthalpy)` |  |
| `double VaporEnthalpy(double pressure, double temperature)` | Enthalpy of vapor. A temperature below the dew point gives that of the dew point, so that a sensor that is a little wrong makes no liquid. |


## RefrigerationCycle

`sealed class RefrigerationCycle`

A simple refrigeration cycle with one compressor stage, from what a controller measures: evaporator, compressor, condenser or gas cooler, valve.

| Constructor | About |
|---|---|
| `RefrigerationCycle(Refrigerant refrigerant, double evaporatingPressure, double condensingPressure, double suctionTemperature, double liquidTemperature, double? dischargeTemperature = null)` | `refrigerant`: What is in it. `evaporatingPressure`: Absolute, in bar. Add 1.013 to that of a gauge. `condensingPressure`: Absolute, in bar. That of the gas cooler when it is above the critical pressure. `suctionTemperature`: Before the compressor. `liquidTemperature`: Before the valve. `dischargeTemperature`: After the compressor. Left out, the compression has no losses. |

| Property | Type | About |
|---|---|---|
| `Compression` | `double` | What the compressor gives to a kilogram, in kJ. |
| `Cooling` | `double` | What a kilogram takes up in the evaporator and the suction line, in kJ. |
| `Cop` | `double` | Cooling for each unit of compression, without motor losses, fans and pumps. |
| `IsValid` | `bool` | False when a pressure or a temperature is missing or outside the table, or when they do not fit together. |
| `IsentropicEfficiency` | `double` | The compression without losses as a share of the real one. Above 1 cannot be, unless the compressor is cooled or a sensor is wrong. |
| `Points` | `IReadOnlyList<CyclePoint>` |  |
| `Refrigerant` | `Refrigerant` |  |
| `Subcooling` | `double` | In kelvin. NaN above the critical pressure. |
| `Superheat` | `double` | In kelvin. Below 0 means that liquid may reach the compressor, or that a sensor is wrong. |


## RequestState

`enum RequestState`

What the machine says about a request.

| Value | About |
|---|---|
| `NotChecked` | The control does not know what the machine does. |
| `Waiting` | Asked, and still within the `UiOperatorControl.ResponseTime`. |
| `Confirmed` |  |
| `Failed` | The machine does something else than what was asked. |


## ScopeChannel

`sealed class ScopeChannel`

One input of a `UiScope`. It keeps the newest samples. All channels of a scope start at the same moment. Use it on the UI thread.

| Constructor | About |
|---|---|
| `ScopeChannel(string name, double samplesPerSecond, int capacity = 1000000)` | `capacity`: How many samples are kept. The scope needs those of at least two screens. |

| Property | Type | About |
|---|---|---|
| `Count` | `long` | All samples since the start, also those that are no longer kept. |
| `IsShown` | `bool` |  |
| `Name` | `string` |  |
| `PerDivision` | `double` | What one division of the screen stands for, from bottom to top. |
| `Position` | `double` | Where 0 lies, in divisions above the middle. |
| `SamplesPerSecond` | `double` |  |
| `Unit` | `string` |  |

| Method | About |
|---|---|
| `void Add(ReadOnlySpan<Single> samples)` |  |
| `void Clear()` |  |

| Event | About |
|---|---|
| `Changed` |  |


## ScopeState

`enum ScopeState`

| Value | About |
|---|---|
| `Stopped` |  |
| `Waiting` |  |
| `Triggered` |  |
| `FreeRunning` |  |


## SparklineKind

`enum SparklineKind`

| Value | About |
|---|---|
| `Line` |  |
| `Columns` |  |


## SpectrumBand

`sealed class SpectrumBand`

What a receiver screen shares: the range in view, the tuned frequency, the filter and the sweeps. Give the same one to a `UiSpectrum` and a `UiWaterfall`, and bind a `UiFrequencyReadout` or a `UiKnob` to `SpectrumBand.Frequency`. All frequencies are in Hz. Use it on the UI thread.

| Property | Type | About |
|---|---|---|
| `Center` | `double` | The middle of the range in view. |
| `FilterHigh` | `double` | The upper edge of the filter, from the tuned frequency. |
| `FilterLow` | `double` | The lower edge of the filter, from the tuned frequency. Below 0 for AM and the lower sideband. |
| `Frequency` | `double` | The tuned frequency. The view follows when it leaves the range. |
| `High` | `double` |  |
| `Low` | `double` |  |
| `MaximumFrequency` | `double` |  |
| `MaximumSpan` | `double` | How far one can zoom out, such as the sample rate of the receiver. |
| `MinimumFrequency` | `double` |  |
| `MinimumSpan` | `double` |  |
| `Newest` | `SpectrumSweep?` | The sweep that came last. |
| `Span` | `double` | How wide the range in view is. |
| `Step` | `double` | How far the wheel and the arrow keys tune, and what a click rounds to. |

| Method | About |
|---|---|
| `void Add(SpectrumSweep sweep)` | Shows a new measurement. Several times a second is usual. |
| `void SetFilter(double low, double high)` |  |
| `string Text(double frequency)` (static) | A frequency as receivers show it, such as 7.100.000. |
| `void TuneBy(int steps)` | Tunes up, or down with a number below 0. |
| `void TuneTo(double frequency)` | Tunes to the nearest whole step. |
| `void ZoomBy(double factor, double? around = null)` | Shows a smaller range with a factor above 1. The frequency given stays in its place on the screen. |

| Event | About |
|---|---|
| `PropertyChanged` |  |
| `SweepAdded` | `SpectrumBand.Newest` has it. |


## SpectrumMarker

`class SpectrumMarker : Freezable`

A named frequency on a spectrum, such as a station.

| Property | Type | About |
|---|---|---|
| `Frequency` | `double` | In Hz. Default: `NaN`. |
| `Name` | `string` |  |


## SpectrumSweep

`sealed class SpectrumSweep`

The levels of one measurement over a range of frequencies. They are copied, so the caller can use its array again.

| Constructor | About |
|---|---|
| `SpectrumSweep(double low, double high, ReadOnlySpan<Single> levels, DateTime? time = null)` | `low`: Where the first level begins, in Hz. `high`: Where the last level ends, in Hz. `levels`: In dB or dBm, evenly spread from low to high. `time`: When it was measured. Leave out for now. |

| Property | Type | About |
|---|---|---|
| `High` | `double` |  |
| `Levels` | `ReadOnlySpan<Single>` |  |
| `Low` | `double` |  |
| `Time` | `DateTime` |  |

| Method | About |
|---|---|
| `double LevelAt(double frequency)` | The level at a frequency, or NaN outside the sweep. |


## StateTrack

`sealed class StateTrack`

The states of one motor or valve over time, for a `UiStateTimeline`. It keeps the newest `StateTrack.Capacity` changes. Use it on the UI thread.

| Constructor | About |
|---|---|
| `StateTrack(string name, int capacity = 10000)` |  |

| Property | Type | About |
|---|---|---|
| `Capacity` | `int` |  |
| `Name` | `string` |  |
| `State` | `string?` | The state at `StateTrack.Until`. Null for unknown. |
| `Until` | `DateTime?` | When something was last heard. Nothing is known about later. |

| Method | About |
|---|---|
| `void Add(DateTime time, string? state)` | The state at a time. It lasts until another is added, so add it again now and then to show that it still is. Null when the state is not known. |
| `void Clear()` |  |
| `TimeSpan TimeIn(string state, DateTime from, DateTime to)` | How long it was in a state, such as the running hours of a motor. |
| `int TimesInto(string state, DateTime from, DateTime to)` | How often it went into a state, such as the starts of a motor. |

| Event | About |
|---|---|
| `Changed` |  |


## TimelineState

`class TimelineState : Freezable`

How a `UiStateTimeline` shows a state.

| Property | Type | About |
|---|---|---|
| `IsIdle` | `bool` | True for a thin line in place of a bar, as for a motor that is off. |
| `Name` | `string` | As in `StateTrack.Add`. |
| `Tone` | `Tone` | Default: `Accent`. |


## TreemapItem

`sealed class TreemapItem`

A part of a `UiTreemap`. With parts of its own, its value is their sum.

| Constructor | About |
|---|---|
| `TreemapItem(string name, double value = NaN)` |  |
| `TreemapItem(string name, IEnumerable<TreemapItem> items)` |  |

| Property | Type | About |
|---|---|---|
| `Items` | `ObservableCollection<TreemapItem>` |  |
| `Name` | `string` |  |
| `Value` | `double` | Counts only without parts. Zero, less, and no number take no room. |

| Event | About |
|---|---|
| `Changed` | After a value or a list of parts changed, here or in a part below. |


## TrendPoint

`record struct TrendPoint`

A reading. `Double.NaN` is a gap in the line.

| Constructor | About |
|---|---|
| `TrendPoint(DateTime Time, double Value)` | A reading. `Double.NaN` is a gap in the line. |

| Property | Type | About |
|---|---|---|
| `Time` | `DateTime` |  |
| `Value` | `double` |  |


## TrendSeries

`sealed class TrendSeries`

A named line of a `UiTrendChart`. Keeps the newest `TrendSeries.Capacity` points. Use it on the UI thread.

| Constructor | About |
|---|---|
| `TrendSeries(string name, int capacity = 10000)` |  |

| Property | Type | About |
|---|---|---|
| `Capacity` | `int` |  |
| `ColorSlot` | `int?` | Color slot, 0 to 7. A chart picks a free one, and the series keeps it when others come and go. |
| `Count` | `int` |  |
| `Item` | `TrendPoint` |  |
| `Name` | `string` |  |

| Method | About |
|---|---|
| `void Add(DateTime time, double value)` |  |
| `void AddRange(IEnumerable<TrendPoint> points)` |  |
| `void Clear()` |  |
| `IEnumerator<TrendPoint> GetEnumerator()` |  |

| Event | About |
|---|---|
| `Changed` |  |


## TriggerMode

`enum TriggerMode`

| Value | About |
|---|---|
| `Auto` | Shows the newest samples when no trigger comes for a while. |
| `Normal` | Keeps the last picture until the next trigger. |
| `Single` | Stops after one trigger. Set `UiScope.IsRunning` to wait for another. |


## TriggerSlope

`enum TriggerSlope`

| Value | About |
|---|---|
| `Rising` |  |
| `Falling` |  |


## UiAlarmHistory

`class UiAlarmHistory : UiTable`

Table of alarm records: when each was raised, acknowledged and cleared. Search, filters and sorting work as in any `UiTable`.

| Property | Type | About |
|---|---|---|
| `Records` | `IEnumerable<AlarmRecord>?` | An `AlarmLog`'s records, or stored ones. |


## UiAlarmPanel

`class UiAlarmPanel : Control`

Alarm tiles in fixed places. An alarm flashes until it is acknowledged, by its tile or all at once. For display only: acknowledging resets nothing in the equipment.

| Property | Type | About |
|---|---|---|
| `Alarms` | `ObservableCollection<AlarmItem>` |  |
| `AllowAcknowledgeAll` | `bool` | False hides the button, so that each alarm has to be acknowledged on its own. Default: `True`. |
| `Columns` | `int` | Default: `4`. |
| `Flash` | `double` | Strength of the flashing parts, 0 to 1. One value for the panel, so that its tiles flash together. Default: `1`. |
| `Label` | `string?` | Default: `"Alarms"`. |
| `Operator` | `string?` | Who is at the panel. Recorded with each acknowledgement; the panel does not check it. |
| `Summary` | `string` |  |
| `Unacknowledged` | `int` |  |

| Method | About |
|---|---|
| `void Acknowledge(params IReadOnlyList<AlarmItem> alarms)` |  |
| `void AcknowledgeAll()` |  |

| Event | About |
|---|---|
| `Acknowledged` | Raised after someone acknowledged alarms on this panel, for logging or to pass it on to the controller. |

| Constant or field | About |
|---|---|
| `AcknowledgeAllCommand` | Acknowledges every alarm that needs it. |


## UiBarChart

`class UiBarChart : UiChart`

Compares one measure across items, as columns from zero.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Items` | `ObservableCollection<BarItem>` |  |


## UiBulletGraph

`class UiBulletGraph : UiStraightGauge`

A bar for the value on shaded ranges, such as poor, fair and good, with a line across at the target. It says more in less room than a dial. The target is the `UiGauge.Setpoint`.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |


## UiChart

`abstract class UiChart : UiInstrument`

Base of the charts: one value axis, limits, and a tooltip that follows the mouse or the arrow keys.

| Property | Type | About |
|---|---|---|
| `Format` | `string` | Default: `"0.##"`. |
| `Limits` | `FreezableCollection<ChartLimit>` |  |
| `Maximum` | `double` | Upper end of the axis. NaN, the default, fits it to the data. Default: `NaN`. |
| `Minimum` | `double` | Lower end of the axis. NaN, the default, fits it to the data. Default: `NaN`. |
| `TipBrush` | `Brush?` | Background of the tooltip. Default: `#FFFFFFFF`. |
| `Unit` | `string?` |  |


## UiChartRecorder

`class UiChartRecorder : UiChart`

Paper chart recorder with up to four pens that share one scale.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Paper` | `RecorderPaper` | Default: `Strip`. |
| `PaperBrush` | `Brush?` | Default: `#FFFFFFF0`. |
| `PaperInkBrush` | `Brush?` | Default: `#FF696969`. |
| `PaperLineBrush` | `Brush?` | Default: `#FFD3D3D3`. |
| `Series` | `ObservableCollection<TrendSeries>` | One series per pen. |
| `Span` | `TimeSpan` | Time on the visible strip, or per turn of a round chart. A day by default. Default: `1.00:00:00`. |
| `ViewTime` | `DateTime?` | The time to look back at: the strip's top end, or a time on the round chart to show. Null, the default, follows the newest reading. |

| Method | About |
|---|---|
| `void ShowLive()` | Follows the newest reading. |
| `void ShowNext()` | Shows the paper after this one, and follows the newest reading again when that is it. |
| `void ShowPrevious()` | Shows the paper before this one, down to the oldest reading. |

| Constant or field | About |
|---|---|
| `MaxPens` | Value: `4`. |


## UiCompressorEnvelope

`class UiCompressorEnvelope : UiChart`

Compressor operating envelope: condensing over evaporating temperature, with up to 15 zones that each have their own limitations, and the operating point. It only shows; protecting the compressor is the controller's job.

Zones are told apart by number, as 15 colors could not be. Where zones overlap, the later one counts.

| Property | Type | About |
|---|---|---|
| `Condensing` | `double` | Condensing (saturated discharge) temperature now. NaN, the default, is no signal. Default: `NaN`. |
| `CurrentZone` | `EnvelopeZone?` | The zone the compressor runs in. Null outside the envelope and without a signal; see `UiCompressorEnvelope.IsOutside`. |
| `Description` | `string` |  |
| `Evaporating` | `double` | Evaporating (saturated suction) temperature now. NaN, the default, is no signal. Default: `NaN`. |
| `EvaporatingMaximum` | `double` | Default: `NaN`. |
| `EvaporatingMinimum` | `double` | Ends of the evaporating axis. NaN, the default, fits them to the zones. Minimum and Maximum do the same for condensing. Default: `NaN`. |
| `IsOutside` | `bool` | There is a reading, and it is in no zone. |
| `ShowZoneTable` | `bool` | Lists all zones and their limitations beside the chart, or below it when narrow. Default: `True`. |
| `Zones` | `ObservableCollection<EnvelopeZone>` | Numbered from 1 in this order. |

| Method | About |
|---|---|
| `void SetOperatingPoint(double evaporating, double condensing)` | Sets both temperatures as one step, so that `UiCompressorEnvelope.CurrentZoneChanged` never sees half of a move. |
| `void ShowZones(IEnumerable<EnvelopeZone> zones)` | Puts these zones in place of the ones shown. |

| Event | About |
|---|---|
| `CurrentZoneChanged` |  |

| Constant or field | About |
|---|---|
| `MaxZones` | Value: `15`. |


## UiFaceplate

`class UiFaceplate : Control`

Front of one control loop: measured value with setpoint, output, and Auto or Manual. It shows and asks; the controlling is done elsewhere.

| Property | Type | About |
|---|---|---|
| `DeviationText` | `string` | The measured value less the setpoint, in words. |
| `Format` | `string` | Default: `"0.0"`. |
| `HighLimit` | `double` | Default: `NaN`. |
| `IsReadOnly` | `bool` |  |
| `Label` | `string?` | The name of the loop, such as "Cold room 1". |
| `LowLimit` | `double` | Default: `NaN`. |
| `Maximum` | `double` | Default: `100`. |
| `Measured` | `double` | NaN for no signal. Default: `NaN`. |
| `Minimum` | `double` | Start of the scale of the measured value. Default: `0`. |
| `Mode` | `ControllerMode` | Default: `Auto`. |
| `Output` | `double` | In percent. Only in Manual can it be changed here. Default: `0`. |
| `Setpoint` | `double` | Default: `0`. |
| `Step` | `double` | What a drag of the setpoint rounds to. Default: `1`. |
| `Unit` | `string?` |  |


## UiFrequencyReadout

`class UiFrequencyReadout : RangeBase`

A frequency in Hz as large digits. Each can be changed by itself: with the wheel over it, or after a click with the up and down arrows or a number key.

| Property | Type | About |
|---|---|---|
| `AccentBrush` | `Brush?` | The line below the digit that the keys change. Default: `#FF4682B4`. |
| `SecondaryBrush` | `Brush?` | The unit and the zeros in front. Default: `#FF808080`. |
| `SelectedDigit` | `int` | The digit that the keys change: 0 for 1 Hz, 3 for 1 kHz, 6 for 1 MHz. Default: `3`. |


## UiGauge

`abstract class UiGauge : UiInstrument`

Base of the instruments that show one value on a scale. `Double.NaN` means no signal.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Format` | `string` | .NET number format of the value. Default: `"0.#"`. |
| `HasSignal` | `bool` |  |
| `Maximum` | `double` | Default: `100`. |
| `Minimum` | `double` | Default: `0`. |
| `Ranges` | `FreezableCollection<InstrumentRange>` | Where ranges overlap, the last one counts. |
| `Setpoint` | `double` | The wanted value, marked on the scale. NaN for none. Default: `NaN`. |
| `StateText` | `string` | The range's name, "Over range", "Under range", "No signal", or empty. Default: `"No signal"`. |
| `Tone` | `Tone` | The tone of the range the value is in. Default: `Neutral`. |
| `Unit` | `string?` |  |
| `Value` | `double` | Default: `NaN`. |
| `ValueText` | `string` |  |


## UiHeatMap

`class UiHeatMap : UiChart`

A grid of values as colors, with the numbers in the fields when there is room, such as the temperatures at the shelves of a cold room.

| Property | Type | About |
|---|---|---|
| `Colors` | `ColorScale` | Default: `Heat`. |
| `ColumnNames` | `IReadOnlyList<string>?` |  |
| `Description` | `string` |  |
| `RowNames` | `IReadOnlyList<string>?` |  |
| `ShowNumbers` | `bool` | Writes the numbers into the fields when they fit. Default: `True`. |
| `Values` | `double[]?` | Rows from top to bottom, then columns. NaN is a place without a value. After changing numbers in the same array, call InvalidateVisual. |


## UiInstrument

`abstract class UiInstrument : Control`

Base of the gauges, indicators and charts. They draw themselves, with brushes the theme's style supplies.

| Property | Type | About |
|---|---|---|
| `AccentBrush` | `Brush?` | Default: `#FF4682B4`. |
| `DangerBrush` | `Brush?` | Default: `#FFFF0000`. |
| `Description` | `string` | The reading and its state in words, for screen readers. |
| `Label` | `string?` | What is measured, such as "Suction pressure". Also the name screen readers use. |
| `LineBrush` | `Brush?` | Default: `#FF808080`. |
| `SecondaryBrush` | `Brush?` | Default: `#FF808080`. |
| `SuccessBrush` | `Brush?` | Default: `#FF008000`. |
| `TrackBrush` | `Brush?` | Default: `#FFD3D3D3`. |
| `WarningBrush` | `Brush?` | Default: `#FFFFA500`. |


## UiKnob

`class UiKnob : RangeBase`

A round knob that is turned by dragging, with the wheel or with the arrow keys, in steps of `RangeBase.SmallChange`. It goes from the minimum to the maximum like that of a volume, or with `UiKnob.ChangePerTurn` round and round like that of a tuning dial.

| Property | Type | About |
|---|---|---|
| `AccentBrush` | `Brush?` | Default: `#FF4682B4`. |
| `ChangePerTurn` | `double` | How much one whole turn changes the value, for a knob without a start and an end. 0 for one that has them. Default: `0`. |
| `TrackBrush` | `Brush?` | Default: `#FFD3D3D3`. |


## UiLed

`class UiLed : UiInstrument`

Single status lamp with a label. Off is a hollow lamp, so that on and off differ without color.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `HasSignal` | `bool` | False when nobody knows the state. The lamp is then a dashed ring and says "No signal", whatever `UiLed.IsOn` is. Default: `True`. |
| `IsBlinking` | `bool` | Flashes once a second while on, and draws a ring. When Windows animations are off, there is only the ring. |
| `IsOn` | `bool` |  |
| `LampSize` | `double` | Default: `14`. |
| `OffText` | `string` | Default: `"Off"`. |
| `OnText` | `string` | State shown after the label, such as "Running". Empty shows none. Default: `"On"`. |
| `Shape` | `LedShape` | Default: `Round`. |
| `Tone` | `Tone` | Default: `Success`. |


## UiLedBar

`class UiLedBar : UiStraightGauge`

Row of lamps that light up to the value. Each lamp has the color of its own range.

| Property | Type | About |
|---|---|---|
| `HoldPeak` | `bool` | Keeps the lamp of the highest value lit until `UiLedBar.ResetPeak`. |
| `LitSegments` | `int` | Lamps lit now. Any value above the minimum lights the first. |
| `Peak` | `double` | Default: `NaN`. |
| `Segments` | `int` | Default: `20`. |

| Method | About |
|---|---|
| `void ResetPeak()` |  |


## UiLinearGauge

`class UiLinearGauge : UiStraightGauge`

Bar on a straight scale.


## UiOperatorControl

`abstract class UiOperatorControl : UiInstrument`

Base of the switches and buttons that ask a machine for something, and check that it did it.

| Property | Type | About |
|---|---|---|
| `ResponseTime` | `TimeSpan` | How long the machine may take. Default: `00:00:03`. |
| `State` | `RequestState` | Default: `NotChecked`. |

| Event | About |
|---|---|
| `StateChanged` |  |


## UiPieChart

`class UiPieChart : UiChart`

Parts of a whole, as slices of a pie or a ring, with their names and shares beside it. For more than about six parts, a `UiBarChart` is easier to read.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Hole` | `double` | Part of the radius that is empty, from 0 for a pie to 0.9. A ring such as 0.6 has the total in its middle. Default: `0`. |
| `Items` | `ObservableCollection<BarItem>` | The parts, clockwise from the top. Only values above zero have a slice. |
| `MaximumSlices` | `int` | With more parts than this, the smallest ones become one slice with the name "Other". Default: `8`. |
| `ShowLegend` | `bool` | Has the names and shares beside the pie. Default: `True`. |


## UiPressureEnthalpyDiagram

`class UiPressureEnthalpyDiagram : UiChart`

The pressure-enthalpy diagram of a refrigerant, with a refrigeration cycle on it. Pressures are absolute.

| Property | Type | About |
|---|---|---|
| `Cycle` | `RefrigerationCycle?` | Drawn when it is valid and of the same refrigerant. |
| `Description` | `string` |  |
| `EnthalpyMaximum` | `double` | Default: `NaN`. |
| `EnthalpyMinimum` | `double` | Left end of the axis. NaN, the default, fits it. The ends of the pressure are `UiChart.Minimum` and `UiChart.Maximum`. Default: `NaN`. |
| `Refrigerant` | `Refrigerant?` | Its name in XAML, such as "R744". Null takes that of the cycle. |
| `ShowEntropy` | `bool` | The lines of equal entropy, along which a compression without losses goes. Default: `True`. |


## UiPushButton

`class UiPushButton : UiOperatorControl`

A round push button with a lamp. The lamp shows what the machine reports, not what was pushed. Never use it for an emergency stop.

| Property | Type | About |
|---|---|---|
| `Action` | `PushButtonAction` | Default: `Momentary`. |
| `Description` | `string` |  |
| `IsConfirmed` | `bool?` | What the machine reports: true when it does what this button asks for. Null when it does not say. |
| `IsOn` | `bool` | True while the button asks. Bind it to the command of the machine. |
| `TextOnButton` | `string?` | Short, such as "Start" or "I". |
| `Tone` | `Tone` | The color of the lamp. Default: `Success`. |


## UiRadialGauge

`class UiRadialGauge : UiGauge`

Dial over three quarters of a circle, with ranges, ticks and an optional setpoint.


## UiReadout

`class UiReadout : UiGauge`

One large number with its unit and state.


## UiScope

`class UiScope : UiInstrument`

Oscilloscope for up to four fast signals: ten divisions wide and eight high, with a trigger and two cursors.

| Property | Type | About |
|---|---|---|
| `Channels` | `ObservableCollection<ScopeChannel>` |  |
| `CursorA` | `double` | In seconds from the trigger. Default: `-0.001`. |
| `CursorB` | `double` | Default: `0.001`. |
| `Description` | `string` |  |
| `DisplayBrush` | `Brush?` | Default: `#FF000000`. |
| `IsRunning` | `bool` | False keeps the picture. The time per division can still be changed, as far as the channels have the samples. Default: `True`. |
| `ShowCursors` | `bool` |  |
| `State` | `ScopeState` |  |
| `TimePerDivision` | `double` | In seconds. The screen has ten divisions. Default: `0.001`. |
| `TriggerChannel` | `ScopeChannel?` | The channel whose signal starts the picture. Null for the first. |
| `TriggerLevel` | `double` | In the unit of the channel. Default: `0`. |
| `TriggerMode` | `TriggerMode` | Default: `Auto`. |
| `TriggerPlace` | `double` | Where the trigger is on the screen, from 0 at the left to 1. Default: `0.5`. |
| `TriggerSlope` | `TriggerSlope` | Default: `Rising`. |

| Constant or field | About |
|---|---|
| `MaxChannels` | Value: `4`. |


## UiSelectorSwitch

`class UiSelectorSwitch : UiOperatorControl`

A turning switch with two to five positions, such as Hand, Off and Auto.

| Property | Type | About |
|---|---|---|
| `ConfirmedPosition` | `int?` | The position in which the machine says it is. Null when it does not say. |
| `Description` | `string` |  |
| `Position` | `int` | The position asked for, from 0. Default: `0`. |
| `Positions` | `ObservableCollection<string>` | Their names, from left to right. |

| Constant or field | About |
|---|---|
| `MaxPositions` | Value: `5`. |


## UiSetpointScale

`class UiSetpointScale : UiLinearGauge`

A straight gauge on which the setpoint and two limits can be dragged. A drag gives one new value, when the mouse is let go; Escape gives none.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `HighLimit` | `double` | The value should not go above this. The setpoint cannot. NaN for none. Default: `NaN`. |
| `IsReadOnly` | `bool` | True shows the setpoint and the limits, but nobody can change them. |
| `LowLimit` | `double` | The value should not go below this. The setpoint cannot. NaN for none. Default: `NaN`. |
| `Step` | `double` | What a drag rounds to and an arrow key adds. Default: `1`. |


## UiSignalMeter

`class UiSignalMeter : UiGauge`

A needle meter for the strength of a received signal in dBm. The scale has S1 to S9 in steps of 6 dB, then up to 60 dB over S9 closer together. The part over S9 is red.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Peak` | `double` | The strongest level of the last moments, or NaN. |
| `PeakTime` | `TimeSpan` | How long the strongest level stays marked. Zero for no mark. Default: `00:00:02`. |
| `S9Level` | `double` | The level of S9 in dBm: by convention -73 below 30 MHz and -93 above. The scale follows it. Default: `-73`. |
| `SignalText` | `string` | The value as amateurs say it, such as S7 or S9+20. |

| Method | About |
|---|---|
| `void ResetPeak()` |  |


## UiSparkline

`class UiSparkline : UiInstrument`

A small chart without axes, for a table row or beside a number. It shows how a value moved, not how high it is.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Format` | `string` | Number format in the tooltip and for screen readers. Default: `"0.##"`. |
| `Kind` | `SparklineKind` | A line for something measured all the time, or columns for amounts per day or month. Columns start at zero. Default: `Line`. |
| `Maximum` | `double` | The value at the upper edge. NaN, the default, fits it to the data. Default: `NaN`. |
| `Minimum` | `double` | The value at the lower edge. NaN, the default, fits it to the data. Set both ends to compare several sparklines. Default: `NaN`. |
| `NormalFrom` | `double` | Start of the normal range, drawn as a band. NaN means no lower end. Default: `NaN`. |
| `NormalTo` | `double` | End of the normal range. NaN means no upper end. Default: `NaN`. |
| `ShowExtremes` | `bool` | Marks the lowest and the highest value of a line. |
| `ShowLast` | `bool` | Marks the latest value. Default: `True`. |
| `Unit` | `string?` | Unit in the tooltip and for screen readers. |
| `Values` | `IEnumerable?` | The numbers, oldest first: any list of numbers, or a `TrendSeries`. An empty value or NaN is a gap. Changes of an `ObservableCollection` or a series show at once. |


## UiSpectrum

`class UiSpectrum : UiSpectrumBase`

Live spectrum of a receiver: the level at each frequency, with an average, held peaks, markers and the filter. Click or drag the filter to tune, drag elsewhere to move the range, and zoom with Ctrl+wheel.

| Property | Type | About |
|---|---|---|
| `Averaging` | `int` | Over how many sweeps the line is averaged. 1 shows each as it comes. Default: `1`. |
| `HoldPeak` | `bool` | Adds a line at the strongest level since the last `UiSpectrum.ResetPeak`. |
| `Markers` | `FreezableCollection<SpectrumMarker>` |  |
| `Unit` | `string?` | Default: `"dBm"`. |

| Method | About |
|---|---|
| `void ResetPeak()` |  |


## UiSpectrumBase

`abstract class UiSpectrumBase : UiInstrument`

Base of the spectrum and the waterfall: frequencies from left to right, the filter at the tuned frequency, and tuning with mouse and keys.

| Property | Type | About |
|---|---|---|
| `Band` | `SpectrumBand?` | The range, the tuning and the sweeps. Give a spectrum and a waterfall the same one. |
| `Description` | `string` |  |
| `DisplayBrush` | `Brush?` | Behind the signal. Default: `#FF000000`. |
| `Maximum` | `double` | The strongest level shown. Default: `-30`. |
| `Minimum` | `double` | The weakest level shown, in the unit of the sweeps. Default: `-130`. |


## UiStateTimeline

`class UiStateTimeline : UiChart`

When each motor or valve was in which state, as bars over time, one line for each.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Span` | `TimeSpan` | How far back to show from the newest time. Zero, the default, shows everything. Default: `00:00:00`. |
| `States` | `FreezableCollection<TimelineState>` | Off, On and Fault to begin with. A state that is not in the list is shown like On. |
| `Tracks` | `ObservableCollection<StateTrack>` |  |


## UiStraightGauge

`abstract class UiStraightGauge : UiGauge`

Base of the straight instruments: label, value and state around a horizontal or vertical scale.

| Property | Type | About |
|---|---|---|
| `Orientation` | `Orientation` | Default: `Horizontal`. |


## UiTankGauge

`class UiTankGauge : UiStraightGauge`

Vessel filled to the value, for levels.


## UiTreemap

`class UiTreemap : UiChart`

Parts of a whole as rectangles, for more of them than a pie can show, and for parts within parts, such as the cost of the devices in each panel. The area is the value.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Items` | `ObservableCollection<TreemapItem>` | The parts of the first level. When they have parts of their own, each of them has a color. |


## UiTrendChart

`class UiTrendChart : UiChart`

Lines over time, for live or recorded values that share one unit. Up to eight series.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Series` | `ObservableCollection<TrendSeries>` |  |
| `Span` | `TimeSpan` | How far back to show from the newest point. Zero, the default, shows everything. Default: `00:00:00`. |

| Constant or field | About |
|---|---|
| `MaxSeries` | Value: `8`. |


## UiWaterfall

`class UiWaterfall : UiSpectrumBase`

The sweeps of a receiver as lines of color, the newest at the top. Below a `UiSpectrum` of the same width the frequencies line up.

| Property | Type | About |
|---|---|---|
| `Colors` | `ColorScale` | Default: `Heat`. |
| `History` | `int` | How many sweeps are kept, to draw them again after zooming or moving. Each takes one line of the screen and 4 bytes per level. Default: `2000`. |

| Method | About |
|---|---|
| `void Clear()` |  |


## UiXYChart

`class UiXYChart : UiChart`

One value against another, such as the head of a pump over its flow, with the point where it works now.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Mark` | `Point?` | A marked point, such as where the pump works now. Null for none. |
| `MarkName` | `string` | Default: `"Now"`. |
| `Series` | `ObservableCollection<XYSeries>` |  |
| `XFormat` | `string` | Default: `"0.##"`. |
| `XLabel` | `string?` | What goes from left to right, such as "Flow". |
| `XMaximum` | `double` | Default: `NaN`. |
| `XMinimum` | `double` | Left end of the axis. NaN, the default, fits it to the data. Default: `NaN`. |
| `XUnit` | `string?` |  |

| Constant or field | About |
|---|---|
| `MaxSeries` | Value: `8`. |


## XYSeries

`sealed class XYSeries`

A curve or a group of points of a `UiXYChart`, in the order given. It keeps the newest `XYSeries.Capacity` points. Use it on the UI thread.

| Constructor | About |
|---|---|
| `XYSeries(string name, IEnumerable<Point>? points = null, int capacity = 10000)` |  |

| Property | Type | About |
|---|---|---|
| `Capacity` | `int` |  |
| `ColorSlot` | `int?` | Color slot, 0 to 7. Left out, it is the place in the chart. |
| `Name` | `string` |  |
| `Points` | `IReadOnlyList<Point>` | NaN is a gap in the line. |
| `Style` | `XYStyle` |  |

| Method | About |
|---|---|
| `void Add(double x, double y)` |  |
| `void AddRange(IEnumerable<Point> points)` |  |
| `void Clear()` |  |

| Event | About |
|---|---|
| `Changed` |  |


## XYStyle

`enum XYStyle`

| Value | About |
|---|---|
| `Line` |  |
| `Points` |  |
| `LineAndPoints` |  |


## ZoneLimit

`sealed class ZoneLimit`

One limitation inside a zone, such as "Speed", "30 to 60 Hz". Zones that use the same names line up in the table.

| Constructor | About |
|---|---|
| `ZoneLimit(string name, string text)` |  |

| Property | Type | About |
|---|---|---|
| `Name` | `string` |  |
| `Text` | `string` |  |

