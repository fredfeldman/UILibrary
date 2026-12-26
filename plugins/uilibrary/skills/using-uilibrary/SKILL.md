---
name: using-uilibrary
description: How to use UILibrary, the WPF control library with the XAML namespace urn:uilibrary:wpf, in an app. Finds the library's own documentation, and has the rules that keep an app working in every theme. Use it before writing or changing XAML or C# that uses UILibrary or its Ui* controls (UiWindow, UiTextField, UiTable, UiWiringDiagram, UiRadialGauge and others), and when adding UILibrary to an app.
---

# Using UILibrary

UILibrary is young and is not on nuget.org, so you do not know its API from memory. Look up each type before you use it.

## Find the library

Most apps reference the library's source, so its documentation is on this computer, in the version the app uses.

1. Search the app's `*.csproj` and `*.props` files for `UILibrary.Wpf.csproj` or `UILibrary.Data.csproj`.
2. Resolve that path from the folder of the file it is in. The library folder is the one above `src`, and has `UILibrary.slnx`.
3. A `PackageReference` to `UILibrary.Wpf` instead? The packages have no guides. Look for the source code of the same version as in step 4, and compare the version in its `Directory.Build.props`.
4. No reference yet? Use the path you were given. Otherwise look for `UILibrary.slnx` in the app's repository and in the folders next to it. If it is not there, ask for the path. Do not clone or download it unasked.

Below, `LIB` is that folder. Read from it, but change nothing in its files (building the app writes to its `bin` and `obj`, which is fine): a missing feature or a bug in the library goes into your report.

## Look it up

Read the guide of the area first, then search the reference for the exact members. Read only the part of a reference page you need, because some are long: search for `^## TypeName`.

| For | Guide in `LIB/docs` | Reference in `LIB/docs/api` | Example in `LIB/samples/UILibrary.Gallery/Pages` |
|---|---|---|---|
| Adding it to an app | `getting-started.md` | | |
| Themes, icons, standard controls | `themes.md` | `theming.md`, `controls.md` | `ControlsPage.xaml` |
| Translations of an app and of the built-in texts, a choice of the language, windows that remember their place | `languages-and-windows.md` | `wpf.md`, `controls.md` | |
| Fields and validation | `fields.md` | `controls.md` | `FieldsPage.xaml`, `EditorsPage.xaml` |
| Pivot table, pie chart, bullet graph, treemap | `numbers.md` | `table.md`, `instruments.md` | `NumbersPage.xaml` |
| Formulas that the user writes | `formulas.md` | `formulas.md` | `FormulasPage.xaml` |
| Edit code or other long texts | `code-editor.md` | `codeediting.md` | `CodePage.xaml` |
| Gantt chart, flow chart, organization chart | `planning.md` | `tree-list.md`, `reports.md` | `PlanningPage.xaml` |
| Tiles, cards, navigation pane, date range | `overview.md` | `controls.md` | `OverviewPage.xaml` |
| Wizard, step progress, breadcrumb, data form | `guided-work.md` | `controls.md` | `GuidedPage.xaml` |
| Property grid, accordion, range slider | `property-grid.md` | `controls.md` | `EditorsPage.xaml` |
| Tables | `table.md`, `speed.md` | `table.md` | `TablePage.xaml` |
| Tree list: a table with rows below rows | `tree-list.md` | `table.md` | `TreePage.xaml` |
| Busy cover, notifications, message window | `feedback.md` | `controls.md` | `FeedbackPage.xaml` |
| Panes that dock, float and collapse | `docking.md` | `docking.md` | `DockingPage.xaml` |
| Ribbon, button with a menu | `ribbon.md` | `ribbon.md`, `controls.md` | `RibbonPage.xaml` |
| Tabs for open documents | `document-tabs.md` | `controls.md` | `DocumentsPage.xaml` |
| Print, save as PDF, Excel, Word, CSV | `reports.md` | `reports.md` | `TablePage.xaml` |
| QR codes, barcodes, labels | `barcodes.md` | `barcodes.md` | `BarcodesPage.xaml` |
| Show a PDF file | `pdf-viewer.md` | `pdf.md` | `PdfPage.xaml` |
| Gauges, charts, sparklines, alarms, envelopes | `instruments.md` | `instruments.md` | `InstrumentsPage.xaml` |
| Trip curves, phasors, harmonics, moist air, running hours, valve positions, week schedule | `panel-instruments.md` | `instruments.md` | `PanelPage.xaml` |
| Motor faceplate, interlocks with first-out, inputs and outputs of a controller | `motors-and-interlocks.md` | `instruments.md` | `MotorPage.xaml` |
| Capacity stages, heat exchanger profile, step test and PID tuning | `plant-instruments.md` | `instruments.md` | `PlantPage.xaml` |
| Modbus, BACnet, live values | `live-data.md` | `data.md`, `livedata.md`, `modbus.md`, `bacnet.md` | `LivePage.xaml` |
| Wiring drawings and devices | `wiring-diagram.md`, `devices.md` | `diagrams.md` | `DiagramPage.xaml` |
| Piping drawings | `piping-diagram.md` | `diagrams.md` | `PipingPage.xaml` |
| Panels of several sheets | `projects.md`, `standards.md` | `projects.md` | |

If the guides and the code disagree, the code in `LIB/src` is right. Say so in your report.

## Rules

- Everything in XAML is in the one namespace `xmlns:ui="urn:uilibrary:wpf"`.
- Colors come from `{DynamicResource Ui.Brush.…}`. A fixed color, or a `StaticResource` of a `Ui.*` key, breaks when the theme changes. Only `BasedOn` of a style needs `StaticResource`. Code in an editor takes `Ui.Brush.Code.…`, see `themes.md`.
- A misspelled `DynamicResource` key gives no error, neither in the build nor when it runs. Check each key you use in `LIB/src/UILibrary.Wpf/Themes/ModernDark/Palette.xaml`, or in `LIB/src/UILibrary.Wpf/Themes/Controls` for styles such as `Ui.Button.Primary`.
- `DeviceLibrary.Find` gives null for an unknown device id, and a wrong terminal id fails only when it runs. Check both in `LIB/src/UILibrary.Wpf/Diagrams`.
- A value without a signal is `double.NaN`. Never show it as 0. Writing a point acts on real equipment: read `live-data.md` before you write code for either.
- `ListView`, `GridView` and `ToolBar` have no themed style. Use `UiTable` or a `ListBox` instead.
- Keep the app's own structure: its MVVM framework, its folders and its names. The controls are ordinary WPF controls and bind to any view model.
- The library is GPL-3.0-or-later. An app given to others with the library in it falls under that license. Tell the user this when you add the library to an app, and not again after that.

## Before you say it is done

1. Build the app with `dotnet build`. This finds wrong control and property names in XAML.
2. Run the app's tests, if it has any.
3. Wrong bindings show only when the app runs. Check each binding path against its view model. If you can run the window without touching real data or equipment, do it with a listener on `PresentationTraceSources.DataBindingSource`, and look at a picture of it. `LIB/samples/UILibrary.Gallery/Snapshots.cs` shows how to save one. Messages about parts inside WPF's own `DataGrid`, such as `AreRowDetailsFrozen`, are not the app's.
4. Say what you did not see running.
