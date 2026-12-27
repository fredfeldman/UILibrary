# UILibrary.Data

Made from the code by `tools/ApiDocs`; do not edit. [All documentation](../README.md)

| Type | About |
|---|---|
| [`ConnectionSettings`](#connectionsettings) | Settings of a connection, as a point file stores them. |
| [`ConnectionStatus`](#connectionstatus) | Whether a connection works, to show or to raise an alarm. |
| [`DataPoint`](#datapoint) | A live value of a `PointSource`. |
| [`DeviceStatus`](#devicestatus) | How well one device on a line answers: how fast, how often not, and when it last did. |
| [`PointConnection`](#pointconnection) | A way to reach values, such as a Modbus line or a BACnet network. |
| [`PointDefinition`](#pointdefinition) | Describes a point: what it is called, which connection has it, and where it is there. |
| [`PointFile`](#pointfile) | Connections and points as a JSON file, so that a site can be set up without changing the app. |
| [`PointReading`](#pointreading) | What a connection read for one point: a value, or the reason there is none. |
| [`PointSource`](#pointsource) | The common source of live values. |
| [`PointsUpdatedEventArgs`](#pointsupdatedeventargs) | Points of a connection that were read, or could not be, at one time. |
| [`SimulatedConnection`](#simulatedconnection) | Made-up values, to try a screen without equipment. |
| [`SimulatedSettings`](#simulatedsettings) |  |

## ConnectionSettings

`abstract record ConnectionSettings`

Settings of a connection, as a point file stores them.

| Property | Type | About |
|---|---|---|
| `Name` | `string` |  |
| `PollSeconds` | `double` | Seconds from one round of reading to the next. A point can have its own. |

| Method | About |
|---|---|
| `PointConnection CreateConnection()` |  |


## ConnectionStatus

`sealed class ConnectionStatus`

Whether a connection works, to show or to raise an alarm.

| Property | Type | About |
|---|---|---|
| `Connection` | `PointConnection` |  |
| `Devices` | `ReadOnlyObservableCollection<DeviceStatus>` | The devices that were asked so far, and how well each answers. A device that does not answer is asked less often, so its numbers move slowly. |
| `Error` | `string?` | Why nothing can be reached, or null. |
| `IsConnected` | `bool` | The last round of reading reached something. Single points can still have an error of their own. |
| `Name` | `string` |  |
| `StateText` | `string` |  |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## DataPoint

`sealed class DataPoint`

A live value of a `PointSource`. It says when there is no signal, and never keeps showing an old value as if it were new.

| Property | Type | About |
|---|---|---|
| `Definition` | `PointDefinition` |  |
| `Error` | `string?` | Why there is no signal, or null. |
| `HasSignal` | `bool` |  |
| `IsOn` | `bool` | For a state: whether it is anything but 0. False without a signal, so look at `DataPoint.HasSignal` too. |
| `Name` | `string` |  |
| `StateName` | `string?` | The name of the value among the `PointDefinition.States`. Null when it has none. |
| `Time` | `DateTime?` | Local time of the last good value, or null. |
| `Unit` | `string?` |  |
| `Value` | `double` | The value now. `Double.NaN` without a signal. |
| `ValueText` | `string` | The value with its unit, the name of the state, or "No signal". |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## DeviceStatus

`sealed class DeviceStatus`

How well one device on a line answers: how fast, how often not, and when it last did. For a `UiBusStatus`.

A Modbus or BACnet connection keeps one for each of its devices in `ConnectionStatus.Devices`. For equipment of another kind, make your own and tell it with `DeviceStatus.AddAnswer` and `DeviceStatus.AddFailure`.

| Constructor | About |
|---|---|
| `DeviceStatus(string key)` | `key`: What it is called on the line, such as "Unit 5". |

| Property | Type | About |
|---|---|---|
| `Answers` | `long` | All answers since the start. |
| `Error` | `string?` | Why the last question had no answer, or null. |
| `Failures` | `long` | All questions without a good answer since the start. A repeated question counts again. |
| `IsAnswering` | `bool?` | Whether it answered the last question. Null before the first one. |
| `Key` | `string` |  |
| `LastAnswer` | `DateTime?` |  |
| `LongestTime` | `double` | The longest of `DeviceStatus.Recent`. |
| `MeanTime` | `double` | Mean of `DeviceStatus.Recent`. |
| `Name` | `string` | What people call it, such as "Cold room 1". The `DeviceStatus.Key` until it is set. |
| `Recent` | `IReadOnlyList<double>` | The response times of the last questions in milliseconds, oldest first. NaN stands for one without an answer. |
| `RecentFailures` | `double` | The part of `DeviceStatus.Recent` without an answer, in percent. |
| `ResponseTime` | `double` | Of the last answer, in milliseconds. NaN before the first one. |

| Method | About |
|---|---|
| `void AddAnswer(TimeSpan time, DateTime? at = null)` | It answered. |
| `void AddFailure(string error)` | It gave no answer, or a damaged one. |

| Event | About |
|---|---|
| `PropertyChanged` |  |

| Constant or field | About |
|---|---|
| `RecentCount` | How many of the last questions `DeviceStatus.Recent` and the figures from it count. Value: `60`. |


## PointConnection

`abstract class PointConnection`

A way to reach values, such as a Modbus line or a BACnet network. Derive from it to add another protocol.

A `PointSource` never makes two calls at the same time, and makes them on a background thread.

| Property | Type | About |
|---|---|---|
| `Name` | `string` |  |
| `PollInterval` | `TimeSpan` | Time from the start of one round of reading to the next, for points without a `PointDefinition.PollSeconds` of their own. |

| Method | About |
|---|---|
| `void Close()` | Lets go of ports and sockets. A later read opens them again. |
| `object ParseAddress(string address)` | Turns the text of an address into what `PointConnection.ReadAsync` gets. |
| `Task<IReadOnlyList<PointReading>> ReadAsync(IReadOnlyList<object> addresses, CancellationToken cancellation)` | Reads addresses made by `PointConnection.ParseAddress`. Returns one reading for each, in the same order. Throws when nothing can be reached. |
| `Task WriteAsync(object address, double? value, CancellationToken cancellation)` | Writes a value, or null to give back control where the protocol knows that. Returns once the device has confirmed it. |


## PointDefinition

`sealed record PointDefinition`

Describes a point: what it is called, which connection has it, and where it is there.

| Constructor | About |
|---|---|
| `PointDefinition(string Name, string Connection, string Address)` | Describes a point: what it is called, which connection has it, and where it is there. |

| Property | Type | About |
|---|---|---|
| `Address` | `string` | Where the value is, in the words of that connection: "holding 100 float32" for Modbus, "analog-input 3" for BACnet. |
| `Connection` | `string` | Name of the connection that reads it. |
| `Description` | `string?` |  |
| `Device` | `string?` | Tag of the device on a drawing that the value belongs to, such as "-B1". |
| `Format` | `string` | .NET number format of the value. "'On';'On';'Off'" writes words for a state. |
| `Name` | `string` | Unique name, such as "Suction pressure". Components refer to it. |
| `Offset` | `double` |  |
| `PollSeconds` | `double?` | Seconds from one reading to the next, for a value that has to be read more or less often than the others. Null takes that of the connection. Without a signal, and after a write, it is read at the pace of the connection. |
| `Scale` | `double` | The value is what the device sends, times this, plus `PointDefinition.Offset`. |
| `States` | `IReadOnlyDictionary<int, string>?` | Names of the numbers that a device sends for its states, such as 3 for "Defrost". A number that is not in it shows as a number. |
| `Unit` | `string?` |  |
| `Writable` | `bool` | Whether `PointSource.WriteAsync` may change it. Off unless set, so that nothing is written by mistake. |


## PointFile

`sealed record PointFile`

Connections and points as a JSON file, so that a site can be set up without changing the app.

| Constructor | About |
|---|---|
| `PointFile(IReadOnlyList<ConnectionSettings> Connections, IReadOnlyList<PointDefinition> Points)` | Connections and points as a JSON file, so that a site can be set up without changing the app. |

| Property | Type | About |
|---|---|---|
| `Connections` | `IReadOnlyList<ConnectionSettings>` |  |
| `Points` | `IReadOnlyList<PointDefinition>` |  |

| Method | About |
|---|---|
| `PointSource CreateSource(SynchronizationContext? context = null)` | A source with these connections and points. It reads nothing until `PointSource.Start`. |
| `PointFile Load(string path)` (static) |  |
| `PointFile Parse(string json)` (static) |  |
| `void Save(string path)` |  |
| `string ToJson()` |  |


## PointReading

`record struct PointReading`

What a connection read for one point: a value, or the reason there is none.

| Constructor | About |
|---|---|
| `PointReading(double Value, string? Error = null)` | What a connection read for one point: a value, or the reason there is none. |

| Property | Type | About |
|---|---|---|
| `Error` | `string?` |  |
| `Value` | `double` |  |

| Method | About |
|---|---|
| `PointReading Failed(string error)` (static) |  |


## PointSource

`sealed class PointSource`

The common source of live values. It holds named points from any number of connections, reads them in the background and keeps them up to date, so that a component needs only a name and never knows the protocol.

Make it and use it on the user interface thread: values change and events are raised there.

| Constructor | About |
|---|---|
| `PointSource(SynchronizationContext? context = null)` | `context`: Where values change. Null takes the current one, which is the user interface thread in an app with a window. |

| Property | Type | About |
|---|---|---|
| `Connections` | `ReadOnlyObservableCollection<ConnectionStatus>` |  |
| `IsRunning` | `bool` |  |
| `Item` | `DataPoint` |  |
| `Points` | `ReadOnlyObservableCollection<DataPoint>` | Every point, in the order they were added. A table can show it. |

| Method | About |
|---|---|
| `ConnectionStatus AddConnection(PointConnection connection)` |  |
| `DataPoint AddPoint(PointDefinition definition)` | Adds a point. Its connection has to be there already. |
| `ValueTask DisposeAsync()` |  |
| `DataPoint? Find(string name)` |  |
| `Task ReleaseAsync(DataPoint point, CancellationToken cancellation = default)` | Takes back what `PointSource.WriteAsync` wrote, so that the device's own logic decides again. Only BACnet has this. |
| `void Start()` | Starts reading in the background. A connection that fails is tried again, after longer and longer pauses of up to 30 seconds. |
| `Task StopAsync()` | Stops reading and closes the connections. The points lose their signal. |
| `Task WriteAsync(DataPoint point, double value, CancellationToken cancellation = default)` | Writes a value, and returns once the device has confirmed it. The point itself changes with the next reading. This acts on real equipment: ask the operator first, and leave limits and interlocks to the controller. |

| Event | About |
|---|---|
| `Updated` | Raised after each round of a connection with the points that were read in it, also when no value changed, so that a trend gets regular readings. |


## PointsUpdatedEventArgs

`sealed class PointsUpdatedEventArgs : EventArgs`

Points of a connection that were read, or could not be, at one time.

| Constructor | About |
|---|---|
| `PointsUpdatedEventArgs(IReadOnlyList<DataPoint> points, DateTime time)` | Points of a connection that were read, or could not be, at one time. |

| Property | Type | About |
|---|---|---|
| `Points` | `IReadOnlyList<DataPoint>` |  |
| `Time` | `DateTime` |  |


## SimulatedConnection

`sealed class SimulatedConnection : PointConnection`

Made-up values, to try a screen without equipment.

Addresses: "sine 20 80 60" swings from 20 to 80 every 60 seconds, "square 10" changes between 0 and 1 every 10 seconds, and "value 5" starts at 5 and can be written.

| Constructor | About |
|---|---|
| `SimulatedConnection(string name, TimeProvider? clock = null)` | Made-up values, to try a screen without equipment. |


## SimulatedSettings

`sealed record SimulatedSettings : ConnectionSettings`

| Constructor | About |
|---|---|
| `SimulatedSettings(string Name)` |  |

