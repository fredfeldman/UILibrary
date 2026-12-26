using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using UILibrary.Wpf;

namespace UILibrary.Pdf;

/// <summary>
/// The pages in a <see cref="UiPdfViewer"/>. It is as large as what one sees and moves the pages itself, because a file of thousands of pages is too tall for WPF.
/// Pages are drawn on another thread, one at a time, and what is on screen goes first.
/// </summary>
internal sealed class PdfPages : FrameworkElement, IScrollInfo
{
    private const double Gap = 12, Edge = 16, Line = 48;
    /// <summary>A page with more pixels is drawn whole at this size, and sharp only where one looks.</summary>
    private const double MostPixels = 6e6;
    private const int Neighbors = 3;

    public static readonly DependencyProperty MarkBrushProperty = Brush(nameof(MarkBrush));
    public static readonly DependencyProperty MatchBrushProperty = Brush(nameof(MatchBrush));
    public static readonly DependencyProperty LineBrushProperty = Brush(nameof(LineBrush));

    private readonly Dictionary<int, Drawn> _drawn = []; // by index of the page
    private readonly DispatcherTimer _pull;
    private PdfFile? _file;
    private double[] _above = [0]; // height of all pages before each, at 100 %
    private Size _largest;
    private Size _view;
    private Vector _offset;
    private bool _busy;
    private Point? _pan;
    private PageLink? _pressed;
    private bool _selecting;
    private ILookup<int, PdfMatch>? _matches;

    public PdfPages()
    {
        ClipToBounds = true;
        _pull = new DispatcherTimer(DispatcherPriority.Input, Dispatcher) { Interval = TimeSpan.FromMilliseconds(40) };
        _pull.Tick += (_, _) => PullSelection();
        IsVisibleChanged += (_, _) => Work();
        Unloaded += (_, _) => _pull.Stop();
    }

