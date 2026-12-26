using System.Collections.ObjectModel;
using System.Text;
using System.Text.Json;
using System.Xml;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.CodeEditing;

/// <summary>
/// Looks for problems in a text, and gives a mark for each. The editor runs its <see cref="UiCodeEditor.Checks"/> on another thread a moment after the last change,
/// so a check must not touch controls. It can also be used without an editor.
/// </summary>
public interface ICodeCheck
{
    IEnumerable<CodeMark> Check(CodeSource source);
}

/// <summary>A list of checks, for XAML.</summary>
public sealed class CodeCheckList : Collection<ICodeCheck>;

/// <summary>A part of a line that has a color, such as a word of the language or a comment.</summary>
/// <param name="Column">From 1.</param>
public readonly record struct CodePart(int Column, int Length, CodeKind Kind);

/// <summary>A text as a check sees it. It does not change while the user goes on typing. Use it from one thread at a time.</summary>
public sealed class CodeSource
{
    private readonly Lazy<CodeDocument> _document;

    /// <param name="languageName">As in <see cref="UiCodeEditor.LanguageName"/>.</param>
    public CodeSource(string text, string? languageName = null, int indentSize = 4, bool usesTabs = false) : this(text, CodeLanguage.Find(languageName), indentSize, usesTabs) { }

    internal CodeSource(string text, CodeLanguage? language, int indentSize, bool usesTabs)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentOutOfRangeException.ThrowIfLessThan(indentSize, 1);
        (Text, Language, IndentSize, UsesTabs) = (text, language, indentSize, usesTabs);
        _document = new(() =>
        {
            var document = new CodeDocument();
            document.SetText(Text);
            var scanner = new CodeScanner(document);
            scanner.Reset(Language);
            scanner.ReadTo(int.MaxValue);
            return document;
        });
    }

    public string Text { get; }
    /// <summary>Null for plain text.</summary>
    public CodeLanguage? Language { get; }
    public int IndentSize { get; }
    public bool UsesTabs { get; }
    public int LineCount => Lines.Count;

    /// <param name="line">From 1.</param>
    public string GetLine(int line) => At(line).Text;

    /// <summary>The words of the language, comments, texts and so on in a line. What is not in the list is plain.</summary>
    /// <param name="line">From 1.</param>
    public IReadOnlyList<CodePart> GetParts(int line) => [.. At(line).Tokens.Select(t => new CodePart(t.Start + 1, t.Length, t.Kind))];

    internal List<CodeLine> Lines => _document.Value.Lines;
    /// <summary>Where the user writes. Blanks at its end are no problem yet. From 0.</summary>
    internal int CaretLine { get; init; } = -1;

    private CodeLine At(int line) => line >= 1 && line <= Lines.Count ? Lines[line - 1] : throw new ArgumentOutOfRangeException(nameof(line), line, null);
}

