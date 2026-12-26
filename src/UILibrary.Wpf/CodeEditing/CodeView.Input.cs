using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace UILibrary.Wpf.CodeEditing;

/// <summary>A block of columns over several lines. The columns count a tab as the blanks that it takes, and can be behind the end of a line.</summary>
internal readonly record struct CodeBlock(int AnchorLine, int AnchorColumn, int CaretLine, int CaretColumn)
{
    public int First => Math.Min(AnchorLine, CaretLine);
    public int Last => Math.Max(AnchorLine, CaretLine);
    public int Left => Math.Min(AnchorColumn, CaretColumn);
    public int Right => Math.Max(AnchorColumn, CaretColumn);
}

/// <summary>The selection, and all that the user does with keys and mouse.</summary>
internal sealed partial class CodeView
{
    // The name that Visual Studio and others give to a copied block.
    private const string BlockFormat = "MSDEVColumnSelect";
    private const string Typing = "type", Erasing = "erase";

    private readonly DispatcherTimer _drag;
    private bool _atRowEnd;     // the caret is at the end of a wrapped row, and not at the start of the next one
    private bool _overwrites;
    private double? _goalX;     // where up and down want to go
    private int _hotFold = -1;
    private (Place From, Place To)? _dragged; // what the mouse started with
    private int _unit;          // of a drag: 1 letters, 2 words, 3 lines
    private bool _wasBlank;     // the letter typed last

    public Place Anchor { get; private set; }
    public Place Caret { get; private set; }
    public CodeBlock? Block { get; private set; }
    public Place SelectionStart => Place.Min(Anchor, Caret);
    public Place SelectionEnd => Place.Max(Anchor, Caret);
    public bool HasSelection => Block is { } block ? block.Left != block.Right : Anchor != Caret;

    /// <summary>Tests put something else here, so that they leave the clipboard of the user alone.</summary>
    internal Action<string, bool> Put { get; set; } = PutOnClipboard;
    internal Func<(string? Text, bool IsBlock)> Take { get; set; } = TakeFromClipboard;

    private void SetUpInput()
    {
        // While the mouse is out of the view, it goes on scrolling without moving.
        _drag.Tick += (_, _) => DragTo(Mouse.GetPosition(this));
        Unloaded += (_, _) => { _drag.Stop(); _blink.Stop(); };
    }

    // Selection

    public string SelectedText
    {
        get
        {
            if (Block is not { } block) return Document.GetText(SelectionStart, SelectionEnd);
            var text = new StringBuilder();
            for (var line = block.First; line <= block.Last; line++)
            {
                if (line > block.First) text.Append(Document.NewLine);
                var (from, to) = (ColumnAt(line, block.Left), ColumnAt(line, block.Right));
                text.Append(Document[line], from, to - from);
            }
            return text.ToString();
        }
    }

    public void Select(Place place, bool extends, bool isShown = true, bool atRowEnd = false, bool keepsGoal = false)
    {
        Caret = Document.Clamp(place);
        if (!extends || Block is not null) Anchor = Caret;
        (Block, _atRowEnd) = (null, atRowEnd);
        if (!keepsGoal) _goalX = null;
        Moved(isShown);
    }

    public void Select(Place anchor, Place caret, bool isShown = true)
    {
        Anchor = Document.Clamp(anchor);
        Select(caret, true, isShown);
    }

    private void Select(CodeBlock block, bool isShown = true)
    {
        block = block with { AnchorLine = Math.Clamp(block.AnchorLine, 0, Document.Lines.Count - 1), CaretLine = Math.Clamp(block.CaretLine, 0, Document.Lines.Count - 1), CaretColumn = Math.Max(block.CaretColumn, 0) };
        Anchor = new Place(block.AnchorLine, ColumnAt(block.AnchorLine, block.AnchorColumn));
        Caret = new Place(block.CaretLine, ColumnAt(block.CaretLine, block.CaretColumn));
        (Block, _atRowEnd, _goalX) = (block, false, null);
        Moved(isShown);
    }

