using System.Buffers;
using System.Windows.Input;

namespace UILibrary.Wpf.CodeEditing;

/// <summary>What the view knows of blocks and brackets: the two that belong together, and how far in a line stands.</summary>
internal sealed partial class CodeView
{
    private const string Brackets = "()[]{}";
    private const int MostLines = 20_000; // to look through for the other bracket
    private static readonly SearchValues<char> BracketSigns = SearchValues.Create(Brackets);

    private (Place Caret, CodeArea Here, CodeArea Other)? _pair;
    private Place? _paired; // the place that the pair is for. Null when it has to be found again

    /// <summary>The bracket or word at the caret, and the one that belongs to it.</summary>
    public (CodeArea Here, CodeArea Other)? Pair
    {
        get
        {
            if (_paired != Caret)
            {
                _paired = Caret;
                _pair = _owner.ShowPairs && !HasSelection && FindPair(Caret) is var (here, other) ? (Caret, here, other) : null;
            }
            return _pair is { } pair ? (pair.Here, pair.Other) : null;
        }
    }

    public void ForgetPair() => _paired = null;

    /// <summary>Goes behind the end of the pair, or in front of its start.</summary>
    public void GoToPair()
    {
        if (FindPair(Caret) is not var (here, other)) return;
        Select(other.From > here.From ? other.To : other.From, false);
    }

    private (CodeArea Here, CodeArea Other)? FindPair(Place at)
    {
        Scanner.ReadTo(at.Line);
        var text = Document[at.Line];
        // The one behind the caret when it opens, and then the one in front of it when it closes
        foreach (var column in new[] { Opens(at.Column) ? at.Column : -1, Closes(at.Column - 1) ? at.Column - 1 : -1, at.Column, at.Column - 1 })
            if (column >= 0 && column < text.Length && Brackets.Contains(text[column]) && !IsInToken(at.Line, column))
                return OtherBracket(new Place(at.Line, column)) is { } other ? (Letter(new Place(at.Line, column)), Letter(other)) : null;
        if (Scanner.Language is not { } language || language.Folding != CodeFolding.Words && !language.HasOwnFolds) return null;
        var line = Document.Lines[at.Line];
        foreach (var sign in line.Signs)
        {
            if (AreaOf(at.Line, sign) is not { } here || here.From > at || here.To < at) continue;
            Scanner.ReadTo(int.MaxValue);
            foreach (var (start, end) in CodeScanner.Pairs(Document.Lines))
            {
                if (start.Line > at.Line) break;
                if ((start.Line, start.Sign) == (at.Line, sign)) return AreaOf(end.Line, end.Sign) is { } last ? (here, last) : null;
                if ((end.Line, end.Sign) == (at.Line, sign)) return AreaOf(start.Line, start.Sign) is { } first ? (here, first) : null;
            }
        }
        return null;

        bool Opens(int column) => column < text.Length && Brackets.IndexOf(text[column]) is >= 0 and var i && i % 2 == 0;
        bool Closes(int column) => column >= 0 && Brackets.IndexOf(text[column]) is >= 0 and var i && i % 2 == 1;
        static CodeArea Letter(Place place) => new(place, place with { Column = place.Column + 1 });
    }

    private CodeArea? AreaOf(int line, FoldSign sign)
    {
        foreach (var token in Document.Lines[line].Tokens)
            if (sign.Direction > 0 ? token.Start == sign.Column : token.End == sign.Column) return new CodeArea(new Place(line, token.Start), new Place(line, token.End));
        return null;
    }

    /// <summary>Whether a letter is part of a comment, a text or a word.</summary>
    private bool IsInToken(int line, int column)
    {
        foreach (var token in Document.Lines[line].Tokens)
        {
            if (token.Start > column) return false;
            if (token.End > column) return true;
        }
        return false;
    }

    private Place? OtherBracket(Place place)
    {
        var index = Brackets.IndexOf(Document[place.Line][place.Column]);
        var (step, sign, wanted, depth) = (index % 2 == 0 ? 1 : -1, Brackets[index], Brackets[index ^ 1], 0);
        for (var (line, count) = (place.Line, 0); line >= 0 && line < Document.Lines.Count && count < MostLines; line += step, count++)
        {
            Scanner.ReadTo(line);
            var text = Document[line];
            var column = line == place.Line ? place.Column : step > 0 ? 0 : text.Length - 1;
            while (column >= 0 && column < text.Length)
            {
                column = step > 0 ? text.AsSpan(column).IndexOfAny(BracketSigns) is >= 0 and var next ? column + next : -1 : text.AsSpan(0, column + 1).LastIndexOfAny(BracketSigns);
                if (column < 0) break;
                var c = text[column];
                if ((c == sign || c == wanted) && !IsInToken(line, column))
                {
                    depth += c == sign ? 1 : -1;
                    if (depth == 0) return new Place(line, column);
                }
                column += step;
            }
        }
        return null;
    }

    // Indent

    private string IndentOf(int line) => Document[line][..(Document[line].Length - Document[line].AsSpan().TrimStart().Length)];

