# Capacity stages, heat exchangers and loop tuning

[All documentation](README.md)

![A compressor pack with four stages, and the profiles of a condenser and an evaporator](images/plant-heat.png)

| Control | Shows |
|---|---|
| `UiCapacityStages` | Which stages of a pack run, what they give together, and what is asked for |
| `UiHeatExchangerProfile` | The temperatures on both sides of a heat exchanger, and where they come closest |
| `UiLoopTuning` | Settings for a PI or PID controller from a step test, and what the loop would do with them |

## Capacity stages

```xml
<ui:UiCapacityStages x:Name="Pack" Label="Compressor pack" Unit="kW" Requested="{Binding Load}" />
```

```csharp
var drive = new CapacityStage("C1, drive", 60);             // 60 kW at full output
var fixedSpeed = new CapacityStage("C2", 40);
Pack.Stages.Add(drive);
Pack.Stages.Add(fixedSpeed);

(drive.IsRunning, drive.Output) = (true, 75);               // 75 %, so 45 kW
fixedSpeed.IsLocked = true;                                 // may not start now
drive.Follow(source, "C1 speed", isVariable: true);         // or from live data: 0 is off, no signal is not known
```

- The bar shows what runs, with a mark at what is asked for. The orange line under its end is what is not there now, because of a fault or a lock.
- When more is asked for than the stages can give, it says so. A small difference is usual with stages, and is no warning.
- `IsRunning` is null when nobody knows. Then the sum is not known either, and the control says that instead of a sum that is too low.
- It chooses no stages. That is what the pack controller is for.

## Heat exchangers

```xml
<ui:UiHeatExchangerProfile x:Name="Condenser" Label="Condenser" SmallestDifference="3" Heat="{Binding CondenserHeat}" />
```

```csharp
// Water, brine or dry air: an inlet and an outlet. A refrigerant: from its cycle, or with OfRefrigerant between two enthalpies.
Condenser.Exchange = new HeatExchange(HeatStream.Condensing("R134a", cycle), new HeatStream("Water", 27, 34), HeatFlow.Counter);

var closest = Condenser.Exchange.Pinch.Difference;          // kelvin
var mean = Condenser.Exchange.MeanDifference;
var worth = Condenser.Exchange.Conductance(heat: 130);      // kW/K
```

- The hot side goes from left to right. The arrows show the way of each side.
- In a condenser the two sides are often closest where the vapor begins to condense, in the middle, where no sensor is. That is why the picture is worth having.
- The mean difference is worked out part by part, so it is right with condensing, boiling and blends that glide. For two straight lines it is the logarithmic mean.
- It takes the surface as equally good everywhere, and the pressure as the same all the way. A real one differs.
- When `Conductance` falls over the months at a like load, the surface may be dirty.
- When the lines would cross, it says that the sensors or the flow cannot be right.
- Temperatures are in °C and differences in kelvin.
- With air that gives water, the line of the air is not straight, because a part of the heat goes into the water. Give more points then, or read the result with care.

## Loop tuning

![A step test, the settings that four rules give, and what the loop would do with them](images/plant-tuning.png)

```xml
<ui:UiLoopTuning x:Name="Tuning" Label="Cold room 1" Unit="°C" OutputUnit="%" />
```

```csharp
var recorder = new StepRecorder();
var recording = recorder.Follow(source, output: "Valve", measured: "Room");
// ... when the test is over:
recording.Dispose();
Tuning.Test = recorder.ToTest();
Tuning.Current = new PidSettings(9, IntegralTime: 90, IsDirect: true);           // to compare with
Tuning.UseRequested += (_, e) => AskAndWrite(e.Proposal.Settings);
```

The test itself:

1. Put the controller in manual, and wait until the value stands still.
2. Start the recording, and change the output by one step, big enough to see and small enough for the plant. 5 to 10 % is usual.
3. Wait until the value stands still again, and touch nothing.

> **A step test moves real equipment.** Do it with somebody who knows the plant, with all safety devices working, and stop when a value goes where it should not.

From the test comes a model with a gain, a time constant and a dead time. `Fit` tells how much of the test it explains. The view says when a test is too short or does not fit. It cannot be used for a
value that rises on and on, such as the level of a tank.

The settings come from published rules:

| Rule | From | What it is like |
|---|---|---|
| SIMC | S. Skogestad, "Simple analytic rules for model reduction and PID controller tuning", *Journal of Process Control* 13, 2003 | Calm and still quick. Begin with this one. PI only |
| Lambda, or IMC | D. E. Rivera, M. Morari, S. Skogestad, "Internal Model Control. 4. PID Controller Design", *Ind. Eng. Chem. Process Des. Dev.* 25, 1986 | As slow as you choose, with `ClosedLoopTime` |
| Cohen-Coon | G. H. Cohen, G. A. Coon, "Theoretical Consideration of Retarded Control", *Transactions of the ASME* 75, 1953 | Quick, and swings |
| Ziegler-Nichols | J. G. Ziegler, N. B. Nichols, "Optimum Settings for Automatic Controllers", *Transactions of the ASME* 64, 1942, by the reaction curve | Quick, and swings |

When you give no `ClosedLoopTime`, SIMC takes the dead time, as its paper says, and Lambda the longer one of the time constant and three dead times, which is a choice of this library.

| In the list | Is |
|---|---|
| Overshoot | How far the value goes over a new setpoint, in percent of the step |
| Settled | When it stays within 5 % of the step |
| Behavior | From the maximum sensitivity Ms: calm up to 1.7, lively up to 2, nervous above that |

- The right chart shows a step of the setpoint, and halfway a load that comes and stays.
- **The settings are for the standard form**, in which the gain works on all parts, and the times are in seconds. Some controllers want minutes, a proportional band (100 divided by the gain, when both sides are in
  percent), or a gain for each part. Look in the manual of the controller before you type them in.
- `IsDirect` is true when more output is needed because the value is too high, as for cooling.
- A real loop does worse than the picture: a valve sticks, an output has limits, and a plant is different on a hot day. Start with the calm settings and watch.
- `StepTest`, `LoopTuning.Propose` and `LoopResponse` work without the view.
