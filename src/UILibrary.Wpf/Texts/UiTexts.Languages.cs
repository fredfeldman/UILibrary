using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;

namespace UILibrary.Wpf;

// The translations of its own texts that the library brings along.
public static partial class UiTexts
{
    private const string LanguageFile = "texts.";
    private static readonly ConcurrentDictionary<string, IReadOnlyDictionary<string, string>> Ready = new(StringComparer.Ordinal);

    /// <summary>The languages that the library has its own texts in, besides English.</summary>
    public static IReadOnlyList<CultureInfo> BuiltInLanguages { get; } =
    [
        .. typeof(UiTexts).Assembly.GetManifestResourceNames().Where(n => n.StartsWith(LanguageFile, StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal))
            .Select(n => CultureOf(n[LanguageFile.Length..^".json".Length])).OfType<CultureInfo>().OrderBy(c => c.Name, StringComparer.Ordinal),
    ];

    /// <summary>
    /// The library's own texts in a language, with the English text as the key. Empty for English, and for a language that is not in <see cref="BuiltInLanguages"/>. <see cref="Load"/> takes them by itself. An app
    /// with its texts somewhere else uses this: <c>UiTexts.Use(UiTexts.GetTranslations("de"))</c>.
    /// </summary>
    /// <param name="language">Such as <c>de</c>. <c>de-AT</c> gets the texts of <c>de</c>. Null takes <see cref="ChosenLanguage"/>, or else the one that Windows shows.</param>
    public static IReadOnlyDictionary<string, string> GetTranslations(string? language = null)
    {
        for (var culture = CultureOf(language ?? ChosenLanguage) ?? CultureInfo.CurrentUICulture; culture.Name != ""; culture = culture.Parent)
            if (BuiltInLanguages.Contains(culture)) return Ready.GetOrAdd(culture.Name, Read);
        return ReadOnlyDictionary<string, string>.Empty;

        static IReadOnlyDictionary<string, string> Read(string name)
        {
            using var reader = new StreamReader(typeof(UiTexts).Assembly.GetManifestResourceStream($"{LanguageFile}{name}.json")!);
            return TextTable.Parse(name, reader.ReadToEnd()).Texts;
        }
    }

    /// <summary>
    /// A text that follows others in a sentence: "Service due" becomes "service due". German nouns keep their capital, and so does a text from a table whose language is not known.
    /// </summary>
    internal static string Inside(string text) => text.Length == 0 || Translate is not null && Language is "en" or "de" or ['d', 'e', '-', ..] ? text : char.ToLower(text[0], CultureInfo.CurrentCulture) + text[1..];
}
