using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using UILibrary.Wpf.CodeEditing;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Tests;

/// <summary>What the code editor does by itself: indents, pairs, info, definitions, checks and formatting.</summary>
public class CodeHelpTests
{
    private const ModifierKeys None = ModifierKeys.None, Control = ModifierKeys.Control;

    private static UiCodeEditor Show(Window window, string text = "", string? language = "Structured Text")
    {
        var editor = new UiCodeEditor { Text = text, LanguageName = language, Width = 600, Height = 400, FontFamily = new FontFamily("Consolas"), FontSize = 13 };
        window.Content = new StackPanel { Children = { editor } };
        Wpf.Settle();
        editor.Focus();
        return editor;
    }

    /// <summary>Types letter by letter. A line end is the Enter key.</summary>
    private static void Type(UiCodeEditor editor, string text)
    {
        foreach (var letter in text)
            if (letter == '\n') Assert.True(editor.View.Press(Key.Enter, None));
            else editor.View.Type(letter.ToString());
    }

    private static string Typed(Window window, string language, string text)
    {
        var editor = Show(window, "", language);
        Type(editor, text);
        return editor.Text.ReplaceLineEndings("\n");
    }

    [Fact]
    public void Blocks_get_their_indent_while_typing() => Wpf.Run(window =>
    {
        Assert.Equal("IF a THEN\n    b;\nELSIF c THEN\n    d;\nELSE\n    e;\nEND_IF\nf;", Typed(window, "Structured Text", "IF a THEN\nb;\nELSIF c THEN\nd;\nELSE\ne;\nEND_IF\nf;"));
        Assert.Equal("FUNCTION_BLOCK A\nVAR\n    x : INT;\nEND_VAR\nEND_FUNCTION_BLOCK", Typed(window, "Structured Text", "FUNCTION_BLOCK A\nVAR\nx : INT;\nEND_VAR\nEND_FUNCTION_BLOCK"));
        Assert.Equal("IF a THEN b; END_IF\nc", Typed(window, "Structured Text", "IF a THEN b; END_IF\nc"));
        Assert.Equal("a := 'IF'; // IF\nb", Typed(window, "Structured Text", "a := 'IF'; // IF\nb"));
        Assert.Equal("void A()\n{\n    Call(\n        1\n    );\n}", Typed(window, "C#", "void A()\n{\nCall(\n1\n);\n}"));
        Assert.Equal("if a: # go\n    b\n    c", Typed(window, "Python", "if a: # go\nb\nc"));
        Assert.Equal("<a>\n    <b/>\n</a>", Typed(window, "XML", "<a>\n<b/>\n</a>"));
        Assert.Equal("a (\nb", Typed(window, "Markdown", "a (\nb"));
    });

    [Fact]
    public void Enter_between_two_brackets_makes_room() => Wpf.Run(window =>
    {
        var editor = Show(window, "  if (a) {}", "C#");
        editor.GoTo(1, 11);
        Type(editor, "\n");
        Assert.Equal(["  if (a) {", "      ", "  }"], editor.Text.ReplaceLineEndings("\n").Split('\n'));
        Assert.Equal((2, 7), (editor.Line, editor.Column));
        editor.Undo();
        Assert.Equal("  if (a) {}", editor.Text);
        editor.AutoIndent = false;
        editor.GoTo(1, 11);
        Type(editor, "\n");
        Assert.Equal("  if (a) {\r\n  }", editor.Text);
        editor.AutoIndent = true;
        editor.UsesTabs = true;
        editor.Text = "\tVAR";
        editor.LanguageName = "Structured Text";
        editor.GoTo(1, 99);
        Type(editor, "\nx");
        Assert.Equal("\tVAR\r\n\t\tx", editor.Text);
    });

