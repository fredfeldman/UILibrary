using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.CodeEditing;

/// <summary>
/// The part of <see cref="UiCodeEditor"/> with the text. It draws only the lines that are on the screen, so the length of the text matters little.
/// This file has the lines and the drawing; CodeView.Input.cs has the selection, the keys and the mouse.
/// </summary>
internal sealed partial class CodeView : FrameworkElement, IScrollInfo
{
    private const double Gap = 6, Top = 4, FoldWidth = 14;

    private readonly UiCodeEditor _owner;
    private readonly DrawingVisual _caret = new();
    private readonly DispatcherTimer _blink;
    private readonly Dictionary<CodeLine, CodeRows> _made = [];
    private readonly Dictionary<int, FormattedText> _numbers = [];
    private readonly List<(int Line, double Y, CodeRows Rows)> _shown = [];
    private CodeFormatter? _formatter;
    private int[] _rowsBefore = [0, 1]; // of each line, and of all of them at the end
    private bool _rowsChanged = true, _foldsChanged = true;
    private Size _size;
    private Vector _offset;
    private double _widest;  // of the lines that were shown
    private int _longest;    // letters in the longest line
    private int _pass;
    private Place? _goal;    // to show as soon as there is a size

    public CodeView(UiCodeEditor owner)
    {
        _owner = owner;
        Scanner = new CodeScanner(Document);
        Focusable = true;
        FocusVisualStyle = null;
        ClipToBounds = true;
        FlowDirection = FlowDirection.LeftToRight;
        Cursor = Cursors.IBeam;
        AddVisualChild(_caret);
        _blink = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher);
        _drag = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher);
        _drag.Stop();
        _blink.Stop();
        _blink.Tick += (_, _) => _caret.Opacity = _caret.Opacity > 0 ? 0 : 1;
        Document.Selection = () => (Anchor, Caret);
        Document.Changed += OnChanged;
        Document.Settled += OnSettled;
        Document.Replaced += OnReplaced;
        SetUpInput();
    }

    [DllImport("user32.dll")]
    private static extern uint GetCaretBlinkTime();

    public CodeDocument Document { get; } = new();
    public CodeScanner Scanner { get; }

    protected override int VisualChildrenCount => 1;
    protected override Visual GetVisualChild(int index) => _caret;
    protected override AutomationPeer OnCreateAutomationPeer() => new CodeViewPeer(this);
    public UiCodeEditor Owner => _owner;

    // Changes

    private void OnChanged(CodeChange change)
    {
        Scanner.OnChanged(change);
        (Anchor, Caret, Block) = (change.Move(Anchor, true), change.Move(Caret, true), null);
        ForgetPair();
        _owner.OnChanged(change);
        if (change.From.Line != change.To.Line || change.From.Line != change.End.Line) _foldsChanged = true;
        _rowsChanged = true;
    }

    private void OnSettled()
    {
        if (HasFolds) Scanner.ReadTo(int.MaxValue);
        Refresh();
        _owner.OnSettled();
    }

    private void OnReplaced()
    {
        Scanner.Reset(Scanner.Language);
        (Anchor, Caret, Block, _offset, _widest, _goal) = (default, default, null, default, 0, null);
        (_foldsChanged, _rowsChanged) = (true, true);
        ForgetPair();
        Forget();
        Refresh();
    }

    public void SetLanguage(CodeLanguage? language)
    {
        Scanner.Reset(language);
        _foldsChanged = true;
        ForgetPair();
        Forget();
        Refresh();
    }

    /// <summary>Another font, theme or option: all lines have to be made again.</summary>
    public void Restyle()
    {
        _formatter = null;
        foreach (var line in Document.Lines) line.Rows = 0;
        (_rowsChanged, _widest, _digit) = (true, 0, 0);
        _numbers.Clear();
        Forget();
        Refresh();
    }

    public void RefreshFolds()
    {
        _foldsChanged = true;
        Refresh();
    }

    private void Forget()
    {
        foreach (var rows in _made.Values) rows.Dispose();
        _made.Clear();
        _shown.Clear();
    }

    /// <summary>Draws again. The height can be another one too.</summary>
    public void Refresh()
    {
        InvalidateMeasure();
        InvalidateVisual();
    }

    // Rows

    private CodeFormatter Formatter
    {
        get
        {
            if (_formatter is not null) return _formatter;
            var brushes = Enum.GetValues<CodeKind>().Select(k => k == CodeKind.Text ? _owner.Foreground ?? Brushes.Gray : _owner.Brush("Code." + k)).ToArray();
            var face = new Typeface(_owner.FontFamily, _owner.FontStyle, _owner.FontWeight, _owner.FontStretch);
            double? width = _owner.WrapLines ? Math.Max(_size.Width - Gutter() - SystemParameters.CaretWidth - 2, 60) : null;
            return _formatter = new CodeFormatter(face, _owner.FontSize, brushes, TextOptions.GetTextFormattingMode(_owner), VisualTreeHelper.GetDpi(this).PixelsPerDip, _owner.IndentSize, width);
        }
    }

    public double RowHeight => Formatter.RowHeight;

    /// <summary>The room at the left for numbers and folding.</summary>
    private double Gutter()
    {
        if (!_owner.ShowLineNumbers) return Gap + (HasFolds ? FoldWidth : 0);
        var digits = Math.Max(Document.Lines.Count.ToString(CultureInfo.InvariantCulture).Length, 2);
        return Math.Ceiling(Gap + digits * DigitWidth + Gap + (HasFolds ? FoldWidth : 0));
    }

    private double _digit; // 0 while it is not known
    private double DigitWidth => _digit > 0 ? _digit : _digit = Math.Max(new FormattedText("0", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
        new Typeface(_owner.FontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), _owner.FontSize, Brushes.Black, null, TextOptions.GetTextFormattingMode(_owner), VisualTreeHelper.GetDpi(this).PixelsPerDip).Width, 1);

    private bool HasFolds => _owner.ShowFolding && Scanner.Language is { } language && (language.Folding != CodeFolding.None || language.HasOwnFolds);

    public void EnsureRows()
    {
        if (_foldsChanged || Scanner.FoldsChanged)
        {
            if (HasFolds) Scanner.Fold();
            else foreach (var line in Document.Lines) (line.FoldLength, line.IsInBlock, line.EndsBlock) = (0, false, false);
            (_foldsChanged, _rowsChanged) = (false, true);
            Scanner.FoldsChanged = false;
        }
        if (!_rowsChanged) return;
        _rowsChanged = false;
        var lines = Document.Lines;
        if (_rowsBefore.Length <= lines.Count) _rowsBefore = new int[lines.Count + lines.Count / 8 + 1];
        var inRow = _owner.WrapLines && _size.Width > 0 ? Math.Max((_size.Width - Gutter()) / Formatter.LetterWidth, 1) : double.PositiveInfinity;
        int all = 0, hidden = 0, longest = 0;
        for (var i = 0; i < lines.Count; i++)
        {
            _rowsBefore[i] = all;
            var line = lines[i];
            // A block that is not there any more does not come back closed.
            if (line.FoldLength == 0) line.IsFolded = false;
            if (hidden > 0)
            {
                hidden--;
                continue;
            }
            longest = Math.Max(longest, line.Text.Length);
            // Until the line was shown this is a guess.
            all += line.Rows > 0 ? line.Rows : 1 + (int)(Math.Max(line.Text.Length - 1, 0) / inRow);
            if (line.IsFolded) hidden = line.FoldLength;
        }
        _rowsBefore[lines.Count] = all;
        _longest = longest;
    }

    public bool IsHidden(int line)
    {
        EnsureRows();
        return _rowsBefore[line] == _rowsBefore[line + 1];
    }

    private int RowsOfAll { get { EnsureRows(); return _rowsBefore[Document.Lines.Count]; } }

    /// <summary>The visible line with this row, counted from the top of the text.</summary>
    private int LineAtRow(int row)
    {
        EnsureRows();
        var (low, high) = (0, Document.Lines.Count - 1);
        row = Math.Clamp(row, 0, _rowsBefore[high + 1] - 1);
        while (low < high)
        {
            var middle = (low + high + 1) / 2;
            if (_rowsBefore[middle] <= row) low = middle;
            else high = middle - 1;
        }
        // Hidden lines have the same number as the visible one below them, and those at the end that of the end.
        while (low > 0 && IsHidden(low)) low--;
        return low;
    }

    private CodeRows RowsOf(int index)
    {
        Scanner.ReadTo(index);
        var line = Document.Lines[index];
        if (_made.TryGetValue(line, out var rows))
        {
            if (line.Rows > 0 && rows.State == line.Start) return Use(rows);
            rows.Dispose();
        }
        rows = Formatter.Make(line);
        _made[line] = rows;
        if (line.Rows != rows.Count)
        {
            line.Rows = rows.Count;
            _rowsChanged = true;
        }
        return Use(rows);

        CodeRows Use(CodeRows made)
        {
            made.Used = _pass;
            return made;
        }
    }

    // Layout

    protected override Size MeasureOverride(Size available)
    {
        var size = new Size(double.IsFinite(available.Width) ? available.Width : 2 * Gap + Gutter() + ContentWidth, 0);
        Resize(new Size(size.Width, _size.Height));
        var height = RowsOfAll * RowHeight + 2 * Top;
        return new Size(size.Width, Math.Min(height, available.Height));
    }

    private void Resize(Size size)
    {
        var isWider = size.Width != _size.Width;
        _size = size;
        if (!isWider || !_owner.WrapLines) return;
        // Keep the line at the top where it is.
        var top = _shown.Count > 0 && _offset.Y > 0 ? _shown[0].Line : -1;
        _formatter = null;
        foreach (var line in Document.Lines) line.Rows = 0;
        _rowsChanged = true;
        Forget();
        if (top < 0 || top >= Document.Lines.Count) return;
        EnsureRows();
        _offset.Y = _rowsBefore[top] * RowHeight + Top;
    }

    protected override Size ArrangeOverride(Size size)
    {
        Resize(size);
        if (_goal is { } goal && size is { Width: > 0, Height: > 0 })
        {
            _goal = null;
            Show(goal);
        }
        Layout();
        return size;
    }

    private double _gutter; // of the last layout, where the numbers were

    /// <summary>Finds the lines on the screen and makes their rows.</summary>
    private void Layout()
    {
        // Numbers with one digit more take room from the text.
        var gutter = Gutter();
        if (gutter != _gutter && _owner.WrapLines && _gutter > 0)
        {
            _formatter = null;
            foreach (var line in Document.Lines) line.Rows = 0;
            _rowsChanged = true;
            Forget();
        }
        _gutter = gutter;
        _pass++;
        // The rows of a wrapped line are only known when it is made. Then the end of the text can be somewhere else.
        for (var i = 0; i < 4; i++)
        {
            _offset = Clamp(_offset);
            _shown.Clear();
            var first = LineAtRow((int)Math.Max((_offset.Y - Top) / RowHeight, 0));
            var y = Top + _rowsBefore[first] * RowHeight - _offset.Y;
            for (var line = first; line < Document.Lines.Count && y < _size.Height; line++)
            {
                if (IsHiddenNow(line)) continue;
                var rows = RowsOf(line);
                _shown.Add((line, y, rows));
                _widest = Math.Max(_widest, rows.Width);
                y += rows.Count * RowHeight;
            }
            if (!_rowsChanged) break;
            EnsureRows();
            if (Clamp(_offset) == _offset) break;
        }
        foreach (var old in _made.Where(m => m.Value.Used < _pass - 1).ToList())
        {
            old.Value.Dispose();
            _made.Remove(old.Key);
        }
        if (ScrollOwner is not null) InvalidateScroll();
        PlaceCaret();

        // Does not count anew while the rows of the visible lines come in.
        bool IsHiddenNow(int line) => _rowsBefore[line] == _rowsBefore[line + 1];
    }

    private Size _told, _toldView;
    private Vector _toldOffset;

    private void InvalidateScroll()
    {
        var (extent, view) = (new Size(ExtentWidth, ExtentHeight), new Size(ViewportWidth, ViewportHeight));
        if (extent == _told && view == _toldView && _offset == _toldOffset) return;
        (_told, _toldView, _toldOffset) = (extent, view, _offset);
        ScrollOwner?.InvalidateScrollInfo();
    }

    private void EnsureLayout()
    {
        if (_size.Width > 0 && _size.Height > 0 && (!IsArrangeValid || !IsMeasureValid || _rowsChanged || _foldsChanged)) Layout();
    }

    /// <summary>Opens the blocks that a place is in, and scrolls to it.</summary>
    public void Show(Place place)
    {
        Reveal(place);
        if (_size.Width <= 0 || _size.Height <= 0)
        {
            _goal = place;
            return;
        }
        for (var i = 0; i < 4; i++)
        {
            var rows = RowsOf(place.Line);
            EnsureRows();
            var row = rows.RowOf(place.Column, _atRowEnd);
            var y = Top + (_rowsBefore[place.Line] + row) * RowHeight;
            var x = rows.XOf(row, place.Column);
            var offset = _offset;
            if (y - Top < offset.Y) offset.Y = y - Top;
            else if (y + RowHeight + Top > offset.Y + _size.Height) offset.Y = Math.Min(y + RowHeight + Top - _size.Height, y);
            var room = Math.Min(3 * Formatter.LetterWidth, ViewportWidth / 3);
            _widest = Math.Max(_widest, rows.Width);
            if (_owner.WrapLines) offset.X = 0;
            else if (x < offset.X) offset.X = Math.Max(x - room, 0);
            else if (x > offset.X + ViewportWidth - Gap) offset.X = x - ViewportWidth + Gap + room;
            var before = _offset;
            _offset = Clamp(offset);
            Layout();
            // Lines above that were made for the first time can have moved it again.
            if (_offset == before) break;
        }
        InvalidateVisual();
    }

    private void Reveal(Place place)
    {
        EnsureRows();
        if (!IsHidden(place.Line)) return;
        for (var i = 0; i < place.Line; i++)
            if (Document.Lines[i] is { IsFolded: true } line && i + line.FoldLength >= place.Line) line.IsFolded = false;
        _rowsChanged = true;
        EnsureRows();
        Refresh();
    }

    public void Fold(int line, bool isFolded)
    {
        Document.Lines[line].IsFolded = isFolded;
        _rowsChanged = true;
        EnsureRows();
        // The caret does not stay in a line that is gone.
        if (IsHidden(Caret.Line)) Select(new Place(line, Document[line].Length), false, isShown: false);
        Refresh();
    }

    public void FoldAll(bool isFolded)
    {
        EnsureRows();
        foreach (var line in Document.Lines) line.IsFolded = isFolded && line.FoldLength > 0;
        _rowsChanged = true;
        if (IsHidden(Caret.Line)) Select(new Place(VisibleLine(Caret.Line, -1), 0), false, isShown: false);
        Refresh();
    }

    /// <summary>The next visible line from here on, down or up.</summary>
    public int VisibleLine(int line, int direction)
    {
        for (var i = Math.Clamp(line, 0, Document.Lines.Count - 1); i >= 0 && i < Document.Lines.Count; i += direction) if (!IsHidden(i)) return i;
        for (var i = Math.Clamp(line, 0, Document.Lines.Count - 1); i >= 0; i--) if (!IsHidden(i)) return i;
        return 0;
    }

    /// <summary>Where a letter is in this element. Empty when its line is hidden or not on the screen.</summary>
    public Rect RectOf(Place place, bool atRowEnd = false)
    {
        EnsureLayout();
        var shown = _shown.Find(s => s.Line == place.Line);
        if (shown.Rows is null) return Rect.Empty;
        var row = shown.Rows.RowOf(place.Column, atRowEnd);
        return new Rect(_gutter + shown.Rows.XOf(row, place.Column) - _offset.X, shown.Y + row * RowHeight, 0, RowHeight);
    }

    /// <summary>The place that is nearest to a point.</summary>
    public Place PlaceAt(Point point, out bool atRowEnd)
    {
        EnsureLayout();
        atRowEnd = false;
        if (_shown.Count == 0) return default;
        var shown = _shown.FindLast(s => s.Y <= point.Y);
        if (shown.Rows is null) shown = _shown[0];
        var row = Math.Clamp((int)((point.Y - shown.Y) / RowHeight), 0, shown.Rows.Count - 1);
        var column = shown.Rows.ColumnAt(row, point.X - _gutter + _offset.X);
        atRowEnd = row + 1 < shown.Rows.Count && column == shown.Rows.EndOf(row);
        return new Place(shown.Line, column);
    }

    /// <summary>The letter that is under a point, or null beside the text.</summary>
    public Place? LetterAt(Point point)
    {
        EnsureLayout();
        if (point.X < _gutter) return null;
        var shown = _shown.Find(s => s.Y <= point.Y && point.Y < s.Y + s.Rows.Count * RowHeight);
        if (shown.Rows is null) return null;
        var row = shown.Rows[(int)((point.Y - shown.Y) / RowHeight)];
        var x = point.X - _gutter + _offset.X;
        return x > row.Width ? null : new Place(shown.Line, row.GetCharacterHitFromDistance(x).FirstCharacterIndex);
    }

    // Drawing

    private static Pen Line(Brush brush, double width = 1)
    {
        var pen = new Pen(brush, width);
        if (brush.IsFrozen) pen.Freeze();
        return pen;
    }

    protected override void OnRender(DrawingContext context)
    {
        // Also makes the empty room answer the mouse.
        context.DrawRectangle(Brushes.Transparent, null, new Rect(_size));
        if (_shown.Count == 0) return;
        var height = RowHeight;
        if (!HasSelection && _shown.Find(s => s.Line == Caret.Line) is { Rows: not null } own)
        {
            var row = own.Rows.RowOf(Caret.Column, _atRowEnd);
            context.DrawRectangle(_owner.Brush("RowAlternate"), Line(_owner.Brush("BorderSubtle")), new Rect(_gutter - .5, Math.Round(own.Y + row * height) - .5, Math.Max(_size.Width - _gutter, 0) + 2, height + 1));
        }
        DrawGutter(context);

        context.PushClip(new RectangleGeometry(new Rect(_gutter - 1, 0, Math.Max(_size.Width - _gutter + 1, 0), _size.Height)));
        DrawAreas(context, _owner.Matches, _owner.Brush("WarningSubtle"), Line(_owner.Brush("Signal.Warning")), 2);
        if (Pair is var (here, other)) DrawAreas(context, [here, other], _owner.Brush("AccentSubtle"), Line(_owner.Brush("Accent")), 2);
        if (Block is { } block)
        {
            foreach (var shown in _shown)
                if (shown.Line >= block.First && shown.Line <= block.Last)
                    foreach (var place in Rects(shown.Line, ColumnAt(shown.Line, block.Left), ColumnAt(shown.Line, block.Right), shown.Y, shown.Rows, false)) context.DrawRectangle(_owner.Brush("Selected"), null, place);
        }
        else if (HasSelection) DrawArea(context, SelectionStart, SelectionEnd, _owner.Brush("Selected"), null, 0, true);
        foreach (var (line, y, rows) in _shown)
        {
            for (var row = 0; row < rows.Count; row++)
            {
                var top = y + row * height;
                if (top > _size.Height || top + height < 0) continue;
                // A letter from another font can be higher. All letters still stand on the same line.
                rows[row].Draw(context, new Point(_gutter - _offset.X, top + Formatter.Baseline - rows[row].Baseline), System.Windows.Media.TextFormatting.InvertAxes.None);
                if (_owner.ShowBlanks) DrawBlanks(context, line, rows, row, top);
            }
            if (Document.Lines[line] is { IsFolded: true, FoldLength: > 0 }) context.DrawGeometry(_owner.Brush("AccentSubtle"), Line(_owner.Brush("Border")), new RectangleGeometry(FoldedSign(y, rows), 3, 3));
            if (Document.Lines[line] is { IsFolded: true, FoldLength: > 0 })
                for (var i = 0; i < 3; i++) context.DrawEllipse(_owner.Brush("TextSecondary"), null, FoldedSign(y, rows).TopLeft + new Vector(6 + i * 4, FoldedSign(y, rows).Height / 2), 1, 1);
        }
        DrawMarks(context);
        context.Pop();
    }

    /// <summary>The sign behind a closed block. A click on it opens the block.</summary>
    private Rect FoldedSign(double y, CodeRows rows) =>
        new(Math.Round(_gutter - _offset.X + rows[rows.Count - 1].WidthIncludingTrailingWhitespace + 6) + .5, Math.Round(y + (rows.Count - 1) * RowHeight + 3) + .5, 20, Math.Max(RowHeight - 7, 4));

    private IEnumerable<Rect> Rects(int line, int from, int to, double y, CodeRows rows, bool goesOn)
    {
        for (var row = 0; row < rows.Count; row++)
        {
            var (start, end) = (Math.Max(from, rows.StartOf(row)), Math.Min(to, rows.EndOf(row)));
            var isLast = goesOn && row == rows.Count - 1;
            if (start > end || start == end && !isLast) continue;
            var (x, top) = (_gutter - _offset.X, y + row * RowHeight);
            if (end > start) foreach (var part in rows[row].GetTextBounds(start, end - start)) yield return new Rect(x + part.Rectangle.X, top, part.Rectangle.Width, RowHeight);
            // The end of the line is selected too.
            if (isLast) yield return new Rect(x + rows[row].WidthIncludingTrailingWhitespace, top, Formatter.LetterWidth, RowHeight);
        }
    }

    /// <summary>The parts of the screen that a text takes, for screen readers.</summary>
    public IEnumerable<Rect> RectsOf(Place from, Place to)
    {
        EnsureLayout();
        var view = new Rect(_gutter, 0, Math.Max(_size.Width - _gutter, 0), _size.Height);
        foreach (var (line, y, rows) in _shown)
        {
            if (line < from.Line || line > to.Line) continue;
            foreach (var place in Rects(line, line == from.Line ? from.Column : 0, line == to.Line ? to.Column : Document[line].Length, y, rows, line < to.Line || from == to))
                if (Rect.Intersect(place, view) is { IsEmpty: false } part) yield return part;
        }
    }

    private void DrawAreas(DrawingContext context, List<CodeArea>? areas, Brush brush, Pen? pen, double round)
    {
        if (areas is null) return;
        var (first, last) = (_shown[0].Line, _shown[^1].Line);
        foreach (var area in areas) if (area.To.Line >= first && area.From.Line <= last) DrawArea(context, area.From, area.To, brush, pen, round, false);
    }

    private void DrawArea(DrawingContext context, Place from, Place to, Brush brush, Pen? pen, double round, bool withEnds)
    {
        foreach (var (line, y, rows) in _shown)
        {
            if (line < from.Line || line > to.Line) continue;
            var (start, end) = (line == from.Line ? from.Column : 0, line == to.Line ? to.Column : Document[line].Length);
            foreach (var place in Rects(line, start, end, y, rows, withEnds && line < to.Line)) context.DrawRoundedRectangle(brush, pen, pen is null ? place : new Rect(Math.Round(place.X) + .5, Math.Round(place.Y) + .5, place.Width, place.Height - 1), round, round);
        }
    }

    private void DrawMarks(DrawingContext context)
    {
        foreach (var mark in _owner.Found)
            foreach (var (line, y, rows) in _shown)
            {
                if (line < mark.From.Line || line > mark.To.Line) continue;
                var pen = Line(_owner.Brush(mark.Mark!.Tone switch { Tone.Danger => "Danger", Tone.Warning => "Warning", Tone.Success => "Success", _ => "Accent" }), 1.3);
                var (start, end) = (line == mark.From.Line ? mark.From.Column : 0, line == mark.To.Line ? mark.To.Column : Document[line].Length);
                foreach (var place in Rects(line, start, end, y, rows, start == end))
                {
                    var wave = new StreamGeometry();
                    using (var draw = wave.Open())
                    {
                        var bottom = place.Bottom - 1.5;
                        draw.BeginFigure(new Point(place.X, bottom), false, false);
                        for (var i = 1; i <= Math.Ceiling(Math.Min(Math.Max(place.Width, 6), 5000) / 3); i++) draw.LineTo(new Point(place.X + 3 * i, bottom - i % 2 * 2.5), true, true);
                    }
                    wave.Freeze();
                    context.DrawGeometry(null, pen, wave);
                }
            }
    }

    private void DrawBlanks(DrawingContext context, int line, CodeRows rows, int row, double top)
    {
        var (text, brush, middle) = (Document[line], _owner.Brush("TextMuted"), Math.Round(top + RowHeight / 2) + .5);
        for (var i = rows.StartOf(row); i < rows.EndOf(row); i++)
        {
            if (text[i] is not (' ' or '\t')) continue;
            var (from, to) = (_gutter - _offset.X + rows.XOf(row, i), _gutter - _offset.X + rows.XOf(row, i + 1));
            if (to < 0 || from > _size.Width) continue;
            if (text[i] == ' ') context.DrawEllipse(brush, null, new Point((from + to) / 2, middle), .9, .9);
            else
            {
                context.DrawLine(Line(brush), new Point(from + 2, middle), new Point(to - 2, middle));
                context.DrawLine(Line(brush), new Point(to - 5, middle - 3), new Point(to - 2, middle));
                context.DrawLine(Line(brush), new Point(to - 5, middle + 3), new Point(to - 2, middle));
            }
        }
    }

    private void DrawGutter(DrawingContext context)
    {
        var hasFolds = HasFolds;
        var right = _gutter - Gap - (hasFolds ? FoldWidth : 0);
        if (_numbers.Count > 500) _numbers.Clear();
        var (pale, strong, paper) = (_owner.Brush("TextMuted"), Line(_owner.Brush("BorderStrong")), _owner.Brush("Field"));
        var x = Math.Round(_gutter - Gap - FoldWidth / 2) + .5;
        foreach (var (line, y, rows) in _shown)
        {
            if (_owner.ShowLineNumbers)
            {
                if (!_numbers.TryGetValue(line, out var number))
                    _numbers[line] = number = new FormattedText((line + 1).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                        new Typeface(_owner.FontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), _owner.FontSize, pale, null, TextOptions.GetTextFormattingMode(_owner), VisualTreeHelper.GetDpi(this).PixelsPerDip);
                context.DrawText(number, new Point(right - number.Width, y + Formatter.Baseline - number.Baseline));
            }
            if (!hasFolds) continue;
            var at = Document.Lines[line];
            var (middle, bottom) = (Math.Round(y + RowHeight / 2) + .5, y + rows.Count * RowHeight);
            // The line at the side goes from the start of a block to its end.
            var goesOn = at.IsInBlock && (!at.EndsBlock || line + 1 < Document.Lines.Count && Document.Lines[line + 1].IsInBlock) || at.FoldLength > 0 && !at.IsFolded;
            if (at.IsInBlock) context.DrawLine(strong, new Point(x, y), new Point(x, goesOn ? bottom : middle));
            else if (goesOn) context.DrawLine(strong, new Point(x, middle), new Point(x, bottom));
            if (at.EndsBlock) context.DrawLine(strong, new Point(x, middle), new Point(x + 5, middle));
            if (at.FoldLength == 0) continue;
            var pen = line == _hotFold ? Line(_owner.Brush("Accent")) : strong;
            context.DrawRectangle(paper, pen, new Rect(x - 4, middle - 4, 8, 8));
            context.DrawLine(pen, new Point(x - 2, middle), new Point(x + 2, middle));
            if (at.IsFolded) context.DrawLine(pen, new Point(x, middle - 2), new Point(x, middle + 2));
        }
    }

    // Caret

    private void PlaceCaret()
    {
        using var context = _caret.RenderOpen();
        if (!IsKeyboardFocused) return;
        var place = RectOfShown(Caret);
        if (place.IsEmpty || place.X < _gutter - 1) return;
        if (_overwrites && !HasSelection) context.PushOpacity(.5);
        context.DrawRectangle(_owner.Foreground, null, new Rect(Math.Round(place.X), Math.Round(place.Y), _overwrites && !HasSelection ? Formatter.LetterWidth : Math.Max(SystemParameters.CaretWidth, 1), RowHeight));

        Rect RectOfShown(Place at)
        {
            var shown = _shown.Find(s => s.Line == at.Line);
            if (shown.Rows is null) return Rect.Empty;
            var row = shown.Rows.RowOf(at.Column, _atRowEnd);
            return new Rect(_gutter + shown.Rows.XOf(row, at.Column) - _offset.X, shown.Y + row * RowHeight, 0, RowHeight);
        }
    }

    /// <summary>Shows the caret, and lets it blink from now on.</summary>
    private void Blink()
    {
        _blink.Stop();
        _caret.Opacity = 1;
        if (!IsKeyboardFocused) return;
        // Windows can be set to a caret that does not blink.
        var time = GetCaretBlinkTime();
        if (time is 0 or uint.MaxValue) return;
        _blink.Interval = TimeSpan.FromMilliseconds(time);
        _blink.Start();
    }

    // Scrolling

    private double ContentWidth => Math.Max(_widest, _longest * Formatter.LetterWidth) + 4 * Gap;

    private Vector Clamp(Vector offset) => new(
        _owner.WrapLines ? 0 : Math.Clamp(offset.X, 0, Math.Max(ExtentWidth - ViewportWidth, 0)), Math.Clamp(offset.Y, 0, Math.Max(ExtentHeight - _size.Height, 0)));

    public ScrollViewer? ScrollOwner { get; set; }
    public bool CanHorizontallyScroll { get; set; }
    public bool CanVerticallyScroll { get; set; }
    public double ExtentWidth => _owner.WrapLines ? ViewportWidth : ContentWidth;
    public double ExtentHeight => RowsOfAll * RowHeight + 2 * Top;
    public double ViewportWidth => Math.Max(_size.Width - Gutter(), 0);
    public double ViewportHeight => _size.Height;
    public double HorizontalOffset => _offset.X;
    public double VerticalOffset => _offset.Y;

    private void ScrollTo(double x, double y)
    {
        var offset = Clamp(new Vector(double.IsNaN(x) ? 0 : x, double.IsNaN(y) ? 0 : y));
        if (offset == _offset) return;
        _offset = offset;
        InvalidateVisual();
        InvalidateScroll();
        _owner.OnScrolled();
    }

    public void SetHorizontalOffset(double offset) => ScrollTo(offset, _offset.Y);
    public void SetVerticalOffset(double offset) => ScrollTo(_offset.X, offset);
    public void LineUp() => SetVerticalOffset(_offset.Y - RowHeight);
    public void LineDown() => SetVerticalOffset(_offset.Y + RowHeight);
    public void LineLeft() => SetHorizontalOffset(_offset.X - Formatter.LetterWidth);
    public void LineRight() => SetHorizontalOffset(_offset.X + Formatter.LetterWidth);
    public void PageUp() => SetVerticalOffset(_offset.Y - _size.Height);
    public void PageDown() => SetVerticalOffset(_offset.Y + _size.Height);
    public void PageLeft() => SetHorizontalOffset(_offset.X - ViewportWidth);
    public void PageRight() => SetHorizontalOffset(_offset.X + ViewportWidth);
    private double Wheel => SystemParameters.WheelScrollLines < 0 ? _size.Height : SystemParameters.WheelScrollLines * RowHeight;
    public void MouseWheelUp() => SetVerticalOffset(_offset.Y - Wheel);
    public void MouseWheelDown() => SetVerticalOffset(_offset.Y + Wheel);
    public void MouseWheelLeft() => SetHorizontalOffset(_offset.X - 3 * Formatter.LetterWidth);
    public void MouseWheelRight() => SetHorizontalOffset(_offset.X + 3 * Formatter.LetterWidth);
    // The view scrolls to its caret itself.
    public Rect MakeVisible(Visual visual, Rect rectangle) => rectangle;

    protected override void OnDpiChanged(DpiScale old, DpiScale now)
    {
        base.OnDpiChanged(old, now);
        Restyle();
    }
}
