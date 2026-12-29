# UILibrary.Wpf.Projects

Made from the code by `tools/ApiDocs`; do not edit. [All documentation](../README.md)

| Type | About |
|---|---|
| [`Accessory`](#accessory) | A part that is bought but not drawn, such as an end clamp, a marker or the enclosure. |
| [`BomRow`](#bomrow) |  |
| [`Component`](#component) | One physical device: every symbol with the same tag, on any sheet. |
| [`ComponentDetail`](#componentdetail) | All terminals of one component, from every place where it is drawn, with what is wired to them. |
| [`ContactPaths`](#contactpaths) | Follows a circuit through what can open: contacts, fuses, breakers and disconnects. |
| [`Conventions`](#conventions) | Symbols, tags and cross-references of a `DrawingConvention`. |
| [`DetailDrawing`](#detaildrawing) | Draws a `ComponentDetail` on as many pages as it needs. |
| [`DetailTerminal`](#detailterminal) |  |
| [`DetailWire`](#detailwire) | A wire at a terminal, with where it really ends: beyond off-page references. |
| [`DrawingConvention`](#drawingconvention) | How drawings look. |
| [`Fixture`](#fixture) | A DIN rail or a wire duct. |
| [`FixtureKind`](#fixturekind) |  |
| [`IoRow`](#iorow) |  |
| [`LayoutItem`](#layoutitem) | A component on the mounting plate, in millimeters from the plate's top-left corner. |
| [`LayoutLabel`](#layoutlabel) | What the plate says on an item. |
| [`LayoutState`](#layoutstate) |  |
| [`MountingPlace`](#mountingplace) | Where a component is. |
| [`Net`](#net) | Everything that is one electrical potential, across sheets and through feed-through terminals. |
| [`NetTerminal`](#netterminal) |  |
| [`PanelLayout`](#panellayout) | The mounting plate, with its own undo. |
| [`PanelLayoutDrawing`](#panellayoutdrawing) | Draws the mounting plate. |
| [`PartInfo`](#partinfo) | What the user entered about a component. |
| [`PhysicalData`](#physicaldata) | Outline sizes in millimeters: those of `DeviceDefinition.Sizes`, or else a guess to start from. |
| [`PhysicalSize`](#physicalsize) |  |
| [`PipingLink`](#pipinglink) | Joins a piping drawing with the wiring of a project: a component and a device with the same tag are one part. |
| [`PlacedWire`](#placedwire) |  |
| [`Placement`](#placement) | A symbol on a sheet. |
| [`PoweredPart`](#poweredpart) | Something on a piping component that needs wiring, such as the coil of a solenoid valve. |
| [`ProjectChecks`](#projectchecks) | Checks across a whole project. |
| [`ProjectHeat`](#projectheat) | What gets warm in the panel of a project, for a `PanelHeat`. |
| [`ProjectIndex`](#projectindex) | What follows from all sheets together. |
| [`ProjectIssue`](#projectissue) | A finding, with where to look and what it is based on. |
| [`ProjectLists`](#projectlists) | The lists for the workshop and for purchasing. |
| [`ProjectPages`](#projectpages) | The drawings of a project as pages at true size. |
| [`ProjectReports`](#projectreports) | The lists of a project as plain tables, for Excel and for paper. |
| [`ProjectSheet`](#projectsheet) | One drawing of a project. |
| [`ReferenceRow`](#referencerow) |  |
| [`TerminalRow`](#terminalrow) |  |
| [`TitleStrip`](#titlestrip) | The frame, heading and title block of the pages that are not wiring diagrams. |
| [`UiComponentDetail`](#uicomponentdetail) | Shows the detail drawing of a component. |
| [`UiPanelLayout`](#uipanellayout) | Shows the mounting plate, always as a whole. |
| [`WireNumbering`](#wirenumbering) |  |
| [`WireRow`](#wirerow) |  |
| [`WiringProject`](#wiringproject) | A panel: its sheets, the layout of its mounting plate and what the user entered about its parts. |
| [`WiringStandard`](#wiringstandard) | Requirements of a standard that a drawing can be compared with. |
| [`WiringStandards`](#wiringstandards) | UL 508A, NFPA 79 and IEC 60204-1, as far as public documents quote them. |

## Accessory

`sealed record Accessory`

A part that is bought but not drawn, such as an end clamp, a marker or the enclosure.

| Constructor | About |
|---|---|
| `Accessory(string? Manufacturer, string? PartNumber, string Description, int Quantity = 1)` | A part that is bought but not drawn, such as an end clamp, a marker or the enclosure. |

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Manufacturer` | `string?` |  |
| `PartNumber` | `string?` |  |
| `Quantity` | `int` |  |


## BomRow

`sealed record BomRow`

| Constructor | About |
|---|---|
| `BomRow(int Quantity, string Manufacturer, string PartNumber, string Description, string Tags)` |  |

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Manufacturer` | `string` |  |
| `PartNumber` | `string` |  |
| `Place` | `string` | Where the parts are: "Plate", "Door", "Field" or several of them. Empty when it is not known. |
| `Quantity` | `int` |  |
| `Tags` | `string` |  |


## Component

`sealed class Component`

One physical device: every symbol with the same tag, on any sheet.

| Property | Type | About |
|---|---|---|
| `Definition` | `DeviceDefinition` |  |
| `Key` | `string` | Stays the same when the tag changes, so that saved data can refer to it. |
| `Main` | `Placement` | The symbol of the device itself, rather than one of its contacts. |
| `Places` | `IReadOnlyList<Placement>` |  |
| `Tag` | `string` |  |


## ComponentDetail

`sealed class ComponentDetail`

All terminals of one component, from every place where it is drawn, with what is wired to them. It follows from the drawings, so it is always up to date and nothing on it counts twice in the lists.

| Constructor | About |
|---|---|
| `ComponentDetail(ProjectIndex index, Component component)` |  |

| Property | Type | About |
|---|---|---|
| `Component` | `Component` |  |
| `Left` | `IReadOnlyList<DetailTerminal>` | The terminals on top of the device, or on its left. |
| `Right` | `IReadOnlyList<DetailTerminal>` |  |
| `Terminals` | `IEnumerable<DetailTerminal>` |  |

| Method | About |
|---|---|
| `bool CanHave(Component component)` (static) | Without a tag there is no telling which wires belong to it. |
| `bool IsUseful(ProjectIndex index, Component component)` (static) | Whether a drawing of its own helps: many terminals, and several of them wired. |


## ContactPaths

`static class ContactPaths`

Follows a circuit through what can open: contacts, fuses, breakers and disconnects. Loads and coils end it.

Contacts of one device are told apart by their group, or by the usual marks such as 13-14 and 11-12-14. A contact marked in another way, such as 1-5-9 on a plug-in relay, is not followed.

| Method | About |
|---|---|
| `IEnumerable<Net> From(ProjectIndex index, Component component, string terminal, Func<Net, bool> stopAt)` (static) | The net of a terminal and every net that contacts can join to it, nearest first. Nets for which `stopAt` is true are given, but not followed further. |
| `bool IsLive(NetTerminal t)` (static) | Whether a terminal carries a voltage of its own device, or one that its device needs. |
| `IEnumerable<TerminalDefinition> OtherSides(DeviceDefinition device, TerminalDefinition terminal)` (static) | The terminals that a contact, fuse or pole of the device can join to this one. |


## Conventions

`static class Conventions`

Symbols, tags and cross-references of a `DrawingConvention`.

| Method | About |
|---|---|
| `string PositionText(DrawingConvention convention, int sheetNumber, DiagramSheet? sheet, Rect bounds)` (static) | "/2.4" for sheet 2, column 4, or "207" for a line number. |
| `SymbolStyle SymbolsOf(DrawingConvention convention)` (static) |  |
| `string TagOf(DrawingConvention convention, DeviceDefinition definition, int number)` (static) |  |
| `SheetZones ZonesOf(DrawingConvention convention, int sheetNumber)` (static) | IEC sheets have ten numbered columns. North American ones have line numbers on the left: 200 to 219 on sheet 2. |


## DetailDrawing

`sealed class DetailDrawing`

Draws a `ComponentDetail` on as many pages as it needs. The screen and the printed page share it.

| Constructor | About |
|---|---|
| `DetailDrawing(ProjectIndex index, Component component)` |  |

| Property | Type | About |
|---|---|---|
| `PageCount` | `int` |  |
| `PageSize` | `Size` | In units of 1/96 inch, at true size. |

| Method | About |
|---|---|
| `void Draw(DrawingContext context, DrawingPalette palette, int page)` |  |
| `IEnumerable<(Rect, Placement)> Targets(int page)` | Where the other ends of the wires stand on a page. |


## DetailTerminal

`sealed record DetailTerminal`

| Constructor | About |
|---|---|
| `DetailTerminal(TerminalDefinition Terminal, string Comment, IReadOnlyList<DetailWire> Wires)` |  |

| Property | Type | About |
|---|---|---|
| `Comment` | `string` |  |
| `Terminal` | `TerminalDefinition` |  |
| `Wires` | `IReadOnlyList<DetailWire>` |  |


## DetailWire

`sealed record DetailWire`

A wire at a terminal, with where it really ends: beyond off-page references.

| Constructor | About |
|---|---|
| `DetailWire(string Text, string To, string ToWhat, Placement? Target)` | A wire at a terminal, with where it really ends: beyond off-page references. |

| Property | Type | About |
|---|---|---|
| `Target` | `Placement?` | The symbol at the other end. Null when the wire ends at a reference that goes nowhere. |
| `Text` | `string` |  |
| `To` | `string` |  |
| `ToWhat` | `string` |  |


## DrawingConvention

`enum DrawingConvention`

How drawings look. These follow common practice; neither was checked against a standard.

| Value | About |
|---|---|
| `Iec` |  |
| `NorthAmerican` |  |


## Fixture

`sealed record Fixture`

A DIN rail or a wire duct. It is vertical when it is higher than wide; a rail never is.

| Constructor | About |
|---|---|
| `Fixture(string Id, FixtureKind Kind, double X, double Y, double Width, double Height)` | A DIN rail or a wire duct. It is vertical when it is higher than wide; a rail never is. |

| Property | Type | About |
|---|---|---|
| `Bounds` | `Rect` |  |
| `Breadth` | `double` | Across its length. |
| `Description` | `string` | What the parts list says, such as "DIN rail, 35 mm wide, 660 mm long". |
| `Height` | `double` |  |
| `Id` | `string` |  |
| `IsVertical` | `bool` |  |
| `Kind` | `FixtureKind` |  |
| `LeastLength` | `double` | The shortest it can be made by `PanelLayout.Resize`. |
| `Length` | `double` |  |
| `Manufacturer` | `string?` | For the parts list. |
| `PartNumber` | `string?` |  |
| `Width` | `double` |  |
| `X` | `double` |  |
| `Y` | `double` |  |

| Constant or field | About |
|---|---|
| `RailHeight` | Value: `35`. |


## FixtureKind

`enum FixtureKind`

| Value | About |
|---|---|
| `Rail` |  |
| `Duct` |  |


## IoRow

`sealed record IoRow`

| Constructor | About |
|---|---|
| `IoRow(string Key, string SheetId, string DeviceId, string Controller, string Type, string Terminal, string Label, string Kind, string ConnectedTo, string Wire, string Comment)` |  |

| Property | Type | About |
|---|---|---|
| `Comment` | `string` |  |
| `ConnectedTo` | `string` |  |
| `Controller` | `string` |  |
| `DeviceId` | `string` |  |
| `Key` | `string` |  |
| `Kind` | `string` |  |
| `Label` | `string` |  |
| `SheetId` | `string` |  |
| `State` | `string` |  |
| `Terminal` | `string` |  |
| `Type` | `string` |  |
| `Wire` | `string` |  |


## LayoutItem

`sealed record LayoutItem`

A component on the mounting plate, in millimeters from the plate's top-left corner.

| Constructor | About |
|---|---|
| `LayoutItem(string Key, double X, double Y, double Width, double Height)` | A component on the mounting plate, in millimeters from the plate's top-left corner. |

| Property | Type | About |
|---|---|---|
| `Bounds` | `Rect` |  |
| `ClearAbove` | `double` | Free space the maker asks for. |
| `ClearBelow` | `double` |  |
| `Clearance` | `Rect` |  |
| `Height` | `double` |  |
| `IsGuess` | `bool` | True while the size, or a part of it, has no source. |
| `Key` | `string` | The `Component.Key`. |
| `OnRail` | `bool` |  |
| `SizeSource` | `string?` | Where the size comes from. Null when it is only a guess to start from. |
| `Variant` | `string?` | The enclosure size of a drive, such as "B3". |
| `Width` | `double` |  |
| `X` | `double` |  |
| `Y` | `double` |  |


## LayoutLabel

`sealed record LayoutLabel`

What the plate says on an item.

| Constructor | About |
|---|---|
| `LayoutLabel(string Tag, string Name)` | What the plate says on an item. |

| Property | Type | About |
|---|---|---|
| `Name` | `string` |  |
| `Tag` | `string` |  |


## LayoutState

`sealed record LayoutState`

| Constructor | About |
|---|---|
| `LayoutState(double PlateWidth, double PlateHeight, ImmutableList<LayoutItem> Items, ImmutableList<Fixture> Fixtures)` |  |

| Property | Type | About |
|---|---|---|
| `Empty` (static) | `LayoutState` |  |
| `Fixtures` | `ImmutableList<Fixture>` |  |
| `Items` | `ImmutableList<LayoutItem>` |  |
| `Plate` | `Rect` |  |
| `PlateHeight` | `double` |  |
| `PlateWidth` | `double` |  |
| `WireAllowance` | `double` | Added to each estimated wire length for ends and slack, in millimeters. |

| Method | About |
|---|---|
| `LayoutItem? Find(string key)` |  |


## MountingPlace

`enum MountingPlace`

Where a component is.

| Value | About |
|---|---|
| `Plate` | On the mounting plate. |
| `Door` | In the door or a wall of the enclosure. |
| `Field` | Outside the enclosure, on the machine or in the pipes. |


## Net

`sealed class Net`

Everything that is one electrical potential, across sheets and through feed-through terminals.

| Property | Type | About |
|---|---|---|
| `Ends` | `IEnumerable<NetTerminal>` | Terminals of devices, without the terminal blocks in between. |
| `IsEarth` | `bool` |  |
| `Terminals` | `IReadOnlyList<NetTerminal>` |  |
| `Wires` | `IReadOnlyList<PlacedWire>` |  |


## NetTerminal

`sealed record NetTerminal`

| Constructor | About |
|---|---|
| `NetTerminal(Component Component, Placement Place, TerminalDefinition Terminal)` |  |

| Property | Type | About |
|---|---|---|
| `Component` | `Component` |  |
| `Name` | `string` |  |
| `Place` | `Placement` |  |
| `Terminal` | `TerminalDefinition` |  |


## PanelLayout

`sealed class PanelLayout`

The mounting plate, with its own undo. Every call is one step.

| Property | Type | About |
|---|---|---|
| `CanRedo` | `bool` |  |
| `CanUndo` | `bool` |  |
| `State` | `LayoutState` |  |

| Method | About |
|---|---|
| `Fixture AddFixture(FixtureKind kind, bool isVertical = false)` | Adds a rail or duct below the others, or a vertical duct at the left edge, or beside those that are there. |
| `LayoutState Arrange(LayoutState state, IEnumerable<LayoutItem> items)` (static) | A first arrangement: what is screwed to the plate at the top with its cooling space, then rails with a duct above each. The plate grows in height when it has to, never in width. Vertical ducts near the left and right edge stay, and the rest goes between them. |
| `void ClearHistory()` | Forgets the steps to undo and redo, such as after loading another layout. |
| `bool Collides(LayoutItem a, LayoutItem b)` (static) | True when one item is in the other or in its free space. |
| `void Commit(LayoutState next)` |  |
| `bool Inside(LayoutState state, LayoutItem item)` (static) |  |
| `bool Overlap(Rect a, Rect b)` (static) | Touching edges do not overlap. |
| `LayoutState Place(LayoutState state, LayoutItem item, Func<string, LayoutLabel?>? labelOf = null)` (static) | Places an item at the first free spot, on a rail when it needs one. |
| `void Redo()` |  |
| `void Remove(string id)` |  |
| `void Resize(string id, bool atStart, double to)` | Like `PanelLayout.Resized`, as a step to undo. |
| `Fixture Resized(LayoutState state, Fixture fixture, bool atStart, double to)` (static) | Moves one end of a rail or duct to a place along its length: x, or y of a vertical one. It keeps to the grid, the plate and `Fixture.LeastLength`. |
| `void Restore(LayoutState state)` | Takes the layout from a file. It is no step to undo, and the steps before it stay: see `PanelLayout.ClearHistory`. |
| `Point Snap(LayoutState state, LayoutItem item, Point position)` (static) | Where an item lands: on the grid, inside the plate, and centered on a rail that is near. |
| `void Turn(string id)` | Makes a horizontal duct vertical, or the other way round, about its middle. It is shortened to fit the plate. A rail stays as it is. |
| `void Undo()` |  |
| `void Update(string key, Func<LayoutItem, LayoutItem> change)` |  |

| Event | About |
|---|---|
| `Changed` |  |

| Constant or field | About |
|---|---|
| `Grid` | Value: `5`. |
| `SnapDistance` | Value: `25`. |


## PanelLayoutDrawing

`static class PanelLayoutDrawing`

Draws the mounting plate. The screen and the printed page share it.

| Method | About |
|---|---|
| `void Draw(DrawingContext context, LayoutState state, Func<string, LayoutLabel?> labelOf, DrawingPalette palette, double scale, string? selected = null, LayoutItem? moving = null, Fixture? movingFixture = null)` (static) |  |


## PartInfo

`sealed record PartInfo`

What the user entered about a component. Null follows the device library.

| Constructor | About |
|---|---|
| `PartInfo(string? Manufacturer = null, string? PartNumber = null, string? Description = null)` | What the user entered about a component. Null follows the device library. |

| Property | Type | About |
|---|---|---|
| `Accessories` | `ImmutableList<Accessory>` | Parts that come with it, for the parts list. |
| `Description` | `string?` |  |
| `HeatLoss` | `double?` | What it gives off inside the panel at full load, in watts, for `ProjectHeat`. Null follows the device library. |
| `Manufacturer` | `string?` |  |
| `OnPlate` | `bool?` | The same as `PartInfo.Place`, without telling door and field apart. False leaves a component on the door there. |
| `PartNumber` | `string?` |  |
| `Place` | `MountingPlace?` | Null follows the kind of device. |
| `RatedCurrent` | `double?` | In amperes: the rating or setting of a fuse or breaker, or the full-load current of a motor or heater. Only for checks against a `WiringStandard`. |


## PhysicalData

`static class PhysicalData`

Outline sizes in millimeters: those of `DeviceDefinition.Sizes`, or else a guess to start from.

| Method | About |
|---|---|
| `LayoutItem ItemFor(Component component, PhysicalSize? size = null)` (static) |  |
| `IReadOnlyList<PhysicalSize> SizesOf(DeviceDefinition definition)` (static) | The sizes a device comes in, the first one being the default. |

| Constant or field | About |
|---|---|
| `NotStated` | End the source of a size with this when it is known only in part. It then shows as a guess. Value: `not stated`. |


## PhysicalSize

`sealed record PhysicalSize`

| Constructor | About |
|---|---|
| `PhysicalSize(string? Variant, double Width, double Height, double Clearance, bool OnRail, string? Source)` | `Source`: Document and PDF page. Null marks a guess that the user has to confirm. |

| Property | Type | About |
|---|---|---|
| `Clearance` | `double` |  |
| `Height` | `double` |  |
| `OnRail` | `bool` |  |
| `Source` | `string?` | Document and PDF page. Null marks a guess that the user has to confirm. |
| `Variant` | `string?` |  |
| `Width` | `double` |  |


## PipingLink

`static class PipingLink`

Joins a piping drawing with the wiring of a project: a component and a device with the same tag are one part. The minus sign in front of an IEC tag does not count, so SV-1 and -SV-1 are the same.

| Method | About |
|---|---|
| `DiagramDevice AddWiring(ProjectSheet sheet, DiagramDevice component, PoweredPart part, DeviceDefinition device)` (static) | Puts the wiring device of a piping component on a sheet, with the same tag and without wires. |
| `bool CanBe(DeviceDefinition piping, DeviceDefinition device)` (static) | Whether a wiring device could be the same part as a piping component, going by what they are: a compressor, a pump and its motor, a transmitter or a switch for the same quantity. |
| `IReadOnlyList<Component> Candidates(ProjectIndex index, WiringDocument piping, DiagramDevice component)` (static) | The wiring devices that could be a piping component under another tag. Both are in the parts list then. Empty when the component is joined already, and when there is a device under its tag. A device that belongs to another component is left out. |
| `IEnumerable<ProjectIssue> Check(ProjectIndex index, WiringDocument piping, string sheetId)` (static) | Valves that are only in the piping or only in the wiring, those that are not the same valve in both, and components that may be in the parts list twice because their tags differ. Nothing while there is no piping. |
| `Component? Find(ProjectIndex index, string tag)` (static) | The wiring device with a tag, or null. |
| `DiagramDevice? Find(WiringDocument piping, Component device)` (static) | The piping component that a wiring device belongs to, or null. |
| `bool IsPart(DiagramDevice component)` (static) | Whether a piping component is something to order. Pipe fittings and the marks at the end of a pipe are not: they follow from the pipework. |
| `bool IsSame(string tag, string other)` (static) |  |
| `IReadOnlyList<PoweredPart> PartsOf(DeviceDefinition piping)` (static) | What of a piping component needs wiring. Empty for a hand valve, and for everything that is not a valve. |
| `string TagOf(DiagramDevice component, PoweredPart part)` (static) |  |
| `IReadOnlyList<Component> WiredAs(ProjectIndex index, DiagramDevice component)` (static) | The wiring devices that are the same part as a piping component, its own tag first. A valve of another type under its tag is not. |


## PlacedWire

`sealed record PlacedWire`

| Constructor | About |
|---|---|
| `PlacedWire(ProjectSheet Sheet, int SheetNumber, DiagramWire Wire)` |  |

| Property | Type | About |
|---|---|---|
| `Sheet` | `ProjectSheet` |  |
| `SheetNumber` | `int` |  |
| `Wire` | `DiagramWire` |  |


## Placement

`sealed record Placement`

A symbol on a sheet.

| Constructor | About |
|---|---|
| `Placement(ProjectSheet Sheet, int SheetNumber, DiagramDevice Device, string Position)` | A symbol on a sheet. |

| Property | Type | About |
|---|---|---|
| `Device` | `DiagramDevice` |  |
| `Position` | `string` |  |
| `Sheet` | `ProjectSheet` |  |
| `SheetNumber` | `int` |  |


## PoweredPart

`sealed record PoweredPart`

Something on a piping component that needs wiring, such as the coil of a solenoid valve.

| Constructor | About |
|---|---|
| `PoweredPart(string Suffix, IReadOnlyList<string> Offers, IReadOnlyList<string> Also, bool IsRequired = true)` | Something on a piping component that needs wiring, such as the coil of a solenoid valve. |

| Property | Type | About |
|---|---|---|
| `Also` | `IReadOnlyList<string>` | Ids of wiring devices that can stand for it as well, such as the general solenoid valve. |
| `IsRequired` | `bool` | False when it also comes without a coil, such as a main valve with mechanical pilots only. |
| `Offers` | `IReadOnlyList<string>` | Ids of the wiring devices that are this part, the usual one first. |
| `Suffix` | `string` | What its tag has after that of the component. Empty but for the second part of a valve station with two. |

| Method | About |
|---|---|
| `bool Fits(DeviceDefinition device)` |  |


## ProjectChecks

`static class ProjectChecks`

Checks across a whole project. They find slips in the drawings, and what a derived project adds in `WiringProject.Check`, such as known wiring mistakes at certain devices. With `WiringProject.Standards` they also compare wire colors, sizes and marks with UL 508A, NFPA 79 or IEC 60204-1. That is a small part of each: no finding is not compliance, and nothing here assesses a safety function.

| Method | About |
|---|---|
| `ProjectIssue At(Component c, IssueSeverity severity, string area, string message, string source = "")` (static) | A finding at a component. |
| `bool IsFull(ProjectSheet sheet)` (static) | Whether the devices, with the room that their wires need, take up more than half of a sheet. |
| `bool IsFull(DiagramSheet paper, IEnumerable<DiagramDevice> devices)` (static) |  |
| `string Label(Component c)` (static) | Its tag and name, for the text of a finding. |
| `IReadOnlyList<ProjectIssue> Run(WiringProject project)` (static) |  |


## ProjectHeat

`sealed record ProjectHeat`

What gets warm in the panel of a project, for a `PanelHeat`.

| Constructor | About |
|---|---|
| `ProjectHeat(IReadOnlyList<HeatSource> Sources, IReadOnlyList<Component> Unknown)` | What gets warm in the panel of a project, for a `PanelHeat`. |

| Property | Type | About |
|---|---|---|
| `Sources` | `IReadOnlyList<HeatSource>` | The components on the plate and in the door whose heat is known, a source for each. |
| `Unknown` | `IReadOnlyList<Component>` | Those whose heat nobody entered. The estimate is too low by what they give off. |

| Method | About |
|---|---|
| `ProjectHeat Of(ProjectIndex index)` (static) | Takes `PartInfo.HeatLoss`, or else `DeviceDefinition.HeatLoss`. Terminal blocks and references to other sheets count only when it is set. |


## ProjectIndex

`sealed class ProjectIndex`

What follows from all sheets together. It describes one moment; the project makes a new one after an edit.

| Property | Type | About |
|---|---|---|
| `Components` | `IReadOnlyList<Component>` |  |
| `Details` | `IReadOnlyList<Component>` | The components with a detail drawing, in its order: D1, D2 and so on. |
| `Links` | `ILookup<string, Placement>` | Off-page references by name. Large and small letters are the same. |
| `Nets` | `IReadOnlyList<Net>` |  |
| `Project` | `WiringProject` |  |

| Method | About |
|---|---|
| `Component? ComponentOf(ProjectSheet sheet, string deviceId)` |  |
| `Component? FindComponent(string key)` |  |
| `bool IsOnPlate(Component component)` |  |
| `bool IsWired(Component component, string terminal)` | Whether a terminal has a wire of its own, on any sheet. |
| `LayoutLabel? LabelOf(string key)` | What the mounting plate says on a component. Null when it is no longer in the project. |
| `Net NetOf(Component component, string terminal)` |  |
| `Net NetOf(PlacedWire wire)` |  |
| `string? NoteOf(ProjectSheet sheet, DiagramDevice device)` | What a drawing says at a device: its other places, and its detail drawing such as "D1". |
| `string? OtherPlaces(ProjectSheet sheet, DiagramDevice device)` | Where else a device or a reference is drawn, such as "/2.4 /3.1", or null when nowhere. |
| `PartInfo PartOf(Component component)` | What the user entered for a component, or an empty record. |
| `MountingPlace PlaceOf(Component component)` |  |


## ProjectIssue

`sealed record ProjectIssue`

A finding, with where to look and what it is based on.

| Constructor | About |
|---|---|
| `ProjectIssue(IssueSeverity Severity, string Area, string Message, string? SheetId = null, IReadOnlyList<string>? ItemIds = null)` | A finding, with where to look and what it is based on. |

| Property | Type | About |
|---|---|---|
| `Area` | `string` |  |
| `ItemIds` | `IReadOnlyList<string>?` |  |
| `Message` | `string` |  |
| `Reference` | `StandardReference?` | The clause of a standard it is about, for a finding of a `WiringStandard`. |
| `Severity` | `IssueSeverity` |  |
| `SheetId` | `string?` |  |
| `Source` | `string` | The document behind the finding, if one is. |


## ProjectLists

`static class ProjectLists`

The lists for the workshop and for purchasing. All follow from the drawings.

| Method | About |
|---|---|
| `IReadOnlyList<BomRow> Bom(ProjectIndex index, WiringDocument? piping = null, string pipingSheetId = "")` (static) | The parts to buy: components, what the user added as `PartInfo.Accessories`, and the rails and ducts of the mounting plate, a row for each length. |
| `string DescriptionOf(ProjectIndex index, Component component)` (static) |  |
| `IReadOnlyList<IoRow> Io(ProjectIndex index)` (static) | Every input, output and bus terminal of the controllers, modules and drives of a make. General symbols are left out. |
| `IReadOnlyList<ReferenceRow> References(ProjectIndex index)` (static) | Off-page references, and devices drawn in more than one place. |
| `IReadOnlyList<TerminalRow> Terminals(ProjectIndex index)` (static) | The terminal strips, with what is wired to each side. |
| `IReadOnlyList<WireRow> Wires(ProjectIndex index)` (static) | The real wires. One that is drawn in two parts, with an off-page reference between them, is one row. Where a reference has more than two places, the first one feeds all others; another order of the same connections is just as right. |


## ProjectPages

`static class ProjectPages`

The drawings of a project as pages at true size. `ReportPages` prints them, together with pages of the app's own.

| Method | About |
|---|---|
| `IEnumerable<FrameworkElement> Details(ProjectIndex index)` (static) | The detail drawings of `ProjectIndex.Details`. |
| `FrameworkElement PanelLayout(ProjectIndex index, string name)` (static) | The mounting plate on A4, in the largest scale that fits. |
| `IEnumerable<FrameworkElement> Sheets(WiringProject project)` (static) | Every sheet, with its cross-references. |


## ProjectReports

`static class ProjectReports`

The lists of a project as plain tables, for Excel and for paper.

| Method | About |
|---|---|
| `IReadOnlyList<ReportTable> All(ProjectIndex index, WiringDocument? piping = null, string pipingSheetId = "")` (static) |  |


## ProjectSheet

`sealed class ProjectSheet`

One drawing of a project.

| Constructor | About |
|---|---|
| `ProjectSheet(string id, string title, WiringDocument document)` | One drawing of a project. |

| Property | Type | About |
|---|---|---|
| `Document` | `WiringDocument` |  |
| `Id` | `string` |  |
| `Title` | `string` |  |


## ReferenceRow

`sealed record ReferenceRow`

| Constructor | About |
|---|---|
| `ReferenceRow(string SheetId, string DeviceId, string Name, string Kind, string Position, string Symbol, string Others)` |  |

| Property | Type | About |
|---|---|---|
| `DeviceId` | `string` |  |
| `Kind` | `string` |  |
| `Name` | `string` |  |
| `Others` | `string` |  |
| `Position` | `string` |  |
| `SheetId` | `string` |  |
| `Symbol` | `string` |  |


## TerminalRow

`sealed record TerminalRow`

| Constructor | About |
|---|---|
| `TerminalRow(string Strip, string Terminal, string WiresA, string ToA, string WiresB, string ToB)` |  |

| Property | Type | About |
|---|---|---|
| `Strip` | `string` |  |
| `Terminal` | `string` |  |
| `ToA` | `string` |  |
| `ToB` | `string` |  |
| `WiresA` | `string` |  |
| `WiresB` | `string` |  |


## TitleStrip

`static class TitleStrip`

The frame, heading and title block of the pages that are not wiring diagrams.

| Method | About |
|---|---|
| `void Draw(DrawingContext context, DrawingPalette palette, Size page, WiringProject project, string heading, string about, string sheet, int number, int count)` (static) |  |
| `Size PageSizeOf(WiringProject project)` (static) | A3 or ANSI B, landscape, in units of 1/96 inch. |

| Constant or field | About |
|---|---|
| `Margin` | From the edge of the paper to the frame, and the height of the title block. Value: `38`. |
| `Height` | From the edge of the paper to the frame, and the height of the title block. Value: `44`. |


## UiComponentDetail

`sealed class UiComponentDetail : UiZoomSurface`

Shows the detail drawing of a component. A click on the other end of a wire goes there.

| Method | About |
|---|---|
| `void Show(ProjectIndex index, Component component, bool fit)` |  |

| Event | About |
|---|---|
| `TargetClicked` |  |


## UiPanelLayout

`sealed class UiPanelLayout : FrameworkElement`

Shows the mounting plate, always as a whole. Drag to move, and drag an end of the selected rail or duct to resize it. While it has focus, the arrow keys move, Shift with an arrow key resizes a rail or duct, R turns a duct, and Delete, Ctrl+Z and Ctrl+Y work.

| Property | Type | About |
|---|---|---|
| `LabelOf` | `Func<string, LayoutLabel?>` | What an item says, by its key. For a project: `key => project.Index.LabelOf(key)`. An item without a label is not drawn. |
| `Layout` | `PanelLayout?` | What is shown and edited. It can be used without a project. |
| `Selected` | `string?` | The key of an item, or the id of a rail or duct. |

| Event | About |
|---|---|
| `SelectedChanged` |  |


## WireNumbering

`enum WireNumbering`

| Value | About |
|---|---|
| `Sequential` |  |
| `BySheet` |  |


## WireRow

`sealed record WireRow`

| Constructor | About |
|---|---|
| `WireRow(string SheetId, string WireId, int Sheet, string Number, string From, string To, string Circuit, double? Voltage, string Size, string Color, double? Length, bool IsEstimate, string Place)` | `Length`: In meters: the length on the wire, or else an estimate from the layout. `Place`: "Panel" with both ends on the mounting plate, "Door" with an end on the door, "Field" with an end outside. |

| Property | Type | About |
|---|---|---|
| `Circuit` | `string` |  |
| `Color` | `string` |  |
| `From` | `string` |  |
| `IsEstimate` | `bool` |  |
| `Length` | `double?` | In meters: the length on the wire, or else an estimate from the layout. |
| `LengthText` | `string` |  |
| `Number` | `string` |  |
| `Place` | `string` | "Panel" with both ends on the mounting plate, "Door" with an end on the door, "Field" with an end outside. |
| `Sheet` | `int` |  |
| `SheetId` | `string` |  |
| `Size` | `string` |  |
| `To` | `string` |  |
| `Voltage` | `double?` |  |
| `WireId` | `string` |  |


## WiringProject

`class WiringProject`

A panel: its sheets, the layout of its mounting plate and what the user entered about its parts. A tag that is on several sheets is one component, and off-page references with one name are one potential. An app derives from it to add data of its own.

| Constructor | About |
|---|---|
| `WiringProject(DeviceLibrary library)` |  |

| Property | Type | About |
|---|---|---|
| `Colors` | `WireColorProfile` |  |
| `Convention` | `DrawingConvention` |  |
| `Details` | `IReadOnlyList<string>` | Keys of the components with a detail drawing. One that is deleted stays here, so that undo brings its drawing back. |
| `FirstManufacturer` | `string?` | The maker whose parts `ProjectLists.Bom` puts first. Null for none. |
| `Index` | `ProjectIndex` | Components, potentials and references worked out from all sheets. |
| `IoComments` | `IReadOnlyDictionary<string, string>` | Notes on controller inputs and outputs, by `WiringProject.IoKey`. |
| `IsDirty` | `bool` |  |
| `Layout` | `PanelLayout` |  |
| `Library` | `DeviceLibrary` |  |
| `Numbering` | `WireNumbering` |  |
| `Parts` | `IReadOnlyDictionary<string, PartInfo>` |  |
| `Sheets` | `ReadOnlyObservableCollection<ProjectSheet>` |  |
| `Standards` | `IReadOnlyList<WiringStandard>` | Standards that `ProjectChecks` compares the drawings with. None to begin with. |

| Method | About |
|---|---|
| `void AddDetails(IEnumerable<Component> components)` | Gives components a drawing with all their connections. |
| `ProjectSheet AddSheet(string title, PaperSize? size = null)` | Adds an empty sheet of the same size as the last one, or A3. |
| `ProjectSheet Attach(ProjectSheet sheet)` | Adds a sheet with its drawing, such as one from a file. |
| `DiagramDevice ContinueOn(ProjectSheet target, DiagramDevice link)` | Puts a reference with the same name on another sheet, near the top left, and returns it. |
| `string IoKey(string componentKey, string terminal)` (static) |  |
| `void Join(ProjectSheet sheet, TerminalRef from, ProjectSheet other, TerminalRef to, Func<DiagramWire, DiagramWire> change)` | Wires two terminals. When they are on different sheets, a new off-page reference on each joins them. |
| `bool KeepsTag(Component component)` | Whether `WiringProject.RetagDevices` leaves the tag of a component, such as when another drawing refers to it. |
| `void MarkSaved()` | Call it after saving or loading. |
| `IReadOnlyList<DiagramDevice> MoveDevices(ProjectSheet source, IEnumerable<string> ids, ProjectSheet target)` | Moves devices with the wires between them, and texts, to another sheet. A wire to a device that stays is cut in two, joined by a new off-page reference on both sheets. References that only the moved devices use go along, and a pair of references that meets on one sheet becomes a wire again. Modules that share an expansion chain always move together, because their connector cannot go through a reference. This cannot be undone, so it also clears the undo steps of both sheets. |
| `void MoveSheet(ProjectSheet sheet, int by)` |  |
| `int NumberOf(ProjectSheet sheet)` |  |
| `void RemoveDetail(Component component)` |  |
| `void RemoveSheet(ProjectSheet sheet)` | Removes a sheet with everything on it. This cannot be undone. A project keeps at least one sheet. |
| `void RenameSheet(ProjectSheet sheet, string title)` |  |
| `void RenumberWires(bool keepChosen = true)` | Gives every potential one number across all sheets. Protective earth becomes PE. One undo step per sheet. |
| `void Restore(DrawingConvention convention, WireNumbering numbering, WireColorProfile colors, IEnumerable<KeyValuePair<string, PartInfo>> parts, IEnumerable<KeyValuePair<string, string>> comments, IEnumerable<string> details)` | Takes what a file holds about the whole project. Attach the sheets after this. |
| `void RetagDevices()` | Gives every device a new tag in reading order. Symbols that shared a tag still do; off-page references keep their names. |
| `void SetColors(WireColorProfile colors)` | Gives the wires on all sheets their colors. The drawings get no undo step for it. |
| `void SetConvention(DrawingConvention convention)` | Chooses the symbols on all sheets, and how new devices are tagged. The drawings get no undo step for it. |
| `void SetIoComment(string key, string comment)` |  |
| `void SetNumbering(WireNumbering numbering)` |  |
| `void SetPart(string componentKey, PartInfo part)` | Keeps what the user entered about a component. |
| `void SetStandards(IEnumerable<WiringStandard> standards)` | Chooses the standards to check against. The wire colors stay: use `WiringProject.SetColors` with `WiringStandard.Colors` to take over those of a standard. |
| `ImmutableList<LegendDetail> TitleBlock(string sheet)` | What the title block of a sheet says, on drawings and printed pages. |

| Event | About |
|---|---|
| `Changed` | Raised after any edit, also one on a sheet or in the layout. |

| Constant or field | About |
|---|---|
| `PanelKey` | For `WiringProject.SetPart`: the panel as a whole. Its `PartInfo.Accessories` are parts that belong to no component, such as the enclosure. Value: ``. |


## WiringStandard

`sealed record WiringStandard`

Requirements of a standard that a drawing can be compared with. Switch it on with `WiringProject.SetStandards`. It covers a small part of the standard: a project without findings does not comply because of that. Make one of your own from your copy of a standard.

| Constructor | About |
|---|---|
| `WiringStandard(string Id, string Name, string Edition, Func<ProjectIndex, IEnumerable<ProjectIssue>> Check)` | Requirements of a standard that a drawing can be compared with. Switch it on with `WiringProject.SetStandards`. It covers a small part of the standard: a project without findings does not comply because of that. Make one of your own from your copy of a standard. |

| Property | Type | About |
|---|---|---|
| `Check` | `Func<ProjectIndex, IEnumerable<ProjectIssue>>` | Finds what differs from the standard. It runs after every edit. |
| `Colors` | `WireColorProfile?` | The colors it asks for. Null leaves the project's own. |
| `Edition` | `string` | The editions its requirements were taken from. |
| `Id` | `string` | Saved in project files, so keep it stable. |
| `Name` | `string` |  |
| `NotChecked` | `string` | What it asks for that is not checked, in a sentence for the user. |


## WiringStandards

`static class WiringStandards`

UL 508A, NFPA 79 and IEC 60204-1, as far as public documents quote them. The library's authors did not have the standards themselves: every requirement names the clause and the document that quotes it, so that it can be compared with the edition that applies. See docs/standards.md.

| Property | Type | About |
|---|---|---|
| `All` (static) | `IReadOnlyList<WiringStandard>` |  |
| `Iec60204` (static) | `WiringStandard` | Electrical equipment of machines, outside North America; EN 60204-1 in Europe. Its colors for neutral wires are not those of UL 508A and NFPA 79, and it gives sizes in mm², so a project cannot follow it and one of those in every point. |
| `Nfpa79` (static) | `WiringStandard` | Electrical equipment of industrial machinery. |
| `Ul508A` (static) | `WiringStandard` | Industrial control panels. The rules of part 2 for industrial machinery, clause 66, are included. |

| Method | About |
|---|---|
| `WiringStandard? Find(string id)` (static) |  |