    private static DependencyProperty Brush(string name) => DependencyProperty.Register(name, typeof(Brush), typeof(PdfPages),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush? MarkBrush { get => (Brush?)GetValue(MarkBrushProperty); set => SetValue(MarkBrushProperty, value); }
    public Brush? MatchBrush { get => (Brush?)GetValue(MatchBrushProperty); set => SetValue(MatchBrushProperty, value); }
    public Brush? LineBrush { get => (Brush?)GetValue(LineBrushProperty); set => SetValue(LineBrushProperty, value); }

    public double Zoom { get; private set; } = 1;
    /// <summary>How the user turned the pages, in quarters to the right.</summary>
    public int Turn { get; private set; }
    /// <summary>Index of the page that one reads, or that was asked for.</summary>
    public int Current { get; private set; }
    /// <summary>The two ends of the selected text, in the order of the mouse.</summary>
    public (Spot From, Spot To)? Selection { get; private set; }
    public PdfMatch? Match { get; private set; }

    public event Action? CurrentChanged;
    public event Action? ViewChanged;
    public event Action<PageLink>? LinkClicked;

    public Size ViewSize => _view;
    public Size Largest => _largest;
    internal bool IsWorking => _busy;
    internal IReadOnlyDictionary<int, Drawn> Known => _drawn;

    private double Dots => VisualTreeHelper.GetDpi(this).DpiScaleX;

    public void Show(PdfFile? file)
    {
        _file = file;
        _drawn.Clear();
        (Selection, _matches, Match, _offset, Current) = (null, null, null, default, 0);
        Stack();
        Moved();
    }

    private void Stack()
    {
        _above = new double[(_file?.PageCount ?? 0) + 1];
        _largest = default;
        for (var i = 0; i < _file?.PageCount; i++)
        {
            var size = SizeOf(i);
            _above[i + 1] = _above[i] + size.Height;
            _largest = new Size(Math.Max(_largest.Width, size.Width), Math.Max(_largest.Height, size.Height));
        }
    }

    /// <summary>Turns all pages, and stays at the page that one reads.</summary>
    public void SetTurn(int turn)
    {
        if (turn == Turn) return;
        Turn = turn;
        foreach (var drawn in _drawn.Values) (drawn.Whole, drawn.Part, drawn.WholeScale, drawn.PartScale) = (null, null, 0, 0);
        Stack();
        if (_file is { PageCount: > 0 }) GoTo(Current);
    }

    /// <summary>The size of a page the way it is on the screen, at 100 %.</summary>
    private Size SizeOf(int index)
    {
        var size = _file!.GetPageSize(index + 1);
        return Turn % 2 == 0 ? size : new Size(size.Height, size.Width);
    }

    /// <summary>From a place on the page in the file to the page on the screen.</summary>
    private Rect ToScreen(int index, Rect box)
    {
        var size = _file!.GetPageSize(index + 1);
        return Turn switch
        {
            1 => new Rect(size.Height - box.Bottom, box.X, box.Height, box.Width),
            2 => new Rect(size.Width - box.Right, size.Height - box.Bottom, box.Width, box.Height),
            3 => new Rect(box.Y, size.Width - box.Right, box.Height, box.Width),
            _ => box,
        };
    }

    private Point ToFile(int index, Point point)
    {
        var size = _file!.GetPageSize(index + 1);
        return Turn switch
        {
            1 => new Point(point.Y, size.Height - point.X),
            2 => new Point(size.Width - point.X, size.Height - point.Y),
            3 => new Point(size.Width - point.Y, point.X),
            _ => point,
        };
    }

    /// <summary>What is at the top of the view, to come back to it. Counted at 100 %.</summary>
    public (int Index, Point Point) Spot
    {
        get => _file is { PageCount: > 0 } ? Find(new Point(_view.Width / 2, 0)) : default;
        set
        {
            if (_file is null || value.Index >= _file.PageCount) return;
            var corner = Corner(value.Index) + _offset;
            MoveTo(new Vector(corner.X + value.Point.X * Zoom - _view.Width / 2, corner.Y + value.Point.Y * Zoom), null);
        }
    }

    /// <summary>Changes the size, while what is at the given place of the view stays there.</summary>
    public void SetZoom(double zoom, Point? around = null)
    {
        if (zoom == Zoom) return;
        var at = around ?? new Point(_view.Width / 2, 0);
        var spot = _file is null || _file.PageCount == 0 ? default : Find(at);
        Zoom = zoom;
        if (_file is { PageCount: > 0 })
        {
            var corner = Corner(spot.Index) + _offset;
            MoveTo(new Vector(corner.X + spot.Point.X * zoom - at.X, corner.Y + spot.Point.Y * zoom - at.Y), null);
        }
    }

    /// <summary>Shows a page from a height on it, a bit below the top edge when that is not the top of the page.</summary>
    public void GoTo(int index, double top = 0)
    {
        if (_file is null || index < 0 || index >= _file.PageCount) return;
        // On a page that lies on its side, the place is as far down as the line begins.
        if (Turn != 0 && top > 0) top = ToScreen(index, new Rect(0, top, 1, 1)).Y;
        MoveTo(new Vector(_offset.X, Top(index) + top * Zoom - (top > 0 ? 24 : Gap / 2)), index);
    }

    public void ShowMatches(IEnumerable<PdfMatch> matches, PdfMatch? current, bool move)
    {
        (_matches, Match) = (matches.ToLookup(m => m.Index), current);
        InvalidateVisual();
        if (!move || current is null) return;
        var box = current.Boxes[0];
        var place = Place(current.Index, box);
        if (new Rect(_view).Contains(place)) { SetCurrent(current.Index); return; }
        var x = place.Left >= 0 && place.Right <= _view.Width ? _offset.X : _offset.X + place.Left - _view.Width / 3;
        MoveTo(new Vector(x, _offset.Y + place.Top - _view.Height / 3), current.Index);
    }

    public void SelectAll()
    {
        if (_file is not { PageCount: > 0 }) return;
        Selection = (new Spot(0, 0), new Spot(_file.PageCount - 1, int.MaxValue));
        InvalidateVisual();
    }

    public void Select((Spot, Spot)? selection)
    {
        Selection = selection;
        InvalidateVisual();
    }

    // Layout

    protected override Size MeasureOverride(Size space) =>
        new(double.IsInfinity(space.Width) ? 600 : space.Width, double.IsInfinity(space.Height) ? 400 : space.Height);

    protected override Size ArrangeOverride(Size size)
    {
        if (size != _view)
        {
            _view = size;
            ViewChanged?.Invoke(); // may fit the size of the pages
            Moved();
        }
        return size;
    }

    protected override void OnDpiChanged(DpiScale old, DpiScale now)
    {
        base.OnDpiChanged(old, now);
        Moved();
    }

    private double Top(int index) => Edge + _above[index] * Zoom + index * Gap;

    /// <summary>Upper left corner of a page in the view.</summary>
    private Point Corner(int index) => new(
        Math.Max(Edge, (ExtentWidth - SizeOf(index).Width * Zoom) / 2) - _offset.X, Top(index) - _offset.Y);

    /// <summary>A page in the view, on whole pixels so that its picture stays sharp.</summary>
    internal Rect PageBox(int index)
    {
        var (corner, size, dots) = (Corner(index), SizeOf(index), Dots);
        return new Rect(Math.Round(corner.X * dots) / dots, Math.Round(corner.Y * dots) / dots, PdfFile.Pixels(size.Width, Zoom * dots) / dots, PdfFile.Pixels(size.Height, Zoom * dots) / dots);
    }

    /// <summary>From a place on a page to the view.</summary>
    internal Rect Place(int index, Rect box)
    {
        var page = PageBox(index);
        box = ToScreen(index, box);
        return new Rect(page.X + box.X * Zoom, page.Y + box.Y * Zoom, box.Width * Zoom, box.Height * Zoom);
    }

    private (int Index, Point Point) Find(Point view)
    {
        var index = PageAt(view.Y + _offset.Y);
        var corner = Corner(index);
        return (index, new Point((view.X - corner.X) / Zoom, (view.Y - corner.Y) / Zoom));
    }

    /// <summary>The page at a height of all pages, or the one above it.</summary>
    private int PageAt(double height)
    {
        var (low, high) = (0, _above.Length - 2);
        while (low < high)
        {
            var middle = (low + high + 1) / 2;
            if (Top(middle) <= height) low = middle;
            else high = middle - 1;
        }
        return low;
    }

    private (int First, int Last) Visible() => _file is not { PageCount: > 0 } || _view.Width <= 0 ? (0, -1) : (PageAt(_offset.Y), PageAt(_offset.Y + _view.Height));

    private void MoveTo(Vector offset, int? asked)
    {
        _offset = offset;
        Moved(asked);
    }

    private void Moved(int? asked = null)
    {
        _offset = new Vector(Math.Clamp(_offset.X, 0, Math.Max(0, ExtentWidth - _view.Width)), Math.Clamp(_offset.Y, 0, Math.Max(0, ExtentHeight - _view.Height)));
        // The last pages may not reach the top. The one that was asked for is still the current one.
        if (_file is { PageCount: > 0 }) SetCurrent(asked ?? PageAt(_offset.Y + _view.Height / 3));
        ScrollOwner?.InvalidateScrollInfo();
        InvalidateVisual();
        Work();
    }

    private void SetCurrent(int index)
    {
        if (Current == index) return;
        Current = index;
        CurrentChanged?.Invoke();
    }

    // Drawing

    protected override void OnRender(DrawingContext context)
    {
        context.DrawRectangle(Brushes.Transparent, null, new Rect(_view)); // for the mouse
        var (first, last) = Visible();
        for (var index = first; index <= last; index++)
        {
            var box = PageBox(index);
            var edge = 1 / Dots;
            context.DrawRectangle(LineBrush, null, new Rect(box.X - edge, box.Y - edge, box.Width + 2 * edge, box.Height + 2 * edge));
            context.DrawRectangle(Brushes.White, null, box);
            if (!_drawn.TryGetValue(index, out var drawn)) continue;
            if (drawn.Whole is not null) context.DrawImage(drawn.Whole, box);
            if (drawn.Part is not null && drawn.PartScale == Zoom * Dots)
                context.DrawImage(drawn.Part, new Rect(box.X + drawn.PartArea.X / Dots, box.Y + drawn.PartArea.Y / Dots, drawn.PartArea.Width / Dots, drawn.PartArea.Height / Dots));
            foreach (var match in _matches?[index] ?? [])
                Mark(context, index, match.Boxes, MatchBrush, match == Match ? 0.6 : 0.25);
            if (drawn.Text is not null && SelectedPart(index) is { } part) Mark(context, index, drawn.Text.Boxes(part.Start, part.End), MarkBrush, 0.35);
        }
    }

    private void Mark(DrawingContext context, int index, IEnumerable<Rect> boxes, Brush? brush, double strength)
    {
        context.PushOpacity(strength);
        foreach (var box in boxes) context.DrawRectangle(brush, null, Place(index, box));
        context.Pop();
    }

    /// <summary>What of a page is selected. The end can lie after the text.</summary>
    private (int Start, int End)? SelectedPart(int index)
    {
        if (Ordered() is not var (from, to) || index < from.Index || index > to.Index) return null;
        return (index == from.Index ? from.Place : 0, index == to.Index ? to.Place : int.MaxValue);
    }

    public (Spot From, Spot To)? Ordered() => Selection is not var (a, b) || a == b ? null : (a.Index, a.Place).CompareTo((b.Index, b.Place)) < 0 ? (a, b) : (b, a);

    /// <summary>Starts the next piece of work, if there is one and nothing is being drawn.</summary>
    private void Work()
    {
        if (_busy || _file is not { } file || !IsVisible || Next() is not { } job) return;
        _busy = true;
        var turn = Turn;
        Task.Run(() =>
        {
            Action<Drawn>? result = null;
            try { result = job.Run(file); }
            catch (ObjectDisposedException) { }
            catch (Exception e) when (e is OutOfMemoryException or OverflowException or ArgumentException) { } // the page stays white
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            {
                _busy = false;
                if (file == _file && turn == Turn)
                {
                    if (!_drawn.TryGetValue(job.Index, out var drawn)) _drawn[job.Index] = drawn = new Drawn();
                    (result ?? job.Failed)(drawn);
                    InvalidateVisual();
                }
                Work();
            });
        });
    }

