# Code editor

[All documentation](README.md)

![A program in Structured Text with a marked mistake, and a list of what was found](images/code-editor.png)

`UiCodeEditor` edits programs, scripts and other long texts: colors, line numbers, folding, search and replace, marks for errors, checks, formatting, and suggestions while typing.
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

In Structured Text, comments from `(*` to `*)` can be in each other, as in CODESYS. Some other systems do not allow this, and end the comment at the first `*)`.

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
    Blocks = [("SUB", "ENDSUB"), ("IF", "ENDIF")],
    MiddleWords = "ELSE",
    FlatBlocks = "SUB",
});
```

- `Spans` go from one sign to another, such as comments and texts. Without an end they go to the end of the line. `IsMultiline` lets one go over several lines, and `Escape` is the sign before one that does not end it. With `IsNested`, a span that is multiline can have others of its kind in it.
- `Patterns` are regular expressions for all else, and go before spans and words. The last value has the letters that one can start with, which makes it fast.
- `Folding` is by brackets, by words, or by the indent of the lines.
- `Blocks` also tell the editor how far to indent. `MiddleWords` stand between the start and the end of a block and go as far in as these. What is inside of `FlatBlocks` does not go further in.
- A language with the name of a known one takes its place.

## Marks for errors

```csharp
Editor.Marks =
[
    new CodeMark(28, 5, 0, "There is no variable Mesage"),
    new CodeMark(14, 5, 6, "Starts is never used", Tone.Warning),
];
```

These are line, column and length; a length of 0 takes the word that is there. A mark has a wavy line, shows its message under the mouse, and moves along when the text before it changes. The editor does not compile anything: these marks come from your app. With an `ObservableCollection` it follows changes.

## Checks and formatting

Add-ons look through the text a moment after each change and mark what they find. There are two in the library:

```xml
<ui:UiCodeEditor xmlns:ui="urn:uilibrary:wpf" LanguageName="Structured Text">
  <ui:UiCodeEditor.Checks>
    <ui:CodeCheckList>
      <ui:CodeSyntaxCheck />
      <ui:CodeFormatCheck KeywordCase="Upper" MaxLineLength="120" />
    </ui:CodeCheckList>
  </ui:UiCodeEditor.Checks>
</ui:UiCodeEditor>
```

- `CodeSyntaxCheck` finds brackets, blocks, comments and texts without an end or a start. Json and XML are read as a whole, so it finds every mistake in how they are written, one at a time.
  It is no compiler: a name that does not exist or a value of the wrong type is for the marks of your app.
- `CodeFormatCheck` finds wrong indents, tabs and blanks mixed, blanks at the end of a line, and too many empty lines. With `KeywordCase` it also finds words of the language in the other case, and with `MaxLineLength` long lines.
  Turn parts of it off with `ChecksIndent`, `ChecksLineEnds` and `MaxEmptyLines`.

Alt+Shift+F, the right-click menu or `Editor.FormatCode()` puts right what `CodeFormatCheck` finds, except long lines. It is one step of undo. While a block has no end, the indents stay as they are, because nobody can tell what they should be.
Indents are only for languages with blocks: not for Python, where they have a meaning, nor for HTML, SQL, Visual Basic, INI and Markdown.

`Problems` has what the checks found, for a list next to the editor. `Editor.Check()` runs them at once, such as before saving, and gives the same list.

### A check of your own

```csharp
public sealed class NoFixedAddresses : ICodeCheck
{
    public IEnumerable<CodeMark> Check(CodeSource source)
    {
        for (var line = 1; line <= source.LineCount; line++)
            foreach (var part in source.GetParts(line))
                if (part.Kind == CodeKind.Address)
                    yield return new CodeMark(line, part.Column, part.Length, "Use a name instead of an address", Tone.Warning);
    }
}
```

`GetParts` has the words, comments, texts and so on, so that a check does not look into comments. Checks run on another thread, one after the other, and must not touch controls. They work without an editor too:

```csharp
var problems = new CodeSyntaxCheck().Check(new CodeSource(File.ReadAllText(path), ".st"));
```

## Suggestions

`Suggestions` are offered everywhere, except after a point and in texts and comments. For what depends on the place, add to the list when it opens:

```csharp
Editor.Suggesting += (_, e) =>
{
    if (e.Before.EndsWith("Timer.")) e.Suggestions.Add(new CodeSuggestion("Q", "BOOL"));
};
```

`Before` is the line in front of the word. The editor filters the list by the letters typed.

## What a name is, and where it comes from

Your app knows the names, and the editor asks it:

```csharp
Editor.InfoRequested += (_, e) => e.Info = Symbols.Find(e.Word)?.Description;

Editor.DefinitionRequested += (_, e) =>
{
    if (Symbols.Find(e.Word) is not { } symbol) return;
    if (symbol.File == CurrentFile) e.Line = symbol.Line;
    else { Open(symbol.File, symbol.Line); e.Handled = true; }
};
```

- `InfoRequested` comes when the mouse rests on a word, or with Ctrl+I for the word at the caret. `Info` is a text or an element. The message of a mark that is there stands above it.
- `DefinitionRequested` comes with F12 or Ctrl and a click. Alt+Left goes back to where the user was. Without a handler, there is no such line in the menu.

## Indent and brackets

- Enter indents the new line by the block it is in, and between two brackets it puts the second one on a line of its own. A word such as `END_IF` moves back as soon as it is written. `AutoIndent="False"` keeps the indent of the line before.
- The bracket that belongs to the one at the caret is marked, and so are the words of a block, such as `IF`, `ELSE` and `END_IF`. Ctrl+] goes to the other end. `ShowPairs="False"` turns the marks off.

## Keys

| Key | Does |
|---|---|
| Ctrl+F, Ctrl+H | Search; search and replace. The selected text is what it looks for |
| F3, Shift+F3 | Next and previous place, also with Enter and Shift+Enter in the search |
| F8, Shift+F8 | Next and previous mark |
| Ctrl+Space | Opens the suggestions, also in a comment |
| Tab, Enter | Take the chosen suggestion |
| Escape | Closes the suggestions, then the search |
| Ctrl+] | To the other bracket, or the other end of the block |
| Ctrl+I | What the word at the caret is |
| F12, or Ctrl with a click | To where the word comes from |
| Alt+Left, Alt+Right | Back to where you were, and forward again. Also the side buttons of a mouse |
| Alt+Shift+F | Puts the format right |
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
- The checks look at how a program is built, not at whether it is right.
- Selected text cannot be moved with the mouse. Cut and paste it.
- Input methods, such as those for Chinese and Japanese, were not tried.
- The text is one `string` in your data, and with each key the editor makes it anew. This is quick for some megabytes. A single line of a million letters is slow to edit.
