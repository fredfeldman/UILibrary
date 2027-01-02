using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Reflection;

namespace UILibrary.Wpf;

// The texts of a language from a file, and the language that the user chose.
public static partial class UiTexts
{
    private static readonly ConcurrentDictionary<string, bool> Untranslated = new(StringComparer.Ordinal);

    /// <summary>The language that <see cref="Load"/> took, such as <c>de</c>. <c>en</c> before that, and when there is no file for the language.</summary>
    public static string Language { get; private set; } = "en";

    /// <summary>Why <see cref="Load"/> could not read a file. The app goes on with the texts that it has.</summary>
    public static string? LoadProblem { get; private set; }

    /// <summary>
    /// Takes the texts from the files of a folder, one for each language with its name, such as <c>de.json</c> or <c>pt-BR.json</c>. A text that is not in <c>de-AT.json</c> comes from <c>de.json</c>.
    /// The texts of the library itself that are not in the files come from <see cref="BuiltInLanguages"/>, when the app has a file for the language: an empty one, <c>{}</c>, is enough.
    /// Call it in the constructor of the app. A translation with a mistake is left out, see <see cref="TextTable.Check"/>. A missing or damaged file leaves the English texts, see <see cref="LoadProblem"/>.
    /// </summary>
    /// <param name="folder">Next to the program when it is not a full path.</param>
    /// <param name="language">Null takes <see cref="ChosenLanguage"/>, or else the one that Windows shows.</param>
    /// <returns>The language, as in <see cref="Language"/>.</returns>
    public static string Load(string folder, string? language = null)
    {
        ArgumentNullException.ThrowIfNull(folder);
        (Language, LoadProblem) = ("en", null);
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var culture = CultureOf(language ?? ChosenLanguage) ?? CultureInfo.CurrentUICulture; culture.Name != ""; culture = culture.Parent)
        {
            var path = Path.Combine(FullPath(folder), culture.Name + ".json");
            if (!File.Exists(path)) continue;
            try
            {
                foreach (var (text, translation) in TextTable.Load(path).Texts) if (translation != "" && TextTable.ProblemOf(text, translation) is null) texts.TryAdd(text, translation);
                if (Language == "en") Language = culture.Name;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException) { LoadProblem = $"{Path.GetFileName(path)}: {e.Message}"; }
        }
        // Not for a language that the app itself does not have: half of the window would be in another one.
        if (Language != "en") foreach (var (text, translation) in GetTranslations(Language)) texts.TryAdd(text, translation);
        Translate = texts.Count == 0 ? null : text => texts.GetValueOrDefault(text);
        return Language;
    }

    /// <summary>The language that <see cref="Load"/> would take.</summary>
    internal static string LanguageFor(string folder, string? language)
    {
        for (var culture = CultureOf(language) ?? CultureInfo.CurrentUICulture; culture.Name != ""; culture = culture.Parent)
            if (File.Exists(Path.Combine(FullPath(folder), culture.Name + ".json"))) return culture.Name;
        return "en";
    }

    /// <summary>The languages with a file in a folder, and English, in the order of their own names.</summary>
    public static IReadOnlyList<CultureInfo> FindLanguages(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        folder = FullPath(folder);
        var names = Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*.json").Select(Path.GetFileNameWithoutExtension) : [];
        return [.. names.Append("en").Select(CultureOf).OfType<CultureInfo>().Distinct().OrderBy(c => c.NativeName, StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <summary>
    /// The language that the user chose, stored for the next start of the app. Null is the one that Windows shows. Setting it does not change the texts that are there: <see cref="Load"/> reads it.
    /// </summary>
    public static string? ChosenLanguage
    {
        get
        {
            try { return File.Exists(ChoiceFile) && File.ReadAllText(ChoiceFile).Trim() is { Length: > 0 } name && CultureOf(name) is not null ? name : null; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
        }
        set
        {
            if (value is not null && CultureOf(value) is null) throw new ArgumentException($"There is no language \"{value}\".", nameof(value));
            if (value is null) { File.Delete(ChoiceFile); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(ChoiceFile)!);
            File.WriteAllText(ChoiceFile, value);
        }
    }

    /// <summary>Where <see cref="ChosenLanguage"/> is stored. By default in the local data of the user, in a folder with the name of the app.</summary>
    public static string ChoiceFile
    {
        get;
        set
        {
            ArgumentException.ThrowIfNullOrEmpty(value);
            field = Path.GetFullPath(value);
        }
    } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Assembly.GetEntryAssembly()?.GetName().Name ?? "UILibrary", "language.txt");

    /// <summary>All texts of the library itself, for a translation.</summary>
    public static IReadOnlyList<string> BuiltIn => LibraryTexts.Value;

    private static readonly Lazy<IReadOnlyList<string>> LibraryTexts = new(() =>
    {
        using var reader = new StreamReader(typeof(UiTexts).Assembly.GetManifestResourceStream("texts.txt")!);
        var texts = new List<string>();
        while (reader.ReadLine() is { } line) texts.Add(line);
        return texts.AsReadOnly();
    });

    /// <summary>Remembers each text that has no translation when it is asked for, for <see cref="GetMissing"/>. It finds texts that are put together while the app runs, which <see cref="TextScanner"/> cannot.</summary>
    public static bool RecordsMissing { get; set; }

    /// <summary>The texts without a translation that were asked for since <see cref="RecordsMissing"/> was turned on.</summary>
    public static IReadOnlyList<string> GetMissing() => [.. Untranslated.Keys.Order(StringComparer.Ordinal)];

    private static string FullPath(string folder) => Path.Combine(AppContext.BaseDirectory, folder);

    internal static CultureInfo? CultureOf(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        try { return CultureInfo.GetCultureInfo(name, predefinedOnly: true); }
        catch (CultureNotFoundException) { return null; }
    }
}
