using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Projects;

/// <summary>Shows the mounting plate, always as a whole. Drag to move, and drag an end of the selected rail or duct to resize it. While it has focus, the arrow keys move, Shift with an
/// arrow key resizes a rail or duct, R turns a duct, and Delete, Ctrl+Z and Ctrl+Y work.</summary>
public sealed class UiPanelLayout : FrameworkElement
{
    private const double Edge = 28;
    private PanelLayout? _layout;
    private Func<string, LayoutLabel?> _labelOf = key => new(key, "");
    private string? _selected;
    private LayoutItem? _item;
    private Fixture? _fixture;
    private Point _grip;
    private bool? _end; // the end of the fixture that is dragged: true for the left or top one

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
            (_layout, _selected) = (value, null);
            Forget();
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
        if (SelectedFixture is { } selected)
            foreach (var end in Ends(_fixture ?? selected))
                context.DrawRectangle(DrawingPalette.Of(this).Plate, new Pen(DrawingPalette.Of(this).Accent, 1.5), new Rect(end.X * Zoom - 4, end.Y * Zoom - 4, 8, 8));
        context.Pop();
    }

    private Fixture? SelectedFixture => _layout is null || _selected is null ? null : State.Fixtures.Find(f => f.Id == _selected);

    private static Point[] Ends(Fixture f) => f.IsVertical
        ? [new(f.X + f.Width / 2, f.Y), new(f.X + f.Width / 2, f.Bounds.Bottom)]
        : [new(f.X, f.Y + f.Height / 2), new(f.Bounds.Right, f.Y + f.Height / 2)];

    // True for the left or top end of the selected rail or duct, false for the other one.
    private bool? EndAt(Point at) => SelectedFixture is not { } fixture ? null
        : Array.FindIndex(Ends(fixture), p => Math.Abs(p.X - at.X) * Zoom <= 7 && Math.Abs(p.Y - at.Y) * Zoom <= 7) switch { 0 => true, 1 => false, _ => null };

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        if (Press(e.GetPosition(this))) e.Handled = CaptureMouse();
    }

    /// <summary>Selects what is at a place and gets ready to drag it. False when there is nothing.</summary>
    internal bool Press(Point position)
    {
        if (_layout is null) return false;
        var at = ToPlate(position);
        _end = EndAt(at);
        if (_end is not null)
        {
            _fixture = SelectedFixture;
            return true;
        }
        _item = State.Items.FindLast(i => i.Bounds.Contains(at) && _labelOf(i.Key) is not null); // what is not drawn cannot be moved
        _fixture = _item is null ? State.Fixtures.FindLast(f => f.Bounds.Contains(at)) : null;
        Selected = _item?.Key ?? _fixture?.Id;
        if (_item is not null) _grip = (Point)(at - new Point(_item.X, _item.Y));
        else if (_fixture is not null) _grip = (Point)(at - new Point(_fixture.X, _fixture.Y));
        else return false;
        return true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (IsMouseCaptured) Drag(e.GetPosition(this));
        else Cursor = _layout is null || EndAt(ToPlate(e.GetPosition(this))) is null ? null : SelectedFixture!.IsVertical ? Cursors.SizeNS : Cursors.SizeWE;
    }

    internal void Drag(Point position)
    {
        if (_end is { } end)
        {
            if (SelectedFixture is not { } fixture) return;
            var to = ToPlate(position);
            _fixture = PanelLayout.Resized(State, fixture, end, fixture.IsVertical ? to.Y : to.X);
            InvalidateVisual();
            return;
        }
        var at = ToPlate(position) - (Vector)_grip;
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
        if (IsMouseCaptured) Release();
    }

    internal void Release()
    {
        var (item, fixture, isEnd) = (_item, _fixture, _end is not null);
        ReleaseMouseCapture();
        Forget();
        if (item is not null) _layout!.Update(item.Key, i => i with { X = item.X, Y = item.Y });
        else if (fixture is not null && isEnd) Change(fixture);
        else if (fixture is not null) MoveFixture(fixture);
    }

    private void Forget() => (_item, _fixture, _end) = (null, null, null);

    // What is on a rail stays where it is when the rail gets another length.
    private void Change(Fixture fixture)
    {
        if (State.Fixtures.Find(f => f.Id == fixture.Id) is { } old) _layout!.Commit(State with { Fixtures = State.Fixtures.Replace(old, fixture) });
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
        Forget();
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
        else if (e.Key == Key.R && Keyboard.Modifiers == ModifierKeys.None && SelectedFixture is { Kind: FixtureKind.Duct } duct) layout.Turn(duct.Id);
        else if (step is { } longer && Keyboard.Modifiers == ModifierKeys.Shift && SelectedFixture is { } sized)
        {
            var by5 = sized.IsVertical ? longer.Y : longer.X;
            if (by5 != 0) layout.Resize(sized.Id, false, (sized.IsVertical ? sized.Bounds.Bottom : sized.Bounds.Right) + by5);
        }
        else if (e.Key == Key.Delete && _selected is { } id)
        {
            Selected = null;
            layout.Remove(id);
        }
        else if (step is { } by && _selected is not null)
        {
            if (State.Find(_selected) is { } item) layout.Update(item.Key, i => i with { X = i.X + by.X, Y = i.Y + by.Y });
            else if (State.Fixtures.Find(f => f.Id == _selected) is { } fixture)
            {
                // Only in the direction of the key: across it, a rail may well be off the grid.
                var moved = Moved(fixture, new Point(fixture.X, fixture.Y) + by);
                MoveFixture(by.X != 0 ? moved with { Y = fixture.Y } : moved with { X = fixture.X });
            }
        }
        else return;
        e.Handled = true;
    }
}
