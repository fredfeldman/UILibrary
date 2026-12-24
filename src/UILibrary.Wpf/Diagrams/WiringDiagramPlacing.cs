using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace UILibrary.Wpf.Diagrams;

// A device that hangs on the pointer until a click puts it down.
public partial class WiringDiagramSurface
{
    private DeviceDefinition? _ghost; // what is shown at the pointer: the device being placed, or one dragged in
    private Point? _ghostAt; // null while the pointer is elsewhere
    private int _ghostTurn;

    internal DiagramDevice? Ghost => _ghost is { } definition && _ghostAt is { } at ? GhostAt(definition, at) : null;

    private DiagramDevice GhostAt(DeviceDefinition definition, Point center)
    {
        var device = new DiagramDevice("", definition, default, "") { Rotation = _ghostTurn };
        return device with { Position = _owner!.Document.Snap(center - (Vector)device.Size / 2) };
    }

    internal void ShowGhost(DeviceDefinition? definition, Point? view = null)
    {
        if (definition is null || definition != _ghost) _ghostTurn = 0;
        _ghost = definition;
        _ghostAt = definition is not null && view is { } v ? ToDiagram(v) : null;
        if (definition is null) Cursor = null;
        InvalidateVisual();
    }

    private void TurnGhost(int degrees)
    {
        _ghostTurn = (_ghostTurn + degrees + 360) % 360;
        InvalidateVisual();
    }

    internal void PlaceGhost(Point view, bool again)
    {
        if (_owner is null || _ghost is not { } definition) return;
        var place = GhostAt(definition, ToDiagram(view));
        _owner.AddDevice(definition, place.Position, place.Rotation);
        if (again) _owner.ShowPlacingHelp();
        else
        {
            _owner.StopPlacing();
            ShowGhost(null); // also after a drop, which places without that mode
        }
    }

    /// <summary>True when the key was for the device at the pointer.</summary>
    private bool PlacingKey(Key key)
    {
        if (_owner!.Placing is null || _drag != DragKind.None) return false;
        if (key == Key.Escape) _owner.StopPlacing();
        else if (key == Key.R) TurnGhost(Keyboard.Modifiers == ModifierKeys.Shift ? -90 : 90);
        else return false;
        return true;
    }

    private void DrawGhost(DrawingContext context)
    {
        if (Ghost is not { } device) return;
        context.PushOpacity(0.75);
        DrawDevice(context, device, true);
        context.Pop();
    }
}
