# Live data

[All documentation](README.md)

A `PointSource` is the one place that live values come from. It holds named points, reads them in the background over Modbus or BACnet, and keeps
them up to date. A gauge, lamp, chart, alarm or drawing takes a point by its name, and never knows which protocol is behind it.

```
Modbus TCP ─┐
Modbus RTU ─┼─ PointSource ─ "Suction pressure" ─┬─ gauge, readout, lamp, text
BACnet/IP  ─┤   named points                     ├─ trend, recorder, alarm, envelope
your own   ─┘                                    └─ symbol on a drawing
```

## Describe the points

A JSON file lists the connections and the points, so a site can be set up without changing the app:

```json
{
  "connections": [
    { "kind": "modbus-tcp", "name": "rack", "host": "192.168.1.20" },
    { "kind": "modbus-rtu", "name": "drives", "port": "COM3", "baud": 19200, "parity": "Even" },
    { "kind": "bacnet-ip", "name": "building", "host": "192.168.1.30" }
  ],
  "points": [
    { "name": "Suction pressure", "connection": "rack", "address": "holding 100 float32", "unit": "bar", "format": "0.0", "device": "PT-1" },
    { "name": "Drive speed", "connection": "drives", "address": "unit 3 holding 200 int16", "scale": 0.1, "unit": "Hz" },
    { "name": "Room temperature", "connection": "building", "address": "analog-input 3", "unit": "°C" },
    { "name": "Room setpoint", "connection": "building", "address": "analog-value 7", "unit": "°C", "writable": true, "pollSeconds": 60 }
  ]
}
```

The addresses here are examples. Take yours from the manual of the device.

```csharp
PointSource source = PointFile.Load("points.json").CreateSource();   // on the user interface thread
source.Start();
```

The same in code:

```csharp
var points = new PointSource();
points.AddConnection(new ModbusTcpSettings("rack", "192.168.1.20").CreateConnection());
points.AddPoint(new PointDefinition("Suction pressure", "rack", "holding 100 float32") { Unit = "bar" });
points.Start();
```

| Of a point | Does |
|---|---|
| `scale`, `offset` | The value is what the device sends, times the scale, plus the offset |
| `unit`, `format` | How it is shown. `"'On';'On';'Off'"` as a format writes words for a state |
| `states` | Names for the numbers of a state: `{ "0": "Off", "1": "Cooling", "3": "Defrost" }`. Any other number shows as a number |
| `device` | Tag of the symbol on a drawing that shows it |
| `writable` | Allows writing. Off unless you set it |
| `pollSeconds` | Time from one reading to the next, 0.05 to 86400. Left out, it is that of the connection |

### How often to read

A serial line has room for a limited number of requests, and its points share it. Give what changes slowly, such as setpoints and running hours, a longer `pollSeconds`,
so that pressures can be read more often:

- A point is read in the round nearest to its time, together with the others that are due.
- When a value is lost, all points of the connection are read in the next round, so a slow one does not keep showing the value of a device that is gone.
- A point without a signal, or one that was just written, is read at the pace of the connection.
- `Time` of a point says when it was read. A trend gets a reading only then.

## Show them

Set the source once for a page, and a point on each component:

```xml
<StackPanel x:Name="Page">
  <ui:UiRadialGauge ui:Live.Point="Suction pressure" Maximum="10" />
  <ui:UiReadout ui:Live.Point="Room temperature" />
  <ui:UiLed ui:Live.Point="Compressor running" OnText="Running" OffText="Stopped" />
  <TextBlock ui:Live.Point="Drive speed" />
</StackPanel>
```

```csharp
Live.SetSource(Page, source);
```

A gauge takes its label, unit and format from the point, unless you set them. Charts, alarms, envelopes and drawings follow in code:

```csharp
suction.Follow(source, "Suction pressure");                            // a TrendSeries, for trends and recorders
high.Follow(source, "Discharge pressure");                             // an AlarmItem with a Limit
door.Follow(source, "Door open", v => v != 0);                         // or with a condition
cooler.Follow(source, "Cooler mode");                                  // a StateTrack, for a timeline. It takes the names from "states"
lost.FollowSignal(source, "Suction pressure");                         // an alarm while there is no signal
Envelope.Follow(source, "Evaporating temp.", "Condensing temp.");      // temperatures, not pressures
Diagram.ShowPoints(source);                                            // values next to the symbols, by "device"
```

Each of these returns an `IDisposable` that ends it. For anything else, bind to a point: `source["Room temperature"]` is a `DataPoint` with `Value`,
`ValueText`, `StateName`, `IsOn`, `HasSignal`, `Error` and `Time`. A `UiTable` can show `source.Points`.

Values on a drawing appear beside symbols, not on devices drawn as a box. A print shows them as they are at that moment.

## When something does not answer