/// <summary>
/// Checks how the code is built: brackets, blocks, comments and texts that do not end, and ends without a start. Json and XML are read as a whole.
/// It is no compiler and knows nothing about names and types.
/// </summary>
public sealed class CodeSyntaxCheck : ICodeCheck
{
    public IEnumerable<CodeMark> Check(CodeSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Language is not { } language || string.IsNullOrWhiteSpace(source.Text)) return [];
        return language.Name switch
        {
            "Json" => ReadJson(source),
            "XML" => ReadXml(source),
            _ => Structure(source),
        };
    }

    /// <summary>Whether all blocks have a start and an end, so that one can tell how far in a line belongs.</summary>
    internal static bool IsSound(CodeSource source) => source.Language is not { HasLooseText: true } && !Structure(source).Any();

    private static List<CodeMark> Structure(CodeSource source)
    {
        var (language, lines, found) = (source.Language!, source.Lines, new List<CodeMark>());
        if (language.HasLooseText) return found;
        if (lines[^1].After.Span != 0)
        {
            var first = lines.Count - 1;
            while (first > 0 && lines[first].Start is { Span: not 0 }) first--;
            if (lines[first].Tokens is [.., var last])
            {
                // What comes after it is all in it, and would only give more problems.
                return [new CodeMark(first + 1, last.Start + 1, 0, last.Kind == CodeKind.Comment ? UiTexts.Get("This comment has no end") : last.Kind == CodeKind.String ? UiTexts.Get("This text has no end") : UiTexts.Get("This part has no end"))];
            }
        }
        for (var i = 0; i < lines.Count; i++)
            if (lines[i].Tokens is [.., { Kind: CodeKind.String } text] && language.IsLeftOpen(lines[i].Text, text) && !lines[i].Text.EndsWith('\\') && lines[i].Tokens[0].Kind != CodeKind.Address
                && !(text.Start > 0 && char.IsAsciiDigit(lines[i].Text[text.Start - 1])))
                found.Add(new CodeMark(i + 1, text.Start + 1, text.Length, UiTexts.Get("This text has no end")));

        if (!language.HasOwnFolds) CheckBrackets(lines, found);
        if (language.Folding == CodeFolding.Words || language.HasOwnFolds)
            foreach (var _ in CodeScanner.Pairs(lines, Alone)) { }
        return found;

        void Alone(int line, FoldSign sign)
        {
            var token = Array.Find(lines[line].Tokens, t => sign.Direction > 0 ? t.Start == sign.Column : t.End == sign.Column);
            var word = lines[line].Text.Substring(token.Start, token.Length);
            // A program that a resource runs has no end: PROGRAM Main WITH Fast : Control;
            if (sign.Direction > 0 && language.IsFlat(word) && lines[line].Text.Contains(':')) return;
            var end = language.HasOwnFolds ? $"</{sign.Name}>" : sign.Name;
            found.Add(new CodeMark(line + 1, token.Start + 1, token.Length, sign.Direction > 0 ? UiTexts.Format("{0} has no {1}", word, end) : UiTexts.Format("{0} has no start", word)));
        }
    }

    private static void CheckBrackets(List<CodeLine> lines, List<CodeMark> found)
    {
        var open = new Stack<(char Sign, int Line, int Column)>();
        for (var i = 0; i < lines.Count; i++)
            foreach (var (column, sign) in BracketsOf(lines[i]))
            {
                if (sign is '(' or '[' or '{')
                {
                    open.Push((sign, i, column));
                    continue;
                }
                var start = StartOf(sign);
                if (!open.Any(o => o.Sign == start))
                {
                    found.Add(new CodeMark(i + 1, column + 1, 1, UiTexts.Format("{0} has no start", sign)));
                    continue;
                }
                while (open.Pop() is var last && last.Sign != start) Miss(last);
            }
        foreach (var left in open) Miss(left);

        void Miss((char Sign, int Line, int Column) at) =>
            found.Add(new CodeMark(at.Line + 1, at.Column + 1, 1, UiTexts.Format("{0} has no {1}", at.Sign, at.Sign switch { '(' => ')', '[' => ']', _ => '}' })));
    }

    internal static char StartOf(char end) => end switch { ')' => '(', ']' => '[', _ => '{' };

    /// <summary>The brackets of a line that are not in a comment, a text or a word.</summary>
    internal static IEnumerable<(int Column, char Sign)> BracketsOf(CodeLine line)
    {
        var token = 0;
        for (var i = 0; i < line.Text.Length; i++)
        {
            while (token < line.Tokens.Length && line.Tokens[token].End <= i) token++;
            if (token < line.Tokens.Length && line.Tokens[token].Start <= i)
            {
                i = line.Tokens[token].End - 1;
                continue;
            }
            if (line.Text[i] is '(' or ')' or '[' or ']' or '{' or '}') yield return (i, line.Text[i]);
        }
    }

    private static List<CodeMark> ReadJson(CodeSource source)
    {
        try
        {
            var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(source.Text), new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip, MaxDepth = 1000 });
            while (reader.Read()) { }
            return [];
        }
        catch (JsonException e)
        {
            // It adds the place to the message, and counts it in bytes.
            var end = e.Message.IndexOf(" LineNumber:", StringComparison.Ordinal);
            var line = (int)Math.Min(e.LineNumber ?? 0, source.LineCount - 1);
            var bytes = Encoding.UTF8.GetBytes(source.Lines[line].Text);
            var column = Encoding.UTF8.GetCharCount(bytes, 0, (int)Math.Min(e.BytePositionInLine ?? 0, bytes.Length));
            return [At(source, line, column, end > 0 ? e.Message[..end] : e.Message)];
        }
    }

    private static List<CodeMark> ReadXml(CodeSource source)
    {
        try
        {
            using var text = new System.IO.StringReader(source.Text);
            // Nothing is loaded from outside.
            using var reader = XmlReader.Create(text, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null });
            while (reader.Read()) { }
            return [];
        }
        catch (XmlException e)
        {
            var end = e.Message.LastIndexOf(" Line ", StringComparison.Ordinal);
            return [At(source, Math.Clamp(e.LineNumber - 1, 0, source.LineCount - 1), Math.Max(e.LinePosition - 1, 0), end > 0 ? e.Message[..end] : e.Message)];
        }
    }

    /// <summary>A problem at the end of the text is shown in the last line that has something in it.</summary>
    private static CodeMark At(CodeSource source, int line, int column, string message)
    {
        if (string.IsNullOrWhiteSpace(source.Lines[line].Text))
        {
            while (line > 0 && string.IsNullOrWhiteSpace(source.Lines[line].Text)) line--;
            column = source.Lines[line].Text.TrimEnd().Length - 1;
        }
        return new CodeMark(line + 1, Math.Max(column, 0) + 1, 0, message);
    }
}
