# UILibrary.Wpf.Formulas

Made from the code by `tools/ApiDocs`; do not edit. [All documentation](../README.md)

| Type | About |
|---|---|
| [`Formula`](#formula) | A formula such as `IF(Load > 16, "C20", "C16")`, read once and worked out as often as needed. |
| [`FormulaException`](#formulaexception) | A mistake in a formula, in words for the user, with its place in the text. |
| [`FormulaFunction`](#formulafunction) | A function for formulas. |
| [`FormulaMarks`](#formulamarks) | Draws behind the text of a `UiFormulaField`: a line under the mistake, and the brackets at the caret. |
| [`FormulaName`](#formulaname) | A name that formulas can use, such as a property of a device. |
| [`FormulaResultKind`](#formularesultkind) | What a formula has to give. |
| [`FormulaSuggestion`](#formulasuggestion) | A line in the list of a `UiFormulaField`. |
| [`UiFormulaField`](#uiformulafield) | Text field for a `Formula`. |

## Formula

`sealed class Formula`

A formula such as `IF(Load > 16, "C20", "C16")`, read once and worked out as often as needed. It knows numbers, texts and true or false, and does nothing but calculate, so a formula of a stranger does no harm. It is written the same in every country: a point in numbers and a comma between arguments.

| Property | Type | About |
|---|---|---|
| `Names` | `IReadOnlyList<string>` | The names in it, each once. Large and small letters do not count. |
| `Text` | `string` | As it was written. |

| Method | About |
|---|---|
| `object? Evaluate(Func<string, object?> value)` | Works it out. |
| `object? Evaluate(IReadOnlyDictionary<string, object?> values)` | Works it out with these values. A name that is not among them is a mistake. |
| `object? Evaluate()` | Works out a formula without names. |
| `Formula Parse(string text, IEnumerable<FormulaFunction>? functions = null)` (static) |  |
| `bool TryParse(string text, out Formula? formula, out FormulaException? error, IEnumerable<FormulaFunction>? functions = null)` (static) |  |
| `string Write(string name)` (static) | A name as it has to be written in a formula: in square brackets when it has spaces or other signs, or is also a word of the language. |


## FormulaException

`sealed class FormulaException : Exception`

A mistake in a formula, in words for the user, with its place in the text.

| Property | Type | About |
|---|---|---|
| `IsUnfinished` | `bool` | The formula only stops too early, as it does while somebody types it. |
| `Length` | `int` | Zero at the end of the text. |
| `Start` | `int` | Where the mistake is in the text. |


## FormulaFunction

`sealed class FormulaFunction`

A function for formulas. Those of an app work like the standard ones.

| Constructor | About |
|---|---|
| `FormulaFunction(string name, string arguments, string description, Func<IReadOnlyList<object?>, object?> run)` | `name`: Letters, digits and underscores, with a letter first. `arguments`: Their names, for the hint while typing. "..." at the end takes any number of the last one, and square brackets mean that it can be left out. `description`: One short sentence. `run`: Gets a double, a string or a bool for each argument. It is not called while one is unknown. For a mistake of the user throw an `ArgumentException` with a message. |

| Property | Type | About |
|---|---|---|
| `Arguments` | `string` |  |
| `Description` | `string` |  |
| `Name` | `string` |  |
| `Standard` (static) | `IReadOnlyList<FormulaFunction>` | The functions that every formula has. |


## FormulaMarks

`class FormulaMarks : FrameworkElement`

Draws behind the text of a `UiFormulaField`: a line under the mistake, and the brackets at the caret. Part of its template.

| Property | Type | About |
|---|---|---|
| `BracketBrush` | `Brush?` |  |
| `MistakeBrush` | `Brush?` |  |


## FormulaName

`class FormulaName`

A name that formulas can use, such as a property of a device.

| Constructor | About |
|---|---|
| `FormulaName(string name, object? value = null, string? description = null)` |  |

| Property | Type | About |
|---|---|---|
| `Description` | `string?` | For the list, such as "Load in A". |
| `Name` | `string` | Any text without a closing square bracket. With spaces or signs in it, formulas have it in brackets: `[Cable length]`. |
| `Value` | `object?` | A number, a text, true or false, or null while it is not known. |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## FormulaResultKind

`enum FormulaResultKind`

What a formula has to give.

| Value | About |
|---|---|
| `Any` |  |
| `Number` |  |
| `Text` |  |
| `TrueOrFalse` |  |


## FormulaSuggestion

`sealed class FormulaSuggestion`

A line in the list of a `UiFormulaField`.

| Property | Type | About |
|---|---|---|
| `Description` | `string?` |  |
| `Function` | `FormulaFunction?` | Null for a name. |
| `Label` | `string` | What the list shows. |
| `Name` | `string` |  |
| `Text` | `string` | What goes into the formula. |


## UiFormulaField

`class UiFormulaField : UiTextField`

Text field for a `Formula`. It suggests names and functions while the user types, shows the result at the right, and marks mistakes in the text. Tab or Enter takes the chosen line of the list, Escape closes it, Ctrl+Space opens it.

| Property | Type | About |
|---|---|---|
| `Formula` | `Formula?` | What the text means, or null while it has a mistake or is empty. |
| `Functions` | `IEnumerable<FormulaFunction>?` | Functions of the app, besides the standard ones. |
| `Hint` | `string?` | The function that the caret is in, or the chosen line, in words. |
| `IsDropDownOpen` | `bool` |  |
| `Mistake` | `FormulaException?` | What is wrong, also while the user is still typing. |
| `MistakeText` | `string?` | What the field says about it. It waits while the formula is only not finished yet. |
| `Names` | `IEnumerable<FormulaName>?` | The names that a formula may use, with their values. A change of a value works the formula out again. |
| `Result` | `object?` | A double, a string or a bool. Null with a mistake, or while a value is not known. |
| `ResultFormat` | `string?` | For a number, such as `N1`. |
| `ResultKind` | `FormulaResultKind` | Another kind of result is a mistake. Default: `Any`. |
| `ResultText` | `string?` | The result as the field shows it. |
| `ShowResult` | `bool` | Shows the result at the right of the field. Default: `True`. |
| `Suggestions` | `IReadOnlyList<FormulaSuggestion>` |  |
| `Unit` | `string?` | Stands after a number in the result. The formula does not know it. |

