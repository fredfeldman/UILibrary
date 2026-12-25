using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Automation.Text;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using UILibrary.Wpf.CodeEditing;

namespace UILibrary.Wpf.Tests;

/// <summary>The text engine below the code editor: document, undo, reading, rows, keys and mouse.</summary>
public class CodeEngineTests
{
    private const ModifierKeys None = ModifierKeys.None, Shift = ModifierKeys.Shift, Control = ModifierKeys.Control, AltShift = ModifierKeys.Alt | ModifierKeys.Shift;

    private static UiCodeEditor Show(Window window, string text = "", string? language = null, double width = 500, double height = 300)
    {
        var editor = new UiCodeEditor { Text = text, LanguageName = language, Width = width, Height = height, FontFamily = new FontFamily("Consolas"), FontSize = 13 };
        window.Content = new StackPanel { Children = { editor } };
        Wpf.Settle();
        return editor;
    }

    private static void Press(UiCodeEditor editor, ModifierKeys modifiers, params Key[] keys)
    {
        foreach (var key in keys)
        {
            Assert.True(editor.View.Press(key, modifiers), $"{modifiers} {key}");
            Wpf.Settle();
        }
    }

    private static (int, int) Caret(UiCodeEditor editor) => (editor.View.Caret.Line, editor.View.Caret.Column);
    private static Point Middle(UiCodeEditor editor, int line, int column)
    {
        var place = editor.View.RectOf(new Place(line, column));
        return new Point(place.X + 1, place.Y + place.Height / 2);
    }

    // The document

    [Fact]
    public void Lines_keep_their_ends()
    {
        var document = new CodeDocument();
        document.SetText("a\r\nb\nc\rd");
        Assert.Equal(["a", "b", "c", "d"], document.Lines.Select(l => l.Text));
        Assert.Equal("a\r\nb\nc\rd", document.GetText());
        Assert.Equal(new Place(0, 1), document.PlaceAt(2)); // within the end of a line
        Assert.Equal((8, new Place(3, 1), new Place(0, 0)), (document.Length, document.PlaceAt(99), document.PlaceAt(-4)));
        // What comes in gets the ends that the text has.
        document.Replace(new Place(3, 1), new Place(3, 1), "\n!\r");
        Assert.Equal("a\r\nb\nc\rd\r\n!\r\n", document.GetText());
        document.SetText("");
        Assert.Equal((1, 0), (document.Lines.Count, document.Length));
    }

