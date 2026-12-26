using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace UILibrary.Wpf.Diagrams;

/// <summary>Draws the diagram of a <see cref="UiWiringDiagram"/> and turns mouse and keyboard input into edits.</summary>
public partial class WiringDiagramSurface : FrameworkElement
{
    private enum DragKind { None, Pan, Move, Band, Wire, End, Part, Width, Text }
    private (string Wire, int Part) _part;
    private (string Wire, bool IsFrom) _end; // the end of a wire that is being moved

    private const double TerminalReach = 9, WireReach = 5;

    private readonly Dictionary<(DeviceDefinition, SymbolStyle, int Rotation), Drawing> _drawings = [];
    private readonly Dictionary<string, Brush> _wireBrushes = [];
    private readonly Dictionary<(string Text, double Size, Brush? Brush, FontWeight Weight), FormattedText> _texts = [];
    private FontFamily? _textFont;
    private DrawingGroup? _content;
    private (DiagramState, Dictionary<string, Point[]>) _contentOf;
    private string[] _contentSelection = [];
    private UiWiringDiagram? _owner;
    private Vector _offset = new(40, 40);
    private Dictionary<string, Point[]> _routes = [];
    private DiagramState? _preview;
    private DragKind _drag;
    private Point _dragFrom, _dragTo;
    private Vector _offsetFrom;
    private MouseButton _dragButton;
    private bool _hasPanned;
    private TerminalRef? _hover, _wireFrom;
    private HashSet<string> _bandBase = [];
    private bool _fitWhenSized = true;
    /// <summary>True until the user zooms or pans: the view then stays fitted when its size changes.</summary>
    private bool _isFitted;
    /// <summary>The size that the zoom belongs to.</summary>
    private Size _zoomSize;

    static WiringDiagramSurface()
    {
        FocusableProperty.OverrideMetadata(typeof(WiringDiagramSurface), new FrameworkPropertyMetadata(true));
        ClipToBoundsProperty.OverrideMetadata(typeof(WiringDiagramSurface), new FrameworkPropertyMetadata(true));
        AllowDropProperty.OverrideMetadata(typeof(WiringDiagramSurface), new FrameworkPropertyMetadata(true));
    }

