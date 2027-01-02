using System.Globalization;
using System.IO;
using System.Windows.Controls;
using System.Windows.Input;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Reports;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Tests;

public sealed class TranslationTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("uilibrary-texts-").FullName;
    private readonly string _choice = UiTexts.ChoiceFile;

    public TranslationTests() => UiTexts.ChoiceFile = Path.Combine(_folder, "own", "language.txt");

    public void Dispose()
    {
        UiTexts.Load(Path.Combine(_folder, "nothing"));
        (UiTexts.Translate, UiTexts.RecordsMissing, UiTexts.ChoiceFile) = (null, false, _choice);
        Directory.Delete(_folder, recursive: true);
    }

    private string Write(string name, string content)
    {
        var path = Path.Combine(_folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    // ---- Files ----

    [Fact]
    public void AFileKeepsItsTexts()
    {
        var table = new TextTable("de") { ["Search"] = "Suchen", ["{0} of {1}"] = "{0} von {1}", ["Say \"yes\"\nor <no>"] = "Sag „ja“\noder <nein>", ["Next page"] = "" };
        Assert.True(table.IsModified);
        var path = Path.Combine(_folder, "new", "de.json");
        table.Save(path);
        Assert.False(table.IsModified);
        var read = TextTable.Load(path);
        Assert.Equal(("de", false), (read.Language, read.IsModified));
        Assert.Equal(table.Texts, read.Texts);
        Assert.Equal(["Next page"], read.Missing);
        // People read it and compare its versions.
        Assert.Contains("  \"Search\": \"Suchen\"", File.ReadAllText(path));
        Assert.Contains("„ja“\\noder <nein>", File.ReadAllText(path));
        Assert.Equal([path], Directory.GetFiles(Path.GetDirectoryName(path)!));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("{ \"Search\": 5 }")]
    [InlineData("{ \"Search\": ")]
    public void ADamagedFileIsNoList(string content) => Assert.Throws<InvalidDataException>(() => TextTable.Load(Write("de.json", content)));

    [Fact]
    public void ATranslationGetsTheBlanksOfTheEnglishText()
    {
        var table = new TextTable("de") { [" of "] = "von", ["Search"] = " Suchen " };
        Assert.Equal((" von ", "Suchen"), (table[" of "], table["Search"]));
        table[" of "] = " ";
        Assert.Equal("", table[" of "]);
    }

    [Theory]
    [InlineData("{0} of {1}", "{1}: {0}", true)]
    [InlineData("{0} of {1}", "", true)]
    [InlineData("{0:N0} rows", "{0} Zeilen", true)]
    [InlineData("{0} of {1}", "{0} von", false)]
    [InlineData("{0} of {1}", "{0} von {2}", false)]
    [InlineData("{0} of {1}", "{0} von {1", false)]
    [InlineData("{0} of {1}", "{0} von {eins}", false)]
    [InlineData("{0} rows", "{0} Zeilen {1}", false)]
    [InlineData("Rows", "Zeilen {0}", false)]
    [InlineData("Rows in { }", "Zeilen in { }", true)]
    [InlineData("Picture (*.png)|*.png", "Bild (*.png)|*.png", true)]
    [InlineData("Picture (*.png)|*.png", "Bild (*.png)", false)]
    [InlineData("Picture (*.png)|*.png", "Bild (*.png)|*.bmp", false)]
    public void MistakesInPlacesAreFound(string text, string translation, bool isRight) => Assert.Equal(isRight, TextTable.ProblemOf(text, translation) is null);

    [Fact]
    public void TheTextsOfTheLibraryHaveNoMistake()
    {
        Assert.True(UiTexts.BuiltIn.Count > 700);
        Assert.All(UiTexts.BuiltIn, t => Assert.Null(TextTable.ProblemOf(t, t)));
    }

    [Fact]
    public void TheFileOfTheGalleryHasOneMistakeToShow()
    {
        var file = TextTable.Load(Path.Combine(DocsTests.Root, "samples", "UILibrary.Gallery", "Texts", "de.json"));
        Assert.Equal("{0:N0} drawings in {1}", Assert.Single(file.Check()).Text);
        Assert.Equal(["Start again", "{0:N0} drawings in {1}"], file.Texts.Keys.Except(UiTexts.BuiltIn));
        foreach (var language in UiTexts.BuiltInLanguages.Where(l => l.Name != "de"))
            Assert.Empty(TextTable.Load(Path.Combine(DocsTests.Root, "samples", "UILibrary.Gallery", "Texts", language.Name + ".json")).Check());
    }

    // ---- The languages of the library ----

    public static TheoryData<string> Languages => [.. UiTexts.BuiltInLanguages.Select(l => l.Name)];

    private static string[] PlacesOf(string text) => [.. System.Text.RegularExpressions.Regex.Matches(text, @"\{\d+[^}]*\}").Select(m => m.Value).Distinct().Order(StringComparer.Ordinal)];

    [Theory, MemberData(nameof(Languages))]
    public void TheLibraryHasAllItsTextsInALanguage(string language)
    {
        var path = Path.Combine(DocsTests.Root, "src", "UILibrary.Wpf", "Texts", "Languages", language + ".json");
        var file = TextTable.Load(path);
        // With the tool: dotnet run --project tools/Texts -- check src src/UILibrary.Wpf/Texts/Languages
        Assert.Empty(UiTexts.BuiltIn.Except(file.Texts.Keys));
        Assert.Empty(file.Texts.Keys.Except(UiTexts.BuiltIn));
        Assert.Empty(file.Missing);
        Assert.Empty(file.Check());
        Assert.All(file.Texts, t => Assert.Equal(PlacesOf(t.Key), PlacesOf(t.Value)));
        Assert.All(file.Texts, t => Assert.Equal(t.Key.Count(c => c == '_'), t.Value.Count(c => c == '_')));
        Assert.Equal(file.Texts, UiTexts.GetTranslations(language));
        var copy = Path.Combine(_folder, language + ".json");
        file.Save(copy);
        Assert.Equal(File.ReadAllText(path).ReplaceLineEndings(), File.ReadAllText(copy).ReplaceLineEndings());
    }

    [Theory, MemberData(nameof(Languages))]
    public void EachEntryOfTheMenuOfAPaneHasItsOwnKey(string language)
    {
        var texts = UiTexts.GetTranslations(language);
        string[][] menus =
        [
            ["_Left side", "_Right side", "_Top", "_Bottom", "_Center"],
            ["_Move to", "_Tab with", "Move _up", "Move _down", "Move l_eft", "Move _right", "Tab _earlier", "Tab _later", "_Float", "C_ollapse to the edge", "_Close"],
            ["_Move to", "_Tab with", "Move _up", "Move _down", "Move l_eft", "Move _right", "Tab _earlier", "Tab _later", "D_ock", "_Keep open", "_Close"],
        ];
        Assert.All(menus, menu => Assert.Distinct(menu.Select(t => char.ToUpperInvariant(texts[t][texts[t].IndexOf('_') + 1]))));
    }

    [Fact]
    public void TheLibraryFillsWhatTheAppDoesNotTranslate()
    {
        Assert.Equal(["da", "de", "es", "fr"], UiTexts.BuiltInLanguages.Select(l => l.Name));
        Write("de.json", """{ "Search": "Finden", "Start the pump": "Pumpe starten" }""");
        Write("fr.json", "{}");
        Write("sv.json", "{}");
        Assert.Equal("de", UiTexts.Load(_folder, "de-CH"));
        Assert.Equal(("Finden", "Pumpe starten", "Speichern"), (UiTexts.Get("Search"), UiTexts.Get("Start the pump"), UiTexts.Get("Save")));
        Assert.Equal(("fr", "Enregistrer"), (UiTexts.Load(_folder, "fr"), UiTexts.Get("Save")));
        Assert.Equal(("sv", "Save"), (UiTexts.Load(_folder, "sv"), UiTexts.Get("Save")));
        // An app without Spanish stays in English as a whole.
        Assert.Equal(("en", "Save"), (UiTexts.Load(_folder, "es"), UiTexts.Get("Save")));
    }

    [Fact]
    public void AnAppWithItsTextsSomewhereElseTakesThoseOfTheLibrary()
    {
        Assert.Same(UiTexts.GetTranslations("de"), UiTexts.GetTranslations("de-AT"));
        Assert.Empty(UiTexts.GetTranslations("en"));
        Assert.Empty(UiTexts.GetTranslations("sv"));
        UiTexts.ChosenLanguage = "da";
        UiTexts.Use(UiTexts.GetTranslations());
        Assert.Equal("Gem", UiTexts.Get("Save"));
    }

    [Theory]
    [InlineData("de", "320 h, Wartung fällig")]
    [InlineData("es", "320 h, mantenimiento pendiente")]
    [InlineData("sv", "320 h, service due")]
    public void AWordInsideASentenceKeepsTheCapitalOfAGermanNoun(string language, string words) => Wpf.Run(_ =>
    {
        Write(language + ".json", "{}");
        UiTexts.Load(_folder, language);
        Assert.Equal(words, new UILibrary.Wpf.Instruments.UiRunCounter { Hours = 320, ServiceInterval = 320 }.Description);
    });

    [Fact]
    public void AnAlarmAndATimelineAreShownInTheLanguageOfTheApp() => Wpf.Run(window =>
    {
        UiTexts.Use(UiTexts.GetTranslations("de"));
        var record = new UILibrary.Wpf.Instruments.AlarmRecord("P", UILibrary.Wpf.Instruments.AlarmSeverity.Warning, DateTime.UnixEpoch);
        Assert.Equal("Warnung", record.SeverityText);

        var track = new UILibrary.Wpf.Instruments.StateTrack("M1");
        track.Add(DateTime.UnixEpoch, "Fault");
        var timeline = new UILibrary.Wpf.Instruments.UiStateTimeline { Tracks = { track } };
        Assert.StartsWith("M1 Störung", timeline.Description);

        var text = new TextBlock();
        window.Content = text;
        var source = new UILibrary.Data.PointSource();
        UILibrary.Wpf.LiveData.Live.SetSource(text, source);
        UILibrary.Wpf.LiveData.Live.SetPoint(text, "Pressure");
        Assert.Equal(("Kein Signal", "Es gibt keinen Punkt „Pressure“"), (text.Text, text.ToolTip));
    });

    // ---- The language of the app ----

    [Fact]
    public void ALanguageFallsBackToItsParentAndThenToEnglish()
    {
        Write("de.json", """{ "Search": "Suchen", "Save": "Speichern", "{0} of {1}": "{0} von", "Print": "" }""");
        Write("de-AT.json", """{ "Search": "Finden" }""");
        Assert.Equal("de-AT", UiTexts.Load(_folder, "de-AT"));
        Assert.Equal(("Finden", "Speichern", "Drucken"), (UiTexts.Get("Search"), UiTexts.Get("Save"), UiTexts.Get("Print")));
        // One with a mistake is left out.
        Assert.Equal("{0} von {1}", UiTexts.Get("{0} of {1}"));
        Assert.Equal(("de", "Suchen"), (UiTexts.Load(_folder, "de-CH"), UiTexts.Get("Search")));
        Assert.Equal(("en", "Search"), (UiTexts.Load(_folder, "fr"), UiTexts.Get("Search")));
        Assert.Null(UiTexts.LoadProblem);
    }

    [Fact]
    public void TheChoiceOfTheUserIsTaken()
    {
        Write("de.json", """{ "Search": "Suchen" }""");
        Assert.Null(UiTexts.ChosenLanguage);
        Assert.Equal("en", UiTexts.Load(_folder));
        UiTexts.ChosenLanguage = "de";
        Assert.Equal(("de", "de"), (UiTexts.ChosenLanguage, UiTexts.Load(_folder)));
        Assert.Throws<ArgumentException>(() => UiTexts.ChosenLanguage = "no language");
        UiTexts.ChosenLanguage = null;
        Assert.Null(UiTexts.ChosenLanguage);
        UiTexts.ChosenLanguage = null;
        Write("own/language.txt", "?");
        Assert.Null(UiTexts.ChosenLanguage);
    }

    [Fact]
    public void ADamagedFileLeavesEnglish()
    {
        Write("de.json", "{");
        Assert.Equal("en", UiTexts.Load(_folder, "de"));
        Assert.StartsWith("de.json: ", UiTexts.LoadProblem);
        Assert.Equal("Search", UiTexts.Get("Search"));
    }

    [Fact]
    public void TheFolderHasTheLanguages()
    {
        foreach (var name in new[] { "de", "pt-BR", "notes" }) Write(name + ".json", "{}");
        Assert.Equal(["de", "en", "pt-BR"], UiTexts.FindLanguages(_folder).Select(c => c.Name).Order(StringComparer.Ordinal));
        Assert.Equal(["en"], UiTexts.FindLanguages(Path.Combine(_folder, "nothing")).Select(c => c.Name));
    }

    [Fact]
    public void TextsWithoutATranslationAreRemembered()
    {
        Write("de.json", """{ "Search": "Suchen" }""");
        UiTexts.Load(_folder, "de");
        UiTexts.Get("A text before");
        UiTexts.RecordsMissing = true;
        UiTexts.Get("Search");
        UiTexts.Get("A text after");
        Assert.Contains("A text after", UiTexts.GetMissing());
        Assert.DoesNotContain("Search", UiTexts.GetMissing());
        Assert.DoesNotContain("A text before", UiTexts.GetMissing());
    }

    // ---- The texts in the source ----

    [Theory]
    [InlineData("{ui:Text Search}", "Search")]
    [InlineData("{ui:Text Next page}", "Next page")]
    [InlineData("{t:Text 'Don\\'t save'}", "Don't save")]
    [InlineData("{ui:Text Text='Next page'}", "Next page")]
    [InlineData("{ui:Text '\\{0\\} more'}", "{0} more")]
    [InlineData("{ui:Text 'Save &amp; close'}", "Save & close")]
    public void TheScannerReadsXaml(string xaml, string text) => Assert.Equal([text], TextScanner.InXaml($"<Button Content=\"{xaml}\" /><!-- {{ui:Text Old}} -->"));

    [Theory]
    [InlineData("""UiTexts.Get("Search")""", "Search")]
    [InlineData("""UiTexts.Get( "Say \"yes\"\n\u00e4" )""", "Say \"yes\"\nä")]
    [InlineData(""""UiTexts.Get(@"C:\ ""x""")"""", "C:\\ \"x\"")]
    [InlineData("""UiTexts.Format("{0} of {1}", a, b)""", "{0} of {1}")]
    [InlineData("""UiTexts.Fill($"{rows.Count(r => r.Name == "}"):N0} of {a[1]}{{x}}")""", "{0:N0} of {1}{{x}}")]
    [InlineData("""UiTexts.Fill($"{string.Join(':', a)} and {(b ? 1 : 2)}")""", "{0} and {1}")]
    public void TheScannerReadsCode(string code, string text) => Assert.Equal([text], TextScanner.InCode($"var x = {code};\n// UiTexts.Get(\"Old\")\n"));

    [Theory]
    [InlineData("UiTexts.Get(name)")]
    [InlineData("""UiTexts.Get("a" + b)""")]
    [InlineData("""UiTexts.Get("never ends""")]
    public void ATextThatOnlyTheAppKnowsIsTold(string code)
    {
        var unclear = new List<(int, string)>();
        Assert.Empty(TextScanner.InCode($"\n  {code}\n", (line, text) => unclear.Add((line, text))));
        Assert.Equal([(2, code)], unclear);
    }

    [Fact]
    public void TheScannerReadsTheFolderOfAnApp()
    {
        Write("app/Main.xaml", "<Button Content=\"{ui:Text Start}\" />");
        Write("app/Pages/Page.cs", "UiTexts.Get(\"Stop\"); UiTexts.Get(name);");
        Write("app/obj/Main.g.cs", "UiTexts.Get(\"Made\");");
        Write("app/notes.txt", "UiTexts.Get(\"Note\");");
        var found = TextScanner.Find(Path.Combine(_folder, "app"));
        Assert.Equal(["Start", "Stop"], found.Texts);
        Assert.EndsWith("Page.cs", Assert.Single(found.Unclear).Path);
    }

    [Fact]
    public void UpdatingAddsNewTextsAndKeepsTranslations()
    {
        var de = Write("texts/de.json", """{ "Start": "Los", "Old": "Alt", "Stop {0}": "Halt" }""");
        var folder = Path.GetDirectoryName(de)!;
        var before = File.ReadAllText(de);
        var check = Assert.Single(TextTable.CheckFolder(folder, ["Start", "Stop {0}", "Pause"]));
        Assert.Contains("Pause", check.Added);
        Assert.Equal(["Old"], check.Unused);
        Assert.Equal("Stop {0}", Assert.Single(check.Problems).Text);
        Assert.Equal(before, File.ReadAllText(de));

        var done = TextTable.UpdateFolder(folder, ["Start", "Stop {0}", "Pause"], ["sv", "de"]);
        Assert.Equal(["de", "sv"], done.Select(d => d.Language));
        Assert.Equal(UiTexts.BuiltIn.Union(["Start", "Stop {0}", "Pause"]).Count(), done[1].Missing);
        var table = TextTable.Load(de);
        Assert.Equal(("Los", "", "Alt"), (table["Start"], table["Pause"], table["Old"]));
        // The library has it in German, so nobody has to translate it again.
        Assert.Equal((null, 1), (table["Search"], done[0].Missing));

        var time = File.GetLastWriteTimeUtc(Path.Combine(folder, "sv.json"));
        Assert.Empty(TextTable.UpdateFolder(folder, ["Start", "Stop {0}", "Pause"], removeUnused: true)[1].Added);
        Assert.Null(TextTable.Load(de)["Old"]);
        Assert.Equal(time, File.GetLastWriteTimeUtc(Path.Combine(folder, "sv.json")));
        Assert.Throws<ArgumentException>(() => TextTable.UpdateFolder(folder, [], ["no language"]));
    }

    [Fact]
    public void ADamagedFileStopsTheUpdateBeforeAnyIsWritten()
    {
        Write("texts/fr.json", "{");
        var de = Write("texts/de.json", "{}");
        Assert.Contains("fr.json", Assert.Throws<InvalidDataException>(() => TextTable.UpdateFolder(Path.GetDirectoryName(de)!, ["Start"])).Message);
        Assert.Equal("{}", File.ReadAllText(de));
    }

    // ---- Controls ----

    [Fact]
    public void TheLanguageFieldStoresTheChoice() => Wpf.Run(window =>
    {
        Write("de.json", "{}");
        var field = new UiLanguageField { Folder = _folder };
        window.Content = field;
        Wpf.Settle();
        Assert.Equal(["As in Windows (English)", "Deutsch", "English"], field.Items.Cast<object>().Select(i => i.ToString()));
        Assert.Equal((0, false), (field.SelectedIndex, field.NeedsRestart));
        var chosen = 0;
        field.LanguageChosen += (_, _) => chosen++;
        field.SelectedIndex = 1;
        Assert.Equal(("de", true, 1), (UiTexts.ChosenLanguage, field.NeedsRestart, chosen));
        Assert.Equal("Shown after the next start of the program", field.HelperText);
        Assert.Equal(1, new UiLanguageField { Folder = _folder }.SelectedIndex);
        field.SelectedIndex = 0;
        Assert.Equal((null, false, null), (UiTexts.ChosenLanguage, field.NeedsRestart, field.HelperText));
    });

    private sealed class Editor : UiTranslationEditor
    {
        public string? File, Message;
        protected override string? AskForImportFile() => File;
        protected override void ShowImportMessage(string message) => Message = message;
        protected override void ShowSaveMessage(string message) => Message = message;
    }

    private Editor Show(System.Windows.Window window)
    {
        var editor = new Editor { Folder = _folder, Texts = ["Start", "Stop {0}", " of my "], Width = 900, Height = 500 };
        window.Content = editor;
        Wpf.Settle();
        return editor;
    }

    private static UiTranslationEditor.Row RowOf(UiTranslationEditor editor, string text) => editor.Items.OfType<UiTranslationEditor.Row>().Single(r => r.Text == text);

    [Fact]
    public void TheEditorShowsAndSavesTheTexts() => Wpf.Run(window =>
    {
        Write("de.json", """{ "Start": "Los", "Stop {0}": "Halt", "Old": "Alt" }""");
        Write("fr.json", "{}");
        var editor = Show(window);
        Assert.Equal("de", editor.Current!.Language);
        Assert.Equal(("Translated", "Mistake", "Missing"), (RowOf(editor, "Start").State, RowOf(editor, "Stop {0}").State, RowOf(editor, " of my ").State));
        Assert.Equal("Not used any more", RowOf(editor, "Old").Note);
        Assert.Contains("translated", editor.StatusText);
        Assert.Equal(("In the library", "Suchen", false), (RowOf(editor, "Search").State, RowOf(editor, "Search").Note, RowOf(editor, "Search").IsOpen));
        // The texts of the app come before those of the library.
        Assert.DoesNotContain(editor.Items.OfType<UiTranslationEditor.Row>().Take(3), r => UiTexts.BuiltIn.Contains(r.Text));
        Assert.False(editor.IsModified);

        editor.SetCell(RowOf(editor, " of my "), editor.Columns[1], "von meinen");
        Assert.Equal((true, " von meinen "), (editor.IsModified, RowOf(editor, " of my ").Translation));
        editor.TextLanguage = "fr";
        Assert.Equal("", RowOf(editor, "Start").Translation);
        editor.SetCell(RowOf(editor, "Start"), editor.Columns[1], "Départ");
        editor.TextLanguage = "de";
        Assert.Equal(" von meinen ", RowOf(editor, " of my ").Translation);

        Assert.True(ApplicationCommands.Save.CanExecute(null, editor));
        ApplicationCommands.Save.Execute(null, editor);
        Assert.Null(editor.Message);
        Assert.False(editor.IsModified);
        Assert.Equal((" von meinen ", "Départ"), (TextTable.Load(Path.Combine(_folder, "de.json"))[" of my "], TextTable.Load(Path.Combine(_folder, "fr.json"))["Start"]));
    });

    [Fact]
    public void TheEditorShowsOnlyOpenTexts() => Wpf.Run(window =>
    {
        Write("de.json", """{ "Start": "Los", "Stop {0}": "Halt" }""");
        var editor = Show(window);
        editor.OnlyOpen = true;
        Assert.Equal([" of my ", "Stop {0}"], editor.Items.OfType<UiTranslationEditor.Row>().Select(r => r.Text).Order(StringComparer.Ordinal));
        editor.SetCell(RowOf(editor, "Stop {0}"), editor.Columns[1], "Halt {0}");
        Assert.Equal("Translated", RowOf(editor, "Stop {0}").State);
        editor.Undo();
        Assert.Equal("Mistake", RowOf(editor, "Stop {0}").State);
    });

    [Fact]
    public void TheEditorAddsALanguage() => Wpf.Run(window =>
    {
        var editor = Show(window);
        Assert.Null(editor.Current);
        Assert.False(editor.CanImportRows);
        editor.AddLanguage("sv");
        Assert.Equal("sv", editor.Current!.Language);
        editor.SetCell(RowOf(editor, "Start"), editor.Columns[1], "Starta");
        Assert.True(editor.Save());
        Assert.Equal("Starta", TextTable.Load(Path.Combine(_folder, "sv.json"))["Start"]);
        Assert.Throws<ArgumentException>(() => editor.AddLanguage("no language"));
    });

    [Fact]
    public void ADamagedFileIsShownAsAMessage() => Wpf.Run(window =>
    {
        Write("de.json", "{");
        var editor = Show(window);
        Assert.Null(editor.Current);
        Assert.StartsWith("de.json: ", editor.EmptyText);
        Assert.Equal("{", File.ReadAllText(Path.Combine(_folder, "de.json")));
    });

    [Fact]
    public void AnImportFindsItsRowsByTheEnglishText() => Wpf.Run(window =>
    {
        Write("de.json", """{ "Start": "Los" }""");
        var editor = Show(window);
        editor.OnlyOpen = true;
        var count = editor.Items.Count;
        // Other order and other columns, blanks lost, one empty and one unknown.
        editor.File = Write("back.csv", "Translation,English\nvon meinen,of my\nHalt {0},Stop {0}\n,Search\nBeginnen,Start\nNeu,New one\n");
        UiTable.ImportCommand.Execute(null, editor);
        Assert.Contains("New one", editor.Message);
        Assert.Equal(count, editor.Items.Count);
        Assert.Equal((" von meinen ", "Halt {0}", "", "Beginnen"), (editor.Current![" of my "], editor.Current["Stop {0}"], editor.Current["Search"] ?? "", editor.Current["Start"]));
        editor.Undo();
        Assert.Equal(("Los", ""), (editor.Current["Start"], editor.Current["Stop {0}"]));

        editor.File = Write("same.csv", "English,Translation\nStart,Los\n");
        editor.Message = null;
        UiTable.ImportCommand.Execute(null, editor);
        Assert.Contains("no other translations", editor.Message);
    });

    [Fact]
    public void AnExportComesBack() => Wpf.Run(window =>
    {
        Write("de.json", """{ "Start": "Los", " of my ": "von meinen", "Line\nbreak": "Zeile\nUmbruch" }""");
        var editor = Show(window);
        foreach (var name in new[] { "out.xlsx", "out.csv" })
        {
            var path = Path.Combine(_folder, name);
            UiExport.Save(editor, path);
            var target = new Editor { Folder = Path.Combine(_folder, "target"), Texts = [.. editor.Texts!, "Line\nbreak"] };
            target.AddLanguage("de");
            target.ImportFile(path);
            Assert.Equal(("Los", " von meinen ", "Zeile\nUmbruch"), (target.Current!["Start"], target.Current[" of my "], target.Current["Line\nbreak"]));
        }
    });
}