    [Theory]
    [InlineData(1, "C#")]
    [InlineData(2, "Structured Text")]
    [InlineData(3, "XML")]
    [InlineData(4, "Python")]
    [InlineData(5, null)]
    public void Random_edits_come_out_as_in_a_plain_text(int seed, string? language)
    {
        var random = new Random(seed);
        string[] parts = ["a", " ", "\n", "\r\n", "{\n", "}\n", "/*", "*/", "\"", "\"\"\"", "IF x THEN\n", "END_IF;\n", "(*", "*)", "<a>\n", "</a>", "<!--", "-->", "  if b:\n", "    c\n", "int 12", "\u00E9\U0001F600", "'", "//", ""];
        var document = new CodeDocument();
        var scanner = new CodeScanner(document);
        document.Changed += scanner.OnChanged;
        document.Replaced += () => scanner.Reset(scanner.Language);
        document.SetText(string.Concat(Enumerable.Range(0, 60).Select(_ => parts[random.Next(parts.Length)])));
        scanner.Reset(CodeLanguage.Find(language));
        // Undo works on states, so what it should give is remembered here.
        var states = new List<string> { document.GetText() };
        var at = 0;
        var mark = new CodeArea(document.PlaceAt(10), document.PlaceAt(14));
        document.Changed += c => mark.Move(c);
        for (var i = 0; i < 1500; i++)
        {
            var text = document.GetText();
            Assert.Equal(states[at], text);
            Assert.Equal(text.Length, document.Length);
            Assert.True(mark.From <= mark.To && document.Clamp(mark.From) == mark.From && document.Clamp(mark.To) == mark.To, $"The mark went out of the text in step {i}");
            var offset = random.Next(text.Length + 1);
            var place = document.PlaceAt(offset);
            Assert.InRange(offset - document.OffsetOf(place), 0, 1);
            if (random.Next(4) == 0) Compare();
            else if (random.Next(3) == 0) scanner.ReadTo(random.Next(document.Lines.Count));
            switch (random.Next(8))
            {
                case 0 when at > 0:
                    Assert.NotNull(document.Undo());
                    at--;
                    continue;
                case 1 when at < states.Count - 1:
                    Assert.NotNull(document.Redo());
                    at++;
                    continue;
            }
            var expected = text;
            using (document.Group())
                for (var n = random.Next(1, 4); n > 0; n--)
                {
                    var (from, to) = (document.PlaceAt(random.Next(expected.Length + 1)), document.PlaceAt(random.Next(expected.Length + 1)));
                    (from, to) = (Place.Min(from, to), Place.Max(from, to));
                    if (random.Next(3) > 0) to = document.PlaceAt(Math.Min(document.OffsetOf(from) + random.Next(4), expected.Length));
                    if (to < from) to = from;
                    var part = string.Concat(Enumerable.Range(0, random.Next(4)).Select(_ => parts[random.Next(parts.Length)])).ReplaceLineEndings(document.NewLine);
                    var (start, end) = (document.OffsetOf(from), document.OffsetOf(to));
                    expected = expected[..start] + part + expected[end..];
                    Assert.Equal(start + part.Length, document.OffsetOf(document.Replace(from, to, part)));
                }
            if (expected == text && document.GetText() == states[at] && !document.CanRedo) { }
            if (document.GetText() != expected) Assert.Equal(expected, document.GetText());
            // A change to the same text can be a step too, or none. Start over, so that the list fits.
            if (expected == text)
            {
                document.SetText(expected);
                (states, at) = ([expected], 0);
                mark = new CodeArea(default, default);
                continue;
            }
            states.RemoveRange(at + 1, states.Count - at - 1);
            states.Add(expected);
            at++;
        }
        Compare();

        // Reading only what changed gives the same as reading all.
        void Compare()
        {
            scanner.Fold();
            var fresh = new CodeDocument();
            fresh.SetText(document.GetText());
            // Ends such as \r and \n that came next to each other are one end when read again.
            if (fresh.Lines.Count != document.Lines.Count) return;
            var other = new CodeScanner(fresh);
            other.Reset(scanner.Language);
            other.Fold();
            for (var i = 0; i < fresh.Lines.Count; i++)
            {
                var (a, b) = (document.Lines[i], fresh.Lines[i]);
                Assert.Equal((b.Text, b.After, b.FoldLength, b.IsInBlock, b.EndsBlock), (a.Text, a.After, a.FoldLength, a.IsInBlock, a.EndsBlock));
                Assert.Equal(b.Tokens, a.Tokens);
                Assert.Equal(b.Signs, a.Signs);
            }
        }
    }

    [Fact]
    public void Undo_goes_by_words_and_knows_what_was_saved() => Wpf.Run(window =>
    {
        var editor = Show(window);
        foreach (var letter in "one two  x") editor.View.Type(letter.ToString());
        editor.Undo();
        Assert.Equal("one two  ", editor.Text);
        editor.Undo();
        Assert.Equal(("one ", 4), (editor.Text, editor.CaretOffset));
        editor.IsModified = false;
        editor.View.Type("!");
        Assert.True(editor.IsModified);
        editor.Undo();
        Assert.Equal(("one ", false), (editor.Text, editor.IsModified));
        editor.Undo();
        Assert.Equal(("", true, false, true), (editor.Text, editor.IsModified, editor.CanUndo, editor.CanRedo));
        editor.Redo();
        editor.Redo();
        Assert.Equal(("one !", false), (editor.Text, editor.CanRedo));
        // Undo brings the selection back too.
        editor.Select(0, 3);
        Press(editor, None, Key.Delete);
        Assert.Equal(" !", editor.Text);
        editor.Undo();
        Assert.Equal("one", editor.SelectedText);
        editor.IsReadOnly = true;
        editor.Undo();
        Assert.Equal(("one !", false), (editor.Text, editor.CanUndo));
        // The app can still write.
        editor.SelectedText = "two";
        Assert.Equal("two !", editor.Text);
    });

    // Keys

