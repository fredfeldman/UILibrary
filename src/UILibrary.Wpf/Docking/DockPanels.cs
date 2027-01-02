using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace UILibrary.Wpf.Docking;

/// <summary>The handle between two parts. It moves with the mouse, and with the arrow keys while it has the focus.</summary>
internal sealed class DockSplitter : Thumb
{
    public const double Thickness = 6, KeyStep = 10;

    static DockSplitter()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(DockSplitter), new FrameworkPropertyMetadata(typeof(DockSplitter)));
        FocusableProperty.OverrideMetadata(typeof(DockSplitter), new FrameworkPropertyMetadata(true));
    }

    public DockSplitter()
    {
        DragDelta += (_, e) => { e.Handled = true; Moved?.Invoke(this, MovesSideways ? e.HorizontalChange : e.VerticalChange); };
        DragCompleted += (_, e) => { e.Handled = true; Done?.Invoke(this, EventArgs.Empty); };
    }

    public static readonly DependencyProperty MovesSidewaysProperty = DependencyProperty.Register(nameof(MovesSideways), typeof(bool), typeof(DockSplitter), new PropertyMetadata(true));

    public bool MovesSideways { get => (bool)GetValue(MovesSidewaysProperty); set => SetValue(MovesSidewaysProperty, value); }

    /// <summary>The distance to the right or down.</summary>
    public event EventHandler<double>? Moved;
    public event EventHandler? Done;

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || Keyboard.Modifiers != ModifierKeys.None) return;
        var step = (e.Key, MovesSideways) switch
        {
            (Key.Left, true) or (Key.Up, false) => -KeyStep,
            (Key.Right, true) or (Key.Down, false) => KeyStep,
            _ => 0,
        };
        if (step == 0) return;
        e.Handled = true;
        Moved?.Invoke(this, step);
        Done?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>The groups of one side, one after another.</summary>
internal sealed class DockStack(UiDockHost host, DockSide side) : Panel
{
    private const double MinLength = 40;

    public DockSide Side { get; } = side;
    /// <summary>Whether the groups are next to each other rather than below each other.</summary>
    public bool IsRow => Side is DockSide.Top or DockSide.Bottom;
    public IReadOnlyList<DockGroup> Groups => [.. InternalChildren.OfType<DockGroup>()];

    /// <summary>Groups that stay are not taken out, because that would unload what is in them and drop the focus.</summary>
    public void Show(IReadOnlyList<DockGroup> groups)
    {
        List<UIElement> wanted = [];
        foreach (var group in groups)
        {
            if (wanted.Count > 0) wanted.Add(((DockGroup)wanted[^1]).Splitter);
            wanted.Add(group);
            group.Splitter.MovesSideways = IsRow;
        }
        for (var i = InternalChildren.Count - 1; i >= 0; i--) if (!wanted.Contains(InternalChildren[i])) RemoveAt(i);
        for (var i = 0; i < wanted.Count; i++)
        {
            if (i < InternalChildren.Count && InternalChildren[i] == wanted[i]) continue;
            if (InternalChildren.IndexOf(wanted[i]) is >= 0 and var old) RemoveAt(old);
            InternalChildren.Insert(i, wanted[i]);
            if (wanted[i] is DockSplitter splitter)
            {
                splitter.Moved += OnMoved;
                splitter.Done += OnDone;
            }
        }
        InvalidateMeasure();
    }

    private void RemoveAt(int index)
    {
        if (InternalChildren[index] is DockSplitter splitter)
        {
            splitter.Moved -= OnMoved;
            splitter.Done -= OnDone;
        }
        InternalChildren.RemoveAt(index);
    }

    private void OnDone(object? sender, EventArgs e) => host.OnLayoutChanged();

    private void OnMoved(object? sender, double delta)
    {
        var index = InternalChildren.IndexOf((UIElement)sender!);
        if (index < 1 || index + 1 >= InternalChildren.Count) return;
        var (first, second) = ((DockGroup)InternalChildren[index - 1], (DockGroup)InternalChildren[index + 1]);
        double Length(FrameworkElement e) => IsRow ? e.ActualWidth : e.ActualHeight;
        var (total, weight) = (Length(first) + Length(second), first.Node.Weight + second.Node.Weight);
        if (total <= 2 * MinLength) return;
        first.Node.Weight = weight * Math.Clamp(Length(first) + delta, MinLength, total - MinLength) / total;
        second.Node.Weight = weight - first.Node.Weight;
        InvalidateMeasure();
        UpdateLayout();
    }

