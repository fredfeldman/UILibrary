# Projects of several sheets

[All documentation](README.md)

A `WiringDocument` is one drawing. A `WiringProject` holds all drawings of a panel and knows what they mean together: which symbols are one device, which wires are
one potential, and what has to be bought, cut and labeled. The [Panel Wiring app](https://github.com/fredfeldman/PanelWiring) is built on it.

## Make a project

```csharp
var project = new WiringProject(DeviceLibrary.CreateDefault());
ProjectSheet power = project.AddSheet("Power"), control = project.AddSheet("Control");
Diagram.Document = power.Document;                       // a UiWiringDiagram shows one sheet
project.Changed += (_, _) => ShowLists(project.Index);   // after any edit on any sheet
```

- **One tag, one device.** A relay whose coil is on sheet 1 and whose contact is on sheet 3 has the same tag on both.
- **Off-page references** continue a wire on another sheet. References with the same tag, in large or small letters, are one potential. They are in the device list as `OffPageReferences`.
- `SetConvention` switches all sheets between IEC and North American symbols, tags and cross-references.
- `RenumberWires` and `RetagDevices` number across all sheets. `MoveDevices` moves devices to another sheet and joins what it cuts with references.
- **Chosen wire numbers stay.** A number that the user types, such as `24V`, has `KeepsNumber`, and the inspector shows it as **Keep when renumbering**. `RenumberWires` leaves it, gives it to
  the other wires of that potential, and to no other. `RenumberWires(keepChosen: false)` numbers everything.
- **Numbers by sheet.** After `SetNumbering(WireNumbering.BySheet)`, a new wire gets the next number of its sheet, such as 106 after 101 to 105. Wires that are there already keep theirs until `RenumberWires`.

`project.Index` has the components, potentials (`Nets`) and references. It describes one moment, so take it again after an edit.

To show the other places of a device next to it, such as `/3.4`:

```csharp
Diagram.DeviceNote = device => project.Index.NoteOf(power, device);
```

## Lists and checks

| Call | Gives |
|---|---|
| `ProjectLists.Bom(index)` | Parts, with what the user entered in `project.SetPart`. Give it a piping drawing too, and its components are in the list. Accessories, rails and ducts are in it, and `Place` tells where a part goes |
| `ProjectLists.Wires(index)` | Every real wire. One drawn in two parts is one row. Where the parts differ in size, color or circuit it has both, such as "1.5 mm² / 2.5 mm²", and the checks warn |
| `ProjectLists.Terminals(index)`, `Io(index)`, `References(index)` | Terminal strips, controller inputs and outputs, cross-references |
| `ProjectReports.All(index)` | All of them as plain tables |
| `ProjectChecks.Run(project)` | Slips in the drawings, and what `Check` of your project adds |

A wire's place is `Panel` between two parts on the plate, `Door` with an end on the door, and `Field` with an end outside.

Parts count as on a single drawing: real parts and terminals with one tag count one by one, and the symbols of one device once.

The checks also warn about a contact whose relay is not in the project: nothing else has its tag. A contact with a part number of its own is left alone.

## What the user enters about a part

`project.SetPart(component.Key, …)` keeps it, and `project.Index.PartOf(component)` gives it back:

```csharp
project.SetPart(relay.Key, new PartInfo(PartNumber: "ABC-1")
{
    Place = MountingPlace.Door,                                     // Plate, Door or Field; null follows the device
    Accessories = [new Accessory("Acme", "SOCKET-1", "Relay socket")],
});
project.SetPart(WiringProject.PanelKey, new PartInfo { Accessories = [new(null, "BOX-1", "Enclosure"), new(null, "EC-1", "End clamp", 12)] });
```

- `PanelKey` stands for the whole panel, for parts that belong to no component.
- `SetPart` replaces all of it. To change one thing, use `project.Index.PartOf(component) with { … }`.
- Accessories count once for a tag, however many symbols or terminals have it.
- `HeatLoss` is what a component gives off in the panel, in watts. [`ProjectHeat`](service-tools.md#from-a-project) adds it up.
- `PartInfo` can be saved as JSON as it is. `OnPlate` is the older form of `Place`, and old files still load.

`project.SetStandards` adds a comparison with [a small part of UL 508A, NFPA 79 and IEC 60204-1](standards.md). No finding is not compliance with any standard, and nothing in the checks
assesses a safety function.

## Excel and print

```csharp
UiExport.SaveExcel(ProjectReports.All(project.Index), "lists.xlsx");      // a sheet for each list

List<FrameworkElement> pages = [.. ProjectPages.Sheets(project), .. ProjectPages.Details(project.Index), ProjectPages.PanelLayout(project.Index, "Pump panel")];
foreach (var list in ProjectReports.All(project.Index)) pages.AddRange(ReportPages.Of(list, list.Name, "Revision A"));
ReportPages.Print(pages, "Pump panel");                                    // pages of any size in one print job
```

`ReportPages.Draw` makes a page of your own.

## Mounting plate

`project.Layout` has the plate, its rails and ducts, and where each component is, in millimeters. `UiPanelLayout` shows and edits it:

```csharp
Plate.Layout = project.Layout;
Plate.LabelOf = key => project.Index.LabelOf(key);
var onPlate = project.Index.Components.Where(project.Index.IsOnPlate);
project.Layout.Commit(PanelLayout.Arrange(project.Layout.State, onPlate.Select(c => PhysicalData.ItemFor(c))));
```

A size comes from the `Sizes` of the device, and `SizeSource` names the document. **All other sizes are guesses to start from**: `IsGuess` is true, the outline is
dashed and the checks say so. Without a project, give the items keys of your own.

By mouse and keyboard:

| To do this | Do that |
|---|---|
| Move a part, rail or duct | Drag it, or use the arrow keys. A rail takes along what is on it |
| Make a rail or duct longer or shorter | Select it and drag one of its ends, or press Shift with an arrow key. What is on the rail stays where it is |
| Turn a duct | R |
| Remove it, undo, redo | Del, Ctrl+Z, Ctrl+Y |

```csharp
Fixture side = project.Layout.AddFixture(FixtureKind.Duct, isVertical: true);
project.Layout.Resize(side.Id, atStart: false, to: 600);           // its lower end
```

- A duct is vertical when it is higher than wide. A rail is always horizontal.
- `Arrange` lays all rails and ducts anew, but keeps vertical ducts near the left and right edge and works between them.
- The parts list has a row for each length of rail and duct. Set `Manufacturer` and `PartNumber` of a `Fixture`, and new ones of that width get the same.
- A part on the plate whose place is the door or the field gets a note in the checks.
- A component that is deleted stays in the layout, so that undo brings it back to its place. It is not drawn and is not in the way of others. For the same in `PanelLayout.Place`, give it `LabelOf` as the last argument.
- `Restore` takes a layout from a file. When the project had another layout before, call `ClearHistory` after it, so that undo does not bring that one back.

## Devices of your own maker

[Devices](devices.md#devices-of-your-own-maker) tells how to describe them. Checks for them go into your project: override `Check`, which `ProjectChecks.Run` includes.

```csharp
public sealed class AcmeProject(DeviceLibrary library) : WiringProject(library)
{
    protected override IEnumerable<ProjectIssue> Check(ProjectIndex index) => index.Components
        .Where(c => c.Definition.Id == "acme-drive" && index.NetOf(c, "ENABLE").Wires.Count == 0)
        .Select(c => ProjectChecks.At(c, IssueSeverity.Warning, "Drive", $"{ProjectChecks.Label(c)}: the enable input is not connected.", "Acme manual 7, page 12"));
}
```

`FirstManufacturer`, set when the project is made, puts the parts of one maker first in the parts list. `ContactPaths` follows a wire through contacts and fuses, and `document.Replaced` gives a drawing in which one device
became another.

`DeviceDefinition.Kind` says what a device is, such as a valve or a drive. The library works it out for its own devices; set it on yours, so that lists and checks treat them right.

## Add your own data

Derive from `WiringProject`. Override `TitleBlock` for the fields of the title block, call `Touch()` after an edit of your data, and override `OnComponentsMoved` when you store
something by the key of a component.

The library does not save projects. `DiagramJson` saves each sheet; the app's `ProjectJson` shows a complete file.

## A drawing of your own

`UiZoomSurface` is the base of the detail drawing and the app's piping page. Derive from it, draw in `DrawContent`, and it zooms with Ctrl+wheel, pans by dragging and scales when its size changes. `DrawingPalette`
has the colors of the theme for the screen, and black on white for print, so that one method draws both.

## Join piping with wiring

`PipingLink` compares a piping drawing with the wiring. A component and a device with the same tag are one part; a leading minus sign does not count.

```csharp
foreach (var issue in PipingLink.Check(project.Index, piping, "piping")) Console.WriteLine(issue.Message);

var part = PipingLink.PartsOf(valve.Definition)[0];                              // empty for a hand valve
PipingLink.AddWiring(project.Sheets[0], valve, part, library.Find(part.Offers[0])!);
```

To have the findings in `ProjectChecks.Run`, override `WiringProject.Check`. Override `KeepsTag` so that `RetagDevices` leaves joined parts alone. Only valves are asked for in the wiring.
For compressors, pumps, transmitters and switches too, `Check` warns when a part may be listed twice because its tags differ. `PipingLink.Candidates(index, piping, component)` gives the wired
devices that it may be.