    [Fact]
    public void Keys_move_by_letters_words_and_lines() => Wpf.Run(window =>
    {
        var editor = Show(window, "    int a1 = b.c;\n\ne\u0301\U0001F600z\nlast");
        void To(ModifierKeys modifiers, Key key, int line, int column)
        {
            Press(editor, modifiers, key);
            Assert.Equal((line, column), Caret(editor));
        }
        To(None, Key.Home, 0, 4);
        To(None, Key.Home, 0, 0);
        To(Control, Key.Right, 0, 4);
        To(Control, Key.Right, 0, 8);
        To(Control, Key.Right, 0, 11);
        To(Control, Key.Right, 0, 13);
        To(Control, Key.Right, 0, 14);
        To(Control, Key.Left, 0, 13);
        To(None, Key.End, 0, 17);
        To(None, Key.Down, 1, 0);
        To(None, Key.Up, 0, 17); // it remembers where it came from
        To(None, Key.Right, 1, 0);
        To(None, Key.Right, 2, 0);
        To(None, Key.Right, 2, 2); // a letter with its accent
        To(None, Key.Right, 2, 4); // a picture of two signs
        To(None, Key.Left, 2, 2);
        To(None, Key.Left, 2, 0);
        To(None, Key.Left, 1, 0);
        To(Control, Key.End, 3, 4);
        To(None, Key.Down, 3, 4);
        To(Control, Key.Left, 3, 0);
        To(Control, Key.Left, 2, 5);
        To(Control, Key.Home, 0, 0);
        To(None, Key.Left, 0, 0);
        To(Control | Shift, Key.Right, 0, 4);
        To(Shift, Key.Down, 1, 0);
        Assert.Equal("    int a1 = b.c;\n", editor.SelectedText);
        To(None, Key.Left, 0, 0); // to the start of the selection
        Assert.Equal(0, editor.SelectionLength);
        Assert.False(editor.View.Press(Key.F5, None));
        Assert.False(editor.View.Press(Key.Left, ModifierKeys.Alt));
        // The right Alt key of many keyboards comes as Ctrl+Alt, and writes letters.
        Assert.False(editor.View.Press(Key.E, ModifierKeys.Alt | Control));
    });

    [Fact]
    public void Keys_write_and_erase() => Wpf.Run(window =>
    {
        var editor = Show(window, "\tif (a)\n        b", height: 200);
        editor.GoTo(1, 99);
        Press(editor, None, Key.Enter);
        Assert.Equal("\tif (a)\n\t\n        b", editor.Text);
        Press(editor, None, Key.Back, Key.Back);
        Assert.Equal("\tif (a)\n        b", editor.Text);
        editor.GoTo(2, 7);
        Press(editor, None, Key.Back); // to the step of the indent
        Assert.Equal((1, 4), Caret(editor));
        Press(editor, None, Key.Back, Key.Back);
        Assert.Equal("\tif (a)  b", editor.Text);
        Press(editor, Control, Key.Back);
        Assert.Equal("\tif (a  b", editor.Text);
        Press(editor, Control, Key.Delete);
        Assert.Equal("\tif (ab", editor.Text);
        Press(editor, None, Key.Delete, Key.Delete);
        Assert.Equal("\tif (a", editor.Text);
        Press(editor, None, Key.Tab);
        Assert.Equal("\tif (a   ", editor.Text); // up to column 12
        editor.UsesTabs = true;
        Press(editor, None, Key.Tab);
        Assert.Equal("\tif (a   \t", editor.Text);
        editor.Text = "abc";
        Press(editor, None, Key.Insert);
        editor.View.Type("x");
        editor.View.Type("y");
        Assert.Equal("xyc", editor.Text);
        Press(editor, None, Key.End);
        editor.View.Type("z");
        Press(editor, None, Key.Insert);
        Assert.Equal("xycz", editor.Text);
        editor.IsReadOnly = true;
        foreach (var key in new[] { Key.Tab, Key.Enter, Key.Back, Key.Delete }) Assert.False(editor.View.Press(key, None)); // Tab leaves the editor
        editor.View.Type("no");
        Assert.Equal("xycz", editor.Text);
    });

