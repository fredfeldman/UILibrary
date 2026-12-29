using System.Collections.Frozen;
using System.IO;
using System.Text.RegularExpressions;

namespace UILibrary.Wpf.CodeEditing;

/// <summary>What a part of the text is. Each has a color in the themes, such as <c>Ui.Brush.Code.Keyword</c>.</summary>
public enum CodeKind { Text, Keyword, Type, Number, String, Comment, Address }

/// <summary>Where a language has blocks that the user can close.</summary>
public enum CodeFolding
{
    None,
    /// <summary>From <c>{</c> to <c>}</c>, and from <c>[</c> to <c>]</c>.</summary>
    Brackets,
    /// <summary>Between the words in <see cref="CodeLanguage.Blocks"/>.</summary>
    Words,
    /// <summary>Lines that stand further in than the one above them, when that ends in a colon.</summary>
    Indents,
}

/// <summary>A comment, a text, or another part that goes from one sign to another.</summary>
/// <param name="End">Null when it goes to the end of the line.</param>
public sealed record CodeSpan(string Start, string? End, CodeKind Kind)
{
    /// <summary>The sign before one that does not end the span, such as a backslash.</summary>
    public char? Escape { get; init; }
    /// <summary>It can go over several lines. Any other span ends with its line.</summary>
    public bool IsMultiline { get; init; }
    /// <summary>Two ends right after each other do not end it.</summary>
    public bool DoublesEnd { get; init; }
    /// <summary>It can have others of its kind in it, and ends when all of them have. For one that is multiline.</summary>
    public bool IsNested { get; init; }
}

/// <summary>A regular expression for parts that are neither words nor spans.</summary>
/// <param name="FirstSigns">With what letters it can start. This makes it fast. Null for any.</param>
public sealed record CodePattern(string Pattern, CodeKind Kind, string? FirstSigns = null)
{
    internal Regex Regex { get; } = new(@"\G(?:" + Pattern + ")", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
}

/// <summary>
/// What the editor knows of a language: its words, comments and texts, and where it folds. Make one for a language of your own and give it to <see cref="Register"/>.
/// </summary>
public class CodeLanguage
{
    private static readonly List<CodeLanguage> Known = [.. CodeLanguages.All()];
    private FrozenDictionary<string, CodeKind>? _words;
    private FrozenDictionary<string, CodeKind>.AlternateLookup<ReadOnlySpan<char>> _lookup;
    private FrozenDictionary<string, string>? _starts, _ends;
    private CodeSpan[] _spans = [];

    /// <param name="extensions">The endings of its files, such as <c>.nc</c>.</param>
    public CodeLanguage(string name, params string[] extensions)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        (Name, Extensions) = (name, extensions);
    }

    public string Name { get; }
    public IReadOnlyList<string> Extensions { get; }
    /// <summary>Large and small letters are the same.</summary>
    public bool IgnoreCase { get; init; }
    /// <summary>Words of the language, with blanks between them.</summary>
    public string Keywords { get; init; } = "";
    /// <summary>Its own data types, with blanks between them.</summary>
    public string Types { get; init; } = "";
    public IReadOnlyList<CodeSpan> Spans { get; init; } = [];
    /// <summary>They go before spans and words.</summary>
    public IReadOnlyList<CodePattern> Patterns { get; init; } = [];
    /// <summary>Signs that are part of words, besides letters, digits and <c>_</c>.</summary>
    public string WordSigns { get; init; } = "";
    /// <summary>What makes a line a comment, for Ctrl+/. Null when there is no such thing.</summary>
    public string? LineComment { get; init; }
    public CodeFolding Folding { get; init; }
    /// <summary>For <see cref="CodeFolding.Words"/>: the word that starts a block, and the one that ends it. They are keywords too.</summary>
    public IReadOnlyList<(string Start, string End)> Blocks { get; init; } = [];
    /// <summary>Words between the start and the end of a block that stand as far out as these, such as <c>ELSE</c>, with blanks between them. For <see cref="CodeFolding.Words"/>.</summary>
    public string MiddleWords { get; init; } = "";
    /// <summary>Words of <see cref="Blocks"/> whose content does not stand further in, with blanks between them.</summary>
    public string FlatBlocks { get; init; } = "";