    [Fact]
    public void An_end_goes_back_and_undo_takes_all_of_it() => Wpf.Run(window =>
    {
        var editor = Show(window, "IF a THEN\n    b;\n    ");
        editor.GoTo(3, 99);
        Type(editor, "END_IF");
        Assert.Equal("IF a THEN\n    b;\nEND_IF", editor.Text);
        Assert.Equal((3, 7), (editor.Line, editor.Column));
        editor.Undo();
        Assert.Equal("IF a THEN\n    b;\n    ", editor.Text);
        // From the list too
        editor.GoTo(3, 99);
        Type(editor, "END");
        editor.Suggestions = [new("END_IF")];
        editor.Suggest(true);
        editor.Take(new CodeSuggestion("END_IF"));
        Assert.Equal("IF a THEN\n    b;\nEND_IF", editor.Text);
    });

    [Theory]
    [InlineData("C#", "a(b[1], \"]\") + (c)", 1, 11)]
    [InlineData("Structured Text", "IF a THEN IF b THEN c; END_IF; END_IF", 0, 31)]
    [InlineData("Structured Text", "x := (a (* ) *) );", 5, 16)]
    [InlineData("XML", "<a><a b=\"/a\"/></a>", 0, 14)]
    public void The_other_end_is_found(string language, string text, int from, int to) => Wpf.Run(window =>
    {
        var editor = Show(window, text, language);
        editor.CaretOffset = from;
        Assert.Equal((from, to), (editor.View.Pair!.Value.Here.From.Column, editor.View.Pair.Value.Other.From.Column));
        editor.View.GoToPair();
        var end = editor.View.Caret.Column;
        Assert.Equal((to, from), (editor.View.Pair!.Value.Here.From.Column, editor.View.Pair.Value.Other.From.Column));
        editor.View.GoToPair();
        Assert.Equal((from, true), (editor.CaretOffset, end > to));
        editor.ShowPairs = false;
        Assert.Null(editor.View.Pair);
        // It is found again after a change.
        editor.ShowPairs = true;
        _ = editor.View.Pair;
        editor.Document.Replace(editor.Document.EndPlace with { Column = to }, editor.Document.EndPlace, "");
        editor.CaretOffset = from;
        Wpf.Settle();
        Assert.Null(editor.View.Pair);
    });

    [Fact]
    public void The_app_says_what_a_word_is() => Wpf.Run(window =>
    {
        var editor = Show(window, "Pump.Speed := 5; // Speed");
        editor.Marks = [new CodeMark(1, 6, 5, "Read only")];
        editor.CaretOffset = 7;
        editor.ShowInfo();
        Assert.True(editor.Tip.IsOpen);
        CodeInfoEventArgs? asked = null;
        editor.InfoRequested += (_, e) =>
        {
            asked = e;
            if (e.Word == "Speed") e.Info = "REAL, in rpm";
        };
        editor.ShowInfo();
        Assert.Equal((5, "Speed", "Pump."), (asked!.Offset, asked.Word, asked.Before));
        Assert.Equal(["Read only", "REAL, in rpm"], ((StackPanel)editor.Tip.Content).Children.OfType<TextBlock>().Select(t => t.Text));
        editor.CaretOffset = 0;
        Assert.False(editor.Tip.IsOpen);
        editor.ShowInfo(); // nothing to say
        Assert.False(editor.Tip.IsOpen);
        asked = null;
        editor.CaretOffset = 23; // in the comment
        editor.ShowInfo();
        Assert.Null(asked);
    });

