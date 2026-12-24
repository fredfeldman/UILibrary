using System.Collections.Specialized;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace UILibrary.Wpf.Controls;

/// <summary>Tiles in columns that fill the width, for a first page with numbers, charts and ways on. The user can put them in another order.</summary>
public class UiTileBoard : ItemsControl
{
    private readonly List<UiTile> _order = [];
    private UiTile? _pressed, _dragged, _over;
    private Point _pressedAt;
    private List<UiTile>? _before;

    static UiTileBoard()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiTileBoard), new FrameworkPropertyMetadata(typeof(UiTileBoard)));
        FocusableProperty.OverrideMetadata(typeof(UiTileBoard), new FrameworkPropertyMetadata(false));
    }

    public UiTileBoard() => ItemContainerGenerator.StatusChanged += (_, _) =>
    {
        if (ItemContainerGenerator.Status == GeneratorStatus.ContainersGenerated) Collect();
    };

    public static readonly DependencyProperty TileWidthProperty = Size(nameof(TileWidth), 180);
    public static readonly DependencyProperty TileHeightProperty = Size(nameof(TileHeight), 120);
    public static readonly DependencyProperty GapProperty = Size(nameof(Gap), 12);
    public static readonly DependencyProperty AllowMoveProperty = DependencyProperty.Register(
        nameof(AllowMove), typeof(bool), typeof(UiTileBoard), new PropertyMetadata(false));

    private static DependencyProperty Size(string name, double value) => DependencyProperty.Register(name, typeof(double), typeof(UiTileBoard),
        new PropertyMetadata(value, (d, _) => ((UiTileBoard)d).Arrange()), v => (double)v is >= 0 and < double.PositiveInfinity);

    /// <summary>Least width of a tile of one column. The columns grow to fill the board.</summary>
    public double TileWidth { get => (double)GetValue(TileWidthProperty); set => SetValue(TileWidthProperty, value); }
    /// <summary>Height of a tile of one row.</summary>
    public double TileHeight { get => (double)GetValue(TileHeightProperty); set => SetValue(TileHeightProperty, value); }
    public double Gap { get => (double)GetValue(GapProperty); set => SetValue(GapProperty, value); }
    /// <summary>Lets the user drag tiles, and move the one with the focus with Alt and an arrow key.</summary>
    public bool AllowMove { get => (bool)GetValue(AllowMoveProperty); set => SetValue(AllowMoveProperty, value); }

    /// <summary>Raised after the user moved a tile. Save the layout here.</summary>
    public event EventHandler? LayoutChanged;

    /// <summary>The tiles as they are on the board.</summary>
    public IReadOnlyList<UiTile> Tiles => _order;

    /// <summary>The order of the tiles that have a <see cref="UiTile.TileId"/>, as text for the settings of the app.</summary>
    public string SaveLayout()
    {
        Collect();
        return JsonSerializer.Serialize(_order.Select(t => t.TileId).OfType<string>());
    }

    /// <summary>Puts the tiles in a saved order. Those that it does not have come after the others, and an id without a tile is skipped.</summary>
    /// <exception cref="InvalidDataException">The text is not a layout. The tiles stay where they are.</exception>
    public void LoadLayout(string layout)
    {
        string?[]? ids;
        try { ids = JsonSerializer.Deserialize<string?[]>(layout); }
        catch (JsonException e) { throw new InvalidDataException("This is not a layout of tiles.", e); }
        if (ids is null) throw new InvalidDataException("This is not a layout of tiles.");
        Collect();
        int Place(UiTile tile) => tile.TileId is { } id && Array.IndexOf(ids, id) is >= 0 and var at ? at : int.MaxValue;
        Set([.. _order.OrderBy(Place)]);
    }

    /// <summary>Puts a tile at another place among the <see cref="Tiles"/>.</summary>
    public void Move(UiTile tile, int index)
    {
        Collect();
        var order = _order.ToList();
        if (!order.Remove(tile)) return;
        order.Insert(Math.Clamp(index, 0, order.Count), tile);
        Set(order);
    }

    protected override bool IsItemItsOwnContainerOverride(object item) => item is UiTile;
    protected override DependencyObject GetContainerForItemOverride() => new UiTile();

    protected override void OnItemsChanged(NotifyCollectionChangedEventArgs e)
    {
        base.OnItemsChanged(e);
        Collect();
    }

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseLeftButtonDown(e);
        (_pressed, _pressedAt) = (AllowMove ? TileOf(e.OriginalSource as DependencyObject) : null, e.GetPosition(this));
    }

    protected override void OnPreviewMouseMove(MouseEventArgs e)
    {
        base.OnPreviewMouseMove(e);
        var at = e.GetPosition(this);
        if (e.LeftButton != MouseButtonState.Pressed) _pressed = null;
        else if (_dragged is not null)
        {
            DragTo(at);
            e.Handled = true;
        }
        else if (_pressed is { } tile && (Math.Abs(at.X - _pressedAt.X) > SystemParameters.MinimumHorizontalDragDistance || Math.Abs(at.Y - _pressedAt.Y) > SystemParameters.MinimumVerticalDragDistance))
        {
            _pressed = null;
            CaptureMouse(); // and with that the tile is no longer pressed, so there is no click
            BeginDrag(tile);
        }
    }

    protected override void OnPreviewMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseLeftButtonUp(e);
        _pressed = null;
        if (_dragged is null) return;
        EndDrag(true);
        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (e.OriginalSource == this) EndDrag(false);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.Escape && _dragged is not null)
        {
            EndDrag(false);
            e.Handled = true;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || !AllowMove || e.Key != Key.System || Keyboard.Modifiers != ModifierKeys.Alt || Keyboard.FocusedElement is not UiTile tile) return;
        e.Handled = MoveBy(tile, e.SystemKey switch { Key.Left or Key.Up => -1, Key.Right or Key.Down => 1, _ => 0 });
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    internal bool MoveBy(UiTile tile, int by)
    {
        var to = _order.IndexOf(tile) + by;
        if (by == 0 || to < 0 || to >= _order.Count) return false;
        Move(tile, to);
        tile.BringIntoView();
        LayoutChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    internal void BeginDrag(UiTile tile)
    {
        (_dragged, _over, _before) = (tile, tile, [.. _order]);
        tile.SetDragged(true);
    }

    internal void DragTo(Point at)
    {
        if (_dragged is not { } tile) return;
        // By place and not by what is under the mouse, which is the board itself while it has the mouse.
        var over = _order.Find(t => t.IsVisible && new Rect(t.TranslatePoint(new(), this), t.RenderSize).Contains(at));
        // The tiles have moved below the mouse, so the same one must not send this one back again.
        if (over == _over) return;
        _over = over;
        if (over is not null && over != tile) Move(tile, _order.IndexOf(over));
    }

    internal void EndDrag(bool keep)
    {
        if (_dragged is not { } tile || _before is not { } before) return;
        (_dragged, _over, _before) = (null, null, null);
        tile.SetDragged(false);
        if (IsMouseCaptured) ReleaseMouseCapture();
        if (before.SequenceEqual(_order)) return;
        if (keep) LayoutChanged?.Invoke(this, EventArgs.Empty);
        else Set(before);
    }

    // A tile that can be moved is not taken by something in it that needs the mouse itself.
    private UiTile? TileOf(DependencyObject? element)
    {
        for (; element is not null && element != this; element = element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element))
        {
            if (element is UiTile tile) return _order.Contains(tile) ? tile : null;
            if (element is Control { Focusable: true } or Thumb or ScrollBar) return null;
        }
        return null;
    }

    /// <summary>Follows the items: new tiles come last, unless they were put in between.</summary>
    private void Collect()
    {
        var all = Enumerable.Range(0, Items.Count).Select(i => Items[i] as UiTile ?? ItemContainerGenerator.ContainerFromIndex(i) as UiTile).OfType<UiTile>().ToList();
        if (all.Count == _order.Count && all.TrueForAll(_order.Contains)) return;
        var order = _order.FindAll(all.Contains);
        for (var i = 0; i < all.Count; i++)
            if (!order.Contains(all[i])) order.Insert(i == 0 ? 0 : order.IndexOf(all[i - 1]) + 1, all[i]);
        Set(order);
    }

    private void Set(List<UiTile> order)
    {
        if (!ReferenceEquals(order, _order))
        {
            _order.Clear();
            _order.AddRange(order);
        }
        for (var i = 0; i < _order.Count; i++)
        {
            _order[i].Position = i;
            KeyboardNavigation.SetTabIndex(_order[i], i);
        }
        Arrange();
    }

    internal void Arrange()
    {
        if (_order.FirstOrDefault() is { } tile && VisualTreeHelper.GetParent(tile) is TilePanel panel) panel.InvalidateMeasure();
    }

    private sealed class Peer(UiTileBoard owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override string GetClassNameCore() => nameof(UiTileBoard);
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.List;
    }
}