    private static DependencyProperty Paint(string name) => DependencyProperty.Register(name, typeof(Brush), typeof(WiringDiagramSurface),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((WiringDiagramSurface)d).ForgetDrawings()));

    public static readonly DependencyProperty BackgroundProperty = Paint(nameof(Background));
    public static readonly DependencyProperty GridBrushProperty = Paint(nameof(GridBrush));
    /// <summary>What surrounds the page when there is one. The page itself has the <see cref="Background"/>.</summary>
    public static readonly DependencyProperty DeskBrushProperty = Paint(nameof(DeskBrush));
    public static readonly DependencyProperty PageEdgeBrushProperty = Paint(nameof(PageEdgeBrush));
    public static readonly DependencyProperty MarginBrushProperty = Paint(nameof(MarginBrush));
    public static readonly DependencyProperty DeviceFillProperty = Paint(nameof(DeviceFill));
    public static readonly DependencyProperty DeviceStrokeProperty = Paint(nameof(DeviceStroke));
    public static readonly DependencyProperty TextBrushProperty = Paint(nameof(TextBrush));
    public static readonly DependencyProperty MutedBrushProperty = Paint(nameof(MutedBrush));
    public static readonly DependencyProperty SelectionBrushProperty = Paint(nameof(SelectionBrush));
    public static readonly DependencyProperty SelectionFillProperty = Paint(nameof(SelectionFill));

    public Brush? Background { get => (Brush?)GetValue(BackgroundProperty); set => SetValue(BackgroundProperty, value); }
    public Brush? GridBrush { get => (Brush?)GetValue(GridBrushProperty); set => SetValue(GridBrushProperty, value); }
    public Brush? DeskBrush { get => (Brush?)GetValue(DeskBrushProperty); set => SetValue(DeskBrushProperty, value); }
    public Brush? PageEdgeBrush { get => (Brush?)GetValue(PageEdgeBrushProperty); set => SetValue(PageEdgeBrushProperty, value); }
    public Brush? MarginBrush { get => (Brush?)GetValue(MarginBrushProperty); set => SetValue(MarginBrushProperty, value); }
    public Brush? DeviceFill { get => (Brush?)GetValue(DeviceFillProperty); set => SetValue(DeviceFillProperty, value); }
    public Brush? DeviceStroke { get => (Brush?)GetValue(DeviceStrokeProperty); set => SetValue(DeviceStrokeProperty, value); }
    public Brush? TextBrush { get => (Brush?)GetValue(TextBrushProperty); set => SetValue(TextBrushProperty, value); }
    public Brush? MutedBrush { get => (Brush?)GetValue(MutedBrushProperty); set => SetValue(MutedBrushProperty, value); }
    public Brush? SelectionBrush { get => (Brush?)GetValue(SelectionBrushProperty); set => SetValue(SelectionBrushProperty, value); }
    public Brush? SelectionFill { get => (Brush?)GetValue(SelectionFillProperty); set => SetValue(SelectionFillProperty, value); }

    public WiringDiagramSurface() => RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);

    internal UiWiringDiagram? Owner
    {
        get => _owner;
        set
        {
            _owner = value;
            OnDocumentEdited();
        }
    }

    private DiagramState State => _preview ?? _owner?.Document.State ?? DiagramState.Empty;
    private double Zoom => _owner?.Zoom ?? 1;
    internal IReadOnlyDictionary<string, Point[]> Routes => _routes;

    internal Point ToDiagram(Point view) => new((view.X - _offset.X) / Zoom, (view.Y - _offset.Y) / Zoom);
    internal Point ToView(Point diagram) => new(diagram.X * Zoom + _offset.X, diagram.Y * Zoom + _offset.Y);
    internal Point ViewCenter => ToDiagram(new Point(ActualWidth / 2, ActualHeight / 2));

    internal void OnDocumentEdited()
    {
        CancelDrag();
        // Such as by undo or delete in the toolbar, which leave the focus where it is.
        if (_edited is { Id: not "" } edited && !State.Texts.Exists(t => t.Id == edited.Id)) EndTextEdit(keep: false);
        _routes = WireRouter.RoutesOf(State);
        _hover = null;
        InvalidateVisual();
    }

    // ---- View ----

    internal void ZoomAt(Point view, double factor)
    {
        if (_owner is null) return;
        var anchor = ToDiagram(view);
        _owner.SetCurrentValue(UiWiringDiagram.ZoomProperty, _owner.Zoom * factor);
        _offset = view - new Point(anchor.X * Zoom, anchor.Y * Zoom);
        InvalidateVisual();
    }

    internal void OnZoomChanged()
    {
        _isFitted = false;
        InvalidateVisual();
    }

    private Rect FitArea()
    {
        if (State.Devices.IsEmpty && State.Texts.IsEmpty && State.Sheet is null) return Rect.Empty;
        var area = Rect.Union(State.Sheet?.Page ?? Rect.Empty, DrawnArea());
        area.Inflate(15, 15);
        return area;
    }

    private static double FitZoom(Size view, Rect area) => Math.Min(view.Width / area.Width, view.Height / area.Height);

    internal void ZoomToFit()
    {
        _isFitted = false;
        // Not laid out yet, such as on a hidden tab.
        _fitWhenSized = ActualWidth < 1 || ActualHeight < 1;
        if (_fitWhenSized) return;
        _zoomSize = RenderSize;
        if (_owner is null || FitArea() is not { IsEmpty: false } area) return;
        _owner.SetCurrentValue(UiWiringDiagram.ZoomProperty, Math.Min(1.5, FitZoom(RenderSize, area)));
        _isFitted = true;
        _offset = new Vector(ActualWidth / 2 - (area.X + area.Width / 2) * Zoom, ActualHeight / 2 - (area.Y + area.Height / 2) * Zoom);
        InvalidateVisual();
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        if (IsPrint) return;
        if (_fitWhenSized || _isFitted) ZoomToFit();
        else ScaleToSize();
        if (IsSized) _owner?.OnSurfaceSized();
    }

    // Zoomed or panned by the user: what is in the middle stays there, and as much of the drawing stays in view.
    private void ScaleToSize()
    {
        // Squeezed to nothing for a moment: the zoom still belongs to the size before.
        if (_owner is null || ActualWidth < 60 || ActualHeight < 60) return;
        var from = _zoomSize;
        _zoomSize = RenderSize;
        if (from.Width < 1 || from.Height < 1 || FitArea() is not { IsEmpty: false } area) return;
        CancelDrag(); // it is measured from where the mouse was in the old view
        var middle = ToDiagram(new Point(from.Width / 2, from.Height / 2));
        _owner.SetCurrentValue(UiWiringDiagram.ZoomProperty, Zoom * FitZoom(RenderSize, area) / FitZoom(from, area));
        _offset = new Vector(ActualWidth / 2 - middle.X * Zoom, ActualHeight / 2 - middle.Y * Zoom);
        InvalidateVisual();
    }

    // ---- Hit testing, in diagram units ----

    internal TerminalRef? TerminalAt(Point point)
    {
        var reach = Math.Max(TerminalReach, 7 / Zoom);
        TerminalRef? best = null;
        foreach (var device in State.Devices)
        {
            if (!Rect.Inflate(device.Bounds, reach, reach).Contains(point)) continue;
            foreach (var terminal in device.Definition.Terminals)
            {
                var distance = (device.PositionOf(terminal) - point).Length;
                if (distance > reach) continue;
                reach = distance;
                best = new TerminalRef(device.Id, terminal.Id);
            }
        }
        return best;
    }

    /// <summary>The id of what is on top at a point: a text, a device or a wire.</summary>
    private string? ItemAt(Point point) => TextAt(point)?.Id ?? DeviceAt(point)?.Id ?? WireAt(point)?.Id;

    internal DiagramDevice? DeviceAt(Point point) => State.Devices.FindLast(d => d.Bounds.Contains(point));

    internal DiagramWire? WireAt(Point point) => State.Wires.FindLast(w => PartAt(w, point) >= 0);

    /// <summary>Which straight part of a wire is at a point, or -1. At a corner, the longer one.</summary>
    internal int PartAt(DiagramWire wire, Point point)
    {
        if (!_routes.TryGetValue(wire.Id, out var route)) return -1;
        var reach = Math.Max(WireReach, 5 / Zoom);
        return Enumerable.Range(0, route.Length - 1).Where(i => Rect.Inflate(new Rect(route[i], route[i + 1]), reach, reach).Contains(point))
            .OrderByDescending(i => (route[i + 1] - route[i]).Length).FirstOrDefault(-1);
    }

    // ---- Mouse ----

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        if (_owner is null || _drag != DragKind.None || _editor is { IsMouseOver: true }) return;
        // First, so that an inspector field being edited commits to the wire it was showing.
        Focus();
        e.Handled = true;
        var at = ToDiagram(e.GetPosition(this));
        if (e is { ChangedButton: MouseButton.Left, ClickCount: 2 } && !IsPanReady && _owner is { Placing: null, IsPlacingText: false }
            && Activate(at)) return;
        Press(e.ChangedButton, e.GetPosition(this));
    }

    private bool IsPanReady => _owner is { PanMode: true } || (IsKeyboardFocused && Keyboard.IsKeyDown(Key.Space));

    internal void Press(MouseButton button, Point position)
    {
        _dragFrom = _dragTo = position;
        _offsetFrom = _offset;
        _dragButton = button;
        _hasPanned = false;
        // The right button pans once it moves; until then it may be a click for the menu.
        if (button is MouseButton.Middle or MouseButton.Right || (button == MouseButton.Left && IsPanReady))
        {
            Begin(DragKind.Pan);
            if (button != MouseButton.Right) Cursor = Cursors.SizeAll;
            return;
        }
        if (button != MouseButton.Left) return;
        if (IsReadOnly)
        {
            SelectOrBand(ToDiagram(_dragFrom));
            return;
        }
        if (_owner!.Placing is not null)
        {
            PlaceGhost(position, again: Keyboard.Modifiers is ModifierKeys.Shift or ModifierKeys.Control);
            return;
        }
        if (_owner.IsPlacingText)
        {
            Begin(DragKind.Text);
            return;
        }

        var point = ToDiagram(_dragFrom);
        if (IsOnWidthHandle(point)) Begin(DragKind.Width);
        else if (EndHandleAt(point) is { } end)
        {
            _end = (end.Wire.Id, end.IsFrom);
            _wireFrom = end.IsFrom ? end.Wire.To : end.Wire.From;
            Begin(DragKind.End);
        }
        else if (TerminalAt(point) is { } terminal)
        {
            _wireFrom = terminal;
            Begin(DragKind.Wire);
        }
        else SelectOrBand(point);
    }

    private void SelectOrBand(Point point)
    {
        var toggle = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        if (ItemAt(point) is { } id)
        {
            var selected = _owner!.Selection.Ids.Contains(id);
            if (toggle) _owner!.Select(selected ? _owner.Selection.Ids.Where(i => i != id) : _owner.Selection.Ids.Append(id));
            else
            {
                if (!selected) _owner!.Select(id);
                if (IsReadOnly) return;
                if (State.FindDevice(id) is not null || State.Texts.Exists(t => t.Id == id)) Begin(DragKind.Move);
                else if (State.Wires.Find(w => w.Id == id) is { } wire)
                {
                    _part = (id, PartAt(wire, point));
                    Begin(DragKind.Part);
                }
            }
        }
        else
        {
            _bandBase = toggle ? [.. _owner!.Selection.Ids] : [];
            _owner!.Select(_bandBase);
            Begin(DragKind.Band);
        }
    }

    private void Begin(DragKind kind)
    {
        _drag = kind;
        CaptureMouse();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_owner is not null && (_drag != DragKind.None || _editor is not { IsMouseOver: true })) Drag(e.GetPosition(this));
    }

    internal void Drag(Point position)
    {
        switch (_drag)
        {
            case DragKind.Pan:
                if (!_hasPanned && _dragButton == MouseButton.Right && (position - _dragFrom).Length < 5) return;
                _hasPanned = true;
                Cursor = Cursors.SizeAll;
                _offset = _offsetFrom + (position - _dragFrom);
                _isFitted = false;
                InvalidateVisual();
                return;
            case DragKind.Move:
                PreviewMove((position - _dragFrom) / Zoom);
                return;
            case DragKind.Part:
                PreviewPart(_part.Wire, _part.Part, (position - _dragFrom) / Zoom);
                return;
            case DragKind.Width:
                PreviewWidth((position.X - _dragFrom.X) / Zoom);
                return;
            case DragKind.Text:
                _dragTo = position;
                InvalidateVisual();
                return;
            case DragKind.Band:
                _dragTo = position;
                var band = new Rect(ToDiagram(_dragFrom), ToDiagram(position));
                _owner!.Select(_bandBase
                    .Concat(State.Devices.Where(d => band.Contains(d.Bounds)).Select(d => d.Id))
                    .Concat(State.Texts.Where(t => band.Contains(t.Bounds)).Select(t => t.Id))
                    .Concat(State.Wires.Where(w => _routes.TryGetValue(w.Id, out var r) && r.All(band.Contains)).Select(w => w.Id)));
                return;
        }

        _dragTo = position;
        if (_drag == DragKind.None && _owner!.Placing is { } placing)
        {
            Cursor = IsPanReady ? Cursors.Hand : Cursors.Cross;
            ShowGhost(placing, position);
            return;
        }
        if (_drag == DragKind.None && _owner!.IsPlacingText)
        {
            Cursor = IsPanReady ? Cursors.Hand : Cursors.IBeam;
            return;
        }
        var isPanReady = _drag == DragKind.None && IsPanReady;
        var hover = isPanReady ? null : TerminalAt(ToDiagram(position));
        if (_drag is DragKind.Wire or DragKind.End) InvalidateVisual();
        if (_drag == DragKind.None)
        {
            var point = ToDiagram(position);
            var wire = !isPanReady && hover is null && DeviceAt(point) is null && TextAt(point) is null ? WireAt(point) : null;
            Cursor = isPanReady ? Cursors.Hand : IsReadOnly ? null : EndHandleAt(point) is not null ? Cursors.SizeAll : IsOnWidthHandle(point) ? Cursors.SizeWE : hover is not null ? Cursors.Cross : wire is null ? null : IsHorizontal(_routes[wire.Id], PartAt(wire, point)) ? Cursors.SizeNS : Cursors.SizeWE;
        }
        if (hover == _hover) return;
        _hover = hover;
        if (_drag != DragKind.None) Cursor = hover is null ? null : Cursors.Cross;
        _owner!.SetStatus(hover is { } h ? Describe(h) : null);
        InvalidateVisual();
    }

    private static bool IsHorizontal(Point[] route, int part) => Math.Abs(route[part + 1].X - route[part].X) > Math.Abs(route[part + 1].Y - route[part].Y);

    private double Sideways(string wire, int part, Vector delta) =>
        IsHorizontal(WireRouter.RoutesOf(_owner!.Document.State)[wire], part) ? delta.Y : delta.X;

    internal void PreviewPart(string wire, int part, Vector delta)
    {
        var state = _owner!.Document.State;
        if (_owner.Document.WithPartMoved(wire, part, Sideways(wire, part, delta)) is not { } next)
        {
            _owner.SetStatus(UiTexts.Get("This part of the wire is too short to move. Drag a longer one."));
            return;
        }
        if (next.Wires.SequenceEqual(State.Wires)) return;
        _preview = next;
        // The other wires make way once the drag ends.
        _routes = WireRouter.Route(next, WireRouter.RoutesOf(state).Where(r => r.Key != wire).ToDictionary());
        InvalidateVisual();
    }

    private string Describe(TerminalRef end)
    {
        if (_drag == DragKind.Wire && _wireFrom is { } from && end != from && _owner!.Document.WhyNotConnect(from, end) is { } reason) return reason;
        if (_drag == DragKind.End && WhyNotMoveEnd(end) is { } other) return other;
        var terminal = State.FindTerminal(end)!;
        var parts = new[] { State.NameOf(end), terminal.Label == terminal.Id ? "" : terminal.Label, terminal.Description };
        return string.Join("  ·  ", parts.Where(p => !string.IsNullOrEmpty(p)));
    }

    internal void PreviewMove(Vector delta)
    {
        if (_owner is null) return;
        var next = _owner.Document.Moved(_owner.Selection.Ids, delta);
        if (next.Devices.SequenceEqual(State.Devices) && next.Texts.SequenceEqual(State.Texts)) return;
        _preview = next;
        // Only the moved devices' wires follow during the drag; all are routed again once it ends.
        var fixedWires = next.Wires.Where(w => !_owner.Selection.Ids.Any(w.Touches));
        _routes = WireRouter.Route(next, fixedWires.Where(w => _routes.ContainsKey(w.Id)).ToDictionary(w => w.Id, w => _routes[w.Id]));
        InvalidateVisual();
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        if (_owner is null || _drag == DragKind.None || e.ChangedButton != _dragButton) return;
        e.Handled = true;
        if (Release(e.GetPosition(this)) is { } menu) OpenMenu(menu, e.GetPosition(this));
    }

    /// <summary>Ends a drag and applies it. Returns the menu to open after a click with the right button.</summary>
    internal ContextMenu? Release(Point position)
    {
        var (kind, from) = (_drag, _wireFrom);
        var delta = (position - _dragFrom) / Zoom;
        CancelDrag();
        if (kind == DragKind.Pan)
        {
            Cursor = IsPanReady ? Cursors.Hand : null;
            if (_dragButton != MouseButton.Right || _hasPanned) return null;
            if (_owner is { Placing: null, IsPlacingText: false }) return MenuAt(position);
            _owner!.StopPlacing();
            return null;
        }
        var target = TerminalAt(ToDiagram(position));
        if (kind == DragKind.Text)
        {
            _owner!.StopPlacing();
            NewText(ToDiagram(_dragFrom), ToDiagram(position));
        }
        else if (kind == DragKind.Width && _owner!.Selection.Text is { } text)
        {
            if (Math.Abs(delta.X) * Zoom >= 2) _owner.Document.UpdateText(text.Id, t => t with { Width = DraggedWidth(t, delta.X) });
        }
        else if (kind == DragKind.Move) _owner!.Document.MoveDevices(_owner.Selection.Ids, delta);
        else if (kind == DragKind.Part) _owner!.Document.MoveWirePart(_part.Wire, _part.Part, Sideways(_part.Wire, _part.Part, delta));
        else if (kind == DragKind.End && target is { } end) MoveEnd(end);
        else if (kind == DragKind.Wire && from is { } a && target is { } b && a != b) TryConnect(a, b);
        return null;
    }

    internal void TryConnect(TerminalRef from, TerminalRef to)
    {
        if (_owner!.Document.WhyNotConnect(from, to) is { } reason) _owner.SetStatus(reason);
        else _owner.Select(_owner.Document.Connect(from, to).Id);
    }

    internal void StopDrag()
    {
        if (_drag != DragKind.None) CancelDrag();
    }

    /// <summary>Ends a drag without applying it.</summary>
    private void CancelDrag()
    {
        var moved = _preview is not null;
        _drag = DragKind.None;
        _wireFrom = null;
        _preview = null;
        if (IsMouseCaptured) ReleaseMouseCapture();
        if (moved) _routes = WireRouter.RoutesOf(State);
        InvalidateVisual();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (_drag != DragKind.None) CancelDrag();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_ghostAt is not null) ShowGhost(_ghost);
        if (_hover is null) return;
        _hover = null;
        _owner?.SetStatus(null);
        InvalidateVisual();
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        e.Handled = true;
        if (_drag is DragKind.Pan or DragKind.Move or DragKind.Band or DragKind.Part or DragKind.End or DragKind.Width or DragKind.Text) return;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) ZoomAt(e.GetPosition(this), Math.Pow(1.1, e.Delta / 120.0));
        else
        {
            _offset += Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? new Vector(e.Delta / 2.0, 0) : new Vector(0, e.Delta / 2.0);
            _isFitted = false;
            InvalidateVisual();
        }
    }

    protected override void OnDragOver(DragEventArgs e)
    {
        base.OnDragOver(e);
        var definition = _owner is null || IsReadOnly ? null : e.Data.GetData(typeof(DeviceDefinition)) as DeviceDefinition;
        e.Effects = definition is null ? DragDropEffects.None : DragDropEffects.Copy;
        if (definition is not null) ShowGhost(definition, e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnDragLeave(DragEventArgs e)
    {
        base.OnDragLeave(e);
        ShowGhost(null);
    }

    protected override void OnDrop(DragEventArgs e)
    {
        base.OnDrop(e);
        if (_owner is null || IsReadOnly || e.Data.GetData(typeof(DeviceDefinition)) is not DeviceDefinition definition) return;
        ShowGhost(definition);
        PlaceGhost(e.GetPosition(this), again: false);
        Focus();
        e.Handled = true;
    }

    // ---- Keyboard. Undo, redo, delete and select all arrive as commands. ----

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        // Keys typed in a text on the drawing pass here too.
        if (e.Handled || _owner is null || _editor is { IsKeyboardFocusWithin: true }) return;
        var step = _owner.Document.GridSize;
        Vector? nudge = e.Key switch
        {
            Key.Left => new(-step, 0), Key.Right => new(step, 0), Key.Up => new(0, -step), Key.Down => new(0, step), _ => null,
        };
        if (PlacingKey(e.Key)) { }
        else if (e.Key == Key.Escape && _drag != DragKind.None) CancelDrag();
        else if (e.Key == Key.Escape && _owner.IsPlacingText) _owner.StopPlacing();
        else if (e.Key == Key.T && !IsReadOnly && Keyboard.Modifiers == ModifierKeys.None && _drag == DragKind.None) _owner.StartPlacingText();
        else if (e.Key is Key.F2 or Key.Enter && !IsReadOnly && _drag == DragKind.None && SelectedText is { } text) EditText(text);
        else if (e.Key == Key.Enter && _drag == DragKind.None && _owner.Selection is { Count: 1 } only && _owner.Activate(only.Ids.Single())) { }
        else if (e.Key == Key.Escape && _owner.PanMode)
        {
            _owner.SetCurrentValue(UiWiringDiagram.PanModeProperty, false);
            Cursor = null;
        }
        else if (e.Key == Key.Space)
        {
            if (_drag == DragKind.None) Cursor = Cursors.Hand;
        }
        else if (_drag == DragKind.None && (e.Key == Key.Apps || (e.Key == Key.System && e.SystemKey == Key.F10 && Keyboard.Modifiers == ModifierKeys.Shift))) OpenMenuFromKeyboard();
        else if (e.Key == Key.R && !IsReadOnly && Keyboard.Modifiers is ModifierKeys.None or ModifierKeys.Shift && _drag == DragKind.None && _owner.Selection.Count > 0)
            _owner.RotateSelection(Keyboard.Modifiers == ModifierKeys.Shift ? -90 : 90);
        else if (nudge is { } delta && !IsReadOnly && _drag == DragKind.None && _owner.Selection.Count > 0) _owner.Document.MoveDevices(_owner.Selection.Ids, delta);
        else return;
        e.Handled = true;
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (e.Key == Key.Space && _drag == DragKind.None && !IsPanReady) Cursor = null;
    }

    // ---- Drawing ----

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        ForgetDrawings();
        InvalidateVisual();
    }

    /// <summary>True on a printed page: no grid, no desk and no editing marks.</summary>
    internal bool IsPrint { get; private init; }

    /// <summary>A surface that shows a diagram at the scale of its sheet, for printing.</summary>
    internal static WiringDiagramSurface ForPrint(UiWiringDiagram owner)
    {
        const double zoom = DiagramSheet.MillimetersPerUnit / PaperSize.MillimetersPerInch * 96;
        var surface = new WiringDiagramSurface { IsPrint = true, _fitWhenSized = false, Owner = owner };
        var area = surface.State.Sheet?.Page ?? surface.DrawnArea();
        if (area.IsEmpty) area = new Rect(0, 0, 400, 400);
        owner.Zoom = zoom;
        surface._offset = new Vector(-area.X * zoom, -area.Y * zoom);
        (surface.Width, surface.Height) = (area.Width * zoom, area.Height * zoom);
        return surface;
    }

    private Rect DrawnArea()
    {
        var area = Rect.Empty;
        // Tags of symbols stand to their left.
        foreach (var device in State.Devices) area.Union(Rect.Inflate(device.Bounds, 30, 20));
        foreach (var text in State.Texts) area.Union(Rect.Inflate(text.Bounds, 10, 10));
        foreach (var point in _routes.Values.SelectMany(r => r)) area.Union(point);
        return area;
    }

    internal void ForgetContent()
    {
        _content = null;
        InvalidateVisual();
    }

    internal void ForgetDrawings()
    {
        _drawings.Clear();
        _wireBrushes.Clear();
        _texts.Clear();
        _content = null;
    }

    protected override void OnRender(DrawingContext context)
    {
        var view = new Rect(RenderSize);
        context.DrawRectangle(Background ?? Brushes.Transparent, null, view);
        if (_owner is null) return;
        PlaceEditor();
        if (State.Sheet is { } sheet) DrawPage(context, sheet, view);
        if (!IsPrint) DrawGrid(context, view);

        context.PushTransform(new MatrixTransform(Zoom, 0, 0, Zoom, _offset.X, _offset.Y));
        var state = State;
        PrepareTexts();
        if (state.Sheet is { } zoned && _owner.Zones is { } zones) DrawZones(context, zoned, zones);
        // Every step of a move is a new state, so keeping its drawing would only cost time.
        if (_preview is null) context.DrawDrawing(Content(state));
        else DrawContent(context, state);
        // Above the drawing, so that no device hides a notice such as CONFIDENTIAL. The editing marks below stay clear of it.
        // Not kept with the drawing: that would lock the logo to this thread, and another window may show the same logo.
        if (state is { Sheet: { } page, Watermark: { } watermark }) DrawWatermark(context, page, watermark);

        DrawEndHandles(context);
        if (_drag is DragKind.Wire or DragKind.End && _wireFrom is { } from)
            DrawLine(context, WireRouter.Preview(state, from, ToDiagram(_dragTo)), new Pen(SelectionBrush, 2) { DashStyle = DashStyles.Dash });
        foreach (var end in new[] { _hover, _wireFrom })
            if (end is { } e && state.FindDevice(e.DeviceId) is { } device && device.Definition.FindTerminal(e.TerminalId) is { } terminal)
                context.DrawEllipse(SelectionFill, new Pen(SelectionBrush, 1.5), device.PositionOf(terminal), 7, 7);
        DrawGhost(context);
        context.Pop();

        if (_drag is DragKind.Band or DragKind.Text) context.DrawRectangle(SelectionFill, new Pen(SelectionBrush, 1), new Rect(_dragFrom, _dragTo));
    }

    // In diagram units, so that panning, zooming and pointing at things can show it again as it is.
    private DrawingGroup Content(DiagramState state)
    {
        if (_content is not null && ReferenceEquals(_contentOf.Item1, state) && ReferenceEquals(_contentOf.Item2, _routes)
            && _contentSelection.AsSpan().SequenceEqual(_owner!.Selection.Ids.ToArray())) return _content;
        var content = new DrawingGroup();
        using (var context = content.Open()) DrawContent(context, state);
        (_contentOf, _contentSelection) = ((state, _routes), [.. _owner!.Selection.Ids]);
        return _content = content;
    }

    private void PrepareTexts()
    {
        var font = System.Windows.Documents.TextElement.GetFontFamily(this);
        if (!Equals(font, _textFont)) ForgetDrawings();
        _textFont = font;
        // Numbers and tags that were edited away would otherwise stay for good.
        if (_texts.Count > 5000) _texts.Clear();
    }

    private void DrawContent(DrawingContext context, DiagramState state)
    {
        if (state.Sheet is not null) DrawLegend(context, LegendLayout.Of(state));
        var selected = _owner!.Selection.Ids;
        DrawWires(context, state, selected);
        DrawDevices(context, state, selected);
        DrawWireLabels(context, state);
        DrawTexts(context, state, selected);
    }

    private void DrawWires(DrawingContext context, DiagramState state, IReadOnlySet<string> selected)
    {
        foreach (var wire in state.Wires) DrawWire(context, wire, selected.Contains(wire.Id));
    }

    private void DrawTexts(DrawingContext context, DiagramState state, IReadOnlySet<string> selected)
    {
        foreach (var text in state.Texts) DrawText(context, text, selected.Contains(text.Id));
    }

    // Above every line, so that numbers stay readable at crossings.
    private void DrawWireLabels(DrawingContext context, DiagramState state)
    {
        foreach (var wire in state.Wires) DrawWireLabel(context, wire);
    }

    private void DrawDevices(DrawingContext context, DiagramState state, IReadOnlySet<string> selected)
    {
        // The first pipe on a component colors the pipe inside it, such as that of a tee.
        var pipes = new Dictionary<string, DiagramWire>();
        var used = new HashSet<TerminalRef>();
        foreach (var pipe in state.Wires.Where(w => w.IsPipe))
            foreach (var end in new[] { pipe.From, pipe.To })
            {
                pipes.TryAdd(end.DeviceId, pipe);
                used.Add(end);
            }
        foreach (var device in state.Devices)
        {
            if (device.Definition.SymbolPipe is { } inner) DrawInnerPipe(context, device, inner, pipes.GetValueOrDefault(device.Id));
            DrawDevice(context, device, selected.Contains(device.Id));
            if (IsPrint) continue;
            foreach (var port in device.Definition.Terminals.Where(t => t.Signal == SignalType.Pipe && !used.Contains(new(device.Id, t.Id))))
                context.DrawEllipse(Background, new Pen(MutedBrush, 1), device.PositionOf(port), 2.5, 2.5);
        }
    }

    /// <summary>The drawing in parts, for a file that keeps them apart.</summary>
    internal IReadOnlyList<DrawnLayer> MakeLayers()
    {
        PrepareTexts();
        var state = State;
        var none = new HashSet<string>();
        DrawnLayer Layer(string name, Action<DrawingContext> draw, bool isScaled = true)
        {
            var drawing = new DrawingGroup();
            using (var context = drawing.Open())
            {
                if (isScaled) context.PushTransform(new MatrixTransform(Zoom, 0, 0, Zoom, _offset.X, _offset.Y));
                draw(context);
                if (isScaled) context.Pop();
            }
            return new(name, drawing);
        }
        List<DrawnLayer> layers = [];
        if (state.Sheet is { } sheet)
        {
            layers.Add(Layer("Frame", context => DrawPage(context, sheet, default), isScaled: false));
            if (_owner!.Zones is { } zones) layers.Add(Layer("Zones", context => DrawZones(context, sheet, zones)));
            layers.Add(Layer("Legend", context => DrawLegend(context, LegendLayout.Of(state))));
        }
        layers.Add(Layer("Wires", context => DrawWires(context, state, none)));
        layers.Add(Layer("Devices", context => DrawDevices(context, state, none)));
        layers.Add(Layer("Numbers", context => DrawWireLabels(context, state)));
        layers.Add(Layer("Texts", context => DrawTexts(context, state, none)));
        if (state is { Sheet: { } page, Watermark: { } watermark }) layers.Add(Layer("Watermark", context => DrawWatermark(context, page, watermark)));
        return layers;
    }

    // In view coordinates, so that the lines stay visible when zoomed out.
    private void DrawPage(DrawingContext context, DiagramSheet sheet, Rect view)
    {
        if (!IsPrint)
        {
            context.DrawRectangle(DeskBrush, null, view);
            context.DrawRectangle(Background, new Pen(PageEdgeBrush, 1.5), new Rect(ToView(sheet.Page.TopLeft), ToView(sheet.Page.BottomRight)));
        }
        context.DrawRectangle(null, new Pen(MarginBrush, 1), new Rect(ToView(sheet.Frame.TopLeft), ToView(sheet.Frame.BottomRight)));
    }

    // Between the edge of the page and the margin line.
    private void DrawZones(DrawingContext context, DiagramSheet sheet, SheetZones zones)
    {
        var (page, frame, pen) = (sheet.Page, sheet.Frame, new Pen(MarginBrush, 1));
        void Label(string text, double x, double y)
        {
            var label = Text(text, 11, MutedBrush);
            context.DrawText(label, new Point(x - label.Width / 2, y - label.Height / 2));
        }
        for (var n = 0; n < zones.Columns; n++)
        {
            var x = frame.X + frame.Width * n / zones.Columns;
            if (n > 0) context.DrawLine(pen, new Point(x, frame.Y - 10), new Point(x, frame.Y));
            Label((n + 1).ToString(CultureInfo.InvariantCulture), x + frame.Width / zones.Columns / 2, (page.Y + frame.Y) / 2);
        }
        for (var n = 0; n < zones.Rows; n++)
        {
            var y = frame.Y + frame.Height * n / zones.Rows;
            if (n > 0) context.DrawLine(pen, new Point(frame.X - 10, y), new Point(frame.X, y));
            Label(zones.RowLabel(n), (page.X + frame.X) / 2, y + frame.Height / zones.Rows / 2);
        }
    }

    private void DrawWatermark(DrawingContext context, DiagramSheet sheet, DiagramWatermark watermark)
    {
        var (text, logo) = watermark.PlaceOn(sheet);
        context.PushClip(new RectangleGeometry(sheet.Page));
        // The text over the logo.
        if (logo is { } l) DrawMark(l, watermark.Logo!.Opacity, area => context.DrawImage(watermark.Logo.Image.Bitmap, area));
        if (text is { } t)
        {
            var brush = watermark.Text!.Color is { } color ? new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)) : TextBrush;
            var formatted = watermark.Text.Format(brush);
            DrawMark(t, watermark.Text.Opacity, area =>
            {
                context.PushTransform(new MatrixTransform(area.Width / formatted.Width, 0, 0, area.Height / formatted.Height, area.X, area.Y));
                context.DrawText(formatted, new Point());
                context.Pop();
            });
        }
        context.Pop();

        void DrawMark(DiagramWatermark.Placement place, double opacity, Action<Rect> draw)
        {
            context.PushOpacity(opacity);
            context.PushTransform(new RotateTransform(-place.Angle, place.Center.X, place.Center.Y));
            draw(new Rect(place.Center - (Vector)place.Size / 2, place.Size));
            context.Pop();
            context.Pop();
        }
    }

    // ---- Legend. Behind the devices, so that it never hides one. ----

    private void DrawLegend(DrawingContext context, LegendLayout legend)
    {
        if (legend.Box.IsEmpty) return;
        context.DrawRectangle(Background, new Pen(PageEdgeBrush, 1), legend.Box);
        foreach (var item in legend.Items)
        {
            var area = item.Area;
            void Write(string text, double x, double width, Brush? brush, bool bold = false)
            {
                var line = LegendLayout.Text(text, width, brush, bold);
                context.DrawText(line, new Point(area.X + x, area.Y + (area.Height - line.Height) / 2));
            }
            switch (item.Kind)
            {
                case LegendItemKind.Heading:
                    Write(item.Text, 0, area.Width, TextBrush, bold: true);
                    context.DrawLine(new Pen(MarginBrush, 1), area.BottomLeft, area.BottomRight);
                    break;
                case LegendItemKind.Note:
                    Write(item.Text, 0, area.Width, MutedBrush);
                    break;
                case LegendItemKind.Detail:
                    Write(item.Text, 0, LegendLayout.NameWidth - 4, MutedBrush);
                    Write(item.Value, LegendLayout.NameWidth, area.Width - LegendLayout.NameWidth, TextBrush);
                    break;
                case LegendItemKind.Symbol:
                    DrawLegendSymbol(context, item.Definition!, new Rect(area.X, area.Y + (area.Height - 20) / 2, LegendLayout.IconWidth - 8, 20));
                    Write(item.Text, LegendLayout.IconWidth, area.Width - LegendLayout.IconWidth, TextBrush);
                    break;
                case LegendItemKind.WireColor:
                    var y = area.Y + area.Height / 2;
                    DrawWireLine(context, [new(area.X, y), new(area.X + 13, y)], item.Value, 2.5);
                    Write(item.Value, 16, LegendLayout.IconWidth - 16, TextBrush);
                    Write(item.Text, LegendLayout.IconWidth, area.Width - LegendLayout.IconWidth, MutedBrush);
                    break;
            }
        }
    }

    private void DrawLegendSymbol(DrawingContext context, DeviceDefinition definition, Rect cell)
    {
        var center = cell.TopLeft + new Vector(cell.Width, cell.Height) / 2;
        if (definition.DrawingFor(State.SymbolStyle) is not { } symbol)
        {
            // A controller's outline would be unreadable this small, so every boxed device gets the same small box.
            context.DrawRoundedRectangle(DeviceFill, new Pen(DeviceStroke, 1), new Rect(center.X - 15, center.Y - 8, 30, 16), 2, 2);
            var prefix = Text(definition.TagPrefix, 8.5, TextBrush);
            context.DrawText(prefix, new Point(center.X - prefix.Width / 2, center.Y - prefix.Height / 2));
            return;
        }
        // Of a picture, only the device itself: its leads would be a blur. Piping equipment is told apart by the lines inside it.
        var isPicture = symbol.Body is not null && definition.Terminals.All(t => t.Signal != SignalType.Pipe);
        var path = Geometry.Parse(isPicture ? symbol.Body + symbol.Accent : symbol.Path + " " + definition.SymbolPipe);
        var bounds = path.Bounds;
        var scale = Math.Min(1, Math.Min(cell.Width / Math.Max(1, bounds.Width), cell.Height / Math.Max(1, bounds.Height)));
        var middle = bounds.TopLeft + new Vector(bounds.Width, bounds.Height) / 2;
        context.PushTransform(new MatrixTransform(scale, 0, 0, scale, center.X - middle.X * scale, center.Y - middle.Y * scale));
        FillSymbol(context, symbol);
        context.DrawGeometry(null, new Pen(DeviceStroke, (isPicture ? 0.6 : 1) / scale), path);
        // The text of a picture is the device's name, which stands next to it.
        if (symbol.Text is { } caption && !isPicture)
        {
            var text = Text(caption, 11, TextBrush);
            context.DrawText(text, (symbol.TextPosition ?? new Point(definition.Size.Width / 2, definition.Size.Height / 2)) - new Vector(text.Width, text.Height) / 2);
        }
        context.Pop();
    }

    private void DrawGrid(DrawingContext context, Rect view)
    {
        var step = _owner!.Document.GridSize * Zoom;
        while (step < 8) step *= 5;
        var tile = new DrawingBrush(new GeometryDrawing(GridBrush, null, new RectangleGeometry(new Rect(0, 0, 1.2, 1.2))))
        {
            TileMode = TileMode.Tile, Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top,
            ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(_offset.X % step - 0.6, _offset.Y % step - 0.6, step, step),
            ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, step, step),
        };
        context.DrawRectangle(tile, null, view);
    }

    private Brush WireBrush(string code)
    {
        if (_wireBrushes.TryGetValue(code, out var brush)) return brush;
        return _wireBrushes[code] = TryFindResource("Ui.Brush.Wire." + code) as Brush ?? TextBrush ?? Brushes.Gray;
    }

    private void DrawWire(DrawingContext context, DiagramWire wire, bool selected)
    {
        if (!_routes.TryGetValue(wire.Id, out var route)) return;
        if (selected)
        {
            // The fill alone is faint on black, so there it gets bright edges.
            if (TryFindResource("Ui.IsHighContrast") is true)
            {
                DrawLine(context, route, new Pen(SelectionBrush, 12));
                DrawLine(context, route, new Pen(Background, 9));
            }
            DrawLine(context, route, new Pen(SelectionFill, 9));
        }
        if (State.FindTerminal(wire.From)?.Signal == SignalType.ExpansionBus)
        {
            DrawLine(context, route, new Pen(MutedBrush, 6));
            return;
        }
        if (wire.IsPipe)
        {
            DrawLine(context, route, new Pen(WireBrush(State.ColorOf(wire)), PipeWidth));
            DrawFlow(context, route, WireBrush(State.ColorOf(wire)));
            return;
        }
        // Thicker for power wiring, but never so thick that neighbours touch.
        var width = Math.Clamp(1.2 + (wire.Size?.Area ?? 1) * 0.2, 1.4, 4);
        DrawWireLine(context, route, State.ColorOf(wire), width);
    }

    private const double PipeWidth = 3;

    // Near the end of the longest part, so that it stays clear of the label in the middle.
    private static void DrawFlow(DrawingContext context, Point[] route, Brush brush)
    {
        var (a, b) = Enumerable.Range(1, route.Length - 1).Select(i => (route[i - 1], route[i])).MaxBy(s => (s.Item2 - s.Item1).Length);
        var along = b - a;
        var length = along.Length;
        if (length < 16) return;
        along.Normalize();
        var tip = b - along * Math.Max(3, Math.Min(length * 0.12, 20));
        var (back, side) = (tip - along * 11, new Vector(-along.Y, along.X) * 5.5);
        var head = new StreamGeometry();
        using (var g = head.Open())
        {
            g.BeginFigure(tip, true, true);
            g.PolyLineTo([back + side, back - side], true, false);
        }
        head.Freeze();
        context.DrawGeometry(brush, null, head);
    }

    private void DrawInnerPipe(DrawingContext context, DiagramDevice device, string path, DiagramWire? pipe)
    {
        var corner = DiagramDevice.Turn(default, device.Definition.Size, device.Rotation);
        context.PushTransform(new MatrixTransform(new RotateTransform(device.Rotation).Value * new TranslateTransform(device.Position.X + corner.X, device.Position.Y + corner.Y).Value));
        context.DrawGeometry(null, new Pen(pipe is null ? DeviceStroke : WireBrush(State.ColorOf(pipe)), PipeWidth), Geometry.Parse(path));
        context.Pop();
    }

    private void DrawWireLine(DrawingContext context, Point[] route, string color, double width)
    {
        if (WireColors.StripeOf(color) is var (ground, stripe))
        {
            DrawLine(context, route, new Pen(WireBrush(ground), width));
            DrawLine(context, route, new Pen(WireBrush(stripe), width) { DashStyle = new DashStyle([3, 3], 0), DashCap = PenLineCap.Flat });
        }
        else DrawLine(context, route, new Pen(WireBrush(color), width));
    }

    private static void DrawLine(DrawingContext context, Point[] points, Pen pen)
    {
        pen.LineJoin = PenLineJoin.Round;
        var line = new StreamGeometry();
        using (var g = line.Open())
        {
            g.BeginFigure(points[0], false, false);
            g.PolyLineTo(points[1..], true, false);
        }
        line.Freeze();
        context.DrawGeometry(null, pen, line);
    }

    private void DrawWireLabel(DrawingContext context, DiagramWire wire)
    {
        if ((wire.Number == "" && !wire.IsPipe) || !_routes.TryGetValue(wire.Id, out var route)) return;
        // The color code is spelled out: themes shift the colors to stay visible.
        var text = Text(wire.IsPipe ? "" : $"{wire.Number} {State.ColorOf(wire)}", 8.5, TextBrush);
        var (a, b) = Enumerable.Range(1, route.Length - 1).Select(i => (route[i - 1], route[i])).MaxBy(s => (s.Item2 - s.Item1).Length);
        var length = (b - a).Length;
        var vertical = a.X == b.X;
        if (wire.Service is { } service)
        {
            // As much as there is room for beside the arrow. The number comes first and goes last.
            var name = service == PipeService.Unspecified ? null : PipeServices.Of(service).Name;
            text = new[] { new[] { wire.Number, name, wire.PipeSize }, [wire.Number, wire.PipeSize], [wire.Number] }
                .Select(parts => string.Join("  ", parts.Where(p => !string.IsNullOrEmpty(p)))).Where(t => t != "")
                .Select(t => Text(t, 8.5, TextBrush)).FirstOrDefault(t => t.Width + 46 < length);
            if (text is null) return;
        }
        else if (length < text.Width + 6) return;
        var middle = a + (b - a) / 2;
        if (vertical) context.PushTransform(new RotateTransform(-90, middle.X, middle.Y));
        // A program for CAD drawings has no white boxes, so there the text stands beside the line.
        if (HasLabelsBeside) middle -= new Vector(0, text.Height / 2 + 2);
        var box = new Rect(middle.X - text.Width / 2 - 2, middle.Y - text.Height / 2, text.Width + 4, text.Height);
        context.DrawRectangle(Background, null, box);
        context.DrawText(text, new Point(box.X + 2, box.Y));
        if (vertical) context.Pop();
    }

    private void DrawDevice(DrawingContext context, DiagramDevice device, bool selected)
    {
        var definition = device.Definition;
        var size = device.Size;
        var symbol = definition.DrawingFor(State.SymbolStyle);
        if (!_drawings.TryGetValue((definition, State.SymbolStyle, device.Rotation), out var drawing))
        {
            var group = new DrawingGroup();
            using (var g = group.Open()) DrawDefinition(g, device with { Position = default }, symbol);
            _drawings[(definition, State.SymbolStyle, device.Rotation)] = drawing = group;
        }
        context.PushTransform(new TranslateTransform(device.Position.X, device.Position.Y));
        context.DrawDrawing(drawing);
        if (selected)
            context.DrawRoundedRectangle(SelectionFill, new Pen(SelectionBrush, 1.5), Rect.Inflate(new Rect(size), 4, 4), 5, 5);
        if (symbol is null)
        {
            var name = Text($"{device.Tag}   {definition.Name}", 13, TextBrush, FontWeights.SemiBold);
            // Along the long side: between two rows of terminals there is no room across.
            if (device.Rotation is 90 or 270) context.PushTransform(new RotateTransform(-90, size.Width / 2, size.Height / 2));
            context.DrawText(name, new Point((size.Width - name.Width) / 2, (size.Height - name.Height) / 2));
            if (device.Rotation is 90 or 270) context.Pop();
        }
        else
        {
            if (device.Tag == "" && _owner!.DeviceNote is null)
            {
                context.Pop();
                return;
            }
            var tag = Text(device.Tag, 11, TextBrush, FontWeights.SemiBold);
            // Beside the symbol, or above it when wires leave on that side.
            var origin = definition.Terminals.Any(t => device.SideOf(t) == TerminalSide.Left)
                ? new Point(0, -tag.Height - 2) : new Point(-tag.Width - 5, (size.Height - tag.Height) / 2);
            context.DrawRectangle(Background, null, new Rect(origin, new Size(tag.Width, tag.Height)));
            context.DrawText(tag, origin);
            if (_owner!.DeviceNote?.Invoke(device) is { Length: > 0 } note)
            {
                var text = Text(note, 8.5, MutedBrush);
                // Right-aligned under a tag beside the symbol, or after a tag above it.
                var at = origin.X < 0 ? new Point(-text.Width - 5, origin.Y + tag.Height) : new Point(origin.X + tag.Width + 5, origin.Y + 3);
                context.DrawRectangle(Background, null, new Rect(at, new Size(text.Width, text.Height)));
                context.DrawText(text, at);
            }
        }
        context.Pop();
    }

    private void DrawDefinition(DrawingContext context, DiagramDevice device, SymbolDrawing? symbol)
    {
        // The device is at the origin here. Its lines turn with it; texts stay upright.
        var definition = device.Definition;
        var pen = new Pen(DeviceStroke, 1.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        if (symbol is null)
        {
            DrawBox(context, device);
            return;
        }
        var corner = DiagramDevice.Turn(default, definition.Size, device.Rotation);
        context.PushTransform(new MatrixTransform(new RotateTransform(device.Rotation).Value * new TranslateTransform(corner.X, corner.Y).Value));
        FillSymbol(context, symbol);
        context.DrawGeometry(null, pen, Geometry.Parse(symbol.Path));
        context.Pop();
        if (symbol.Text is { } caption)
        {
            var text = Text(caption, 11, TextBrush);
            var center = DiagramDevice.Turn(symbol.TextPosition ?? new Point(definition.Size.Width / 2, definition.Size.Height / 2), definition.Size, device.Rotation);
            context.DrawText(text, center - new Vector(text.Width / 2, text.Height / 2));
        }
        foreach (var terminal in definition.Terminals.Where(t => t.Signal != SignalType.Pipe))
        {
            var at = device.PositionOf(terminal);
            context.DrawEllipse(Background, new Pen(DeviceStroke, 1), at, 2, 2);
            var label = Text(terminal.Label, 7.5, MutedBrush);
            context.DrawText(label, device.SideOf(terminal) switch
            {
                TerminalSide.Top => new Point(at.X + 3.5, at.Y + 1),
                TerminalSide.Bottom => new Point(at.X + 3.5, at.Y - label.Height - 1),
                TerminalSide.Left => new Point(at.X + 3, at.Y - label.Height - 1),
                _ => new Point(at.X - label.Width - 3, at.Y - label.Height - 1),
            });
        }
    }

    private void FillSymbol(DrawingContext context, SymbolDrawing symbol)
    {
        if (symbol.Body is { } body) context.DrawGeometry(DeviceFill, null, Filled(body));
        if (symbol.Accent is not { } accent) return;
        context.DrawGeometry(Background, null, Filled(accent)); // hides lines of the body
        context.PushOpacity(0.45);
        context.DrawGeometry(MutedBrush, null, Filled(accent));
        context.Pop();

        // Areas may overlap; the default rule would leave holes there.
        static Geometry Filled(string path)
        {
            var geometry = PathGeometry.CreateFromGeometry(Geometry.Parse(path));
            geometry.FillRule = FillRule.Nonzero;
            return geometry;
        }
    }

    private void DrawBox(DrawingContext context, DiagramDevice device)
    {
        var (definition, size) = (device.Definition, device.Size);
        context.DrawRoundedRectangle(DeviceFill, new Pen(DeviceStroke, 1.5), new Rect(size), 4, 4);
        foreach (var terminal in definition.Terminals)
        {
            var (at, side) = (device.PositionOf(terminal), device.SideOf(terminal));
            if (terminal.Signal == SignalType.ExpansionBus)
            {
                context.DrawRectangle(MutedBrush, null, side is TerminalSide.Left or TerminalSide.Right
                    ? new Rect(at.X - (side == TerminalSide.Left ? 0 : 6), at.Y - 15, 6, 30) : new Rect(at.X - 15, at.Y - (side == TerminalSide.Top ? 0 : 6), 30, 6));
                continue;
            }
            // Cell with the terminal number at the edge, the function behind it. On top and bottom the text is turned.
            var isNumber = terminal.Id.All(char.IsAsciiDigit);
            var number = Text(isNumber ? terminal.Id : "", 8.5, TextBrush);
            var label = Text(terminal.Label, 8.5, MutedBrush);
            var upright = side is TerminalSide.Left or TerminalSide.Right;
            var sign = side is TerminalSide.Top or TerminalSide.Left ? 1 : -1;
            var cell = upright
                ? new Rect(new Point(at.X, at.Y - 9), new Point(at.X + sign * 18, at.Y + 9))
                : new Rect(new Point(at.X - 9, at.Y), new Point(at.X + 9, at.Y + sign * 18));
            context.DrawRectangle(Background, new Pen(DeviceStroke, 0.75), cell);
            context.DrawText(number, new Point(cell.X + (cell.Width - number.Width) / 2, cell.Y + (cell.Height - number.Height) / 2));
            if (upright)
            {
                context.DrawText(label, new Point(sign > 0 ? cell.Right + 4 : cell.Left - 4 - label.Width, at.Y - label.Height / 2));
                continue;
            }
            var center = new Point(at.X, sign > 0 ? cell.Bottom + 4 + label.Width / 2 : cell.Top - 4 - label.Width / 2);
            context.PushTransform(new RotateTransform(-90, center.X, center.Y));
            context.DrawText(label, new Point(center.X - label.Width / 2, center.Y - label.Height / 2));
            context.Pop();
        }

        foreach (var group in definition.Terminals
            .Where(t => t.Side is TerminalSide.Top or TerminalSide.Bottom && t.Group != t.Label && t.Signal != SignalType.ExpansionBus)
            .GroupBy(t => (t.Side, t.Group)).Where(g => g.Count() > 1))
        {
            var side = DiagramDevice.Turn(group.Key.Side, device.Rotation);
            var along = side is TerminalSide.Top or TerminalSide.Bottom;
            double Along(TerminalDefinition t) => along ? device.PositionOf(t).X : device.PositionOf(t).Y;
            double from = group.Min(Along) - 9, to = group.Max(Along) + 9;
            var top = side is TerminalSide.Top;
            var caption = Text(group.Key.Group, 8.5, TextBrush);
            if (!along)
            {
                var left = side == TerminalSide.Left;
                var x = left ? 56.0 : size.Width - 56;
                context.DrawLine(new Pen(GridBrush, 1), new Point(x, from), new Point(x, to));
                var center = new Point(left ? x + 1 + caption.Height / 2 : x - 1 - caption.Height / 2, (from + to) / 2);
                context.PushTransform(new RotateTransform(-90, center.X, center.Y));
                context.DrawText(caption, center - new Vector(caption.Width / 2, caption.Height / 2));
                context.Pop();
                continue;
            }
            var y = top ? 56.0 : size.Height - 56;
            context.DrawLine(new Pen(GridBrush, 1), new Point(from, y), new Point(to, y));
            context.DrawText(caption, new Point((from + to - caption.Width) / 2, top ? y + 1 : y - caption.Height - 1));
        }
    }

    // Shared: the text it returns must not be changed.
    private FormattedText Text(string text, double size, Brush? brush, FontWeight? weight = null)
    {
        var key = (text, size, brush, weight ?? FontWeights.Normal);
        if (!_texts.TryGetValue(key, out var made)) _texts[key] = made = MakeText(text, size, brush, weight);
        return made;
    }

    private FormattedText MakeText(string text, double size, Brush? brush, FontWeight? weight) =>
        new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(System.Windows.Documents.TextElement.GetFontFamily(this), FontStyles.Normal, weight ?? FontWeights.Normal, FontStretches.Normal),
            size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
}