    private IEnumerable<(UIElement Child, Rect Place)> Places(Size size)
    {
        var groups = Groups;
        var free = Math.Max(0, (IsRow ? size.Width : size.Height) - DockSplitter.Thickness * (groups.Count - 1));
        var weights = groups.Sum(g => g.Node.Weight);
        double at = 0;
        foreach (UIElement child in InternalChildren)
        {
            var length = child is DockGroup group ? free * group.Node.Weight / weights : DockSplitter.Thickness;
            yield return (child, IsRow ? new Rect(at, 0, length, size.Height) : new Rect(0, at, size.Width, length));
            at += length;
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var (child, place) in Places(availableSize)) child.Measure(place.Size);
        return availableSize;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (var (child, place) in Places(finalSize)) child.Arrange(place);
        return finalSize;
    }
}

/// <summary>The center with the sides around it. The center shows the content of the host, or the panes that are docked there. The left and right sides have the full height; the top and bottom are between them.</summary>
internal sealed class DockArea : Panel
{
    private const double MinCenter = 80;

    private readonly Dictionary<DockSide, (DockStack Stack, DockSplitter Splitter)> _sides = [];
    private UiDockHost? _host;
    private DockStack? _center;

    /// <summary>What the template puts in the middle.</summary>
    public UIElement? Center => InternalChildren.OfType<ContentPresenter>().FirstOrDefault();
    public DockStack? this[DockSide side] => StackOf(side) is { Groups.Count: > 0 } stack ? stack : null;
    private DockStack? StackOf(DockSide side) => side == DockSide.Center ? _center : _sides.TryGetValue(side, out var parts) ? parts.Stack : null;
    private IEnumerable<DockStack> Stacks => _sides.Values.Select(s => s.Stack).Concat(_center is null ? [] : [_center]);

    public void Attach(UiDockHost host)
    {
        _host = host;
        _center = new DockStack(host, DockSide.Center) { Visibility = Visibility.Collapsed };
        InternalChildren.Insert(InternalChildren.IndexOf(Center) + 1, _center);
        // In the order of the Tab key: the left and top before the center, which is the first child.
        foreach (var side in Enum.GetValues<DockSide>().Where(s => s != DockSide.Center))
        {
            var splitter = new DockSplitter { MovesSideways = side is DockSide.Left or DockSide.Right };
            AutomationProperties.SetName(splitter, side switch
            {
                DockSide.Left => UiTexts.Get("Size of the left side"),
                DockSide.Right => UiTexts.Get("Size of the right side"),
                DockSide.Top => UiTexts.Get("Size of the top side"),
                _ => UiTexts.Get("Size of the bottom side"),
            });
            splitter.Moved += (_, delta) => Resize(side, side is DockSide.Left or DockSide.Top ? delta : -delta);
            splitter.Done += (_, _) => host.OnLayoutChanged();
            var stack = new DockStack(host, side);
            _sides[side] = (stack, splitter);
            var first = InternalChildren.IndexOf(Center);
            if (side is DockSide.Left or DockSide.Top) { InternalChildren.Insert(first, splitter); InternalChildren.Insert(first, stack); }
            else { InternalChildren.Add(splitter); InternalChildren.Add(stack); }
        }
    }

    /// <summary>Lets go of all groups, for another template.</summary>
    public void Detach()
    {
        foreach (var stack in Stacks) stack.Show([]);
        _host = null;
    }

    public void Remove(IReadOnlySet<DockGroup> keep)
    {
        foreach (var stack in Stacks) stack.Show([.. stack.Groups.Where(keep.Contains)]);
    }

    public void Show(DockSide side, IReadOnlyList<DockGroup> groups)
    {
        var (shown, hidden) = groups.Count > 0 ? (Visibility.Visible, Visibility.Collapsed) : (Visibility.Collapsed, Visibility.Visible);
        if (StackOf(side) is not { } stack) return;
        stack.Show(groups);
        stack.Visibility = shown;
        if (side != DockSide.Center) _sides[side].Splitter.Visibility = shown;
        else if (Center is { } center) center.Visibility = hidden;
        InvalidateMeasure();
    }