    [Fact]
    public void Goes_to_a_definition_and_back() => Wpf.Run(window =>
    {
        var editor = Show(window, "VAR\n    Speed : INT;\nEND_VAR\nSpeed := 5;");
        editor.GoTo(4, 3);
        Assert.False(editor.GoToDefinition());
        editor.DefinitionRequested += (_, e) =>
        {
            if (e.Word == "Speed") (e.Line, e.Column) = (2, 5);
            else e.Handled = e.Word == "INT";
        };
        var speed = editor.View.RectOf(new Place(3, 2));
        Assert.False(editor.View.Click(new Point(speed.X + 1, speed.Y + 4), 1, Control));
        Assert.Equal((2, "Speed"), (editor.Line, editor.SelectedText));
        editor.Document.Replace(default, default, "// new\n"); // the way back moves along
        editor.GoBack();
        Assert.Equal((5, 3), (editor.Line, editor.Column));
        editor.GoForward();
        Assert.Equal(3, editor.Line);
        editor.GoTo(3, 14);
        Assert.True(editor.GoToDefinition()); // the app did it
        Assert.Equal(3, editor.Line);
        editor.GoTo(1, 1);
        Assert.False(editor.GoToDefinition());
        editor.Text = "a";
        editor.GoBack();
        Assert.Equal((1, 1), (editor.Line, editor.Column));
    });

    private static string[] Problems(string text, string language) => [.. new CodeSyntaxCheck().Check(new CodeSource(text, language)).Select(m => $"{m.Line}:{m.Column} {m.Message}")];

    [Fact]
    public void Finds_what_has_no_end_or_no_start()
    {
        Assert.Equal(["1:1 IF has no END_IF"], Problems("IF a THEN\n b;", "Structured Text"));
        Assert.Equal(["2:1 IF has no END_IF"], Problems("PROGRAM p\nif a THEN\nEND_PROGRAM", "Structured Text").Select(p => p.Replace("if", "IF")));
        Assert.Equal(["1:4 END_IF has no start"], Problems("b; END_IF", "Structured Text"));
        Assert.Equal(["1:2 ( has no )"], Problems("a(b[1];", "C#"));
        Assert.Equal(["1:4 ) has no start"], Problems("a())", "C#"));
        Assert.Equal(["1:3 [ has no ]"], Problems("a([);", "C#"));
        Assert.Equal(["1:3 This comment has no end"], Problems("a /* ( \n b", "C#"));
        Assert.Equal(["1:5 This text has no end"], Problems("a = \"b;\nc = \"d\";", "C#"));
        Assert.Empty(Problems("// it's (\nvar a = \"(\" + '(' + $\"{b}\";\n#error don't\n", "C#"));
        Assert.Empty(Problems("var a = /[(\"]/g; var b = a / 2 / c;", "JavaScript"));
        Assert.Empty(Problems("RESOURCE r\nTASK t(INTERVAL := T#1s);\nPROGRAM p WITH t : Main;\nEND_RESOURCE", "Structured Text"));
        Assert.Empty(Problems("It is :) and ([", "Markdown"));
        Assert.Empty(Problems("<p>One<br>two ;)", "HTML"));
        Assert.Empty(Problems("(((", "Nothing"));
        Assert.Empty(Problems("", "Json"));
    }

    [Fact]
    public void Json_and_xml_are_read_as_a_whole()
    {
        Assert.Empty(Problems("{ \"a\": [1, 2] } // fine", "Json"));
        Assert.StartsWith("2:9 ", Assert.Single(Problems("{\n \"ä\": 1 \"b\": 2 }", "Json")));
        Assert.StartsWith("1:", Assert.Single(Problems("{ \"a\": 1\n\n", "Json")));
        Assert.DoesNotContain("LineNumber", Problems("{ a }", "Json")[0]);
        Assert.Empty(Problems("<a><b c='1'/></a>", "XML"));
        var wrong = Assert.Single(Problems("<a>\n  <b>\n</a>", "XML"));
        Assert.StartsWith("3:", wrong);
        Assert.DoesNotContain(" Line ", wrong);
    }

