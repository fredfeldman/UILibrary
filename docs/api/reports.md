# UILibrary.Wpf.Reports

Made from the code by `tools/ApiDocs`; do not edit. [All documentation](../README.md)

| Type | About |
|---|---|
| [`PrintingEventArgs`](#printingeventargs) | Lets the app change what a `UiPrintButton` prints. |
| [`PrintingEventHandler`](#printingeventhandler) |  |
| [`ReportPages`](#reportpages) | Pages of any size for one print job, such as drawings on A3 and lists on A4. |
| [`ReportTable`](#reporttable) | A table without a control, for lists that are not on screen. |
| [`UiExport`](#uiexport) | Writes tables to Excel, Word and CSV files, and diagrams, plans, charts, gauges and barcodes to pictures. |
| [`UiExportButton`](#uiexportbutton) | Saves its `UiExportButton.Target` to a file the user chooses: a table as Excel, Word or CSV, a wiring diagram as a picture or for a CAD program, and a chart, gauge or barcode as a picture. |
| [`UiImport`](#uiimport) | Reads tables from Excel workbooks and CSV files. |
| [`UiPageViewer`](#uipageviewer) | A DocumentViewer with the theme's look. |
| [`UiPrintButton`](#uiprintbutton) | Prints its `UiPrintButton.Target`: a table with the rows shown, a diagram at true size, a plan or a program on as many pages as it needs, or a chart or gauge. |
| [`UiPrintPreview`](#uiprintpreview) | Window that shows pages before they are printed, with a print button, zoom and page buttons. |
| [`UiReport`](#uireport) | Puts text, tables, charts and other elements below one another on pages. |

## PrintingEventArgs

`sealed class PrintingEventArgs : RoutedEventArgs`

Lets the app change what a `UiPrintButton` prints.

| Property | Type | About |
|---|---|---|
| `Cancel` | `bool` |  |
| `Document` | `FixedDocument?` | Printed instead of `PrintingEventArgs.Report` when it is set, as it is for a diagram. |
| `Report` | `UiReport` | Already holds the button's target. Change its paper, theme or title, or add more to it. |


## PrintingEventHandler

`delegate PrintingEventHandler`


## ReportPages

`static class ReportPages`

Pages of any size for one print job, such as drawings on A3 and lists on A4. For a report of controls on one paper size, use `UiReport`. Sizes are in units of 1/96 inch, at true size.

| Method | About |
|---|---|
| `DocumentPaginator CreatePaginator(IReadOnlyList<FrameworkElement> pages, Size paper)` (static) | Fits each page to the paper: turned when that suits it better, made smaller when needed, never larger. |
| `FrameworkElement Draw(Size size, Action<DrawingContext> draw)` (static) | A white page with what `draw` draws on it. |
| `IReadOnlyList<FrameworkElement> Of(ReportTable table, string heading, string footer = "")` (static) | A table on as many A4 pages as it needs, landscape. The headers are on every page. |
| `bool Print(IReadOnlyList<FrameworkElement> pages, string name)` (static) | Asks for a printer and prints. "Microsoft Print to PDF" makes a PDF. False when the user cancels. |


## ReportTable

`sealed record ReportTable`

A table without a control, for lists that are not on screen. `UiExport.WriteExcel` and `ReportPages` take it.

| Constructor | About |
|---|---|
| `ReportTable(string Name, IReadOnlyList<string> Headers, IReadOnlyList<object?[]> Rows)` | A table without a control, for lists that are not on screen. `UiExport.WriteExcel` and `ReportPages` take it. |

| Property | Type | About |
|---|---|---|
| `Headers` | `IReadOnlyList<string>` |  |
| `Name` | `string` |  |
| `Rows` | `IReadOnlyList<object?[]>` | Cells are text, numbers, dates or null, as many as there are headers. |


## UiExport

`static class UiExport`

Writes tables to Excel, Word and CSV files, and diagrams, plans, charts, gauges and barcodes to pictures.

| Method | About |
|---|---|
| `void Save(FrameworkElement source, string path)` (static) | Writes a file of the kind its extension names: .xlsx, .docx or .csv for a table, .png, .svg or .dxf for a wiring or piping diagram, and .png for anything else. |
| `void SaveExcel(IReadOnlyList<ReportTable> tables, string path)` (static) | Writes a workbook with a sheet for each table to an .xlsx file. A problem leaves a file that is already there as it is. |
| `void SaveWord(IReadOnlyList<ReportTable> tables, string path, string? title = null)` (static) | Writes all tables to a .docx file. A problem leaves a file that is already there as it is. |
| `void WriteCsv(UiTable table, Stream target)` (static) | The rows and columns shown, in UTF-8 with the separators of the user's region, as Excel expects them. Numbers have no currency or thousands signs. A program that opens the file decides what text means: Excel reads "-K1" as a formula. |
| `void WriteExcel(UiTable table, Stream target)` (static) | The rows and columns shown, as numbers, dates and text with the formats of the columns. Totals are left out. |
| `void WriteExcel(IReadOnlyList<ReportTable> tables, Stream target)` (static) | One workbook with a sheet for each table. |
| `void WritePng(FrameworkElement source, Stream target)` (static) | The whole diagram, plan, flow chart or organization chart, a program, a chart or gauge as large as on screen, or a barcode at its exact size, in the colors for paper. |
| `void WriteWord(UiTable table, Stream target)` (static) | A Word document with the rows, groups, columns and totals shown, on the usual paper of the region. It lies on its side when the table is wide. For more than one table, use `UiReport.WriteWord`. |
| `void WriteWord(IReadOnlyList<ReportTable> tables, Stream target, string? title = null)` (static) | One Word document with all tables, each below its name. |


## UiExportButton

`class UiExportButton : Button`

Saves its `UiExportButton.Target` to a file the user chooses: a table as Excel, Word or CSV, a wiring diagram as a picture or for a CAD program, and a chart, gauge or barcode as a picture.

| Property | Type | About |
|---|---|---|
| `FileName` | `string?` | The name offered, without extension. Null uses the target's title. |
| `Target` | `FrameworkElement?` | A `UiTable`, a `UiWiringDiagram`, or a chart, gauge or `UiBarcode`. |


## UiImport

`static class UiImport`

Reads tables from Excel workbooks and CSV files. `UiTable.ImportRows` puts them into a table on screen.

| Method | About |
|---|---|
| `IReadOnlyList<ReportTable> Read(string path)` (static) | Reads a file by its extension: the visible sheets of an .xlsx or .xlsm workbook, or the one table of a text file. It may be open in Excel. A file that is damaged or of another kind gives an `InvalidDataException`. |
| `ReportTable ReadCsv(Stream source, string name = "Table")` (static) | The rows of a CSV file as texts. The first line that is not empty has the headings. Commas, semicolons, tabs and bars are recognized as separators, and UTF-8, UTF-16 and the older encoding of the region as letters. |
| `IReadOnlyList<ReportTable> ReadExcel(Stream source)` (static) | The visible sheets of a workbook that have something in them. The first row with a value has the headings. Values are texts, numbers as `Double`, `DateTime`, `TimeOnly` and `Boolean`. A formula gives the result that Excel saved. |


## UiPageViewer

`class UiPageViewer : DocumentViewer`

A DocumentViewer with the theme's look. It prints on the paper the pages were made for.


## UiPrintButton

`class UiPrintButton : Button`

Prints its `UiPrintButton.Target`: a table with the rows shown, a diagram at true size, a plan or a program on as many pages as it needs, or a chart or gauge. It opens a preview first, unless `UiPrintButton.ShowPreview` is off.

| Property | Type | About |
|---|---|---|
| `Orientation` | `SheetOrientation` | How the paper starts out. The user can turn it in the preview. A diagram follows its sheet. Default: `Portrait`. |
| `ReportTitle` | `string?` | Heading of the report. Null uses the target's own title. |
| `ShowPreview` | `bool` | Default: `True`. |
| `Target` | `FrameworkElement?` | A `UiTable`, a `UiWiringDiagram`, a `UiGantt`, a flow chart or organization chart, a chart, a gauge, a `UiBarcode` or a `UiCodeEditor`. Leave it out to fill the report in `UiPrintButton.Printing`. |

| Method | About |
|---|---|
| `void AddPrintingHandler(DependencyObject element, PrintingEventHandler handler)` (static) |  |
| `void RemovePrintingHandler(DependencyObject element, PrintingEventHandler handler)` (static) |  |

| Event | About |
|---|---|
| `Printing` |  |


## UiPrintPreview

`class UiPrintPreview : UiWindow`

Window that shows pages before they are printed, with a print button, zoom and page buttons.

| Constructor | About |
|---|---|
| `UiPrintPreview(FixedDocument document, string name = "Report")` | `name`: Name of the print job. |


## UiReport

`sealed class UiReport`

Puts text, tables, charts and other elements below one another on pages. A `UiTable` continues on as many pages as it needs, with its headings on each and its totals at the end. Anything else stays in one piece.

| Property | Type | About |
|---|---|---|
| `Margins` | `SheetMargins` |  |
| `Orientation` | `SheetOrientation` |  |
| `Paper` | `PaperSize` |  |
| `Theme` | `string` | A registered theme. The app keeps its own. |
| `Title` | `string?` | Large heading on the first page, repeated in the footer and used as the name of the print job. |

| Method | About |
|---|---|
| `UiReport Add(FrameworkElement element)` | Adds an element. A table can stay on screen: the report prints a copy with the rows, order, groups and columns it shows when `UiReport.CreateDocument` is called. Any other element moves into the report, so it must not have a parent. |
| `UiReport AddPageBreak()` | What follows starts on a new page. |
| `UiReport AddText(string text)` | Adds a paragraph. |
| `FixedDocument CreateDocument()` | Makes the pages, to show in a DocumentViewer or to print. Works once, because the elements move into the pages. |
| `bool Print()` | Asks for a printer and prints. "Microsoft Print to PDF" makes a PDF. False when the user cancels. |
| `void SaveWord(string path)` | Writes a .docx file. A problem leaves a file that is already there as it is. |
| `void WriteWord(Stream target)` | Writes a Word document. Text and tables can be changed there, and Word makes the pages, so they differ from the printed ones. Anything else becomes a picture. It is always black on white, whatever `UiReport.Theme` says. Works before `UiReport.CreateDocument`, as often as needed. |

