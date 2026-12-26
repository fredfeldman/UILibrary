# PDF viewer

[All documentation](README.md)

`UiPdfViewer` shows a PDF file in your app: search, table of contents, links, copying and printing. It cannot change a file.

## Add it to an app

The viewer is a project of its own, because it brings PDFium, about 7 MB for each kind of processor. In the packages it is `UILibrary.Pdf`. With the source code, reference it next to the library:

```powershell
dotnet add MyApp.csproj reference D:\source\repos\UILibrary\src\UILibrary.Pdf\UILibrary.Pdf.csproj
```

Its XAML namespace is `urn:uilibrary:pdf`:

```xml
<pdf:UiPdfViewer xmlns:pdf="urn:uilibrary:pdf" Source="{Binding DataSheet}" />
```

`Source` is a path. The viewer opens the file in the background and does not keep it open on the disk, so another program can replace it. The viewer does not notice that; set `Source` again.
Give the viewer a height, such as that of a grid row. In a `StackPanel` it does not know how much it may show.

## A file from somewhere else

For a file that comes from a database or a web server, open it yourself and set `Document`:

```csharp
Viewer.Document = PdfFile.Open(stream);
```

`PdfFile.Open` reads the whole stream. It throws a `PdfException` when that is no PDF file or needs a password. A file in `Document` is yours: call `Dispose` after you took it out of the viewer.

## What users can do

| Do | With |
|---|---|
| Move | Mouse wheel, arrow keys, Page Up and Page Down, Space. Drag with the middle mouse button |
| Go to a page | The number in the toolbar, Ctrl+Page Up and Ctrl+Page Down, Home, End |
| Zoom | Ctrl with the mouse wheel, Ctrl and + or -. Ctrl+0 fits the width |
| Turn the pages | The button in the toolbar, Ctrl+Shift and + or - |
| Search | Ctrl+F, then Enter or F3 for the next place, with Shift for the one before. "Whole word" leaves out places inside of longer words |
| Go back after a link | Alt+Left, the button in the toolbar, or the side button of a mouse. Alt+Right goes forward again |
| Copy | Drag over the text, or double-click a word, then Ctrl+C |
| Print | Ctrl+P |

The search also finds words that go on in the next line. It finds nothing in scanned pages, which are pictures.

A click on a web or mail address opens the browser or the mail program. The tooltip shows the address first. Handle `LinkClicked` and set `Cancel` to do something else. Links that start a program
or open another file do nothing, and no script in a file runs.

## From your code

| Member | For |
|---|---|
| `Page`, `PageCount`, `GoTo` | The page one reads, from 1 |
| `Zoom`, `Fit` | `Fit` is `PageWidth`, `WholePage` or `None`. Setting `Zoom` turns it to `None` |
| `Rotation` | 0, 90, 180 or 270 degrees for all pages. Another file starts with 0, and paper is not turned |
| `GoBack`, `GoForward` | To the place before a link, an entry of the table of contents or another jump |
| `SearchText`, `WholeWord`, `FindNext`, `FindPrevious`, `SearchStatus` | Search, also without the toolbar |
| `ShowToolBar`, `ShowBookmarks` | Hide the toolbar; show the table of contents |
| `Status`, `Message` | Whether the file is open, or why not. The viewer shows the message itself, and asks for a password |
| `Print`, `Copy`, `GetSelectedTextAsync` | The same as the keys |

To open a data sheet at the right page, set both:

```xml
<pdf:UiPdfViewer xmlns:pdf="urn:uilibrary:pdf" Source="C:\Manuals\drive.pdf" Page="12" />
```

`PdfFile` works without a viewer too: `Render` makes a picture of a page and `GetText` reads its text, from any thread.

## Good to know

- Some files do not allow printing or copying. The viewer follows that.
- While pages go to the printer, the window waits. Pages are printed as pictures with 300 dots per inch.
- A file takes its own size in memory, and the pages near the visible one some megabytes each.
- Forms are shown but cannot be filled in. There are no thumbnails.
- A screen reader gets the text of the current page as one piece, not line by line.

## Keep PDFium up to date

[PDFium](https://pdfium.googlesource.com/pdfium/) is the PDF engine of Chrome. It is native code that reads files from strangers, and faults in it are found every few months. When you give out an app
with the viewer, look for a new version of the package `bblanchon.PDFium.Win32` before each release, and change the number in `src/UILibrary.Pdf/UILibrary.Pdf.csproj`.

PDFium is under the Apache License 2.0 and a BSD license, and the package under the Apache License 2.0. Both ask you to give their notices along with your app.
