using System.Text;

namespace UILibrary.Wpf.CodeEditing;

/// <summary>A place in the text, between two letters. Both numbers count from 0.</summary>
internal readonly record struct Place(int Line, int Column) : IComparable<Place>
{
    public int CompareTo(Place other) => Line != other.Line ? Line.CompareTo(other.Line) : Column.CompareTo(other.Column);
    public static bool operator <(Place a, Place b) => a.CompareTo(b) < 0;
    public static bool operator >(Place a, Place b) => a.CompareTo(b) > 0;
    public static bool operator <=(Place a, Place b) => a.CompareTo(b) <= 0;
    public static bool operator >=(Place a, Place b) => a.CompareTo(b) >= 0;
    public static Place Min(Place a, Place b) => a < b ? a : b;
    public static Place Max(Place a, Place b) => a < b ? b : a;
}

/// <summary>A line, with all that the editor remembers of it. The object stays the same while the line is edited.</summary>
internal sealed class CodeLine(string text, string end)
{
    public string Text = text;
    /// <summary>The signs that end the line, as they came. Empty in the last line.</summary>
    public string End = end;

    /// <summary>How the text before the line leaves off, such as within a comment. Null when the line has to be read again.</summary>
    public CodeState? Start;
    public CodeState After;
    public CodeToken[] Tokens = [];
    public FoldSign[] Signs = [];

    public bool IsFolded;
    /// <summary>How many lines below belong to the block that starts here.</summary>
    public int FoldLength;
    /// <summary>Whether a block goes through this line, and whether one ends in it.</summary>
    public bool IsInBlock, EndsBlock;
    /// <summary>On the screen. 0 while it is not known.</summary>
    public int Rows;
}

/// <summary>The text between two places became another one, which goes to <paramref name="End"/>.</summary>
internal readonly record struct CodeChange(Place From, Place To, Place End)
{
    /// <summary>Where a place is after the change.</summary>
    /// <param name="goesAlong">A place right where text comes in goes behind it.</param>
    public Place Move(Place place, bool goesAlong)
    {
        if (place < From || place == From && !goesAlong) return place;
        if (place <= To) return goesAlong ? End : From;
        return place.Line == To.Line ? new Place(End.Line, End.Column + place.Column - To.Column) : new Place(place.Line + End.Line - To.Line, place.Column);
    }
}

/// <summary>The text of the editor as lines, with undo. It always has at least one line.</summary>
internal sealed class CodeDocument
{
    private sealed record Edit(Place From, string Removed, string Inserted);

    private sealed class Step(string? kind, Place anchor, Place caret)
    {
        public readonly List<Edit> Edits = [];
        public readonly string? Kind = kind;
        public readonly (Place Anchor, Place Caret) Before = (anchor, caret);
        public (Place Anchor, Place Caret) After;
    }

    private readonly Stack<Step> _undo = [], _redo = [];
    private Step? _open;
    private object? _saved; // the step after which the text was saved
    private int _depth;
    private bool _hasChanged, _canJoin;
    private int[] _starts = [];
    private int _known; // how many of the starts are right

    public List<CodeLine> Lines { get; private set; } = [new("", "")];
    public Place EndPlace => new(Lines.Count - 1, Lines[^1].Text.Length);
    public int Length => StartOf(Lines.Count - 1) + Lines[^1].Text.Length;
    /// <summary>What a new line gets: the same as the first one.</summary>
    public string NewLine => Lines[0].End.Length > 0 ? Lines[0].End : "\r\n";
    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    public bool IsModified
    {
        get => !ReferenceEquals(_undo.Count > 0 ? _undo.Peek() : null, _saved);
        set => _saved = value ? new object() : _undo.Count > 0 ? _undo.Peek() : null;
    }

    /// <summary>The selection, which undo brings back.</summary>
    public Func<(Place Anchor, Place Caret)> Selection { get; set; } = () => default;
    public event Action<CodeChange>? Changed;
    /// <summary>After one or more changes that belong together.</summary>
    public event Action? Settled;
    /// <summary>All of the text is another one.</summary>
    public event Action? Replaced;

    public string this[int line] => Lines[line].Text;

    private int StartOf(int line)
    {
        if (_starts.Length < Lines.Count) Array.Resize(ref _starts, Math.Max(Lines.Count, _starts.Length * 2));
        if (_known == 0) (_starts[0], _known) = (0, 1);
        for (; _known <= line; _known++) _starts[_known] = _starts[_known - 1] + Lines[_known - 1].Text.Length + Lines[_known - 1].End.Length;
        return _starts[line];
    }

    public int OffsetOf(Place place) => StartOf(place.Line) + place.Column;

    /// <summary>An offset out of the text gives its start or its end, and one within the end of a line gives the end of the line.</summary>
    public Place PlaceAt(int offset)
    {
        StartOf(Lines.Count - 1);
        var line = Array.BinarySearch(_starts, 0, Lines.Count, Math.Max(offset, 0));
        if (line < 0) line = ~line - 1;
        return new Place(line, Math.Min(Math.Max(offset, 0) - _starts[line], Lines[line].Text.Length));
    }

    public Place Clamp(Place place) => place.Line < 0 ? default : place.Line >= Lines.Count ? EndPlace : new Place(place.Line, Math.Clamp(place.Column, 0, Lines[place.Line].Text.Length));

    public string GetText() => GetText(default, EndPlace);

    public string GetText(Place from, Place to)
    {
        if (from.Line == to.Line) return Lines[from.Line].Text[from.Column..to.Column];
        var text = new StringBuilder();
        text.Append(Lines[from.Line].Text, from.Column, Lines[from.Line].Text.Length - from.Column).Append(Lines[from.Line].End);
        for (var i = from.Line + 1; i < to.Line; i++) text.Append(Lines[i].Text).Append(Lines[i].End);
        return text.Append(Lines[to.Line].Text, 0, to.Column).ToString();
    }

