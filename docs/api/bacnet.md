# UILibrary.Data.Bacnet

Made from the code by `tools/ApiDocs`; do not edit. [All documentation](../README.md)

| Type | About |
|---|---|
| [`BacnetAddress`](#bacnetaddress) | Where a BACnet value is: a property of an object of a device. |
| [`BacnetConnection`](#bacnetconnection) | Reads and writes BACnet/IP devices as a client. |
| [`BacnetDevice`](#bacnetdevice) | A device that answered a search. |
| [`BacnetIpSettings`](#bacnetipsettings) | BACnet/IP: controllers on the network, and those behind a BACnet router. |
| [`BacnetObject`](#bacnetobject) | An object that a device lists. |

## BacnetAddress

`sealed record BacnetAddress`

Where a BACnet value is: a property of an object of a device.

| Constructor | About |
|---|---|
| `BacnetAddress(int ObjectType, int Instance)` | Where a BACnet value is: a property of an object of a device. |

| Property | Type | About |
|---|---|---|
| `Device` | `int?` | Instance number of the device. Null takes the connection's host. |
| `Instance` | `int` |  |
| `ObjectType` | `int` |  |
| `Property` | `int` | Number of the property. 85 is the present value. |

| Method | About |
|---|---|
| `BacnetAddress Parse(string text)` (static) | Reads "[device N] type instance [property N]". The type is a name such as "analog-input", its short form "ai", or "object N" for any other number. |
| `string ToText()` | The address in the words of `BacnetAddress.Parse`. |


## BacnetConnection

`sealed class BacnetConnection : PointConnection`

Reads and writes BACnet/IP devices as a client. It asks for values in every round and does not subscribe to changes.

| Method | About |
|---|---|
| `Task<IReadOnlyList<BacnetDevice>> FindDevicesAsync(TimeSpan wait, CancellationToken cancellation = default)` | Asks all devices on the network to report, and collects the answers. Do not call it while a source reads this connection. |
| `Task<IReadOnlyList<BacnetObject>> ListObjectsAsync(int? device = null, CancellationToken cancellation = default)` | Lists what a device has, with the names and units that it gives, so that its points need not be typed. This can take some seconds. Do not call it while a source reads this connection. |


## BacnetDevice

`sealed record BacnetDevice`

A device that answered a search.

| Constructor | About |
|---|---|
| `BacnetDevice(int Instance, string Address, int Vendor)` | A device that answered a search. |

| Property | Type | About |
|---|---|---|
| `Address` | `string` | Its IP address and port, and its place behind a router. |
| `Instance` | `int` | Its number, for "device N" in an address. |
| `Vendor` | `int` |  |


## BacnetIpSettings

`sealed record BacnetIpSettings : ConnectionSettings`

BACnet/IP: controllers on the network, and those behind a BACnet router.

| Constructor | About |
|---|---|
| `BacnetIpSettings(string Name)` | BACnet/IP: controllers on the network, and those behind a BACnet router. |

| Property | Type | About |
|---|---|---|
| `Broadcast` | `string` | Where to send the search. With several network adapters, give the broadcast address of the right one, such as "192.168.1.255". |
| `Devices` | `IReadOnlyDictionary<int, string>` | Hosts of devices by instance number. A device that is not listed is searched for with a broadcast. |
| `Host` | `string?` | The controller for addresses without a device: "192.168.1.30", or with a port "192.168.1.30:47809". |
| `LocalPort` | `int?` | UDP port of this computer. Null takes 47808 when devices have to be searched for, as they answer there, or else any free one. |
| `TimeoutSeconds` | `double` |  |
| `WritePriority` | `int` | Priority of what is written, from 3 (strong) to 16 (weak). At 16, the default, anything the controller decides itself wins. |


## BacnetObject

`sealed record BacnetObject`

An object that a device lists.

| Constructor | About |
|---|---|
| `BacnetObject(BacnetAddress Address, string Name)` | An object that a device lists. |

| Property | Type | About |
|---|---|---|
| `Address` | `BacnetAddress` |  |
| `Description` | `string?` |  |
| `HasValue` | `bool` | Whether a point can read it. A device also lists schedules, files, and itself. |
| `Name` | `string` | As the device calls it. Empty when it does not say. |
| `States` | `IReadOnlyDictionary<int, string>?` | Names of the states of a binary or multi-state object. |
| `Unit` | `string?` | Null when the device gives none, or one that this library does not know. |

| Method | About |
|---|---|
| `PointDefinition ToPoint(string connection, string? name = null)` | A point for this object. Give it another name when several devices use the same one. |