    [Fact]
    public void Tab_moves_the_selected_lines() => Wpf.Run(window =>
    {
        var editor = Show(window, "a\n\n  b\nc");
        editor.Select(0, 7); // up to the start of the last line
        Press(editor, None, Key.Tab);
        Assert.Equal("    a\n\n      b\nc", editor.Text);
        Press(editor, Shift, Key.Tab, Key.Tab);
        Assert.Equal("a\n\nb\nc", editor.Text);
        editor.Undo();
        editor.Undo();
        Assert.Equal("    a\n\n      b\nc", editor.Text);
        editor.GoTo(3, 7);
        Press(editor, Shift, Key.Tab);
        Assert.Equal(("    a\n\n  b\nc", 2), (editor.Text, editor.View.Caret.Column));
    });

    [Fact]
    public void Wrapped_lines_have_rows() => Wpf.Run(window =>
    {
        var editor = Show(window, string.Join(" ", Enumerable.Repeat("word", 60)) + "\nend\n" + new string('x', 300));
        var before = editor.View.ExtentHeight;
        Assert.True(editor.View.ExtentWidth > editor.View.ViewportWidth);
        editor.WrapLines = true;
        Wpf.Settle();
        Assert.True(editor.View.ExtentHeight > before + 5 * editor.View.RowHeight);
        Assert.Equal(editor.View.ViewportWidth, editor.View.ExtentWidth);
        Press(editor, None, Key.End);
        var (_, column) = Caret(editor);
        Assert.InRange(column, 30, 90);
        // At the end of the first row, and not at the start of the second one
        Assert.True(editor.View.RectOf(editor.View.Caret, true).X > editor.View.RectOf(editor.View.Caret).X);
        Press(editor, None, Key.Home);
        Assert.Equal((0, 0), Caret(editor));
        Press(editor, None, Key.Down);
        Assert.Equal((0, column), Caret(editor));
        var rows = 1;
        while (editor.Line == 1)
        {
            Press(editor, None, Key.Down);
            rows++;
        }
        Assert.Equal(((1, 0), editor.Document.Lines[0].Rows), (Caret(editor), rows));
        Press(editor, Control, Key.End);
        Assert.False(editor.View.RectOf(editor.View.Caret).IsEmpty);
        editor.WrapLines = false;
        Wpf.Settle();
        Assert.Equal(before, editor.View.ExtentHeight);
    });

    [Fact]
    public void The_caret_jumps_over_closed_blocks() => Wpf.Run(window =>
    {
        var editor = Show(window, "a {\n b\n}\nc", "C#");
        editor.FoldAll(true);
        Press(editor, None, Key.End, Key.Right);
        Assert.Equal((3, 0), Caret(editor));
        Press(editor, None, Key.Left);
        Assert.Equal((0, 3), Caret(editor));
        Press(editor, None, Key.Down);
        Assert.Equal(3, editor.View.Caret.Line);
        Press(editor, None, Key.Up);
        Assert.Equal(0, editor.View.Caret.Line);
        // It copies with all that is in it.
        editor.SelectAll();
        Assert.Equal(editor.Text, editor.SelectedText);
        // Writing at its end opens it, so that nothing changes that one does not see.
        editor.GoTo(1, 4);
        Press(editor, None, Key.Delete);
        Assert.Equal(("a { b\n}\nc", false), (editor.Text, editor.Document.Lines[0].IsFolded));
        // Lines that come in above do not open or close anything.
        editor.FoldAll(true);
        editor.GoTo(1, 1);
        Press(editor, None, Key.Enter);
        Assert.Equal([false, true, false, false], editor.Document.Lines.Select(l => l.IsFolded));
    });