    private Job? Next()
    {
        var (first, last) = Visible();
        if (last < first) return null;
        foreach (var far in _drawn.Keys.Where(i => i < first - Neighbors || i > last + Neighbors).ToList()) _drawn.Remove(far);
        var scale = Zoom * Dots;
        for (var i = first; i <= last; i++) if (Whole(i) is { } job) return job;
        for (var i = first; i <= last; i++) if (Sharp(i) is { } job) return job;
        for (var i = first; i <= last; i++) if (!_drawn.TryGetValue(i, out var drawn) || drawn.Text is null) return Text(i);
        return last + 1 < _file!.PageCount && Whole(last + 1) is { } next ? next : first > 0 ? Whole(first - 1) : null;

        Job? Whole(int index)
        {
            var (size, turn) = (SizeOf(index), Turn);
            var wanted = Math.Min(scale, Math.Sqrt(MostPixels / (size.Width * size.Height)));
            if (_drawn.TryGetValue(index, out var drawn) && drawn.WholeScale == wanted) return null;
            return new Job(index, file => { var picture = file.Render(index + 1, wanted, null, turn); return d => (d.Whole, d.WholeScale) = (picture, wanted); }, d => (d.Whole, d.WholeScale) = (null, wanted));
        }

        Job? Sharp(int index)
        {
            if (_drawn.TryGetValue(index, out var drawn) && drawn.WholeScale == scale) return null;
            var (box, dots, turn) = (PageBox(index), Dots, Turn);
            var seen = Pixels(new Rect(_view), box, dots);
            if (seen.Width <= 0 || seen.Height <= 0 || drawn is not null && drawn.PartScale == scale && Holds(drawn.PartArea, seen)) return null;
            // A little more than one sees, so that a small move needs no new picture.
            var around = new Rect(_view);
            around.Inflate(_view.Width / 4, _view.Height / 4);
            var area = Pixels(around, box, dots);
            return new Job(index, file => { var picture = file.Render(index + 1, scale, area, turn); return d => (d.Part, d.PartScale, d.PartArea) = (picture, scale, area); },
                d => (d.Part, d.PartScale, d.PartArea) = (null, scale, area));
        }

        static Job Text(int index) => new(index, file => { var text = file.Read(index + 1); return d => d.Text = text; }, d => d.Text = PageText.Empty);
    }

