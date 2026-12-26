# UILibrary.Wpf

Made from the code by `tools/ApiDocs`; do not edit. [All documentation](../README.md)

| Type | About |
|---|---|
| [`TextExtension`](#textextension) | A built-in text in XAML: `{ui:Text Search}`, or `{ui:Text 'Next page'}`. |
| [`UiTexts`](#uitexts) | The texts that the controls bring along, such as those on their buttons and in their tooltips. |

## TextExtension

`sealed class TextExtension : MarkupExtension`

A built-in text in XAML: `{ui:Text Search}`, or `{ui:Text 'Next page'}`.

| Constructor | About |
|---|---|
| `TextExtension(string text)` | A built-in text in XAML: `{ui:Text Search}`, or `{ui:Text 'Next page'}`. |

| Property | Type | About |
|---|---|---|
| `Text` | `string` |  |


## UiTexts

`static class UiTexts`

The texts that the controls bring along, such as those on their buttons and in their tooltips. They are in English until the app gives others. The English text is the key: `UiTexts.Use(new Dictionary<string, string> { ["Search"] = "Suchen" })`.

Do this before the first window opens, best in the constructor of the app. What is on the screen already stays as it is.

| Property | Type | About |
|---|---|---|
| `Translate` (static) | `Func<string, string?>?` | Gives the text for an English one, or null when it has none. It can be called from any thread. |

| Method | About |
|---|---|
| `string Fill(FormattableString text)` (static) | The same for a text with its values in it: `UiTexts.Fill($"{at} of {count}")` has the key `{0} of {1}`. |
| `string Format(string text, params object?[] values)` (static) | The same for a text with places for values, such as `{0} of {1}`. Numbers are written the way of the current culture. |
| `string Get(string text)` (static) | The text that the user sees for an English one. |
| `void Use(IReadOnlyDictionary<string, string> texts)` (static) | Takes the texts from a table, with the English text as the key. One that is not in it stays English. |