    private void Moved(bool isShown)
    {
        Document.EndRun();
        if (isShown) Show(Caret);
        AfterMove();
    }

    private void AfterMove()
    {
        if (_size.Height > 0) PlaceCaret();
        InvalidateVisual();
        Blink();
        _owner.OnCaretMoved();
    }

    /// <summary>The column on the screen, where a tab counts as many as it takes.</summary>
    private int VisualColumn(int line, int column)
    {
        var (text, size, at) = (Document[line], _owner.IndentSize, 0);
        for (var i = 0; i < column; i++) at += text[i] == '\t' ? size - at % size : 1;
        return at;
    }

    private int ColumnAt(int line, int visual)
    {
        var (text, size, at) = (Document[line], _owner.IndentSize, 0);
        for (var i = 0; i < text.Length; i++)
        {
            if (at >= visual) return i;
            at += text[i] == '\t' ? size - at % size : 1;
        }
        return text.Length;
    }

    private static int NextLetter(string text, int column) => column + Math.Max(StringInfo.GetNextTextElementLength(text.AsSpan(column)), 1);

    private static int PreviousLetter(string text, int column)
    {
        // The usual case, without going through the line
        if (column < 2 || text[column - 1] < 0x300 && text[column - 1] is not '\n') return column - 1;
        var at = Math.Max(column - 64, 0);
        if (at > 0 && char.IsLowSurrogate(text[at])) at--;
        for (var next = at; next < column; next = NextLetter(text, next)) at = next;
        return at;
    }

    private Place Right(Place place)
    {
        if (place.Column < Document[place.Line].Length) return place with { Column = NextLetter(Document[place.Line], place.Column) };
        var next = VisibleLine(place.Line + 1, 1);
        return next > place.Line ? new Place(next, 0) : place;
    }

    private Place Left(Place place)
    {
        if (place.Column > 0) return place with { Column = PreviousLetter(Document[place.Line], place.Column) };
        if (place.Line == 0) return place;
        var before = VisibleLine(place.Line - 1, -1);
        return new Place(before, Document[before].Length);
    }

    private int KindOf(char c) => char.IsWhiteSpace(c) ? 0 : _owner.IsInWord(c) ? 1 : 2;

    private Place WordRight(Place place)
    {
        var text = Document[place.Line];
        if (place.Column == text.Length) return Right(place);
        var i = place.Column;
        var kind = KindOf(text[i]);
        while (i < text.Length && KindOf(text[i]) == kind) i++;
        while (i < text.Length && KindOf(text[i]) == 0) i++;
        return place with { Column = i };
    }

    private Place WordLeft(Place place)
    {
        if (place.Column == 0) return Left(place);
        var (text, i) = (Document[place.Line], place.Column);
        while (i > 0 && KindOf(text[i - 1]) == 0) i--;
        if (i == 0) return place with { Column = 0 };
        var kind = KindOf(text[i - 1]);
        while (i > 0 && KindOf(text[i - 1]) == kind) i--;
        return place with { Column = i };
    }

    public (Place From, Place To) WordAt(Place place)
    {
        var text = Document[place.Line];
        if (text.Length == 0) return (place, place);
        var at = Math.Min(place.Column, text.Length - 1);
        // Behind the last letter of a word it is still that word.
        if (at > 0 && at == place.Column && KindOf(text[at]) != 1 && KindOf(text[at - 1]) == 1) at--;
        var (from, to, kind) = (at, at, KindOf(text[at]));
        while (from > 0 && KindOf(text[from - 1]) == kind) from--;
        while (to < text.Length && KindOf(text[to]) == kind) to++;
        return (place with { Column = from }, place with { Column = to });
    }

    private (Place From, Place To) LineAt(Place place) => (new Place(place.Line, 0), place.Line + 1 < Document.Lines.Count ? new Place(place.Line + 1, 0) : Document.EndPlace);

