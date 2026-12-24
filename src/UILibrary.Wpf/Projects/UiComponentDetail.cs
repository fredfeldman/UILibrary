using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Diagrams;

namespace UILibrary.Wpf.Projects;

/// <summary>Shows the detail drawing of a component. A click on the other end of a wire goes there.</summary>
public sealed class UiComponentDetail : UiZoomSurface
{
    private DetailDrawing? _drawing;

    public event EventHandler<Placement>? TargetClicked;

    internal DetailDrawing? Drawing => _drawing;

    // The first page, as wide as there is room for.
    protected override Size? FitSize => _drawing is null ? null : new Size(_drawing.PageSize.Width, 0);

    public void Show(ProjectIndex index, Component component, bool fit)
    {
        _drawing = new DetailDrawing(index, component);
        if (fit) Fit();
        InvalidateVisual();
    }

    private double TopOf(int page) => page * (_drawing!.PageSize.Height + Gap);

    private Placement? TargetAt(Point at) => _drawing is null ? null : Enumerable.Range(0, _drawing.PageCount)
        .SelectMany(p => _drawing.Targets(p).Where(t => t.Area.Contains(new Point(at.X, at.Y - TopOf(p))))).Select(t => t.Target).FirstOrDefault();

    protected override Cursor? CursorAt(Point at) => TargetAt(at) is null ? null : Cursors.Hand;
    protected override void Click(Point at) { if (TargetAt(at) is { } target) TargetClicked?.Invoke(this, target); }

    protected override void DrawContent(DrawingContext context, DrawingPalette palette)
    {
        for (var page = 0; page < (_drawing?.PageCount ?? 0); page++)
        {
            context.PushTransform(new TranslateTransform(0, TopOf(page)));
            _drawing!.Draw(context, palette, page);
            context.Pop();
        }
    }
}
