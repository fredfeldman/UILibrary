using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Planning;

/// <summary>Tells which box the user opened.</summary>
public sealed class ChartBoxEventArgs(ChartBox box) : EventArgs
{
    public ChartBox Box { get; } = box;
}

/// <summary>
/// Base of the flow chart and the organization chart: boxes with lines between them, which find their places by themselves. The user zooms with
/// Ctrl and the wheel, drags the view, and goes from box to box with the arrow keys.
/// </summary>
public abstract class UiBoxChart : UiZoomSurface
{
    public static readonly DependencyProperty SelectedBoxProperty = DependencyProperty.Register(nameof(SelectedBox), typeof(ChartBox), typeof(UiBoxChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault | FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiBoxChart)d).OnSelectedChanged()));
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(nameof(Label), typeof(string), typeof(UiBoxChart), new PropertyMetadata(null));

    private readonly Dictionary<ChartBox, BoxPeer> _peers = [];
    private readonly HashSet<ChartBox> _watched = [];
    private BoxLayout? _layout;
    private FontFamily? _font;
    private ChartBox? _hovered;

    private protected UiBoxChart() => FocusVisualStyle = null;

    /// <summary>The name for screen readers and for the printed page.</summary>
    public string? Label { get => (string?)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public ChartBox? SelectedBox { get => (ChartBox?)GetValue(SelectedBoxProperty); set => SetValue(SelectedBoxProperty, value); }

    /// <summary>After a double-click on a box, or Enter.</summary>
    public event EventHandler<ChartBoxEventArgs>? BoxOpened;

    private protected abstract BoxLayout MakeLayout(PlanInk ink);
    /// <summary>All boxes whose changes count, on show or not.</summary>
    private protected abstract IEnumerable<ChartBox> AllBoxes { get; }
    private protected abstract string KindName { get; }
    /// <summary>What a screen reader says after the texts of a box.</summary>
    private protected abstract string Explain(ChartBox box);
    private protected virtual void DrawOutline(DrawingContext context, Rect place, ChartBox box, Brush? fill, Pen? pen) => context.DrawRoundedRectangle(fill, pen, place, 4, 4);
    private protected virtual void DrawMore(DrawingContext context, PlanInk ink, BoxLayout.Placed box) { }

    internal BoxLayout Layout
    {
        get
        {
            // Another theme can have another font, and with it other sizes.
            var font = TextElement.GetFontFamily(this);
            if (_layout is null || !Equals(_font, font)) (_layout, _font) = (MakeLayout(PlanInk.Of(this)), font);
            return _layout;
        }
    }

    protected override Size? FitSize => Layout.Size is { Width: > 0 } size ? size : null;
    protected override double LargestFit => 1.25;

    protected override Size MeasureOverride(Size availableSize)
    {
        var (wide, tall) = (Layout.Size.Width + 2 * Gap, Layout.Size.Height + 2 * Gap);
        return new Size(Math.Min(wide, availableSize.Width), Math.Min(tall, availableSize.Height));
    }

    /// <summary>For a list of boxes that changed.</summary>
    private protected void OnBoxesChanged(object? sender, EventArgs e)
    {
        var all = AllBoxes.ToHashSet();
        foreach (var gone in _watched.Except(all).ToArray())
        {
            _watched.Remove(gone);
            _peers.Remove(gone);
            WeakEventManager<ChartBox, EventArgs>.RemoveHandler(gone, nameof(ChartBox.Changed), OnBoxesChanged);
        }
        // Weak, because the boxes can outlive this.
        foreach (var box in all)
            if (_watched.Add(box)) WeakEventManager<ChartBox, EventArgs>.AddHandler(box, nameof(ChartBox.Changed), OnBoxesChanged);
        Refresh();
    }

    private protected void Refresh()
    {
        // The box in hand stays where it is on screen, also when the others move around it.
        var before = _layout is not null && SelectedBox is { } box ? PlaceOf(box) : null;
        _layout = null;
        if (SelectedBox is { } selected && PlaceOf(selected) is null) SetCurrentValue(SelectedBoxProperty, Above(selected));
        InvalidateMeasure();
        if (!IsFitted && before is { } old && SelectedBox is { } same && PlaceOf(same) is { } now) MoveBy((old.TopLeft - now.TopLeft) * Zoom);
        FitAgain();
        if (UIElementAutomationPeer.FromElement(this) is { } peer) peer.InvalidatePeer();
    }

    /// <summary>What is selected when a box is no longer shown.</summary>
    private protected virtual ChartBox? Above(ChartBox box) => null;

    private Rect? PlaceOf(ChartBox box) => Layout.Boxes.Find(b => b.Box == box)?.Place;

    // ---- Drawing ----

    protected override void DrawContent(DrawingContext context, DrawingPalette palette)
    {
        var layout = Layout;
        if (layout.Boxes.Count == 0) return;
        Paint(context, PlanInk.Of(this), layout, true);
    }

    /// <summary>The whole chart for paper, whatever is in view.</summary>
    internal (DrawingGroup Drawing, Size Size) ToDrawing()
    {
        var ink = PlanInk.Paper();
        var layout = MakeLayout(ink);
        if (layout.Boxes.Count == 0) throw new InvalidOperationException("The chart is empty.");
        var drawing = new DrawingGroup();
        using (var context = drawing.Open())
        {
            // Without this a picture would start at the first line that is drawn.
            context.DrawRectangle(Brushes.Transparent, null, new Rect(layout.Size));
            Paint(context, ink, layout, false);
        }
        drawing.Freeze();
        return (drawing, layout.Size);
    }

    private void Paint(DrawingContext context, PlanInk ink, BoxLayout layout, bool isOnScreen)
    {
        var (line, chosen) = (new Pen(ink["TextMuted"], 1.2) { LineJoin = PenLineJoin.Round }, new Pen(ink["AccentText"], 2) { LineJoin = PenLineJoin.Round });
        foreach (var way in layout.Lines.OrderBy(IsNear))
        {
            var isNear = isOnScreen && IsNear(way);
            var points = way.Points.ToArray();
            var end = points[^1];
            // The line ends inside its head, or it would stick out at the tip.
            if (way.HasArrow) points[^1] = end - Direction(points) * 5;
            context.DrawGeometry(null, isNear ? chosen : line, PlanInk.Path(false, points));
            if (way.HasArrow) context.DrawGeometry(isNear ? chosen.Brush : line.Brush, null, PlanInk.Arrow(end, Direction(points)));
        }
        foreach (var way in layout.Lines.Where(l => l.Text is not null))
        {
            var text = ink.Text(way.Text!, "TextSecondary", size: 11.5, width: 90);
            context.DrawText(text, way.IsTextLeft ? way.TextAt - new Vector(text.Width, 0) : way.TextAt);
        }
        foreach (var box in layout.Boxes)
        {
            var isSelected = isOnScreen && box.Box == SelectedBox;
            // Pale colors can be see-through, and lines may not show behind a box.
            DrawOutline(context, box.Place, box.Box, ink["Surface"], null);
            DrawOutline(context, box.Place, box.Box, ink.Pale(box.Box.Tone), new Pen(isSelected ? ink["AccentText"] : box.Box.Tone == Tone.Neutral ? ink["BorderStrong"] : ink.Strong(box.Box.Tone), isSelected ? 2.5 : 1.2));
            if (isOnScreen && box.Box == _hovered) DrawOutline(context, box.Place, box.Box, ink["Hover"], null);
            var tall = box.Text.Height + (box.Detail is null ? 0 : box.Detail.Height + 2);
            var at = new Point(box.Place.X + (box.Place.Width - box.Text.MaxTextWidth) / 2, box.Place.Y + (box.Place.Height - tall) / 2);
            // The layout was made with the brushes of its time.
            box.Text.SetForegroundBrush(ink["Text"]);
            box.Detail?.SetForegroundBrush(ink["TextSecondary"]);
            context.DrawText(box.Text, at);
            if (box.Detail is not null) context.DrawText(box.Detail, at + new Vector(0, box.Text.Height + 2));
            if (isOnScreen) DrawMore(context, ink, box);
            if (isSelected && IsKeyboardFocused) context.DrawRoundedRectangle(null, new Pen(ink["AccentText"], 1) { DashStyle = new DashStyle([2, 2], 0) }, Rect.Inflate(box.Place, 5, 5), 6, 6);
        }

        bool IsNear(BoxLayout.Line l) => SelectedBox is { } box && (l.From == box || l.To == box);
        static Vector Direction(Point[] points) { var way = points[^1] - points[^2]; way.Normalize(); return way; }
    }

    // ---- Mouse ----

    internal ChartBox? BoxAt(Point at) => Layout.Boxes.FindLast(b => b.Place.Contains(at))?.Box;

    protected override Cursor? CursorAt(Point at)
    {
        Hover(BoxAt(at));
        return _hovered is null ? null : Cursors.Hand;
    }

    private void Hover(ChartBox? box)
    {
        if (_hovered == box) return;
        _hovered = box;
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        Hover(null);
    }

    protected override void Click(Point at) => SetCurrentValue(SelectedBoxProperty, BoxAt(at));

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        var isDouble = e is { ChangedButton: MouseButton.Left, ClickCount: 2 };
        var at = ToContent(e.GetPosition(this));
        base.OnMouseDown(e);
        if (isDouble && BoxAt(at) is { } box) Open(box);
    }

    private void Open(ChartBox box) => BoxOpened?.Invoke(this, new(box));

    // ---- Keyboard ----

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled) e.Handled = Press(e.Key, Keyboard.Modifiers);
    }

    internal virtual bool Press(Key key, ModifierKeys modifiers)
    {
        switch (key, modifiers)
        {
            case (Key.Up or Key.Down or Key.Left or Key.Right, ModifierKeys.None): return Go(key);
            case (Key.Home, ModifierKeys.None): return Choose(Layout.Boxes.FirstOrDefault()?.Box);
            case (Key.Enter, ModifierKeys.None) when SelectedBox is { } box: Open(box); return true;
            case (Key.OemPlus or Key.Add, ModifierKeys.Control or (ModifierKeys.Control | ModifierKeys.Shift)): ZoomBy(1.25); return true;
            case (Key.OemMinus or Key.Subtract, ModifierKeys.Control): ZoomBy(0.8); return true;
            case (Key.D0 or Key.NumPad0, ModifierKeys.Control): Fit(); return true;
            default: return false;
        }
    }

    /// <summary>To the nearest box in the direction of the key. What is off to the side counts as further away.</summary>
    private bool Go(Key key)
    {
        if (SelectedBox is null || PlaceOf(SelectedBox) is not { } from) return Choose(Layout.Boxes.FirstOrDefault()?.Box);
        var way = key switch { Key.Up => new Vector(0, -1), Key.Down => new(0, 1), Key.Left => new(-1, 0), _ => new Vector(1, 0) };
        static Point Middle(Rect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);
        var isLevel = way.Y == 0;
        // Left and right stay in the row as long as there is a box. Up and down first follow the lines.
        double Far(BoxLayout.Placed box)
        {
            var by = Middle(box.Place) - Middle(from);
            var (along, aside) = (by * way, Math.Abs(Vector.CrossProduct(by, way)));
            if (along < 1 || isLevel && (box.Place.Bottom < from.Top || box.Place.Top > from.Bottom)) return double.PositiveInfinity;
            var isLinked = Layout.Lines.Exists(l => l.From == SelectedBox && l.To == box.Box || l.To == SelectedBox && l.From == box.Box);
            return along + 2 * aside + (isLevel || isLinked ? 0 : 10_000);
        }
        var next = Layout.Boxes.Select(b => (b.Box, Far: Far(b))).Where(b => double.IsFinite(b.Far)).OrderBy(b => b.Far).Select(b => b.Box).FirstOrDefault();
        if (next is not null) Choose(next);
        // At the edge the key does nothing, but the focus stays here.
        return true;
    }

    private bool Choose(ChartBox? box)
    {
        if (box is null) return false;
        SetCurrentValue(SelectedBoxProperty, box);
        BringIntoView(box);
        return true;
    }

    /// <summary>Moves the view so that a box is in it.</summary>
    public void BringIntoView(ChartBox box)
    {
        ArgumentNullException.ThrowIfNull(box);
        if (PlaceOf(box) is not { } place || ActualWidth < 60) return;
        Point from = ToView(place.TopLeft), to = ToView(place.BottomRight);
        static double By(double from, double to, double room) => from < Gap || to - from > room - 2 * Gap ? Gap - from : to > room - Gap ? room - Gap - to : 0;
        MoveBy(new Vector(By(from.X, to.X, ActualWidth), By(from.Y, to.Y, ActualHeight)));
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        InvalidateVisual();
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        InvalidateVisual();
    }

    // ---- Screen readers ----

    private void OnSelectedChanged()
    {
        if (UIElementAutomationPeer.FromElement(this) is null || SelectedBox is not { } box) return;
        var peer = PeerOf(box);
        peer.RaiseAutomationEvent(AutomationEvents.SelectionItemPatternOnElementSelected);
        if (IsKeyboardFocused) peer.RaiseAutomationEvent(AutomationEvents.AutomationFocusChanged);
    }

    private BoxPeer PeerOf(ChartBox box) => _peers.TryGetValue(box, out var peer) ? peer : _peers[box] = new BoxPeer(this, box);

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private protected virtual bool? IsOpen(ChartBox box) => null;
    private protected virtual void SetOpen(ChartBox box, bool isOpen) { }

    private sealed class Peer(UiBoxChart owner) : FrameworkElementAutomationPeer(owner), ISelectionProvider
    {
        private UiBoxChart Chart => (UiBoxChart)Owner;
        public bool CanSelectMultiple => false;
        public bool IsSelectionRequired => false;
        public IRawElementProviderSimple[] GetSelection() => Chart.SelectedBox is { } box && Chart.PlaceOf(box) is not null ? [ProviderFromPeer(Chart.PeerOf(box))] : [];
        public IRawElementProviderSimple Provider => ProviderFromPeer(this);
        public override object? GetPattern(PatternInterface pattern) => pattern == PatternInterface.Selection ? this : base.GetPattern(pattern);
        protected override List<AutomationPeer> GetChildrenCore() => [.. Chart.Layout.Boxes.Select(b => Chart.PeerOf(b.Box))];
        protected override string GetClassNameCore() => Chart.GetType().Name;
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.List;
        protected override string GetLocalizedControlTypeCore() => Chart.KindName;
        protected override string GetNameCore() => base.GetNameCore() is { Length: > 0 } name ? name : Chart.Label ?? "";
    }

    private sealed class BoxPeer(UiBoxChart chart, ChartBox box) : AutomationPeer, ISelectionItemProvider, IInvokeProvider, IExpandCollapseProvider
    {
        public bool IsSelected => chart.SelectedBox == box;
        public IRawElementProviderSimple? SelectionContainer => (FromElement(chart) as Peer)?.Provider;
        public void Select() => chart.Choose(box);
        public void AddToSelection() => Select();
        public void RemoveFromSelection() { if (IsSelected) chart.SetCurrentValue(SelectedBoxProperty, null); }
        public void Invoke() => chart.Dispatcher.BeginInvoke(() => chart.Open(box));
        public ExpandCollapseState ExpandCollapseState => chart.IsOpen(box) switch { true => ExpandCollapseState.Expanded, false => ExpandCollapseState.Collapsed, _ => ExpandCollapseState.LeafNode };
        public void Expand() => chart.SetOpen(box, true);
        public void Collapse() => chart.SetOpen(box, false);

        private static AutomationPeer? FromElement(UIElement element) => UIElementAutomationPeer.FromElement(element);

        public override object? GetPattern(PatternInterface pattern) => pattern switch
        {
            PatternInterface.SelectionItem or PatternInterface.Invoke => this,
            PatternInterface.ExpandCollapse when chart.IsOpen(box) is not null => this,
            _ => null,
        };

        protected override string GetNameCore() => string.IsNullOrEmpty(box.Detail) ? box.Text : $"{box.Text}, {box.Detail}";
        protected override string GetHelpTextCore() => chart.Explain(box);
        protected override string GetItemStatusCore() => box.Tone is Tone.Neutral or Tone.Accent ? "" : box.Tone.ToString();
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ListItem;
        protected override string GetClassNameCore() => box.GetType().Name;
        protected override Rect GetBoundingRectangleCore()
        {
            if (chart.PlaceOf(box) is not { } place || PresentationSource.FromVisual(chart) is null) return Rect.Empty;
            var view = Rect.Intersect(new Rect(chart.ToView(place.TopLeft), chart.ToView(place.BottomRight)), new Rect(chart.RenderSize));
            return view.IsEmpty ? Rect.Empty : new Rect(chart.PointToScreen(view.TopLeft), chart.PointToScreen(view.BottomRight));
        }
        protected override bool IsOffscreenCore() => !chart.IsVisible || GetBoundingRectangleCore().IsEmpty;
        protected override Point GetClickablePointCore() => GetBoundingRectangleCore() is { IsEmpty: false } at ? new Point(at.X + at.Width / 2, at.Y + at.Height / 2) : new Point(double.NaN, double.NaN);
        protected override List<AutomationPeer>? GetChildrenCore() => null;
        protected override string GetAcceleratorKeyCore() => "";
        protected override string GetAccessKeyCore() => "";
        protected override string GetAutomationIdCore() => "";
        protected override string GetItemTypeCore() => "";
        protected override AutomationPeer? GetLabeledByCore() => null;
        protected override AutomationOrientation GetOrientationCore() => AutomationOrientation.None;
        protected override bool HasKeyboardFocusCore() => IsSelected && chart.IsKeyboardFocused;
        protected override bool IsContentElementCore() => true;
        protected override bool IsControlElementCore() => true;
        protected override bool IsEnabledCore() => chart.IsEnabled;
        protected override bool IsKeyboardFocusableCore() => chart.Focusable;
        protected override bool IsPasswordCore() => false;
        protected override bool IsRequiredForFormCore() => false;
        protected override void SetFocusCore()
        {
            chart.Focus();
            Select();
        }
    }
}
