# Commissioning: signals, loop checks, causes and effects, and a logic analyzer

[All documentation](README.md)

These parts are for the time between wiring a panel and handing it over.

| Part | Answers |
|---|---|
| `UiSignalConverter`, `SignalScale` | What do 13.2 mA or 112 Ω mean? |
| `UiLoopCheck`, `LoopTest` | Does each input and output read right, from the terminal to the screen? |
| `UiCauseEffect`, `CauseEffectMatrix` | Which trip stops which machine, was it tested, and does it work now? |
| `UiLogicAnalyzer`, `LogicRecording` | Which contact came first, and how long did it last? |

> **They show and record. The interlocks themselves belong in the controller and in real hardware.** A passed test in a table is only as good as the person who made it.

## Signals and sensors

![A loop check sheet next to two signal converters](images/loop-check.png)

```xml
<ui:UiSignalConverter x:Name="Converter" Label="Suction pressure" />
```

```csharp
Converter.Scale = SignalScale.FourToTwenty(-1, 12, "bar");
Converter.Signal = 12;                        // or let the user type it
```

Type any of the numbers, and the others follow. `Scales` is what the user can choose from. With only one, the choice is hidden. For a signal that the app measures, bind `Signal` and set `IsReadOnly`.

`SignalScale` does the same without a control:

```csharp
var pressure = SignalScale.FourToTwenty(0, 10, "bar", rawLow: 0, rawHigh: 27648);
pressure.Read(12).Value;                      // 5
pressure.Read(3.2).State;                     // FailedLow: a broken wire, and not -0.5 bar
pressure.SignalFor(7.5);                      // 16 mA
pressure.SignalForRaw(13824);                 // 12 mA, from the number of the analog input

var level = SignalScale.Linear("V", 0, 10, 100, 0);       // falls when the level rises
var room = SignalScale.Platinum(1000, -50, 50);           // Pt1000
var oven = SignalScale.Thermocouple(ThermocoupleType.K, 0, 800, coldEnd: 25);
```

- **4 to 20 mA:** from 3.8 to 20.5 mA it is a measured value. At 3.6 mA and below, or 21 mA and above, it is a failure and there is no value. These are the limits of NAMUR NE 43. Other linear signals have no failure limits.
- **Platinum sensors** use the Callendar-Van Dusen equation with the numbers of IEC 60751, from -200 to 850 °C. A resistance above that is a broken wire, and one below it a short circuit. The wires of a two-wire sensor add their own resistance.
- **Thermocouples** of types B, E, J, K, N, R, S and T use the reference functions of NIST Standard Reference Database 60, and the tests compare them with its tables. `coldEnd` is the temperature at the terminals. Without it the voltage counts from 0 °C.
  A voltage cannot tell a broken wire. Type B starts at 50 °C, as below that it gives almost no voltage.
- `fahrenheit: true` gives temperatures in °F.

> These are the curves of perfect sensors. The tolerance of the real one, its wiring and the input come on top.

The limits of NE 43 were taken from descriptions by makers of devices, not from the NAMUR paper itself.

## Loop check

```xml
<ui:UiLoopCheck x:Name="Sheet" Tester="{Binding UserName}" />
```

```csharp
var test = new LoopTest(IoKind.AnalogInput, "PT-101", SignalScale.FourToTwenty(0, 10, "bar"))
{
    Detail = "Suction pressure, -A1 AI3",
    Tolerance = 0.5,                                      // % of the range
};
test.Follow(source, "Suction pressure");                  // the present reading, from the live data
Sheet.Test = test;
Sheet.Finished += (_, e) => Store(e.Test);
```

For an **input** the tester applies the signal and compares what the controller shows. For an **output** the controller sets the value, and the tester measures the signal. Without points of your own it tests at 0, 25, 50, 75 and 100 %. For a valve that sticks, go down again too: `[0, 50, 100, 50, 0]`. A digital loop needs no scale and is tested off and on.

- The next open point is colored. **Take** puts the present reading there, or the tester types it.
- The error is in percent of the range. The default of 0.5 % is only a start. Use what the makers of the sensor and the input promise together.
- **Sign** needs a name and a reading at every point. A failed test can be signed too. When a reading changes later, the name goes away.
- The signature is only a name and a time. It proves nothing by itself.

Your app stores the tests. To bring one back, set `Measured` of each point, and then call `Finish(name, time)`.

### On paper