    [Theory]
    [InlineData("Structured Text", "FUNCTION_BLOCK a\nVAR\nx : INT;\nEND_VAR\nIF b THEN\nIF c THEN\n  d;\n  END_IF\nELSE\n      e;\n        f;\nEND_IF\nEND_FUNCTION_BLOCK",
        "FUNCTION_BLOCK a\nVAR\n    x : INT;\nEND_VAR\nIF b THEN\n    IF c THEN\n        d;\n    END_IF\nELSE\n    e;\n    f;\nEND_IF\nEND_FUNCTION_BLOCK")]
    [InlineData("C#", "class A\n{\n  int b;\n  void C()\n  {\n    D(new E\n    {\n      F = 1,\n    });\n    if (g)\n      h();\n  }\n}", // from steps of 2 to 4
        "class A\n{\n    int b;\n    void C()\n    {\n        D(new E\n        {\n            F = 1,\n        });\n        if (g)\n          h();\n    }\n}")]
    [InlineData("C#", "switch (a)\n{\n    case 1:\n        b();\n        break;\n    /* one\n       two */\n}", null)]
    [InlineData("C#", "a(b,\n  c);\nvar t = \"\"\"\n x\n   \"\"\";\n#if A\nd {\n#endif\n}", null)]
    [InlineData("C++", "class A\n{\npublic:\n    int b;\n};", null)]
    [InlineData("XML", "<a>\n<b c=\"1\"\n   d=\"2\">\n text\n</b>\n</a>", "<a>\n    <b c=\"1\"\n       d=\"2\">\n text\n    </b>\n</a>")]
    [InlineData("Structured Text", "IF a THEN\nb;", null)] // no end, so nobody knows
    [InlineData("Python", "if a:\n  b", null)]
    [InlineData("Markdown", "a  \n b", null)]
    [InlineData("C#", "a; \t\n\n\n\n\n\tb;\n   \n", "a;\n\n\n    b;\n\n")]
    public void Formats(string language, string text, string? wanted)
    {
        wanted ??= text;
        var check = new CodeFormatCheck();
        Assert.Equal(wanted, check.Format(new CodeSource(text, language)));
        Assert.Equal(wanted, check.Format(new CodeSource(wanted, language)));
        if (wanted == text) Assert.Empty(check.Check(new CodeSource(text, language)));
        else Assert.NotEmpty(check.Check(new CodeSource(text, language)));
        Assert.Empty(check.Check(new CodeSource(wanted, language)));
    }

    [Fact]
    public void Says_what_does_not_look_right()
    {
        static string[] Found(CodeFormatCheck check, string text, bool tabs = false) => [.. check.Check(new CodeSource(text, "Structured Text", 4, tabs)).Select(m => $"{m.Line}:{m.Column}+{m.Length} {m.Message}")];
        Assert.Equal(["2:1+2 The indent should be 4 letters, not 2", "2:5+1 Blanks at the end of the line"], Found(new(), "IF a THEN\n  b; \nEND_IF"));
        // A line that starts anew stands right in its block.
        Assert.Equal(["3:1+6 The indent should be 4 letters, not 6"], Found(new(), "IF a THEN\n    b;\n      c; // so\nELSE\n    d :=\n        e;\nEND_IF"));
        // One that goes on, a branch without a block, and the lines of a label keep their distance.
        Assert.Empty(Found(new(), "CASE a OF\n    1:\n        b;\n        c;\n    2: d;\n       e;\nEND_CASE"));
        // Texts in the values of a text.
        const string nested = """
            var a = $"{b.Replace(")", "'")} {{ {(c ? "\"" : $"{d}(")}";
            """;
        Assert.Empty(new CodeSyntaxCheck().Check(new CodeSource(nested, "C#")));
        const string sharp = "void Run()\n{\n    foreach (var a in b)\n        if (a)\n            c();\n        else\n            d();\n    switch (e)\n    {\n        case 1:\n            c();\n            break;\n    }\n    f = g\n        .H()\n        .I();\n}";
        Assert.Empty(new CodeFormatCheck().Check(new CodeSource(sharp, "C#")));
        Assert.Equal(17, Assert.Single(new CodeFormatCheck().Check(new CodeSource(sharp[..^1] + "  j();\n}", "C#"))).Line);
        Assert.Equal(["2:1+4 The indent should be of tabs"], Found(new(), "IF a THEN\n    b;\nEND_IF", true));
        Assert.Equal(["1:1+2 Written IF here", "1:6+4 Written THEN here", "3:1+6 Written END_IF here"], Found(new() { KeywordCase = CodeCase.Upper }, "if a then\n    b;\nend_if"));
        Assert.Equal(["1:6+3 The line is longer than 5 letters"], Found(new() { MaxLineLength = 5 }, "abcdefgh"));
        Assert.Equal(["4:1+0 Too many empty lines"], Found(new(), "a;\n\n\n\nb;"));
        Assert.Empty(Found(new() { ChecksIndent = false, ChecksLineEnds = false, MaxEmptyLines = 0 }, "IF a THEN\nb; \n\n\n\nEND_IF"));
    }

