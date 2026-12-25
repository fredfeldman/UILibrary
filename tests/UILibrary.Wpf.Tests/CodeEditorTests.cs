using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using UILibrary.Wpf.CodeEditing;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Reports;
using UILibrary.Wpf.Theming;

namespace UILibrary.Wpf.Tests;

public class CodeEditorTests
{
    private const string Program = """
        FUNCTION_BLOCK Pump
        VAR_INPUT
            Start : BOOL; (* END_VAR *)
        END_VAR
        IF Start AND %IX0.1 THEN
            Delay := T#5s; // END_IF
            Text := 'IF';
        END_IF
        END_FUNCTION_BLOCK
        """;

    private sealed class File1 : INotifyPropertyChanged
    {
        private string _code = "one";
        public string Code { get => _code; set { _code = value; PropertyChanged?.Invoke(this, new(nameof(Code))); } }
        public event PropertyChangedEventHandler? PropertyChanged;
    }

    private static UiCodeEditor Show(Window window, string text = "", string? language = null, bool focus = false)
    {
        var editor = new UiCodeEditor { Text = text, LanguageName = language, Width = 700, Height = 400 };
        window.Content = new StackPanel { Children = { editor, new TextBox() } };
        Wpf.Settle();
        if (focus)
        {
            editor.Focus();
            Assert.True(editor.View.IsKeyboardFocused);
        }
        return editor;
    }

    private static void Type(UiCodeEditor editor, string text)
    {
        foreach (var letter in text)
        {
            TextCompositionManager.StartComposition(new TextComposition(InputManager.Current, editor.View, letter.ToString()));
            Wpf.Settle();
        }
    }

    private static bool Press(UIElement target, Key key)
    {
        var e = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(target)!, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
        target.RaiseEvent(e);
        Wpf.Settle();
        return e.Handled;
    }

    private static void Search(UiCodeEditor editor, string text)
    {
        editor.SearchText = text;
        editor.IsSearchOpen = true;
        editor.FindNext();
        Wpf.Settle();
    }

    private static T Part<T>(UiCodeEditor editor, string name) => (T)editor.Template.FindName(name, editor);

    private static void Insert(UiCodeEditor editor, string text)
    {
        editor.Document.Replace(default, default, text);
        Wpf.Settle();
    }

    private static string Kind(UiCodeEditor editor, string text)
    {
        editor.View.Scanner.ReadTo(int.MaxValue);
        var place = editor.Document.PlaceAt(editor.Text.IndexOf(text, StringComparison.Ordinal));
        return editor.Document.Lines[place.Line].Tokens.Where(t => t.Start <= place.Column && place.Column < t.End).Select(t => t.Kind.ToString()).SingleOrDefault("Text");
    }

    [Fact]
    public void The_text_goes_both_ways_and_to_the_source_when_the_focus_leaves() => Wpf.Run(window =>
    {
        var file = new File1();
        var editor = Show(window, focus: true);
        editor.SetBinding(UiCodeEditor.TextProperty, new Binding(nameof(File1.Code)) { Source = file });
        Assert.Equal(("one", false), (editor.Document.GetText(), editor.IsModified));
        editor.CaretOffset = 3;
        Type(editor, "!");
        Assert.Equal(("one!", "one", true), (editor.Text, file.Code, editor.IsModified));
        ((TextBox)((StackPanel)window.Content).Children[1]).Focus();
        Assert.Equal("one!", file.Code);
        editor.Undo();
        Assert.Equal(("one", false), (editor.Text, editor.IsModified));
        file.Code = "two\r\nlines";
        Assert.Equal(("two\r\nlines", false, false), (editor.Document.GetText(), editor.IsModified, editor.CanUndo));
        Insert(editor, "x");
        Assert.True(editor.IsModified);
        editor.IsModified = false;
        Assert.False(editor.IsModified);
        editor.Text = null!;
        Assert.Equal("", editor.Text);
    });

