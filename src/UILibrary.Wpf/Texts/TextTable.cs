using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace UILibrary.Wpf;

/// <summary>Something wrong with a translation, which the user would see.</summary>
public sealed record TextProblem(string Text, string Translation, string Message);

/// <summary>What <see cref="TextTable.UpdateFolder"/> did with one file.</summary>
/// <param name="Added">The new texts, which have no translation yet.</param>
/// <param name="Unused">Those that are not in the app any more.</param>
/// <param name="Missing">How many texts have no translation.</param>
public sealed record TextUpdate(string Path, string Language, IReadOnlyList<string> Added, IReadOnlyList<string> Unused, int Missing, IReadOnlyList<TextProblem> Problems);

/// <summary>
/// The texts of one language, with the English one as the key. An empty translation is one that is missing. In a file it is JSON: <c>{ "Search": "Suchen" }</c>, sorted, so that two versions compare well.
/// </summary>
public sealed class TextTable
{
    private static readonly JsonWriterOptions Layout = new() { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private readonly SortedDictionary<string, string> _texts = new(StringComparer.Ordinal);

    /// <param name="language">Such as <c>de</c> or <c>pt-BR</c>.</param>
    public TextTable(string language)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(language);
        (Language, Texts) = (language, new ReadOnlyDictionary<string, string>(_texts));
    }

    public string Language { get; }
    /// <summary>The file it came from or was saved to.</summary>
    public string? Path { get; private set; }
    public IReadOnlyDictionary<string, string> Texts { get; }
    /// <summary>Whether something changed since it was loaded or saved.</summary>
    public bool IsModified { get; private set; }

    /// <summary>The translation of an English text, or null when the text is not in the table. Setting null takes the text out.</summary>
    /// <remarks>A translation gets the blanks at the start and the end of the English text, which get lost easily and would let words run together.</remarks>
    public string? this[string text]
    {
        get => _texts.GetValueOrDefault(text);
        set
        {
            ArgumentNullException.ThrowIfNull(text);
            if (value is null) { IsModified |= _texts.Remove(text); return; }
            value = WithBlanksOf(text, value);
            if (_texts.TryGetValue(text, out var old) && old == value) return;
            _texts[text] = value;
            IsModified = true;
        }
    }

    /// <summary>The texts without a translation.</summary>
    public IReadOnlyList<string> Missing => [.. _texts.Where(t => t.Value == "").Select(t => t.Key)];

    /// <summary>Reads a file. The language is its name.</summary>
    /// <exception cref="InvalidDataException">The file is no list of texts.</exception>
    public static TextTable Load(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var table = Parse(System.IO.Path.GetFileNameWithoutExtension(path), File.ReadAllText(path));
        table.Path = path;
        return table;
    }

    internal static TextTable Parse(string language, string content)
    {
        var table = new TextTable(language);
        try
        {
            using var file = JsonDocument.Parse(content, new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            if (file.RootElement.ValueKind != JsonValueKind.Object) throw new InvalidDataException("The file has to be an object with a text for each English text.");
            foreach (var entry in file.RootElement.EnumerateObject())
            {
                if (entry.Value.ValueKind != JsonValueKind.String) throw new InvalidDataException($"The translation of \"{entry.Name}\" is no text.");
                table[entry.Name] = entry.Value.GetString();
            }
        }
        catch (JsonException e) { throw new InvalidDataException(e.Message, e); }
        table.IsModified = false;
        return table;
    }

    /// <summary>Writes the file. A file that was there stays whole when something goes wrong.</summary>
    /// <param name="path">Null writes to <see cref="Path"/>.</param>
    public void Save(string? path = null)
    {
        path ??= Path ?? throw new InvalidOperationException("Say where to save the texts. They did not come from a file.");
        using var content = new MemoryStream();
        using (var writer = new Utf8JsonWriter(content, Layout))
        {
            writer.WriteStartObject();
            foreach (var (text, translation) in _texts) writer.WriteString(text, translation);
            writer.WriteEndObject();
        }
        var full = System.IO.Path.GetFullPath(path);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        var draft = full + ".new";
        File.WriteAllText(draft, Encoding.UTF8.GetString(content.ToArray()).ReplaceLineEndings("\n") + "\n");
        File.Move(draft, full, overwrite: true);
        (Path, IsModified) = (path, false);
    }

    /// <summary>Looks for translations that do not work: places for values such as <c>{0}</c> that are missing or wrong.</summary>
    public IReadOnlyList<TextProblem> Check() => [.. _texts.Select(t => ProblemOf(t.Key, t.Value) is { } message ? new TextProblem(t.Key, t.Value, message) : null).OfType<TextProblem>()];

    /// <summary>What is wrong with one translation, or null. An empty one is not wrong.</summary>
    public static string? ProblemOf(string text, string translation)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(translation);
        if (translation == "") return null;
        // The kinds of files in a dialog, such as "Picture (*.png)|*.png". The dialog does not open with a wrong one.
        if (text.Contains("|*.", StringComparison.Ordinal))
        {
            var (kinds, others) = (text.Split('|'), translation.Split('|'));
            if (kinds.Length != others.Length || kinds.Where((_, i) => i % 2 == 1).Zip(others.Where((_, i) => i % 2 == 1)).Any(p => p.First != p.Second)) return UiTexts.Get("The signs | and the endings after them have to stay as they are");
        }
        // A text with other uses for braces.
        if (PlacesOf(text) is not { } wanted) return null;
        if (PlacesOf(translation) is not { } given) return wanted.Count > 0 ? UiTexts.Get("A brace is missing or has no number") : null;
        if (wanted.Count == 0) return given.Count > 0 ? UiTexts.Get("The English text has no place for a value") : null;
        if (wanted.Except(given).FirstOrDefault(-1) is >= 0 and var lost) return UiTexts.Format("{0} is missing", $"{{{lost}}}");
        return given.Except(wanted).FirstOrDefault(-1) is >= 0 and var extra ? UiTexts.Format("{0} is not in the English text", $"{{{extra}}}") : null;
    }

