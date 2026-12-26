using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace UILibrary.Wpf;

/// <summary>A call whose text is only known while the app runs, such as <c>UiTexts.Get(name)</c>.</summary>
/// <param name="Line">From 1.</param>
public sealed record UnclearText(string Path, int Line, string Code);

/// <summary>What <see cref="TextScanner.Find"/> found.</summary>
/// <param name="Texts">Sorted, each once.</param>
public sealed record FoundTexts(IReadOnlyList<string> Texts, IReadOnlyList<UnclearText> Unclear);

/// <summary>
/// Finds the texts for a translation in the source code of an app: <c>{ui:Text 'Next page'}</c> in XAML, and <c>UiTexts.Get</c>, <c>Format</c> and <c>Fill</c> in C#.
/// </summary>
public static partial class TextScanner
{
    /// <summary>Reads all .xaml and .cs files in a folder and those below it, except bin, obj and folders that start with a point.</summary>
    public static FoundTexts Find(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        var (texts, unclear) = (new SortedSet<string>(StringComparer.Ordinal), new List<UnclearText>());
        Read(new DirectoryInfo(folder));
        return new FoundTexts([.. texts], unclear);

        void Read(DirectoryInfo place)
        {
            foreach (var file in place.EnumerateFiles().OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
            {
                if (file.Extension.Equals(".xaml", StringComparison.OrdinalIgnoreCase)) texts.UnionWith(InXaml(File.ReadAllText(file.FullName)));
                else if (file.Extension.Equals(".cs", StringComparison.OrdinalIgnoreCase))
                    texts.UnionWith(InCode(File.ReadAllText(file.FullName), (line, code) => unclear.Add(new UnclearText(file.FullName, line, code))));
            }
            // A link to a folder can lead in a circle.
            foreach (var inner in place.EnumerateDirectories().Where(d => d.Name is not ("bin" or "obj") && !d.Name.StartsWith('.') && !d.Attributes.HasFlag(FileAttributes.ReparsePoint)).OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase)) Read(inner);
        }
    }

    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex Comment();
    [GeneratedRegex(@"\{\w+:Text\s+(?:Text\s*=\s*)?(?:'(?<text>(?:\\.|[^'\\])*)'|(?<text>(?:\\.|[^'}\\])(?:\\.|[^}\\])*))\s*\}")]
    private static partial Regex Extension();
    [GeneratedRegex(@"\bUiTexts\s*\.\s*(?:Get|Format|Fill)\s*\(\s*")]
    private static partial Regex Call();

    internal static IEnumerable<string> InXaml(string xaml) =>
        Extension().Matches(Comment().Replace(xaml, "")).Select(m => Regex.Replace(WebUtility.HtmlDecode(m.Groups["text"].Value), @"\\(.)", "$1"));

    /// <summary>The keys in the calls, also of those inside the values of another.</summary>
    internal static IEnumerable<string> InCode(string code, Action<int, string>? unclear = null)
    {
        foreach (Match call in Call().Matches(code))
        {
            var start = code.LastIndexOf('\n', call.Index) + 1;
            if (code.AsSpan(start, call.Index - start).TrimStart().StartsWith("//")) continue;
            if (KeyAt(code, call.Index + call.Length) is { } key) yield return key;
            else if (unclear is not null)
            {
                var end = code.IndexOf('\n', call.Index);
                unclear(code.AsSpan(0, call.Index).Count('\n') + 1, code[start..(end < 0 ? code.Length : end)].Trim());
            }
        }
    }

    /// <summary>The text that starts here, or null when it is none that is known now.</summary>
    private static string? KeyAt(string code, int i)
    {
        var (isFilled, isPlain) = (false, false);
        for (; i < code.Length && code[i] is '$' or '@'; i++) { isFilled |= code[i] == '$'; isPlain |= code[i] == '@'; }
        if (i >= code.Length || code[i] != '"' || string.CompareOrdinal(code, i, "\"\"\"", 0, 3) == 0) return null;
        var (key, values) = (new StringBuilder(), 0);
        for (i++; i < code.Length; i++)
        {
            var c = code[i];
            if (c == '"')
            {
                if (isPlain && i + 1 < code.Length && code[i + 1] == '"') { key.Append('"'); i++; continue; }
                // Only a text by itself is the key, and not the first part of a sum.
                for (i++; i < code.Length && char.IsWhiteSpace(code[i]);) i++;
                return i < code.Length && code[i] is ')' or ',' ? key.ToString() : null;
            }
            if (c is '\r' or '\n' && !isPlain) return null;
            if (c == '\\' && !isPlain)
            {
                if (Escaped(code, ref i) is not { } letter) return null;
                key.Append(letter);
            }
            else if (c != '{' || !isFilled) key.Append(c);
            else if (i + 1 < code.Length && code[i + 1] == '{') { key.Append("{{"); i++; }
            else
            {
                // A value: only its width and format, after a comma or colon outside of brackets, are a part of the key.
                var (depth, format) = (0, -1);
                for (i++; i < code.Length && (depth > 0 || code[i] != '}'); i++)
                {
                    if (code[i] == '"') i = EndOfText(code, i);
                    else if (code[i] == '\'' && i + 2 < code.Length) i = code[i + 1] == '\\' ? code.IndexOf('\'', i + 3) is >= 0 and var end ? end : code.Length : code[i + 2] == '\'' ? i + 2 : i;
                    else if (code[i] is '(' or '[' or '{') depth++;
                    else if (code[i] is ')' or ']' or '}') depth--;
                    else if (code[i] is ':' or ',' && depth == 0 && format < 0) format = i;
                }
                if (i >= code.Length) return null;
                key.Append('{').Append(values++).Append(format < 0 ? "" : code[format..i]).Append('}');
            }
        }
        return null;
    }

    private static string? Escaped(string code, ref int i)
    {
        if (++i >= code.Length) return null;
        switch (code[i])
        {
            case 'n': return "\n";
            case 'r': return "\r";
            case 't': return "\t";
            case '0': return "\0";
            case 'u' when i + 4 < code.Length && ushort.TryParse(code.AsSpan(i + 1, 4), System.Globalization.NumberStyles.AllowHexSpecifier, null, out var letter):
                i += 4;
                return ((char)letter).ToString();
            case '\\' or '"' or '\'': return code[i].ToString();
            default: return null;
        }
    }

    /// <param name="start">The opening quote.</param>
    private static int EndOfText(string code, int start)
    {
        var isFilled = start > 0 && code[start - 1] == '$';
        var i = start + 1;
        for (; i < code.Length && code[i] != '"'; i++)
        {
            if (code[i] == '\\') i++;
            else if (isFilled && code[i] == '{')
                for (var depth = 1; depth > 0 && ++i < code.Length;)
                {
                    if (code[i] == '"') i = EndOfText(code, i);
                    else if (code[i] == '{') depth++;
                    else if (code[i] == '}') depth--;
                }
        }
        return i;
    }
}