    [Fact]
    public void Copies_cuts_and_pastes() => Wpf.Run(window =>
    {
        var editor = Show(window, "one\r\ntwo\r\nthree");
        (string? Text, bool IsBlock) held = (null, false);
        editor.View.Put = (text, isBlock) => held = (text, isBlock);
        editor.View.Take = () => held;
        editor.Paste();
        Assert.False(editor.IsModified);
        editor.Select(4, 0);
        editor.GoTo(2, 2);
        ApplicationCommands.Copy.Execute(null, editor.View); // the line
        Assert.Equal("two\r\n", held.Text);
        editor.Cut();
        Assert.Equal("one\r\nthree", editor.Text);
        editor.Cut();
        Assert.Equal(("one", "three\r\n"), (editor.Text, held.Text));
        held = ("a\nb", false);
        ApplicationCommands.SelectAll.Execute(null, editor.View);
        ApplicationCommands.Paste.Execute(null, editor.View);
        Assert.Equal(("a\r\nb", 4), (editor.Text, editor.CaretOffset));
        ApplicationCommands.Undo.Execute(null, editor.View);
        Assert.Equal(("one", "one"), (editor.Text, editor.SelectedText));
        editor.IsReadOnly = true;
        Assert.False(ApplicationCommands.Paste.CanExecute(null, editor.View));
        editor.Cut();
        editor.Paste();
        Assert.Equal("one", editor.Text);
        Assert.True(ApplicationCommands.Copy.CanExecute(null, editor.View));
    });

    [Fact]
    public void Blocks_of_columns_are_written_erased_and_copied() => Wpf.Run(window =>
    {
        var editor = Show(window, "abcd\n\tx\nab\nabcdef");
        (string? Text, bool IsBlock) held = (null, false);
        editor.View.Put = (text, isBlock) => held = (text, isBlock);
        editor.View.Take = () => held;
        editor.GoTo(1, 3);
        Press(editor, AltShift, Key.Down, Key.Down, Key.Down, Key.Right, Key.Right);
        Assert.Equal("cd\r\n\r\n\r\ncd".Replace("\r\n", "\n"), editor.SelectedText); // the tab and the short line have nothing there
        editor.Copy();
        Assert.True(held.IsBlock);
        editor.View.Type("-");
        Assert.Equal("ab-\n\t-x\nab-\nab-ef".Replace("\t-x", "\t-x"), editor.Text);
        editor.View.Type("+");
        Assert.Equal("ab-+", editor.Document[0]);
        Press(editor, None, Key.Back);
        Assert.Equal(["ab-", "ab-", "ab-ef"], [editor.Document[0], editor.Document[2], editor.Document[3]]);
        Press(editor, None, Key.Escape);
        Assert.Null(editor.View.Block);
        editor.Text = "1\n2";
        editor.GoTo(1, 9);
        editor.Paste();
        Assert.Equal(["1cd", "2", "", " cd"], editor.Document.Lines.Select(l => l.Text));
        editor.Undo();
        Assert.Equal("1\n2", editor.Text);
    });

    // Mouse

    [Fact]
    public void The_mouse_selects_letters_words_lines_and_blocks() => Wpf.Run(window =>
    {
        var editor = Show(window, "one two three\nfour five\n{\nsix\n}", "C#");
        var view = editor.View;
        Assert.True(view.Click(Middle(editor, 0, 5), 1, None));
        Assert.Equal((0, 5), Caret(editor));
        view.DragTo(Middle(editor, 1, 2));
        Assert.Equal("wo three\nfo", editor.SelectedText);
        view.Click(Middle(editor, 0, 5), 2, None);
        Assert.Equal("two", editor.SelectedText);
        view.DragTo(Middle(editor, 0, 1)); // the word that it began with stays
        Assert.Equal("one two", editor.SelectedText);
        view.DragTo(Middle(editor, 0, 9));
        Assert.Equal("two three", editor.SelectedText);
        view.Click(Middle(editor, 1, 2), 3, None);
        Assert.Equal("four five\n", editor.SelectedText);
        view.Click(new Point(2, Middle(editor, 0, 0).Y), 1, None); // a line number
        Assert.Equal("one two three\n", editor.SelectedText);
        view.Click(Middle(editor, 0, 4), 1, None);
        view.Click(Middle(editor, 0, 7), 1, Shift);
        Assert.Equal("two", editor.SelectedText);
        view.Click(Middle(editor, 0, 1), 1, ModifierKeys.Alt);
        view.DragTo(Middle(editor, 1, 3));
        Assert.Equal("ne\nou", editor.SelectedText);
        // Behind the end of the line, and below the last one
        view.Click(new Point(450, Middle(editor, 1, 0).Y), 1, None);
        Assert.Equal((1, 9), Caret(editor));
        view.Click(new Point(450, 290), 1, None);
        Assert.Equal((4, 1), Caret(editor));
        // The box beside the numbers
        var text = view.RectOf(new Place(2, 0));
        Assert.False(view.Click(new Point(text.X - 12, text.Y + 6), 1, None));
        Assert.True(editor.Document.Lines[2].IsFolded);
        Assert.True(view.RectOf(new Place(3, 0)).IsEmpty);
        Assert.False(view.Click(new Point(view.RectOf(new Place(2, 1)).X + 12, text.Y + 8), 1, None)); // the sign with the points
        Assert.False(editor.Document.Lines[2].IsFolded);
    });