    private void MoveRows(int count, bool extends)
    {
        var rows = RowsOf(Caret.Line);
        EnsureRows();
        var row = rows.RowOf(Caret.Column, _atRowEnd);
        var x = _goalX ?? rows.XOf(row, Caret.Column);
        var goal = _rowsBefore[Caret.Line] + row + count;
        var line = LineAtRow(goal);
        rows = RowsOf(line);
        var before = _rowsBefore[line];
        row = Math.Clamp(goal - before, 0, rows.Count - 1);
        var column = rows.ColumnAt(row, x);
        Select(new Place(line, column), extends, atRowEnd: row + 1 < rows.Count && column == rows.EndOf(row), keepsGoal: true);
        _goalX = x;
    }

    private void MoveInRow(bool toEnd, bool extends)
    {
        var rows = RowsOf(Caret.Line);
        var row = rows.RowOf(Caret.Column, _atRowEnd);
        var (text, column) = (Document[Caret.Line], toEnd ? rows.EndOf(row) : rows.StartOf(row));
        if (!toEnd && row == 0)
        {
            // First to the text, then to the start of the line
            var indent = text.Length - text.AsSpan().TrimStart().Length;
            if (Caret.Column != indent && indent < rows.EndOf(0)) column = indent;
        }
        Select(Caret with { Column = column }, extends, atRowEnd: toEnd && row + 1 < rows.Count);
    }

    // Changes by the user

    private bool CanEdit => !_owner.IsReadOnly;

    /// <summary>Puts a text in the place of the selection.</summary>
    public void Insert(string text, string? kind = null)
    {
        if (Block is { } block)
        {
            InsertInBlock(block, _ => text, kind);
            return;
        }
        // The text goes into a line that the user can see.
        Reveal(SelectionStart);
        Reveal(SelectionEnd);
        using (Document.Group(kind)) Document.Replace(SelectionStart, SelectionEnd, text);
        AfterEdit();
    }

    private void InsertInBlock(CodeBlock block, Func<int, string> text, string? kind)
    {
        var length = 0;
        using (Document.Group(kind))
            for (var line = block.Last; line >= block.First; line--)
            {
                var part = text(line);
                length = part.Length;
                // Lines that end before the block get blanks up to it, if there is something to put there.
                var missing = part.Length > 0 ? Math.Max(block.Left - VisualColumn(line, Document[line].Length), 0) : 0;
                Document.Replace(new Place(line, ColumnAt(line, block.Left)), new Place(line, ColumnAt(line, block.Right)), new string(' ', missing) + part);
            }
        var column = block.Left + length;
        var last = block with { AnchorColumn = column, CaretColumn = column };
        Anchor = new Place(last.AnchorLine, ColumnAt(last.AnchorLine, column));
        Caret = new Place(last.CaretLine, ColumnAt(last.CaretLine, column));
        Block = last;
        AfterEdit();
    }

    private void AfterEdit()
    {
        (_goalX, _atRowEnd) = (null, false);
        Show(Caret);
        AfterMove();
    }

    public void Type(string text)
    {
        if (!CanEdit || text.Length == 0) return;
        // A word and the blanks behind it are one step of undo.
        var isBlank = char.IsWhiteSpace(text[0]);
        if (_wasBlank && !isBlank) Document.EndRun();
        _wasBlank = isBlank;
        if (_overwrites && !HasSelection && Block is null && Caret.Column < Document[Caret.Line].Length)
        {
            using (Document.Group(Typing)) Document.Replace(Caret, Right(Caret), text);
            AfterEdit();
        }
        else Insert(text, Typing);
        PlaceEnd(Typing);
    }

