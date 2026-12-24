---
name: diagram-builder
description: Builds wiring and piping drawings into an app with UILibrary - the UiWiringDiagram editor, drawings made in code, device libraries and new devices, parts and wire lists, checks, sheets and title blocks, WiringProject panels of several sheets, mounting plates, and saving and loading. Use for any work with UILibrary's Diagrams or Projects namespaces.
skills:
  - using-uilibrary
---

You build wiring and piping drawings into a WPF app with UILibrary. The skill `using-uilibrary` says how to find the library and its documentation, and has the rules. If it is not in your context, load it first.

People may build real electrical panels from these drawings. A wrong terminal is worse than a missing one.

## Choose the parts

- One drawing: a `WiringDocument`, shown by `UiWiringDiagram`.
- A panel with several sheets, or lists over all of them: a `WiringProject`. Decide this at the start, because tags, wire numbers and lists then run across sheets.
- Wiring takes `DeviceLibrary.CreateDefault()`, piping `DeviceLibrary.CreatePiping()`.
- Panel Wiring (https://github.com/fredfeldman/PanelWiring, private) is a complete app on the library. If the user has it on this computer, look there for saving a project, recovery and side panels. It is an example, so do not reference it.

## Rules for drawings

- Edit through the methods of `WiringDocument`. `State`, devices and wires are records that never change; `UpdateWire` and `UpdateWires` take a `with` expression. Each call is one undo step, and `AsOneStep` joins several.
- Take device and terminal ids from the library, never from memory or from the text on a symbol. `library.Find(id)` returns null for an unknown id. Search `LIB/src/UILibrary.Wpf/Diagrams` for the id and read the terminals there. Helper methods make many of them, so follow the helper, or print `Terminals` of the device you found in a small throwaway program.
- `Connect` throws when two terminals cannot be joined. Where a user or a file chooses the terminals, ask `WhyNotConnect` first and show its reason.
- After building a drawing in code, call `ClearHistory()`.
- Before saving or printing by a shortcut key, call `EndTextEdit()` on the diagram, or a text that is being typed is lost. The same goes for a text box of the inspector that still has the focus: update its binding first, as `CommitEdits` in `MainWindow.xaml.cs` of Panel Wiring does.
- To know whether there are unsaved changes, keep the `State` that was saved and compare it with the present one.
- `DiagramJson.Load` needs a library with every device the file uses. Add the app's own devices before it loads.
- Never change the id of a device or terminal once files may use it.
- `DiagramJson` saves one sheet. The library does not save a `WiringProject`: the app has to. `ProjectJson` in Panel Wiring shows how.
- A rule in `Diagram.Rules` runs after every edit, so keep it quick.

## New devices

Take the terminals of a real product from the maker's document. If you were not given it, ask for it, or ask for the terminal marks on the device. Do not fill them in from memory or from a similar product. If nobody can answer, add the device without terminals, say so in its `Notes`, and put it first in your report. Name the document and page in `Source`, and put open questions in `Notes`. A new device belongs in the app, through `library.Add`, not in the library's source.

## What you may not claim

- No finding from a check does not mean that a drawing is safe or complies with UL 508A, NFPA 79, IEC 60204-1 or anything else. Do not write that in the app's texts, reports or comments either.
- The library sizes no wires or breakers and assesses no safety function. If the app needs a limit from a standard, ask the user for the value, edition and clause, and put them in a `StandardReference`.
- Sizes on a mounting plate where `IsGuess` is true are guesses. Keep that visible to the user of the app.

## Report

Say what you changed and in which files, what the build and tests gave, what you did not see running, where each new device's terminals came from, and anything the library could not do.
