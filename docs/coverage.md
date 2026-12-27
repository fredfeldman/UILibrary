# What the library has, and what is missing

[All documentation](README.md)

The product pages of three control suites served as a list of what such a library can have:
[MESCIUS ComponentOne](https://developer.mescius.com/componentone/wpf-ui-controls), [Telerik UI for WPF](https://www.telerik.com/products/wpf/overview.aspx) and
[Infragistics Ultimate UI for WPF](https://www.infragistics.com/products/wpf), read in December 2026. Only the kinds of controls come from there. The code, the look and the
names are this library's own, and nothing here is compatible with those products.

"Has" means that there is a control for the purpose, not that it does all that theirs do.

| Kind | Has | Missing |
|---|---|---|
| Data | `UiTable` with filters, groups, totals, block editing with undo, find and replace, named views, colors by condition, row details, row dragging and column bands; `UiCompareTable`; `UiFilterBuilder`; `UiTreeList`; `UiPropertyGrid`; `UiPivotTable`; `UiDataForm`; `UiCardList` | Nothing of note |
| Fields | Text, number, list, date, password, `UiTimeField`, `UiPathField`, `UiSuggestField`, `UiMaskedField`, `UiMultiSelectField`, `UiDateRangeField`, `UiColorField`, `UiRangeSlider`, `UiToggleSwitch`, `UiFormulaField`, `UiCodeEditor` | Rating, spreadsheet |
| Layout | `UiDockHost`, `UiDocumentTabs`, `UiCard`, `UiAccordion`, `UiWindow`, `UiWizard`, `UiTileBoard` | Nothing of note |
| Navigation | `UiRibbon`, `UiMenuButton`, `UiBreadcrumb`, `UiNavigationPane`, themed menu, tabs and tree of WPF | Radial menu |
| Charts | `UiBarChart`, `UiPieChart`, `UiTreemap`, `UiTrendChart`, `UiSparkline`, `UiChartRecorder`, `UiCompressorEnvelope`, `UiXYChart`, `UiHeatMap`, `UiStateTimeline`, `UiScope`, `UiPressureEnthalpyDiagram`, `UiPsychrometricChart`, `UiTripCurveChart`, `UiPhasorDiagram`, `UiHarmonicsChart`, `UiHeatExchangerProfile`, `UiLoopTuning`, `UiControlChart`, `UiHistogram`, `UiEnergyCalendar`, `UiLogicAnalyzer`, `UiParetoChart`, `UiPumpCurve`, `UiSetpointProgram`, `UiEnergyFlow`, `UiPanelHeat` | Financial, 3D, maps |
| Gauges | `UiRadialGauge`, `UiLinearGauge`, `UiBulletGraph`, `UiLed`, `UiSetpointScale`, `UiFaceplate`, `UiSignalMeter`, `UiKnob`, `UiRunCounter`, `UiPositionIndicator`, `UiMotorFaceplate`, `UiPowerMeter`, `UiInterlockList`, `UiIoModule`, `UiCapacityStages`, `UiCauseEffect`, `UiLoopCheck`, `UiSignalConverter`, `UiAlarmStatistics`, `UiEventSequence`, `UiManifoldGauge`, `UiRegisterViewer`, `UiBusStatus`, `UiTemperatureRecord`, `UiDefrostView`, `UiRefrigerantLog`, `UiThermalLoad`, `UiMotorStart`, `UiVibrationTrend` | Nothing of note |
| Diagrams | `UiWiringDiagram`, for wiring and piping; `UiFlowChart`; `UiOrganizationChart` | An editor for flow charts |
| Documents | `UiReport`, print preview, Excel, Word and CSV export, Excel and CSV import, `UiPdfViewer`, `UiBarcode` | Nothing of note |
| Scheduling | `UiGantt`, `UiWeekSchedule`, themed `Calendar` | Appointments |
| Feedback | `UiBusyCover`, `UiNotifications`, `UiMessage`, `UiBadge`, `UiSteps`, themed tooltip and progress bar, `UiAlarmPanel` | Nothing of note |

## Order

The library is for a panel design app, so what that app needs went first. All that was planned is there.

Not planned: spreadsheet, appointments, rating, radial menu, financial charts, 3D charts and maps.