- A point without a good reading has no signal: `Value` is `NaN`, and `Error` says why. An old value never stays on screen as if it were new.
- A connection that fails is tried again, after pauses of up to 30 seconds. `source.Connections` has the state of each, and its `Devices` how well each device answers. A [`UiBusStatus`](service-tools.md#bus-status) shows them.
- One wrong address does not harm the others. A device that is silent does not hold up the rest of its line.
- An alarm stays as it is while its point has no signal, because nobody knows whether the cause is gone. Add one with `FollowSignal`.
- A BACnet value that the device marks as faulty counts as no signal.

## Modbus addresses

`[unit N] area number [type | bit N] [swapped] [byteswapped]`

| Part | Is |
|---|---|
| `unit 3` | The device on the line, when it is not the connection's `unit` |
| `coil`, `discrete`, `input`, `holding` | The area |
| number | Counted from 0, as it is sent. A manual that calls it 40101 means `holding 100`. You can also write `40101` |
| `int16`, `uint16`, `int32`, `uint32`, `int64`, `uint64`, `float32`, `float64` | How registers make a number. `uint16` when left out |
| `bit 3` | One bit of a register, 0 to 15 |
| `swapped` | The low register comes first. Try it when a value of two registers makes no sense, or let a [`UiRegisterViewer`](service-tools.md#registers) find it |
| `byteswapped` | The two bytes of each register are the other way round. Rare |
| `abcd`, `cdab`, `badc`, `dcba` | The same in the letters of many manuals, for a value of two registers: as usual, `swapped`, `byteswapped`, or both |

Is a value the one of its neighbor? Then the manual counts from 1, or from 0, other than you thought.

Settings of `modbus-tcp`: `host`, `port` (502), `unit` (1), `timeoutSeconds` (1), `maxGap` (0), and `rtu` for a gateway that passes serial bytes on unchanged.
Settings of `modbus-rtu`: `port`, `baud` (19200), `parity` (Even), `stopBits` (1), `unit`, `timeoutSeconds` and `maxGap`. All devices on one
serial line go in one connection. Every connection has `pollSeconds` (1), and a point can have its own.

Neighboring registers are read together. With `maxGap`, small holes between them are read along; some devices refuse that.

## BACnet addresses

`[device N] type instance [property N]`

| Part | Is |
|---|---|
| `device 1001` | Instance number of the device. Left out, it is the connection's `host` |
| type | `analog-input`, `analog-output`, `analog-value`, the same with `binary-` and `multi-state-`, `integer-value`, `positive-integer-value`, `large-analog-value`, `accumulator`; short `ai`, `ao`, `av`, `bi`, `bo`, `bv`, `mi`, `mo`, `mv`; or `object N` |
| `property 104` | Another property than the present value |

Settings of `bacnet-ip`: `host`, `devices` (a host for each instance number), `broadcast`, `localPort`, `timeoutSeconds` (1) and `writePriority` (16).

A device that has no host in the file is searched for with a broadcast. That needs UDP port 47808 on this computer, which only one BACnet program
can have, and works in the same network only. On a computer with several network adapters, set `broadcast` to the address of the right network, such as
`192.168.1.255`. To see what is there:

```csharp
var network = (BacnetConnection)new BacnetIpSettings("building").CreateConnection();
foreach (var found in await network.FindDevicesAsync(TimeSpan.FromSeconds(3))) Log($"{found.Instance} at {found.Address}");
network.Close();
```

A device also lists what it has, with names, units and the names of states, so that nobody has to type its points:

```csharp
var points = new List<PointDefinition>();
foreach (var item in await network.ListObjectsAsync(1001))             // without a number, the connection's host
    if (item.HasValue) points.Add(item.ToPoint("building"));
new PointFile([new BacnetIpSettings("building")], points).Save("points.json");
```

This takes some seconds for a large device. Do it before a source reads the connection, not at the same time. A unit that the library does not know stays empty.

## Write

```csharp
await source.WriteAsync(source["Room setpoint"], -20);
await source.ReleaseAsync(source["Room setpoint"]);          // BACnet: the controller decides again
```

This acts on real equipment. The app has to ask the operator, and the limits and interlocks belong in the controller.

- Only a point with `writable` can be written. The point changes with the next reading, not before.
- `WriteAsync` returns once the device has confirmed. A `TimeoutException`, or an `IOException` such as from a broken connection, means that nobody knows whether the device took the value.
  An `InvalidOperationException` means that the point is not `writable`, or that the device refused.
- Modbus sends a write once. BACnet sends it up to three times until it is confirmed, as the protocol intends.
- BACnet writes with priority 16, the weakest, so that anything the controller decides itself wins. Set `writePriority` from 3 to 15 for more.

## Without equipment

A `simulated` connection makes values up: `sine 20 80 60` swings from 20 to 80 every 60 seconds, `square 10` changes between 0 and 1, and `value 5` can be written.
The page **Live data** in the gallery uses it, and can open a point file of your own to read real equipment. It never writes.

## Another protocol

Derive from `PointConnection`: turn the text of an address into something of your own, and read a list of them. The source does the rest. Call `Report` after each question, and a `UiBusStatus` can show how well the devices answer.

## Limits

- BACnet is IP only. A BACnet MS/TP device needs a router, and is then found by its number. Not a certified BACnet client.
- BACnet values are asked for again and again. There is no subscription to changes, no alarms, schedules or trends from the device, no BACnet/SC, and no
  registration with a BBMD: give a `host` for devices in another network.
- An answer that a BACnet device splits into parts is not read. The library asks for less at a time instead.
- Modbus and BACnet/IP have no passwords or encryption. Anyone in the network can read and write. Keep it apart from the office network and the internet.
- Numbers are kept as `double`: 64-bit counters above 9 quadrillion lose their last digits.
- Tested against the examples in the standards and against pymodbus and bacpypes3 on one computer, not yet against real equipment or a real serial port.