    private void Resize(DockSide side, double delta)
    {
        if (_host is null || this[side] is not { } stack) return;
        // From the size on screen, which is less than the wanted one in a small window.
        var isWidth = side is DockSide.Left or DockSide.Right;
        var size = (isWidth ? stack.ActualWidth : stack.ActualHeight) + delta;
        var other = this[side switch { DockSide.Left => DockSide.Right, DockSide.Right => DockSide.Left, DockSide.Top => DockSide.Bottom, _ => DockSide.Top }];
        var most = isWidth ? ActualWidth - (other?.ActualWidth + DockSplitter.Thickness ?? 0) : ActualHeight - (other?.ActualHeight + DockSplitter.Thickness ?? 0);
        _host.Layout.SetSize(side, Math.Max(DockLayout.MinSize, Math.Min(size, most - DockSplitter.Thickness - MinCenter)));
        InvalidateMeasure();
        UpdateLayout();
    }

    /// <summary>The place that a side has in an area of this size, or would have with a first group.</summary>
    public Rect PlaceOf(DockSide side, Size size) => Places(size, side)[side];

    private Dictionary<DockSide, Rect> Places(Size size, DockSide? extra = null)
    {
        double Wanted(DockSide side) => this[side] is null && side != extra ? 0 : (_host?.Layout.SizeOf(side) ?? UiDockHost.StandardSize(side)) + DockSplitter.Thickness;
        static (double, double) Fit(double first, double second, double length)
        {
            var most = Math.Max(0, length - MinCenter);
            return first + second <= most ? (first, second) : (first * most / (first + second), second * most / (first + second));
        }
        static double Clear(double size) => Math.Max(0, size - DockSplitter.Thickness);
        var (left, right) = Fit(Wanted(DockSide.Left), Wanted(DockSide.Right), size.Width);
        var (top, bottom) = Fit(Wanted(DockSide.Top), Wanted(DockSide.Bottom), size.Height);
        var middle = Math.Max(0, size.Width - left - right);
        // What a side wants has its handle in it, so the center is what is left.
        return new()
        {
            [DockSide.Left] = new(0, 0, Clear(left), size.Height),
            [DockSide.Right] = new(size.Width - Clear(right), 0, Clear(right), size.Height),
            [DockSide.Top] = new(left, 0, middle, Clear(top)),
            [DockSide.Bottom] = new(left, size.Height - Clear(bottom), middle, Clear(bottom)),
            [DockSide.Center] = new(left, top, middle, Math.Max(0, size.Height - top - bottom)),
        };
    }

    private void Lay(Size size, Action<UIElement, Rect> action)
    {
        var places = Places(size);
        foreach (var (side, (stack, splitter)) in _sides)
        {
            if (stack.Visibility != Visibility.Visible) continue;
            var place = places[side];
            action(stack, place);
            action(splitter, side switch
            {
                DockSide.Left => new Rect(place.Right, place.Y, DockSplitter.Thickness, place.Height),
                DockSide.Right => new Rect(Math.Max(0, place.X - DockSplitter.Thickness), place.Y, DockSplitter.Thickness, place.Height),
                DockSide.Top => new Rect(place.X, place.Bottom, place.Width, DockSplitter.Thickness),
                _ => new Rect(place.X, Math.Max(0, place.Y - DockSplitter.Thickness), place.Width, DockSplitter.Thickness),
            });
        }
        if ((this[DockSide.Center] ?? Center) is { } center) action(center, places[DockSide.Center]);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        // Without a limit, as in a scrolling page, there is no size to fill.
        var size = new Size(double.IsInfinity(availableSize.Width) ? 600 : availableSize.Width, double.IsInfinity(availableSize.Height) ? 400 : availableSize.Height);
        Lay(size, (child, place) => child.Measure(place.Size));
        return size;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Lay(finalSize, (child, place) => child.Arrange(place));
        return finalSize;
    }
}

/// <summary>Lays a collapsed group over the center, next to its edge, while it is asked for.</summary>
internal sealed class DockFlyout : Panel
{
    private readonly DockSplitter _splitter = new();
    private UiDockHost? _host;