    /// <summary>All languages, by name.</summary>
    public static IReadOnlyList<CodeLanguage> All
    {
        get { lock (Known) return [.. Known.OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase)]; }
    }

    /// <summary>Adds a language for all editors. It takes the place of one with the same name. Do this before an editor uses it.</summary>
    public static void Register(CodeLanguage language)
    {
        ArgumentNullException.ThrowIfNull(language);
        lock (Known)
        {
            Known.RemoveAll(l => l.Name.Equals(language.Name, StringComparison.OrdinalIgnoreCase));
            Known.Insert(0, language); // its endings go before those of the others
        }
    }

    /// <summary>By name, or by the name or ending of a file, such as <c>.cs</c>. Null when there is none.</summary>
    public static CodeLanguage? Find(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        lock (Known)
        {
            if (Known.Find(l => l.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } language) return language;
            var ending = Path.GetExtension(name);
            return ending.Length < 2 ? null : Known.Find(l => l.Extensions.Contains(ending, StringComparer.OrdinalIgnoreCase));
        }
    }

    public override string ToString() => Name;

    private void Prepare()
    {
        var compare = IgnoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var words = new Dictionary<string, CodeKind>(compare);
        foreach (var word in Types.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)) words[word] = CodeKind.Type;
        foreach (var (start, end) in Blocks) (words[start], words[end]) = (CodeKind.Keyword, CodeKind.Keyword);
        foreach (var word in Keywords.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)) words[word] = CodeKind.Keyword;
        _starts = Blocks.ToFrozenDictionary(b => b.Start, b => b.End.ToUpperInvariant(), compare);
        _ends = Blocks.Select(b => b.End).Distinct(compare).ToFrozenDictionary(e => e, e => e.ToUpperInvariant(), compare);
        // The longest start wins: """ before "
        _spans = [.. Spans.Where(s => s.Start.Length > 0).OrderByDescending(s => s.Start.Length)];
        var made = words.ToFrozenDictionary(compare);
        _lookup = made.GetAlternateLookup<ReadOnlySpan<char>>();
        _words = made; // last, for another thread that looks whether all is ready
    }

    /// <summary>It finds blocks in a way of its own.</summary>
    internal virtual bool HasOwnFolds => false;
    /// <summary>Most of it is plain text, where a bracket or a tag can stand alone.</summary>
    internal virtual bool HasLooseText => Name is "Markdown" or "INI";

    private StringComparison Comparison => IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
    internal bool IsMiddle(ReadOnlySpan<char> word) => Has(MiddleWords, word);
    internal bool IsFlat(ReadOnlySpan<char> word) => Has(FlatBlocks, word);

    private bool Has(string words, ReadOnlySpan<char> word)
    {
        if (word.Length == 0) return false;
        foreach (var part in words.AsSpan().Split(' ')) if (words.AsSpan(part).Equals(word, Comparison)) return true;
        return false;
    }

    /// <summary>Whether the first thing in a text ends a block.</summary>
    internal bool StartsWithEnd(ReadOnlySpan<char> text)
    {
        text = text.TrimStart();
        if (text.Length == 0) return false;
        if (HasOwnFolds) return text.StartsWith("</");
        if (text[0] is ')' or ']' or '}') return !HasLooseText;
        var length = 0;
        while (length < text.Length && IsWord(text[length])) length++;
        foreach (var (_, end) in Blocks) if (text[..length].Equals(end, Comparison)) return true;
        return false;
    }

    /// <summary>Whether a line that leaves off this way goes on in the next one within a text, where each blank counts.</summary>
    internal virtual bool IsInText(CodeState state) => state.Span > 0 && _spans[state.Span - 1].Kind == CodeKind.String;

    /// <summary>Whether a comment or text goes to the end of the line although its end is missing, and may not go over lines.</summary>
    internal bool IsLeftOpen(string text, CodeToken token)
    {
        if (token.End != text.Length || _words is null) return false;
        var span = Array.Find(_spans, s => string.Compare(text, token.Start, s.Start, 0, s.Start.Length, Comparison) == 0);
        if (span is null || span.End is null || span.IsMultiline || span.Kind != token.Kind) return false;
        var depth = 0;
        EndOf(span, text, token.Start + span.Start.Length, Comparison, ref depth, out var isClosed);
        return !isClosed;
    }

    internal bool IsWord(char c) => char.IsLetterOrDigit(c) || c == '_' || WordSigns.Contains(c);

    /// <summary>Reads one line.</summary>
    /// <param name="state">How the line above leaves off.</param>
    /// <returns>How this one does.</returns>
    internal virtual CodeState Read(string text, CodeState state, List<CodeToken> tokens, List<FoldSign> signs)
    {
        if (_words is null) lock (this) if (_words is null) Prepare();
        var compare = IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var i = 0;
        if (state.Span > 0)
        {
            var depth = state.Depth;
            i = EndOf(_spans[state.Span - 1], text, 0, compare, ref depth, out var isClosed);
            Add(tokens, 0, i, _spans[state.Span - 1].Kind);
            if (!isClosed) return state with { Depth = depth };
        }
        while (i < text.Length)
        {
            var c = text[i];
            if (char.IsWhiteSpace(c)) { i++; continue; }
            if (Match(text, i, out var kind) is > 0 and var length)
            {
                Add(tokens, i, length, kind);
                i += length;
                continue;
            }
            var span = Array.FindIndex(_spans, s => string.Compare(text, i, s.Start, 0, s.Start.Length, compare) == 0);
            if (span >= 0)
            {
                var depth = 0;
                var end = EndOf(_spans[span], text, i + _spans[span].Start.Length, compare, ref depth, out var isClosed);
                Add(tokens, i, end - i, _spans[span].Kind);
                i = end;
                if (!isClosed && _spans[span].IsMultiline) return new CodeState(span + 1, depth);
                continue;
            }
            if (char.IsAsciiDigit(c))
            {
                var end = EndOfNumber(text, i);
                Add(tokens, i, end - i, CodeKind.Number);
                i = end;
                continue;
            }
            if (IsWord(c))
            {
                var end = i + 1;
                while (end < text.Length && IsWord(text[end])) end++;
                var word = text.AsSpan(i, end - i);
                if (_lookup.TryGetValue(word, out var what))
                {
                    Add(tokens, i, end - i, what);
                    if (Folding == CodeFolding.Words && what == CodeKind.Keyword)
                    {
                        var name = word.ToString();
                        if (_ends!.TryGetValue(name, out var closed)) signs.Add(new FoldSign(end, -1, closed));
                        else if (_starts!.TryGetValue(name, out var opened)) signs.Add(new FoldSign(i, 1, opened));
                    }
                }
                i = end;
                continue;
            }
            if (Folding == CodeFolding.Brackets && c is '{' or '[' or '}' or ']') signs.Add(c is '{' or '[' ? new FoldSign(i, 1, c == '{' ? "}" : "]") : new FoldSign(i + 1, -1, c == '}' ? "}" : "]"));
            i++;
        }
        if (Folding == CodeFolding.Indents && text.AsSpan().TrimStart() is { Length: > 0 } line && !(tokens.Count > 0 && tokens[0].Kind == CodeKind.Comment && tokens[0].Start == text.Length - line.Length))
        {
            var end = tokens.Count > 0 && tokens[^1].Kind == CodeKind.Comment ? tokens[^1].Start : text.Length;
            signs.Add(new FoldSign(text.Length - line.Length, text.AsSpan(0, end).TrimEnd().EndsWith(":") ? 1 : 0, ""));
        }
        return default;
    }

    private int Match(string text, int at, out CodeKind kind)
    {
        foreach (var pattern in Patterns)
        {
            if (pattern.FirstSigns is { } first && !first.Contains(text[at], StringComparison.OrdinalIgnoreCase)) continue;
            foreach (var found in pattern.Regex.EnumerateMatches(text, at))
            {
                kind = pattern.Kind;
                return found.Length;
            }
        }
        kind = default;
        return 0;
    }

    /// <param name="depth">How many others are open within the span.</param>
    private static int EndOf(CodeSpan span, string text, int from, StringComparison compare, ref int depth, out bool isClosed)
    {
        isClosed = false;
        if (span.End is not { Length: > 0 } end) return text.Length;
        for (var i = from; i < text.Length; i++)
        {
            if (text[i] == span.Escape) { i++; continue; }
            if (span.IsNested && string.Compare(text, i, span.Start, 0, span.Start.Length, compare) == 0)
            {
                depth++;
                i += span.Start.Length - 1;
                continue;
            }
            if (string.Compare(text, i, end, 0, end.Length, compare) != 0) continue;
            if (depth > 0)
            {
                depth--;
                i += end.Length - 1;
                continue;
            }
            if (span.DoublesEnd && string.Compare(text, i + end.Length, end, 0, end.Length, compare) == 0 && i + end.Length < text.Length) { i += 2 * end.Length - 1; continue; }
            isClosed = true;
            return i + end.Length;
        }
        return text.Length;
    }

    /// <summary>Also 0x1F, 1_000, 1.5e-3 and 10L.</summary>
    private static int EndOfNumber(string text, int from)
    {
        var i = from + 1;
        var isHex = i < text.Length && text[from] == '0' && text[i] is 'x' or 'X';
        while (i < text.Length)
        {
            var c = text[i];
            var isPoint = c == '.' && i + 1 < text.Length && char.IsAsciiDigit(text[i + 1]) && !isHex;
            var isSign = c is '+' or '-' && !isHex && text[i - 1] is 'e' or 'E' && i + 1 < text.Length && char.IsAsciiDigit(text[i + 1]);
            if (!char.IsAsciiLetterOrDigit(c) && c != '_' && !isPoint && !isSign) break;
            i++;
        }
        return i;
    }

    internal static void Add(List<CodeToken> tokens, int start, int length, CodeKind kind)
    {
        if (length > 0 && kind != CodeKind.Text) tokens.Add(new CodeToken(start, length, kind));
    }
}