    /// <summary>The numbers in <c>{0}</c> and <c>{1:N0}</c>, or null when the braces do not fit together.</summary>
    private static SortedSet<int>? PlacesOf(string text)
    {
        var places = new SortedSet<int>();
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] is not ('{' or '}')) continue;
            if (i + 1 < text.Length && text[i + 1] == text[i]) { i++; continue; }
            var end = text[i] == '{' ? text.IndexOf('}', i) : -1;
            if (end < 0) return null;
            var place = text[(i + 1)..end];
            var digits = place.TakeWhile(char.IsAsciiDigit).Count();
            if (digits is 0 or > 4 || digits < place.Length && place[digits] is not (',' or ':')) return null;
            places.Add(int.Parse(place.AsSpan(0, digits), System.Globalization.CultureInfo.InvariantCulture));
            i = end;
        }
        try { _ = CompositeFormat.Parse(text); }
        catch (FormatException) { return null; }
        return places;
    }

    private static string WithBlanksOf(string text, string translation)
    {
        var own = translation.Trim(' ');
        if (own == "" || text.Trim(' ') == "") return own;
        return text[..(text.Length - text.TrimStart(' ').Length)] + own + text[text.TrimEnd(' ').Length..];
    }

    /// <summary>
    /// Brings the files of a folder up to date with an app: adds new texts with an empty translation, and makes files for new languages. Translations stay. The texts of the library are added for a language that
    /// it does not have itself, see <see cref="UiTexts.BuiltInLanguages"/>.
    /// </summary>
    /// <param name="texts">The texts of the app, such as those that <see cref="TextScanner.Find"/> found.</param>
    /// <param name="languages">More languages than those that have a file.</param>
    /// <param name="removeUnused">Also takes out what is not in the app any more, with its translation.</param>
    public static IReadOnlyList<TextUpdate> UpdateFolder(string folder, IEnumerable<string> texts, IEnumerable<string>? languages = null, bool removeUnused = false) =>
        Update(folder, texts, languages ?? [], removeUnused, save: true);

    /// <summary>Tells what <see cref="UpdateFolder"/> would do, and changes nothing. New texts count as missing.</summary>
    public static IReadOnlyList<TextUpdate> CheckFolder(string folder, IEnumerable<string> texts) => Update(folder, texts, [], false, save: false);

    private static List<TextUpdate> Update(string folder, IEnumerable<string> texts, IEnumerable<string> languages, bool removeUnused, bool save)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(texts);
        var all = new SortedSet<string>(texts.Concat(UiTexts.BuiltIn), StringComparer.Ordinal);
        var names = languages.Select(l => UiTexts.CultureOf(l)?.Name ?? throw new ArgumentException($"There is no language \"{l}\".", nameof(languages)));
        if (Directory.Exists(folder)) names = names.Concat(Directory.EnumerateFiles(folder, "*.json").Select(System.IO.Path.GetFileNameWithoutExtension).Where(n => UiTexts.CultureOf(n) is not null).Select(n => n!));
        // Read all of them first, so that a damaged file leaves everything as it was.
        List<TextTable> tables = [.. names.Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)
            .Select(n => System.IO.Path.Combine(folder, n + ".json")).Select(p => File.Exists(p) ? Read(p) : new TextTable(System.IO.Path.GetFileNameWithoutExtension(p)) { Path = p, IsModified = true })];
        var result = new List<TextUpdate>();
        foreach (var table in tables)
        {
            // What the library has in this language needs no translation here. One that is here stays, and wins.
            var ready = UiTexts.GetTranslations(table.Language);
            foreach (var text in table.Missing.Where(ready.ContainsKey)) table[text] = null;
            List<string> added = [.. all.Where(t => !table._texts.ContainsKey(t) && !ready.ContainsKey(t))], unused = [.. table._texts.Keys.Where(t => !all.Contains(t))];
            foreach (var text in added) table[text] = "";
            if (removeUnused) foreach (var text in unused) table[text] = null;
            if (save && table.IsModified) table.Save();
            result.Add(new TextUpdate(table.Path!, table.Language, added, unused, table.Missing.Count, table.Check()));
        }
        return result;

        static TextTable Read(string path)
        {
            try { return Load(path); }
            catch (InvalidDataException e) { throw new InvalidDataException($"{System.IO.Path.GetFileName(path)}: {e.Message}", e); }
        }
    }
}
