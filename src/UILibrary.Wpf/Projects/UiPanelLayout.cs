using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Projects;

/// <summary>Shows the mounting plate, always as a whole. Drag to move; arrow keys, Delete, Ctrl+Z and Ctrl+Y work while it has focus.</summary>
public sealed class UiPanelLayout : FrameworkElement
{
    private const double Edge = 28;
    private PanelLayout? _layout;
    private Func<string, LayoutLabel?> _labelOf = key => new(key, "");
    private string? _selected;
    private LayoutItem? _item;
    private Fixture? _fixture;
    private Point _grip;

    static UiPanelLayout()
    {
        FocusableProperty.OverrideMetadata(typeof(UiPanelLayout), new FrameworkPropertyMetadata(true));
        ClipToBoundsProperty.OverrideMetadata(typeof(UiPanelLayout), new FrameworkPropertyMetadata(true));
    }

    public UiPanelLayout() => DrawingPalette.RepaintWithTheme(this);

    /// <summary>What is shown and edited. It can be used without a project.</summary>
    public PanelLayout? Layout
    {
        get => _layout;
        set
        {
            // Weak, because the layout can outlive this.
            if (_layout is not null) WeakEventManager<PanelLayout, EventArgs>.RemoveHandler(_layout, nameof(PanelLayout.Changed), OnLayoutChanged);
            if (value is not null) WeakEventManager<PanelLayout, EventArgs>.AddHandler(value, nameof(PanelLayout.Changed), OnLayoutChanged);
            (_layout, _selected, _item, _fixture) = (value, null, null, null);
            InvalidateVisual();
        }
    }

    /// <summary>What an item says, by its key. For a project: <c>key => project.Index.LabelOf(key)</c>. An item without a label is not drawn.</summary>
    public Func<string, LayoutLabel?> LabelOf { get => _labelOf; set { _labelOf = value; InvalidateVisual(); } }

    private void OnLayoutChanged(object? sender, EventArgs e) => InvalidateVisual();

    /// <summary>The key of an item, or the id of a rail or duct.</summary>
    public string? Selected
    {
        get => _selected;
        set
        {
            if (value == _selected) return;
            _selected = value;
            InvalidateVisual();
            SelectedChanged?.Invoke(this, EventArgs.Empty);
        }
    }
    public event EventHandler? SelectedChanged;

    private LayoutState State => _layout!.State;
    private double Zoom => Math.Max(0.01, Math.Min((ActualWidth - 2 * Edge) / State.PlateWidth, (ActualHeight - 2 * Edge) / State.PlateHeight));
    private Point Origin => new((ActualWidth - State.PlateWidth * Zoom) / 2, (ActualHeight - State.PlateHeight * Zoom) / 2);
    private Point ToPlate(Point p) => new((p.X - Origin.X) / Zoom, (p.Y - Origin.Y) / Zoom);

    protected override void OnRender(DrawingContext context)
    {
        context.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        if (_layout is null || ActualWidth < 2 * Edge || ActualHeight < 2 * Edge) return;
        context.PushTransform(new TranslateTransform(Origin.X, Origin.Y));
        PanelLayoutDrawing.Draw(context, State, _labelOf, DrawingPalette.Of(this), Zoom, _selected, _item, _fixture);
        context.Pop();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        if (_layout is null) return;
        var at = ToPlate(e.GetPosition(this));
        _item = State.Items.FindLast(i => i.Bounds.Contains(at));
        _fixture = _item is null ? State.Fixtures.FindLast(f => f.Bounds.Contains(at)) : null;
        Selected = _item?.Key ?? _fixture?.Id;
        if (_item is not null) _grip = (Point)(at - new Point(_item.X, _item.Y));
        else if (_fixture is not null) _grip = (Point)(at - new Point(_fixture.X, _fixture.Y));
        else return;
        CaptureMouse();
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!IsMouseCaptured) return;
        var at = ToPlate(e.GetPosition(this)) - (Vector)_grip;
        if (_item is not null)
        {
            var spot = PanelLayout.Snap(State, _item, at);
            _item = _item with { X = spot.X, Y = spot.Y };
        }
        else if (_fixture is not null) _fixture = Moved(_fixture, at);
        InvalidateVisual();
    }

    private Fixture Moved(Fixture f, Point at) => f with
    {
        X = Math.Clamp(Math.Round(at.X / PanelLayout.Grid) * PanelLayout.Grid, 0, Math.Max(0, State.PlateWidth - f.Width)),
        Y = Math.Clamp(Math.Round(at.Y / PanelLayout.Grid) * PanelLayout.Grid, 0, Math.Max(0, State.PlateHeight - f.Height)),
    };

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!IsMouseCaptured) return;
        var (item, fixture) = (_item, _fixture);
        ReleaseMouseCapture(); // forgets both
        if (item is not null) _layout!.Update(item.Key, i => i with { X = item.X, Y = item.Y });
        else if (fixture is not null) MoveFixture(fixture);
    }

    // A rail takes along what is mounted on it.
    private void MoveFixture(Fixture moved)
    {
        var from = State.Fixtures.Find(f => f.Id == moved.Id)!;
        var delta = new Vector(moved.X - from.X, moved.Y - from.Y);
        bool IsOn(LayoutItem i) => from.Kind == FixtureKind.Rail && i.OnRail && Math.Abs(i.Y + i.Height / 2 - from.Y - from.Height / 2) < 1
            && i.X < from.Bounds.Right && i.X + i.Width > from.X;
        _layout!.Commit(State with
        {
            Fixtures = State.Fixtures.Replace(from, moved), Items = State.Items.ConvertAll(i => IsOn(i) ? i with { X = i.X + delta.X, Y = i.Y + delta.Y } : i),
        });
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        (_item, _fixture) = (null, null);
        InvalidateVisual();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_layout is not { } layout) return;
        var control = Keyboard.Modifiers == ModifierKeys.Control;
        Vector? step = e.Key switch { Key.Left => new(-5, 0), Key.Right => new(5, 0), Key.Up => new(0, -5), Key.Down => new(0, 5), _ => null };
        if (e.Key == Key.Escape && IsMouseCaptured) ReleaseMouseCapture();
        else if (control && e.Key == Key.Z) layout.Undo();
        else if (control && e.Key == Key.Y) layout.Redo();
        else if (e.Key == Key.Delete && _selected is { } id)
        {
            Selected = null;
            layout.Remove(id);
        }
        else if (step is { } by && _selected is not null)
        {
            if (State.Find(_selected) is { } item) layout.Update(item.Key, i => i with { X = i.X + by.X, Y = i.Y + by.Y });
            else if (State.Fixtures.Find(f => f.Id == _selected) is { } fixture) MoveFixture(Moved(fixture, new Point(fixture.X, fixture.Y) + by));
        }
        else return;
        e.Handled = true;
    }
}
