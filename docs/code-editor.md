# Code editor

[All documentation](README.md)

![A program in Structured Text with a marked mistake, and a list of what was found](images/code-editor.png)

`UiCodeEditor` edits programs, scripts and other long texts: colors, line numbers, folding, search and replace, marks for errors, and suggestions while typing.
It is part of the library and needs no other package. It draws only the lines on the screen, so it stays quick with 100,000 lines.

## Add it to an app

```xml
<ui:UiCodeEditor xmlns:ui="urn:uilibrary:wpf" LanguageName="Structured Text" Text="{Binding Program}"
                 AutomationProperties.Name="Program" />
```

Give the editor a height, such as that of a grid row. In a `StackPanel` it grows with its text, and a long one gets slow.

- `Text` is all of the text. Your data gets it when the focus leaves, as with a `TextBox`. Setting it starts over: there is nothing left to undo.
- `IsModified` tells whether there is something to save. Set it to false after saving.
- `LanguageName` is a name from `CodeLanguage.All`, or the name or ending of a file, such as `.cs`. Any other name gives plain text. `Language` is something else: every WPF element has it, for the culture.
- `IsReadOnly`, `ShowLineNumbers`, `ShowFolding`, `WrapLines`, `IndentSize`, `UsesTabs` and `ShowBlanks` are what their names say.
- `Line` and `Column` tell where the caret is, for a status bar. `GoTo(line, column)` moves it.
- `CaretOffset`, `SelectionStart`, `SelectionLength`, `SelectedText`, `Select`, `Undo`, `Redo`, `Cut`, `Copy` and `Paste` work as in a `TextBox`. Setting `SelectedText` writes at the caret, and the user can undo it.

## Languages

The editor knows Structured Text of IEC 61131-3, C#, C++, Java, JavaScript with TypeScript, Json, XML, HTML, CSS, PowerShell, Python, SQL, Visual Basic, INI and Markdown. All of them use the same few [colors of the theme](themes.md#colors-for-code).

Blocks fold in all of them but SQL, Visual Basic, INI and Markdown. `FoldAll` closes or opens all blocks.

For a language of your own, tell the editor its words and signs once, before the first editor uses it:

```csharp
CodeLanguage.Register(new CodeLanguage("G-code", ".nc")
{
    IgnoreCase = true,
    Keywords = "G0 G1 G2 G3 M3 M5 M30",
    LineComment = ";",
    Spans = [new(";", null, CodeKind.Comment), new("(", ")", CodeKind.Comment)],
    Patterns = [new("[XYZ]-?[0-9.]+", CodeKind.Address, "XYZ")],
    Folding = CodeFolding.Words,
    Blocks = [("SUB", "ENDSUB")],
});
```

- `Spans` go from one sign to another, such as comments and texts. Without an end they go to the end of the line. `IsMultiline` lets one go over several lines, and `Escape` is the sign before one that does not end it.
- `Patterns` are regular expressions for all else, and go before spans and words. The last value has the letters that one can start with, which makes it fast.
- `Folding` is by brackets, by words, or by the indent of the lines.
- A language with the name of a known one takes its place.

## Marks for errors

```csharp
Editor.Marks =
[
    new CodeMark(28, 5, 0, "There is no variable Mesage"),
    new CodeMark(14, 5, 6, "Starts is never used", Tone.Warning),
];
```

These are line, column and length; a length of 0 takes the word that is there. A mark has a wavy line, shows its message under the mouse, and moves along when the text before it changes. The editor does not compile anything: the marks come from your app. With an `ObservableCollection` it follows changes.

## Suggestions

`Suggestions` are offered everywhere, except after a point and in texts and comments. For what depends on the place, add to the list when it opens:

```csharp
Editor.Suggesting += (_, e) =>
{
    if (e.Before.EndsWith("Timer.")) e.Suggestions.Add(new CodeSuggestion("Q", "BOOL"));
};
```

`Before` is the line in front of the word. The editor filters the list by the letters typed.

## Keys

| Key | Does |
|---|---|
| Ctrl+F, Ctrl+H | Search; search and replace. The selected text is what it looks for |
| F3, Shift+F3 | Next and previous place, also with Enter and Shift+Enter in the search |
| F8, Shift+F8 | Next and previous mark |
| Ctrl+Space | Opens the suggestions, also in a comment |
| Tab, Enter | Take the chosen suggestion |
| Escape | Closes the suggestions, then the search |
| Ctrl+/ | Makes the selected lines comments, or code again |
| Tab, Shift+Tab | Move the selected lines in and out |
| Alt with the mouse, Alt+Shift with the arrows | Selects a block of columns, to write in all of its lines at once |
| Ctrl+C, Ctrl+X | Without a selection, take the whole line |
| Insert | Writes over the text, or into it again |

In the text, the Tab key belongs to the editor. Ctrl+Tab leaves it. In one that is read-only, Tab does too.

With "Pattern", the search text is a regular expression of .NET, for one line or several. In the new text, `$1` is what the first brackets found. A pattern that takes longer than a second stops. "All" is one step of undo.

## Print

A [`UiPrintButton`](reports.md) with the editor as its `Target` prints the text with line numbers, in the colors for paper. `Title` is the heading. Closed blocks are printed open, and long lines take more rows. A single line that is longer than a page is cut off there.

`UiExport.Save(Editor, "program.png")` makes one picture of all of the text.

## Limits

- A screen reader gets the text, the caret, the messages of marks when you go there with F8, and the suggestions as you choose them. It gets nothing about colors and folding. This was checked through the interface for screen readers, and not with one.
- The colors and marks do not check whether a program is right.
- Selected text cannot be moved with the mouse. Cut and paste it.
- Input methods, such as those for Chinese and Japanese, were not tried.
- The text is one `string` in your data, and with each key the editor makes it anew. This is quick for some megabytes. A single line of a million letters is slow to edit.
