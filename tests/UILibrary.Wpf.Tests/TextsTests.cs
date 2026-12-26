using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Automation;
using System.Windows.Controls;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Table;
using UILibrary.Wpf.Theming;

namespace UILibrary.Wpf.Tests;

public sealed class TextsTests : IDisposable
{
    public void Dispose() => UiTexts.Translate = null;

    [Fact]
    public void ATextWithoutATranslationStaysEnglish()
    {
        UiTexts.Use(new Dictionary<string, string> { ["Search"] = "Suchen", ["{0} of {1}"] = "{0} von {1}", ["{0:N0} rows"] = "{0:N0} Zeilen", ["Next"] = "" });

        Assert.Equal("Suchen", UiTexts.Get("Search"));
        Assert.Equal("Print", UiTexts.Get("Print"));
        Assert.Equal("Next", UiTexts.Get("Next"));
        Assert.Equal("2 von 5", UiTexts.Format("{0} of {1}", 2, 5));
        Assert.Equal("1,200 Zeilen", UiTexts.Fill($"{1200:N0} rows"));
        Assert.Equal("Page 3", UiTexts.Fill($"Page {3}"));
    }

    [Fact]
    public void AMistakeInATranslationShowsTheEnglishText()
    {
        UiTexts.Use(new Dictionary<string, string> { ["{0} of {1}"] = "{0} von {2}", ["{0} found"] = "{0 gefunden" });

        Assert.Equal("2 of 5", UiTexts.Format("{0} of {1}", 2, 5));
        Assert.Equal("3 found", UiTexts.Fill($"{3} found"));
    }

    [Fact]
    public void ControlsShowTheTranslation() => Wpf.Run(window =>
    {
        // The texts of properties and commands are made once. Now, so that the other tests get the English ones.
        foreach (var type in typeof(UiTexts).Assembly.GetTypes().Where(t => !t.ContainsGenericParameters)) RuntimeHelpers.RunClassConstructor(type.TypeHandle);
        UiTexts.Translate = text => $"«{text}»";
        // The styles of a theme read their texts when they load.
        window.Resources.MergedDictionaries.Clear();
        window.Resources.MergedDictionaries.Add(new ThemeResources());
        var table = new UiTable { ItemsSource = new[] { new { Name = "a" }, new { Name = "b" } } };
        var picker = new UiDevicePicker { Library = new DeviceLibrary() };
        window.Content = new StackPanel { Children = { table, picker } };
        window.Show();
        Wpf.Settle();

        Assert.Equal("«2 rows»", table.StatusText.Replace("{0:N0}", "2", StringComparison.Ordinal));
        Assert.Contains(Wpf.Descendants(table).OfType<Button>(), b => AutomationProperties.GetName(b) == "«Export»");
        Assert.Contains(Wpf.Descendants(picker).OfType<TextBlock>(), t => t.Text == "«All makes»");
        Assert.Contains(Wpf.Descendants(picker).OfType<TextBlock>(), t => t.Text == "«Components»");
        Assert.Equal(UiDevicePicker.AllMakes, picker.Make);
    });

    // Translators work from this list. To write it anew: set UILIBRARY_WRITE_TEXTS=1 and run this test.
    [Fact]
    public void TheListForTranslatorsIsComplete()
    {
        var root = DocsTests.Root;
        var texts = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "src"), "*.*", SearchOption.AllDirectories))
        {
            var parts = Path.GetRelativePath(root, file).Split(Path.DirectorySeparatorChar);
            if (parts.Contains("obj") || parts.Contains("bin") || parts[^1] == "UiTexts.cs") continue;
            if (file.EndsWith(".cs", StringComparison.Ordinal)) texts.UnionWith(InCode(File.ReadAllText(file)));
            else if (file.EndsWith(".xaml", StringComparison.Ordinal))
                texts.UnionWith(Regex.Matches(File.ReadAllText(file), @"\{(?:t|ui):Text '((?:\\.|[^'\\])*)'\}").Select(m => System.Net.WebUtility.HtmlDecode(Regex.Replace(m.Groups[1].Value, @"\\(.)", "$1"))));
        }
        Assert.True(texts.Count > 700);

        var list = Path.Combine(root, "docs", "texts.txt");
        if (Environment.GetEnvironmentVariable("UILIBRARY_WRITE_TEXTS") == "1") File.WriteAllLines(list, texts);
        Assert.Equal(texts, File.ReadAllLines(list));
    }

    /// <summary>The keys in calls of Get, Format and Fill, also of those inside the values of another.</summary>
    private static IEnumerable<string> InCode(string code)
    {
        // Any other call has a key that the list cannot know.
        Assert.DoesNotMatch(@"UiTexts\.(?:Get|Format|Fill)\([^""$]", code);
        foreach (Match call in Regex.Matches(code, @"UiTexts\.(?:Get|Format|Fill)\((\$?)"""))
        {
            var (key, values) = (new StringBuilder(), 0);
            for (var i = call.Index + call.Length; code[i] != '"'; i++)
            {
                if (code[i] == '\\') key.Append(code[++i] switch { 'n' => '\n', var c => c });
                else if (code[i] != '{' || call.Groups[1].Length == 0) key.Append(code[i]);
                else
                {
                    // A value: only its format, after a colon outside of brackets, is a part of the key.
                    var (depth, format) = (0, -1);
                    for (i++; depth > 0 || code[i] != '}'; i++)
                    {
                        if (code[i] == '"') i = EndOfText(code, i);
                        else if (code[i] is '(' or '[' or '{') depth++;
                        else if (code[i] is ')' or ']' or '}') depth--;
                        else if (code[i] == ':' && depth == 0 && format < 0) format = i;
                    }
                    key.Append('{').Append(values++).Append(format < 0 ? "" : code[format..i]).Append('}');
                }
            }
            yield return key.ToString();
        }
    }

    /// <param name="start">The opening quote.</param>
    private static int EndOfText(string code, int start)
    {
        var isFilled = code[start - 1] == '$';
        var i = start + 1;
        for (; code[i] != '"'; i++)
        {
            if (code[i] == '\\') i++;
            else if (isFilled && code[i] == '{')
                for (var depth = 1; depth > 0;)
                {
                    i++;
                    if (code[i] == '"') i = EndOfText(code, i);
                    else if (code[i] == '{') depth++;
                    else if (code[i] == '}') depth--;
                }
        }
        return i;
    }
}
