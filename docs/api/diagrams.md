# UILibrary.Wpf.Diagrams

Made from the code by `tools/ApiDocs`; do not edit. [All documentation](../README.md)

| Type | About |
|---|---|
| [`CircuitBreakers`](#circuitbreakers) | DIN rail circuit breakers with the terminal marks of their makers. |
| [`CircuitChoice`](#circuitchoice) |  |
| [`CircuitType`](#circuittype) | What a wire is used for. |
| [`CircuitTypes`](#circuittypes) | Circuit types with display names, for a drop-down. |
| [`Contactors`](#contactors) | Three-pole contactors with the terminal marks of their makers. |
| [`ControlRelays`](#controlrelays) | Control relays, with the terminal marks of the socket they are used in. |
| [`DeviceDefinition`](#devicedefinition) | Describes a kind of device. |
| [`DeviceKind`](#devicekind) | What a device is, for code that treats kinds of devices differently. |
| [`DeviceLibrary`](#devicelibrary) | The device kinds a diagram can use. |
| [`DeviceListEntry`](#devicelistentry) | One row of `WiringDocument.DeviceList`. |
| [`DevicePickerFile`](#devicepickerfile) | Keeps what a `UiDevicePicker` remembers, the favorites, the components used last and the open groups, for the next start of an app. |
| [`DevicePickerGroup`](#devicepickergroup) | A heading in a `UiDevicePicker`. |
| [`DevicePickerItem`](#devicepickeritem) | A device in a `UiDevicePicker`. |
| [`DevicePickerMemory`](#devicepickermemory) | What a `UiDevicePicker` remembers, by device id and group name. |
| [`DeviceSearch`](#devicesearch) | Finds devices by words from their name, category, manufacturer and part number, by `DeviceDefinition.SearchWords`, and by other names people use for them. |
| [`DiagramAlignment`](#diagramalignment) | The line that `WiringDocument.Align` puts things on. |
| [`DiagramDevice`](#diagramdevice) | A device placed on the diagram. |
| [`DiagramFinder`](#diagramfinder) | Finds and replaces tags, wire numbers and texts on the drawing of a `UiWiringDiagram`. |
| [`DiagramHints`](#diagramhints) | Shown in the empty fields of the inspector: what to type, or that the selected things differ. |
| [`DiagramIssue`](#diagramissue) | A finding on a diagram. |
| [`DiagramItemEventArgs`](#diagramitemeventargs) | What the user opened with a double-click or Enter. |
| [`DiagramJson`](#diagramjson) | Saves diagrams as JSON. |
| [`DiagramMatch`](#diagrammatch) | Something that `WiringDocument.Find` found. |
| [`DiagramMatchKind`](#diagrammatchkind) |  |
| [`DiagramPrinter`](#diagramprinter) | Draws a diagram for paper: dark lines on white, at the true size of its sheet. |
| [`DiagramSelection`](#diagramselection) | What the inspector shows and edits. |
| [`DiagramSheet`](#diagramsheet) | The page a diagram is drawn on. |
| [`DiagramSheetEditor`](#diagramsheeteditor) | What the inspector shows and edits when nothing is selected: the sheet, its watermark and its legend. |
| [`DiagramState`](#diagramstate) | Everything on a diagram at one moment. |
| [`DiagramText`](#diagramtext) | A block of text on a drawing, such as a comment. |
| [`DiagramWatermark`](#diagramwatermark) | A text, a logo or both behind the drawing, fitted inside the margins. |
| [`DiagramWire`](#diagramwire) | A connection between two terminals: a wire, or a pipe on a piping drawing. |
| [`ExpansionInfo`](#expansioninfo) | A device's part in a controller's expansion chain, checked by `ExpansionRule`. |
| [`ExpansionPart`](#expansionpart) | A plug or cable that joins two devices of an expansion chain and is ordered as a part of its own. |
| [`ExpansionRole`](#expansionrole) |  |
| [`ExpansionRule`](#expansionrule) | Checks the modules chained to each controller through expansion connectors. |
| [`FuseHolders`](#fuseholders) | DIN rail fuse holders with the terminal marks of their makers. |
| [`GenericSymbols`](#genericsymbols) | Manufacturer-independent symbols with the usual terminal markings, drawn in IEC style. |
| [`IDiagramRule`](#idiagramrule) | A check on a diagram. |
| [`IssueSeverity`](#issueseverity) |  |
| [`LegendDetail`](#legenddetail) | A line of the project details, such as "Revision" and "B". |
| [`LegendDetailEditor`](#legenddetaileditor) | One line of the project details in the inspector. |
| [`MotorProtection`](#motorprotection) | Overload relays and motor protection breakers with the terminal marks of their makers. |
| [`OffPageReferences`](#offpagereferences) | The symbols that continue a wire on another sheet: an arrow-shaped flag with one terminal. |
| [`PaperChoice`](#paperchoice) | An entry of the paper list. |
| [`PaperSize`](#papersize) | A paper size, in the unit it is defined in. |
| [`PaperSizes`](#papersizes) | The standard sizes: ISO A, ANSI and ARCH. |
| [`PaperUnit`](#paperunit) |  |
| [`PartsListEntry`](#partslistentry) | One row of `WiringDocument.PartsList`: a part, how many the drawing needs and where. |
| [`PipeListEntry`](#pipelistentry) | One row of `WiringDocument.PipeList`. |
| [`PipeRule`](#piperule) | Checks pipes: arrows against the flow of a component, services that do not match and ports left open. |
| [`PipeRun`](#piperun) | What stays the same on both sides of a component in a pipe. |
| [`PipeService`](#pipeservice) | What flows in a pipe of a piping drawing. |
| [`PipeServiceChoice`](#pipeservicechoice) |  |
| [`PipeServices`](#pipeservices) | Pipe services with display names and colors. |
| [`PipingSymbols`](#pipingsymbols) | Manufacturer-independent symbols for piping drawings of refrigeration systems: compressors, heat exchangers, vessels, pumps, valves, line components, fittings and instruments. |
| [`PortFlow`](#portflow) | Which way the fluid goes at a pipe port. |
| [`Potential`](#potential) | Terminals that are one electrical potential on a diagram, and the wires between them. |
| [`PowerSupplies`](#powersupplies) | Single-phase and three-phase 24 V DC power supplies with the terminal marks of their makers. |
| [`ProjectLegend`](#projectlegend) | A box in a corner of the sheet with project details, the symbols used and the wire colors used. |
| [`RefrigerationSymbols`](#refrigerationsymbols) | Manufacturer-independent symbols for industrial refrigeration panels: sensors, field switches, current transformers, valves, fans, heaters, and the protection, starters and instruments that go with them. |
| [`SheetCorner`](#sheetcorner) |  |
| [`SheetMargins`](#sheetmargins) | Distances from the edge of the page to the margin line, in millimeters. |
| [`SheetOptionChoice`](#sheetoptionchoice) |  |
| [`SheetOrientation`](#sheetorientation) |  |
| [`SheetRule`](#sheetrule) | Warns about devices, wires and texts that reach outside the sheet, devices and texts that touch the project legend, and a legend that does not fit. |
| [`SheetZones`](#sheetzones) | Columns and rows along the edge of a sheet, for cross-references. |
| [`SignalType`](#signaltype) | What a terminal carries. |
| [`StandardReference`](#standardreference) | Where a rule comes from, as its author gives it. |
| [`SurgeProtectors`](#surgeprotectors) | DIN rail surge protectors with the terminal marks and the internal circuit of their makers. |
| [`SymbolDrawing`](#symboldrawing) | A drawing of a device: path data in device coordinates, and an optional text inside it. |
| [`SymbolStyle`](#symbolstyle) |  |
| [`TerminalBlocks`](#terminalblocks) | DIN rail terminal blocks with the internal circuit their makers show. |
| [`TerminalChoiceRule`](#terminalchoicerule) | Checks `DeviceDefinition.TerminalChoices`: exactly one terminal of each group has a wire. |
| [`TerminalDefinition`](#terminaldefinition) | One connection point of a device. |
| [`TerminalListEntry`](#terminallistentry) | One row of `WiringDocument.TerminalList`. |
| [`TerminalRef`](#terminalref) |  |
| [`TerminalSide`](#terminalside) | The side of a device a terminal sits on. |
| [`TimeRelays`](#timerelays) | Time relays with the terminal marks of their makers. |
| [`UiDevicePicker`](#uidevicepicker) | The components for a `UiWiringDiagram`, with pictures, groups that open and close, a search, a filter by manufacturer, favorites and those used last. |
| [`UiDeviceSymbol`](#uidevicesymbol) | A small picture of a device's symbol, scaled to fit. |
| [`UiDiagramInspector`](#uidiagraminspector) | The settings of what is selected in a `UiWiringDiagram`, the checks, and the sheet when nothing is selected. |
| [`UiPartsList`](#uipartslist) | Table with the parts of a drawing (BOM). |
| [`UiWiringDiagram`](#uiwiringdiagram) | Wiring-diagram editor: a device list, a drawing surface and an inspector. |
| [`WatermarkImage`](#watermarkimage) | A PNG or JPEG for a watermark. |
| [`WatermarkLayout`](#watermarklayout) | How a text and a logo share the page when both are on. |
| [`WatermarkLogo`](#watermarklogo) | The logo of a watermark. |
| [`WatermarkText`](#watermarktext) | The text of a watermark. |
| [`WatermarkTexts`](#watermarktexts) | Ready-made watermark texts. |
| [`WireColor`](#wirecolor) |  |
| [`WireColorProfile`](#wirecolorprofile) | Gives each circuit type a color. |
| [`WireColors`](#wirecolors) | Conductor colors, by IEC 60757 code. |
| [`WireListEntry`](#wirelistentry) | One row of `WiringDocument.WireList`. |
| [`WirePath`](#wirepath) | Places a wire was moved to by hand. |
| [`WireSize`](#wiresize) | A conductor size in the unit it was specified in. |
| [`WireSizeUnit`](#wiresizeunit) |  |
| [`WiringDiagramSurface`](#wiringdiagramsurface) | Draws the diagram of a `UiWiringDiagram` and turns mouse and keyboard input into edits. |
| [`WiringDocument`](#wiringdocument) | The devices, wires and texts of a diagram, with undo. |

## CircuitBreakers

`static class CircuitBreakers`

DIN rail circuit breakers with the terminal marks of their makers.

The marks and the place of the neutral were read from the makers' circuit diagrams; see docs/wiring-devices.md. The terminal ids of the poles are those of the generic circuit breakers. Siemens marks both ends of the neutral N, so the lower one has the id "N2".

| Property | Type | About |
|---|---|---|
| `All` (static) | `IReadOnlyList<DeviceDefinition>` |  |


## CircuitChoice

`sealed record CircuitChoice`

| Constructor | About |
|---|---|
| `CircuitChoice(CircuitType Type, string Name)` |  |

| Property | Type | About |
|---|---|---|
| `Name` | `string` |  |
| `Type` | `CircuitType` |  |


## CircuitType

`enum CircuitType`

What a wire is used for. Kept apart from its color, which follows from a `WireColorProfile`.

| Value | About |
|---|---|
| `Unspecified` |  |
| `Power` |  |
| `AcControl` |  |
| `DcControl` |  |
| `Neutral` |  |
| `ProtectiveEarth` |  |
| `ExternallyPowered` | AC that stays live when the panel's disconnect is off. |
| `DcGrounded` | The side of a DC circuit that is connected to ground, often 0 V. |
| `ExternallyPoweredDc` | DC that stays live when the panel's disconnect is off. |
| `ExternallyPoweredNeutral` | The grounded wire of a circuit that stays live when the panel's disconnect is off. |


## CircuitTypes

`static class CircuitTypes`

Circuit types with display names, for a drop-down.

| Property | Type | About |
|---|---|---|
| `All` (static) | `IReadOnlyList<CircuitChoice>` |  |


## Contactors

`static class Contactors`

Three-pole contactors with the terminal marks of their makers.

The marks and the order of the contacts were read from the makers' circuit diagrams; see docs/wiring-devices.md. The terminal ids are those of the generic contactor, so a diagram means the same with either.

| Property | Type | About |
|---|---|---|
| `All` (static) | `IReadOnlyList<DeviceDefinition>` |  |


## ControlRelays

`static class ControlRelays`

Control relays, with the terminal marks of the socket they are used in.

The marks were read from the makers' circuit diagrams; see docs/wiring-devices.md. A terminal id is the mark on the socket, because wire lists print it. Sockets number the same relay in two ways, 11-12-14 or 9-1-5, and 12 and 14 are in both with another meaning. So a relay with each kind of socket is a device of its own, and only those with 11-12-14 fit the generic changeover relay.

| Property | Type | About |
|---|---|---|
| `All` (static) | `IReadOnlyList<DeviceDefinition>` |  |


## DeviceDefinition

`sealed record DeviceDefinition`

Describes a kind of device. A new device needs only one of these: without a `DeviceDefinition.Symbol` it is drawn as a box with numbered terminals, and its size and terminal positions are worked out from the terminal list.

| Constructor | About |
|---|---|
| `DeviceDefinition(string Id, string Name, string Category, IReadOnlyList<TerminalDefinition> Terminals)` | Describes a kind of device. A new device needs only one of these: without a `DeviceDefinition.Symbol` it is drawn as a box with numbered terminals, and its size and terminal positions are worked out from the terminal list. |

| Property | Type | About |
|---|---|---|
| `AlternativeSymbols` | `IReadOnlyDictionary<SymbolStyle, SymbolDrawing>?` | Other drawings of the same device, by style. They share its size and terminals, so changing the style never moves a wire. A style that is not listed uses `DeviceDefinition.Symbol`. |
| `Category` | `string` |  |
| `Expansion` | `ExpansionInfo?` |  |
| `HeatLoss` | `double?` | What it gives off as heat at full load, in watts, from the data sheet. Null when it is not known. See `ProjectHeat`. |
| `Height` | `double?` |  |
| `Id` | `string` |  |
| `IsOnPlate` | `bool` | False for what is normally out on the machine, in the pipes or in the door, and so not on the mounting plate. |
| `JoinedTerminals` | `IReadOnlyList<IReadOnlyList<string>>` | Groups of terminal ids that a conductor inside the device joins for good, such as the two ends of a feed-through terminal. Leave out what can open or drops a voltage: contacts, disconnects, fuses and coils. |
| `Kind` | `DeviceKind` | What the device is. Worked out for the library's own devices; set it on yours. |
| `Manufacturer` | `string?` |  |
| `Name` | `string` |  |
| `Notes` | `string?` |  |
| `PartNumber` | `string?` |  |
| `PipeRun` | `PipeRun` | What a pipe keeps when it goes through this component. |
| `PipingComponents` | `IReadOnlyList<string>` | For a wiring device: ids of the piping components that it can be, such as "pipe-valve-solenoid" for a solenoid valve of a make. See `PipingLink`. |
| `Place` | `MountingPlace` | Where it normally is. Buttons, selectors and pilot lamps are on the door. |
| `PoweredParts` | `IReadOnlyList<PoweredPart>?` | For a piping component: what of it needs wiring. Null leaves it to `PipingLink`, which knows the general symbols. |
| `SearchWords` | `string?` | Other words that `DeviceSearch` finds it by, with spaces between them. |
| `Size` | `Size` |  |
| `Sizes` | `IReadOnlyList<PhysicalSize>?` | Outline sizes for the panel layout, the usual one first. Null has `PhysicalData` guess one. |
| `Source` | `string?` | Document the terminals were taken from. |
| `Symbol` | `string?` | Path data for the symbol, in device coordinates with (0,0) at the top left. Null draws a box. |
| `SymbolAccent` | `string?` | Path data for parts to fill with a darker tone. See `SymbolDrawing.Accent`. |
| `SymbolBody` | `string?` | Path data for areas of the symbol to fill. See `SymbolDrawing.Body`. |
| `SymbolPipe` | `string?` | Path data for pipe inside the symbol, such as a tee. It takes the color of the pipe that is joined. |
| `SymbolText` | `string?` | Text inside the symbol, such as "M". |
| `SymbolTextPosition` | `Point?` | Center of `DeviceDefinition.SymbolText`. Null uses the center of the device. |
| `TagPrefix` | `string` | Letter for new tags, e.g. "K" gives -K1, -K2. |
| `TerminalChoices` | `IReadOnlyList<IReadOnlyList<string>>` | Groups of terminal ids of which exactly one gets a wire, such as two earths that must not be used together. Checked by `TerminalChoiceRule`. |
| `Terminals` | `IReadOnlyList<TerminalDefinition>` |  |
| `Width` | `double?` | Null works the size out from the terminals. |

| Method | About |
|---|---|
| `SymbolDrawing? DrawingFor(SymbolStyle style)` | The drawing for a style, or null for a box. |
| `TerminalDefinition? FindTerminal(string id)` |  |
| `IEnumerable<string> JoinedTo(string terminalId)` | The other terminals that are joined to this one inside the device. |
| `Point PositionOf(TerminalDefinition terminal)` | The terminal's position relative to the device's top-left corner. |

| Constant or field | About |
|---|---|
| `Pitch` | Spacing between terminals, and between a terminal and the end of its side. Value: `20`. |


## DeviceKind

`enum DeviceKind`

What a device is, for code that treats kinds of devices differently. The `DeviceDefinition.Category` is only a heading for lists.

| Value | About |
|---|---|
| `Other` |  |
| `Drive` | A variable speed drive. |
| `Controller` | A controller, or a module for one. |
| `Compressor` |  |
| `Valve` |  |
| `TerminalBlock` |  |
| `Contact` | A contact drawn apart from its relay, which shares the relay's tag. |
| `PressureTransmitter` |  |
| `Sensor` |  |
| `FieldSwitch` |  |
| `Load` |  |
| `Operator` | A button, selector or the like, for the door. |
| `OffPageReference` | Carries a wire on to another sheet. It is no part, only a mark on the drawing. |
| `Piping` | A component of a piping drawing that is none of the others. |


## DeviceLibrary

`sealed class DeviceLibrary`

The device kinds a diagram can use. `DeviceLibrary.CreateDefault` has the generic symbols, the refrigeration panel symbols, contactors, overload relays, motor breakers, control relays, time relays, power supplies, fuse holders, terminal blocks, circuit breakers and surge protectors of named makes, and the off-page references. `DeviceLibrary.Add` puts in your own.

| Property | Type | About |
|---|---|---|
| `Definitions` | `ReadOnlyObservableCollection<DeviceDefinition>` | Raises change events, so an open device list shows additions at once. |

| Method | About |
|---|---|
| `void Add(DeviceDefinition definition)` | Adds a definition. Ids are unique, because saved diagrams refer to them. |
| `DeviceLibrary CreateDefault()` (static) |  |
| `DeviceLibrary CreatePiping()` (static) | The components for piping drawings, apart from the wiring devices so that neither list gets in the way of the other. A drawing that needs both can `DeviceLibrary.Add` the one to the other: no id is in both. |
| `DeviceDefinition? Find(string id)` |  |


## DeviceListEntry

`sealed class DeviceListEntry`

One row of `WiringDocument.DeviceList`.

| Property | Type | About |
|---|---|---|
| `Category` | `string` |  |
| `Id` | `string` |  |
| `Manufacturer` | `string?` |  |
| `Name` | `string` |  |
| `PartNumber` | `string?` |  |
| `Tag` | `string` |  |


## DevicePickerFile

`static class DevicePickerFile`

Keeps what a `UiDevicePicker` remembers, the favorites, the components used last and the open groups, for the next start of an app.

| Method | About |
|---|---|
| `DevicePickerMemory? Load(string? path)` (static) | Null when there is nothing to go by, or nothing readable: it is a convenience, so a damaged file is no reason to stop. |
| `void Save(string? path, DevicePickerMemory memory)` (static) |  |


## DevicePickerGroup

`sealed class DevicePickerGroup`

A heading in a `UiDevicePicker`.

| Constructor | About |
|---|---|
| `DevicePickerGroup(string name)` | A heading in a `UiDevicePicker`. |

| Property | Type | About |
|---|---|---|
| `Count` | `int` |  |
| `IsOpen` | `bool` |  |
| `Name` | `string` |  |
| `Title` | `string` | The name that the user sees. The groups of the control itself can have it in another language. |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## DevicePickerItem

`sealed record DevicePickerItem`

A device in a `UiDevicePicker`.

| Constructor | About |
|---|---|
| `DevicePickerItem(string Group, DeviceDefinition Device, string Detail, bool IsFavorite)` | A device in a `UiDevicePicker`. |

| Property | Type | About |
|---|---|---|
| `Detail` | `string` |  |
| `Device` | `DeviceDefinition` |  |
| `Group` | `string` |  |
| `IsFavorite` | `bool` |  |
| `TerminalText` | `string` | How many terminals it has, or ports when all are for pipes. |


## DevicePickerMemory

`sealed record DevicePickerMemory`

What a `UiDevicePicker` remembers, by device id and group name. An app can save it as it is.

| Constructor | About |
|---|---|
| `DevicePickerMemory(IReadOnlyList<string> Favorites, IReadOnlyList<string> Recent, IReadOnlyList<string> OpenGroups)` | What a `UiDevicePicker` remembers, by device id and group name. An app can save it as it is. |

| Property | Type | About |
|---|---|---|
| `Empty` (static) | `DevicePickerMemory` |  |
| `Favorites` | `IReadOnlyList<string>` |  |
| `OpenGroups` | `IReadOnlyList<string>` |  |
| `Recent` | `IReadOnlyList<string>` |  |


## DeviceSearch

`static class DeviceSearch`

Finds devices by words from their name, category, manufacturer and part number, by `DeviceDefinition.SearchWords`, and by other names people use for them.

| Method | About |
|---|---|
| `int? Score(DeviceDefinition device, string? search)` (static) | How well a device matches, 0 being best. Null when a word is nowhere to be found. |


## DiagramAlignment

`enum DiagramAlignment`

The line that `WiringDocument.Align` puts things on.

| Value | About |
|---|---|
| `Left` |  |
| `Center` |  |
| `Right` |  |
| `Top` |  |
| `Middle` |  |
| `Bottom` |  |


## DiagramDevice

`sealed record DiagramDevice`

A device placed on the diagram.

| Constructor | About |
|---|---|
| `DiagramDevice(string Id, DeviceDefinition Definition, Point Position, string Tag)` | A device placed on the diagram. |

| Property | Type | About |
|---|---|---|
| `Bounds` | `Rect` |  |
| `Definition` | `DeviceDefinition` |  |
| `Id` | `string` |  |
| `Position` | `Point` | Top-left corner, in diagram units. |
| `Rotation` | `int` | Turned clockwise by 0, 90, 180 or 270 degrees. `DiagramDevice.Position` stays the top-left corner of what is seen. |
| `Size` | `Size` | The size as it is seen: a quarter turn swaps width and height. |
| `Tag` | `string` | Reference designation, such as "-K1". |

| Method | About |
|---|---|
| `Point PositionOf(TerminalDefinition terminal)` |  |
| `TerminalSide SideOf(TerminalDefinition terminal)` | The side a terminal is on as it is seen. |


## DiagramFinder

`sealed class DiagramFinder`

Finds and replaces tags, wire numbers and texts on the drawing of a `UiWiringDiagram`. The bar above the drawing shows it.

| Property | Type | About |
|---|---|---|
| `Current` | `DiagramMatch?` | The match that is selected on the drawing. |
| `IsOpen` | `bool` | Whether the bar shows. |
| `MatchCase` | `bool` |  |
| `Matches` | `IReadOnlyList<DiagramMatch>` |  |
| `Message` | `string` | What the last search or replacement did, such as "2 of 5". |
| `Replacement` | `string` |  |
| `Text` | `string` | What to look for. Setting it shows the first match. |

| Method | About |
|---|---|
| `void FindNext()` |  |
| `void FindPrevious()` |  |
| `void Replace()` | Replaces the match that is selected, and goes to the next one. A tag changes on every symbol that has it, such as the coil and contacts of a relay, and a number on every wire that has it. |
| `void ReplaceAll()` |  |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## DiagramHints

`sealed record DiagramHints`

Shown in the empty fields of the inspector: what to type, or that the selected things differ.

| Constructor | About |
|---|---|
| `DiagramHints(string? Tag, string? Rotation, string? Number, string? Circuit, string? Voltage, string? Size, string? Color, string? Length, string? Service, string? PipeSize, string? FontSize, string? Width)` | Shown in the empty fields of the inspector: what to type, or that the selected things differ. |

| Property | Type | About |
|---|---|---|
| `Circuit` | `string?` |  |
| `Color` | `string?` |  |
| `FontSize` | `string?` |  |
| `Length` | `string?` |  |
| `Number` | `string?` |  |
| `PipeSize` | `string?` |  |
| `Rotation` | `string?` |  |
| `Service` | `string?` |  |
| `Size` | `string?` |  |
| `Tag` | `string?` |  |
| `Voltage` | `string?` |  |
| `Width` | `string?` |  |


## DiagramIssue

`sealed record DiagramIssue`

A finding on a diagram.

| Constructor | About |
|---|---|
| `DiagramIssue(IssueSeverity Severity, string Message, IReadOnlyList<string> ItemIds)` | A finding on a diagram. |

| Property | Type | About |
|---|---|---|
| `ItemIds` | `IReadOnlyList<string>` | Ids of the devices and wires it concerns. |
| `Message` | `string` |  |
| `Reference` | `StandardReference?` |  |
| `Severity` | `IssueSeverity` |  |


## DiagramItemEventArgs

`sealed class DiagramItemEventArgs : EventArgs`

What the user opened with a double-click or Enter. One of the three is set.

| Constructor | About |
|---|---|
| `DiagramItemEventArgs(string id, DiagramState state)` | What the user opened with a double-click or Enter. One of the three is set. |

| Property | Type | About |
|---|---|---|
| `Device` | `DiagramDevice?` |  |
| `Id` | `string` |  |
| `Text` | `DiagramText?` |  |
| `Wire` | `DiagramWire?` | A wire or a pipe. |


## DiagramJson

`static class DiagramJson`

Saves diagrams as JSON. Devices are stored by the id of their definition, so loading needs a library that has them.

| Method | About |
|---|---|
| `WiringDocument Load(string json, DeviceLibrary library)` (static) |  |
| `string Save(WiringDocument document)` (static) |  |


## DiagramMatch

`sealed record DiagramMatch`

Something that `WiringDocument.Find` found.

| Constructor | About |
|---|---|
| `DiagramMatch(string Id, DiagramMatchKind Kind, string Value)` | Something that `WiringDocument.Find` found. |

| Property | Type | About |
|---|---|---|
| `Id` | `string` | Id of the device, wire or text. |
| `Kind` | `DiagramMatchKind` |  |
| `Value` | `string` | The whole tag, number or text. |


## DiagramMatchKind

`enum DiagramMatchKind`

| Value | About |
|---|---|
| `Tag` |  |
| `WireNumber` |  |
| `Text` |  |


## DiagramPrinter

`static class DiagramPrinter`

Draws a diagram for paper: dark lines on white, at the true size of its sheet.

| Method | About |
|---|---|
| `FrameworkElement CreatePage(WiringDocument document, SheetZones? zones = null, Func<DiagramDevice, string?>? deviceNote = null)` (static) | A page to add to a document that is printed. A diagram without a sheet gets a page around everything on it. Call it on a user interface thread; the page does not follow later edits. |
| `void WriteDxf(WiringDocument document, Stream target, SheetZones? zones = null, Func<DiagramDevice, string?>? deviceNote = null)` (static) | Writes the drawing for a CAD program, as DXF of version R12. One unit is 1 mm. Wires, devices, wire numbers and so on are on layers of their own. Fills, line widths and a logo are left out, a striped wire has its first color, and all colors are the nearest numbered ones. Call it on a user interface thread. |
| `void WriteSvg(WiringDocument document, Stream target, SheetZones? zones = null, Func<DiagramDevice, string?>? deviceNote = null)` (static) | Writes the drawing as an SVG picture at its true size, which stays sharp at any scale and can be edited. Texts stay texts, and wires, devices and so on are groups of their own. Call it on a user interface thread. |


## DiagramSelection

`sealed class DiagramSelection`

What the inspector shows and edits. With several things of one kind selected, a property has the value that they share, and setting it changes all of them. Each change made through it is one undo step.

| Property | Type | About |
|---|---|---|
| `Circuit` | `CircuitType?` |  |
| `ColorOverride` | `string?` | The wire's own color code, or "" when it follows the profile. |
| `ColorText` | `string?` | The resulting color, and the profile when that decides it. |
| `Count` | `int` |  |
| `Device` | `DiagramDevice?` | The selected device, when it is the only thing selected. |
| `Devices` | `IReadOnlyList<DiagramDevice>` | All selected devices. |
| `EndsText` | `string?` |  |
| `HasDevice` | `bool` |  |
| `HasDevices` | `bool` |  |
| `HasPath` | `bool` | Whether part of a selected wire was moved by hand. |
| `HasPipe` | `bool` |  |
| `HasPipes` | `bool` | Whether pipes are selected, and no wire. |
| `HasText` | `bool` |  |
| `HasTextFrame` | `bool` |  |
| `HasTexts` | `bool` |  |
| `HasWire` | `bool` |  |
| `HasWires` | `bool` | Whether wires are selected, and no pipe. |
| `Hints` | `DiagramHints` |  |
| `Ids` | `IReadOnlySet<string>` | Ids of the selected devices, wires and texts. |
| `IsEmpty` | `bool` |  |
| `IsTextBold` | `bool` |  |
| `KeepsWireNumber` | `bool` | Whether renumbering a project leaves the number of the selected wires. Typing a number turns it on. |
| `Notes` | `string?` |  |
| `PartText` | `string?` |  |
| `PipeSize` | `string` | Free text such as "1 1/8 in". Empty means not known. |
| `Rotation` | `int?` | In degrees clockwise. |
| `Rotations` (static) | `IReadOnlyList<int>` | The choices for `DiagramSelection.Rotation`. |
| `Service` | `PipeService?` |  |
| `Size` | `string` | Text such as "1.5 mm²" or "14 AWG". Empty means not known. |
| `Source` | `string?` |  |
| `Tag` | `string` |  |
| `Text` | `DiagramText?` | The selected text, when it is the only thing selected. |
| `TextContent` | `string` |  |
| `TextFontSize` | `decimal?` |  |
| `TextWidth` | `decimal?` | Null when the text is as wide as its longest line. |
| `Texts` | `IReadOnlyList<DiagramText>` | All selected texts. |
| `Title` | `string` |  |
| `Voltage` | `decimal?` |  |
| `Wire` | `DiagramWire?` | The selected wire, when it is the only thing selected. |
| `WireLength` | `decimal?` |  |
| `WireNumber` | `string` |  |
| `Wires` | `IReadOnlyList<DiagramWire>` | All selected wires and pipes. |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## DiagramSheet

`sealed record DiagramSheet`

The page a diagram is drawn on. Its top-left corner is always the origin of the diagram, and its scale is fixed, so another size never moves or resizes a device.

| Constructor | About |
|---|---|
| `DiagramSheet(PaperSize Size, SheetOrientation Orientation = Landscape)` | The page a diagram is drawn on. Its top-left corner is always the origin of the diagram, and its scale is fixed, so another size never moves or resizes a device. |

| Property | Type | About |
|---|---|---|
| `Frame` | `Rect` | The area inside the margins, in diagram units. |
| `Margins` | `SheetMargins` |  |
| `Orientation` | `SheetOrientation` |  |
| `Page` | `Rect` | The whole page, in diagram units. |
| `Size` | `PaperSize` |  |

| Constant or field | About |
|---|---|
| `MillimetersPerUnit` | The scale of every sheet: the 20 units between two terminals are 5 mm on paper. Value: `0.25`. |


## DiagramSheetEditor

`sealed class DiagramSheetEditor`

What the inspector shows and edits when nothing is selected: the sheet, its watermark and its legend. Each change made through it is one undo step.

| Property | Type | About |
|---|---|---|
| `AreDetailsShown` | `bool` |  |
| `Color` | `string` |  |
| `Corner` | `object?` |  |
| `Corners` (static) | `IReadOnlyList<SheetOptionChoice>` |  |
| `Details` | `ObservableCollection<LegendDetailEditor>` | The project details, for editing in place. |
| `HasBoth` | `bool` |  |
| `HasLegend` | `bool` |  |
| `HasLogo` | `bool` | Without an image yet, this takes effect once a file is chosen. |
| `HasLogoImage` | `bool` |  |
| `HasSheet` | `bool` |  |
| `HasText` | `bool` |  |
| `IsCustom` | `bool` |  |
| `IsLegendShown` | `bool` |  |
| `Layout` | `object?` |  |
| `Layouts` (static) | `IReadOnlyList<SheetOptionChoice>` |  |
| `LogoAngle` | `decimal?` |  |
| `LogoError` | `string?` | Why the last file could not be used. |
| `LogoOpacity` | `decimal?` |  |
| `LogoSize` | `decimal?` |  |
| `LogoText` | `string?` |  |
| `Orientation` | `object?` |  |
| `Orientations` (static) | `IReadOnlyList<SheetOptionChoice>` |  |
| `PageHeight` | `decimal?` |  |
| `PageWidth` | `decimal?` | Width of the page as it is shown, in its own unit. Wider than high makes it landscape. |
| `Paper` | `PaperChoice?` | The listed size, "Custom" for any other, or "No sheet". |
| `Papers` | `IReadOnlyList<PaperChoice>` |  |
| `Preset` | `string?` | The ready-made text in use, if it is one. |
| `ShowDetails` | `bool` |  |
| `ShowSymbols` | `bool` |  |
| `ShowWireColors` | `bool` |  |
| `Text` | `string` |  |
| `TextAngle` | `decimal?` |  |
| `TextOpacity` | `decimal?` |  |
| `TextSize` | `decimal?` |  |
| `Unit` | `object?` | Unit of a custom size. Changing it keeps the page as large as it was. |
| `UnitSuffix` | `string` |  |
| `Units` (static) | `IReadOnlyList<SheetOptionChoice>` |  |

| Method | About |
|---|---|
| `void AddDetail()` |  |
| `bool LoadLogo(string path)` | Uses an image file as the logo. A problem with the file is reported in `DiagramSheetEditor.LogoError`. |
| `void MoveDetailUp(int index)` |  |
| `void RemoveDetail(int index)` |  |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## DiagramState

`sealed record DiagramState`

Everything on a diagram at one moment. Immutable, so undo only has to keep the earlier ones.

| Constructor | About |
|---|---|
| `DiagramState(ImmutableList<DiagramDevice> Devices, ImmutableList<DiagramWire> Wires)` | Everything on a diagram at one moment. Immutable, so undo only has to keep the earlier ones. |

| Property | Type | About |
|---|---|---|
| `ColorProfile` | `WireColorProfile` |  |
| `Devices` | `ImmutableList<DiagramDevice>` |  |
| `Empty` (static) | `DiagramState` |  |
| `Legend` | `ProjectLegend?` |  |
| `Sheet` | `DiagramSheet?` | The page to draw on. Null is an unlimited canvas. |
| `SymbolStyle` | `SymbolStyle` | Which drawing devices use when they have one for more than one style. |
| `Texts` | `ImmutableList<DiagramText>` | Comments and other texts. The last one is on top. |
| `Watermark` | `DiagramWatermark?` | Shown only when there is a `DiagramState.Sheet`, as is `DiagramState.Legend`. |
| `Wires` | `ImmutableList<DiagramWire>` |  |

| Method | About |
|---|---|
| `string ColorOf(DiagramWire wire)` | The color code: its override, or else the profile's color for a wire's circuit type or the color of a pipe's service. |
| `DiagramDevice? FindDevice(string id)` |  |
| `IReadOnlyList<Potential> FindPotentials()` | What is electrically one, through wires and through what is joined inside devices. Worked out on each call, so keep the result while using it. |
| `TerminalDefinition? FindTerminal(TerminalRef terminal)` |  |
| `string NameOf(TerminalRef terminal)` | "-K1:13", the usual way to name a terminal. |


## DiagramText

`sealed record DiagramText`

A block of text on a drawing, such as a comment. It is not a device: no wire ends at it, and it is in no list.

| Constructor | About |
|---|---|
| `DiagramText(string Id, string Text, Point Position)` | A block of text on a drawing, such as a comment. It is not a device: no wire ends at it, and it is in no list. |

| Property | Type | About |
|---|---|---|
| `Bounds` | `Rect` |  |
| `FontSize` | `double` |  |
| `HasFrame` | `bool` | Draws a box around the text, and covers what is behind it. |
| `Id` | `string` |  |
| `IsBold` | `bool` |  |
| `Position` | `Point` | Top-left corner, in diagram units. |
| `Text` | `string` | One or more lines. |
| `Width` | `double?` | Lines longer than this wrap. Null makes the block as wide as its longest line. |

| Constant or field | About |
|---|---|
| `MinFontSize` | Value: `4`. |
| `MaxFontSize` | Value: `200`. |
| `MinWidth` | Value: `20`. |
| `MaxWidth` | Value: `5000`. |
| `MaxLength` | Value: `4000`. |


## DiagramWatermark

`sealed record DiagramWatermark`

A text, a logo or both behind the drawing, fitted inside the margins. It shows only on a `DiagramSheet`.

| Property | Type | About |
|---|---|---|
| `Layout` | `WatermarkLayout` |  |
| `Logo` | `WatermarkLogo?` |  |
| `Text` | `WatermarkText?` |  |


## DiagramWire

`sealed record DiagramWire`

A connection between two terminals: a wire, or a pipe on a piping drawing.

| Constructor | About |
|---|---|
| `DiagramWire(string Id, TerminalRef From, TerminalRef To)` | A connection between two terminals: a wire, or a pipe on a piping drawing. |

| Property | Type | About |
|---|---|---|
| `Circuit` | `CircuitType` |  |
| `ColorOverride` | `string?` | IEC 60757 code from `WireColors.All` that replaces the profile's color. Null follows the profile; `DiagramState.ColorOf` gives the resulting color. |
| `From` | `TerminalRef` |  |
| `Id` | `string` |  |
| `IsPipe` | `bool` |  |
| `KeepsNumber` | `bool` | True for a number that someone chose, such as by typing it in the inspector. Renumbering a project leaves it. |
| `Length` | `double?` | Length in meters, when known. |
| `Number` | `string` |  |
| `Path` | `WirePath?` | Where the wire was moved to by hand. Null routes all of it automatically. |
| `PipeSize` | `string?` | Size of a pipe as it is specified, such as "1 1/8 in" or "DN 25". Never converted. |
| `Service` | `PipeService?` | What flows in a pipe. Null for a wire. A pipe flows from its From end to its To end. |
| `Size` | `WireSize?` |  |
| `To` | `TerminalRef` |  |
| `Voltage` | `double?` | Nominal voltage in volts, when known. |

| Method | About |
|---|---|
| `bool Touches(TerminalRef terminal)` |  |
| `bool Touches(string deviceId)` |  |


## ExpansionInfo

`sealed record ExpansionInfo`

A device's part in a controller's expansion chain, checked by `ExpansionRule`.

| Constructor | About |
|---|---|
| `ExpansionInfo(ExpansionRole Role)` | A device's part in a controller's expansion chain, checked by `ExpansionRule`. |

| Property | Type | About |
|---|---|---|
| `Cable` | `ExpansionPart?` | The part for an expansion wire with a length, such as a cable to a second row. |
| `MaxCableLength` | `double?` | The longest cable, in meters. Null does not check it. |
| `MaxModules` | `int` | Controllers: the most modules the chain may hold, power supplies included. |
| `ModulesPerSupply` | `int` | I/O modules: how many of this module one power supply can feed. |
| `Plug` | `ExpansionPart?` | The part between two devices side by side. Null lists none. |
| `Role` | `ExpansionRole` |  |
| `Source` | `string?` | Document with the rules of the chain. |
| `SupplyName` | `string?` | Controllers: what the power supply for more modules is called, for the findings. Null says "power supply". |


## ExpansionPart

`sealed record ExpansionPart`

A plug or cable that joins two devices of an expansion chain and is ordered as a part of its own.

| Constructor | About |
|---|---|
| `ExpansionPart(string Name, string? Manufacturer = null, string? PartNumber = null)` | A plug or cable that joins two devices of an expansion chain and is ordered as a part of its own. |

| Property | Type | About |
|---|---|---|
| `Manufacturer` | `string?` |  |
| `Name` | `string` |  |
| `PartNumber` | `string?` |  |


## ExpansionRole

`enum ExpansionRole`

| Value | About |
|---|---|
| `Controller` |  |
| `IoModule` |  |
| `PowerSupply` |  |


## ExpansionRule

`sealed class ExpansionRule`

Checks the modules chained to each controller through expansion connectors.

A controller powers one I/O module itself. Every further one takes a share of a power supply: a quarter when `ExpansionInfo.ModulesPerSupply` is 4. The limits are in the `ExpansionInfo` of each device.

| Method | About |
|---|---|
| `IEnumerable<DiagramIssue> Check(DiagramState state)` |  |
| `int SuppliesNeeded(IEnumerable<DeviceDefinition> ioModules)` (static) | How many power supplies a controller needs for these I/O modules. |


## FuseHolders

`static class FuseHolders`

DIN rail fuse holders with the terminal marks of their makers.

The marks and the place of the neutral were read from the makers' wiring diagrams; see docs/wiring-devices.md. The terminal ids of the fused poles are those of the generic fuses. The makers mark only the top end of the neutral, so its bottom end has the id "N2" and no label.

| Property | Type | About |
|---|---|---|
| `All` (static) | `IReadOnlyList<DeviceDefinition>` |  |


## GenericSymbols

`static class GenericSymbols`

Manufacturer-independent symbols with the usual terminal markings, drawn in IEC style.

Where North American practice differs, `AmericanDrawings` has another drawing. The drawings follow common practice and were not checked against a standard.

| Property | Type | About |
|---|---|---|
| `All` (static) | `IReadOnlyList<DeviceDefinition>` |  |

| Method | About |
|---|---|
| `DeviceDefinition Strip(int positions)` (static) | A row of feed-through terminals. Position n has the terminals "na" on top and "nb" below. |


## IDiagramRule

`interface IDiagramRule`

A check on a diagram. Add an app's own to `UiWiringDiagram.Rules`, or call `IDiagramRule.Check` directly. It runs after every edit, so it should be quick. Finding nothing means only that this rule found nothing.

| Method | About |
|---|---|
| `IEnumerable<DiagramIssue> Check(DiagramState state)` |  |


## IssueSeverity

`enum IssueSeverity`

| Value | About |
|---|---|
| `Info` |  |
| `Warning` |  |
| `Error` |  |


## LegendDetail

`sealed record LegendDetail`

A line of the project details, such as "Revision" and "B".

| Constructor | About |
|---|---|
| `LegendDetail(string Name, string Value = "")` | A line of the project details, such as "Revision" and "B". |

| Property | Type | About |
|---|---|---|
| `Name` | `string` |  |
| `Value` | `string` |  |


## LegendDetailEditor

`sealed class LegendDetailEditor`

One line of the project details in the inspector.

| Property | Type | About |
|---|---|---|
| `Index` | `int` |  |
| `Name` | `string` |  |
| `Value` | `string` |  |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## MotorProtection

`static class MotorProtection`

Overload relays and motor protection breakers with the terminal marks of their makers.

The marks and the order of the contacts were read from the makers' circuit diagrams; see docs/wiring-devices.md. The terminal ids are those of the generic overload relay and motor breaker, so a diagram means the same with either.

| Property | Type | About |
|---|---|---|
| `All` (static) | `IReadOnlyList<DeviceDefinition>` |  |
| `Breakers` (static) | `IReadOnlyList<DeviceDefinition>` |  |
| `OverloadRelays` (static) | `IReadOnlyList<DeviceDefinition>` |  |


## OffPageReferences

`static class OffPageReferences`

The symbols that continue a wire on another sheet: an arrow-shaped flag with one terminal. References with the same tag are one potential in a `WiringProject`.

| Property | Type | About |
|---|---|---|
| `All` (static) | `IReadOnlyList<DeviceDefinition>` |  |
| `Down` (static) | `DeviceDefinition` |  |
| `Up` (static) | `DeviceDefinition` |  |

| Constant or field | About |
|---|---|
| `Terminal` | The id of the only terminal. Value: `1`. |


## PaperChoice

`sealed record PaperChoice`

An entry of the paper list. `Size` is null for "No sheet" and "Custom".

| Constructor | About |
|---|---|
| `PaperChoice(string Name, PaperSize? Size)` | An entry of the paper list. `Size` is null for "No sheet" and "Custom". |

| Property | Type | About |
|---|---|---|
| `Name` | `string` |  |
| `Size` | `PaperSize?` |  |


## PaperSize

`sealed record PaperSize`

A paper size, in the unit it is defined in. Which side is given first does not matter: the orientation of the `DiagramSheet` decides that. An app adds its own to `UiWiringDiagram.PaperSizes`.

| Constructor | About |
|---|---|
| `PaperSize(string Name, double Width, double Height, PaperUnit Unit = Millimeter)` | A paper size, in the unit it is defined in. Which side is given first does not matter: the orientation of the `DiagramSheet` decides that. An app adds its own to `UiWiringDiagram.PaperSizes`. |

| Property | Type | About |
|---|---|---|
| `Height` | `double` |  |
| `HeightInMillimeters` | `double` |  |
| `Name` | `string` |  |
| `Unit` | `PaperUnit` |  |
| `Width` | `double` |  |
| `WidthInMillimeters` | `double` |  |

| Constant or field | About |
|---|---|
| `MillimetersPerInch` | Value: `25.4`. |
| `MinSide` | Shortest and longest side a sheet can have, in millimeters. Value: `50`. |
| `MaxSide` | Shortest and longest side a sheet can have, in millimeters. Value: `5000`. |


## PaperSizes

`static class PaperSizes`

The standard sizes: ISO A, ANSI and ARCH.

| Property | Type | About |
|---|---|---|
| `All` (static) | `IReadOnlyList<PaperSize>` |  |

| Method | About |
|---|---|
| `PaperSize? Find(string name)` (static) |  |


## PaperUnit

`enum PaperUnit`

| Value | About |
|---|---|
| `Millimeter` |  |
| `Inch` |  |


## PartsListEntry

`sealed class PartsListEntry`

One row of `WiringDocument.PartsList`: a part, how many the drawing needs and where.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `DeviceIds` | `IReadOnlyList<string>` | For `UiWiringDiagram.Select`. Empty for the plugs between modules. |
| `Item` | `int` | Line number, from 1. |
| `Manufacturer` | `string?` |  |
| `PartNumber` | `string?` | Null for a general symbol: a part still has to be chosen. |
| `Quantity` | `int` |  |
| `Tags` | `string` | The tags of the devices, such as "-K1, -K2". |


## PipeListEntry

`sealed class PipeListEntry`

One row of `WiringDocument.PipeList`.

| Property | Type | About |
|---|---|---|
| `Color` | `string` |  |
| `From` | `string` | Component tag and port, such as "C-1:OUT". The fluid flows from here. |
| `Id` | `string` |  |
| `Length` | `double?` |  |
| `Number` | `string` |  |
| `Service` | `string` |  |
| `Size` | `string?` |  |
| `To` | `string` |  |


## PipeRule

`sealed class PipeRule`

Checks pipes: arrows against the flow of a component, services that do not match and ports left open.

| Method | About |
|---|---|
| `IEnumerable<DiagramIssue> Check(DiagramState state)` |  |


## PipeRun

`enum PipeRun`

What stays the same on both sides of a component in a pipe.

| Value | About |
|---|---|
| `None` | Nothing, as in a compressor. |
| `SameFluid` | The fluid, as in a tee or a reducer. |
| `SameLine` | The fluid, the line number and the size, as in a shut-off valve. |


## PipeService

`enum PipeService`

What flows in a pipe of a piping drawing.

| Value | About |
|---|---|
| `Unspecified` |  |
| `Suction` |  |
| `Discharge` |  |
| `Liquid` |  |
| `LowPressureLiquid` |  |
| `HotGas` |  |
| `Oil` |  |
| `SecondarySupply` |  |
| `SecondaryReturn` |  |
| `Relief` |  |
| `Drain` |  |


## PipeServiceChoice

`sealed record PipeServiceChoice`

| Constructor | About |
|---|---|
| `PipeServiceChoice(PipeService Service, string Name, string Color)` | `Color`: Color code from `WireColors.All`. |

| Property | Type | About |
|---|---|---|
| `Color` | `string` | Color code from `WireColors.All`. |
| `Name` | `string` |  |
| `Service` | `PipeService` |  |


## PipeServices

`static class PipeServices`

Pipe services with display names and colors. The colors only tell lines apart: they are not from a standard.

| Property | Type | About |
|---|---|---|
| `All` (static) | `IReadOnlyList<PipeServiceChoice>` |  |

| Method | About |
|---|---|
| `PipeServiceChoice Of(PipeService service)` (static) |  |


## PipingSymbols

`static class PipingSymbols`

Manufacturer-independent symbols for piping drawings of refrigeration systems: compressors, heat exchangers, vessels, pumps, valves, line components, fittings and instruments. `DeviceLibrary.CreatePiping` has them.

The drawings follow common practice and were not checked against a standard. Sizes and ratings are for the designer to give.

| Property | Type | About |
|---|---|---|
| `All` (static) | `IReadOnlyList<DeviceDefinition>` |  |


## PortFlow

`enum PortFlow`

Which way the fluid goes at a pipe port.

| Value | About |
|---|---|
| `Either` |  |
| `In` |  |
| `Out` |  |


## Potential

`sealed class Potential`

Terminals that are one electrical potential on a diagram, and the wires between them.

It reaches through what is joined inside a device (`DeviceDefinition.JoinedTerminals`), but not through a contact, a fuse or a load, and not to another device with the same tag or to another diagram.

| Property | Type | About |
|---|---|---|
| `Terminals` | `IReadOnlyList<TerminalRef>` |  |
| `Wires` | `IReadOnlyList<DiagramWire>` |  |


## PowerSupplies

`static class PowerSupplies`

Single-phase and three-phase 24 V DC power supplies with the terminal marks of their makers.

The marks were read from the makers' documents; see docs/wiring-devices.md. A terminal id is the maker's mark, because wire lists print it. Where a mark is on more than one terminal, the second has the id "+2" and so on, with the real mark as its label. The mains is drawn at the top and the output at the bottom, wherever they are on the device.

| Property | Type | About |
|---|---|---|
| `All` (static) | `IReadOnlyList<DeviceDefinition>` |  |


## ProjectLegend

`sealed record ProjectLegend`

A box in a corner of the sheet with project details, the symbols used and the wire colors used. The last two are worked out from the diagram. It shows only on a `DiagramSheet`.

| Property | Type | About |
|---|---|---|
| `Corner` | `SheetCorner` |  |
| `Details` | `ImmutableList<LegendDetail>` |  |
| `EmptyDetails` (static) | `ImmutableList<LegendDetail>` | The usual lines, not filled in. |
| `ShowDetails` | `bool` |  |
| `ShowSymbols` | `bool` |  |
| `ShowWireColors` | `bool` |  |


## RefrigerationSymbols

`static class RefrigerationSymbols`

Manufacturer-independent symbols for industrial refrigeration panels: sensors, field switches, current transformers, valves, fans, heaters, and the protection, starters and instruments that go with them.

Terminal marks are common ones or plain names such as "OUT", because makes differ. For a real device, register a definition with the marks of its data sheet. The drawings follow common practice and were not checked against a standard.

| Property | Type | About |
|---|---|---|
| `All` (static) | `IReadOnlyList<DeviceDefinition>` |  |


## SheetCorner

`enum SheetCorner`

| Value | About |
|---|---|
| `BottomRight` |  |
| `BottomLeft` |  |
| `TopRight` |  |
| `TopLeft` |  |


## SheetMargins

`record struct SheetMargins`

Distances from the edge of the page to the margin line, in millimeters.

| Constructor | About |
|---|---|
| `SheetMargins(double Left, double Top, double Right, double Bottom)` | Distances from the edge of the page to the margin line, in millimeters. |
| `SheetMargins(double all)` |  |

| Property | Type | About |
|---|---|---|
| `Bottom` | `double` |  |
| `Left` | `double` |  |
| `Right` | `double` |  |
| `Top` | `double` |  |


## SheetOptionChoice

`sealed record SheetOptionChoice`

| Constructor | About |
|---|---|
| `SheetOptionChoice(object? Value, string Name)` |  |

| Property | Type | About |
|---|---|---|
| `Name` | `string` |  |
| `Value` | `object?` |  |


## SheetOrientation

`enum SheetOrientation`

| Value | About |
|---|---|
| `Landscape` |  |
| `Portrait` |  |


## SheetRule

`sealed class SheetRule`

Warns about devices, wires and texts that reach outside the sheet, devices and texts that touch the project legend, and a legend that does not fit. A diagram without a sheet has no outside.

| Method | About |
|---|---|
| `IEnumerable<DiagramIssue> Check(DiagramState state)` |  |


## SheetZones

`sealed record SheetZones`

Columns and rows along the edge of a sheet, for cross-references. Zero leaves one of them out.

| Constructor | About |
|---|---|
| `SheetZones(int Columns, int Rows = 0, int? FirstRow = null)` | Columns and rows along the edge of a sheet, for cross-references. Zero leaves one of them out. |

| Property | Type | About |
|---|---|---|
| `Columns` | `int` |  |
| `FirstRow` | `int?` | Number of the first row, for line numbers. Null uses letters: A to Z, then AA. |
| `Rows` | `int` |  |

| Method | About |
|---|---|
| `int ColumnAt(DiagramSheet sheet, Point point)` | The column of a point, from 1. A point outside the frame counts to the nearest one. |
| `string RowAt(DiagramSheet sheet, Point point)` | The label of the row of a point: a letter, or a line number. |


## SignalType

`enum SignalType`

What a terminal carries. Only `SignalType.ExpansionBus` and `SignalType.Pipe` restrict what can be joined; the rest is information for the reader.

| Value | About |
|---|---|
| `Passive` |  |
| `Mains` |  |
| `Motor` |  |
| `ExtraLowVoltage` |  |
| `Earth` |  |
| `Reference` |  |
| `SensorSupply` |  |
| `AnalogInput` |  |
| `AnalogOutput` |  |
| `DigitalInput` |  |
| `Relay` |  |
| `Coil` |  |
| `Stepper` |  |
| `Battery` |  |
| `Communication` |  |
| `ExpansionBus` |  |
| `DcLink` |  |
| `Pipe` | A pipe port, which only takes a pipe. |


## StandardReference

`sealed record StandardReference`

Where a rule comes from, as its author gives it.

| Constructor | About |
|---|---|
| `StandardReference(string Standard, string? Edition = null, string? Clause = null)` | Where a rule comes from, as its author gives it. |

| Property | Type | About |
|---|---|---|
| `Clause` | `string?` |  |
| `Edition` | `string?` |  |
| `Standard` | `string` |  |


## SurgeProtectors

`static class SurgeProtectors`

DIN rail surge protectors with the terminal marks and the internal circuit of their makers.

The marks were read from the makers' circuit diagrams; see docs/wiring-devices.md. The lines are drawn at the top and the earth at the bottom, whatever end of the housing they are at. Terminals marked only with the earth symbol have the id "PE", or "PE2" next to one that is marked PE.

| Property | Type | About |
|---|---|---|
| `All` (static) | `IReadOnlyList<DeviceDefinition>` |  |


## SymbolDrawing

`sealed record SymbolDrawing`

A drawing of a device: path data in device coordinates, and an optional text inside it.

| Constructor | About |
|---|---|
| `SymbolDrawing(string Path, string? Text = null, Point? TextPosition = null)` | A drawing of a device: path data in device coordinates, and an optional text inside it. |

| Property | Type | About |
|---|---|---|
| `Accent` | `string?` | Parts on the body filled with a darker tone. |
| `Body` | `string?` | Areas filled with the device color, under the lines. This turns a symbol into a simple picture. |
| `Path` | `string` |  |
| `Text` | `string?` |  |
| `TextPosition` | `Point?` | Center of the text. Null uses the center of the device. |


## SymbolStyle

`enum SymbolStyle`

| Value | About |
|---|---|
| `Iec` |  |
| `NorthAmerican` |  |


## TerminalBlocks

`static class TerminalBlocks`

DIN rail terminal blocks with the internal circuit their makers show.

The makers print no terminal numbers: the number on a terminal block is the marker the panel builder puts on it. The ids are ours, like those of the generic terminals: "1a" and "1b" are the two ends of level 1, "2a" and "2b" those of level 2, and "PEa" and "PEb" those of an earthed level. What was read from the makers' documents is which points are joined; see docs/wiring-devices.md.

| Property | Type | About |
|---|---|---|
| `All` (static) | `IReadOnlyList<DeviceDefinition>` |  |


## TerminalChoiceRule

`sealed class TerminalChoiceRule`

Checks `DeviceDefinition.TerminalChoices`: exactly one terminal of each group has a wire.

A device without any wires is still being drawn, so it is not reported.

| Method | About |
|---|---|
| `IEnumerable<DiagramIssue> Check(DiagramState state)` |  |


## TerminalDefinition

`sealed record TerminalDefinition`

One connection point of a device.

| Constructor | About |
|---|---|
| `TerminalDefinition(string Id, string Label, string Group, TerminalSide Side, SignalType Signal)` | One connection point of a device. |

| Property | Type | About |
|---|---|---|
| `Description` | `string?` |  |
| `Flow` | `PortFlow` | For a pipe port: which way the fluid goes. |
| `Group` | `string` | Neighbours with the same group are drawn together, under one caption on boxed devices. |
| `Id` | `string` | Unique within the device. Wires and saved files refer to it, so keep it stable. |
| `IsOptional` | `bool` | For a pipe port: whether it may stay without a pipe. |
| `Label` | `string` | Text drawn next to the terminal. |
| `Offset` | `double?` | Distance from the top or left end of the side. Null places the terminal automatically. |
| `Service` | `PipeService?` | For a pipe port: the service of a pipe that is joined here. Null leaves it open. |
| `Side` | `TerminalSide` |  |
| `Signal` | `SignalType` |  |


## TerminalListEntry

`sealed class TerminalListEntry`

One row of `WiringDocument.TerminalList`.

| Property | Type | About |
|---|---|---|
| `Description` | `string?` |  |
| `Device` | `string` |  |
| `DeviceId` | `string` |  |
| `Group` | `string` |  |
| `JoinedTo` | `string` | Terminals of the same device that are joined to this one inside it, such as "1b". |
| `Label` | `string` |  |
| `Signal` | `SignalType` |  |
| `Terminal` | `string` |  |
| `WireCount` | `int` |  |
| `WireNumbers` | `string` |  |


## TerminalRef

`record struct TerminalRef`

| Constructor | About |
|---|---|
| `TerminalRef(string DeviceId, string TerminalId)` |  |

| Property | Type | About |
|---|---|---|
| `DeviceId` | `string` |  |
| `TerminalId` | `string` |  |


## TerminalSide

`enum TerminalSide`

The side of a device a terminal sits on. Wires leave the terminal in this direction.

| Value | About |
|---|---|
| `Top` |  |
| `Bottom` |  |
| `Left` |  |
| `Right` |  |


## TimeRelays

`static class TimeRelays`

Time relays with the terminal marks of their makers.

The marks were read from the makers' connection diagrams; see docs/wiring-devices.md. A terminal id is the maker's mark, because wire lists print it. A contact that can be set to switch at once has two marks, such as 25/21. All contacts are drawn without power.

| Property | Type | About |
|---|---|---|
| `All` (static) | `IReadOnlyList<DeviceDefinition>` |  |


## UiDevicePicker

`class UiDevicePicker : Control`

The components for a `UiWiringDiagram`, with pictures, groups that open and close, a search, a filter by manufacturer, favorites and those used last. A click picks a component up and the next click on the drawing puts it down. It takes the place of the diagram's own list: set `UiWiringDiagram.ShowDevices` to false.

| Property | Type | About |
|---|---|---|
| `Diagram` | `UiWiringDiagram?` | The drawing the components go on. |
| `Library` | `DeviceLibrary?` |  |
| `Make` | `string` | One of `UiDevicePicker.Makes`. Default: `"All makes"`. |
| `Makes` | `IReadOnlyList<string>` | The manufacturers in the library, after `UiDevicePicker.AllMakes` and `UiDevicePicker.GeneralSymbols`. |
| `Memory` | `DevicePickerMemory` | Favorites, the devices used last and the open groups. Set it once at the start to go on where the user left off. |
| `Placing` | `DeviceDefinition?` | The component that waits for a click on the drawing. |
| `Rows` | `ObservableCollection<object>` | What is on show: a `DevicePickerGroup` for each heading, and a `DevicePickerItem` for each device of an open group. |
| `SearchText` | `string` |  |
| `ShowTitle` | `bool` | Whether it says "Components" at the top. Turn it off where that is there already, as in a dock pane. Default: `True`. |
| `SymbolStyle` | `SymbolStyle` | That of the drawing. Default: `Iec`. |

| Method | About |
|---|---|
| `void FocusSearch()` | Puts the keyboard in the search box, with the text selected. |
| `void RefreshSymbols()` | Takes over the drawing's kind of symbols, after a change of the drawing or its standard. |
| `void Toggle(DevicePickerGroup group)` |  |
| `void ToggleFavorite(DeviceDefinition device)` |  |

| Event | About |
|---|---|
| `MemoryChanged` | The user changed what `UiDevicePicker.Memory` holds. |

| Constant or field | About |
|---|---|
| `ToggleFavoriteCommand` | The parameter is a `DevicePickerItem`. |
| `OpenAllCommand` |  |
| `CloseAllCommand` |  |
| `FavoritesGroup` | Value: `Favorites`. |
| `RecentGroup` | Value: `Recently used`. |
| `AllMakes` | Value: `All makes`. |
| `GeneralSymbols` | Value: `General symbols`. |


## UiDeviceSymbol

`class UiDeviceSymbol : FrameworkElement`

A small picture of a device's symbol, scaled to fit. A device that is drawn as a box shows its terminals once there is room for them.

| Property | Type | About |
|---|---|---|
| `Accent` | `Brush?` | For the darker parts of a picture. |
| `Background` | `Brush?` | For terminals and behind accents. The element itself stays transparent. |
| `Definition` | `DeviceDefinition?` |  |
| `Fill` | `Brush?` | For the areas of a picture and for boxes. |
| `Stroke` | `Brush?` |  |
| `SymbolStyle` | `SymbolStyle` | Default: `Iec`. |


## UiDiagramInspector

`class UiDiagramInspector : Control`

The settings of what is selected in a `UiWiringDiagram`, the checks, and the sheet when nothing is selected. The diagram has one of its own. To show it elsewhere, such as in a dock pane, set `UiWiringDiagram.ShowInspector` to false.

| Property | Type | About |
|---|---|---|
| `Diagram` | `UiWiringDiagram?` |  |


## UiPartsList

`class UiPartsList : UiTable`

Table with the parts of a drawing (BOM). It follows the drawing, and has print and export buttons.

| Property | Type | About |
|---|---|---|
| `Document` | `WiringDocument?` |  |


## UiWiringDiagram

`class UiWiringDiagram : Control`

Wiring-diagram editor: a device list, a drawing surface and an inspector. The diagram itself is the `UiWiringDiagram.Document`, which can be built, checked and saved without the control.

Drag from a terminal to another to wire them. The wheel scrolls, Ctrl+wheel zooms and the middle button pans. Double-click a text to edit it. Delete, Ctrl+Z, Ctrl+Y, Ctrl+A, Ctrl+X, Ctrl+C, Ctrl+V, Ctrl+D, Ctrl+H and the arrow keys work while the drawing has focus.

| Property | Type | About |
|---|---|---|
| `DeviceList` | `ICollectionView?` |  |
| `DeviceMenu` | `Func<IReadOnlyList<DiagramDevice>, IEnumerable<Control>>?` | Makes an app's own entries for the menu of the right mouse button, for the selected devices. It is asked each time the menu opens. |
| `DeviceNote` | `Func<DiagramDevice, string?>?` | A short text shown under a symbol's tag, such as where the device continues. Not part of the document. Call `UiWiringDiagram.RefreshNotes` when its result changes without an edit here. |
| `DeviceSearch` | `string` |  |
| `Document` | `WiringDocument` |  |
| `Finder` | `DiagramFinder` | Finds and replaces tags, wire numbers and texts. Ctrl+H opens its bar. |
| `IsPlacingText` | `bool` | True while the next click on the drawing opens a new text. |
| `IsReadOnly` | `bool` | The user can look, select, copy and print, but not change the drawing. The app still can. |
| `Issues` | `IReadOnlyList<DiagramIssue>` | What `UiWiringDiagram.Rules` found, kept up to date. |
| `Library` | `DeviceLibrary?` | The devices offered in the list. |
| `PanMode` | `bool` | The left button moves the view, instead of selecting and wiring. Escape ends it. |
| `PaperSizes` | `ObservableCollection<PaperSize>` | The sizes offered for the sheet. Starts with `PaperSizes.All`; add or remove as needed. |
| `Placing` | `DeviceDefinition?` | The device that hangs on the pointer until a click on the drawing puts it down. See `UiWiringDiagram.StartPlacing`. |
| `Rules` | `ObservableCollection<IDiagramRule>` | The checks to run after each edit. Starts with the library's own; add or remove as needed. |
| `Selection` | `DiagramSelection` |  |
| `SheetEditor` | `DiagramSheetEditor` | Edits the sheet, watermark and legend. The inspector shows it when nothing is selected. |
| `ShowDevices` | `bool` | Default: `True`. |
| `ShowExportButton` | `bool` | Shows a `UiExportButton` in the toolbar. |
| `ShowInspector` | `bool` | Default: `True`. |
| `ShowPartsListButton` | `bool` | Shows a button in the toolbar for `UiWiringDiagram.ShowPartsList`. |
| `ShowPrintButton` | `bool` | Shows a `UiPrintButton` in the toolbar. Its Printing event bubbles to here. |
| `SnapToGrid` | `bool` | Applied to the document, also when it is replaced. Default: `True`. |
| `StatusText` | `string` |  |
| `Title` | `string?` |  |
| `ToolbarContent` | `object?` | Extra toolbar content, shown after the title. |
| `WatermarkTexts` | `ObservableCollection<string>` | The ready-made texts offered for the watermark. Starts with `WatermarkTexts.All`. |
| `Zones` | `SheetZones?` | Columns and rows marked along the edge of the sheet, for cross-references. Not part of the document. |
| `Zoom` | `double` | Default: `1`. |

| Method | About |
|---|---|
| `DiagramDevice AddDevice(DeviceDefinition definition)` | Adds a device in the middle of the view, beside any device already there, and selects it. |
| `void CloseFinder()` |  |
| `bool CopySelection()` | Puts the selected devices and texts on the clipboard, with the wires between the devices. False when there are none, or another program holds the clipboard. |
| `void DeleteSelection()` |  |
| `void DuplicateSelection()` | Copies the selected devices and texts, with the wires between the devices, to a place beside them, and selects the copy. The clipboard stays as it is. |
| `void EditText(string id)` | Opens a text of the drawing for typing. |
| `void EndTextEdit()` | Takes over a text that the user is still typing. That happens by itself when the user clicks elsewhere; call this before saving or printing with a shortcut key, which leaves the focus in the text. |
| `void GoTo(params IEnumerable<string> ids)` | Selects devices, wires and texts, and moves the view there when they are out of it or too small to read. |
| `void OpenFinder()` | Opens the bar to find and replace tags, wire numbers and texts. |
| `bool Paste(Point? at = null)` | Adds what was copied, also from another drawing or program that uses this control, and selects it. It goes where it was copied from, or a little beside that when something is there. Out of view, it goes to the middle of the view. |
| `void RefreshNotes()` |  |
| `void RotateSelection(int degrees = 90)` | Turns each selected device around its own middle, clockwise for a positive multiple of 90 degrees. |
| `void RunRules()` | Runs the checks again, for when a rule's own settings changed. |
| `void Select(params IEnumerable<string> ids)` | Selects devices, wires and texts by id. Unknown ids are ignored. |
| `void SelectAll()` |  |
| `Window ShowPartsList()` | Opens a window with the parts of the drawing (BOM), which follows later edits. Selecting a row selects its devices here. To show the list elsewhere, use a `UiPartsList`. |
| `void StartPlacing(DeviceDefinition definition)` | Lets the next click on the drawing place this device. With Shift held down, more follow; Escape and the right button stop. |
| `void StartPlacingText()` | Lets the user click where a text goes, or drag to set its width, and then type it on the drawing. Escape and the right button stop. To add a text in code, use `WiringDocument.AddText`. |
| `void StopPlacing()` |  |
| `void ZoomToFit()` | Scales and centers the view on the sheet and everything on the diagram. |

| Event | About |
|---|---|
| `DeviceAdded` | A device was added by the user or with `UiWiringDiagram.AddDevice`, but not one added to the document in code. |
| `ItemActivated` | The user double-clicked a device or wire, or pressed Enter with one selected, such as to open its data sheet. A text opens for typing instead, unless the drawing is read-only. |
| `PlacingChanged` |  |

| Constant or field | About |
|---|---|
| `RotateCommand` |  |
| `ResetWirePathCommand` |  |
| `ReversePipeCommand` |  |
| `AddTextCommand` | Lets the user place a text on the drawing. See `UiWiringDiagram.StartPlacingText`. |
| `ShowPartsListCommand` |  |
| `ZoomToFitCommand` |  |
| `ZoomInCommand` |  |
| `ZoomOutCommand` |  |
| `ChooseLogoCommand` | These edit the legend and the watermark. The parameter of the last two is a `LegendDetailEditor`. |
| `AddLegendDetailCommand` |  |
| `RemoveLegendDetailCommand` |  |
| `MoveLegendDetailUpCommand` |  |
| `DuplicateCommand` |  |
| `AlignCommand` | Puts the selected devices and texts on one line. The parameter is a `DiagramAlignment`. |
| `DistributeCommand` | Makes the gaps between the selected devices and texts equal. The parameter is an `Orientation`. |
| `GoToIssueCommand` | Shows what a check is about. The parameter is a `DiagramIssue`. |
| `FindNextCommand` |  |
| `FindPreviousCommand` |  |
| `ReplaceMatchCommand` |  |
| `ReplaceAllCommand` |  |
| `CloseFinderCommand` |  |
| `MinZoom` | Value: `0.02`. |
| `MaxZoom` | Value: `4`. |


## WatermarkImage

`sealed class WatermarkImage`

A PNG or JPEG for a watermark. It keeps the bytes of the file, so a saved diagram opens anywhere, and never the file's path. Being immutable, one image is shared by every undo step that shows it.

| Property | Type | About |
|---|---|---|
| `Data` | `ReadOnlyMemory<byte>` |  |
| `PixelHeight` | `int` |  |
| `PixelWidth` | `int` |  |

| Method | About |
|---|---|
| `WatermarkImage FromBytes(ReadOnlySpan<byte> bytes)` (static) |  |
| `WatermarkImage FromFile(string path)` (static) |  |

| Constant or field | About |
|---|---|
| `MaxBytes` | Value: `2097152`. |
| `MaxSide` | Value: `4096`. |


## WatermarkLayout

`enum WatermarkLayout`

How a text and a logo share the page when both are on.

| Value | About |
|---|---|
| `Overlaid` | Both in the middle, the text over the logo. |
| `Stacked` | The logo above, the text below it. |


## WatermarkLogo

`sealed record WatermarkLogo`

The logo of a watermark. It always keeps its proportions.

| Constructor | About |
|---|---|
| `WatermarkLogo(WatermarkImage Image)` | The logo of a watermark. It always keeps its proportions. |

| Property | Type | About |
|---|---|---|
| `Angle` | `double?` | Degrees counterclockwise. Null is upright. |
| `Image` | `WatermarkImage` |  |
| `IsOn` | `bool` | False hides it and keeps its settings. |
| `Opacity` | `double` | From 0, invisible, to 1. |
| `Size` | `double?` | Above 0, up to 1 for as large as fits inside the margins. Null chooses a size that suits the page. |


## WatermarkText

`sealed record WatermarkText`

The text of a watermark.

| Constructor | About |
|---|---|
| `WatermarkText(string Text)` | The text of a watermark. |

| Property | Type | About |
|---|---|---|
| `Angle` | `double?` | Degrees counterclockwise. Null is along the diagonal of the page, or upright when stacked under a logo. |
| `Color` | `string?` | Such as "#C23B3B". Null uses the theme's text color. |
| `IsOn` | `bool` | False hides it and keeps its settings. |
| `Opacity` | `double` | From 0, invisible, to 1. |
| `Size` | `double?` | Above 0, up to 1 for as large as fits inside the margins. Null chooses a size that suits the page. |
| `Text` | `string` |  |


## WatermarkTexts

`static class WatermarkTexts`

Ready-made watermark texts. An app adds its own to `UiWiringDiagram.WatermarkTexts`.

| Property | Type | About |
|---|---|---|
| `All` (static) | `IReadOnlyList<string>` |  |


## WireColor

`sealed record WireColor`

| Constructor | About |
|---|---|
| `WireColor(string Code, string Name)` |  |

| Property | Type | About |
|---|---|---|
| `Code` | `string` |  |
| `Name` | `string` |  |


## WireColorProfile

`sealed class WireColorProfile`

Gives each circuit type a color. `WiringStandard.Colors` has those of UL 508A, NFPA 79 and IEC 60204-1; for another standard an app supplies its own. A diagram saves its profile, so its colors do not change when opened elsewhere.

| Constructor | About |
|---|---|
| `WireColorProfile(string name, IReadOnlyDictionary<CircuitType, string> colors, string fallback = "BK", bool isExample = false)` | `fallback`: Color for circuit types that are not listed. `isExample`: Marks a profile that only shows the feature. The inspector says so. |

| Property | Type | About |
|---|---|---|
| `Colors` | `IReadOnlyDictionary<CircuitType, string>` |  |
| `Fallback` | `string` |  |
| `IsExample` | `bool` |  |
| `Name` | `string` |  |
| `Plain` (static) | `WireColorProfile` | No color coding: every wire is black. |

| Method | About |
|---|---|
| `string ColorFor(CircuitType circuit)` |  |


## WireColors

`static class WireColors`

Conductor colors, by IEC 60757 code. Themes define how each plain color looks under `Ui.Brush.Wire.{code}`; a striped one is drawn in two of them.

| Property | Type | About |
|---|---|---|
| `All` (static) | `IReadOnlyList<WireColor>` |  |
| `OverrideChoices` (static) | `IReadOnlyList<WireColor>` | For editing `DiagramWire.ColorOverride`: the colors, after an empty code for "no override". |


## WireListEntry

`sealed class WireListEntry`

One row of `WiringDocument.WireList`.

| Property | Type | About |
|---|---|---|
| `Circuit` | `CircuitType` |  |
| `Color` | `string` | The resulting color code, from the profile or the wire's own override. |
| `From` | `string` | Device tag and terminal, such as "-K1:13". |
| `Id` | `string` |  |
| `IsColorOverridden` | `bool` |  |
| `IsExpansionLink` | `bool` | True for the plug between expansion modules, which is not a wire to cut. |
| `Length` | `double?` |  |
| `Number` | `string` |  |
| `Size` | `WireSize?` |  |
| `To` | `string` |  |
| `Voltage` | `double?` |  |


## WirePath

`sealed class WirePath`

Places a wire was moved to by hand. The wire goes through them in order, from its From end to its To end; what lies between them and the terminals is still routed automatically, so the wire stays connected when a device moves.

| Constructor | About |
|---|---|
| `WirePath(params IEnumerable<Point> points)` |  |

| Property | Type | About |
|---|---|---|
| `Points` | `ImmutableArray<Point>` | In diagram units. |

| Method | About |
|---|---|
| `bool Equals(WirePath? other)` |  |


## WireSize

`record struct WireSize`

A conductor size in the unit it was specified in. Sizes are never converted: which metric size may stand in for an AWG size is for the applicable standard to say.

| Constructor | About |
|---|---|
| `WireSize(double Value, WireSizeUnit Unit)` | A conductor size in the unit it was specified in. Sizes are never converted: which metric size may stand in for an AWG size is for the applicable standard to say. |

| Property | Type | About |
|---|---|---|
| `Area` | `double` | Copper area by geometry, for drawing and sorting. |
| `Unit` | `WireSizeUnit` |  |
| `Value` | `double` | For AWG 1/0 to 4/0 this is 0 to -3. |

| Method | About |
|---|---|
| `WireSize Awg(int gauge)` (static) | Use 0, -1, -2 and -3 for 1/0, 2/0, 3/0 and 4/0. |
| `WireSize Kcmil(double value)` (static) |  |
| `WireSize Mm2(double value)` (static) |  |
| `WireSize Parse(string text, IFormatProvider? culture = null)` (static) | Reads what `WireSize.ToString` writes. A plain number is mm². |
| `string ToString(IFormatProvider culture)` |  |


## WireSizeUnit

`enum WireSizeUnit`

| Value | About |
|---|---|
| `SquareMillimeter` |  |
| `Awg` |  |
| `Kcmil` |  |


## WiringDiagramSurface

`class WiringDiagramSurface : FrameworkElement`

Draws the diagram of a `UiWiringDiagram` and turns mouse and keyboard input into edits.

| Property | Type | About |
|---|---|---|
| `Background` | `Brush?` |  |
| `DeskBrush` | `Brush?` | What surrounds the page when there is one. The page itself has the `WiringDiagramSurface.Background`. |
| `DeviceFill` | `Brush?` |  |
| `DeviceStroke` | `Brush?` |  |
| `GridBrush` | `Brush?` |  |
| `MarginBrush` | `Brush?` |  |
| `MutedBrush` | `Brush?` |  |
| `PageEdgeBrush` | `Brush?` |  |
| `SelectionBrush` | `Brush?` |  |
| `SelectionFill` | `Brush?` |  |
| `TextBrush` | `Brush?` |  |


## WiringDocument

`sealed class WiringDocument`

The devices, wires and texts of a diagram, with undo. Every edit goes through a method here and is one undo step; an edit that changes nothing adds no step. Its lists and undo state can be bound to.

| Property | Type | About |
|---|---|---|
| `CanRedo` | `bool` |  |
| `CanUndo` | `bool` |  |
| `ColorProfile` | `WireColorProfile` | Gives wires without an override their color. Setting it is an edit, and can be undone. |
| `DeviceList` | `IReadOnlyList<DeviceListEntry>` | The devices as read-only rows, for a parts list. |
| `Devices` | `IReadOnlyList<DiagramDevice>` |  |
| `GridSize` | `double` | Snap spacing in diagram units. |
| `KeepsDataOf` | `Func<string, bool>?` | Whether the app still keeps data for a deleted device with this id. A new device does not take it then. |
| `Legend` | `ProjectLegend?` | A box with project details, symbols and wire colors, or null. Setting it is an edit, and can be undone. |
| `NewWireNumber` | `Func<IReadOnlySet<string>, string?>?` | Chooses the number of a new wire from those that are in use, here and elsewhere. Null, or a null from it, takes the one after the highest. |
| `NewWireSize` | `WireSize?` | Size given to wires made by `WiringDocument.Connect`. Null leaves it open. |
| `OtherTags` | `Func<IEnumerable<string>>?` | Tags used outside this diagram, such as on other sheets of a project. New devices do not take them. |
| `OtherWireNumbers` | `Func<IEnumerable<string>>?` | Wire numbers used outside this diagram. New wires do not take them. |
| `PartsList` | `IReadOnlyList<PartsListEntry>` | The parts to buy (BOM): equal devices in one row, with their number and tags. Symbols that share a tag are one part. |
| `PipeList` | `IReadOnlyList<PipeListEntry>` | The pipes as read-only rows, for a line list. |
| `Sheet` | `DiagramSheet?` | The page to draw on, or null for an unlimited canvas. Setting it is an edit, and can be undone. |
| `SnapToGrid` | `bool` |  |
| `State` | `DiagramState` |  |
| `SymbolStyle` | `SymbolStyle` | IEC or North American drawings, where a device has both. Setting it is an edit, and can be undone. |
| `TagFormat` | `Func<DeviceDefinition, int, string>?` | Makes the n-th tag of a device kind. Null gives -K1, -K2. The result must differ for each n. |
| `TerminalList` | `IReadOnlyList<TerminalListEntry>` | Every terminal of every device, pipe ports aside, as read-only rows, with the wires on it. |
| `Texts` | `IReadOnlyList<DiagramText>` |  |
| `Watermark` | `DiagramWatermark?` | A text, a logo or both behind the drawing, or null. Setting it is an edit, and can be undone. |
| `WireList` | `IReadOnlyList<WireListEntry>` | The wires as read-only rows, for a wire list. |
| `Wires` | `IReadOnlyList<DiagramWire>` |  |

| Method | About |
|---|---|
| `DiagramDevice AddDevice(DeviceDefinition definition, Point position, string? tag = null)` | Places a device. Without a tag it gets the next free one, such as -K2. |
| `DiagramText AddText(string text, Point position, double? width = null)` | Puts a block of text on the drawing, such as a comment. `WiringDocument.UpdateText` changes its size, frame and so on. |
| `void Align(IEnumerable<string> ids, DiagramAlignment alignment)` | Puts devices and texts on one line. Left, right, top and bottom are the outermost of them. With fewer than two there is nothing to do. |
| `void AsOneStep(Action edits)` | Makes all edits of an action one undo step. |
| `void ClearHistory()` | Forgets earlier states, so that a diagram built in code opens with nothing to undo. |
| `DiagramWire Connect(TerminalRef from, TerminalRef to)` | Joins two terminals. The wire takes the number, circuit type and voltage of a wire already on either terminal, or else of one elsewhere on the same potential, such as the far side of a feed-through terminal. Without one it gets the next free number. |
| `string? Copy(IEnumerable<string> ids)` | The devices and texts with these ids and the wires between those devices, as text for `WiringDocument.Paste` in this or another document. Null when there is no device or text among them. |
| `void Delete(IEnumerable<string> ids)` | Removes devices, wires and texts. Wires on a removed device go with it. |
| `void Distribute(IEnumerable<string> ids, Orientation direction)` | Makes the gaps between devices and texts equal. The first and the last stay. With fewer than three there is nothing to do. |
| `IReadOnlyList<string> Duplicate(IEnumerable<string> ids, Vector offset)` | Copies devices and texts, with the wires between the devices, to another place on this drawing. See `WiringDocument.Paste`. |
| `IReadOnlyList<DiagramMatch> Find(string text, bool matchCase = false)` | The tags, wire and line numbers, and texts that contain a text. |
| `void InsertInWire(string wireId, TerminalRef from, TerminalRef to)` | Cuts a wire or pipe and joins the ends to two terminals, such as those of a fuse. Both halves keep the size, color and circuit. When the terminals are not joined inside the device, the wires beyond it are another potential and get the next free number. |
| `void MoveDevices(IEnumerable<string> ids, Vector delta)` | Moves devices and texts. Wires follow. |
| `void MoveWirePart(string wireId, int part, double offset)` | Moves one straight part of a wire sideways, to make a drawing easier to read. The part stays there; the rest of the wire follows, and the other wires make way. See `DiagramWire.Path`. |
| `IReadOnlyList<string> Paste(string text, DeviceLibrary library, Vector offset = default)` | Adds what `WiringDocument.Copy` gave, in one undo step, and returns the new ids. A tag that is in use becomes the next free one, the same for all symbols that shared it. A wire number that is in use gets a new one too. Off-page references keep their name, so that they still join. |
| `void Reconnect(string wireId, TerminalRef from, TerminalRef to)` | Gives a wire or pipe other ends. It keeps its number, size, color and the rest, and finds a new way. |
| `void Redo()` |  |
| `int Replace(string text, string replacement, bool matchCase = false, IEnumerable<string>? ids = null)` | Replaces a text in tags, wire and line numbers, and texts, in one undo step. A text block that would end up empty or too long stays as it is. |
| `void ReplaceColorProfile(WireColorProfile colors)` | Sets the `WiringDocument.ColorProfile` for an app that keeps it itself, such as the wire colors of a project. It is no step to undo, and changes the earlier and later states too, so that undo and redo never bring old colors back. |
| `void ReplaceDevice(string deviceId, DeviceDefinition definition, IReadOnlyDictionary<string, string>? terminals = null)` | Makes a device another kind, such as another model of the same controller. It keeps its id, tag, place and the wires on terminals that both have, by terminal id. Wires on other terminals are removed. |
| `void ReplaceLegendDetails(IEnumerable<LegendDetail> details)` | Writes other details in the `WiringDocument.Legend`, for an app that keeps them itself, such as the title block of a project. It is no step to undo, and changes the earlier and later states too, so that undo and redo never bring old details back. A state without a legend stays without one. |
| `void ReplaceSymbolStyle(SymbolStyle style)` | Sets the `WiringDocument.SymbolStyle` for an app that keeps it itself, such as the drawing convention of a project. It is no step to undo, and changes the earlier and later states too, so that undo and redo never bring old symbols back. |
| `DiagramState Replaced(string deviceId, DeviceDefinition definition, IReadOnlyDictionary<string, string>? terminals = null)` | What `WiringDocument.ReplaceDevice` would produce, to say beforehand what it does. |
| `void ResetWirePaths(IEnumerable<string> ids)` | Routes wires automatically again after they were moved by hand. |
| `void ReversePipes(IEnumerable<string> ids)` | Turns the flow in pipes around. Wires stay as they are. |
| `void Rotate(IEnumerable<string> ids, int degrees)` | Turns each of the devices around its own middle, clockwise for a positive multiple of 90 degrees. Wires stay connected. Turning back always returns a device to where it was. |
| `IReadOnlyList<Point> RouteOf(string wireId)` | The corners of a wire as it is drawn, from its From terminal to its To terminal. |
| `void SetTag(string deviceId, string tag)` |  |
| `void SetTags(IReadOnlyDictionary<string, string> tags)` | Changes the tags of several devices, by device id, in one undo step. |
| `Point Snap(Point point)` |  |
| `void Undo()` |  |
| `void UpdateText(string id, Func<DiagramText, DiagramText> change)` | Changes a text: `UpdateText(id, t => t with { HasFrame = true })`. |
| `void UpdateWire(string id, Func<DiagramWire, DiagramWire> change)` | Changes anything about a wire but its ends: `UpdateWire(id, w => w with { Circuit = CircuitType.Power })`. |
| `void UpdateWires(Func<DiagramWire, DiagramWire> change)` | Changes any number of wires, but not their ends, in one undo step. Return a wire as it is to leave it alone. |
| `string? WhyNotConnect(TerminalRef from, TerminalRef to)` | Null when a wire can join these terminals, otherwise the reason it cannot. |
| `string? WhyNotReconnect(string wireId, TerminalRef from, TerminalRef to)` | Null when `WiringDocument.Reconnect` can give the wire these ends, otherwise the reason it cannot. |

| Event | About |
|---|---|
| `Changed` | Raised once after each edit, undo or redo. |
| `PropertyChanged` |  |