```csharp
LoopRecords.CreateReport(tests, "Loop check, cold store 2").Print();          // a summary, and a table for each loop
LoopRecords.CreateReport(tests).SaveWord("loops.docx");
UiExport.SaveExcel([LoopRecords.ToTable(tests)], "loops.xlsx");               // a row for each point
```

An open test has a line to sign on. IEC 62382:2024 describes what a loop check of a plant covers, such as the documents, the wiring and the display. This sheet is only the part with the signals.

## Causes and effects

![Six causes and five effects of a compressor pack, with one effect that did not come](images/cause-effect.png)

```xml
<ScrollViewer HorizontalScrollBarVisibility="Auto">
  <ui:UiCauseEffect x:Name="Trips" Label="Trips" AllowTest="True" Tester="{Binding UserName}" />
</ScrollViewer>
```

```csharp
var matrix = new CauseEffectMatrix();
var pressure = matrix.AddCause("High pressure", "-B1");
var stop = matrix.AddEffect("Compressor stopped", "-M1");
matrix.Link(pressure, stop, "S");                                  // any letters: explain them next to the table
matrix.Link(oil, stop, "S", TimeSpan.FromSeconds(30));             // with a delay
Trips.Matrix = matrix;

pressure.Follow(source, "Discharge pressure", bar => bar > 25);    // live, if you want
stop.Follow(source, "Compressor runs", on => on == 0);
```

- Say causes and effects as they are when they have happened: "Compressor stopped", not "Compressor".
- One cause is enough for an effect. For "two of three" make the vote a cause of its own.
- **Tests:** with `AllowTest` the right-click menu, or + and -, notes whether a link passed. `SetResult` does it in code, also for stored tests. A changed link has to be tested again.
- **Live:** an active cause colors its row. When an effect does not come within the delay and `Grace`, 2 seconds, it turns red, and `Missing` has the link. Without a value nobody knows, so nothing is said. An effect without a cause is no fault, as an operator can stop a machine too.
- **Editing:** `AllowEdit` lets the user add and remove links with Space or the menu. For the letters and the delay, ask in `FieldActivated`, after a double click or Enter, and call `Link` again.
- In a `ScrollViewer` the names stay in view.
- For paper and Excel take `matrix.ToTable()`, with `ReportPages.Of` or `UiExport.SaveExcel`. The print button would print the table as it looks on screen.

IEC 62881:2018 describes such tables for engineering. This control has the same idea, but was not checked against the standard.

## Logic analyzer

![The contactors of a star-delta start, with two cursors in the gap between star and delta](images/logic.png)

```xml
<ui:UiLogicAnalyzer x:Name="Analyzer" Label="Star-delta start" Seconds="10" ShowCursors="True" />
```

```csharp
var recording = new LogicRecording("Star", "Delta", "Running");
Analyzer.Recording = recording;
Analyzer.TriggerChannel = recording.Channels[0];

recording.Add(recording.Channels[0], 0.350, true);      // a change, in seconds from any start
recording.Advance(1.0);                                 // nothing else happened until then
recording.AddSamples(1.0, 1000, words);                 // or samples of a trace, one bit for each channel
```

`UiScope` shows voltages, and `UiStateTimeline` shows the states of a machine over hours. This one is for contacts and bits over seconds or milliseconds.

- **It can only be as exact as the recording.** Values that an app reads over Modbus come some times a second, and say nothing about milliseconds. Take the trace of the controller, or a measuring device.
- Add in order of time. A recording keeps only the changes, 100,000 for each channel, and drops the oldest.
- The trigger works as in the [oscilloscope](instruments.md#oscilloscope): `Auto`, `Normal` or `Single`, on `TriggerSlope`. A change from "not known" does not count.
- `IsRunning="False"` keeps the picture, while the recording may go on. The user can then move and zoom in all that was recorded.
- Changes that are too close to be drawn apart become one stroke, so none is lost.
- A dotted line in the middle means that the state is not known.

| Key or mouse | Does |
|---|---|
| Drag a cursor | Moves it. It holds on to a change of the channel under the pointer |
| Drag the picture | Moves it |
| Ctrl and the wheel, + and - | More or less time |
| Up and Down | Selects a channel |
| Left and Right | The cursor goes to the last or next change of that channel. Without cursors the picture moves |
| A and B | Chooses the cursor |
| Home | Back to the trigger |
| Space | Runs and stops |

The line below has both cursors, the time between them, and how long the selected channel stays as it is at the chosen one.

## Good to know

- Screen readers read `Description` of the table and the analyzer. The sheet and the converter are made of ordinary fields.
- Everything here belongs on the thread of the user interface.
