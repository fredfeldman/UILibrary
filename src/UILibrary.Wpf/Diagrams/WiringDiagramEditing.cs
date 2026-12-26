using System.Windows;
using System.Windows.Media;

namespace UILibrary.Wpf.Diagrams;

// Moving the end of a wire, putting a device into a wire, opening an item, and showing a place.
public partial class WiringDiagramSurface
{
    private const double EndHandle = 15; // from the terminal: on it, a drag begins a new wire

    /// <summary>Wire numbers beside the line instead of on it.</summary>
    internal bool HasLabelsBeside { get; set; }

    private bool IsReadOnly => _owner is { IsReadOnly: true };
    internal bool IsSized => ActualWidth >= 1 && ActualHeight >= 1;

    // ---- The view ----

    internal bool IsInView(Rect area) => new Rect(ToDiagram(new Point()), ToDiagram(new Point(ActualWidth, ActualHeight))).IntersectsWith(area);

    /// <summary>Moves the view to devices, wires and texts, unless they are in it and large enough to read.</summary>
    internal void ShowItems(IReadOnlySet<string> ids)
    {
        if (_owner is null) return;
        var area = Rect.Empty;
        foreach (var device in State.Devices.Where(d => ids.Contains(d.Id))) area.Union(device.Bounds);
        foreach (var text in State.Texts.Where(t => ids.Contains(t.Id))) area.Union(text.Bounds);
        foreach (var point in _routes.Where(r => ids.Contains(r.Key)).SelectMany(r => r.Value)) area.Union(point);
        if (area.IsEmpty) return;
        area.Inflate(30, 30);
        // Never out, except to get all of it into view.
        var zoom = Math.Min(Math.Max(Zoom, 0.8), FitZoom(RenderSize, area));
        if (new Rect(RenderSize).Contains(new Rect(ToView(area.TopLeft), ToView(area.BottomRight))) && (Zoom >= 0.5 || zoom <= Zoom)) return;
        CancelDrag();
        _owner.SetCurrentValue(UiWiringDiagram.ZoomProperty, zoom);
        _zoomSize = RenderSize;
        _isFitted = false;
        _offset = new Vector(ActualWidth / 2 - (area.X + area.Width / 2) * Zoom, ActualHeight / 2 - (area.Y + area.Height / 2) * Zoom);
        InvalidateVisual();
    }

    // ---- Opening an item ----

    /// <summary>For a double-click. False when there is nothing to open, so that it counts as a click.</summary>
    internal bool Activate(Point point)
    {
        if (!IsReadOnly && TextAt(point) is { } text && TerminalAt(point) is null)
        {
            EditText(text);
            return true;
        }
        if (ItemAt(point) is not { } id) return false;
        _owner!.Select(id);
        return _owner.Activate(id);
    }

    // ---- Moving the end of a wire ----

    private DiagramWire? WireWithHandles => _owner is null || IsReadOnly || _drag is DragKind.Part or DragKind.End ? null
        : _owner.Selection.Wire is { } wire && _routes.ContainsKey(wire.Id) ? wire : null;

    private static Point EndHandleOf(Point[] route, bool isFrom)
    {
        var points = isFrom ? route : [.. route.Reverse()];
        var left = Math.Min(EndHandle, Enumerable.Range(1, points.Length - 1).Sum(i => (points[i] - points[i - 1]).Length) * 0.35);
        for (var i = 1; i < points.Length; i++)
        {
            var part = points[i] - points[i - 1];
            if (part.Length >= left && part.Length > 0) return points[i - 1] + part * (left / part.Length);
            left -= part.Length;
        }
        return points[^1];
    }

    internal (DiagramWire Wire, bool IsFrom)? EndHandleAt(Point point)
    {
        if (WireWithHandles is not { } wire) return null;
        var route = _routes[wire.Id];
        foreach (var isFrom in new[] { true, false })
        {
            var distance = (EndHandleOf(route, isFrom) - point).Length;
            if (distance <= Math.Max(5, 6 / Zoom) && distance < ((isFrom ? route[0] : route[^1]) - point).Length) return (wire, isFrom);
        }
        return null;
    }