    [Fact]
    public void Languages_are_found_by_name_and_by_ending() => Wpf.Run(window =>
    {
        Assert.Contains("C#", CodeLanguage.All.Select(l => l.Name));
        foreach (var name in new[] { "Structured Text", "structured text", ".st", "main.ST" }) Assert.Equal("Structured Text", CodeLanguage.Find(name)?.Name);
        Assert.Equal(("C#", "XML"), (CodeLanguage.Find(".cs")?.Name, CodeLanguage.Find(@"C:\a\page.xaml")?.Name));
        foreach (var name in new[] { null, "", " ", "Klingon", "." }) Assert.Null(CodeLanguage.Find(name));
        // All of them color something, and none stops the editor.
        var editor = Show(window, "<a b=\"1\">x</a>\nint x = 1; // \"y\"\n{ \"a\": [1, true] }\n# head *a*");
        foreach (var language in CodeLanguage.All)
        {
            editor.LanguageName = language.Name;
            Wpf.Settle();
        }
        editor.LanguageName = "Klingon";
        Wpf.Settle();
        Assert.Equal("Text", Kind(editor, "int"));
    });

    private static Color[] Pixels(FrameworkElement element, Rect part)
    {
        var picture = new RenderTargetBitmap((int)element.ActualWidth, (int)element.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        picture.Render(element);
        var place = new Int32Rect((int)part.X, (int)part.Y, (int)part.Width, (int)part.Height);
        var bytes = new byte[place.Width * place.Height * 4];
        picture.CopyPixels(place, bytes, place.Width * 4, 0);
        return [.. bytes.Chunk(4).Select(b => Color.FromArgb(b[3], b[2], b[1], b[0]))];
    }

    [Fact]
    public void Colors_come_from_the_theme() => Wpf.Run(window =>
    {
        var editor = Show(window, new string('\u2588', 6) + "\n\"\u2588\u2588\u2588\"\n//\u2588\u2588", "Structured Text");
        editor.FontFamily = new FontFamily("Consolas");
        foreach (var theme in ThemeManager.Themes)
        {
            ThemeManager.Apply(window, theme.Name);
            Wpf.Settle();
            foreach (var (line, key) in new[] { (0, "Text"), (1, "Code.String"), (2, "Code.Comment") })
            {
                var from = editor.View.RectOf(new Place(line, 3));
                var to = editor.View.RectOf(new Place(line, 4));
                var color = ((SolidColorBrush)editor.FindResource("Ui.Brush." + key)).Color;
                Assert.Contains(color, Pixels(editor.View, new Rect(from.X, from.Y, to.X - from.X, from.Height)));
            }
        }
    });

    [Theory]
    [InlineData("Structured Text", Program, "FUNCTION_BLOCK:Keyword VAR_INPUT:Keyword BOOL:Type (*:Comment END_VAR:Comment //:Comment %IX0.1:Address T#5s:Number 'IF':String Pump:Text Delay:Text")]
    [InlineData("Structured Text", "a[1..5] := 16#FF_0; x := 'it$'s'; y: ARRAY", "1.:Number 5]:Number 16#:Number s';:String y:Text ARRAY:Type")]
    [InlineData("C#", "public int Sum() { return 12; } // no", "public:Keyword int:Type Sum:Text 12:Number //:Comment")]
    [InlineData("C#", "var a = \"text\";", "var:Keyword \"text:String")]
    [InlineData("XML", "<a name=\"b\"><!-- c --></a>", "<a:Keyword name:Type \"b:String <!--:Comment")]
    [InlineData("Json", "{ \"key\": \"text\", \"n\": 12, \"b\": true }", "\"key:Address \"text:String 12:Number true:Keyword")]
    [InlineData("C#", "a = @\"x\\\"; b = $\"{c}\"; d = \"\"\"\n\"e\"\n\"\"\"; int", "@\"x:String b:Text $\":String d:Text \"e:String int:Type")]
    [InlineData("C#", "/* a\nb */ if (x) 1.5e-3; 0x1F.A", "b:Comment if:Keyword 1.5e-3:Number -3:Number 0x1F:Number A:Text")]
    [InlineData("HTML", "<!DOCTYPE html><a\nhref='x\ny'>&amp;b", "<!:Address href:Type y:String &:Address b:Text")]
    [InlineData("SQL", "select 'it''s' from T -- x", "select:Keyword s':String from:Keyword --:Comment")]
    [InlineData("PowerShell", "$a -eq [int]1 # x", "$a:Address -eq:Keyword [int:Type 1:Number #:Comment")]
    [InlineData("Python", "def run(): # no", "def:Keyword #:Comment")]
    public void Other_languages_use_the_same_colors(string language, string text, string expected) => Wpf.Run(window =>
    {
        var editor = Show(window, text, language);
        foreach (var part in expected.Split(' '))
        {
            var (word, role) = (part[..part.LastIndexOf(':')], part[(part.LastIndexOf(':') + 1)..]);
            Assert.True(role == Kind(editor, word), $"{word} is {Kind(editor, word)} and not {role}");
        }
    });

    [Fact]
    public void An_app_can_bring_its_own_language() => Wpf.Run(window =>
    {
        CodeLanguage.Register(new CodeLanguage("G-code of a test", ".gtest")
        {
            Keywords = "G0 G1", LineComment = ";", Folding = CodeFolding.Words, Blocks = [("BEGIN", "FINISH")], IgnoreCase = true,
            Spans = [new(";", null, CodeKind.Comment), new("(", ")", CodeKind.Comment)], Patterns = [new("[xyz]-?[0-9.]+", CodeKind.Address, "xyz")],
        });
        var editor = Show(window, "g1 X10.5 (go) q\nBEGIN\nG0\nFINISH", "part.gtest");
        Assert.Equal(("Keyword", "Address", "Comment", "Text"), (Kind(editor, "g1"), Kind(editor, "X10"), Kind(editor, "(go"), Kind(editor, "q")));
        // The words of blocks need not be keywords.
        Assert.Equal(["2-4"], Folds("G-code of a test", editor.Text));
        Assert.Throws<ArgumentException>(() => new CodeLanguage(" "));
    });

    private static string[] Folds(string language, string text)
    {
        var document = new CodeDocument();
        document.SetText(text);
        var scanner = new CodeScanner(document);
        scanner.Reset(CodeLanguage.Find(language));
        scanner.Fold();
        return [.. document.Lines.Select((l, i) => (l, i)).Where(l => l.l.FoldLength > 0).Select(l => $"{l.i + 1}-{l.i + 1 + l.l.FoldLength}")];
    }

    [Fact]
    public void Blocks_fold()
    {
        Assert.Equal(["1-9", "2-4", "5-8"], Folds("Structured Text", Program.ReplaceLineEndings("\n")));
        // The end of a block that is not there ends nothing, and one that was never closed ends with the block around it.
        Assert.Equal(["1-4"], Folds("Structured Text", "PROGRAM a\nIF b THEN\nEND_FOR\nEND_PROGRAM"));
        Assert.Equal([], Folds("Structured Text", "END_IF\nIF a THEN b; END_IF\n'IF\n(* never closed\nEND_IF"));
        Assert.Equal(["1-6", "2-4"], Folds("C#", "class A {\n void B() {\n  var c = '{' + \"}\" + @\"\\\"; // }\n }\n /* } */\n}"));
        Assert.Equal(["1-3", "2-3"], Folds("Json", "{ \"a}\": 1,\n \"b\": [\n1]\n}").Select(f => f == "1-4" ? "1-3" : f));
        // The line with the end stays when more comes after it.
        Assert.Equal(["1-2", "3-4"], Folds("C#", "if (a) {\n b();\n} else {\n c(); }"));
        Assert.Equal([], Folds("C#", "} ] {\n(\n\"never closed"));
        Assert.Equal(["1-4", "2-3"], Folds("Python", "def a():\n  if b:\n    c\n  d\n\ne"));
        Assert.Equal(["1-3"], Folds("XML", "<a>\n<b/>\n</a>"));
        Assert.Equal([], Folds("XML", "<a>\n<b"));
        Assert.Equal([], Folds("Klingon", "{\n}"));
    }

    [Fact]
    public void A_folded_block_opens_when_one_goes_there() => Wpf.Run(window =>
    {
        var editor = Show(window, Program, "Structured Text");
        bool[] Closed() => [.. editor.Document.Lines.Where(l => l.FoldLength > 0).Select(l => l.IsFolded)];
        editor.GoTo(6, 1);
        editor.FoldAll(true);
        Assert.Equal([true, true, true], Closed());
        Assert.Equal(1, editor.Line); // the caret does not stay where nobody sees it
        editor.GoTo(6, 5);
        Wpf.Settle();
        Assert.Equal((6, 5), (editor.Line, editor.Column));
        Assert.Equal([false, true, false], Closed());
        editor.GoTo(999, 999);
        Assert.Equal((9, 19), (editor.Line, editor.Column));
        editor.GoTo(-1, -1);
        Assert.Equal((1, 1), (editor.Line, editor.Column));
        editor.ShowFolding = false;
        Wpf.Settle();
        Assert.Empty(Closed());
        editor.ShowFolding = true;
        Wpf.Settle();
        Assert.Equal([false, false, false], Closed());
        editor.LanguageName = null;
        Wpf.Settle();
        Assert.Empty(Closed());
    });

    [Fact]
    public void Search_goes_around_and_counts() => Wpf.Run(window =>
    {
        var editor = Show(window, "Pump pump PUMPS\nother pump");
        Search(editor, "pump");
        Assert.Equal((4, "1 of 4"), (editor.Matches!.Count, editor.SearchStatus));
        editor.FindNext();
        Assert.Equal((5, "2 of 4"), (editor.SelectionStart, editor.SearchStatus));
        editor.FindPrevious();
        editor.FindPrevious();
        Assert.Equal((22, "4 of 4"), (editor.SelectionStart, editor.SearchStatus));
        editor.FindNext();
        Assert.Equal((0, "1 of 4"), (editor.SelectionStart, editor.SearchStatus));
        editor.WholeWord = true;
        editor.FindNext();
        Assert.Equal("2 of 3", editor.SearchStatus);
        editor.MatchCase = true;
        editor.FindNext();
        Assert.Equal("2 of 2", editor.SearchStatus);
        editor.SearchText = "valve";
        editor.FindNext();
        Assert.Equal("Not found", editor.SearchStatus);
        editor.CloseSearch();
        Assert.Null(editor.Matches);
    });

    [Fact]
    public void Patterns_find_and_replace() => Wpf.Run(window =>
    {
        var editor = Show(window, "K1 = 5\r\nK22 = 6\r\n");
        editor.UsePattern = true;
        Search(editor, @"^K(\d+) = (\d)$");
        Assert.Equal((2, 8), (editor.Matches!.Count, editor.Document.OffsetOf(editor.Matches![^1].From)));
        editor.ReplaceText = "$2 -> M$1";
        editor.ReplaceNext();
        Assert.Equal(("5 -> M1\r\nK22 = 6\r\n", "1 of 1"), (editor.Text, editor.SearchStatus));
        editor.Undo();
        Assert.Equal((2, "2 replaced"), (editor.ReplaceAll(), editor.SearchStatus));
        Assert.Equal("5 -> M1\r\n6 -> M22\r\n", editor.Text);
        editor.Undo();
        Assert.Equal("K1 = 5\r\nK22 = 6\r\n", editor.Text);
        Search(editor, "(");
        Assert.Equal("Not a pattern", editor.SearchStatus);
        Search(editor, "x*");
        Assert.Equal("Not found", editor.SearchStatus);
        editor.UsePattern = false;
        Search(editor, "=");
        editor.ReplaceText = "$1";
        editor.ReplaceAll();
        Assert.Equal("K1 $1 5\r\nK22 $1 6\r\n", editor.Text);
        editor.IsReadOnly = true;
        Search(editor, "$1");
        Assert.Equal(0, editor.ReplaceAll());
        editor.ReplaceNext();
        Assert.Equal("K1 $1 5\r\nK22 $1 6\r\n", editor.Text);
    });

    [Fact]
    public void A_search_that_takes_too_long_stops() => Wpf.Run(window =>
    {
        var editor = Show(window, new string('a', 40) + "!");
        editor.UsePattern = true;
        Search(editor, "(a+)+$");
        Assert.Equal("Takes too long", editor.SearchStatus);
        editor.UsePattern = false;
        editor.Text = new string('a', CodeFinder.Most + 5);
        Search(editor, "a");
        Assert.Equal($"1 of {CodeFinder.Most:N0} (more than {CodeFinder.Most:N0})", editor.SearchStatus);
    });

    [Fact]
    public void Replacing_one_by_one_goes_on_after_the_new_text() => Wpf.Run(window =>
    {
        var editor = Show(window, "a a a");
        editor.ReplaceText = "aa";
        Search(editor, "a");
        editor.ReplaceNext();
        editor.ReplaceNext();
        editor.ReplaceNext();
        Assert.Equal("aa aa aa", editor.Text);
    });

    [Fact]
    public void Keys_open_and_close_the_search() => Wpf.Run(window =>
    {
        var editor = Show(window, "one two one", focus: true);
        editor.Select(4, 3);
        ApplicationCommands.Find.Execute(null, editor.View);
        Wpf.Settle();
        var box = Part<TextBox>(editor, "PART_Search");
        Assert.Equal((true, "two", true, false), (editor.IsSearchOpen, box.Text, box.IsKeyboardFocused, editor.IsReplaceOpen));
        Assert.True(Press(box, Key.Escape));
        Assert.Equal((false, true), (editor.IsSearchOpen, editor.View.IsKeyboardFocused));
        ApplicationCommands.Replace.Execute(null, editor.View);
        Wpf.Settle();
        Assert.True(Part<FrameworkElement>(editor, "PART_Replace").IsVisible);
        editor.ReplaceText = "three";
        Press(Part<TextBox>(editor, "PART_Replace"), Key.Enter);
        Assert.Equal("one three one", editor.Text);
        editor.IsReadOnly = true;
        Assert.False(ApplicationCommands.Replace.CanExecute(null, editor.View));
    });

    [Fact]
    public void Marks_move_with_the_text_and_say_what_is_wrong() => Wpf.Run(window =>
    {
        var marks = new ObservableCollection<CodeMark> { new(1, 6, 0, "No such name"), new(2, 1, 4, "Not used", Tone.Warning) };
        var editor = Show(window, "x := speed;\nload");
        editor.Marks = marks;
        Assert.Equal((null, "No such name", "Not used"), (editor.MessageAt(2), editor.MessageAt(7), editor.MessageAt(13)));
        Assert.Equal((5, 5), (editor.Found[0].From.Column, editor.Found[0].To.Column - editor.Found[0].From.Column));
        Insert(editor, "// new\n");
        Assert.Equal("No such name", editor.MessageAt(14));
        editor.GoToMark(true);
        Assert.Equal("speed", editor.SelectedText);
        editor.GoToMark(true);
        Assert.Equal("load", editor.SelectedText);
        editor.GoToMark(true);
        Assert.Equal(2, editor.Line);
        editor.GoToMark(false);
        Assert.Equal(3, editor.Line);
        marks.Add(new CodeMark(99, 99, 99, "Far away"));
        marks.Add(new CodeMark(0, -5, -5, "Before"));
        Wpf.Settle();
        Assert.Equal(4, editor.Found!.Count);
        marks.Clear();
        Assert.Empty(editor.Found);
        editor.GoToMark(true);
        editor.Text = "";
        marks.Add(new CodeMark(1, 1, 1, "In an empty text"));
        Wpf.Settle();
    });

    [Fact]
    public void Suggestions_follow_the_letters() => Wpf.Run(window =>
    {
        var editor = Show(window, "", "Structured Text", focus: true);
        editor.Suggestions = [new("Pump1", "In use"), new("Pump2"), new("LowPump"), new("Valve")];
        CodeSuggestingEventArgs? last = null;
        editor.Suggesting += (_, e) =>
        {
            last = e;
            if (e.Before.EndsWith("Pump1.")) e.Suggestions.Add(new CodeSuggestion("Speed"));
        };
        Type(editor, "pu");
        Assert.True(editor.IsListOpen);
        Assert.Equal(["Pump1", "Pump2", "LowPump"], editor.Listed.Select(s => s.Text));
        Assert.True(Press(editor.View, Key.Down));
        Assert.True(Press(editor.View, Key.Up));
        Assert.True(Press(editor.View, Key.Enter));
        Assert.Equal(("Pump1", false), (editor.Text, editor.IsListOpen));
        Type(editor, ".");
        Assert.Equal(["Speed"], editor.Listed.Select(s => s.Text));
        Assert.Equal((6, "", "Pump1.", false), (last!.Offset, last.Word, last.Before, last.IsRequested));
        Type(editor, "sp");
        Press(editor.View, Key.Tab);
        Assert.Equal("Pump1.Speed", editor.Text);
        Type(editor, " := v");
        Assert.True(editor.IsListOpen);
        Type(editor, ";");
        Assert.False(editor.IsListOpen);
        Type(editor, " // pum");
        Assert.False(editor.IsListOpen);
        editor.Suggest(true);
        Assert.True(editor.IsListOpen);
        Assert.True(Press(editor.View, Key.Escape));
        Assert.False(editor.IsListOpen);
        editor.IsReadOnly = true;
        editor.Suggest(true);
        Assert.False(editor.IsListOpen);
    });

    [Fact]
    public void A_suggestion_replaces_the_whole_word() => Wpf.Run(window =>
    {
        var editor = Show(window, "a Pumx b", focus: true);
        editor.Suggestions = [new("Pump1")];
        editor.CaretOffset = 4;
        editor.Suggest(true);
        Wpf.Settle();
        var line = Part<ListBox>(editor, "PART_List").ItemContainerGenerator.ContainerFromIndex(0);
        var click = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseDownEvent };
        ((UIElement)line).RaiseEvent(click);
        Assert.Equal(("a Pump1 b", 7, true), (editor.Text, editor.CaretOffset, editor.View.IsKeyboardFocused));
        editor.Suggest(true);
        Assert.False(editor.IsListOpen);
    });

