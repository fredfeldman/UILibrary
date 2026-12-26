# Reports, printing and export

[All documentation](README.md)

There are three ways, from least to most work: a [button](#buttons) on a table or diagram, a [report](#reports) made in code, and
[a page of your own](#a-page-of-your-own).

## Buttons

`UiPrintButton` and `UiExportButton` work on their `Target`. Tables and diagrams can also show them in their own toolbar:

```xml
<ui:UiTable ShowPrintButton="True" ShowExportButton="True" ui:UiPrintButton.Printing="OnPrinting" ... />
<ui:UiWiringDiagram ShowPrintButton="True" ShowExportButton="True" ShowPartsListButton="True" ... />

<ui:UiPrintButton Target="{Binding ElementName=Energy}" />
<ui:UiExportButton Target="{Binding ElementName=Energy}" FileName="Energy today" />
```

| Target | Print | Export |
|---|---|---|
| `UiTable` | The rows shown, as in `UiReport` | Excel (`.xlsx`), Word (`.docx`) or CSV |
| `UiWiringDiagram` | At true size on its sheet. Without a sheet it shrinks to fit | Picture (`.png`), scalable picture (`.svg`) or [CAD drawing (`.dxf`)](wiring-diagram.md#print-and-export) |
| Charts, gauges, LEDs | In the colors for paper, as large as on screen | Picture (`.png`) |
| [`UiGantt`](planning.md) | The tasks shown with all their days, on as many pages as they need | Picture (`.png`). For Excel, take its `Table` |
| [`UiFlowChart`, `UiOrganizationChart`](planning.md) | The whole chart on one page | Picture (`.png`) |
| [`UiBarcode`](barcodes.md) | At its exact size | Picture (`.png`) |
| [`UiCodeEditor`](code-editor.md) | With line numbers, on as many pages as it needs | Picture (`.png`) of all of the text |

- Printing opens a `UiPrintPreview` first; `ShowPreview="False"` goes straight to the printer dialog. The paper is Letter or A4, by the
  region set in Windows. The user can turn it in the preview.
- `Printing` lets the app change `e.Report` (title, paper, more elements), supply its own `e.Document`, or cancel. It is raised again
  when the user turns the paper, so create new elements each time. A button without a target prints what the handler adds.
- Exports hold the rows and visible columns shown. Only the [Word document](#word-documents) has groups and totals. In Excel numbers, dates and check marks stay values, with the
  column's format. CSV uses the separators of the user's region; Excel reads a tag such as `-K1` in a CSV file as a formula, so use
  `.xlsx` for tags.
- From code: `UiExport.Save(table, "orders.xlsx")`, or `WriteExcel`, `WriteWord`, `WriteCsv` and `WritePng` for a stream.

`UiImport` reads Excel and CSV files, and a table can [import](table-editing.md#import-from-excel-and-csv) their rows.

To add something to what a button prints:

```csharp
void OnPrinting(object sender, PrintingEventArgs e)
{
    e.Report.Title = "Open orders";
    e.Report.AddText("Prices without tax.");
}
```

## Reports

`UiReport` lays out pages. A table continues on as many pages as it needs, with its headings on each and its totals, over all rows, at
the end. It prints the rows, order, groups and columns shown on screen, and the table stays where it is:

```csharp
var report = new UiReport { Title = "Order report", Paper = PaperSizes.Find("ANSI A")!, Orientation = SheetOrientation.Landscape }
    .AddText("All open orders.")
    .Add(ordersTable)
    .Add(chart);              // an element that is not shown anywhere else
report.Print();               // asks for a printer; or new UiPrintPreview(report.CreateDocument()).Show()
```

- The paper is A4 upright with margins of 15 mm unless you set `Paper`, `Orientation` and `Margins`. `AddPageBreak()` starts a page.
- A table that is too wide shrinks to the page. Every page has the same column widths.
- Anything but a `UiTable` stays in one piece, and shrinks when it is taller than a page. Text just above it moves along with it.
- Making a page takes about a tenth of a second, and the user interface waits: a table of 1,000 rows takes about 3 s.
- Column headings made of elements print as text, or empty if they are not a `TextBlock`. A column type of your own needs a public
  constructor without parameters.

A report uses the `Print` theme: black on white with no shadows, thin grey lines and compact rows. The app keeps its own. `report.Theme` takes another.
"Microsoft Print to PDF" as the printer makes a PDF.

## Word documents

A report can also become a Word document, for someone who wants to change or add to it:

```csharp
report.SaveWord("orders.docx");   // before Print or CreateDocument, which take the elements
```

| In the report | In Word |
|---|---|
| `Title` | The style Title, and the name of the document |
| Text | A paragraph with its bold and slanted words, larger or smaller letters and alignment. Colors are left out |
| Text with `AutomationProperties.HeadingLevel` | A heading, so Word can make a table of contents |
| `UiTable` | A real table below its name, with groups, totals and the headings again on every page |
| Anything else, such as a chart | A picture. Its label, or `AutomationProperties.Name`, is the text for screen readers |

- Paper, margins and the page numbers are the same. Word makes the pages itself, so they break at other places than the printed ones. It is always black on white.
- The words have the font Calibri. Someone can change the look of the whole document with the styles in Word.
- A table that is too wide first breaks its text into more lines, then gets smaller letters.
- Columns without a single value, such as sparklines and buttons, are left out, and a status is only its text. A check mark is ☑ or ☐.
- Word holds 63 columns and about 32,000 rows. It is slow with long tables; use Excel for those.

For lists that are in no control, `UiExport.SaveWord(tables, path, title)` takes `ReportTable`s, as `SaveExcel` does. It turns the paper when a table is wide, and so does the export button.

## A page of your own

To print one page of your own that is in no window:

```csharp
var page = new Border { Width = 794, Height = 1123, Padding = new Thickness(56), Child = content };  // A4 at 96 dpi
ThemeManager.Apply(page, ThemeManager.Print);
page.Measure(new Size(794, 1123));
page.Arrange(new Rect(0, 0, 794, 1123));
page.UpdateLayout();
var dialog = new PrintDialog();
if (dialog.ShowDialog() == true) dialog.PrintVisual(page, "Report");
```

There, give a table `ShowToolbar="False"`, `ShowFooter="False"` and `AllowFiltering="False"` to leave out its search box and filter buttons.
Diagrams print through `DiagramPrinter`, at true size. On a black and white
printer chart colors look alike, so keep to one series per chart there, or add a table.
