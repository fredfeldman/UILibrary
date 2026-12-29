# Wiring diagram

[All documentation](README.md)

`UiWiringDiagram` edits wiring diagrams for control panels: a device list, the drawing, and an inspector for tags, wire
numbers, circuits, voltages, sizes and colors.

```xml
<ui:UiWiringDiagram x:Name="Diagram" Title="Pump panel" />
```

| To | Do |
|---|---|
| Add a device | Drag it from the list, or double-click it |
| Wire two terminals | Drag from one to the other |
| Add a comment | **Text** in the toolbar or T, then click on the drawing, or drag to set its width, and type |
| Change a comment | Double-click it, or select it for its size, width, bold and frame |
| Select several | Ctrl+click, or drag around them |
| Move | Drag, or use the arrow keys |
| Pan | Drag with the right or middle button, or with Space held down. With **Pan** on in the toolbar, the left button does it too |
| Scroll, zoom | Wheel (Shift for sideways), Ctrl+wheel |
| Resize with the window | By itself. A drawing shown whole stays whole; a zoomed one scales around the middle of the view |
| Rotate, delete, zoom from a menu | Right-click a device, a wire or an empty place |
| Undo, redo, delete | Ctrl+Z, Ctrl+Y, Del |
| Copy, cut, paste, duplicate | Ctrl+C, Ctrl+X, Ctrl+V, Ctrl+D, or the right-click menu. **Paste here** puts it at the mouse |
| Move the end of a wire | Select the wire and drag the small circle near its end to another terminal |
| Put a device into a wire | Place it on the wire. The wire lights up when it goes in |
| Change several things at once | Select them. The inspector shows what they share, and **Several values** where they differ |
| Line up, space evenly | Select two or more, then right-click, **Arrange** |
| Find and replace | Ctrl+H finds in tags, wire numbers and texts. F3 and Shift+F3 step through |
| See what a check is about | Click it in the inspector |

More keys: R and Shift+R rotate the selection, F2 or Enter edits the selected text, Ctrl+A selects everything, Enter in the device list adds the device, and Escape stops a drag or **Pan**.

Devices on any diagram can be turned by 90, 180 or 270 degrees: **Rotate** in the toolbar, R and Shift+R, the inspector, or
`WiringDocument.Rotate`. Wires follow, and texts stay readable.

Drag any straight part of a wire to move it: `WiringDocument.MoveWirePart`. It stays there, is saved and can be undone, and
the other wires make way. **Route automatically** in the inspector takes it back.

## Copy and paste

What you copy is the selected devices and texts, with the wires between those devices. It can go to another drawing, project or program that uses this control, when the library there has the devices.

- A tag that is in use becomes the next free one. The coil and contacts of a relay that are copied together stay one relay. A wire number that is in use gets a new one too.
- An [off-page reference](projects.md) keeps its name, so that the copy joins the same potential.
- What a user entered for a component in a project, such as another part number, is not copied.

```csharp
string? part = document.Copy(Diagram.Selection.Ids);                         // null without a device or text
IReadOnlyList<string> added = other.Paste(part!, library, new Vector(0, 200)); // one undo step
document.Duplicate(added, new Vector(400, 0));
```

`Diagram.CopySelection()`, `Paste()` and `DuplicateSelection()` do what the keys do.

## Change what is there

```csharp
document.Reconnect(wire.Id, wire.From, new(other.Id, "X1"));        // keeps number, size and color
document.InsertInWire(wire.Id, new(fuse.Id, "1"), new(fuse.Id, "2")); // both halves keep size and color
document.Align(ids, DiagramAlignment.Center);
document.Distribute(ids, Orientation.Vertical);
document.Replace("-K1", "-K7");                                     // tags, wire numbers and texts
```

- Beyond a fuse or contact the potential is another one, so the wires there get the next free number. Beyond a terminal they keep theirs.
- By mouse, a device goes into a wire when two of its terminals face each other along the wire. Turn it with R first if it lies across. One that is drawn as a box stays beside the wire.
- `Replace` in the bar changes every symbol with the same tag together. When a new tag is in use by another device, the bar says so, because the two then count as one.
- A moved wire end keeps the wire's number, also at another potential. `RenumberWires` of a [project](projects.md) sets the numbers right, except for those that the user chose.

## The document

