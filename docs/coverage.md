# What the library has, and what is missing

[All documentation](README.md)

The product pages of three control suites served as a list of what such a library can have:
[MESCIUS ComponentOne](https://developer.mescius.com/componentone/wpf-ui-controls), [Telerik UI for WPF](https://www.telerik.com/products/wpf/overview.aspx) and
[Infragistics Ultimate UI for WPF](https://www.infragistics.com/products/wpf), read in December 2026. Only the kinds of controls come from there. The code, the look and the
names are this library's own, and nothing here is compatible with those products.

"Has" means that there is a control for the purpose, not that it does all that theirs do.

| Kind | Has | Missing |
|---|---|---|
| Data | `UiTable` with filters, groups, totals, block editing with undo, named views, colors by condition, row details, row dragging and column bands; `UiCompareTable`; `UiFilterBuilder`; `UiTreeList`; `UiPropertyGrid`; `UiDataForm`; `UiCardList` | Pivot table |
| Fields | Text, number, list, date, password, `UiTimeField`, `UiPathField`, `UiSuggestField`, `UiMaskedField`, `UiMultiSelectField`, `UiDateRangeField`, `UiColorField`, `UiRangeSlider`, `UiToggleSwitch` | Rating, formula and code editors, spreadsheet |
| Layout | `UiDockHost`, `UiDocumentTabs`, `UiCard`, `UiAccordion`, `UiWindow`, `UiWizard`, `UiTileBoard` | Nothing of note |
| Navigation | `UiRibbon`, `UiMenuButton`, `UiBreadcrumb`, `UiNavigationPane`, themed menu, tabs and tree of WPF | Radial menu |
| Charts | `UiBarChart`, `UiTrendChart`, `UiSparkline`, `UiChartRecorder`, `UiCompressorEnvelope`, `UiXYChart`, `UiHeatMap`, `UiStateTimeline`, `UiScope`, `UiPressureEnthalpyDiagram` | Pie, treemap, financial, 3D, maps |
| Gauges | `UiRadialGauge`, `UiLinearGauge`, `UiLed`, `UiSetpointScale`, `UiFaceplate`, `UiSignalMeter`, `UiKnob` | Bullet graph |
| Diagrams | `UiWiringDiagram`, for wiring and piping | Flow charts, organization charts, Gantt |
| Documents | `UiReport`, print preview, Excel, Word and CSV export, `UiPdfViewer`, `UiBarcode` | Nothing of note |
| Scheduling | Themed `Calendar` | Appointments, timeline |
| Feedback | `UiBusyCover`, `UiNotifications`, `UiMessage`, `UiBadge`, `UiSteps`, themed tooltip and progress bar, `UiAlarmPanel` | Nothing of note |

## Order

The library is for a panel design app, so what that app needs goes first:

1. Numbers: pivot table, pie and ring chart, bullet graph and treemap
2. Planning: Gantt, flow chart and organization chart
3. Text and formulas: a formula field and a code editor

Not planned: spreadsheet, appointments, rating, radial menu, financial charts, 3D charts and maps.
