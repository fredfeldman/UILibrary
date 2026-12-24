# Piping diagram

[All documentation](README.md)

The same control draws piping. Give it the piping components, about 75 of them: compressors, pumps, heat exchangers, vessels,
hand, safety and control valves, line components, fittings and instruments.

```csharp
Diagram.Library = DeviceLibrary.CreatePiping();
```

Drag from one port to another to draw a pipe. A port takes one pipe; a tee branches off. Selecting a pipe shows its line number,
service, size, color and length, and **Reverse flow** turns its arrow around.

- The arrow follows the components: out of a compressor's outlet, into a condenser's inlet.
- The service (suction, discharge, liquid, oil and so on) comes from the component and carries on through valves and tees. Its color
  only tells lines apart; it is not from a standard. `ColorOverride` replaces it.
- A valve or a filter keeps the line number and size. A tee or a reducer starts a new line with the same service.
- The size is text, such as `1 1/8 in` or `DN 25`. Nothing calculates or checks it.
- `PipeRule`, on by default, reports arrows against the flow, services that do not match and ports without a pipe.
- A valve of a make is a component of its own: copy the general one with its maker, source and notes. The parts list leaves the part number open when it depends on size and connection. Nothing checks
  a valve against the refrigerant or pressure of the drawing.
- `document.PipeList` is the line list. `PartsList`, the legend, sheets, printing, export and saved files work as for wiring.

```csharp
var library = DeviceLibrary.CreatePiping();
var document = new WiringDocument();
var compressor = document.AddDevice(library.Find("pipe-compressor-screw")!, new Point(0, 0));       // C-1
var condenser = document.AddDevice(library.Find("pipe-condenser-air")!, new Point(200, 0));         // CD-1
var pipe = document.Connect(new(compressor.Id, "OUT"), new(condenser.Id, "IN"));                    // discharge
document.UpdateWire(pipe.Id, w => w with { PipeSize = "1 5/8 in" });
```

For piping and wiring on one drawing, add `PipingSymbols.All` to `DeviceLibrary.CreateDefault()`. A pipe port never takes a wire.

```csharp
library.Add(library.Find("pipe-valve-ball")! with { Id = "pipe-acme-ball", Name = "Acme ball valve", Manufacturer = "Acme", Source = "Acme data sheet 21", Notes = "DN 15 to 50, 45 bar." });
```

A new component is a `DeviceDefinition` whose terminals have `SignalType.Pipe`; `SymbolPipe` is the part of its drawing that takes
the color of the pipe, and `PipeRun` says what carries on through it. The symbols follow common practice and were not checked
against a standard such as ISO 14617 or ISA 5.1.

## Add a component

```csharp
library.Add(new DeviceDefinition("acme-valve", "Acme valve", "Acme",
[
    new("IN", "IN", "", TerminalSide.Left, SignalType.Pipe) { Offset = 20, Flow = PortFlow.In },
    new("OUT", "OUT", "", TerminalSide.Right, SignalType.Pipe) { Offset = 20, Flow = PortFlow.Out },
])
{
    TagPrefix = "V", Width = 60, Height = 40, PipeRun = PipeRun.SameLine,
    Symbol = "M18,12 L42,28 V12 L18,28 Z", SymbolPipe = "M0,20 H18 M42,20 H60",
});
```

`Service` on a port says what flows there, such as `PipeService.Suction`, and `IsOptional` that it may stay without a pipe.
