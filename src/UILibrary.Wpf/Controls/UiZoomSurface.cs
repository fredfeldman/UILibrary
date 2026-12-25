using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace UILibrary.Wpf.Controls;

/// <summary>A drawing that can be zoomed with Ctrl+wheel and panned by dragging, with any mouse button.</summary>
public abstract class UiZoomSurface : FrameworkElement
{
    /// <summary>Space around the drawing, and between its pages.</summary>
    protected const double Gap = 24;
    private Point? _grip;
    private Vector _offset, _offsetFrom;
    private double _zoom = 1;
    private Size _zoomSize; // the size that the zoom belongs to
    private bool _hasMoved, _fits = true, _isDragging;

    static UiZoomSurface()
    {
        FocusableProperty.OverrideMetadata(typeof(UiZoomSurface), new FrameworkPropertyMetadata(true));
        ClipToBoundsProperty.OverrideMetadata(typeof(UiZoomSurface), new FrameworkPropertyMetadata(true));
    }

    protected UiZoomSurface() => DrawingPalette.RepaintWithTheme(this);

    public double Zoom => _zoom;

    /// <summary>What <see cref="Fit"/> shows. Without a height only the width counts.</summary>
    protected abstract Size? FitSize { get; }
    /// <summary>The largest zoom that <see cref="Fit"/> gives, so that a small drawing does not fill the screen.</summary>
    protected virtual double LargestFit => 4;
    /// <summary>Draws in the units of the drawing; the surface zooms and moves it.</summary>
    protected abstract void DrawContent(DrawingContext context, DrawingPalette palette);
    /// <summary>A click with the left button, in the units of the drawing.</summary>
    protected virtual void Click(Point at) { }
    protected virtual Cursor? CursorAt(Point at) => null;
    /// <summary>True when a drag with the left button from here moves something, instead of the view.</summary>
    protected virtual bool Grab(Point at) => false;
    /// <summary>The drag that <see cref="Grab"/> began, in the units of the drawing.</summary>
    protected virtual void Drag(Point from, Point at) { }
    /// <param name="isKept">False when the drag was broken off.</param>
    protected virtual void EndDrag(bool isKept) { }

    internal Point ToContent(Point view) => new((view.X - _offset.X) / _zoom, (view.Y - _offset.Y) / _zoom);
    internal Point ToView(Point content) => new(content.X * _zoom + _offset.X, content.Y * _zoom + _offset.Y);

    public void Fit()
    {
        _fits = true;
        if (FitSize is not { } size || ActualWidth < 60 || ActualHeight < 60) return;
        _zoomSize = RenderSize;
        _zoom = Math.Clamp(FitZoom(RenderSize, size), 0.1, LargestFit);
        _offset = size.Height > 0 ? new Vector((ActualWidth - size.Width * _zoom) / 2, (ActualHeight - size.Height * _zoom) / 2) : new Vector(Gap, Gap);
        InvalidateVisual();
    }

    private static double FitZoom(Size view, Size size)
    {
        var wide = (view.Width - 2 * Gap) / size.Width;
        return size.Height > 0 ? Math.Min(wide, (view.Height - 2 * Gap) / size.Height) : wide;
    }

    // Zoomed or panned by the user: what is in the middle stays there, and as much of the drawing stays in view.
    private void ScaleToSize()
    {
        // Squeezed to nothing for a moment: the zoom still belongs to the size before.
        if (ActualWidth < 60 || ActualHeight < 60) return;
        var from = _zoomSize;
        _zoomSize = RenderSize;
        if (from.Width < 60 || from.Height < 60 || FitSize is not { } size) return;
        var middle = ToContent(new Point(from.Width / 2, from.Height / 2));
        _zoom = Math.Clamp(_zoom * FitZoom(RenderSize, size) / FitZoom(from, size), 0.1, 4);
        _offset = new Vector(ActualWidth / 2 - middle.X * _zoom, ActualHeight / 2 - middle.Y * _zoom);
        InvalidateVisual();
    }

    public void ZoomBy(double factor) => ZoomAt(new Point(ActualWidth / 2, ActualHeight / 2), factor);

    private void ZoomAt(Point at, double factor)
    {
        var next = Math.Clamp(_zoom * factor, 0.1, 4);
        _offset = (Vector)at - ((Vector)at - _offset) * (next / _zoom);
        (_zoom, _fits) = (next, false);
        InvalidateVisual();
    }

    /// <summary>Whether the user has left the zoom and the place of the drawing to <see cref="Fit"/>.</summary>
    private protected bool IsFitted => _fits;

    /// <summary>Fits a drawing that changed, unless the user zoomed or panned it.</summary>
    private protected void FitAgain()
    {
        if (_fits) Fit();
        else InvalidateVisual();
    }

    /// <summary>Moves the view, in pixels.</summary>
    private protected void MoveBy(Vector by)
    {
        if (by.Length < 0.01) return;
        (_offset, _fits) = (_offset + by, false);
        InvalidateVisual();
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        if (_fits) Fit();
        else ScaleToSize();
    }

    protected override void OnRender(DrawingContext context)
    {
        context.DrawRectangle(TryFindResource("Ui.Brush.Window") as Brush ?? Brushes.Gray, null, new Rect(RenderSize));
        context.PushTransform(new MatrixTransform(_zoom, 0, 0, _zoom, _offset.X, _offset.Y));
        DrawContent(context, DrawingPalette.Of(this));
        context.Pop();
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (_grip is not null) return;
        e.Handled = true;
        Press(e.ChangedButton, e.GetPosition(this));
        CaptureMouse();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Move(e.GetPosition(this));
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        if (_grip is null) return;
        e.Handled = true;
        Release(e.ChangedButton, e.GetPosition(this));
        ReleaseMouseCapture();
    }

    internal void Press(MouseButton button, Point at)
    {
        (_grip, _offsetFrom, _hasMoved) = (at, _offset, false);
        _isDragging = button == MouseButton.Left && Grab(ToContent(at));
    }

    internal void Move(Point at)
    {
        if (_grip is not { } grip)
        {
            Cursor = CursorAt(ToContent(at));
            return;
        }
        // A hand is never quite still.
        if (!_hasMoved && (at - grip).Length < 5) return;
        _hasMoved = true;
        if (_isDragging) Drag(ToContent(grip), ToContent(at));
        else
        {
            _fits = false;
            _offset = _offsetFrom + (at - grip);
            Cursor = Cursors.SizeAll;
        }
        InvalidateVisual();
    }

    internal void Release(MouseButton button, Point at)
    {
        var (isClick, isDrag) = (!_hasMoved && button == MouseButton.Left, _isDragging);
        (_grip, _isDragging, Cursor) = (null, false, null);
        if (isDrag) EndDrag(!isClick);
        if (isClick) Click(ToContent(at));
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (_grip is null) return;
        var isDrag = _isDragging;
        (_grip, _isDragging, Cursor) = (null, false, null);
        if (isDrag) EndDrag(false);
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        e.Handled = true;
        if (_grip is not null) return;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) ZoomAt(e.GetPosition(this), Math.Pow(1.1, e.Delta / 120.0));
        else
        {
            _offset += Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? new Vector(e.Delta / 2.0, 0) : new Vector(0, e.Delta / 2.0);
            _fits = false;
            InvalidateVisual();
        }
    }
}
