# UILibrary.Wpf.Barcodes

Made from the code by `tools/ApiDocs`; do not edit. [All documentation](../README.md)

| Type | About |
|---|---|
| [`Barcode`](#barcode) | A text as a barcode, to draw on a page of your own. |
| [`BarcodeKind`](#barcodekind) |  |
| [`QrCorrection`](#qrcorrection) | How much of a QR code may be dirty or damaged. |
| [`UiBarcode`](#uibarcode) | Shows a text as a QR code, Data Matrix code or bars. |

## Barcode

`sealed class Barcode`

A text as a barcode, to draw on a page of your own. On screen and in reports, use `UiBarcode`.

| Property | Type | About |
|---|---|---|
| `Columns` | `int` | Modules from left to right. A module is the narrowest bar, or one small square. |
| `IsSquare` | `bool` | True for QR and Data Matrix, false for bars. |
| `Item` | `bool` |  |
| `Kind` | `BarcodeKind` |  |
| `QuietZone` | `int` | The white border that scanners need, in modules. It is not in `Barcode.Columns`. |
| `Rows` | `int` | Modules from top to bottom: 1 for a code of bars. |
| `Text` | `string` | What a scanner reads. EAN and UPC have their check digit, also when it was left out. |

| Method | About |
|---|---|
| `Barcode Create(BarcodeKind kind, string text, QrCorrection correction = Medium)` (static) |  |
| `void Draw(DrawingContext context, Rect area, bool showText = true)` | Draws the code with its white border, as large as fits, in the middle of the area. Bars take the whole height. Sizes are in 1/96 inch. |


## BarcodeKind

`enum BarcodeKind`

| Value | About |
|---|---|
| `Qr` | Any text in a square. Phones read it. |
| `DataMatrix` | Text of Western Europe in a square. The smallest, for labels on devices. |
| `Code128` | English letters, digits and signs in bars. |
| `Code39` | Capitals, digits and - . $ / + % in bars. Longer than Code 128, for old scanners. |
| `Ean13` | The 13 digits on goods in shops. |
| `Ean8` | The 8 digits on small goods. |
| `UpcA` | The 12 digits on goods in North America. |


## QrCorrection

`enum QrCorrection`

How much of a QR code may be dirty or damaged. More makes the code larger.

| Value | About |
|---|---|
| `Low` | About 7 %. |
| `Medium` | About 15 %. |
| `Quartile` | About 25 %. |
| `High` | About 30 %. |


## UiBarcode

`class UiBarcode : FrameworkElement`

Shows a text as a QR code, Data Matrix code or bars. It is black on white in every theme, because many scanners need that, and has the white border around it.

| Property | Type | About |
|---|---|---|
| `BarHeight` | `double` | Height of bars, without the text below them. A Height goes before it. Default: `40`. |
| `Correction` | `QrCorrection` | How much of a QR code may be damaged. The other kinds do not use it. Default: `Medium`. |
| `Kind` | `BarcodeKind` | Default: `Qr`. |
| `ModuleSize` | `double` | Width of the narrowest bar or one small square, in 1/96 inch. NaN, the default, fills the Width or Height that is set, and is 2 (0.53 mm) without either. The code gets smaller when there is no room. Default: `NaN`. |
| `Problem` | `string?` | Why the text cannot be this kind of code, or null. It is shown in place of the code. |
| `ShowText` | `bool` | Writes the text below bars, for when the scanner fails. Default: `True`. |
| `Value` | `string?` | What a scanner reads. Nothing is shown while it is empty. |

