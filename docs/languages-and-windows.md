# Translate the texts, and remember windows

[All documentation](README.md)

## Translate the built-in texts

The controls bring texts of their own, such as the tooltips of their buttons, menus and messages. They are in English until the app gives others. The English text is the key:

```csharp
public partial class App : Application
{
    public App() => UiTexts.Use(new Dictionary<string, string>
    {
        ["Search"] = "Suchen",
        ["Next page"] = "Nächste Seite",
        ["{0} of {1}"] = "{0} von {1}",
        ["{0:N0} rows"] = "{0:N0} Zeilen",
    });
}
```

- Do it in the constructor of the app, before the first window. What was made before stays English, so a change of the language needs a new start of the app.
- [texts.txt](texts.txt) has all of the texts, one in each line. Some begin or end with a blank, which belongs to them.
- `{0}` and `{1}` are places for values. A translation can put them in another order. When it has a mistake there, the control shows the English text.
- A text without a translation stays English, so you can begin with a few. New versions can have other texts: compare the list after an update.

When your texts are in resource files, look them up yourself. Null leaves the English one:

```csharp
UiTexts.Translate = text => Strings.ResourceManager.GetString(text);
```

You can use the same texts in your own windows, with `{ui:Text Search}` in XAML and `UiTexts.Get("Search")` in code.

These stay English: names and notes of devices, the lists, checks and reports of a [project](projects.md) and what they cite from standards, names of themes, errors of a [data connection](live-data.md), and exceptions for programmers.
Numbers and dates follow the culture of the thread, and in XAML the `Language` of the element.

## Remember where a window was

```xml
<ui:UiWindow xmlns:ui="urn:uilibrary:wpf" ui:WindowMemory.Name="Main" Title="Pump panel" Width="1200" Height="800" />
```

The window opens where the user left it: its place, its size, and whether it filled the screen. It works for any `Window`.

- `Width`, `Height` and `WindowStartupLocation` count for the first time.
- When its screen is not there any more, the window goes to one that is.
- A window that the user cannot resize keeps only its place.
- Give each kind of window another name. The places are in small files in `%LocalAppData%`, in a folder with the name of the app. `WindowMemory.Folder` sets another one, before the first window.
- To store the place with your own settings, use `WindowMemory.GetPlace` when the window closes and `SetPlace` in its `SourceInitialized` event, without a name.

The panes inside a window have [layouts](docking.md) of their own.
