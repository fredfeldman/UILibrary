# UILibrary.Wpf.LiveData

Made from the code by `tools/ApiDocs`; do not edit. [All documentation](../README.md)

| Type | About |
|---|---|
| [`Live`](#live) | Shows a point of a `PointSource` in a component by its name. |
| [`PointFollowing`](#pointfollowing) | Feeds charts, alarms, envelopes and drawings from a `PointSource`. |

## Live

`static class Live`

Shows a point of a `PointSource` in a component by its name. Set `ui:Live.Source` once on a page, and `ui:Live.Point="Suction pressure"` on each gauge, readout, lamp or text block in it.

A gauge also takes its label, unit and format from the point, unless they are set on it. Without a signal the component says so, and its tooltip gives the reason.

| Attached property | Type | About |
|---|---|---|
| `Live.Source` | `PointSource` | The source for this element and everything in it. |
| `Live.Point` | `string` | Name of the point to show. For a gauge, readout, lamp or text block. |


## PointFollowing

`static class PointFollowing`

Feeds charts, alarms, envelopes and drawings from a `PointSource`. Each call goes on until its result is disposed.

| Method | About |
|---|---|
| `IDisposable Follow(TrendSeries series, PointSource source, string point)` (static) | Adds a reading in every round, also when the value stays the same. Without a signal the line has a gap. |
| `IDisposable Follow(StateTrack track, PointSource source, string point)` (static) | Records the states of a point: their names in `PointDefinition.States`, or else the value as it is written. Without a signal the state is not known. |
| `IDisposable Follow(BarItem bar, PointSource source, string point)` (static) |  |
| `IDisposable Follow(AlarmItem alarm, PointSource source, string point, Func<double, bool> isActive)` (static) | Raises and clears an alarm by a value, such as `v => v > 25`. Without a signal the alarm stays as it is, because nobody knows; add one with `PointFollowing.FollowSignal` for that. |
| `IDisposable Follow(AlarmItem alarm, PointSource source, string point)` (static) | Raises and clears an alarm by its `AlarmItem.Limit`, with its deadband and delays. Without a signal the alarm stays as it is, because nobody knows. |
| `IDisposable Follow(InterlockItem item, PointSource source, string point, Func<double, bool>? isMet = null)` (static) | Sets a condition by a value, such as `v => v > 0.5`. Without a function, a value other than 0 means that it is met. Without a signal the condition is not known. |
| `IDisposable Follow(IoChannel channel, PointSource source, string point)` (static) | Shows a point at an input or output, with its unit and format. |
| `IDisposable Follow(CapacityStage stage, PointSource source, string point, bool isVariable = false)` (static) | Sets a stage from the output in percent: 0 is off. For a stage that is only on or off, any other value is on. Without a signal the stage is not known. |
| `IDisposable Follow(StepRecorder recorder, PointSource source, string output, string measured)` (static) | Collects a step test from the output of a controller and its measured value. |
| `IDisposable Follow(UiCompressorEnvelope envelope, PointSource source, string evaporating, string condensing)` (static) | Moves the operating point. Both points have to be saturated temperatures, not pressures. |
| `IDisposable Follow(LoopTest test, PointSource source, string point)` (static) | Shows a point as the present reading of a loop test. Its unit has to be that of the test. |
| `IDisposable Follow(CauseEffectItem item, PointSource source, string point, Func<double, bool>? isActive = null)` (static) | Sets a cause or an effect by a value, such as `v => v > 25`. Without a function, a value other than 0 means that it is active. Without a signal it is not known. |
| `IDisposable Follow(EnergyUse use, PointSource source, string point)` (static) | Counts what a meter reads. The point is the reading of the meter, which only goes up, and not the power. |
| `IDisposable FollowSignal(AlarmItem alarm, PointSource source, string point)` (static) | Raises an alarm while a point has no signal. |
| `IDisposable ShowPoints(UiWiringDiagram diagram, PointSource source)` (static) | Writes live values next to the symbols on a drawing: each point beside the device whose tag is its `PointDefinition.Device`. Devices drawn as a box have no room for it. The values are not part of the document. |