    [Fact]
    public void Drags_out_of_the_view_scroll() => Wpf.Run(window =>
    {
        var editor = Show(window, string.Join("\n", Enumerable.Range(1, 100)));
        editor.View.Click(Middle(editor, 2, 0), 1, None);
        for (var i = 0; i < 10; i++) editor.View.DragTo(new Point(60, 400));
        Assert.Equal(10 * editor.View.RowHeight, editor.View.VerticalOffset);
        Assert.True(editor.View.Caret.Line > 20);
        for (var i = 0; i < 30; i++) editor.View.DragTo(new Point(60, -10));
        Assert.Equal((0, 0), (editor.View.VerticalOffset, editor.View.Caret.Line));
    });

    // The view

    [Fact]
    public void Only_lines_on_the_screen_are_made() => Wpf.Run(window =>
    {
        var editor = Show(window, string.Join("\n", Enumerable.Range(1, 50_000).Select(i => $"line {i}")));
        Assert.True(editor.View.RectOf(default).X > 5 * 7); // room for the five digits of the last line
        var scroll = (ScrollViewer)editor.Template.FindName("PART_Scroll", editor);
        Assert.Equal(50_000 * editor.View.RowHeight + 8, scroll.ExtentHeight);
        Assert.InRange(editor.Document.Lines.Count(l => l.Rows > 0), 10, 40);
        scroll.ScrollToBottom();
        Wpf.Settle();
        Assert.False(editor.View.RectOf(new Place(49_999, 0)).IsEmpty);
        Assert.True(editor.View.RectOf(new Place(0, 0)).IsEmpty);
        editor.GoTo(25_000);
        Wpf.Settle();
        Assert.False(editor.View.RectOf(new Place(24_999, 0)).IsEmpty);
        Press(editor, None, Key.PageDown);
        Assert.InRange(editor.Line, 25_010, 25_030);
        Press(editor, None, Key.PageUp);
        Assert.Equal(25_000, editor.Line);
        var top = editor.View.VerticalOffset;
        Press(editor, Control, Key.Down);
        Assert.Equal((top + editor.View.RowHeight, 25_000), (editor.View.VerticalOffset, editor.Line));
        editor.Text = "short";
        Wpf.Settle();
        Assert.Equal((0, 0, 1), (editor.View.VerticalOffset, editor.View.Caret.Line, editor.Line));
    });

    [Fact]
    public void A_place_asked_for_early_is_shown_later() => Wpf.Run(window =>
    {
        var editor = new UiCodeEditor { Text = string.Join("\n", Enumerable.Range(1, 500)), Width = 400, Height = 200 };
        editor.GoTo(300);
        window.Content = editor;
        Wpf.Settle();
        Assert.False(editor.View.RectOf(new Place(299, 0)).IsEmpty);
    });

    [Fact]
    public void Strange_texts_and_sizes_do_not_stop_it() => Wpf.Run(window =>
    {
        var editor = Show(window, "", "C#");
        string[] texts = ["", "\n", "\0\u0001\u001b", "\uD83D", "\uDE00\uD83D\n", "\u05E9\u05DC\u05D5\u05DD abc \u0645\u0631\u062D\u0628\u0627", "e\u0301\u0301\u0301\u200D", new string('x', 40_000), new string('\t', 3000), "\u2028\u2029\u0085\f", "a\r\rb\n\r"];
        foreach (var wraps in new[] { false, true })
            foreach (var blanks in new[] { false, true })
                foreach (var text in texts)
                {
                    (editor.WrapLines, editor.ShowBlanks, editor.Text) = (wraps, blanks, text);
                    Wpf.Settle();
                    Assert.Equal(text, editor.Document.GetText());
                    Press(editor, Control, Key.End);
                    Press(editor, None, Key.Left, Key.Right, Key.Up, Key.Down, Key.Home, Key.End);
                    editor.View.Type("q");
                    editor.SelectAll();
                    Wpf.Settle();
                    editor.Undo();
                    Assert.Equal(text, editor.Text);
                }
        foreach (var size in new[] { 0.0, 1, 20, 60, 900 })
        {
            (editor.Width, editor.Height) = (size, size);
            Wpf.Settle();
            editor.GoTo(3, 2);
        }
        editor.Height = double.NaN; // as high as its text
        editor.Text = "1\n2\n3";
        Wpf.Settle();
        Assert.InRange(editor.ActualHeight, 3 * editor.View.RowHeight, 6 * editor.View.RowHeight);
    });

