using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.CodeEditing;

/// <summary>How the words of a language are written, in one where large and small letters are the same.</summary>
public enum CodeCase { Any, Upper, Lower }

/// <summary>
/// Checks how the code looks: indents by block, tabs and blanks, blanks at the end of lines, empty lines, and more when it is asked for. <see cref="Format"/> puts it right,
/// and so does Alt+Shift+F in the editor.
/// </summary>
public sealed class CodeFormatCheck : ICodeCheck
{
    /// <summary>Whether lines have to stand as far in as their blocks say. Not in a text with blocks that do not end, nor in languages without blocks or where the indent has a meaning.</summary>
    public bool ChecksIndent { get; init; } = true;
    public bool ChecksLineEnds { get; init; } = true;
    /// <summary>How many empty lines can follow each other. 0 for any number.</summary>
    public int MaxEmptyLines { get; init; } = 2;
    /// <summary>The longest line, in letters. 0 for any length. <see cref="Format"/> does not break lines.</summary>
    public int MaxLineLength { get; init; }
    public CodeCase KeywordCase { get; init; }
    /// <summary>The color of the marks.</summary>
    public Tone Tone { get; init; } = Tone.Accent;

    public IEnumerable<CodeMark> Check(CodeSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var found = new List<CodeMark>();
        var wanted = Arrange(source);
        for (var i = 0; i < wanted.Length; i++)
        {
            var (now, line) = (source.Lines[i].Text, i + 1);
            if (wanted[i] is not { } then)
            {
                found.Add(new CodeMark(line, 1, 0, UiTexts.Get("Too many empty lines"), Tone));
                continue;
            }
            if (MaxLineLength > 0 && now.Length > MaxLineLength) found.Add(new CodeMark(line, MaxLineLength + 1, now.Length - MaxLineLength, UiTexts.Format("The line is longer than {0} letters", MaxLineLength), Tone));
            if (string.IsNullOrWhiteSpace(now)) continue;
            var (from, to) = (IndentOf(now), IndentOf(then));
            if (!now.AsSpan(0, from).SequenceEqual(then.AsSpan(0, to)))
            {
                var (is_, should) = (Width(now, source.IndentSize), Width(then, source.IndentSize));
                var message = is_ != should ? UiTexts.Format("The indent should be {0} letters, not {1}", should, is_) : source.UsesTabs ? UiTexts.Get("The indent should be of tabs") : UiTexts.Get("The indent should be of blanks");
                found.Add(from > 0 ? new CodeMark(line, 1, from, message, Tone) : new CodeMark(line, 1, 0, message, Tone));
            }
            var end = now.AsSpan().TrimEnd().Length;
            if (end < now.Length && then.Length - to == end - from && i != source.CaretLine) found.Add(new CodeMark(line, end + 1, now.Length - end, UiTexts.Get("Blanks at the end of the line"), Tone));
            foreach (var token in source.Lines[i].Tokens)
            {
                var at = token.Start - from + to;
                if (token.Start < from || at + token.Length > then.Length) continue;
                var word = then.Substring(at, token.Length);
                if (!now.AsSpan(token.Start, token.Length).SequenceEqual(word)) found.Add(new CodeMark(line, token.Start + 1, token.Length, UiTexts.Format("Written {0} here", word), Tone));
            }
        }
        return found;
    }

    /// <summary>The text as it should look.</summary>
    public string Format(CodeSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var wanted = Arrange(source);
        var text = new System.Text.StringBuilder(source.Text.Length);
        for (var i = 0; i < wanted.Length; i++) if (wanted[i] is { } line) text.Append(line).Append(source.Lines[i].End);
        return text.ToString();
    }

