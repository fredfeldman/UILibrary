# Work on the library

[All documentation](README.md)

## Folders

| Folder | Has |
|---|---|
| `src/UILibrary.Wpf` | The library |
| `src/UILibrary.Pdf` | The PDF viewer, with PDFium. [Keep that up to date](pdf-viewer.md#keep-pdfium-up-to-date) |
| `src/UILibrary.Data` | Live values over Modbus and BACnet, without WPF |
| `samples/UILibrary.Gallery` | An app that shows every control |
| `tests` | Tests of the library |
| `tools/ApiDocs` | Makes `docs/api` |
| `tools/Refrigerants` | Calculates the refrigerant tables with CoolProp. Only needed for another refrigerant or a new version |
| `tools/release.ps1` | Makes the files of a [release](#make-a-release), and tries them in the app in `tools/PackageTrial` |
| `docs` | These pages |
| `plugins/uilibrary` | [Claude agents](claude-agents.md) for apps that use the library |

## Build and check changes

```powershell
dotnet test
```

The tests fail on any WPF binding error, and on any palette key a theme is missing. To render every gallery page to PNG:

```powershell
samples/UILibrary.Gallery/bin/Debug/net10.0-windows/UILibrary.Gallery.exe --snapshot D:\some\folder
```

Add a theme name at the end, such as `Paper`, for another theme than Modern Dark, and a language after it, such as `Paper de`, to see whether its texts fit. The pictures in `docs/images` were made this way. Take new ones when a page looks different.

Warnings are errors in every project.

## Rules of the code

- Control styles have no colors of their own: they take `Ui.*` keys by `DynamicResource`. A new key goes into every palette.
- An edit to a diagram goes through a method of `WiringDocument`, and is one undo step.
- A device of a named make has its terminals from the maker's document, named in `Source`. The document and its pages go into
  [Wiring devices](wiring-devices.md).
- Data of one company's own products belongs in the app that needs it, not here. `NamesTests` fails when some names get in.
- A text for the user goes through `UiTexts`. Write it as a whole sentence or label, not in parts, and use another text when a word has two meanings, such as the current of a motor and the current step. Put its
  translation into every file in `src/UILibrary.Wpf/Texts/Languages`, and renew `docs/texts.txt`. A test fails when one is missing.
- Ids of devices and terminals never change, because saved files use them.

## The Panel Wiring app

[Panel Wiring](https://github.com/fredfeldman/PanelWiring) has this repository as a submodule, at a commit of its choice, so a change here reaches the app only when it takes a newer commit. Its tests use
internal members of `UILibrary.Wpf` and the helper `tests/UILibrary.Wpf.Tests/Wpf.cs`. Run them after changing the diagram editor, the projects or the docking.

## Make a release

1. Look for a [new version of PDFium](pdf-viewer.md#keep-pdfium-up-to-date).
2. Set `Version` in `Directory.Build.props`, and write what changed under that number in `CHANGELOG.md`.
3. Commit, and run this. It tests everything, makes the packages, and tries them in a new app. It publishes nothing.

```powershell
powershell -ExecutionPolicy Bypass -File tools\release.ps1
```

The files are then in `artifacts\UILibrary-<version>`: three packages, the source code and `SHA256SUMS.txt`. Look at the pictures of the new app in `trial-pictures`; they are not part of the release.

## Update these pages

The guides are written by hand. The tests check that every link in them leads to a file, and that the XAML in them loads. The pages in `docs/api` come from
the comments in the code. After changing public types, run this in the main folder:

```powershell
dotnet run --project tools/ApiDocs -- docs/api
```

The [Claude agents](claude-agents.md) name guides, controls and members too. After a change that can trip up an app, add it to the agent it concerns.