    public DockFlyout()
    {
        AutomationProperties.SetName(_splitter, UiTexts.Get("Size of the open pane"));
        _splitter.Moved += (_, delta) =>
        {
            if (_host is null || Group is not { } group) return;
            var length = IsWidth ? group.ActualWidth : group.ActualHeight;
            _host.Layout.SetSize(group.Side, Math.Min(length + (group.Side is DockSide.Left or DockSide.Top ? delta : -delta), Longest(new Size(ActualWidth, ActualHeight))));
            InvalidateMeasure();
            UpdateLayout();
        };
        _splitter.Done += (_, _) => _host?.OnLayoutChanged();
        AddHandler(Keyboard.GotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler((_, e) => _host?.OnInside(e, Group)), handledEventsToo: true);
        AddHandler(Mouse.MouseDownEvent, new MouseButtonEventHandler((_, e) => _host?.OnInside(e, Group)), handledEventsToo: true);
    }

    public DockGroup? Group { get; private set; }
    private bool IsWidth => Group?.Side is DockSide.Left or DockSide.Right;

    public void Show(UiDockHost host, DockGroup? group)
    {
        _host = host;
        if (group == Group) return;
        InternalChildren.Clear();
        Group = group;
        if (group is null) return;
        InternalChildren.Add(group);
        InternalChildren.Add(_splitter);
        _splitter.MovesSideways = IsWidth;
    }

    private double Longest(Size size) => Math.Max(0, (IsWidth ? size.Width : size.Height) * 0.9 - DockSplitter.Thickness);

    private void Lay(Size size, Action<UIElement, Rect> action)
    {
        if (Group is not { } group) return;
        const double gap = DockSplitter.Thickness;
        var length = Math.Min(_host!.Layout.SizeOf(group.Side) ?? UiDockHost.StandardSize(group.Side), Longest(size));
        var (place, handle) = group.Side switch
        {
            DockSide.Left => (new Rect(0, 0, length, size.Height), new Rect(length, 0, gap, size.Height)),
            DockSide.Right => (new Rect(size.Width - length, 0, length, size.Height), new Rect(Math.Max(0, size.Width - length - gap), 0, gap, size.Height)),
            DockSide.Top => (new Rect(0, 0, size.Width, length), new Rect(0, length, size.Width, gap)),
            _ => (new Rect(0, size.Height - length, size.Width, length), new Rect(0, Math.Max(0, size.Height - length - gap), size.Width, gap)),
        };
        action(group, place);
        action(_splitter, handle);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (double.IsInfinity(availableSize.Width) || double.IsInfinity(availableSize.Height)) return default;
        Lay(availableSize, (child, place) => child.Measure(place.Size));
        return default;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Lay(finalSize, (child, place) => child.Arrange(place));
        return finalSize;
    }
}

/// <summary>Tabs in one row. Where they do not fit, the longest get shorter first.</summary>
internal sealed class DockTabPanel : Panel
{
    private double[] Widths(double available)
    {
        var wanted = InternalChildren.Cast<UIElement>().Select(c => c.DesiredSize.Width).ToArray();
        var (most, left, count) = (double.PositiveInfinity, available, wanted.Length);
        if (wanted.Sum() <= available) return wanted;
        foreach (var width in wanted.Order())
        {
            if (width * count > left) { most = Math.Max(0, left / count); break; }
            left -= width;
            count--;
        }
        return [.. wanted.Select(w => Math.Min(w, most))];
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (UIElement child in InternalChildren) child.Measure(new Size(double.PositiveInfinity, availableSize.Height));
        var widths = Widths(availableSize.Width);
        double total = 0, height = 0;
        for (var i = 0; i < widths.Length; i++)
        {
            // Again with the real width, so that the text ends in dots.
            if (widths[i] < InternalChildren[i].DesiredSize.Width) InternalChildren[i].Measure(new Size(widths[i], availableSize.Height));
            total += widths[i];
            height = Math.Max(height, InternalChildren[i].DesiredSize.Height);
        }
        return new Size(total, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var widths = Widths(finalSize.Width);
        double x = 0;
        for (var i = 0; i < widths.Length; i++)
        {
            InternalChildren[i].Arrange(new Rect(x, 0, widths[i], finalSize.Height));
            x += widths[i];
        }
        return finalSize;
    }
}