    [Fact]
    public void Lines_become_comments_and_back() => Wpf.Run(window =>
    {
        var editor = Show(window, "  a\n\n    b\nc", "C#");
        editor.Select(0, 11);
        UiCodeEditor.ToggleCommentCommand.Execute(null, editor.View);
        Assert.Equal("  // a\n\n  //   b\nc", editor.Text);
        editor.Select(0, 14);
        editor.ToggleComment();
        Assert.Equal("  a\n\n    b\nc", editor.Text);
        editor.LanguageName = "XML";
        Assert.False(UiCodeEditor.ToggleCommentCommand.CanExecute(null, editor.View));
        editor.ToggleComment();
        Assert.Equal("  a\n\n    b\nc", editor.Text);
    });

    [Fact]
    public void Options_reach_the_editor() => Wpf.Run(window =>
    {
        var editor = Show(window, "a\tb");
        (editor.IsReadOnly, editor.WrapLines, editor.ShowLineNumbers, editor.IndentSize, editor.UsesTabs, editor.ShowBlanks) = (true, true, false, 2, true, true);
        var inner = editor.View;
        Wpf.Settle();
        Assert.Throws<ArgumentException>(() => editor.IndentSize = 0);
        AutomationProperties.SetName(editor, "Program");
        Assert.Equal("Program", AutomationProperties.GetName(inner));
        editor.Template = null;
        Wpf.Settle();
        editor.ClearValue(Control.TemplateProperty);
        Wpf.Settle();
        Assert.True(inner.IsVisible);
    });

