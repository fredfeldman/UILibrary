# Devices

[All documentation](README.md)

`DeviceLibrary.CreateDefault()` has the devices for wiring, and `DeviceLibrary.CreatePiping()` those for [piping](piping-diagram.md). Find one by its id:

```csharp
var library = DeviceLibrary.CreateDefault();
var lamp = library.Find("lamp");   // null when there is none
var ofOneMaker = library.Definitions.Where(d => d.Manufacturer == "Siemens").ToList();
```

`Source` names the document that the terminals came from, and `Notes` what to look out for. The inspector shows both.

## What is in the library

The library has generic symbols, a set for industrial refrigeration panels, and common panel parts of real makers, such as contactors, relays, breakers and power
supplies (see below). It has no controllers or drives of a make: [add your own](#devices-of-your-own-maker). A new device is data, not a control. Without a `Symbol` it is drawn as a box with numbered
terminals; `SymbolBody` and `SymbolAccent` fill parts of a symbol, which makes it a picture:

```csharp
library.Add(new DeviceDefinition("acme-relay", "Acme relay module", "Acme",
[
    new("A1", "A1", "Coil", TerminalSide.Top, SignalType.Coil),
    new("A2", "A2", "Coil", TerminalSide.Top, SignalType.Coil),
    new("11", "C", "Contact", TerminalSide.Bottom, SignalType.Relay),
    new("14", "NO", "Contact", TerminalSide.Bottom, SignalType.Relay),
]) { TagPrefix = "K" });
Diagram.Library = library; // devices added later show up too
```

The refrigeration set is in `RefrigerationSymbols`:

| Group | Symbols |
|---|---|
| Sensors | Transmitters for pressure, differential pressure, temperature, level, flow and vibration; 3-wire pressure transducer and level probe; NTC, PTC and RTD; thermocouple; humidity; slide valve position; leak detector |
| Field switches | Pressure, differential pressure, temperature, float, flow, and limit or door switches; cutouts with manual reset |
| Current transformers | 1 and 3 phase, core balance, 4-20 mA transducer, current switch, shorting terminals, power meter |
| Valves | Solenoid, stepper expansion valve, modulating and 3-point actuators |
| Loads | 1 phase, 6-lead and EC motors, compressor with thermistors, heaters, horn, beacon |
| Protection | Disconnects, 3-pole fuses, motor protection breaker, overload, phase monitor, thermistor relay, surge protection |
| Switching, drives and starters | Changeover relay, timers, solid state relay, soft starter, variable speed drive, line reactor |
| Other | Battery, receptacle, earth bar, emergency stop, selector switches, operator panel, Ethernet switch |

These are generic: the terminal marks are common ones or plain names, not those of a product. Field switches are drawn at rest,
without pressure, flow or liquid, and cold.

`Contactors`, `MotorProtection`, `ControlRelays`, `TimeRelays`, `PowerSupplies`, `FuseHolders`, `CircuitBreakers` and `SurgeProtectors` have the terminal marks of real products, each with its source in `Source`:

| Make | Types |
|---|---|
| Schneider Electric | TeSys D LC1D09 to D38 |
| ABB | AF09 to AF16 (-30-10, -30-01), AF26 to AF96 (-30-00), AF26 to AF38 (-30-11), AF09 to AF96 (-30-22) |
| Siemens | SIRIUS 3RT2016-1BB41, 3RT2016-1BB42, 3RT2024-1AN24, 3RT2026-1BB40 |
| Allen-Bradley | 100-C09 to C23 (10, 01), 100-C30 to C97 (00) |
| Overload relays | Schneider LRD and LR9D, ABB TF42 to TF96, Siemens 3RU2116, Allen-Bradley E100 (193-1EE, 193-1EF, 592-1EF) |
| Motor breakers | Schneider GV2ME, GV2P and GV3P, ABB MS116 and MS132, Siemens 3RV2011-1DA15 and -1KA15, Allen-Bradley 140MP; without contacts, with auxiliary contacts, or with a trip signal |
| Control relays | Finder 55.32, 55.33, 55.34, 40.31, 40.52, 38.51 and 38.52, Schneider RXM4AB2BD, Allen-Bradley 700-HC, Omron MY2N and MY4N, Phoenix Contact PLC-RSC-24DC/21-21/MS, Siemens 3RH2122-1FB40-1AA0 |
| Time relays | Finder 80.01 to 80.91, Siemens 3RP2505, ABB CT-ERS, CT-MVS, CT-MFS and CT-SDS, Schneider RE17RAMU, RE22R1MYMR, RE22R2MYMR and RE22R2QTMR, Omron H3DT-N2 |
| Power supplies, 24 V DC | Siemens SITOP PSU100S, Phoenix Contact QUINT-PS/1AC/24DC/10/CO, PULS CP10.241 and CP10.242, Mean Well NDR-240 and SDR-240; three phases: Siemens SITOP PSU300S and modular, Phoenix Contact QUINT-PS/3AC/24DC/20, PULS CT10.241, Allen-Bradley 1606-XL240E-3, Mean Well TDR-240, TDR-480 and TDR-960 |
| Fuse holders | ABB E 90 (1 to 4 poles, 1P+N, 3P+N), Schneider TeSys DF (1 to 3 poles, 1P+N, 3P+N) |
| Circuit breakers | ABB S 200, Siemens 5SY, 5SY5 (DC) and 5SJ4 -.HG (UL 489), Schneider iC60N; without contacts, with auxiliary contacts, or with a trip signal |
| Surge protectors | Phoenix Contact VAL-MS, DEHNguard M, Schneider iPRD40r and iPRD65r; with or without a remote contact |
| Terminal blocks (`TerminalBlocks`) | Phoenix Contact UT 4, UTTB 4, UT 4-HESILED 24, UT 4-L/HESILED 24, WAGO 2002-1201, -1207, -2201, -2209, -1611, -1911/1000-867, Allen-Bradley 1492-P4, -PG4, -PD4, -PD4C, -PDG4, -PDG4C, -PKD4, -PFB4 and its versions with a light |

Terminal blocks are the exception: their makers print no numbers, because the panel builder adds them. `TerminalBlocks` has the real
internal circuit, and ids such as `1a` and `1b` that are only positions.

Contactors, overload relays, motor breakers, fuse holders and circuit breakers use the terminal ids of the generic ones. Control relays, time relays and
power supplies use the marks on the device or socket as ids. Relay sockets come with two sets of marks (11-12-14 or 9-1-5), where 12 and 14 mean different
things, so pick the relay with your socket.

## Add a device

The example above is enough for a box with terminals. To fit in well:

| Property | Give it |
|---|---|
| `Id` | A name that never changes, because files refer to it. Start with your company or product |
| `TagPrefix` | The letter for tags, such as `K` for -K1. Empty for no tag |
| `Manufacturer`, `PartNumber` | For the parts list. Without a part number the list says that a part still has to be chosen |
| `Source`, `Notes` | Where the terminals came from, and what to look out for |
| `Terminals` | An id that never changes, the mark printed on the device, a group, the side, and what the terminal carries |
| `Symbol` | Path data for a drawing. Set `Width`, `Height` and each terminal's `Offset` with it, in multiples of 10, and draw a line to each terminal |
| `AlternativeSymbols` | The North American drawing, where practice differs |
| `JoinedTerminals` | Terminals that are one conductor inside |

```csharp
library.Add(new DeviceDefinition("acme-fuse", "Acme fuse", "Acme",
[
    new("1", "1", "", TerminalSide.Top, SignalType.Passive) { Offset = 20 },
    new("2", "2", "", TerminalSide.Bottom, SignalType.Passive) { Offset = 20 },
])
{
    TagPrefix = "F", Manufacturer = "Acme", PartNumber = "F-100", Source = "Acme data sheet 12, page 3",
    Width = 40, Height = 60, Symbol = "M20,0 V60 M14,15 H26 V45 H14 Z",
});
```

Take terminals from the maker's document, not from a similar product.

## Devices of your own maker

The library knows no product by name. What it should know about yours, its definition says:

| Property | What it does |
|---|---|
| `Kind` | Says what the device is, such as `DeviceKind.Controller` or `DeviceKind.Drive`. Lists, checks and the mounting plate use it. Controllers and drives of a make are in the I/O list |
| `SearchWords` | Other words that the search finds it by, such as `vfd inverter` |
| `Sizes` | Outline sizes for the mounting plate, the usual one first. Without them the size is a guess |
| `Expansion` | Its place in a chain of modules: the limits that `ExpansionRule` checks, and the plug and cable for the parts list |
| `PipingComponents` | The piping components that this wiring device can be, such as `pipe-valve-solenoid` |
| `PoweredParts` | For a piping component: which of its parts need wiring |

```csharp
library.Add(new DeviceDefinition("acme-io", "Acme I/O module", "Acme", terminals)
{
    Kind = DeviceKind.Controller, Manufacturer = "Acme", PartNumber = "IO-8", SearchWords = "plc remote",
    Sizes = [new(null, 72, 110, 0, true, "Acme data sheet 14, page 2")],
    Expansion = new ExpansionInfo(ExpansionRole.IoModule) { ModulesPerSupply = 4, Plug = new("Side plug", "Acme", "IO-P") },
});
```

The chain runs over terminals with `SignalType.ExpansionBus`. The controller's `ExpansionInfo` has `MaxModules`, `SupplyName`, `MaxCableLength` and `Source`. `DemoDevices.cs` in the gallery has a
controller, modules, a drive and a compressor of an invented maker. [Projects](projects.md#devices-of-your-own-maker) tells how to add checks for them.

## Joined terminals

`DeviceDefinition.JoinedTerminals` lists the terminals that are one conductor inside a device, such as the
two ends of a feed-through terminal or the two + terminals of a power supply. `document.State.FindPotentials()` follows wires and
joined terminals and returns each electrical potential with its terminals and wires. A new wire takes its number from anywhere
on its potential, and `TerminalList` has a `JoinedTo` column.

```csharp
library.Add(myBlock with { JoinedTerminals = [["1a", "1b"], ["2a", "2b"]] });   // two separate levels
var potential = document.State.FindPotentials().First(p => p.Terminals.Contains(new(device.Id, "1a")));
```

Contacts, disconnects, fuses and coils are never joined. A potential ends at the edge of the diagram, and two symbols with the
same tag are two devices.
