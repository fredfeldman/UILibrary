# UILibrary documentation

## Guides

| Guide | About |
|---|---|
| [Getting started](getting-started.md) | Add the library to an app, and show a first window |
| [Developer guide](DeveloperGuide.md) | Build an app with the library, from an empty project to one you can give to others, with pictures |
| [Themes](themes.md) | Choose, switch and make themes; styles for the standard controls |
| [Translate the texts, and remember windows](languages-and-windows.md) | Language files, a choice for the user, an editor for translations; windows that open where the user left them |
| [Fields](fields.md) | Text, number, date, list and password fields, with validation |
| [Formulas](formulas.md) | A field for formulas that the user writes, with names, functions and the result; work out formulas in code |
| [Code editor](code-editor.md) | Programs and other long texts: colors, folding, search and replace, checks and formatting, suggestions |
| [Property grid, accordion and range slider](property-grid.md) | Edit the properties of any object; folding sections; a range |
| [Tiles, cards, navigation pane and date range](overview.md) | A first page with numbers; rows as cards; the pages of an app in a list; choose a first and a last day |
| [Wizard, step progress, breadcrumb and data form](guided-work.md) | Lead the user through pages; show how far work is and where the user is; edit an object with Save and Cancel |
| [Busy cover, notifications and messages](feedback.md) | Block a page while work is under way; short messages over a window |
| [Table](table.md) | Search, filters, groups, totals and special columns |
| [Edit tables like a spreadsheet](table-editing.md) | Paste from Excel, fill, number on, undo, and columns with fields |
| [Rows that open, move and have colors](table-rows.md) | Colors by condition, details, dragging, and headings over several columns |
| [Compare two revisions](compare-table.md) | What was added, removed and changed in a list |
| [Pivot table, pie chart, bullet graph and treemap](numbers.md) | Sum up a list by its properties; parts of a whole; a value against a target |
| [Gantt chart, flow chart and organization chart](planning.md) | When each part of a job is done; the steps of some work; who belongs under whom |
| [Tree list](tree-list.md) | A table whose rows have rows below them |
| [Docking](docking.md) | Panes around a drawing that the user can move, float and close, and saved layouts |
| [Reports, printing and export](reports.md) | Pages, preview, Excel, Word, CSV and pictures |
| [PDF viewer](pdf-viewer.md) | Show data sheets and manuals: search, links, turning, copying and printing |
| [Barcodes](barcodes.md) | QR, Data Matrix and bars, on screen, in tables and on labels |
| [Wiring diagram](wiring-diagram.md) | The editor, its document, lists, checks, sheets and files |
| [Projects of several sheets](projects.md) | Many drawings as one panel: lists, checks, mounting plate, Excel and print |
| [UL 508A, NFPA 79 and IEC 60204-1](standards.md) | What of the three standards is compared with the drawings, and where it comes from |
| [Devices](devices.md) | What the device library has, and how to add your own devices |
| [Piping diagram](piping-diagram.md) | Pipes, components and valves for refrigeration drawings |
| [Instruments](instruments.md) | Gauges, lamps, charts, recorders, envelopes, oscilloscope, operator controls, refrigeration cycle, radio receivers and alarms |
| [Trip curves, power, air, service and week schedules](panel-instruments.md) | When breakers trip; phasors and harmonics; the way of the air; running hours, positions, and a week of times |
| [Motors, interlocks, inputs and outputs](motors-and-interlocks.md) | Why a machine does not start and what stopped it; the front of a controller; the front of a motor |
| [Capacity stages, heat exchangers and loop tuning](plant-instruments.md) | What a pack gives; how close the two sides of a heat exchanger come; PI and PID settings from a step test |
| [Control charts, histograms and the energy calendar](quality-and-energy.md) | Whether a process is steady, how well it keeps what is wanted, and what was used on each day of a year |
| [Commissioning](commissioning.md) | What a signal or a sensor means; loop checks with a record; the table of causes and effects; a logic analyzer |
| [Alarm analysis](alarm-analysis.md) | How well alarms serve the operator, which ones come most, and what happened first in a trip |
| [Pumps and power](pumps-and-power.md) | Where a pump works on its curve; programs for a setpoint; where the energy goes; a power meter for three phases |
| [Service tools](service-tools.md) | How warm it gets in a panel; the gauges of a refrigeration circuit; raw Modbus registers; which device does not answer |
| [Records](records.md) | The temperatures of a cold room by day, to sign and print; defrosts; the refrigerant log with leak rates |
| [Motor condition](motor-condition.md) | How warm a motor is and when it trips; its starts against the trip curve; the vibration of its bearings |
| [Live data](live-data.md) | One source of values for all components, read over Modbus and BACnet |
| [Speed](speed.md) | What large tables and diagrams cost |
| [Ribbon](ribbon.md) | Commands in tabs and groups, and a button with a menu |
| [Document tabs](document-tabs.md) | Open documents that the user can close, with a question first |
| [Claude agents](claude-agents.md) | Agents for Claude Code that help use the library in your app |
| [What is missing](coverage.md) | The library next to three control suites, and what comes next |
| [Work on the library](contributing.md) | Build, test, make pictures and update these pages |

## Reference

Every public type, made from the code:
[Built-in texts](api/wpf.md), [Theming](api/theming.md), [Controls](api/controls.md), [Docking](api/docking.md), [Ribbon](api/ribbon.md), [Table](api/table.md), [Reports](api/reports.md), [Barcodes](api/barcodes.md), [Diagrams](api/diagrams.md), [Projects](api/projects.md), [Planning](api/planning.md), [Formulas](api/formulas.md), [CodeEditing](api/codeediting.md), [Instruments](api/instruments.md), [LiveData](api/livedata.md), [Pdf](api/pdf.md),
[Data](api/data.md), [Modbus](api/modbus.md), [BACnet](api/bacnet.md).

## Sources of the device data

| Page | About |
|---|---|
| [Wiring devices](wiring-devices.md) | Terminals of real products, with the document each came from |

## Apps

[Panel Wiring](https://github.com/fredfeldman/PanelWiring) is a control panel design app built on the library, in a repository of its own. AI apps can use it over MCP.

## What the library does not do

It compares drawings with [a small part of UL 508A, NFPA 79 and IEC 60204-1](standards.md), taken from documents that quote them. It implements no standard, and it assesses no safety
function.
Alarms, trips and interlocks belong in the controller. No finding from a check does not mean that a design is safe or compliant.