    [Fact]
    public void The_editor_runs_its_checks_and_formats() => Wpf.Run(window =>
    {
        var editor = Show(window, "IF a THEN\nb := (1;\nEND_IF");
        editor.Checks = new CodeCheckList { new CodeSyntaxCheck(), new CodeFormatCheck() };
        for (var i = 0; i < 100 && editor.Problems.Count == 0; i++) { Thread.Sleep(20); Wpf.Settle(); }
        Assert.Equal("( has no )", Assert.Single(editor.Problems).Message);
        Assert.Equal("( has no )", editor.MessageAt(15));
        editor.Marks = [new CodeMark(1, 4, 0, "No a")];
        Assert.Equal(2, editor.Found.Count);
        editor.Document.Replace(new Place(1, 7), new Place(1, 7), ")");
        Assert.Equal("The indent should be 4 letters, not 0", Assert.Single(editor.Check()).Message);
        editor.GoTo(2, 3);
        Assert.True(editor.FormatCode());
        Assert.Equal("IF a THEN\n    b := (1);\nEND_IF", editor.Text);
        Assert.Equal((2, 7), (editor.Line, editor.Column));
        Assert.False(editor.FormatCode());
        editor.Undo();
        Assert.Equal("IF a THEN\nb := (1);\nEND_IF", editor.Text);
        editor.Check();
        editor.Checks = null;
        Assert.Empty(editor.Problems);
        Assert.Single(editor.Found);
        editor.IsReadOnly = true;
        Assert.False(editor.FormatCode());
    });

    [Fact]
    public void A_new_mark_does_not_move_the_others() => Wpf.Run(window =>
    {
        var editor = Show(window, "a\nb");
        var marks = new System.Collections.ObjectModel.ObservableCollection<CodeMark> { new(2, 1, 1, "b") };
        editor.Marks = marks;
        editor.Document.Replace(default, default, "new\n");
        marks.Add(new CodeMark(1, 1, 1, "n"));
        Assert.Equal([2, 0], editor.Found.Select(f => f.From.Line));
    });

    [Fact]
    public void Replaces_more_places_than_it_lists() => Wpf.Run(window =>
    {
        var editor = Show(window, new string('a', 12_000), null);
        editor.SearchText = "a";
        Assert.Equal(12_000, editor.ReplaceAll());
        Assert.Equal("", editor.Text);
    });

    /// <summary>All of it compiles, so a mark would be a false alarm.</summary>
    [Fact]
    public void Finds_nothing_in_the_code_of_the_library()
    {
        var found = Directory.EnumerateFiles(Path.Combine(DocsTests.Root, "src"), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains(@"\obj\", StringComparison.Ordinal))
            .SelectMany(f => new CodeSyntaxCheck().Check(new CodeSource(File.ReadAllText(f), ".cs")).Select(m => $"{Path.GetFileName(f)}:{m.Line} {m.Message}"));
        Assert.Empty(found);
    }
}
