# Translate the texts, and remember windows

[All documentation](README.md)

## Translate the texts of an app

The controls bring texts of their own, such as the tooltips of their buttons, menus and messages. They are in English, Danish, French, German and Spanish, and you can add [other languages](#languages-of-the-library). Your own texts use the same way. The English text is the key, so
there are no names to invent:

```xml
<Button xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:ui="urn:uilibrary:wpf" Content="{ui:Text 'Start the pump'}" />
```

```csharp
Title = UiTexts.Get("Pump panel");
Status = UiTexts.Format("{0:N0} of {1:N0} pumps run", running, all);
Status = UiTexts.Fill($"{running:N0} of {all:N0} pumps run"); // the same
```

Each language has a file with its name, such as `Texts/de.json`, `Texts/fr.json` or `Texts/pt-BR.json`:

```text
{
  "Search": "Suchen",
  "Start the pump": "Pumpe starten",
  "{0:N0} of {1:N0} pumps run": "{0:N0} von {1:N0} Pumpen laufen"
}
```

Put the files next to the program, with this line in the project file of the app:

```text
<Content Include="Texts\*.json" CopyToOutputDirectory="PreserveNewest" />
```

And load them in the constructor of the app, before the first window:

```csharp
public partial class App : Application
{
    public App() => UiTexts.Load("Texts");
}
```

- `Load` takes the language that the user chose, or else the one of Windows. A text that is not in `de-AT.json` comes from `de.json`, then from the [translations of the library](#languages-of-the-library), and one
  that is not there either stays English.
- What was made before stays as it is, so a change of the language needs a new start of the app.
- `{0}` and `{1}` are places for values. A translation can put them in another order. One with a mistake there is left out, and the English text is shown.
- A damaged file does not stop the app. `UiTexts.LoadProblem` says what is wrong with it.

## Languages of the library

The library has all its own texts in Danish (`da`), French (`fr`), German (`de`) and Spanish (`es`). `UiTexts.BuiltInLanguages` lists them. With `Load` there is nothing to do:

- A language is used when your app has a file for it. So no window is half in another language. When your app has no texts of its own, a file with only `{}` is enough.
- Your file goes first. To say something in another way, put the English text of the library and your translation into it.
- For another language, such as Swedish, put the texts of the library into your file too. The tool [below](#keep-the-files-up-to-date) adds them.

The translations were written together with the library, and not checked by a translator for each trade. Have someone who speaks the language look at the technical words that your app shows.

## Let the user choose the language

```xml
<ui:UiLanguageField xmlns:ui="urn:uilibrary:wpf" Folder="Texts" Width="280" />
```

The field lists the languages that have a file, by their own names. It stores the choice for the next start, and says so below. `NeedsRestart` and the event `LanguageChosen` help when you want to offer a button
that starts the app again. With a field of your own, set `UiTexts.ChosenLanguage`. The choice is in a small file in `%LocalAppData%`, in a folder with the name of the app. `UiTexts.ChoiceFile` sets another place.

## Keep the files up to date

You do not write the English texts into the files yourself. This tool in the source code of the library reads the source code of your app, and adds what is new to each file with an empty translation. It adds the texts
of the library too, in a language that the library does not have. Translations stay:

```text
dotnet run --project tools/Texts -- update C:\work\MyApp C:\work\MyApp\Texts de fr
```

- It needs the languages only the first time, to make their files.
- It tells which texts have no translation or a mistake, and which are not used any more. `--remove-unused` takes those out.
- It also tells where a text is only known while the app runs, such as in `UiTexts.Get(name)`. Add those yourself. `UiTexts.RecordsMissing` finds them: turn it on, use the app, and look at `UiTexts.GetMissing()`.
- `check` in place of `update` writes nothing, and ends with code 1 when something is missing or wrong.

With the package you do not have the tool. A test of your app can do the same, and also fail when a translation is missing:

```csharp
[Fact]
public void TheTranslationsAreComplete()
{
    var texts = TextScanner.Find(@"..\..\..\..\MyApp").Texts;
    foreach (var file in TextTable.UpdateFolder(@"..\..\..\..\MyApp\Texts", texts, ["de", "fr"]))
    {
        Assert.Empty(file.Problems);
        Assert.Equal(0, file.Missing);
    }
}
```

`TextTable.CheckFolder` does it without writing.

## Edit the translations

![A table with English texts, their translations, and whether each is translated, in the library, missing or has a mistake](images/translations.png)

```xml
<ui:UiTranslationEditor xmlns:ui="urn:uilibrary:wpf" Title="Translations" />
```

```csharp
Editor.Texts = TextScanner.Find(@"C:\work\MyApp").Texts;
Editor.Folder = @"C:\work\MyApp\Texts";
```

- The texts of your app come first, then those of the library. **Only open ones** leaves those that are missing or have a mistake.
- **In the library** is a text that the library has in this language. The note shows its translation. Write another one to replace it in your app.
- **Save**, or Ctrl+S, writes all languages that were changed.
- For a translator without the app, use the buttons for export and import. They make an Excel or CSV file and read it again. The rows are found by the English text, so their order does not matter, and an empty
  translation changes nothing.
- `AddLanguage("sv")` starts a new language.
- It is a [table](table.md), so search, filters, paste and undo work.

Show it to those who translate, for example in a window for developers. An app that users have installed often cannot write to its own folder.

## Texts from somewhere else

`UiTexts.Use` takes the texts from a dictionary. When yours are in resource files, look them up yourself. Null leaves the English one:

```csharp
UiTexts.Translate = text => Strings.ResourceManager.GetString(text);
```

`UiTexts.GetTranslations` gives the texts of the library in one of its languages. This puts them behind your own:

```csharp
var library = UiTexts.GetTranslations("de");
UiTexts.Translate = text => Strings.ResourceManager.GetString(text) ?? library.GetValueOrDefault(text);
```

`UiTexts.BuiltIn` and [texts.txt](texts.txt) have all texts of the library. Some begin or end with a blank, which belongs to them.

These stay English: names and notes of devices, the details that a new project legend begins with, the lists, checks and reports of a [project](projects.md) and what they cite from standards, names of themes, errors of a [data connection](live-data.md), and exceptions for programmers.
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