    /// <summary>The pixels of a page that lie in an area of the view.</summary>
    private static Int32Rect Pixels(Rect area, Rect page, double dots)
    {
        area.Intersect(page);
        if (area.IsEmpty) return Int32Rect.Empty;
        int left = (int)Math.Floor((area.Left - page.Left) * dots), top = (int)Math.Floor((area.Top - page.Top) * dots);
        int right = (int)Math.Min(Math.Ceiling((area.Right - page.Left) * dots), Math.Round(page.Width * dots)), bottom = (int)Math.Min(Math.Ceiling((area.Bottom - page.Top) * dots), Math.Round(page.Height * dots));
        return right <= left || bottom <= top ? Int32Rect.Empty : new Int32Rect(left, top, right - left, bottom - top);
    }

    private static bool Holds(Int32Rect outer, Int32Rect inner) =>
        inner.X >= outer.X && inner.Y >= outer.Y && inner.X + inner.Width <= outer.X + outer.Width && inner.Y + inner.Height <= outer.Y + outer.Height;

    // Mouse

    private (Spot Spot, PageText Text, Point Point)? TextAt(Point view)
    {
        if (_file is not { PageCount: > 0 }) return null;
        var (index, point) = Find(view);
        point = ToFile(index, point);
        return _drawn.TryGetValue(index, out var drawn) && drawn.Text is { } text ? (new Spot(index, text.PlaceAt(point)), text, point) : null;
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        var at = e.GetPosition(this);
        if (e.ChangedButton == MouseButton.Middle)
        {
            _pan = at;
            Cursor = Cursors.ScrollAll;
            CaptureMouse();
            e.Handled = true;
        }
        if (e.ChangedButton != MouseButton.Left || TextAt(at) is not { } hit) return;
        _pressed = hit.Text.LinkAt(hit.Point);
        if (_pressed is null)
        {
            var word = hit.Text.WordAt(hit.Spot.Place);
            Selection = e.ClickCount == 2 ? (hit.Spot with { Place = word.Start }, hit.Spot with { Place = word.End })
                : Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) && Selection is { } old ? (old.From, hit.Spot) : (hit.Spot, hit.Spot);
            _selecting = e.ClickCount == 1;
            InvalidateVisual();
        }
        CaptureMouse();
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var at = e.GetPosition(this);
        if (_pan is { } start)
        {
            _pan = at;
            MoveTo(_offset - (at - start), null);
            return;
        }
        if (_selecting)
        {
            PullSelection();
            _pull.IsEnabled = at.Y < 0 || at.Y > _view.Height;
            return;
        }
        var hit = TextAt(at);
        var link = hit?.Text.LinkAt(hit.Value.Point);
        Cursor = link is not null ? Cursors.Hand : hit is { } text && text.Text.IsOverText(text.Point) ? Cursors.IBeam : null;
        var tip = link?.Address?.ToString();
        if (!Equals(ToolTip, tip)) ToolTip = tip; // where a link leads, before one clicks
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        var pressed = _pressed;
        if (!IsMouseCaptured) return;
        ReleaseMouseCapture();
        e.Handled = true;
        if (pressed is not null && e.ChangedButton == MouseButton.Left && TextAt(e.GetPosition(this)) is { } hit && hit.Text.LinkAt(hit.Point) == pressed) LinkClicked?.Invoke(pressed);
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        (_pan, _pressed, _selecting, Cursor) = (null, null, false, null);
        _pull.Stop();
    }

    /// <summary>Takes the selection to the mouse, and moves the pages while that is above or below them.</summary>
    private void PullSelection()
    {
        if (!_selecting || Selection is not { } selection) return;
        var at = Mouse.GetPosition(this);
        if (_pull.IsEnabled) MoveTo(_offset + new Vector(0, at.Y < 0 ? at.Y / 2 : at.Y > _view.Height ? (at.Y - _view.Height) / 2 : 0), null);
        if (TextAt(new Point(at.X, Math.Clamp(at.Y, 0, Math.Max(0, _view.Height - 1)))) is not { } hit) return;
        Selection = (selection.From, hit.Spot);
        InvalidateVisual();
    }

    // Scrolling

    public ScrollViewer? ScrollOwner { get; set; }
    public bool CanHorizontallyScroll { get; set; }
    public bool CanVerticallyScroll { get; set; }
    public double ExtentWidth => Math.Max(_view.Width, _largest.Width * Zoom + 2 * Edge);
    public double ExtentHeight => _file is not { PageCount: > 0 } ? 0 : Top(_file.PageCount - 1) + (_above[^1] - _above[^2]) * Zoom + Edge;
    public double ViewportWidth => _view.Width;
    public double ViewportHeight => _view.Height;
    public double HorizontalOffset => _offset.X;
    public double VerticalOffset => _offset.Y;
    public void SetHorizontalOffset(double offset) { if (offset != _offset.X) MoveTo(new Vector(offset, _offset.Y), null); }
    public void SetVerticalOffset(double offset) { if (offset != _offset.Y) MoveTo(new Vector(_offset.X, offset), null); }
    public void LineUp() => SetVerticalOffset(_offset.Y - Line);
    public void LineDown() => SetVerticalOffset(_offset.Y + Line);
    public void LineLeft() => SetHorizontalOffset(_offset.X - Line);
    public void LineRight() => SetHorizontalOffset(_offset.X + Line);
    public void PageUp() => SetVerticalOffset(_offset.Y - Math.Max(Line, _view.Height - Line));
    public void PageDown() => SetVerticalOffset(_offset.Y + Math.Max(Line, _view.Height - Line));
    public void PageLeft() => SetHorizontalOffset(_offset.X - _view.Width);
    public void PageRight() => SetHorizontalOffset(_offset.X + _view.Width);
    public void MouseWheelUp() => SetVerticalOffset(_offset.Y - 2 * Line);
    public void MouseWheelDown() => SetVerticalOffset(_offset.Y + 2 * Line);
    public void MouseWheelLeft() => LineLeft();
    public void MouseWheelRight() => LineRight();
    public Rect MakeVisible(Visual visual, Rect rectangle) => rectangle;

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    /// <summary>What is known of a page near the view.</summary>
    internal sealed class Drawn
    {
        public BitmapSource? Whole, Part;
        public double WholeScale, PartScale;
        public Int32Rect PartArea;
        public PageText? Text;
    }

    /// <param name="Run">Works on another thread, and gives what to do with the result.</param>
    /// <param name="Failed">Notes that the work is done although nothing came of it, so that it is not tried again and again.</param>
    private sealed record Job(int Index, Func<PdfFile, Action<Drawn>> Run, Action<Drawn> Failed);

    /// <summary>Gives a screen reader the text of the current page.</summary>
    private sealed class Peer(PdfPages owner) : FrameworkElementAutomationPeer(owner), IValueProvider
    {
        private PdfPages Pages => (PdfPages)Owner;
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Document;
        protected override string GetClassNameCore() => nameof(PdfPages);
        protected override string GetNameCore() => Pages._file is { } file ? UiTexts.Format("Page {0} of {1}", Pages.Current + 1, file.PageCount) : UiTexts.Get("No document");
        protected override bool IsControlElementCore() => true;
        protected override bool IsContentElementCore() => true;
        public override object? GetPattern(PatternInterface pattern) => pattern == PatternInterface.Value ? this : base.GetPattern(pattern);
        public string Value => Pages._drawn.TryGetValue(Pages.Current, out var drawn) ? drawn.Text?.Text ?? "" : "";
        public bool IsReadOnly => true;
        public void SetValue(string value) => throw new InvalidOperationException("The text of a PDF file cannot be changed.");
    }
}

/// <summary>A place between two letters of a page.</summary>
internal readonly record struct Spot(int Index, int Place);

/// <summary>A place where the search found something.</summary>
internal sealed record PdfMatch(int Index, IReadOnlyList<Rect> Boxes);