    [Fact]
    public void A_binding_can_change_what_was_written() => Wpf.Run(window =>
    {
        var editor = Show(window);
        var source = new Shout();
        editor.SetBinding(UiCodeEditor.TextProperty, new System.Windows.Data.Binding(nameof(Shout.Text)) { Source = source, UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged });
        editor.View.Type("a");
        Assert.Equal(("A", "A"), (editor.Text, editor.Document.GetText()));
    });

    private sealed class Shout : System.ComponentModel.INotifyPropertyChanged
    {
        private string _text = "";
        public string Text { get => _text; set { _text = value.ToUpperInvariant(); PropertyChanged?.Invoke(this, new(nameof(Text))); } }
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    }

    // Screen readers

    [Fact]
    public void A_screen_reader_reads_by_letters_words_and_lines() => Wpf.Run(window =>
    {
        var editor = Show(window, "one two\nthree\n\nfour");
        var peer = UIElementAutomationPeer.CreatePeerForElement(editor.View);
        var text = (ITextProvider)peer.GetPattern(PatternInterface.Text);
        editor.CaretOffset = 5;
        var range = text.GetSelection().Single();
        Assert.Equal("", range.GetText(-1));
        range.ExpandToEnclosingUnit(TextUnit.Character);
        Assert.Equal("w", range.GetText(-1));
        range.ExpandToEnclosingUnit(TextUnit.Word);
        Assert.Equal("two", range.GetText(-1));
        range.ExpandToEnclosingUnit(TextUnit.Line);
        Assert.Equal("one two\n", range.GetText(-1));
        Assert.Equal(1, range.Move(TextUnit.Line, 1));
        Assert.Equal("three\n", range.GetText(-1));
        Assert.Equal(2, range.Move(TextUnit.Line, 2));
        Assert.Equal("four", range.GetText(-1));
        Assert.Equal(0, range.Move(TextUnit.Line, 5));
        Assert.Equal(-3, range.Move(TextUnit.Line, -9));
        Assert.Equal("one two\n", range.GetText(-1));
        range.ExpandToEnclosingUnit(TextUnit.Word);
        Assert.Equal(("one ", 1), (range.GetText(-1), range.Move(TextUnit.Word, 1)));
        Assert.Equal("two", range.GetText(-1));
        Assert.NotEmpty(range.GetBoundingRectangles());
        range.Select();
        Assert.Equal("two", editor.SelectedText);
        var found = text.DocumentRange.FindText("THREE", false, true);
        Assert.Equal("three", found.GetText(-1));
        Assert.Equal("th", found.GetText(2));
        Assert.True(found.CompareEndpoints(TextPatternRangeEndpoint.Start, range, TextPatternRangeEndpoint.End) > 0);
        Assert.Equal(-1, found.MoveEndpointByUnit(TextPatternRangeEndpoint.End, TextUnit.Character, -1));
        Assert.Equal("thre", found.GetText(-1));
        Assert.True(range.Clone().Compare(range));
        Assert.Null(text.DocumentRange.FindText("five", false, false));
        Assert.Equal(editor.Text, text.GetVisibleRanges().Single().GetText(-1));

        var value = (IValueProvider)peer.GetPattern(PatternInterface.Value);
        value.SetValue("new");
        Assert.Equal(("new", "new", true), (editor.Text, value.Value, editor.CanUndo));
        Assert.Equal("", range.GetText(-1)); // the text there is gone
        editor.IsReadOnly = true;
        Assert.Throws<ElementNotEnabledException>(() => value.SetValue("no"));
    });
}
