using System.IO;
using System.Runtime.CompilerServices;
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
        // And so are those in the default styles, which WPF keeps for all windows. An element without a parent finds these.
        var alone = new System.Windows.FrameworkElement();
        foreach (var type in typeof(UiTexts).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(System.Windows.FrameworkElement)))) alone.TryFindResource(type);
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
        var found = TextScanner.Find(Path.Combine(root, "src"));
        // Any other call has a key that the list cannot know. Those are the ones of UiTexts itself.
        Assert.All(found.Unclear, u => Assert.EndsWith("UiTexts.cs", u.Path, StringComparison.Ordinal));
        var texts = found.Texts;
        Assert.True(texts.Count > 700);

        var list = Path.Combine(root, "docs", "texts.txt");
        if (Environment.GetEnvironmentVariable("UILIBRARY_WRITE_TEXTS") == "1") File.WriteAllLines(list, texts);
        Assert.Equal(texts, File.ReadAllLines(list));
    }
}