    private string? WhyNotMoveEnd(TerminalRef to)
    {
        if (State.Wires.Find(w => w.Id == _end.Wire) is not { } wire || to == (_end.IsFrom ? wire.From : wire.To)) return null;
        return _owner!.Document.WhyNotReconnect(wire.Id, _end.IsFrom ? to : wire.From, _end.IsFrom ? wire.To : to);
    }

    private void MoveEnd(TerminalRef to)
    {
        if (WhyNotMoveEnd(to) is { } reason)
        {
            _owner!.SetStatus(reason);
            return;
        }
        if (State.Wires.Find(w => w.Id == _end.Wire) is { } wire) _owner!.Document.Reconnect(wire.Id, _end.IsFrom ? to : wire.From, _end.IsFrom ? wire.To : to);
    }

    private void DrawEndHandles(DrawingContext context)
    {
        if (IsPrint || WireWithHandles is not { } wire) return;
        foreach (var isFrom in new[] { true, false })
            context.DrawEllipse(Background, new Pen(SelectionBrush, 1.5), EndHandleOf(_routes[wire.Id], isFrom), 4, 4);
    }

    // ---- Putting a device into a wire ----

    /// <summary>A wire that a new device goes into, and the terminals for its two halves.</summary>
    internal readonly record struct Insertion(string WireId, string From, string To);

    /// <summary>
    /// Whether a symbol lies on a wire with two terminals that face each other, such as those of a fuse. It is then moved a little, so that they are on the wire.
    /// A device drawn as a box never goes into a wire: its terminals have nothing to do with each other.
    /// </summary>
    internal (DiagramDevice Device, Insertion? Into) InsertionFor(DiagramDevice device)
    {
        if (device.Definition.DrawingFor(State.SymbolStyle) is null) return (device, null);
        var terminals = device.Definition.Terminals.Where(t => t.Signal != SignalType.ExpansionBus).Select(t => (Terminal: t, At: device.PositionOf(t), Side: device.SideOf(t))).ToList();
        var best = (Shift: 11.0, Place: device, Into: (Insertion?)null);
        foreach (var isUpright in new[] { true, false })
        {
            var (near, far) = isUpright ? (TerminalSide.Top, TerminalSide.Bottom) : (TerminalSide.Left, TerminalSide.Right);
            double Across(Point p) => isUpright ? p.X : p.Y;
            double Along(Point p) => isUpright ? p.Y : p.X;
            var pairs = (from a in terminals from b in terminals where a.Side == near && b.Side == far && Math.Abs(Across(a.At) - Across(b.At)) < 0.5 && Along(a.At) < Along(b.At) select (A: a, B: b)).ToList();
            if (pairs.Count == 0) continue;
            foreach (var wire in State.Wires)
            {
                if (!_routes.TryGetValue(wire.Id, out var route) || State.FindTerminal(wire.From)?.Signal == SignalType.ExpansionBus) continue;
                for (var i = 1; i < route.Length; i++)
                {
                    var (p, q) = (route[i - 1], route[i]);
                    if (Math.Abs(Across(p) - Across(q)) > 0.5) continue;
                    foreach (var (a, b) in pairs)
                    {
                        var shift = Across(p) - Across(a.At);
                        if (Math.Abs(shift) >= best.Shift || Math.Min(Along(p), Along(q)) > Along(a.At) || Math.Max(Along(p), Along(q)) < Along(b.At)) continue;
                        if (wire.IsPipe != (a.Terminal.Signal == SignalType.Pipe) || wire.IsPipe != (b.Terminal.Signal == SignalType.Pipe)) continue;
                        var (from, to) = Along(p) < Along(q) ? (a.Terminal, b.Terminal) : (b.Terminal, a.Terminal);
                        // A check valve the wrong way round does not go in.
                        if (from.Flow == PortFlow.Out || to.Flow == PortFlow.In) continue;
                        best = (Math.Abs(shift), device with { Position = device.Position + (isUpright ? new Vector(shift, 0) : new(0, shift)) }, new Insertion(wire.Id, from.Id, to.Id));
                    }
                }
            }
        }
        return (best.Place, best.Into);
    }
}