    private void Erase(Func<Place, Place> to, bool isBack)
    {
        if (Block is { } block)
        {
            if (block.Left == block.Right)
            {
                block = isBack ? block with { AnchorColumn = Math.Max(block.Left - 1, 0) } : block with { CaretColumn = block.Right + 1 };
            }
            InsertInBlock(block, _ => "", null);
            return;
        }
        if (HasSelection)
        {
            Insert("");
            return;
        }
        var other = to(Caret);
        if (other == Caret) return;
        // Next to a closed block, its last line is not the one that the user sees.
        if (other.Line < Caret.Line) other = new Place(Caret.Line - 1, Document[Caret.Line - 1].Length);
        else if (other.Line > Caret.Line) other = new Place(Caret.Line + 1, 0);
        Reveal(other);
        using (Document.Group(Erasing)) Document.Replace(Place.Min(Caret, other), Place.Max(Caret, other), "");
        AfterEdit();
    }

    /// <summary>Back over blanks at the start of a line goes a whole step.</summary>
    private Place Outdent(Place place)
    {
        var text = Document[place.Line].AsSpan(0, place.Column);
        if (place.Column == 0 || _owner.UsesTabs || text.ContainsAnyExcept(' ')) return Left(place);
        return place with { Column = (place.Column - 1) / _owner.IndentSize * _owner.IndentSize };
    }

    /// <summary>The Tab key: writes blanks, or moves the selected lines.</summary>
    private void Indent(bool isBack)
    {
        var (from, to, size) = (SelectionStart, SelectionEnd, _owner.IndentSize);
        if (!isBack && (Block is not null || from.Line == to.Line))
        {
            if (Block is { } block) InsertInBlock(block, _ => _owner.UsesTabs ? "\t" : new string(' ', size - block.Left % size), null);
            else Insert(_owner.UsesTabs ? "\t" : new string(' ', size - VisualColumn(from.Line, from.Column) % size));
            return;
        }
        using (Document.Group())
            foreach (var line in SelectedLines())
            {
                var text = Document[line];
                var start = new Place(line, 0);
                if (!isBack)
                {
                    if (text.Length > 0) Document.Replace(start, start, _owner.UsesTabs ? "\t" : new string(' ', size));
                    continue;
                }
                var length = 0;
                while (length < text.Length && length < size && text[length] == ' ') length++;
                if (length < text.Length && length < size && text[length] == '\t') length++;
                Document.Replace(start, new Place(line, length), "");
            }
        // All of the lines stay selected, with their blanks.
        if (from.Line != to.Line) (Anchor, Caret) = Anchor <= Caret ? (new Place(from.Line, 0), Document.Clamp(Caret)) : (Document.Clamp(Anchor), new Place(from.Line, 0));
        AfterEdit();
    }

    /// <summary>The lines with something selected in them. A selection that ends at the start of a line does not mean that line.</summary>
    public IEnumerable<int> SelectedLines()
    {
        var (first, last) = Block is { } block ? (block.First, block.Last) : (SelectionStart.Line, SelectionEnd.Line);
        if (last > first && Block is null && SelectionEnd.Column == 0) last--;
        return Enumerable.Range(first, last - first + 1);
    }

    public void Undo()
    {
        if (CanEdit && Document.Undo() is { } before) Restore(before);
    }

    public void Redo()
    {
        if (CanEdit && Document.Redo() is { } after) Restore(after);
    }

    private void Restore((Place Anchor, Place Caret) selection)
    {
        (Anchor, Caret, Block) = (Document.Clamp(selection.Anchor), Document.Clamp(selection.Caret), null);
        AfterEdit();
    }

    // Clipboard

    public void Copy()
    {
        if (HasSelection) Put(SelectedText, Block is not null);
        // Without a selection it is the line, as in most editors.
        else if (Document[Caret.Line].Length > 0) Put(Document[Caret.Line] + Document.NewLine, false);
    }

