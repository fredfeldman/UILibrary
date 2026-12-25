# UILibrary.Wpf.CodeEditing

Made from the code by `tools/ApiDocs`; do not edit. [All documentation](../README.md)

| Type | About |
|---|---|
| [`CodeFolding`](#codefolding) | Where a language has blocks that the user can close. |
| [`CodeKind`](#codekind) | What a part of the text is. |
| [`CodeLanguage`](#codelanguage) | What the editor knows of a language: its words, comments and texts, and where it folds. |
| [`CodeMark`](#codemark) | A place in the text with something to say about it, such as an error of a compiler. |
| [`CodePattern`](#codepattern) | A regular expression for parts that are neither words nor spans. |
| [`CodeSpan`](#codespan) | A comment, a text, or another part that goes from one sign to another. |
| [`CodeSuggestingEventArgs`](#codesuggestingeventargs) | Asks for suggestions at the caret. |
| [`CodeSuggestion`](#codesuggestion) | A line in the list that opens while the user types. |
| [`UiCodeEditor`](#uicodeeditor) | Editor for code and other long texts: colors for a `UiCodeEditor.LanguageName`, line numbers, folding, search and replace, marks for errors, and suggestions while typing. |

## CodeFolding

`enum CodeFolding`

Where a language has blocks that the user can close.

| Value | About |
|---|---|
| `None` |  |
| `Brackets` | From `{` to `}`, and from `[` to `]`. |
| `Words` | Between the words in `CodeLanguage.Blocks`. |
| `Indents` | Lines that stand further in than the one above them, when that ends in a colon. |


## CodeKind

`enum CodeKind`

What a part of the text is. Each has a color in the themes, such as `Ui.Brush.Code.Keyword`.

| Value | About |
|---|---|
| `Text` |  |
| `Keyword` |  |
| `Type` |  |
| `Number` |  |
| `String` |  |
| `Comment` |  |
| `Address` |  |


## CodeLanguage

`class CodeLanguage`

What the editor knows of a language: its words, comments and texts, and where it folds. Make one for a language of your own and give it to `CodeLanguage.Register`.

| Constructor | About |
|---|---|
| `CodeLanguage(string name, params string[] extensions)` | `extensions`: The endings of its files, such as `.nc`. |

| Property | Type | About |
|---|---|---|
| `All` (static) | `IReadOnlyList<CodeLanguage>` | All languages, by name. |
| `Blocks` | `IReadOnlyList<(string, string)>` | For `CodeFolding.Words`: the word that starts a block, and the one that ends it. They are keywords too. |
| `Extensions` | `IReadOnlyList<string>` |  |
| `Folding` | `CodeFolding` |  |
| `IgnoreCase` | `bool` | Large and small letters are the same. |
| `Keywords` | `string` | Words of the language, with blanks between them. |
| `LineComment` | `string?` | What makes a line a comment, for Ctrl+/. Null when there is no such thing. |
| `Name` | `string` |  |
| `Patterns` | `IReadOnlyList<CodePattern>` | They go before spans and words. |
| `Spans` | `IReadOnlyList<CodeSpan>` |  |
| `Types` | `string` | Its own data types, with blanks between them. |
| `WordSigns` | `string` | Signs that are part of words, besides letters, digits and `_`. |

| Method | About |
|---|---|
| `CodeLanguage? Find(string? name)` (static) | By name, or by the name or ending of a file, such as `.cs`. Null when there is none. |
| `void Register(CodeLanguage language)` (static) | Adds a language for all editors. It takes the place of one with the same name. Do this before an editor uses it. |


## CodeMark

`sealed record CodeMark`

A place in the text with something to say about it, such as an error of a compiler.

| Constructor | About |
|---|---|
| `CodeMark(int Line, int Column, int Length, string Message, Tone Tone = Danger)` | A place in the text with something to say about it, such as an error of a compiler. |

| Property | Type | About |
|---|---|---|
| `Column` | `int` | From 1. |
| `Length` | `int` | How many characters. Zero takes the word at the place, or the line. |
| `Line` | `int` | From 1. |
| `Message` | `string` |  |
| `Tone` | `Tone` |  |


## CodePattern

`sealed record CodePattern`

A regular expression for parts that are neither words nor spans.

| Constructor | About |
|---|---|
| `CodePattern(string Pattern, CodeKind Kind, string? FirstSigns = null)` | A regular expression for parts that are neither words nor spans. |

| Property | Type | About |
|---|---|---|
| `FirstSigns` | `string?` | With what letters it can start. This makes it fast. Null for any. |
| `Kind` | `CodeKind` |  |
| `Pattern` | `string` |  |


## CodeSpan

`sealed record CodeSpan`

A comment, a text, or another part that goes from one sign to another.

| Constructor | About |
|---|---|
| `CodeSpan(string Start, string? End, CodeKind Kind)` | A comment, a text, or another part that goes from one sign to another. |

| Property | Type | About |
|---|---|---|
| `DoublesEnd` | `bool` | Two ends right after each other do not end it. |
| `End` | `string?` | Null when it goes to the end of the line. |
| `Escape` | `Char?` | The sign before one that does not end the span, such as a backslash. |
| `IsMultiline` | `bool` | It can go over several lines. Any other span ends with its line. |
| `Kind` | `CodeKind` |  |
| `Start` | `string` |  |


## CodeSuggestingEventArgs

`sealed class CodeSuggestingEventArgs : EventArgs`

Asks for suggestions at the caret. Add them to `CodeSuggestingEventArgs.Suggestions`; the editor filters them by the letters typed.

| Property | Type | About |
|---|---|---|
| `Before` | `string` | The line in front of the word. It ends in a point after a name, such as `motor.` |
| `IsRequested` | `bool` | The user pressed Ctrl+Space. |
| `Offset` | `int` | Where the word starts in the text. |
| `Suggestions` | `IList<CodeSuggestion>` | Already has those of `UiCodeEditor.Suggestions`, except after a point. |
| `Word` | `string` | The letters before the caret. |


## CodeSuggestion

`sealed record CodeSuggestion`

A line in the list that opens while the user types.

| Constructor | About |
|---|---|
| `CodeSuggestion(string Text, string? Description = null)` | A line in the list that opens while the user types. |

| Property | Type | About |
|---|---|---|
| `Description` | `string?` | Shown at the right. |
| `Text` | `string` | What goes into the text. |


## UiCodeEditor

`class UiCodeEditor : Control`

Editor for code and other long texts: colors for a `UiCodeEditor.LanguageName`, line numbers, folding, search and replace, marks for errors, and suggestions while typing. It draws only the lines that are on the screen, so it stays quick with long texts.

| Property | Type | About |
|---|---|---|
| `CanRedo` | `bool` |  |
| `CanUndo` | `bool` |  |
| `CaretOffset` | `int` | Where the caret is, counted in letters from the start of the text. The end of a line counts as one or two. |
| `CloseSearchCommand` (static) | `RoutedCommand` |  |
| `Column` | `int` | Default: `1`. |
| `FindNextCommand` (static) | `RoutedCommand` |  |
| `FindPreviousCommand` (static) | `RoutedCommand` |  |
| `IndentSize` | `int` | From 1 to 16. Default: `4`. |
| `IsModified` | `bool` | The text is not as it was when it was set. Set it to false after saving. |
| `IsReadOnly` | `bool` |  |
| `IsReplaceOpen` | `bool` |  |
| `IsSearchOpen` | `bool` |  |
| `LanguageName` | `string?` | The name of one of `CodeLanguage.All`, or the ending of a file, such as `.cs`. Any other name gives plain text. |
| `Line` | `int` | Where the caret is, from 1. Default: `1`. |
| `LineCount` | `int` |  |
| `Marks` | `IEnumerable<CodeMark>?` | Places with a wavy line and a message, such as errors. |
| `MatchCase` | `bool` |  |
| `NextMarkCommand` (static) | `RoutedCommand` |  |
| `PreviousMarkCommand` (static) | `RoutedCommand` |  |
| `ReplaceAllCommand` (static) | `RoutedCommand` |  |
| `ReplaceCommand` (static) | `RoutedCommand` |  |
| `ReplaceText` | `string` | With `UiCodeEditor.UsePattern`, `$1` is what the first brackets of the pattern found. |
| `SearchStatus` | `string` | Such as "3 of 17". |
| `SearchText` | `string` |  |
| `SelectedText` | `string` | Setting it puts the text in the place of the selection, or at the caret. This also works in an editor that is read-only for the user. |
| `SelectionLength` | `int` | With a block of columns selected, from its first to its last corner. |
| `SelectionStart` | `int` |  |
| `ShowBlanks` | `bool` | Shows blanks and tabs as signs. |
| `ShowFolding` | `bool` | Lets the user close blocks, in languages where the editor knows them. Default: `True`. |
| `ShowLineNumbers` | `bool` | Default: `True`. |
| `Suggestions` | `IEnumerable<CodeSuggestion>?` | What the list offers everywhere. For what depends on the place, handle `UiCodeEditor.Suggesting`. |
| `Text` | `string` | All of the text. Setting it starts over: the caret goes to the start, and there is nothing to undo. |
| `Title` | `string?` | Heading in print, such as the name of the file. |
| `ToggleCommentCommand` (static) | `RoutedCommand` |  |
| `UsePattern` | `bool` | The search text is a regular expression. |
| `UsesTabs` | `bool` | The Tab key writes a tab instead of blanks. |
| `WholeWord` | `bool` |  |
| `WrapLines` | `bool` |  |

| Method | About |
|---|---|
| `void CloseSearch()` |  |
| `void Copy()` |  |
| `void Cut()` |  |
| `void FindNext()` | Goes to the next place that has the text, and from the last to the first. |
| `void FindPrevious()` |  |
| `void FoldAll(bool isFolded)` | Closes all blocks, or opens them. |
| `void GoTo(int line, int column = 1)` | Goes to a place in the text and shows it. |
| `void GoToMark(bool forward)` | Goes to the next place in `UiCodeEditor.Marks`, and from the last to the first. |
| `void OpenSearch(bool replace = false)` | Opens the search with the selected text, if that is within one line. |
| `void Paste()` |  |
| `void Redo()` |  |
| `int ReplaceAll()` | Replaces all places in one step of undo, and says how many there were. |
| `void ReplaceNext()` | Replaces the place that is selected, and goes to the next one. When none is selected it only goes there. |
| `void Select(int start, int length)` | Selects a part of the text and shows it. |
| `void SelectAll()` |  |
| `void ToggleComment()` | Makes the selected lines comments, or code again when all of them are comments. Only in a language with comments for one line. |
| `void Undo()` |  |

| Event | About |
|---|---|
| `Suggesting` | The list is about to open. |

