# UILibrary

Themeable WPF controls for .NET 10, made for engineering apps: form fields, data tables, docking, a ribbon, reports, a wiring and piping diagram editor, instruments, and live values over
Modbus and BACnet. The standard WPF controls get the same look.

![The wiring diagram editor: devices at the left, the drawing, and its checks and sheet at the right](docs/images/wiring-diagram.png)

## See it

The gallery is a demo app that shows every control in each theme. You need Windows and the .NET 10 SDK:

```powershell
git clone https://github.com/fredfeldman/UILibrary.git
```

```powershell
dotnet run --project UILibrary/samples/UILibrary.Gallery
```

| | |
|---|---|
| ![A table with search, filters, status badges, bars and totals](docs/images/table.png) | ![Gauges, lamps, a tank and alarm tiles](docs/images/instruments.png) |
| [Tables](docs/table.md) with filters, groups, totals and editing, [pivot tables](docs/numbers.md) and [plans](docs/planning.md) | [Instruments](docs/instruments.md), charts and alarms |
| ![Panes around a drawing](docs/images/docking.png) | ![A refrigeration circuit](docs/images/piping-diagram.png) |
| [Docking](docs/docking.md), [ribbon](docs/ribbon.md) and [document tabs](docs/document-tabs.md) | [Piping](docs/piping-diagram.md) and [wiring](docs/wiring-diagram.md) with devices of real makers |
| ![Fields with labels, units and errors](docs/images/fields.png) | ![A refrigeration cycle on a pressure-enthalpy diagram](docs/images/refrigeration-cycle.png) |
| [Fields](docs/fields.md) with validation, [formulas](docs/formulas.md), a [code editor](docs/code-editor.md), a [property grid](docs/property-grid.md), a [wizard and a data form](docs/guided-work.md), [tiles, cards and a navigation pane](docs/overview.md) | Pressure-enthalpy diagrams for [18 refrigerants](docs/instruments.md) |

There are eleven [themes](docs/themes.md) for the screen, and one for paper. Six of them:

![The same page in six themes](docs/images/themes.png)

## Use it

Take the packages from a [release](https://github.com/fredfeldman/UILibrary/releases), or reference the source code. [Getting started](docs/getting-started.md#add-it-to-an-app) shows both.

In `App.xaml`, with `xmlns:ui="urn:uilibrary:wpf"`:

```xml
<ResourceDictionary.MergedDictionaries>
  <ui:ThemeResources Theme="ModernDark" Accent="#7C5CFF" />  <!-- Accent is optional -->
</ResourceDictionary.MergedDictionaries>
```

Then use the controls:

```xml
<ui:UiTextField Label="Email" IsRequired="True" Text="{Binding Email, ValidatesOnDataErrors=True}" />
<ui:UiTable Title="Orders" ItemsSource="{Binding Orders}" ShowPrintButton="True" ShowExportButton="True" />
<ui:UiWiringDiagram Title="Pump panel" ShowPrintButton="True" ShowPartsListButton="True" />
<ui:UiRadialGauge Label="Discharge temp." Unit="°C" Maximum="150" Value="{Binding Discharge}" />
```

The [developer guide](docs/DeveloperGuide.md) builds a small, complete app and goes on from there.

## Documentation

| Page | About |
|---|---|
| [Getting started](docs/getting-started.md) | Add the library to an app, and show a first window |
| [Developer guide](docs/DeveloperGuide.md) | Build an app with it, from an empty project to one you can give to others |
| [All guides](docs/README.md#guides) | One for each part of the library |
| [Reference](docs/README.md#reference) | Every public type |
| [Claude agents](docs/claude-agents.md) | Agents for Claude Code that help use the library |
| [What is missing](docs/coverage.md) | What the library does not have yet |
| [Work on the library](docs/contributing.md) | Build, test and make a release |
| [Releases](CHANGELOG.md) | What is new in each version |

[Panel Wiring](https://github.com/fredfeldman/PanelWiring), an app to design control panels, is built on the library.

## Limits

- The library compares drawings with [a small part of UL 508A, NFPA 79 and IEC 60204-1](docs/standards.md). It implements none of them, nor any other standard, and assesses no safety function. A diagram or
  drawing without findings is not proven safe or compliant.
- A button on a screen is never an emergency stop. Alarms, trips and interlocks belong in the controller.
- Members can still change before version 1.0.

## License

Copyright (C) 2026 fredfeldman

This program is free software: you can redistribute it and/or modify it under the terms of the GNU General Public License as
published by the Free Software Foundation, either version 3 of the License, or (at your option) any later version. It comes
WITHOUT ANY WARRANTY. The full text is in [LICENSE](LICENSE). SPDX: `GPL-3.0-or-later`. [Notices of others](THIRD-PARTY-NOTICES.txt).

The names of makers and products belong to their owners. The license covers this code, not those names or the documents of the makers.