    /// <summary>Each line as it should be, or null for one that has to go.</summary>
    internal string?[] Arrange(CodeSource source)
    {
        var (lines, language) = (source.Lines, source.Language);
        var isMarkup = language?.HasOwnFolds == true;
        var indents = ChecksIndent && language is not null && (language.Folding is CodeFolding.Brackets or CodeFolding.Words || isMarkup) && CodeSyntaxCheck.IsSound(source) ? new Indents(source).Find() : null;
        var wanted = new string?[lines.Count];
        for (int i = 0, empty = 0; i < lines.Count; i++)
        {
            var (line, text) = (lines[i], lines[i].Text);
            var (startsInText, endsInText) = (i > 0 && language?.IsInText(lines[i - 1].After) == true, language?.IsInText(line.After) == true);
            if (KeywordCase != CodeCase.Any && language is { IgnoreCase: true })
            {
                var letters = text.ToCharArray();
                foreach (var token in line.Tokens)
                    if (token.Kind is CodeKind.Keyword or CodeKind.Type && text.AsSpan(token.Start, token.Length) is var word && !word.ContainsAnyExcept(Letters))
                        for (var n = token.Start; n < token.End; n++) letters[n] = KeywordCase == CodeCase.Upper ? char.ToUpperInvariant(letters[n]) : char.ToLowerInvariant(letters[n]);
                text = new string(letters);
            }
            // Two blanks at the end of a line mean something in Markdown, and those next to the text of an XML element belong to it.
            var end = text.TrimEnd();
            if (ChecksLineEnds && !endsInText && language?.Name != "Markdown" && (!isMarkup || end.EndsWith('>'))) text = startsInText && end.Length == 0 ? text : end;
            if (indents?[i] is { } width && text.Length > 0)
                text = (source.UsesTabs ? new string('\t', width / source.IndentSize) + new string(' ', width % source.IndentSize) : new string(' ', width)) + text.TrimStart();
            empty = string.IsNullOrWhiteSpace(text) && !startsInText && !isMarkup ? empty + 1 : 0;
            wanted[i] = MaxEmptyLines > 0 && empty > MaxEmptyLines && i < lines.Count - 1 ? null : text;
        }
        return wanted;
    }

    private static readonly System.Buffers.SearchValues<char> Letters = System.Buffers.SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz_0123456789");

    private static int IndentOf(string text) => text.Length - text.AsSpan().TrimStart().Length;

    private static int Width(string text, int size)
    {
        var width = 0;
        foreach (var c in text)
        {
            if (!char.IsWhiteSpace(c)) break;
            width += c == '\t' ? size - width % size : 1;
        }
        return width;
    }

    /// <summary>Finds how far in each line belongs. A line that starts anew stands right in its block. One that goes on from the line above, or that can belong to a label, keeps its distance to the others.</summary>
    private sealed class Indents(CodeSource source)
    {
        private sealed class Open
        {
            public int Number, Old, New;
            public string Sign = "";
            public bool IsFlat, IsLast, HasLabels;
        }

        private readonly Dictionary<int, List<int>> _found = []; // the indents of the lines right in each block
        private readonly Dictionary<int, int> _steps = [];       // how far in blocks go in this text, and how often
        private int _usual;

        public int?[] Find()
        {
            Go(true);
            _usual = _steps.Count == 0 ? source.IndentSize : _steps.MaxBy(s => s.Value).Key;
            return Go(false);
        }

        private int?[] Go(bool isFirst)
        {
            var (lines, language, step) = (source.Lines, source.Language!, source.IndentSize);
            var result = new int?[lines.Count];
            var open = new Stack<Open>();
            var (number, shift, isOver) = (0, 0, false);
            for (var i = 0; i < lines.Count; i++)
            {
                var (line, text) = (lines[i], lines[i].Text);
                var isPlain = i == 0 || lines[i - 1].After.Span == 0;
                var (old, first) = (Width(text, step), IndentOf(text));
                var now = old;
                var signs = SignsOf(line, language);
                if (first == text.Length) { }
                else if (!isPlain)
                {
                    if (language.IsInText(lines[i - 1].After)) goto Signs;
                    now = Math.Max(old + shift, 0);
                }
                // The text of an element, and what is for the preprocessor, stay where they are.
                else if (language.HasOwnFolds && text[first] != '<' || !language.HasOwnFolds && text[first] == '#') goto Signs;
                else if (open.Count > 0)
                {
                    var top = open.Peek();
                    var isComment = line.Tokens is [{ Kind: CodeKind.Comment } comment, ..] && comment.Start == first;
                    if (signs.Count > 0 && signs[0].Direction < 0 && (signs[0].Column == first || language.StartsWithEnd(text)))
                    {
                        now = top.IsLast ? top.New : old + top.New - top.Old;
                    }
                    else if (language.IsMiddle(WordAt(text, first))) now = top.New;
                    else if (top.IsFlat) now = Math.Max(old + top.New - top.Old, top.New);
                    else if (top.Sign == "(" || !top.IsLast) now = old + top.New - top.Old;
                    // A label, such as public:
                    else if (language.Folding == CodeFolding.Brackets && text.AsSpan().TrimEnd().EndsWith(":") && WordAt(text, first).Length == text.AsSpan().Trim().Length - 1) now = Math.Max(old + top.New - top.Old, top.New);
                    else
                    {
                        if (isFirst && !isComment)
                        {
                            if (!_found.TryGetValue(top.Number, out var list))
                            {
                                _found[top.Number] = list = [];
                                if (old > top.Old) _steps[old - top.Old] = _steps.GetValueOrDefault(old - top.Old) + 1;
                            }
                            list.Add(old);
                        }
                        var wanted = top.New + step;
                        // Those of a case stand further in than the case.
                        top.HasLabels |= text.AsSpan().TrimEnd().EndsWith(":") || WordAt(text, first) is "case" or "default" || top.Sign.Equals("CASE", StringComparison.OrdinalIgnoreCase);
                        now = isOver && !isComment && !top.HasLabels && (char.IsLetter(text[first]) || text[first] == '_') && WordAt(text, first) is not ("else" or "catch" or "finally" or "while")
                            ? wanted : Math.Max(old + wanted - BaseOf(top, step), wanted);
                    }
                    now = Math.Max(now, 0);
                }
                shift = now - old;
                result[i] = now;
            Signs:
                if (EndOfCode(line) is var end and > 0) isOver = IsOver(text, end, signs, language);
                foreach (var sign in signs)
                {
                    if (sign.Direction < 0) { if (open.Count > 0) open.Pop(); }
                    else open.Push(new Open { Number = number++, Old = old, New = now, Sign = sign.Text, IsFlat = language.IsFlat(sign.Text), IsLast = sign.Text.Length > 1 || IsLast(line, sign.Column) });
                }
            }
            return result;
        }