The diagram is a `WiringDocument`, which also works without the control. Each call is one undo step:

```csharp
var library = DeviceLibrary.CreateDefault();
var document = new WiringDocument();
var supply = document.AddDevice(library.Find("supply-24v")!, new Point(0, 0));
var lamp = document.AddDevice(library.Find("lamp")!, new Point(0, 200));
var wire = document.Connect(new(supply.Id, "+"), new(lamp.Id, "X1"));
document.UpdateWire(wire.Id, w => w with { Circuit = CircuitType.DcControl, Voltage = 24, Size = WireSize.Awg(16) });

File.WriteAllText("panel.json", DiagramJson.Save(document));
Diagram.Document = DiagramJson.Load(File.ReadAllText("panel.json"), library);
```

- What is on the diagram at one moment is `document.State`, which never changes; an edit makes a new one. Devices and wires are records.
- `Connect` throws when two terminals cannot be joined. `WhyNotConnect` gives the reason first, or null.
- A new wire takes the number, circuit and voltage of the wires it joins. `NewWireSize` gives new wires a size.
- `ClearHistory()` after building a diagram in code leaves nothing to undo.
- `UpdateWires` and `SetTags` change many things in one undo step.

```csharp
document.UpdateWires(w => w.Circuit == CircuitType.DcControl ? w with { Size = WireSize.Mm2(0.75) } : w);
```

[Devices](devices.md) has what `DeviceLibrary` offers, and how to add a device.

## Texts and comments

A text block is a comment on the drawing. It is printed, saved, exported and undone with the rest, but it is no device: no wire ends at it, and it is in no list.
Click elsewhere or press Ctrl+Enter when done, or Escape to cancel. Enter begins a new line. An emptied text goes away.

```csharp
var note = document.AddText("Torque terminals to the maker's data", new Point(300, 80), width: 160);
document.UpdateText(note.Id, t => t with { HasFrame = true, IsBold = true, FontSize = 14 });
```

`document.Texts` has them all. `Diagram.StartPlacingText()` does what the button does, and `Diagram.EditText(id)` opens one for typing. A text that is being typed is taken over
when the user clicks elsewhere. A shortcut key such as Ctrl+S does not do that, so call `Diagram.EndTextEdit()` before you save or print.
Where a text reaches outside the sheet or onto the legend, `SheetRule` says so. Version 1 files stay readable, but a library older than this drops the texts when it saves.

## Files

`DiagramJson.Save` makes text and `DiagramJson.Load` reads it. Where it is stored is up to the app. A file names each device kind by its id, so
loading needs a library that has the same devices: add your own before you load, and never change an id that files use.

## Drive the editor from the app

- `Diagram.Document` holds the diagram. `Document.Changed` fires after each edit, and `Undo()`, `Redo()`, `CanUndo` and
  `CanRedo` are public.
- `Document.DeviceList`, `WireList` and `TerminalList` are plain rows that can be bound to a table and update with the
  diagram. They are read-only; to change something, pass a row's `Id` to `SetTag` or `UpdateWire`.
- `Diagram.Select(id)` selects from code. `Diagram.Selection` can be bound to fields, and its edits are undoable.

```xml
<ui:UiTable ItemsSource="{Binding Document.WireList, ElementName=Diagram}" IsReadOnly="True" />
```

For an app with several sheets, the diagram has `Zones` (column or line numbers at the frame), `DeviceNote` (text under a tag,
such as a cross-reference), `DiagramPrinter.CreatePage`, and on `WiringDocument` the hooks `TagFormat`, `OtherTags`,
`OtherWireNumbers`, `NewWireNumber` and `KeepsDataOf` (an id for which the app still has data), plus `SetTags` and `UpdateWires` for many changes in one undo step.

To only show a diagram, make it read-only. The user can look, select, find, copy, print and export, and your code can still change it. Entries of your own in `DeviceMenu` stay, so leave out those that edit.

```xml
<ui:UiWiringDiagram IsReadOnly="True" ShowInspector="False" />
```

`Diagram.GoTo(ids)` selects things and moves the view there, such as for a row in a list of findings. `ItemActivated` says that the user double-clicked a device or wire, or pressed Enter with one selected:

```csharp
Diagram.ItemActivated += (_, e) => { if (e.Device is { } device) ShowDataSheet(device.Definition); };
```

