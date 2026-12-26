# Motors, interlocks, inputs and outputs

[All documentation](README.md)

![Two motor faceplates, a list of conditions and the inputs and outputs of a controller](images/motors.png)

| Control | Shows |
|---|---|
| `UiInterlockList` | What a machine needs before it starts, what is missing, and what stopped it first |
| `UiIoModule` | The inputs and outputs of a controller, with their values, faults, and which are forced |
| `UiMotorFaceplate` | One motor: whether it runs, Off, Hand or Auto, its speed and current, and why it tripped |

> **They show and ask. The interlocks, the motor protection and the stop belong in the controller and in real hardware**, where they work without this app. Never use a control on a screen for an emergency stop.

## Interlocks

```xml
<ui:UiInterlockList x:Name="Conditions" Label="Compressor 1 can run" OnlyOpen="False" />
```

```csharp
var pressure = new InterlockItem("High pressure switch closed", "-B1");
var oil = new InterlockItem("Oil pressure present", "-B2");
Conditions.Interlocks.Add(pressure);
Conditions.Interlocks.Add(oil);

pressure.IsMet = true;                       // false when it is missing, null when nobody knows
oil.Follow(source, "Oil pressure", bar => bar > 1.5);     // or from live data
Conditions.ItemActivated += (_, e) => ShowOnDrawing(e.Item.Detail);
```

- Say each condition as it is when all is well: "Door closed", not "Door open".
- `Interlocks` is a list of its own, without a control. Its `IsReady` is true, false, or null when a condition is not known.
- When all conditions were met and one goes away, that one is marked with the time, and `Stopped` is raised. The mark stays when the condition comes back, because then the reason is hard to find. **Clear** or
  `ClearFirst()` takes it away, and so does the next stop.
- Conditions that go away within `SameTime`, 0.1 seconds, of the first one are all marked. **An app that reads its values one after the other cannot tell their order better than that.** A controller that
  finds the first one itself is surer: give its answer to `SetFirst`.
- A lost connection does not count as a stop.
- `IsBypassed` says that the controller does without a condition. The list shows it, but bypasses nothing.

## Inputs and outputs

```xml
<ui:UiIoModule x:Name="Module" Label="-A1" Detail="Controller of the station" IsOnline="True" GroupWidth="300" />
```

```csharp
var door = new IoChannel(IoKind.DigitalInput, "DI1", "-S4, door");
var suction = new IoChannel(IoKind.AnalogInput, "AI1", "-B5, suction pressure") { Unit = "bar", Format = "0.0" };
Module.Channels.Add(door);
Module.Channels.Add(suction);
Module.Channels.Add(new IoChannel(IoKind.DigitalInput, "DI2"));    // a spare one

door.Value = 1;                              // NaN is no signal
suction.Fault = "Broken wire";               // null when all is well
suction.Follow(source, "Suction");           // takes the unit and the format from the point
Module.ChannelActivated += (_, e) => ShowOnDrawing(e.Channel.Terminal);
```

- The channels stand in up to four lists, side by side where there is room for them.
- The line on top counts the faults and the forced channels, so that nobody forgets one after commissioning.
- `IsForced` comes from what the controller reports.

With `AllowForce="True"` the menu of the right mouse button asks for a channel to be forced:

```csharp
Module.ForceRequested += async (_, e) =>
{
    if (!Confirm(e.Channel, e.Value)) return;               // a Value of null ends the forcing
    await WriteForce(e.Channel.Terminal, e.Value);          // then set IsForced from the answer
};
```

> **Forcing goes past the program and its interlocks, and can start a machine that somebody works on.** Let only trained people do it, and always ask before it is written.

## Motors

```xml
<ui:UiMotorFaceplate x:Name="Compressor" Label="Compressor 1" IsRunning="{Binding Runs}" Mode="{Binding Mode}" IsRequested="{Binding HandRun}" Trip="{Binding Trip}"
                     Speed="{Binding Speed}" SpeedSetpoint="{Binding HandSpeed}" MinimumSpeed="30" MaximumSpeed="70" Current="{Binding Current}" RatedCurrent="24" />
<ui:UiMotorFaceplate Label="Condenser fan 1" HasSpeed="False" IsRunning="{Binding FanRuns}" Current="{Binding FanCurrent}" RatedCurrent="2.6" />
```

```csharp
Compressor.Interlocks = Conditions.Interlocks;              // Start is not possible while one is missing or not known
Compressor.ResetRequested += (_, _) => WriteReset();        // Trip becomes null when the controller says so
```

| In | Who starts and stops it |
|---|---|
| Off | Nobody. A motor that runs is stopped |
| Hand | The operator, with Start and Stop. The setpoint of the speed can be dragged, down to `MinimumSpeed` |
| Auto | The controller |

- `Mode` and `IsRequested` are what the operator asks for, and `IsRunning` is what the machine reports. When it does something else for longer than `ResponseTime`, 5 seconds, the faceplate says so.
  In Auto it does not, because only the controller knows what is wanted there.
- From Auto to Hand, a motor that runs goes on, and one that stands still stays so.
- A trip or a missing condition takes `IsRequested` back. So nothing starts by itself when the trip is reset or the condition comes back: somebody has to press Start.
  A condition that is not known, such as after a lost connection, only keeps the motor from starting.
- **An app that is closed takes nothing back.** The controller has to do the same by itself.
- Above `RatedCurrent` the current is marked. That is no motor protection.
- `State` and `StateText` tell your app what the faceplate shows.
