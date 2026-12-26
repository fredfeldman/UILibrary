using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Planning;

/// <summary>The time side of a <see cref="UiGantt"/>. Its rows follow those of the table next to it.</summary>
internal sealed class GanttChart : FrameworkElement
{
    private enum Grip { None, Move, End, Pan }

    private readonly UiGantt _owner;
    private readonly ToolTip _tip;
    private readonly DispatcherTimer _tipTimer;
    private readonly List<(int Index, double Y, double Height, GanttTask Task)> _shown = [];
    private Rect _header, _body;
    private GanttPainter? _painter;
    private (Grip Kind, GanttTask? Task, Point From, double Left, double Top, bool HasMoved, int Days) _grip;
    private GanttTask? _hovered;

    public GanttChart(UiGantt owner)
    {
        _owner = owner;
        (Focusable, ClipToBounds) = (true, true);
        _tip = new ToolTip { PlacementTarget = this, Placement = PlacementMode.Mouse };
        _tipTimer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher) { Interval = TimeSpan.FromMilliseconds(500) };
        _tipTimer.Tick += (_, _) => { _tipTimer.Stop(); if (_hovered is not null && IsMouseOver) _tip.IsOpen = true; };
        DrawingPalette.RepaintWithTheme(this);
        // The rows of the table move when it is scrolled, sorted, filtered or gets another theme. Nothing else tells of all that.
        owner.Table.LayoutUpdated += (_, _) => { if (IsVisible && ReadRows()) InvalidateVisual(); };
        Unloaded += (_, _) => HideTip();
    }

    internal GanttPainter? Painter => _painter;
    internal Rect Body => _body;
    internal string? TipText => _tip.Content as string;
    /// <summary>How many pixels there are for the days.</summary>
    public double Room => ActualWidth;

    /// <summary>Finds where the table shows its rows. False when nothing moved.</summary>
    private bool ReadRows()
    {
        var table = _owner.Table;
        if (Descendant<ScrollContentPresenter>(table) is not { ActualHeight: > 0 } content || Descendant<DataGridColumnHeadersPresenter>(table) is not { } headers)
        {
            if (_shown.Count == 0 && _body.IsEmpty) return false;
            _shown.Clear();
            _body = Rect.Empty;
            return true;
        }
        Rect Of(FrameworkElement element) => element.TransformToVisual(table).TransformBounds(new Rect(element.RenderSize)) is var at ? new Rect(0, at.Y, ActualWidth, at.Height) : default;
        Rect header = Of(headers), body = Of(content);
        var shown = new List<(int Index, double Y, double Height, GanttTask Task)>();
        // Without any row there is no presenter either, and the table can keep containers of rows that are gone.
        var rows = Descendant<DataGridRowsPresenter>(content);
        for (var i = 0; rows is not null && i < VisualTreeHelper.GetChildrenCount(rows); i++)
            if (VisualTreeHelper.GetChild(rows, i) is DataGridRow { IsVisible: true } row && row.Item is GanttTask task && row.GetIndex() is >= 0 and var index && index < table.Items.Count && Of(row) is var place && place.Bottom > body.Top && place.Top < body.Bottom)
                shown.Add((index, place.Y, place.Height, task));
        shown.Sort((a, b) => a.Index.CompareTo(b.Index));
        if (header == _header && body == _body && shown.SequenceEqual(_shown)) return false;
        (_header, _body) = (header, body);
        _shown.Clear();
        _shown.AddRange(shown);
        return true;
    }

    private static T? Descendant<T>(DependencyObject from) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(from); i++)
        {
            var child = VisualTreeHelper.GetChild(from, i);
            if ((child as T ?? Descendant<T>(child)) is { } found) return found;
        }
        return null;
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        ReadRows();
        _owner.UpdateRange();
    }

    protected override void OnRender(DrawingContext context)
    {
        var ink = PlanInk.Of(this);
        context.DrawRectangle(ink["Surface"], null, new Rect(RenderSize));
        _painter = null;
        if (_body.IsEmpty || _shown.Count > 0 && _shown[^1].Index >= _owner.Table.Items.Count) return;
        var rows = _owner.Table.Items.OfType<GanttTask>().ToList();
        // Rows that are not on screen are as tall as the others, near enough for the lines that lead to them.
        (double Y, double Height) Place(int row)
        {
            if (_shown.Count == 0) return (_body.Bottom, 1);
            var at = row - _shown[0].Index;
            if (at >= 0 && at < _shown.Count && _shown[at].Index == row) return (_shown[at].Y, _shown[at].Height);
            return at < 0 ? (_shown[0].Y + at * _shown[0].Height, _shown[0].Height) : (_shown[^1].Y + (row - _shown[^1].Index) * _shown[^1].Height, _shown[^1].Height);
        }
        _painter = new GanttPainter
        {
            Ink = ink, Header = _header, Body = _body, Left = _owner.LeftDay, DayWidth = _owner.DayWidth, Rows = rows, Place = Place,
            First = _shown.Count > 0 ? _shown[0].Index : 0, Last = _shown.Count > 0 ? _shown[^1].Index : -1,
            Today = _owner.Today ?? DateTime.Today, IsDayOff = _owner.IsDayOff, Selected = _owner.SelectedTask,
            Dragged = _grip is { Kind: Grip.Move or Grip.End, HasMoved: true, Task: { } task } ? (task, DraggedDates(task).Start, DraggedDates(task).End) : null,
        };
        _painter.Draw(context);
        if (IsKeyboardFocused) context.DrawRectangle(null, new Pen(ink["AccentText"], 1), new Rect(0.5, _body.Y + 0.5, Math.Max(ActualWidth - 1, 0), Math.Max(_body.Height - 1, 0)));
    }

    private (DateTime Start, DateTime End) DraggedDates(GanttTask task) => _grip.Kind == Grip.Move
        ? (task.Start.AddDays(_grip.Days), task.End.AddDays(_grip.Days))
        : (task.Start, task.End.AddDays(Math.Max(_grip.Days, 1 - task.Days)));

    // ---- Mouse ----

    private (GanttTask? Task, bool IsAtEnd) TaskAt(Point at)
    {
        if (_painter is null || !_body.Contains(at)) return default;
        foreach (var (task, bar) in _painter.Bars)
        {
            // Short bars can still be caught.
            var area = Rect.Inflate(bar, Math.Max(0, (12 - bar.Width) / 2), 5);
            if (area.Contains(at)) return (task, !task.IsGroup && !task.IsMilestone && bar.Width >= 14 && at.X > bar.Right - 6);
        }
        return default;
    }

    private GanttTask? RowAt(Point at) => _body.Contains(at) && _shown.FindIndex(r => at.Y >= r.Y && at.Y < r.Y + r.Height) is >= 0 and var i ? _shown[i].Task : null;

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (_grip.Kind != Grip.None || e.ChangedButton is not (MouseButton.Left or MouseButton.Middle)) return;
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
        if (_grip.Kind == Grip.None) return;
        e.Handled = true;
        Release();
        ReleaseMouseCapture();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        Break();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        HideTip();
    }

    internal void Press(MouseButton button, Point at)
    {
        HideTip();
        var (task, isAtEnd) = button == MouseButton.Left ? TaskAt(at) : default;
        if (button == MouseButton.Left && RowAt(at) is { } row) _owner.SelectedTask = row;
        var kind = task is null || !_owner.CanMove ? Grip.Pan : isAtEnd ? Grip.End : Grip.Move;
        _grip = (kind, task, at, _owner.LeftDay, _owner.TopOffset, false, 0);
    }

    internal void Move(Point at)
    {
        if (_grip.Kind == Grip.None)
        {
            var (task, isAtEnd) = TaskAt(at);
            Cursor = task is null || !_owner.CanMove ? null : isAtEnd ? Cursors.SizeWE : Cursors.Hand;
            if (task == _hovered) return;
            HideTip();
            if ((_hovered = task) is null) return;
            _tip.Content = _owner.Describe(task!, "\n");
            _tipTimer.Start();
            return;
        }
        // A hand is never quite still.
        if (!_grip.HasMoved && (at - _grip.From).Length < 4) return;
        _grip.HasMoved = true;
        if (_grip.Kind == Grip.Pan)
        {
            Cursor = Cursors.SizeAll;
            _owner.LeftDay = _grip.Left - (at.X - _grip.From.X) / _owner.DayWidth;
            _owner.TopOffset = _grip.Top - (at.Y - _grip.From.Y);
            return;
        }
        _grip.Days = (int)Math.Round((at.X - _grip.From.X) / _owner.DayWidth);
        InvalidateVisual();
    }

    internal void Release()
    {
        var grip = _grip;
        var dates = grip is { Task: { } dragged, HasMoved: true } ? DraggedDates(dragged) : default;
        Break();
        if (grip is not { Task: { } task, HasMoved: true }) return;
        if (grip.Kind == Grip.Move) _owner.MoveTask(task, dates.Start);
        else if (grip.Kind == Grip.End) _owner.ResizeTask(task, dates.End);
    }

    /// <summary>Ends a drag and leaves everything as it was.</summary>
    private void Break()
    {
        if (_grip.Kind == Grip.None) return;
        (_grip, Cursor) = (default, null);
        InvalidateVisual();
    }

    private void HideTip()
    {
        _tipTimer.Stop();
        (_tip.IsOpen, _hovered) = (false, null);
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        e.Handled = true;
        if (_grip.Kind is Grip.Move or Grip.End) return;
        HideTip();
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) _owner.ZoomAt(e.GetPosition(this).X, Math.Pow(1.15, e.Delta / 120.0));
        else if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) _owner.LeftDay -= e.Delta / 1.5 / _owner.DayWidth;
        else _owner.TopOffset -= e.Delta / 1.5;
    }

    // ---- Keyboard ----

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled) e.Handled = Press(e.Key == Key.System ? e.SystemKey : e.Key, Keyboard.Modifiers);
    }

    internal bool Press(Key key, ModifierKeys modifiers)
    {
        if (key == Key.Escape && _grip.Kind != Grip.None)
        {
            Break();
            ReleaseMouseCapture();
            return true;
        }
        var (task, step) = (_owner.SelectedTask, key is Key.Left ? -1 : key is Key.Right ? 1 : 0);
        switch (key, modifiers)
        {
            case (Key.Up or Key.Down or Key.Home or Key.End, ModifierKeys.None):
                var rows = _owner.Table.Items.OfType<GanttTask>().ToList();
                if (rows.Count == 0) return false;
                var now = task is null ? -1 : rows.IndexOf(task);
                _owner.Reveal(rows[key switch { Key.Home => 0, Key.End => rows.Count - 1, Key.Up => Math.Max(now - 1, 0), _ => Math.Min(now + 1, rows.Count - 1) }]);
                return true;
            case (Key.Left or Key.Right, ModifierKeys.None):
                _owner.LeftDay += step * Math.Max(1, Math.Round(40 / _owner.DayWidth));
                return true;
            case (Key.Left or Key.Right, ModifierKeys.Alt):
                if (task is null || !_owner.CanMove) return false;
                _owner.MoveTask(task, task.Start.AddDays(step));
                return true;
            case (Key.Left or Key.Right, ModifierKeys.Alt | ModifierKeys.Shift):
                if (task is null or { IsGroup: true } or { IsMilestone: true } || !_owner.CanMove) return false;
                if (task.Days + step >= 1) _owner.ResizeTask(task, task.End.AddDays(step));
                return true;
            // Closing and opening a group, as in a tree.
            case (Key.Space, ModifierKeys.None):
                if (task is not { IsGroup: true }) return false;
                if (_owner.Table.IsExpanded(task)) _owner.Table.Collapse(task); else _owner.Table.Expand(task);
                return true;
            case (Key.OemPlus or Key.Add, ModifierKeys.Control or (ModifierKeys.Control | ModifierKeys.Shift)): _owner.ZoomBy(1.25); return true;
            case (Key.OemMinus or Key.Subtract, ModifierKeys.Control): _owner.ZoomBy(0.8); return true;
            case (Key.D0 or Key.NumPad0, ModifierKeys.Control): _owner.Fit(); return true;
            case (Key.Z, ModifierKeys.Control): _owner.Table.Undo(); return true;
            case (Key.Y, ModifierKeys.Control): _owner.Table.Redo(); return true;
            default: return false;
        }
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

    private string _said = "";

    /// <summary>Tells a screen reader what the chart has to say now.</summary>
    internal void Tell()
    {
        InvalidateVisual();
        if (UIElementAutomationPeer.FromElement(this) is not { } peer) return;
        var old = _said;
        _said = _owner.Description;
        if (old != _said) peer.RaisePropertyChangedEvent(ValuePatternIdentifiers.ValueProperty, old, _said);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(GanttChart owner) : FrameworkElementAutomationPeer(owner), IValueProvider
    {
        private UiGantt Gantt => ((GanttChart)Owner)._owner;
        public bool IsReadOnly => true;
        public string Value => Gantt.Description;
        public void SetValue(string value) => throw new InvalidOperationException("Change the tasks in the table, or with Alt and the arrow keys.");
        public override object? GetPattern(PatternInterface pattern) => pattern == PatternInterface.Value ? this : base.GetPattern(pattern);
        protected override string GetClassNameCore() => nameof(GanttChart);
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Custom;
        protected override string GetLocalizedControlTypeCore() => UiTexts.Get("Gantt chart");
        protected override string GetNameCore() => Gantt.Title is { Length: > 0 } title ? UiTexts.Fill($"{title}, chart") : UiTexts.Get("Chart");
        protected override string GetHelpTextCore() => UiTexts.Get("Up and Down choose a task. Alt with Left and Right moves it, with Shift too its end.");
    }
}