    public void Cut()
    {
        if (!CanEdit) return;
        Copy();
        if (!HasSelection)
        {
            // The last line has no end of its own, so the one before it goes.
            var (from, to) = LineAt(Caret);
            if (to.Line == from.Line && from.Line > 0) from = new Place(from.Line - 1, Document[from.Line - 1].Length);
            Select(from, to, false);
        }
        Insert("");
    }

    public void Paste()
    {
        if (!CanEdit) return;
        var (text, isBlock) = Take();
        if (string.IsNullOrEmpty(text)) return;
        Document.EndRun();
        if (isBlock || Block is not null) PasteBlock(text.ReplaceLineEndings("\n").Split('\n'));
        else Insert(text);
        Document.EndRun();
    }

    private void PasteBlock(string[] parts)
    {
        if (parts.Length > 1 && parts[^1].Length == 0) parts = parts[..^1];
        var block = Block ?? new CodeBlock(SelectionStart.Line, VisualColumn(SelectionStart.Line, SelectionStart.Column), SelectionStart.Line, VisualColumn(SelectionStart.Line, SelectionStart.Column));
        using (Document.Group())
        {
            if (Block is null && HasSelection) Document.Replace(SelectionStart, SelectionEnd, "");
            // One line goes into all lines of the block. Several go below each other, with new lines at the end of the text.
            if (parts.Length > 1)
            {
                var first = block.First;
                while (first + parts.Length > Document.Lines.Count) Document.Replace(Document.EndPlace, Document.EndPlace, Document.NewLine);
                block = new CodeBlock(first, block.AnchorColumn, Math.Max(first + parts.Length - 1, block.Last), block.CaretColumn);
            }
            var top = block.First;
            InsertInBlock(block, line => parts.Length == 1 ? parts[0] : line - top < parts.Length ? parts[line - top] : "", null);
        }
        Select(Caret, false);
    }

    private static void PutOnClipboard(string text, bool isBlock)
    {
        var data = new DataObject();
        data.SetText(text);
        if (isBlock) data.SetData(BlockFormat, true);
        // Another program can hold the clipboard for a moment. WPF tries for a while by itself.
        try { Clipboard.SetDataObject(data, true); }
        catch (ExternalException) { }
    }

    private static (string?, bool) TakeFromClipboard()
    {
        try { return Clipboard.ContainsText() ? (Clipboard.GetText(), Clipboard.ContainsData(BlockFormat)) : (null, false); }
        catch (ExternalException) { return (null, false); }
    }

    // Keys