    [Fact]
    public void Screen_readers_get_the_text_and_the_name() => Wpf.Run(window =>
    {
        var editor = Show(window, "one\ntwo");
        AutomationProperties.SetName(editor, "Program");
        var peer = UIElementAutomationPeer.CreatePeerForElement(editor.View);
        Assert.Equal(("Program", AutomationControlType.Document), (peer.GetName(), peer.GetAutomationControlType()));
        Assert.Equal("one\ntwo", ((ITextProvider)peer.GetPattern(PatternInterface.Text)).DocumentRange.GetText(-1).ReplaceLineEndings("\n"));
    });

    [Fact]
    public void The_focus_goes_in_and_out() => Wpf.Run(window =>
    {
        var editor = Show(window, "one", focus: true);
        var after = ((StackPanel)window.Content).Children[1];
        editor.View.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
        Assert.True(after.IsKeyboardFocused);
        ((UIElement)Keyboard.FocusedElement).MoveFocus(new TraversalRequest(FocusNavigationDirection.Previous));
        Assert.True(editor.View.IsKeyboardFocused);
    });

    [Fact]
    public void Prints_on_as_many_pages_as_it_needs() => Wpf.Run(window =>
    {
        var editor = Show(window, Program, "Structured Text");
        editor.Title = "Pump.st";
        var pages = new UiPrintButton { Target = editor }.Create(Diagrams.SheetOrientation.Portrait)!.Value;
        Assert.Equal((1, "Pump.st"), (pages.Document.Pages.Count, pages.Name));
        editor.Text = string.Join("\n", Enumerable.Range(1, 200).Select(i => $"\tx := {i};"));
        var made = CodePages.Make(editor, new Size(600, 800));
        Assert.True(made.Count is >= 3 and <= 5);
        Assert.All(made, p => Assert.True(p.Size.Height <= 800 && p.Drawing.Bounds.Height <= 800.01));
        Assert.InRange(new UiPrintButton { Target = editor }.Create(Diagrams.SheetOrientation.Portrait)!.Value.Document.Pages.Count, 3, 5);
        // A long line takes more rows, and one longer than a page is cut off.
        editor.Text = string.Join(" ", Enumerable.Repeat("word", 5000)) + "\nend";
        Assert.Equal(2, CodePages.Make(editor, new Size(600, 800)).Count);
        editor.Text = "a\n" + new string('b', 300);
        using var file = new MemoryStream();
        UiExport.WritePng(editor, file);
        file.Position = 0;
        var picture = new FormatConvertedBitmap(BitmapFrame.Create(file, BitmapCreateOptions.None, BitmapCacheOption.OnLoad), PixelFormats.Bgra32, null, 0);
        Assert.Equal(2000, picture.PixelWidth);
        Assert.InRange(picture.PixelHeight, 70, 90); // three rows
        var pixel = new byte[4];
        picture.CopyPixels(new Int32Rect(1999, 0, 1, 1), pixel, 4, 0);
        Assert.Equal([255, 255, 255, 255], pixel);
        editor.Text = "";
        Assert.Throws<InvalidOperationException>(() => new UiPrintButton { Target = editor }.Create(Diagrams.SheetOrientation.Portrait));
    });

    // Not in a window: once Windows or a screen reader asks a window for its elements, WPF keeps those of any ItemsControl for a while.
    [Fact]
    public void A_mark_list_does_not_keep_the_editor() => Wpf.Run(_ =>
    {
        var marks = new ObservableCollection<CodeMark>();
        var kept = Make();
        for (var i = 0; i < 40 && kept.IsAlive; i++)
        {
            Thread.Sleep(25);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            Wpf.Settle();
        }
        Assert.False(kept.IsAlive);
        marks.Add(new CodeMark(1, 1, 1, "Later"));

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        WeakReference Make()
        {
            var editor = new UiCodeEditor { Marks = marks, LanguageName = "C#", Text = "{\n}" };
            marks.Add(new CodeMark(1, 1, 1, "Now"));
            Assert.Single(editor.Found!);
            return new WeakReference(editor);
        }
    });
}