/// <summary>How a line leaves off. 0 is plain code, any other number is for the language to know.</summary>
/// <param name="Depth">How many others are open within the span.</param>
internal readonly record struct CodeState(int Span, int Depth = 0);

internal readonly record struct CodeToken(int Start, int Length, CodeKind Kind)
{
    public int End => Start + Length;
}

/// <summary>A block starts or ends here. Start and end have the same name.</summary>
/// <param name="Direction">1 for a start and -1 for an end.</param>
internal readonly record struct FoldSign(int Column, int Direction, string Name);

/// <summary>Reads the lines of a document as far as they are needed, and after a change only those that it can concern.</summary>
internal sealed class CodeScanner(CodeDocument document)
{
    private readonly List<CodeToken> _tokens = [];
    private readonly List<FoldSign> _signs = [];
    private int _valid;  // these lines are right
    private int _linked; // from the valid ones to here, each line fits the one above it

    public CodeLanguage? Language { get; private set; }
    /// <summary>A line has other signs than before.</summary>
    public bool FoldsChanged { get; set; }

    public void Reset(CodeLanguage? language)
    {
        (Language, _valid, _linked, FoldsChanged) = (language, 0, 0, true);
        foreach (var line in document.Lines) line.Start = null;
    }

    public void OnChanged(CodeChange change)
    {
        var line = change.From.Line;
        if (line < _valid) (_linked, _valid) = (_valid > change.To.Line ? _valid + change.End.Line - change.To.Line : 0, line);
        else if (line < _linked) _linked = line;
    }

