# UILibrary.Data.Modbus

Made from the code by `tools/ApiDocs`; do not edit. [All documentation](../README.md)

| Type | About |
|---|---|
| [`ModbusAddress`](#modbusaddress) | Where a Modbus value is, and how its registers make a number. |
| [`ModbusArea`](#modbusarea) |  |
| [`ModbusConnection`](#modbusconnection) | A Modbus line with one or more devices, over TCP or serial. |
| [`ModbusException`](#modbusexception) | The device answered that it cannot do what was asked. |
| [`ModbusRtuSettings`](#modbusrtusettings) | Modbus RTU on a serial port, such as a USB to RS-485 converter. |
| [`ModbusTcpSettings`](#modbustcpsettings) | Modbus TCP, or a gateway to a serial line. |
| [`ModbusType`](#modbustype) |  |

## ModbusAddress

`sealed record ModbusAddress`

Where a Modbus value is, and how its registers make a number.

| Constructor | About |
|---|---|
| `ModbusAddress(ModbusArea Area, int Number)` | Where a Modbus value is, and how its registers make a number. |

| Property | Type | About |
|---|---|---|
| `Area` | `ModbusArea` |  |
| `Bit` | `int` | For `ModbusType.Bit` in a register: 0 is the lowest. |
| `IsRegister` | `bool` |  |
| `Length` | `int` | Registers, or coils, that it takes up. |
| `Number` | `int` | Counted from 0, as it is sent. A manual that calls the first holding register 40001 counts from 1. |
| `Swapped` | `bool` | The register with the low part comes first. The standard leaves this open, so makers differ. |
| `SwappedBytes` | `bool` | The two bytes of each register are the other way round. Rare, and also possible for a value of one register. |
| `Type` | `ModbusType` |  |
| `Unit` | `byte?` | The device on the line. Null takes the connection's. |

| Method | About |
|---|---|
| `ModbusAddress Parse(string text)` (static) | Reads "[unit N] area number [type \| bit N] [swapped] [byteswapped]". Instead of the last two, a value of two registers can have the letters of its bytes as in many manuals: abcd, cdab, badc or dcba. A number of five or six digits, such as 40101, is taken as in manuals: the first digit is the area, and the rest counts from 1. |


## ModbusArea

`enum ModbusArea`

| Value | About |
|---|---|
| `Coil` |  |
| `DiscreteInput` |  |
| `InputRegister` |  |
| `HoldingRegister` |  |


## ModbusConnection

`sealed class ModbusConnection : PointConnection`

A Modbus line with one or more devices, over TCP or serial. Neighboring addresses are read in one request.

| Constructor | About |
|---|---|
| `ModbusConnection(string name, Func<CancellationToken, Task<Stream>> open, bool rtu = false)` | `open`: Opens the line. Called again after an error. `rtu`: The bytes of a serial line, with a checksum, instead of Modbus TCP. |

| Property | Type | About |
|---|---|---|
| `MaxGap` | `int` |  |
| `Timeout` | `TimeSpan` | How long to wait for an answer. |
| `Unit` | `byte` |  |


## ModbusException

`sealed class ModbusException : InvalidOperationException`

The device answered that it cannot do what was asked.

| Constructor | About |
|---|---|
| `ModbusException(int code)` | The device answered that it cannot do what was asked. |

| Property | Type | About |
|---|---|---|
| `Code` | `int` |  |


## ModbusRtuSettings

`sealed record ModbusRtuSettings : ConnectionSettings`

Modbus RTU on a serial port, such as a USB to RS-485 converter.

| Constructor | About |
|---|---|
| `ModbusRtuSettings(string Name, string Port)` | Modbus RTU on a serial port, such as a USB to RS-485 converter. |

| Property | Type | About |
|---|---|---|
| `Baud` | `int` |  |
| `MaxGap` | `int` | As in `ModbusTcpSettings.MaxGap`. |
| `Parity` | `Parity` |  |
| `Port` | `string` |  |
| `StopBits` | `int` | 1 or 2. Modbus asks for 2 without parity, but many devices use 1. |
| `TimeoutSeconds` | `double` |  |
| `Unit` | `byte` | The device for addresses without a unit. |


## ModbusTcpSettings

`sealed record ModbusTcpSettings : ConnectionSettings`

Modbus TCP, or a gateway to a serial line.

| Constructor | About |
|---|---|
| `ModbusTcpSettings(string Name, string Host)` | Modbus TCP, or a gateway to a serial line. |

| Property | Type | About |
|---|---|---|
| `Host` | `string` |  |
| `MaxGap` | `int` | Registers nobody asked for that may be read along to save a request. Some devices refuse to read registers they do not have, so it is 0. |
| `Port` | `int` |  |
| `Rtu` | `bool` | For a gateway that passes the serial bytes on as they are, instead of speaking Modbus TCP. |
| `TimeoutSeconds` | `double` |  |
| `Unit` | `byte` | The device for addresses without a unit. Behind a gateway, the number of the device on the serial line. |


## ModbusType

`enum ModbusType`

| Value | About |
|---|---|
| `Bit` |  |
| `Int16` |  |
| `UInt16` |  |
| `Int32` |  |
| `UInt32` |  |
| `Int64` |  |
| `UInt64` |  |
| `Float32` |  |
| `Float64` |  |