    /// <summary>One step further in than an indent.</summary>
    private string Deeper(string indent)
    {
        var width = 0;
        foreach (var c in indent) width += c == '\t' ? _owner.IndentSize - width % _owner.IndentSize : 1;
        return indent + (_owner.UsesTabs ? "\t" : new string(' ', _owner.IndentSize - (indent.Contains('\t') ? width % _owner.IndentSize : 0)));
    }

    private void NewLine()
    {
        var (from, to) = (SelectionStart, SelectionEnd);
        var text = Document[from.Line];
        var indent = text[..Math.Min(text.Length - text.AsSpan().TrimStart().Length, from.Column)];
        if (Block is not null) Select(Caret, false);
        if (!_owner.AutoIndent || Scanner.Language is not { } language || !OpensBefore(language, from))
        {
            Insert(Document.NewLine + indent);
            return;
        }
        var rest = Document[to.Line].AsSpan(to.Column);
        // Between the start and the end of a block, the end goes to a line of its own.
        if (!language.StartsWithEnd(rest))
        {
            Insert(Document.NewLine + Deeper(indent));
            return;
        }
        using (Document.Group())
        {
            var blanks = rest.Length - rest.TrimStart().Length;
            Document.Replace(from, to with { Column = to.Column + blanks }, Document.NewLine + Deeper(indent) + Document.NewLine + indent);
        }
        Select(new Place(from.Line + 1, Document[from.Line + 1].Length), false);
    }

    /// <summary>Whether what stands in a line up to a place starts a block that goes on behind it.</summary>
    private bool OpensBefore(CodeLanguage language, Place place)
    {
        Scanner.ReadTo(place.Line);
        var (line, end) = (Document.Lines[place.Line], place.Column);
        foreach (var token in line.Tokens)
        {
            if (token.Start >= end) break;
            if (token.Kind == CodeKind.Comment) end = token.Start;
            // Within a text nothing starts.
            else if (token.Kind == CodeKind.String && token.End > place.Column) return false;
        }
        var text = line.Text.AsSpan(0, end).TrimEnd();
        if (text.Length == 0) return false;
        if (text[^1] is '{' or '[' or '(' && !language.HasLooseText) return !IsInToken(place.Line, text.Length - 1);
        if (language.Folding == CodeFolding.Indents) return text[^1] == ':';
        if (language.Folding != CodeFolding.Words && !language.HasOwnFolds) return false;
        var depth = language.IsMiddle(FirstWord(line.Text)) ? 1 : 0;
        var isFlat = false;
        foreach (var sign in line.Signs)
        {
            if (sign.Column > place.Column || sign.Direction > 0 && sign.Column == place.Column) break;
            depth = Math.Max(depth + sign.Direction, 0);
            if (sign.Direction > 0) isFlat = AreaOf(place.Line, sign) is { } area && language.IsFlat(Document.GetText(area.From, area.To));
        }
        return depth > 0 && !isFlat;
    }

    private static ReadOnlySpan<char> FirstWord(string text)
    {
        var word = text.AsSpan().TrimStart();
        var length = 0;
        while (length < word.Length && (char.IsLetterOrDigit(word[length]) || word[length] == '_')) length++;
        return word[..length];
    }

    /// <summary>When the end of a block was just written at the start of a line, the line goes to where the block starts.</summary>
    public void PlaceEnd(string? kind)
    {
        if (!_owner.AutoIndent || !CanEdit || HasSelection || Block is not null || Scanner.Language is not { } language) return;
        var (line, text, before) = (Caret.Line, Document[Caret.Line], IndentOf(Caret.Line));
        if (Caret.Column <= before.Length) return;
        Scanner.ReadTo(line);
        int? start = null;
        if (Caret.Column == before.Length + 1 && text[before.Length] is ')' or ']' or '}')
        {
            if (!language.HasLooseText && !IsInToken(line, before.Length)) start = OtherBracket(new Place(line, before.Length))?.Line;
        }
        else if (language.Folding == CodeFolding.Words && FirstWord(text).Length == Caret.Column - before.Length || language.HasOwnFolds && text[Caret.Column - 1] == '>')
        {
            var isMiddle = language.IsMiddle(FirstWord(text));
            if (!isMiddle && (Document.Lines[line].Signs is not [{ Direction: < 0 } first, ..] || first.Column > Caret.Column || text.AsSpan(before.Length, first.Column - before.Length).IndexOfAny(" />") is >= 0 and var other && other != 1)) return;
            Scanner.ReadTo(int.MaxValue);
            start = isMiddle ? CodeScanner.OpenAt(Document.Lines, line) : CodeScanner.Pairs(Document.Lines).Where(p => p.End.Line == line).Select(p => (int?)p.Start.Line).FirstOrDefault();
        }
        if (start is not { } at || at == line || IndentOf(at) is var indent && indent == before) return;
        var caret = Caret with { Column = Caret.Column + IndentOf(at).Length - before.Length };
        using (Document.Group(kind)) Document.Replace(new Place(line, 0), new Place(line, before.Length), IndentOf(at));
        (Anchor, Caret) = (caret, caret);
        AfterEdit();
    }
}
