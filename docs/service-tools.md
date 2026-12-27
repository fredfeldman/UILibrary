# Panel heat, manifold gauge, registers and bus status

[All documentation](README.md)

| Part | Answers |
|---|---|
| `UiPanelHeat`, `PanelHeat` | How warm does it get in the panel, and is a fan, a cooler or a heater needed? |
| `UiManifoldGauge` | What do the pressures of a refrigeration circuit mean, and are superheat and subcooling right? |
| `UiRegisterViewer`, `RegisterBlock` | What is in the registers of a Modbus device, and in which byte order? |
| `UiBusStatus`, `DeviceStatus` | Which device on the line does not answer, or not always? |

## Panel heat

![How warm it gets in a panel, and the gauges of a circuit](images/heat-and-manifold.png)

```xml
<ui:UiPanelHeat x:Name="Heat" Label="Panel -A" />
```

```csharp
var box = new PanelBox(Width: 800, Height: 2000, Depth: 400) { IsAgainstWall = true };       // millimeters
Heat.Heat = new PanelHeat(box, outside: 35, maximumInside: 45,                                // °C
    new HeatSource("Drive", 260),                                                             // watts at full load
    new HeatSource("Contactor", 6) { Count = 6, Load = 70 })                                  // on for 70 % of the time
{
    Airflow = 60,                                                                             // m³/h, or Cooling = 300 watts
    Humidity = 45, ColdestOutside = 5,                                                        // looks for condensation too
};
```

| Property | Gives |
|---|---|
| `Inside` | The temperature in the panel after hours at full load |
| `NeededAirflow`, `NeededCooling` | The fan or the cooler that is just enough |
| `NeededHeating` | The heater against condensation, and against frost when there is a `MinimumInside` |
| `Check()` | What is wrong and what helps, in words. The control shows it |

- **Watts:** take the power loss or heat dissipation of the data sheets. The rated power is something else: a drive of 11 kW gives off a few hundred watts.
- **Allowed inside:** the lowest temperature that a device in the panel is made for. Many lose power above 40 °C.
- **Walls:** each square meter gives off 5.5 W for each kelvin. That is usual for painted sheet steel in still air. Set `Transfer` for other materials, with the number of the maker.
- **Surface:** `CoveredSides`, `IsAgainstWall` and `IsTopCovered` tell what stands against it. A covered side counts less, the top counts more, and the bottom does not count.
- **Condensation:** the panel breathes, so the air in it gets as damp as the air around it. The heater keeps the inside `DewMargin`, 5 K, above the dew point when it is as cold as `ColdestOutside`.
- `Measured` is for a sensor in the panel, to compare with the estimate.

> This is an estimate with one temperature for the whole panel. Near the top it is warmer, and a device above a drive gets more than others. It does not replace the verification that a standard asks for, such as IEC 61439 with IEC TR 60890.

### From a project

```csharp
project.SetPart(drive.Key, project.Index.PartOf(drive) with { HeatLoss = 260 });              // or HeatLoss of its DeviceDefinition
var known = ProjectHeat.Of(project.Index);
Heat.Heat = new PanelHeat(box, 35, 45, known.Sources);
Missing.ItemsSource = known.Unknown;                                                          // nobody entered their heat
```

It takes the components on the plate and in the door. Show `Unknown` to the user, as the estimate is too low without them. The devices of the library have no heat of their own: it depends on the product.

## Manifold gauge

```xml
<ui:UiManifoldGauge Label="Circuit 1" Refrigerant="R134a" LowPressure="{Binding Suction}" HighPressure="{Binding Liquid}"
                    SuctionTemperature="{Binding SuctionLine}" LiquidTemperature="{Binding LiquidLine}" SuperheatFrom="5" SuperheatTo="12" />
```

- What you give it is in bar **absolute** and °C, as in the [refrigeration cycle](instruments.md#refrigeration-cycle). Most sensors count from the pressure of the air: add 1.013.
- What it shows counts from the pressure of the air, as service gauges do. `Reference="Absolute"` changes that, and `AirPressure` is for places high above the sea.
- The inner ring has the temperatures of the refrigerant: of the last drop at the low side, and of the first bubble at the high side. For blends these differ at the same pressure.
- `Superheat`, `Subcooling`, `EvaporatingTemperature`, `CondensingTemperature` and `PressureRatio` are there for your code.
- Without superheat it warns at once. For other limits set `SuperheatFrom`, `SuperheatTo`, `SubcoolingFrom` and `SubcoolingTo`. The right ones depend on the plant.
- When both sides have the same pressure it says that the plant stands still, and judges nothing.
- `Units="UnitedStates"` shows psig and °F.

## Registers

![Registers in every byte order, and the devices of a line](images/registers-and-bus.png)

The standard for Modbus does not say how a number is put into two registers. So makers differ, and manuals often leave it out. Read the registers as they are, enter what the display of the device shows, and see which way fits:

```xml
<ui:UiRegisterViewer x:Name="Registers" Label="Energy meter" Expected="21.5" />
```

```csharp
var line = new ModbusTcpSettings("line", "192.168.1.20") { Unit = 5 }.CreateConnection();
Registers.Block = await ((ModbusConnection)line).ReadRegistersAsync(ModbusArea.HoldingRegister, start: 100, count: 16);
PointAddress.Text = Registers.SelectedAddress?.ToText();     // "holding 100 float32 swapped", as a file of points wants it
```

| To | Do |
|---|---|
| Choose a register | Click it, or press the up and down arrows |
| Choose a way to read it | Click the value, or press the left and right arrows |
| Copy the address | Ctrl+C |

- `Expected` marks each value that fits, also in tenths, hundredths and thousandths for whole numbers. `Matches` has them all, the likeliest first. `Tolerance` is how far off they may be.
- Often two ways fit: a swapped number also looks nearly right one register further on without swapping. Then compare with more digits, or with a second value of the device. Registers that changed since the last reading get a mark, which helps too.
- Registers count from 0, as they are sent. The register 40101 of a manual is number 100.
- `RegisterBlock` does the same without the control: `Read` and `Find`.
- A device refuses the whole question when one of the registers does not exist. Ask for fewer then.
- A `PointSource` may read from the same connection meanwhile. The questions wait for each other.

## Bus status

```xml
<ScrollViewer><ui:UiBusStatus x:Name="Bus" Label="RS-485 line 1" SlowAfter="200" /></ScrollViewer>
```

```csharp
var status = source.AddConnection(line);                     // a PointSource
Bus.Devices = status.Devices;                                // fills as devices are asked
```

A Modbus or BACnet connection counts for each of its devices how long the answers take and how many questions have none. The control shows the last 60 questions: a column for each answer, and two red marks where there was none.

| It says | When |
|---|---|
| Does not answer | The last question had no good answer. It shows why |
| Answers not always | More than `MaximumFailures`, 5 %, of the last questions had none. A loose wire, a missing end resistor or two devices with one address can be the reason |
| Slow | The mean is above `SlowAfter`, in milliseconds. Without it nothing is slow |

- A device that says no, such as for a wrong address, still answers.
- A question that is repeated counts again, so a line with faults shows here before values get lost.
- A device that does not answer is asked less often, and its numbers move slowly.
- Give devices a name that people know: `status.Devices` has a `DeviceStatus` for each, with a `Name` to set.
- For other equipment, make your own `DeviceStatus` and call `AddAnswer` and `AddFailure`. A connection of your own calls `Report`.
