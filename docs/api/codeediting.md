# UILibrary.Wpf.CodeEditing

Made from the code by `tools/ApiDocs`; do not edit. [All documentation](../README.md)

| Type | About |
|---|---|
| [`CodeCase`](#codecase) | How the words of a language are written, in one where large and small letters are the same. |
| [`CodeCheckList`](#codechecklist) | A list of checks, for XAML. |
| [`CodeDefinitionEventArgs`](#codedefinitioneventargs) | Asks where a word comes from. |
| [`CodeFolding`](#codefolding) | Where a language has blocks that the user can close. |
| [`CodeFormatCheck`](#codeformatcheck) | Checks how the code looks: indents by block, tabs and blanks, blanks at the end of lines, empty lines, and more when it is asked for. |
| [`CodeInfoEventArgs`](#codeinfoeventargs) | Asks what there is to say about a word. |
| [`CodeKind`](#codekind) | What a part of the text is. |
| [`CodeLanguage`](#codelanguage) | What the editor knows of a language: its words, comments and texts, and where it folds. |
| [`CodeMark`](#codemark) | A place in the text with something to say about it, such as an error of a compiler. |
| [`CodePart`](#codepart) | A part of a line that has a color, such as a word of the language or a comment. |
| [`CodePattern`](#codepattern) | A regular expression for parts that are neither words nor spans. |
| [`CodeSource`](#codesource) | A text as a check sees it. |
| [`CodeSpan`](#codespan) | A comment, a text, or another part that goes from one sign to another. |
| [`CodeSuggestingEventArgs`](#codesuggestingeventargs) | Asks for suggestions at the caret. |
| [`CodeSuggestion`](#codesuggestion) | A line in the list that opens while the user types. |
| [`CodeSyntaxCheck`](#codesyntaxcheck) | Checks how the code is built: brackets, blocks, comments and texts that do not end, and ends without a start. |
| [`ICodeCheck`](#icodecheck) | Looks for problems in a text, and gives a mark for each. |
| [`UiCodeEditor`](#uicodeeditor) | Editor for code and other long texts: colors for a `UiCodeEditor.LanguageName`, line numbers, folding, search and replace, marks for errors, and suggestions while typing. |

## CodeCase

`enum CodeCase`

How the words of a language are written, in one where large and small letters are the same.

| Value | About |
|---|---|
| `Any` |  |
| `Upper` |  |
| `Lower` |  |


## CodeCheckList

`sealed class CodeCheckList : Collection<ICodeCheck>`

A list of checks, for XAML.


## CodeDefinitionEventArgs

`sealed class CodeDefinitionEventArgs : EventArgs`

Asks where a word comes from.

| Property | Type | About |
|---|---|---|
| `Before` | `string` | The line in front of the word. It ends in a point after a name, such as `motor.` |
| `Column` | `int` | From 1. |
| `Handled` | `bool` | Set it when the app has shown the definition itself, such as in another file. |
| `Line` | `int` | Set it to the line with the definition, from 1, and the editor goes there. 0 when it is not in this text. |
| `Offset` | `int` | Where the word starts in the text. |
| `Word` | `string` |  |


## CodeFolding

`enum CodeFolding`

Where a language has blocks that the user can close.

| Value | About |
|---|---|
| `None` |  |
| `Brackets` | From `{` to `}`, and from `[` to `]`. |
| `Words` | Between the words in `CodeLanguage.Blocks`. |
| `Indents` | Lines that stand further in than the one above them, when that ends in a colon. |


## CodeFormatCheck

`sealed class CodeFormatCheck`

Checks how the code looks: indents by block, tabs and blanks, blanks at the end of lines, empty lines, and more when it is asked for. `CodeFormatCheck.Format` puts it right, and so does Alt+Shift+F in the editor.

| Property | Type | About |
|---|---|---|
| `ChecksIndent` | `bool` | Whether lines have to stand as far in as their blocks say. Not in a text with blocks that do not end, nor in languages without blocks or where the indent has a meaning. |
| `ChecksLineEnds` | `bool` |  |
| `KeywordCase` | `CodeCase` |  |
| `MaxEmptyLines` | `int` | How many empty lines can follow each other. 0 for any number. |
| `MaxLineLength` | `int` | The longest line, in letters. 0 for any length. `CodeFormatCheck.Format` does not break lines. |
| `Tone` | `Tone` | The color of the marks. |

| Method | About |
|---|---|
| `IEnumerable<CodeMark> Check(CodeSource source)` |  |
| `string Format(CodeSource source)` | The text as it should look. |


## CodeInfoEventArgs

`sealed class CodeInfoEventArgs : EventArgs`

Asks what there is to say about a word.

| Property | Type | About |
|---|---|---|
| `Before` | `string` | The line in front of the word. It ends in a point after a name, such as `motor.` |
| `Info` | `object?` | A text, or an element or other object for the tooltip. Null when there is nothing to say. |
| `Offset` | `int` | Where the word starts in the text. |
| `Word` | `string` |  |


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
| `FlatBlocks` | `string` | Words of `CodeLanguage.Blocks` whose content does not stand further in, with blanks between them. |
| `Folding` | `CodeFolding` |  |
| `IgnoreCase` | `bool` | Large and small letters are the same. |
| `Keywords` | `string` | Words of the language, with blanks between them. |
| `LineComment` | `string?` | What makes a line a comment, for Ctrl+/. Null when there is no such thing. |
| `MiddleWords` | `string` | Words between the start and the end of a block that stand as far out as these, such as `ELSE`, with blanks between them. For `CodeFolding.Words`. |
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


## CodePart

`record struct CodePart`

A part of a line that has a color, such as a word of the language or a comment.

| Constructor | About |
|---|---|
| `CodePart(int Column, int Length, CodeKind Kind)` | A part of a line that has a color, such as a word of the language or a comment. |

| Property | Type | About |
|---|---|---|
| `Column` | `int` | From 1. |
| `Kind` | `CodeKind` |  |
| `Length` | `int` |  |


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


## CodeSource

`sealed class CodeSource`

A text as a check sees it. It does not change while the user goes on typing. Use it from one thread at a time.

| Constructor | About |
|---|---|
| `CodeSource(string text, string? languageName = null, int indentSize = 4, bool usesTabs = false)` | `languageName`: As in `UiCodeEditor.LanguageName`. |

| Property | Type | About |
|---|---|---|
| `IndentSize` | `int` |  |
| `Language` | `CodeLanguage?` | Null for plain text. |
| `LineCount` | `int` |  |
| `Text` | `string` |  |
| `UsesTabs` | `bool` |  |

| Method | About |
|---|---|
| `string GetLine(int line)` |  |
| `IReadOnlyList<CodePart> GetParts(int line)` | The words of the language, comments, texts and so on in a line. What is not in the list is plain. |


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
| `IsNested` | `bool` | It can have others of its kind in it, and ends when all of them have. For one that is multiline. |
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


## CodeSyntaxCheck

`sealed class CodeSyntaxCheck`

Checks how the code is built: brackets, blocks, comments and texts that do not end, and ends without a start. Json and XML are read as a whole. It is no compiler and knows nothing about names and types.

| Method | About |
|---|---|
| `IEnumerable<CodeMark> Check(CodeSource source)` |  |


## ICodeCheck

`interface ICodeCheck`

Looks for problems in a text, and gives a mark for each. The editor runs its `UiCodeEditor.Checks` on another thread a moment after the last change, so a check must not touch controls. It can also be used without an editor.

| Method | About |
|---|---|
| `IEnumerable<CodeMark> Check(CodeSource source)` |  |


## UiCodeEditor

`class UiCodeEditor : Control`

Editor for code and other long texts: colors for a `UiCodeEditor.LanguageName`, line numbers, folding, search and replace, marks for errors, and suggestions while typing. It draws only the lines that are on the screen, so it stays quick with long texts.

| Property | Type | About |
|---|---|---|
| `AutoIndent` | `bool` | A new line after the start of a block stands further in, and the end of a block goes to where the block starts. Without it, a new line stands like the one above it. Default: `True`. |
| `CanRedo` | `bool` |  |
| `CanUndo` | `bool` |  |
| `CaretOffset` | `int` | Where the caret is, counted in letters from the start of the text. The end of a line counts as one or two. |
| `Checks` | `IEnumerable<ICodeCheck>?` | Run a moment after each change, and mark what they find. See `CodeSyntaxCheck` and `CodeFormatCheck`. |
| `CloseSearchCommand` (static) | `RoutedCommand` |  |
| `Column` | `int` | Default: `1`. |
| `FindNextCommand` (static) | `RoutedCommand` |  |
| `FindPreviousCommand` (static) | `RoutedCommand` |  |
| `FormatCodeCommand` (static) | `RoutedCommand` |  |
| `GoBackCommand` (static) | `RoutedCommand` |  |
| `GoForwardCommand` (static) | `RoutedCommand` |  |
| `GoToDefinitionCommand` (static) | `RoutedCommand` |  |
| `GoToPairCommand` (static) | `RoutedCommand` | Goes from a bracket or the start of a block to the other end, and back. |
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
| `Problems` | `IReadOnlyList<CodeMark>` | What the `UiCodeEditor.Checks` found last, from the first line to the last. |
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
| `ShowInfoCommand` (static) | `RoutedCommand` | Shows what the mouse would show at the caret. |
| `ShowLineNumbers` | `bool` | Default: `True`. |
| `ShowPairs` | `bool` | Marks the bracket at the caret and the one that belongs to it, and the same for the words of a block. Default: `True`. |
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
| `IReadOnlyList<CodeMark> Check()` | Runs the `UiCodeEditor.Checks` now, such as before the text is saved, and gives what they found. |
| `void CloseSearch()` |  |
| `void Copy()` |  |
| `void Cut()` |  |
| `void FindNext()` | Goes to the next place that has the text, and from the last to the first. |
| `void FindPrevious()` |  |
| `void FoldAll(bool isFolded)` | Closes all blocks, or opens them. |
| `bool FormatCode()` | Puts indents, line ends and more right, in one step of undo. It goes by the `CodeFormatCheck` in `UiCodeEditor.Checks`, or by a new one. False when there was nothing to do. |
| `void GoBack()` | Goes back to where the caret was before it went to a definition. |
| `void GoForward()` |  |
| `void GoTo(int line, int column = 1)` | Goes to a place in the text and shows it. |
| `bool GoToDefinition()` | Asks the app where the word at the caret comes from, and goes there. False when the app does not know. |
| `void GoToMark(bool forward)` | Goes to the next place in `UiCodeEditor.Marks`, and from the last to the first. |
| `void OpenSearch(bool replace = false)` | Opens the search with the selected text, if that is within one line. |
| `void Paste()` |  |
| `void Redo()` |  |
| `int ReplaceAll()` | Replaces all places in one step of undo, and says how many there were. |
| `void ReplaceNext()` | Replaces the place that is selected, and goes to the next one. When none is selected it only goes there. |
| `void Select(int start, int length)` | Selects a part of the text and shows it. |
| `void SelectAll()` |  |
| `void ShowInfo()` | Shows the message of a mark and what the app knows of the word at the caret. |
| `void ToggleComment()` | Makes the selected lines comments, or code again when all of them are comments. Only in a language with comments for one line. |
| `void Undo()` |  |

| Event | About |
|---|---|
| `DefinitionRequested` | The user wants to see where a word comes from: F12, or a click with Ctrl. Without a handler the editor does not offer it. |
| `InfoRequested` | The mouse rests on a word, or the user pressed Ctrl+I. Set `CodeInfoEventArgs.Info` to say something about it. |
| `Suggesting` | The list is about to open. |

