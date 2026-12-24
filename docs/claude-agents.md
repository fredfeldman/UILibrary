# Claude agents for your app

[All documentation](README.md)

The library comes with agents for [Claude Code](https://code.claude.com) that help you use it in your own app. They read the guides and the reference of the copy of the
library that your app references, so what they know fits your version.

| Agent | Does |
|---|---|
| `ui-builder` | Adds the library to an app; builds and converts windows, forms, tables, tree lists, docking panes, themes, printing and export |
| `diagram-builder` | Wiring and piping drawings, devices, lists, checks, and panels of several sheets |
| `live-data-builder` | Gauges, charts, alarms, and values over Modbus and BACnet |
| `usage-reviewer` | Reads your code and reports mistakes in how it uses the library. Changes nothing |

They share a skill, `using-uilibrary`, which Claude also uses without an agent.

## Install them

In PowerShell, with the path of your copy of the library:

```powershell
claude plugin marketplace add D:\source\repos\UILibrary
```

```powershell
claude plugin install uilibrary@uilibrary
```

They are then there in every project. Add `--scope project` to the second command, in the folder of an app, for that app only. From GitHub instead of a folder, the first
command takes `fredfeldman/UILibrary`. A copy of the source code on your computer is still needed, also when the app uses the packages: the agents read the guides there.

In a session that is already open, type `/reload-plugins`.

## Use them

Open Claude Code in the folder of your app and say what you want. Claude chooses the agent, or you name one:

```text
Use the ui-builder agent to add UILibrary to this app and turn OrdersWindow into a UiTable with search, totals and Excel export.
Use the diagram-builder agent to add a page where I can draw a pump panel and save it.
Use the live-data-builder agent to make a page with suction pressure and an alarm above 25 bar, with simulated values.
Use the usage-reviewer agent on the Views folder.
```

Claude may ask before it reads the library, because that folder is outside your app. To allow it for a session, start with `claude --add-dir D:\source\repos\UILibrary`.

## What they are told not to do

- Write to real equipment, or connect to it unasked. They test with simulated values.
- Make up terminals or addresses. They ask for the maker's document.
- Call a drawing safe or compliant.
- Change the library. What it lacks comes back in their report.
- Move an app to .NET 10 without asking.

These are instructions and no guarantee, so read what an agent changed before you use it. For AI apps that draw panels themselves, see [Panel Wiring for AI apps](https://github.com/fredfeldman/PanelWiring/blob/main/docs/panel-wiring-mcp.md).

## Change them

The files are in `plugins/uilibrary`, and `.claude-plugin/marketplace.json` lists them. The tests check that the files, controls and members they name exist. Check the format with:

```powershell
claude plugin validate plugins/uilibrary
```

To try a change without installing it, start Claude Code in an app with `claude --plugin-dir D:\source\repos\UILibrary\plugins\uilibrary`.