    protected override void OnTextInput(TextCompositionEventArgs e)
    {
        base.OnTextInput(e);
        // Escape and others come as text too.
        if (e.Handled || !CanEdit || e.Text.Length == 0 || char.IsControl(e.Text[0])) return;
        Type(e.Text);
        e.Handled = true;
        _owner.OnTyped(e.Text);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled) e.Handled = Press(e.Key == Key.System ? e.SystemKey : e.Key, Keyboard.Modifiers);
    }

    /// <summary>Does what a key means. False when it means nothing here.</summary>
    internal bool Press(Key key, ModifierKeys modifiers)
    {
        var (extends, isControl) = (modifiers.HasFlag(ModifierKeys.Shift), modifiers.HasFlag(ModifierKeys.Control));
        if (modifiers == (ModifierKeys.Alt | ModifierKeys.Shift)) return PressForBlock(key);
        if (modifiers.HasFlag(ModifierKeys.Alt) || modifiers.HasFlag(ModifierKeys.Windows)) return false;
        var page = Math.Max((int)(_size.Height / RowHeight) - 1, 1);
        switch (key)
        {
            case Key.Left when !isControl && !extends && HasSelection: Select(SelectionStart, false); break;
            case Key.Right when !isControl && !extends && HasSelection: Select(SelectionEnd, false); break;
            case Key.Left: Select(isControl ? WordLeft(Caret) : Left(Caret), extends); break;
            case Key.Right: Select(isControl ? WordRight(Caret) : Right(Caret), extends); break;
            case Key.Up when isControl: LineUp(); break;
            case Key.Down when isControl: LineDown(); break;
            case Key.Up: MoveRows(-1, extends); break;
            case Key.Down: MoveRows(1, extends); break;
            case Key.PageUp when !isControl: MovePage(-page, extends); break;
            case Key.PageDown when !isControl: MovePage(page, extends); break;
            case Key.Home: if (isControl) Select(default, extends); else MoveInRow(false, extends); break;
            case Key.End: if (isControl) Select(LastVisible(), extends); else MoveInRow(true, extends); break;
            case Key.Escape when Block is not null: Select(Caret, false); break;
            case Key.Insert when modifiers == ModifierKeys.None:
                _overwrites = !_overwrites;
                PlaceCaret();
                break;
            case Key.Z when modifiers == (ModifierKeys.Control | ModifierKeys.Shift): Redo(); break;
            case Key.Back when CanEdit: Erase(isControl ? WordLeft : Outdent, true); break;
            case Key.Delete when CanEdit && !extends: Erase(isControl ? WordRight : Right, false); break;
            case Key.Enter when CanEdit && !isControl: NewLine(); break;
            case Key.Tab when CanEdit && !isControl: Indent(extends); break;
            default: return false;
        }
        return true;
    }

    private Place LastVisible()
    {
        var line = VisibleLine(Document.Lines.Count - 1, -1);
        return new Place(line, Document[line].Length);
    }

    private void MovePage(int rows, bool extends)
    {
        var offset = _offset.Y;
        MoveRows(rows, extends);
        // The caret stays at its height on the screen.
        SetVerticalOffset(offset + rows * RowHeight);
    }

    private bool PressForBlock(Key key)
    {
        var block = Block ?? new CodeBlock(Anchor.Line, VisualColumn(Anchor.Line, Anchor.Column), Caret.Line, VisualColumn(Caret.Line, Caret.Column));
        switch (key)
        {
            case Key.Left: Select(block with { CaretColumn = block.CaretColumn - 1 }); break;
            case Key.Right: Select(block with { CaretColumn = block.CaretColumn + 1 }); break;
            case Key.Up: Select(block with { CaretLine = VisibleLine(block.CaretLine - 1, -1) }); break;
            case Key.Down: Select(block with { CaretLine = VisibleLine(block.CaretLine + 1, 1) }); break;
            default: return false;
        }
        return true;
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        if (_size.Height > 0) PlaceCaret();
        Blink();
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        _blink.Stop();
        if (_size.Height > 0) PlaceCaret();
        Document.EndRun();
    }

    // Mouse

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        if (Click(e.GetPosition(this), e.ClickCount, Keyboard.Modifiers) && CaptureMouse())
        {
            _drag.Interval = TimeSpan.FromMilliseconds(50);
            _drag.Start();
        }
        e.Handled = true;
    }

    /// <summary>Does what a click means. True when a selection starts, which goes on while the mouse moves.</summary>
    internal bool Click(Point point, int count, ModifierKeys modifiers)
    {
        var place = PlaceAt(point, out var atRowEnd);
        if (FoldAt(point) is { } fold)
        {
            Fold(fold, !Document.Lines[fold].IsFolded);
            return false;
        }
        if (modifiers == ModifierKeys.Alt)
        {
            var column = BlockColumnAt(point, place);
            (_dragged, _unit) = (null, 1);
            Select(new CodeBlock(place.Line, column, place.Line, column));
            return true;
        }
        if (modifiers == ModifierKeys.Control && count == 1 && LetterAt(point) is { } letter && _owner.CanGoToDefinition(letter))
        {
            Select(letter, false);
            _owner.GoToDefinition();
            return false;
        }
        _unit = point.X < _gutter ? 3 : Math.Min(count, 3);
        if (modifiers.HasFlag(ModifierKeys.Shift))
        {
            _dragged = (Anchor, Anchor);
            Select(place, true, atRowEnd: atRowEnd);
            return true;
        }
        _dragged = _unit switch { 1 => (place, place), 2 => WordAt(place), _ => LineAt(place) };
        if (_unit == 1) Select(place, false, atRowEnd: atRowEnd);
        else Select(_dragged.Value.From, _dragged.Value.To, false);
        return true;
    }

    /// <summary>The line of the block that a click at this point opens or closes.</summary>
    private int? FoldAt(Point point)
    {
        if (!HasFolds) return null;
        var shown = _shown.Find(s => s.Y <= point.Y && point.Y < s.Y + s.Rows.Count * RowHeight);
        if (shown.Rows is null || Document.Lines[shown.Line].FoldLength == 0) return null;
        if (point.X >= _gutter - Gap - FoldWidth && point.X < _gutter - Gap / 2) return shown.Line;
        return Document.Lines[shown.Line].IsFolded && point.X >= _gutter && FoldedSign(shown.Y, shown.Rows).Contains(point) ? shown.Line : null;
    }

    private int BlockColumnAt(Point point, Place place)
    {
        var rows = RowsOf(place.Line);
        var behind = point.X - _gutter + _offset.X - rows[rows.Count - 1].WidthIncludingTrailingWhitespace;
        return VisualColumn(place.Line, place.Column) + (place.Column == Document[place.Line].Length && behind > 0 ? (int)Math.Round(behind / Formatter.LetterWidth) : 0);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var point = e.GetPosition(this);
        if (IsMouseCaptured)
        {
            DragTo(point);
            return;
        }
        var fold = FoldAt(point);
        var leads = Keyboard.Modifiers == ModifierKeys.Control && LetterAt(point) is { } letter && _owner.CanGoToDefinition(letter);
        Cursor = fold is not null || leads ? Cursors.Hand : point.X < _gutter ? Cursors.Arrow : Cursors.IBeam;
        Highlight(fold ?? -1);
        _owner.OnPointed(point.X < _gutter ? null : LetterAt(point));
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        Highlight(-1);
        _owner.OnPointed(null);
    }

    private void Highlight(int fold)
    {
        if (fold == _hotFold) return;
        _hotFold = fold;
        InvalidateVisual();
    }

    /// <summary>Selects up to a point. Out of the view, it scrolls there.</summary>
    internal void DragTo(Point point)
    {
        if (_shown.Count == 0) return;
        if (point.Y < 0 && _offset.Y > 0) LineUp();
        else if (point.Y > _size.Height) LineDown();
        if (point.X > _size.Width) LineRight();
        else if (point.X < _gutter && _offset.X > 0) LineLeft();
        Layout();
        var place = PlaceAt(new Point(point.X, Math.Clamp(point.Y, 0, Math.Max(_size.Height - 1, 0))), out var atRowEnd);
        if (Block is { } block)
        {
            var next = block with { CaretLine = place.Line, CaretColumn = BlockColumnAt(point, place) };
            if (next != block) Select(next, false);
            return;
        }
        if (_dragged is not { } start) return;
        // By words and lines, all of what the mouse started with stays selected.
        var (from, to) = _unit switch { 1 => (place, place), 2 => WordAt(place), _ => LineAt(place) };
        var (anchor, caret) = from < start.From ? (start.To, from) : (start.From, Place.Max(to, start.To));
        if (_unit == 1) (anchor, caret) = (start.From, place);
        if (anchor == Anchor && caret == Caret) return;
        Anchor = anchor;
        Select(caret, true, isShown: false, atRowEnd: atRowEnd && _unit == 1);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (IsMouseCaptured) ReleaseMouseCapture();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _drag.Stop();
        _dragged = null;
    }

    protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonDown(e);
        Focus();
        // The menu is for what is selected, or for the place under the mouse.
        var place = PlaceAt(e.GetPosition(this), out _);
        if (Block is null && (place < SelectionStart || place > SelectionEnd)) Select(place, false, false);
    }
}