    public void SetText(string text)
    {
        Lines = [.. Split(text).Select(l => new CodeLine(l.Text, l.End))];
        _known = 0;
        _undo.Clear();
        _redo.Clear();
        _saved = null;
        _canJoin = false;
        Replaced?.Invoke();
    }

    private static List<(string Text, string End)> Split(string text)
    {
        var lines = new List<(string, string)>();
        var start = 0;
        while (text.AsSpan(start).IndexOfAny('\r', '\n') is >= 0 and var length)
        {
            var end = start + length;
            var size = text[end] == '\r' && end + 1 < text.Length && text[end + 1] == '\n' ? 2 : 1;
            lines.Add((text.Substring(start, length), size == 2 ? "\r\n" : text[end] == '\n' ? "\n" : "\r"));
            start = end + size;
        }
        lines.Add((text[start..], ""));
        return lines;
    }

    /// <summary>All changes until the result is disposed are one step of undo.</summary>
    /// <param name="kind">Steps of the same kind that follow each other become one, until <see cref="EndRun"/>.</param>
    public IDisposable Group(string? kind = null)
    {
        if (_depth++ == 0)
        {
            var before = Selection();
            // Not together with what was saved, because there would be no way back to it.
            if (kind is not null && _canJoin && _undo.TryPeek(out var last) && last.Kind == kind && !ReferenceEquals(last, _saved)) _open = last;
            else _open = new Step(kind, before.Anchor, before.Caret);
            _hasChanged = false;
        }
        return new Closer(this);
    }

    private sealed class Closer(CodeDocument document) : IDisposable
    {
        public void Dispose() => document.Close();
    }

    private void Close()
    {
        if (--_depth > 0) return;
        var step = _open!;
        _open = null;
        if (!_hasChanged) return;
        step.After = Selection();
        if (!_undo.TryPeek(out var last) || !ReferenceEquals(last, step)) _undo.Push(step);
        _redo.Clear();
        _canJoin = step.Kind is not null;
        Settled?.Invoke();
    }

    /// <summary>What comes next is a step of undo of its own.</summary>
    public void EndRun() => _canJoin = false;

    /// <summary>Puts a text in the place of another one, and gives the place behind it. All ends of lines become those of the document.</summary>
    public Place Replace(Place from, Place to, string text)
    {
        if (text.AsSpan().IndexOfAny('\r', '\n') >= 0) text = text.ReplaceLineEndings(NewLine);
        var removed = GetText(from, to);
        if (removed == text) return to;
        using (Group())
        {
            _open!.Edits.Add(new Edit(from, removed, text));
            _hasChanged = true;
            return Apply(from, to, text);
        }
    }

    private Place Apply(Place from, Place to, string text)
    {
        var parts = Split(text);
        var (first, last) = (Lines[from.Line], Lines[to.Line]);
        var (tail, end) = (last.Text[to.Column..], last.End);
        Place after;
        if (parts.Count == 1)
        {
            Set(first, string.Concat(first.Text.AsSpan(0, from.Column), parts[0].Text, tail), end);
            Lines.RemoveRange(from.Line + 1, to.Line - from.Line);
            after = new Place(from.Line, from.Column + parts[0].Text.Length);
        }
        else
        {
            var added = new List<CodeLine>(parts.Count);
            for (var i = 1; i < parts.Count - 1; i++) added.Add(new CodeLine(parts[i].Text, parts[i].End));
            // A line that only moves down stays the same line, also when it is folded.
            if (first == last)
            {
                last = new CodeLine("", "");
                if (from.Column == 0) (last.IsFolded, first.IsFolded) = (first.IsFolded, false);
            }
            Set(first, string.Concat(first.Text.AsSpan(0, from.Column), parts[0].Text), parts[0].End);
            Set(last, parts[^1].Text + tail, end);
            added.Add(last);
            Lines.RemoveRange(from.Line + 1, to.Line - from.Line);
            Lines.InsertRange(from.Line + 1, added);
            after = new Place(from.Line + parts.Count - 1, parts[^1].Text.Length);
        }
        _known = Math.Min(_known, from.Line + 1);
        Changed?.Invoke(new CodeChange(from, to, after));
        return after;

        static void Set(CodeLine line, string text, string end) => (line.Text, line.End, line.Start, line.Rows) = (text, end, null, 0);
    }

    private static Place Behind(Place from, string text)
    {
        var parts = Split(text);
        return parts.Count == 1 ? new Place(from.Line, from.Column + text.Length) : new Place(from.Line + parts.Count - 1, parts[^1].Text.Length);
    }

    /// <summary>Takes the last step back, and gives the selection from before it. Null when there is none.</summary>
    public (Place Anchor, Place Caret)? Undo()
    {
        if (_depth > 0 || !_undo.TryPop(out var step)) return null;
        for (var i = step.Edits.Count - 1; i >= 0; i--) Apply(step.Edits[i].From, Behind(step.Edits[i].From, step.Edits[i].Inserted), step.Edits[i].Removed);
        _redo.Push(step);
        _canJoin = false;
        Settled?.Invoke();
        return step.Before;
    }

    public (Place Anchor, Place Caret)? Redo()
    {
        if (_depth > 0 || !_redo.TryPop(out var step)) return null;
        foreach (var edit in step.Edits) Apply(edit.From, Behind(edit.From, edit.Removed), edit.Inserted);
        _undo.Push(step);
        _canJoin = false;
        Settled?.Invoke();
        return step.After;
    }
}