    public void ReadTo(int last)
    {
        var lines = document.Lines;
        last = Math.Min(last, lines.Count - 1);
        while (_valid <= last)
        {
            var line = lines[_valid];
            var state = _valid == 0 ? default : lines[_valid - 1].After;
            if (line.Start == state)
            {
                _valid = Math.Max(_valid + 1, _linked);
                continue;
            }
            _tokens.Clear();
            _signs.Clear();
            line.After = Language?.Read(line.Text, state, _tokens, _signs) ?? default;
            line.Start = state;
            line.Tokens = [.. _tokens];
            if (!line.Signs.AsSpan().SequenceEqual(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_signs)))
            {
                line.Signs = [.. _signs];
                FoldsChanged = true;
            }
            _valid++;
        }
    }

    /// <summary>Finds the blocks of the whole document.</summary>
    public void Fold()
    {
        ReadTo(int.MaxValue);
        FoldsChanged = false;
        var lines = document.Lines;
        foreach (var line in lines) (line.FoldLength, line.IsInBlock, line.EndsBlock) = (0, false, false);
        if (Language is null) return;
        if (Language.Folding == CodeFolding.Indents) FoldIndents(lines);
        else FoldSigns(lines);
        // Which lines have a block going through them
        var left = 0;
        for (var i = 0; i < lines.Count; i++)
        {
            if (left > 0)
            {
                lines[i].IsInBlock = true;
                left--;
            }
            if (lines[i].FoldLength == 0) continue;
            left = Math.Max(left, lines[i].FoldLength);
            lines[i + lines[i].FoldLength].EndsBlock = true;
        }
    }

    private static void FoldSigns(List<CodeLine> lines)
    {
        foreach (var (start, end) in Pairs(lines))
        {
            // The last line stays when there is more in it, as in: } else {
            var last = HasMore(lines[end.Line], end.Sign.Column) ? end.Line - 1 : end.Line;
            if (last > start.Line) lines[start.Line].FoldLength = last - start.Line;
        }
    }

    /// <summary>The start and the end of each block, in the order of the ends. The lines have to be read before.</summary>
    /// <param name="alone">Gets the signs that have no other one.</param>
    /// <param name="stop">Ends before this line. What is open there is in <paramref name="left"/>, the last one first.</param>
    public static IEnumerable<((int Line, FoldSign Sign) Start, (int Line, FoldSign Sign) End)> Pairs(List<CodeLine> lines, Action<int, FoldSign>? alone = null, int stop = int.MaxValue, Action<IEnumerable<(int Line, FoldSign Sign)>>? left = null)
    {
        var open = new Stack<(int Line, FoldSign Sign)>();
        var count = new Dictionary<string, int>();
        for (var i = 0; i < lines.Count && i < stop; i++)
            foreach (var sign in lines[i].Signs)
            {
                if (sign.Direction > 0)
                {
                    open.Push((i, sign));
                    count[sign.Name] = count.GetValueOrDefault(sign.Name) + 1;
                    continue;
                }
                // An empty name ends the last block, whatever it is.
                var name = sign.Name.Length == 0 && open.Count > 0 ? open.Peek().Sign.Name : sign.Name;
                if (count.GetValueOrDefault(name) == 0)
                {
                    alone?.Invoke(i, sign);
                    continue;
                }
                while (true)
                {
                    // One that was never closed ends with the block around it.
                    var start = open.Pop();
                    count[start.Sign.Name]--;
                    if (start.Sign.Name == name)
                    {
                        yield return (start, (i, sign));
                        break;
                    }
                    alone?.Invoke(start.Line, start.Sign);
                }
            }
        left?.Invoke(open);
        if (alone is not null) foreach (var (line, sign) in open) alone(line, sign);
    }

    /// <summary>The line where the innermost block starts that is open at the start of a line.</summary>
    public static int? OpenAt(List<CodeLine> lines, int line)
    {
        int? found = null;
        foreach (var _ in Pairs(lines, stop: line, left: open => found = open.Select(o => (int?)o.Line).FirstOrDefault())) { }
        return found;
    }

    private static bool HasMore(CodeLine line, int column)
    {
        var end = line.Tokens.Length > 0 && line.Tokens[^1].Kind == CodeKind.Comment ? Math.Max(line.Tokens[^1].Start, column) : line.Text.Length;
        return line.Text.AsSpan(column, end - column).Trim(" \t;,)>").Length > 0;
    }

    private static void FoldIndents(List<CodeLine> lines)
    {
        var open = new Stack<(int Indent, int Line)>();
        var last = 0;
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].Signs is not [var sign, ..]) continue;
            Close(sign.Column);
            if (sign.Direction > 0) open.Push((sign.Column, i));
            last = i;
        }
        Close(0);
        void Close(int indent)
        {
            while (open.TryPeek(out var top) && top.Indent >= indent)
            {
                open.Pop();
                if (last > top.Line) lines[top.Line].FoldLength = last - top.Line;
            }
        }
    }
}