`UiDiagramInspector` is the panel with the settings, checks and sheet by itself, to put it elsewhere, such as in a pane of a [dock host](docking.md):

```xml
<ui:UiDockHost>
  <ui:UiDockHost.Panes>
    <ui:UiDockPane PaneId="settings" Title="Settings" DefaultSide="Right" Padding="0">
      <ui:UiDiagramInspector Diagram="{Binding ElementName=Sheet}" />
    </ui:UiDockPane>
  </ui:UiDockHost.Panes>
  <ui:UiWiringDiagram x:Name="Sheet" ShowInspector="False" />
</ui:UiDockHost>
```

For a large library, `UiDevicePicker` takes the place of the plain list. It has pictures, groups that open and close, a search
that knows common names, a filter by make, favorites and the devices used last. A click picks a device up and the next click on
the drawing puts it down (`UiWiringDiagram.StartPlacing`). Save its `Memory` to keep the favorites. In a dock pane, `ShowTitle="False"` leaves
out its heading:

```xml
<DockPanel>
  <ui:UiDevicePicker DockPanel.Dock="Left" Width="270" Diagram="{Binding ElementName=Drawing}" Library="{Binding Library, ElementName=Drawing}" />
  <ui:UiWiringDiagram x:Name="Drawing" ShowDevices="False" />
</DockPanel>
```

## Parts list (BOM)

`Document.PartsList` has one row per part, with its quantity, tags, manufacturer and part number.
`Diagram.ShowPartsList()`, or `ShowPartsListButton="True"`, opens it in a window that follows the drawing and can print and export.
Selecting a row selects its devices on the drawing. `<ui:UiPartsList Document="{Binding Document, ElementName=Diagram}" />` shows it anywhere.

- Symbols with the same tag, such as a relay's coil and contacts, count as one part. Devices with a part number and terminals always count one by one.
- General symbols have no part number, so a part still has to be chosen for them. They come last.
- The plug or cable between two modules of a controller is listed as a part, when the device's `Expansion` names one.
- Wires, ducts, rails and the enclosure are not on the drawing, so they are not in the list.

## Colors

A wire stores its circuit type, voltage and size apart from its color. The color comes from the document's
`ColorProfile`, unless the wire has a `ColorOverride`. The built-in profile makes every wire black; the gallery's colors
are an arbitrary example. `WiringStandards.Ul508A.Colors`, `Nfpa79.Colors` and `Iec60204.Colors` have those of [three standards](standards.md).
Or supply your own:

```csharp
document.ColorProfile = new WireColorProfile("Our shop", new Dictionary<CircuitType, string> { [CircuitType.Power] = "BN" });
```

## Checks

