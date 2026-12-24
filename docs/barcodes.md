# Barcodes

[All documentation](README.md)

`UiBarcode` shows a text as a QR code, a Data Matrix code or bars. The library makes the codes itself, without another package.

```xml
<ui:UiBarcode Value="{Binding Link}" />
<ui:UiBarcode Kind="DataMatrix" Value="-K1:13" />
<ui:UiBarcode Kind="Code128" Value="RK-2041-07" ModuleSize="1.5" BarHeight="50" />
```

| `Kind` | Holds | Use it for |
|---|---|---|
| `Qr` (default) | Any text, up to about 2,300 letters, or 2,900 with low `Correction` | Links and longer texts, for phones |
| `DataMatrix` | Letters of Western Europe, up to 1,304 | Small labels on devices |
| `Code128` | English letters, digits and signs | Order and part numbers |
| `Code39` | Capitals, digits, spaces and `- . $ / + %` | Old scanners. It is longer than Code 128 |
| `Ean13`, `Ean8`, `UpcA` | 13, 8 or 12 digits | Goods in shops. Leave out the last digit and it is worked out; a wrong one is reported |

- `Correction` tells how much of a QR code may be dirty or damaged: `Low` 7 %, `Medium` 15 %, `Quartile` 25 % or `High` 30 %. More makes the code larger.
- `ShowText` writes the text below bars. Square codes have none; put a `TextBlock` next to them.
- When the text cannot be that kind of code, the control shows why in its place, and `Problem` has the reason.
- It is black on white in every theme, with the white border that scanners need. Do not cover the border.

## Size

A module is the narrowest bar, or one small square. `ModuleSize` is its width in 1/96 inch: 2, the default, is 0.53 mm.

- With a `Width` or `Height` and no `ModuleSize`, the code fills that. It also gets smaller when there is no room.
- On screen a module is a whole number of pixels, so that all bars are sharp. The code can be a little smaller or larger than you asked for. In reports and pictures the size is exact.
- For a page that you print with `PrintVisual`, set `SnapsToDevicePixels="False"` to get the exact size.
- Print one label and scan it before you print many. What can be read depends on the printer, the label and the scanner.

## In a table

```xml
<ui:UiTable Title="Spare parts" ItemsSource="{Binding Parts}" AutoGenerateColumns="False" ShowPrintButton="True">
  <ui:UiTable.Columns>
    <DataGridTextColumn Header="Part" Binding="{Binding Name}" Width="*" />
    <ui:UiBarcodeColumn Header="Number" Binding="{Binding Number}" Kind="Code128" ModuleSize="1" Width="200" />
  </ui:UiTable.Columns>
</ui:UiTable>
```

Search, filters and sorting use the text. The codes are printed; Excel, Word and CSV files get the text.

## In a report, and as a picture

A report takes it like any other element. A `WrapPanel` puts labels next to each other:

```csharp
var labels = new WrapPanel();
foreach (var tag in tags)
    labels.Children.Add(new StackPanel
    {
        Margin = new Thickness(8),
        Children = { new UiBarcode { Kind = BarcodeKind.DataMatrix, Value = tag }, new TextBlock { Text = tag, TextAlignment = TextAlignment.Center } },
    });
new UiReport().Add(labels).Print();
```

One element has to fit on one page, so use a panel for each page. In a Word document the code is a picture.

`UiExport.Save(code, "label.png")` writes a picture. The control need not be on screen for it.

To draw a code on a [page of your own](reports.md#a-page-of-your-own):

```csharp
var code = Barcode.Create(BarcodeKind.Qr, "https://example.com");   // a FormatException says what is wrong with the text
var page = ReportPages.Draw(new Size(300, 200), context => code.Draw(context, new Rect(20, 20, 120, 120)));
```

## What is not there

- Codes with GS1 data fields, rectangular Data Matrix codes, ITF, PDF417 and Aztec.
- A picture in the middle of a QR code, and other colors.
- Reading codes from a camera or a picture. Most hand scanners type the text like a keyboard, so a text field takes it.

QR Code is a registered trademark of DENSO WAVE INCORPORATED.
