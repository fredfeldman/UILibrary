# UILibrary.Pdf

Made from the code by `tools/ApiDocs`; do not edit. [All documentation](../README.md)

| Type | About |
|---|---|
| [`PdfBookmark`](#pdfbookmark) | An entry of the table of contents. |
| [`PdfException`](#pdfexception) | A PDF file did not open. |
| [`PdfFile`](#pdffile) | An open PDF file, read into memory: the file on disk is not kept open. |
| [`PdfFit`](#pdffit) | How the size of the pages follows the size of the viewer. |
| [`PdfLinkEventArgs`](#pdflinkeventargs) |  |
| [`PdfProblem`](#pdfproblem) | Why a PDF file did not open. |
| [`PdfStatus`](#pdfstatus) |  |
| [`PdfTarget`](#pdftarget) | A place in the file. |
| [`UiPdfViewer`](#uipdfviewer) | Shows a PDF file, with search, a table of contents, links, copying and printing. |

## PdfBookmark

`sealed record PdfBookmark`

An entry of the table of contents.

| Constructor | About |
|---|---|
| `PdfBookmark(string Title, PdfTarget? Target, IReadOnlyList<PdfBookmark> Children)` | An entry of the table of contents. |

| Property | Type | About |
|---|---|---|
| `Children` | `IReadOnlyList<PdfBookmark>` | The entries below it. |
| `Target` | `PdfTarget?` | Where it leads, or null. |
| `Title` | `string` | Text of the entry. |


## PdfException

`sealed class PdfException : IOException`

A PDF file did not open.

| Property | Type | About |
|---|---|---|
| `Problem` | `PdfProblem` |  |


## PdfFile

`sealed class PdfFile`

An open PDF file, read into memory: the file on disk is not kept open. Every member can be used from any thread. Drawing a page can take a second, so do not do it on the thread of the window. Sizes are in units of 1/96 inch.

| Property | Type | About |
|---|---|---|
| `Bookmarks` | `IReadOnlyList<PdfBookmark>` | The table of contents, empty when the file has none. |
| `CanCopy` | `bool` | False when the author does not allow it. |
| `CanPrint` | `bool` | False when the author does not allow it. |
| `PageCount` | `int` |  |
| `Title` | `string?` | The title in the properties of the file, or null. |

| Method | About |
|---|---|
| `void Dispose()` |  |
| `Size GetPageSize(int page)` | Size of a page at 100 %. |
| `string GetText(int page)` | The text of a page, in the order of the file. |
| `PdfFile Open(string path, string? password = null)` (static) |  |
| `PdfFile Open(Stream stream, string? password = null)` (static) | Reads the stream from where it is to its end. |
| `BitmapSource Render(int page, double scale = 1)` | Draws a page. |


## PdfFit

`enum PdfFit`

How the size of the pages follows the size of the viewer.

| Value | About |
|---|---|
| `None` | The size stays as it is. |
| `PageWidth` |  |
| `WholePage` |  |


## PdfLinkEventArgs

`sealed class PdfLinkEventArgs : CancelEventArgs`

| Property | Type | About |
|---|---|---|
| `Address` | `Uri` | Begins with http, https or mailto. Other links in a file do nothing. |


## PdfProblem

`enum PdfProblem`

Why a PDF file did not open.

| Value | About |
|---|---|
| `Damaged` | The file is damaged, or no PDF file. |
| `Password` | The file needs a password, or the given one is wrong. |
| `Protection` | The file is protected in a way that is not supported. |


## PdfStatus

`enum PdfStatus`

| Value | About |
|---|---|
| `Empty` | There is no file. |
| `Opening` |  |
| `Open` |  |
| `Password` | The viewer asks for the password. |
| `Failed` | The file did not open. The message says why. |


## PdfTarget

`sealed record PdfTarget`

A place in the file.

| Constructor | About |
|---|---|
| `PdfTarget(int Page, double Top)` | A place in the file. |

| Property | Type | About |
|---|---|---|
| `Page` | `int` | Number of the page, from 1. |
| `Top` | `double` | Distance from the top of the page, in units of 1/96 inch. For a page that the file turns or cuts it is only a guess; the viewer goes to the right place. |


## UiPdfViewer

`class UiPdfViewer : Control`

Shows a PDF file, with search, a table of contents, links, copying and printing. Give it a path in `UiPdfViewer.Source`, or a `PdfFile` in `UiPdfViewer.Document`.

| Property | Type | About |
|---|---|---|
| `Document` | `PdfFile?` | The file that is shown. One that you set here is yours to close, after you took it out of the viewer. |
| `FindNextCommand` (static) | `RoutedCommand` |  |
| `FindPreviousCommand` (static) | `RoutedCommand` |  |
| `Fit` | `PdfFit` | Default: `PageWidth`. |
| `FitCommand` (static) | `RoutedCommand` | Sets `UiPdfViewer.Fit` to the value in the command parameter. |
| `GoBackCommand` (static) | `RoutedCommand` |  |
| `GoForwardCommand` (static) | `RoutedCommand` |  |
| `MatchCount` | `int` | How many places the search has found so far. Default: `0`. |
| `Message` | `string` | Why the file did not open, or what the viewer waits for. |
| `Page` | `int` | Number of the page that one reads, from 1. Setting it goes to that page. Default: `1`. |
| `PageCount` | `int` | Default: `0`. |
| `Rotation` | `int` | How far all pages are turned to the right: 0, 90, 180 or 270. The file and the print stay as they are. Another file starts at 0 again. Default: `0`. |
| `SearchStatus` | `string` | Such as "3 of 17". |
| `SearchText` | `string` | Marks this text in the pages, and goes to the first place from the current page on. |
| `ShowBookmarks` | `bool` | Shows the table of contents, if the file has one. |
| `ShowToolBar` | `bool` | Default: `True`. |
| `Source` | `string?` | Path of the file. The viewer opens it in the background, and closes it when another one comes. |
| `Status` | `PdfStatus` | Default: `Empty`. |
| `TurnLeftCommand` (static) | `RoutedCommand` |  |
| `TurnRightCommand` (static) | `RoutedCommand` |  |
| `WholeWord` | `bool` | The search does not find "arm" in "alarm". |
| `Zoom` | `double` | 1 is the true size on a screen with 96 dots per inch. Setting it turns `UiPdfViewer.Fit` off. Default: `1`. |

| Method | About |
|---|---|
| `void Copy()` | Copies the selected text, unless the author of the file does not allow it. |
| `void FindNext()` | Goes to the next place that the search found, and from the last to the first. |
| `void FindPrevious()` |  |
| `Task<string> GetSelectedTextAsync()` | The text that the user selected, with an empty line between pages. A large selection takes a while. |
| `void GoBack()` | Goes back to where one read before a click on a link or on the table of contents. |
| `void GoForward()` |  |
| `void GoTo(int page)` | Goes to a page. |
| `void GoTo(PdfTarget? target)` |  |
| `bool Print()` | Asks for a printer and the pages, and prints. The window waits until the pages are with the printer. False when the user cancels. |
| `void ZoomIn()` |  |
| `void ZoomOut()` |  |

| Event | About |
|---|---|
| `LinkClicked` | The user clicked a web or mail address. Set Cancel to keep it from opening in the browser. |

| Constant or field | About |
|---|---|
| `MinZoom` | Smallest and largest `UiPdfViewer.Zoom`. Value: `0.1`. |
| `MaxZoom` | Smallest and largest `UiPdfViewer.Zoom`. Value: `8`. |