/// <summary>Tile of a <see cref="UiTileBoard"/>, with a header, a large value, a small text and content of any kind. A click leads on.</summary>
public class UiTile : ButtonBase
{
    static UiTile() => DefaultStyleKeyProperty.OverrideMetadata(typeof(UiTile), new FrameworkPropertyMetadata(typeof(UiTile)));

    public static readonly DependencyProperty HeaderProperty = DependencyProperty.Register(nameof(Header), typeof(string), typeof(UiTile), new PropertyMetadata(null));
    public static readonly DependencyProperty IconProperty = UiIcon.GlyphProperty.AddOwner(typeof(UiTile));
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(string), typeof(UiTile), new PropertyMetadata(null));
    public static readonly DependencyProperty DetailProperty = DependencyProperty.Register(nameof(Detail), typeof(string), typeof(UiTile), new PropertyMetadata(null));
    public static readonly DependencyProperty ToneProperty = DependencyProperty.Register(nameof(Tone), typeof(Tone), typeof(UiTile), new PropertyMetadata(Tone.Neutral));
    public static readonly DependencyProperty ColumnsProperty = Span(nameof(Columns));
    public static readonly DependencyProperty RowsProperty = Span(nameof(Rows));
    public static readonly DependencyProperty TileIdProperty = DependencyProperty.Register(nameof(TileId), typeof(string), typeof(UiTile), new PropertyMetadata(null));
    public static readonly DependencyProperty IsClickableProperty = DependencyProperty.Register(nameof(IsClickable), typeof(bool), typeof(UiTile), new PropertyMetadata(true));
    private static readonly DependencyPropertyKey IsDraggedKey = DependencyProperty.RegisterReadOnly(nameof(IsDragged), typeof(bool), typeof(UiTile), new PropertyMetadata(false));
    public static readonly DependencyProperty IsDraggedProperty = IsDraggedKey.DependencyProperty;

    private static DependencyProperty Span(string name) => DependencyProperty.Register(name, typeof(int), typeof(UiTile),
        new FrameworkPropertyMetadata(1, FrameworkPropertyMetadataOptions.AffectsParentMeasure), v => (int)v > 0);

    public string? Header { get => (string?)GetValue(HeaderProperty); set => SetValue(HeaderProperty, value); }
    /// <summary>Icon before the header, from <see cref="Glyphs"/>.</summary>
    public string? Icon { get => (string?)GetValue(IconProperty); set => SetValue(IconProperty, value); }
    /// <summary>Large text, such as a number.</summary>
    public string? Value { get => (string?)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    /// <summary>Small text at the bottom.</summary>
    public string? Detail { get => (string?)GetValue(DetailProperty); set => SetValue(DetailProperty, value); }
    /// <summary>Colors the edge, the icon and the value. Say the same in words, since not everybody sees it.</summary>
    public Tone Tone { get => (Tone)GetValue(ToneProperty); set => SetValue(ToneProperty, value); }
    /// <summary>Width in columns. On a narrow board it is as many as there are.</summary>
    public int Columns { get => (int)GetValue(ColumnsProperty); set => SetValue(ColumnsProperty, value); }
    /// <summary>Height in rows.</summary>
    public int Rows { get => (int)GetValue(RowsProperty); set => SetValue(RowsProperty, value); }
    /// <summary>Name in saved layouts. Never change it.</summary>
    public string? TileId { get => (string?)GetValue(TileIdProperty); set => SetValue(TileIdProperty, value); }
    /// <summary>False for a tile that only shows something.</summary>
    public bool IsClickable { get => (bool)GetValue(IsClickableProperty); set => SetValue(IsClickableProperty, value); }
    /// <summary>True while the user drags it.</summary>
    public bool IsDragged => (bool)GetValue(IsDraggedProperty);

    internal int Position { get; set; }
    internal void SetDragged(bool dragged) => SetValue(IsDraggedKey, dragged);

    protected override void OnClick()
    {
        if (IsClickable) base.OnClick();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(UiTile owner) : ButtonBaseAutomationPeer(owner), System.Windows.Automation.Provider.IInvokeProvider
    {
        private UiTile Tile => (UiTile)Owner;

        protected override string GetClassNameCore() => nameof(UiTile);
        protected override AutomationControlType GetAutomationControlTypeCore() => Tile.IsClickable ? AutomationControlType.Button : AutomationControlType.Group;
        protected override string GetNameCore() => AutomationProperties.GetName(Tile) is { Length: > 0 } name ? name
            : string.Join(", ", new[] { Tile.Header, Tile.Value, Tile.Detail }.Where(t => !string.IsNullOrEmpty(t)));
        public override object? GetPattern(PatternInterface pattern) => pattern == PatternInterface.Invoke ? Tile.IsClickable ? this : null : base.GetPattern(pattern);

        void System.Windows.Automation.Provider.IInvokeProvider.Invoke()
        {
            if (!IsEnabled()) throw new ElementNotEnabledException();
            Tile.Dispatcher.BeginInvoke(Tile.OnClick);
        }
    }
}

/// <summary>Puts each tile at the first place from the top left where it fits.</summary>
internal sealed class TilePanel : Panel
{
    protected override Size MeasureOverride(Size available)
    {
        var board = ItemsControl.GetItemsOwner(this) as UiTileBoard;
        var width = double.IsInfinity(available.Width) ? 4 * ((board?.TileWidth ?? 0) + (board?.Gap ?? 0)) - (board?.Gap ?? 0) : available.Width;
        return new(width, Place(board, width, (tile, rect) => tile.Measure(rect.Size)));
    }

    protected override Size ArrangeOverride(Size size)
    {
        Place(ItemsControl.GetItemsOwner(this) as UiTileBoard, size.Width, (tile, rect) => tile.Arrange(rect));
        return size;
    }

    private double Place(UiTileBoard? board, double width, Action<UIElement, Rect> put)
    {
        if (board is null) return 0;
        var gap = board.Gap;
        var columns = Math.Max(1, (int)((width + gap) / Math.Max(1, board.TileWidth + gap)));
        var each = Math.Max(0, (width - gap * (columns - 1)) / columns);
        var taken = new List<bool[]>();
        bool IsFree(int row, int column, int rows, int across)
        {
            for (var r = row; r < Math.Min(row + rows, taken.Count); r++)
                for (var c = column; c < column + across; c++)
                    if (taken[r][c]) return false;
            return true;
        }
        foreach (var tile in InternalChildren.OfType<UiTile>().OrderBy(t => t.Position))
        {
            if (tile.Visibility == Visibility.Collapsed)
            {
                put(tile, new Rect());
                continue;
            }
            var (across, rows) = (Math.Min(tile.Columns, columns), tile.Rows);
            var (row, column) = (0, 0);
            while (!IsFree(row, column, rows, across))
                if (++column > columns - across) (row, column) = (row + 1, 0);
            while (taken.Count < row + rows) taken.Add(new bool[columns]);
            for (var r = row; r < row + rows; r++) Array.Fill(taken[r], true, column, across);
            put(tile, new(column * (each + gap), row * (board.TileHeight + gap), across * (each + gap) - gap, Math.Max(0, rows * (board.TileHeight + gap) - gap)));
        }
        return Math.Max(0, taken.Count * (board.TileHeight + gap) - gap);
    }
}