`Diagram.Rules` holds the checks that fill `Diagram.Issues` after each edit. The built-in `ExpansionRule` reports
chains with more modules than the controller takes, too few power supplies, an expansion cable that is too long, or modules that no controller
reaches. The limits come from [the devices](devices.md#devices-of-your-own-maker). `TerminalChoiceRule` reports a device with wires on more than one terminal of a group of which only one may be used, or
on none of them once the device has any wire. A device lists such groups in `TerminalChoices`; two earths that must not be
used together are an example. Add your own by implementing `IDiagramRule`; a finding has a severity, a message, the ids of the items concerned
and an optional `StandardReference` (standard, edition, clause).

`ExpansionRule`, `SheetRule`, `PipeRule` and `TerminalChoiceRule` are in the list from the start. A rule of your own:

```csharp
public sealed class WireSizeRule : IDiagramRule
{
    public IEnumerable<DiagramIssue> Check(DiagramState state) =>
        from wire in state.Wires
        where wire is { IsPipe: false, Size: null }
        select new DiagramIssue(IssueSeverity.Warning, $"Wire {wire.Number} has no size.", [wire.Id])
            { Reference = new StandardReference("Our shop standard", "2026", "4.2") };
}
```

```csharp
Diagram.Rules.Add(new WireSizeRule());
var found = new WireSizeRule().Check(document.State);   // also without the control
```

A rule runs after every edit, so keep it quick. If its own settings change, call `Diagram.RunRules()`.

## Symbols

`document.SymbolStyle` switches between IEC and North American drawings. A device lists its other drawings in
`AlternativeSymbols`; the generic symbols have both where practice differs. The rest, such as motors, transmitters, current
transformers and terminals, look the same in either style, and so does the terminal numbering: 13-14 stays 13-14.

## Sheet

With nothing selected, the inspector sets the paper: ISO A4 to A0, ANSI A to E, ARCH A to E, a custom size, or no
sheet for an unlimited canvas. The scale is fixed: 1 unit is 0.25 mm (`DiagramSheet.MillimetersPerUnit`), so neighboring
terminals are 5 mm apart on paper. The page's top-left corner is the origin (0, 0), and another size never moves a device.

```csharp
document.Sheet = new DiagramSheet(PaperSizes.Find("ANSI D")!) { Margins = new(20, 10, 10, 10) }; // mm; landscape by default
Rect page = document.Sheet.Page, inside = document.Sheet.Frame; // in diagram units, for printing or a title block
Diagram.PaperSizes.Add(new PaperSize("Our roll", 330, 1000));   // offered in the list
```

## Watermark and legend

Both are optional parts of the sheet. The legend is drawn behind the devices. The watermark is
drawn faintly over everything, so that no device hides it; at a high opacity it hides the wiring instead.

```csharp
document.Watermark = new DiagramWatermark                                             // either part, or both
{
    Text = new("CONFIDENTIAL") { Opacity = 0.2 },                                     // diagonal, fitted to the page
    Logo = new(WatermarkImage.FromFile("logo.png")),                                  // PNG or JPEG, 2 MB and 4096 px at most
    Layout = WatermarkLayout.Stacked,                                                 // or Overlaid, the default: text across the logo
};
Diagram.WatermarkTexts.Add("FOR BID ONLY");                                           // another ready-made text
document.Legend = new ProjectLegend { Details = [new("Project", "Line 4"), new("Revision", "B")], Corner = SheetCorner.BottomRight };
```

Text and logo each have their own opacity, angle and size, and `IsOn = false` hides one without losing its settings. A logo
is saved inside the diagram file, without its path. The legend lists the project details, each symbol used and each wire
color used, and follows the diagram. It takes more columns when it is too tall. `SheetRule` warns about anything outside
the page, devices under the legend, and a legend that does not fit.

## Print and export

`ShowPrintButton` prints at true size on the sheet, and `ShowExportButton` saves a picture or a file for a CAD program. From code:

```csharp
UiExport.Save(Diagram, "panel.png");
UiExport.Save(Diagram, "panel.svg");                           // sharp at any scale, with texts as texts
UiExport.Save(Diagram, "panel.dxf");                           // for CAD programs, 1 unit is 1 mm
DiagramPrinter.WriteSvg(document, stream);                     // also without the control
FrameworkElement page = DiagramPrinter.CreatePage(document);   // for a document of your own
```

Both files keep the wires, devices, numbers, texts and so on in layers of their own. DXF is an old and simple format that nearly every CAD program reads. It gets lines and texts, not
parts of a CAD library: line widths, fills and a logo are left out, colors are the nearest numbered ones, and a striped wire has its first color. The color code beside the wire is complete.

More in [Reports, printing and export](reports.md).

## Limits

- The library implements no standard. A [small part of UL 508A, NFPA 79 and IEC 60204-1](standards.md) can be checked on a project; everything else has to come from
  the app, taken from the edition that applies. An empty list of issues does not mean a design is safe or compliant.
- The generic symbols follow common practice and were not checked against a standard. Their terminal marks can differ from the
  device you buy, so check its data sheet or register your own definition.
- A current transformer splits its conductor into two wires in the wire list, at P1 and P2, although it is one conductor.
- On a single diagram nothing verifies voltages, currents, wire sizes or short circuits.
- The terminals of real products come from the documents listed in [Wiring devices](wiring-devices.md). Check a
  diagram against the current data sheet before wiring a panel from it.
- Nothing here assesses a safety function. A safety input of a drive is an input like any other.
- Anyone who gets a diagram file can take the logo out of it. A watermark is a label, not protection.
- At the fixed scale the small text in diagrams has capitals of about 1.5 mm on paper.
- Saved files store device ids. Loading needs a library that has the same devices.
- Themes shift wire colors to keep them visible, so each wire also shows its IEC 60757 code. Black is grey in Modern Dark, Radio Console, Spectrum, Starship, Hologram and High Contrast Dark, and white is grey in Modern Light, Paper, Workbench and Control Room.
