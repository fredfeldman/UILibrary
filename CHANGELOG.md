# UILibrary releases

This repository starts with version 0.4.0. Earlier versions are not in it.

## 0.19.0

With `CenterTakesPanes` the user can dock panes in the center of a `UiDockHost` too, as tabs or above and below each other. See [Panes in the center](docs/docking.md#panes-in-the-center).

The library has all its own texts in Danish, French, German and Spanish now:

- `UiTexts.Load` takes them for a language that the app has a file for. The app's own file goes first, and [needs only the texts of the app](docs/languages-and-windows.md#languages-of-the-library).
- `UiTexts.BuiltInLanguages` lists the languages, and `UiTexts.GetTranslations` gives the texts to an app that has its own somewhere else.
- The translation editor and the tool for the files no longer ask for texts that the library has.

Nobody who speaks these languages has checked the translations yet. Where a word is wrong, the app's own file can replace it.

An app with a file for one of these languages shows the texts that it did not translate in that language from now on, and not in English.

Some English texts are new or different, because one word had two meanings or a sentence was put together from parts. An app with its own language files finds them in [the list for translators](docs/texts.txt).
In the lists for circuits, the orientation of the paper, the severity of alarms, the states of a timeline, the corners of a refrigeration cycle and the filter builder, some texts could not be translated. Now they can.

## 0.18.0

Screen readers get the text that a list shows, not the data of its entries:

- A row of a `UiTable` is named by its cells, and a cell without text, such as a switch, by its header and value, or [by the app](docs/table.md#screen-readers).
- `UiComboField` and `UiDocumentTabs` name their entries by `DisplayMemberPath`. One without a text is "blank".
- `ToString()` of `DeviceDefinition`, `WireColor`, `CircuitChoice`, `ThemeDefinition`, `CodeMark` and other objects for lists gives the text shown.

An app that reads the old output of `ToString()` of these objects has to read their properties instead. An app with its own language files finds the new texts in [the list for translators](docs/texts.txt).

Fixed:

- With wire numbers by sheet, a new wire got the number after the highest one of all sheets. It gets the next one of its own sheet now, such as 106 after 101 to 105. So do copies, and the wire behind a device that is put into another wire.
- Off-page references whose names differ only in large and small letters were one wire in the wire list, but two potentials elsewhere. They are one everywhere now.
- On the mounting plate, a deleted component was not drawn, but took clicks and made its neighbors red. `PanelLayout.Place` leaves it out too when it gets the labels.
- An arrow key moved a rail across its direction too, when it was not on the grid.
- `PanelLayout.Restore` raises `Changed` now, so that the plate shows the new layout. The new `ClearHistory` forgets the steps to undo.
- Rows of a sheet after Z are AA, AB and so on, and do not start again at A.
- In a formula, `IF` with a condition that is not known has no result, also when one of its values has a mistake, and `IFEMPTY` works out the other value only when it needs it.
- The formula field opened its list inside of a text with the quotation marks of a word processor.
- In Structured Text, a comment with other `(* *)` comments in it ended at the first `*)`. A language of your own can have this with `CodeSpan.IsNested`.
- The pressure-enthalpy diagram kept the numbers of a corner on screen when its cycle was no longer valid.

An app that raises something of its own when the layout changes gets it after `Restore` too.

## 0.17.0

Three tools for the condition of motors. They show and foresee, and do not protect a motor: that is for an overload relay, a breaker or a vibration switch. The vibration zones come from published tables for ISO 10816-3 and ISO 20816-3, so check them before you rely on them. See the [guide](docs/motor-condition.md):

- `UiThermalLoad` shows how warm a motor is by its current, when its relay will trip, and when it can start again.
- `UiMotorStart` shows each start next to the ones before it and the trip curve, and says when one took longer or more current than usual.
- `UiVibrationTrend` shows the vibration of a bearing over the zones from good to damage, and when it will reach the next one.

Fixed: in a low defrost view, the line of the end temperature went through the word "Heating".

Apps have nothing to change. An app with its own language files finds the new texts in [the list for translators](docs/texts.txt).

## 0.16.0

Seven tools for the design and the service of panels and refrigeration plants. They calculate, show and record. Panel heat is an estimate and does not replace the check that a standard asks for, and the refrigerant log is no legal advice. The records keep nothing on disk: that is up to the app.

Four tools for the design, the start-up and the service of a panel. See the [guide](docs/service-tools.md):

- `UiPanelHeat` estimates how warm it gets in a panel, and says which fan, cooler or heater is enough. `PanelHeat` does it in code, and `ProjectHeat` takes the components from a project.
- `UiManifoldGauge` shows both pressures of a refrigeration circuit with their temperatures, superheat and subcooling.
- `UiRegisterViewer` shows raw Modbus registers in every type and byte order, and finds the way to read them that gives a known value.
- `UiBusStatus` shows how fast each device on a line answers, and how often it does not.

Three records for refrigeration plants. See the [guide](docs/records.md):

- `UiTemperatureRecord` shows a month of a cold room with its lowest and highest temperatures, the time outside the limits, and who signed each day. `TemperatureRecord` makes a report to print, Word and Excel.
- `UiDefrostView` shows each defrost next to the ones before it, and says when one ended by time, took longer than usual, or was not needed.
- `UiRefrigerantLog` shows leak rates against their limit, and what has to be done by when. `LeakRules.UnitedStates` has the limits of 40 CFR 84.106.

Also new:

- `ModbusConnection.ReadRegistersAsync` reads registers as they are, also while a `PointSource` uses the connection. `ModbusAddress.ToText` writes the address that `Parse` reads.
- `ConnectionStatus.Devices` has the answers and failures of each Modbus and BACnet device.
- `PartInfo` and `DeviceDefinition` have a `HeatLoss`.

Apps have nothing to change. An app with its own language files finds the new texts in [the list for translators](docs/texts.txt).

## 0.15.0

Four instruments for pumps, programs and energy, and a fix for a crash with floating panes. A `ProgramRun` ends with the app: if goods or people depend on a program, the controller should go through it.

The instruments. See the [guide](docs/pumps-and-power.md):

- `UiPumpCurve` shows where a pump works, at any speed and against its pipes. It says when the flow is far from the best one, the NPSH is too low, or the head is off the curve.
- `UiSetpointProgram` shows a setpoint that changes over time, such as to thaw goods. `ProgramRun` goes through such a program, and can wait for the measured value.
- `UiEnergyFlow` shows where energy comes from and where it goes, as bands.
- `UiPowerMeter` is the face of a power meter for one phase or more, with limits. `PowerDemand` gives the mean of each quarter of an hour, and says early where it will end.

Fixed:

- In the numbers beside a `UiPhasorDiagram` the warning mark stood a little too high.
- A click in a floating pane of a `UiDockHost` could end the app with a stack overflow.

Apps have nothing to change. An app with its own language files finds the new texts in [the list for translators](docs/texts.txt).

## 0.14.0

Seven parts for commissioning a panel and for looking back on its alarms, and a fix for printed reports. They show and record; the interlocks themselves belong in the controller and in real hardware.

Four parts for commissioning a panel. See the [guide](docs/commissioning.md):

- `UiSignalConverter` converts between a signal, its value, its percent and the number of the input. `SignalScale` does it in code, for 4 to 20 mA with its failure limits, other linear signals, platinum sensors and eight types of thermocouples.
- `UiLoopCheck` is the sheet for the test of an input or output. `LoopRecords` prints the tests, or makes a Word or Excel file.
- `UiCauseEffect` shows which cause leads to which effect, what was tested, and which effect did not come.
- `UiLogicAnalyzer` shows many on/off signals over milliseconds or seconds, with a trigger and two cursors.

Three parts to look back on alarms and trips. See the [guide](docs/alarm-analysis.md):

- `UiAlarmStatistics` shows how well alarms serve the operator: the mean, floods, chattering and stale alarms, with goals. `AlarmStatistics` does it in code.
- `UiParetoChart` shows which few things make most of it, such as the most frequent alarms or reasons for a stop.
- `UiEventSequence` is the table of what happened around a trip, to the millisecond. `EventSequence` puts the clocks of different controllers right, and says when it is not certain which trip came first.

Also new:

- `AlarmLog.CompleteSince` says how far back a log has every alarm.

Fixed:

- A report that went to the printer without a preview could lose the rows of its first table, when no column had an automatic width. The preview and Word documents were not affected.
- A `UiStatusColumn` showed a small empty badge in cells without a value.

Apps have nothing to change. An app with its own language files finds the new texts in [the list for translators](docs/texts.txt).

## 0.13.0

Three instruments for quality and energy: is a process steady, does it keep what is wanted, and what was used on each day of a year.

[Control charts, histograms and the energy calendar](docs/quality-and-energy.md):

- `UiControlChart` shows whether a process is steady, with limits that come from the process and eight published rules for signs of a change.
- `UiHistogram` shows how often values come, against what is wanted, with Cp and Cpk. `ProcessCapability` gives the numbers without a picture, also Pp and Ppk.
- `UiEnergyCalendar` shows the energy use of a year as colors, by day or by hour. `EnergyUse` sorts the readings of a meter into hours and days, and `Follow` takes them from live data.

Fixed:

- `UiLoopTuning` without a `Unit` said "Gain 1 %" for a gain of 1 per %.

Apps have nothing to change. An app with its own language files finds the new texts in [the list for translators](docs/texts.txt).

## 0.12.0

Six instruments for control panels and refrigeration plants. They show and ask; interlocks, motor protection and the stop belong in the controller and in real hardware.

[Motors, interlocks, inputs and outputs](docs/motors-and-interlocks.md):

- `UiInterlockList` shows what a machine needs before it starts, what is missing, and which condition stopped it first.
- `UiIoModule` shows the inputs and outputs of a controller, with their values and faults, and which are forced.
- `UiMotorFaceplate` shows one motor: whether it runs, Off, Hand or Auto, its speed, its current against the rated one, and why it tripped.
- `Follow` for conditions and channels, so that they take their values from live data.

[Capacity stages, heat exchangers and loop tuning](docs/plant-instruments.md):

- `UiCapacityStages` shows which stages of a compressor pack, a fan wall or a heater run, what they give together, and what is asked for.
- `UiHeatExchangerProfile` shows the temperatures on both sides of a heat exchanger, also with condensing and boiling, where they come closest, and what the surface is worth.
- `UiLoopTuning` finds the model of a process from a step test, and proposes PI and PID settings by four published rules, with what the loop would do.
- `Follow` for stages, and for a `StepRecorder` that collects a step test from live data.

Apps have nothing to change. An app with its own language files finds the new texts in [the list for translators](docs/texts.txt).

## 0.11.0

More in the controls that are there: the wiring diagram, projects, tables, charts, alarms and the code editor, and translations for the whole app.

Added to the wiring diagram:

- Copy, cut, paste and duplicate, also between drawings, projects and programs. Copies get free tags and wire numbers.
- The end of a selected wire can be dragged to another terminal, and a device that is placed on a wire goes into it.
- The inspector edits everything that is selected at once.
- Align and space evenly, in the right-click menu.
- Find and replace in tags, wire numbers and texts, with Ctrl+H.
- A click on a check shows its place. `UiWiringDiagram.GoTo` does it from code.
- `IsReadOnly`, and the event `ItemActivated` for a double-click or Enter.
- Export as SVG, and as DXF for CAD programs.

Added to projects and the mounting plate:

- `RenumberWires` leaves wire numbers that the user chose. A number that is typed in the inspector counts as chosen, and **Keep when renumbering** there turns it off.
- The checks warn about a contact whose relay is not in the project.
- `PartInfo.Place` tells whether a part is on the plate, on the door or in the field. Buttons, selectors and pilot lamps are on the door unless the user says otherwise, so the wire list has
  `Door` for wires that had `Field`.
- The parts list has accessories, which are new in `PartInfo`, and the rails and ducts of the mounting plate by length. It also has a column for the place.
- Ducts can be vertical, and rails and ducts get longer or shorter by dragging an end.

Added to tables, with more in [the guide](docs/table-editing.md):

- Insert, duplicate and delete rows, with undo. Ctrl++, Ctrl+J and Ctrl+-, or the right-click menu.
- Find and replace, with Ctrl+F and Ctrl+H.
- Import from Excel and CSV files, with `ShowImportButton`, `ImportFile` and `UiImport`.
- Totals in the heading of each group, with `ShowGroupSummaries`.
- Numbers in a text count when sorting, so W2 comes before W10. `Items.SortDescriptions` is empty now, except with a `DataTable`; an app that reads it takes the `SortDirection` of the columns.

Added to the property grid, and all but the first to the data form too:

- `SelectedObjects` edits several objects at once.
- `[Unit("mm")]` on a property shows the unit in its field.
- An enum or a `bool` that can be null has a choice for nothing.
- `DateOnly` has a date field, and a property whose getter throws shows the message in its row.

Added to charts, alarms and live data:

- Trend charts and timelines zoom and look back, with the mouse, the keys or from code. Their scale fits the time on show. `AllowZoom="False"` turns it off.
- Charts with the same `ChartTimeView` show the same time, with one line of the mouse through all of them.
- `Units="UnitedStates"` on the pressure-enthalpy diagram and the psychrometric chart.
- An alarm can have a `Limit` with a `Deadband`, a `RaiseDelay` and a `ClearDelay`, and can be shelved for some time. The history shows the value and the limit.
  `AlarmState` and `AlarmEventKind` have new members, which matters to an app that handles each of them.
- `States` of a point gives names to numbers, such as 3 for Defrost. A `StateTrack` can follow a point.
- Modbus values whose bytes are swapped, with `byteswapped` or the letters `abcd`, `cdab`, `badc` and `dcba`.
- `BacnetConnection.ListObjectsAsync` lists what a BACnet device has, with names and units, and makes points of it.

Added to the [code editor](docs/code-editor.md):

- `Checks` run add-ons over the text. `CodeSyntaxCheck` finds brackets, blocks, comments and texts without an end, and mistakes in Json and XML. `CodeFormatCheck` finds wrong indents, blanks at the ends of lines and more,
  and Alt+Shift+F puts them right. Write your own with `ICodeCheck`.
- Enter indents by the block the line is in, and words such as `END_IF` move back by themselves. `AutoIndent="False"` keeps the indent of the line before, as it was until now.
- The bracket or the words of a block that belong together are marked, and Ctrl+] goes to the other end.
- `InfoRequested` shows what a name is under the mouse, and `DefinitionRequested` goes to where it comes from, with F12 or Ctrl and a click. Alt+Left goes back.

Added to the PDF viewer:

- Turn the pages, search for whole words, and go back after a link.

Added for the whole app:

- The built-in texts can be [translated](docs/languages-and-windows.md), with `UiTexts`. The names of toolbar buttons and so on stay English until the app gives others.
- Translations in files, one for each language, for the texts of the library and those of the app. `UiTexts.Load` takes the language of the user or of Windows, `UiLanguageField` lets the user choose,
  and `UiTranslationEditor` edits the files, with export and import for a translator. `TextScanner`, `TextTable` and the tool in `tools/Texts` find new, unused, missing and faulty texts.
- `LightTheme` and `DarkTheme` on `ThemeResources`, or `ThemeManager.FollowWindows`, [follow the setting of Windows](docs/themes.md#follow-windows).
- `ui:WindowMemory.Name` opens a window where the user left it.

Fixed, where something wrong was stored or shown without a word:

- A new device on a drawing could get the id of a deleted one, and with it its part number, rated current, comments and place on the mounting plate. Ids are no longer used again, for sheets too.
  An app that keeps data by device id outside a `WiringProject` can set `WiringDocument.KeepsDataOf`.
- Number fields, table cells and filters skipped thousands separators wherever they were, so 1,5 became 15 in American English, and 1.5 became 15 in German or Danish. That is no number now.
  A field goes back to its last value, and a table says which cells it did not take.
- A wire that goes on at an off-page reference could have another size, color or circuit on each sheet, and the wire list showed one of them. The list shows both now, and the checks give a warning.
  What only one half says goes for the whole wire.
- Applying a column filter dropped values that the filter of another column was hiding.
- The date field of the property grid and the data form set the time of a `DateTime` to midnight.
- A column of choices was sorted by the hidden key instead of the text on show.
- A Modbus value of 0 that was read just before its device fell silent was shown as no signal.
- A `UiScope` could stop the app for many seconds when an input had nothing but a little noise around the trigger level.

Apps that use 0.10.0 build without changes, but have to be built again. Look at these places above when your app uses them:

- The parts list of a project has more rows and a column for the place, and `BomRow` tells the place too.
- The wire list says `Door` where it said `Field` for buttons, selectors and pilot lamps.
- `RenumberWires` leaves the numbers that the user chose. `RenumberWires(keepChosen: false)` numbers all, as before.
- `AlarmState`, `AlarmEventKind` and `TableEditKind` have new members.
- `Items.SortDescriptions` of a table is empty, except with a `DataTable`.

## 0.10.0

Seven more instruments, with [a guide](docs/panel-instruments.md):

- `UiTripCurveChart` shows when breakers and fuses trip, with the current of a motor that starts and that of a short circuit.
- `UiPhasorDiagram` shows voltages and currents as arrows, with the phase order, the unbalance and the power factor.
- `UiHarmonicsChart` shows harmonics against limits, and `Harmonics` works them out from samples.
- `UiPsychrometricChart` shows the way of air through coolers and heaters. `MoistAir` works out its water, dew point, wet bulb and enthalpy.
- `UiRunCounter` shows running hours and starts, and when the next service is due.
- `UiPositionIndicator` shows a valve or damper, and says when it does not follow its command.
- `UiWeekSchedule` shows and changes when something is on in a week, or its setpoint, with exceptions for holidays.

`UiXYChart` can have logarithmic scales, with `IsLogarithmic` and `XIsLogarithmic`.

Apps that use 0.9.0 need no changes.

## 0.9.0

Two controls for text that a program reads:

- `UiFormulaField` is a field for formulas that the user writes, with [a guide](docs/formulas.md). It suggests names and functions, shows the result, and marks mistakes. `Formula` works out the same formulas in code.
- `UiCodeEditor` edits programs and other long texts, with [a guide](docs/code-editor.md): colors for Structured Text, C#, Json, XML and many other languages in all themes, line numbers, folding, search and replace, marks for errors, suggestions, blocks of columns, and print. It needs no other package, and an app can add languages with `CodeLanguage`.

Apps that use 0.8.0 need no changes.

## 0.8.0

Three charts for planning, with [a guide](docs/planning.md):

- `UiGantt` shows tasks in a table with a bar for each on a scale of days. The user drags bars or types dates, and Ctrl+Z takes back both. Arrows show what waits for what, in red where the dates do not fit.
- `UiFlowChart` shows steps and decisions. The app says what leads where, and the steps find their places by themselves.
- `UiOrganizationChart` shows who or what belongs under whom, with branches that open and close.

All three print, export as pictures and work with the keyboard and a screen reader.

Apps that use 0.7.0 need no changes.

## 0.7.0

Four controls for numbers, with [a guide](docs/numbers.md):

- `UiPivotTable` sums up a list by its properties, with rows that open and a column for each value. The user can choose the fields in `UiPivotFields`.
- `UiPieChart` shows the parts of a whole as a pie or a ring.
- `UiBulletGraph` shows one value against a target, on shaded ranges.
- `UiTreemap` shows many parts of a whole as rectangles, also parts within parts.

Also changed: a table no longer writes a binding warning to the debug output when a column goes away while a row is selected.

Apps that use 0.6.0 need no changes.

## 0.6.0

Four controls for an overview, with [a guide](docs/overview.md):

- `UiNavigationPane` has the pages of an app in a list that narrows to its icons.
- `UiTileBoard` shows tiles with numbers, small charts and ways on. The user can put them in another order, which can be saved.
- `UiCardList` shows rows as cards, also many of them.
- `UiDateRangeField` is a field for a first and a last day, with ranges such as "Last 7 days".

`Glyphs.Menu` is a new icon. Apps that use 0.5.0 need no changes.

## 0.5.0

Four controls for guided work, with [a guide](docs/guided-work.md):

- `UiWizard` leads the user through pages. Next stays on a page while a field there shows an error, and pages can be left out.
- `UiSteps` shows which steps are done, current and to come, across or down.
- `UiBreadcrumb` shows the way to where the user is. What does not fit goes into a menu.
- `UiDataForm` edits an object with Save and Cancel, checks its validation attributes, and can go through a list.

Also new:

- The property grid tells a screen reader which properties are required.
- The theme `Workbench` marks the selected row of a table in yellow and the selected item of a list in gray, and its grays and blue are closer to the tools it is modeled on.
- `Ui.Brush.SelectedRow` is a color for selected table rows. A palette of your own does not need it, and then uses `Ui.Brush.Selected` as before.

Apps that use 0.4.0 need no changes.

## 0.4.0

- The library has no controllers, drives, compressors, valves, transmitters or compressor envelopes of a make any more. This data belongs in the apps that need it. The general symbols and the panel parts of
  real makers, such as contactors, relays, breakers and power supplies, are still here.
- A device now says itself what the library knew before: other search words, outline sizes, the parts and limits of its expansion chain, and which piping component it can be.
  [Devices of your own maker](docs/devices.md#devices-of-your-own-maker) tells how.
- `CompressorEnvelope` holds an envelope that a maker published.

For apps that used the devices that are gone: a saved file opens when the app adds devices with the same ids to its library. `ProjectChecks.Run` no longer has checks for one make: put them in `Check` of
your project. The parts list puts no maker first unless `FirstManufacturer` names one.

## 0.3.0

The first release of the library on its own, as three packages: `UILibrary.Wpf`, `UILibrary.Data` and `UILibrary.Pdf`.

What it has:

- **Fields:** text, number, date, time, path, list, password, color, masks and suggestions, with validation. A property grid and an accordion.
- **Tables:** search, filters with conditions, groups, totals, named views, editing like a spreadsheet with undo, colors by condition, row details, a tree list, and comparing two revisions.
- **Windows:** docking panes, a ribbon, document tabs, a busy cover, notifications and messages.
- **Paper and files:** reports, preview, printing, Excel, Word, CSV and pictures, barcodes, and a PDF viewer.
- **Diagrams:** an editor for wiring and piping with devices of real makers, checks, parts lists, and projects of several sheets.
- **Instruments:** gauges, lamps, alarms, trend and bar charts, recorders and compressor envelopes. New are an oscilloscope, a heat map, a state timeline, an X-Y chart, a pressure-enthalpy diagram for 18 refrigerants,
  a controller faceplate, a setpoint scale, a selector switch, a push button, and the parts of a radio receiver.
- **Live values** over Modbus and BACnet/IP.
- **Themes:** `ModernDark`, `ModernLight`, `Paper`, `Workbench`, `ControlRoom`, `RadioConsole`, `Spectrum`, `Starship`, `Hologram`, `Bridge`, `HighContrastDark` and `Print`.

For apps that used the source code before:

- A palette of your own needs the keys `Ui.Brush.Button`, `Ui.Brush.ButtonText` and `Ui.TitleBar.CornerRadius`. [Add a theme](docs/themes.md#add-a-theme) tells what they are for.
- Drawings are painted again when the theme changes.
- Members can still change before version 1.0. This page will name what breaks.
