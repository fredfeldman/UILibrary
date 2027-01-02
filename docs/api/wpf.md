# UILibrary.Wpf

Made from the code by `tools/ApiDocs`; do not edit. [All documentation](../README.md)

| Type | About |
|---|---|
| [`FoundTexts`](#foundtexts) | What `TextScanner.Find` found. |
| [`TextExtension`](#textextension) | A built-in text in XAML: `{ui:Text Search}`, or `{ui:Text 'Next page'}`. |
| [`TextProblem`](#textproblem) | Something wrong with a translation, which the user would see. |
| [`TextScanner`](#textscanner) | Finds the texts for a translation in the source code of an app: `{ui:Text 'Next page'}` in XAML, and `UiTexts.Get`, `Format` and `Fill` in C#. |
| [`TextTable`](#texttable) | The texts of one language, with the English one as the key. |
| [`TextUpdate`](#textupdate) | What `TextTable.UpdateFolder` did with one file. |
| [`UiTexts`](#uitexts) | The texts that the controls bring along, such as those on their buttons and in their tooltips. |
| [`UnclearText`](#uncleartext) | A call whose text is only known while the app runs, such as `UiTexts.Get(name)`. |

## FoundTexts

`sealed record FoundTexts`

What `TextScanner.Find` found.

| Constructor | About |
|---|---|
| `FoundTexts(IReadOnlyList<string> Texts, IReadOnlyList<UnclearText> Unclear)` | What `TextScanner.Find` found. |

| Property | Type | About |
|---|---|---|
| `Texts` | `IReadOnlyList<string>` | Sorted, each once. |
| `Unclear` | `IReadOnlyList<UnclearText>` |  |


## TextExtension

`sealed class TextExtension : MarkupExtension`

A built-in text in XAML: `{ui:Text Search}`, or `{ui:Text 'Next page'}`.

| Constructor | About |
|---|---|
| `TextExtension(string text)` | A built-in text in XAML: `{ui:Text Search}`, or `{ui:Text 'Next page'}`. |

| Property | Type | About |
|---|---|---|
| `Text` | `string` |  |


## TextProblem

`sealed record TextProblem`

Something wrong with a translation, which the user would see.

| Constructor | About |
|---|---|
| `TextProblem(string Text, string Translation, string Message)` | Something wrong with a translation, which the user would see. |

| Property | Type | About |
|---|---|---|
| `Message` | `string` |  |
| `Text` | `string` |  |
| `Translation` | `string` |  |


## TextScanner

`static class TextScanner`

Finds the texts for a translation in the source code of an app: `{ui:Text 'Next page'}` in XAML, and `UiTexts.Get`, `Format` and `Fill` in C#.

| Method | About |
|---|---|
| `FoundTexts Find(string folder)` (static) | Reads all .xaml and .cs files in a folder and those below it, except bin, obj and folders that start with a point. |


## TextTable

`sealed class TextTable`

The texts of one language, with the English one as the key. An empty translation is one that is missing. In a file it is JSON: `{ "Search": "Suchen" }`, sorted, so that two versions compare well.

| Constructor | About |
|---|---|
| `TextTable(string language)` | `language`: Such as `de` or `pt-BR`. |

| Property | Type | About |
|---|---|---|
| `IsModified` | `bool` | Whether something changed since it was loaded or saved. |
| `Item` | `string?` |  |
| `Language` | `string` |  |
| `Missing` | `IReadOnlyList<string>` | The texts without a translation. |
| `Path` | `string?` | The file it came from or was saved to. |
| `Texts` | `IReadOnlyDictionary<string, string>` |  |

| Method | About |
|---|---|
| `IReadOnlyList<TextProblem> Check()` | Looks for translations that do not work: places for values such as `{0}` that are missing or wrong. |
| `IReadOnlyList<TextUpdate> CheckFolder(string folder, IEnumerable<string> texts)` (static) | Tells what `TextTable.UpdateFolder` would do, and changes nothing. New texts count as missing. |
| `TextTable Load(string path)` (static) | Reads a file. The language is its name. |
| `string? ProblemOf(string text, string translation)` (static) | What is wrong with one translation, or null. An empty one is not wrong. |
| `void Save(string? path = null)` | Writes the file. A file that was there stays whole when something goes wrong. |
| `IReadOnlyList<TextUpdate> UpdateFolder(string folder, IEnumerable<string> texts, IEnumerable<string>? languages = null, bool removeUnused = false)` (static) | Brings the files of a folder up to date with an app: adds new texts with an empty translation, and makes files for new languages. Translations stay. The texts of the library are added for a language that it does not have itself, see `UiTexts.BuiltInLanguages`. |


## TextUpdate

`sealed record TextUpdate`

What `TextTable.UpdateFolder` did with one file.

| Constructor | About |
|---|---|
| `TextUpdate(string Path, string Language, IReadOnlyList<string> Added, IReadOnlyList<string> Unused, int Missing, IReadOnlyList<TextProblem> Problems)` | What `TextTable.UpdateFolder` did with one file. |

| Property | Type | About |
|---|---|---|
| `Added` | `IReadOnlyList<string>` | The new texts, which have no translation yet. |
| `Language` | `string` |  |
| `Missing` | `int` | How many texts have no translation. |
| `Path` | `string` |  |
| `Problems` | `IReadOnlyList<TextProblem>` |  |
| `Unused` | `IReadOnlyList<string>` | Those that are not in the app any more. |


## UiTexts

`static class UiTexts`

The texts that the controls bring along, such as those on their buttons and in their tooltips. They are in English until the app gives others. The English text is the key: `UiTexts.Use(new Dictionary<string, string> { ["Search"] = "Suchen" })`.

Do this before the first window opens, best in the constructor of the app. What is on the screen already stays as it is.

| Property | Type | About |
|---|---|---|
| `BuiltIn` (static) | `IReadOnlyList<string>` | All texts of the library itself, for a translation. |
| `BuiltInLanguages` (static) | `IReadOnlyList<CultureInfo>` | The languages that the library has its own texts in, besides English. |
| `ChoiceFile` (static) | `string` | Where `UiTexts.ChosenLanguage` is stored. By default in the local data of the user, in a folder with the name of the app. |
| `ChosenLanguage` (static) | `string?` | The language that the user chose, stored for the next start of the app. Null is the one that Windows shows. Setting it does not change the texts that are there: `UiTexts.Load` reads it. |
| `Language` (static) | `string` | The language that `UiTexts.Load` took, such as `de`. `en` before that, and when there is no file for the language. |
| `LoadProblem` (static) | `string?` | Why `UiTexts.Load` could not read a file. The app goes on with the texts that it has. |
| `RecordsMissing` (static) | `bool` | Remembers each text that has no translation when it is asked for, for `UiTexts.GetMissing`. It finds texts that are put together while the app runs, which `TextScanner` cannot. |
| `Translate` (static) | `Func<string, string?>?` | Gives the text for an English one, or null when it has none. It can be called from any thread. |

| Method | About |
|---|---|
| `string Fill(FormattableString text)` (static) | The same for a text with its values in it: `UiTexts.Fill($"{at} of {count}")` has the key `{0} of {1}`. |
| `IReadOnlyList<CultureInfo> FindLanguages(string folder)` (static) | The languages with a file in a folder, and English, in the order of their own names. |
| `string Format(string text, params object?[] values)` (static) | The same for a text with places for values, such as `{0} of {1}`. Numbers are written the way of the current culture. |
| `string Get(string text)` (static) | The text that the user sees for an English one. |
| `IReadOnlyList<string> GetMissing()` (static) | The texts without a translation that were asked for since `UiTexts.RecordsMissing` was turned on. |
| `IReadOnlyDictionary<string, string> GetTranslations(string? language = null)` (static) | The library's own texts in a language, with the English text as the key. Empty for English, and for a language that is not in `UiTexts.BuiltInLanguages`. `UiTexts.Load` takes them by itself. An app with its texts somewhere else uses this: `UiTexts.Use(UiTexts.GetTranslations("de"))`. |
| `string Load(string folder, string? language = null)` (static) | Takes the texts from the files of a folder, one for each language with its name, such as `de.json` or `pt-BR.json`. A text that is not in `de-AT.json` comes from `de.json`. The texts of the library itself that are not in the files come from `UiTexts.BuiltInLanguages`, when the app has a file for the language: an empty one, `{}`, is enough. Call it in the constructor of the app. A translation with a mistake is left out, see `TextTable.Check`. A missing or damaged file leaves the English texts, see `UiTexts.LoadProblem`. |
| `void Use(IReadOnlyDictionary<string, string> texts)` (static) | Takes the texts from a table, with the English text as the key. One that is not in it stays English. |


## UnclearText

`sealed record UnclearText`

A call whose text is only known while the app runs, such as `UiTexts.Get(name)`.

| Constructor | About |
|---|---|
| `UnclearText(string Path, int Line, string Code)` | A call whose text is only known while the app runs, such as `UiTexts.Get(name)`. |

| Property | Type | About |
|---|---|---|
| `Code` | `string` |  |
| `Line` | `int` | From 1. |
| `Path` | `string` |  |