        /// <summary>Whether the next line starts anew. False when that is not sure.</summary>
        private static bool IsOver(string text, int end, List<(int Column, int Direction, string Text)> signs, CodeLanguage language)
        {
            if (text[end - 1] is ';' or '{') return true;
            // Not one such as { X: 1 }, which can be anywhere in a statement.
            if (text[end - 1] == '}') return text.AsSpan(0, end - 1).TrimEnd() is var before && (before.IsEmpty || before[^1] == ';');
            if (language.Folding != CodeFolding.Words) return false;
            var start = end;
            while (start > 0 && (char.IsLetterOrDigit(text[start - 1]) || text[start - 1] == '_')) start--;
            return signs is [.., { Direction: < 0 } last] && last.Column == start || text[start..end].ToUpperInvariant() is "THEN" or "ELSE" or "DO" or "REPEAT";
        }

        /// <summary>Where the comment at the end of the line starts, without the blanks before it. 0 when there is nothing else.</summary>
        private static int EndOfCode(CodeLine line)
        {
            var end = line.Text.Length;
            for (var n = line.Tokens.Length - 1; n >= 0 && line.Tokens[n].Kind == CodeKind.Comment && string.IsNullOrWhiteSpace(line.Text[line.Tokens[n].End..end]); n--) end = line.Tokens[n].Start;
            return line.Text.AsSpan(0, end).TrimEnd().Length;
        }

        private int BaseOf(Open open, int step)
        {
            if (!_found.TryGetValue(open.Number, out var list)) return open.Old + step;
            if (list.Contains(open.Old + _usual)) return open.Old + _usual;
            return list.Where(l => l > open.Old).DefaultIfEmpty(open.Old + step).Min();
        }

        /// <summary>Only a comment comes behind it.</summary>
        private static bool IsLast(CodeLine line, int column)
        {
            var end = line.Tokens is [.., { Kind: CodeKind.Comment } comment] && comment.Start > column ? comment.Start : line.Text.Length;
            return line.Text.AsSpan(column + 1, end - column - 1).IsWhiteSpace();
        }

        private static ReadOnlySpan<char> WordAt(string text, int start)
        {
            var end = start;
            while (end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] == '_')) end++;
            return text.AsSpan(start, end - start);
        }

        private static List<(int Column, int Direction, string Text)> SignsOf(CodeLine line, CodeLanguage language)
        {
            var signs = new List<(int, int, string)>();
            if (!language.HasOwnFolds) foreach (var (column, sign) in CodeSyntaxCheck.BracketsOf(line)) signs.Add((column, sign is '(' or '[' or '{' ? 1 : -1, sign.ToString()));
            if (language.Folding == CodeFolding.Brackets) return signs;
            foreach (var sign in line.Signs)
            {
                var token = Array.Find(line.Tokens, t => sign.Direction > 0 ? t.Start == sign.Column : t.End == sign.Column);
                signs.Add((token.Start, sign.Direction, line.Text.Substring(token.Start, token.Length)));
            }
            signs.Sort((a, b) => a.Item1.CompareTo(b.Item1));
            return signs;
        }
    }
}
