using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Table;

/// <summary>The user starts to drag rows by a <see cref="UiDragColumn"/>.</summary>
public sealed class UiRowDragEventArgs(IReadOnlyList<object> rows, DataObject data) : EventArgs
{
    /// <summary>The row under the mouse, or all selected rows when it is one of them.</summary>
    public IReadOnlyList<object> Rows { get; } = rows;
    /// <summary>Add here what the target understands, such as a <c>DeviceDefinition</c> for a wiring diagram.</summary>
    public DataObject Data { get; } = data;
    /// <summary>Leaves the rows where they are.</summary>
    public bool Cancel { get; set; }
}

/// <summary>
/// A narrow column with a grip for dragging a row, or all selected ones: to another place in the table, and to other controls with <see cref="Dragging"/>.
/// In its cells, Alt with the up and down keys moves rows too.
/// </summary>
public class UiDragColumn : DataGridColumn, IToolColumn
{
    public UiDragColumn() => (Width, MinWidth, CanUserSort, CanUserResize, IsReadOnly) = (new DataGridLength(34), 34, false, false, true);

    /// <summary>False when rows are only dragged to other controls.</summary>
    public bool CanReorder { get; set; } = true;

    /// <summary>Before the rows leave their place. Add data for other controls, or cancel.</summary>
    public event EventHandler<UiRowDragEventArgs>? Dragging;

    internal UiRowDragEventArgs Start(UiTable table, IReadOnlyList<object> rows)
    {
        var start = new UiRowDragEventArgs(rows, new DataObject(typeof(DraggedRows), new DraggedRows(table, rows)));
        Dragging?.Invoke(this, start);
        return start;
    }

    protected override FrameworkElement GenerateElement(DataGridCell cell, object dataItem)
    {
        var grip = new RowGrip(this, cell);
        grip.SetBinding(UIElement.VisibilityProperty, RowOnlyConverter.Binding);
        return grip;
    }

    protected override FrameworkElement GenerateEditingElement(DataGridCell cell, object dataItem) => GenerateElement(cell, dataItem);
}

/// <summary>Rows on their way. Only their own table takes them.</summary>
internal sealed record DraggedRows(UiTable Table, IReadOnlyList<object> Rows);

/// <summary>The grip in a cell of a <see cref="UiDragColumn"/>.</summary>
internal sealed class RowGrip : Border
{
    private readonly UiDragColumn _column;
    private readonly DataGridCell _cell;
    private Point? _pressed;

    public RowGrip(UiDragColumn column, DataGridCell cell)
    {
        (_column, _cell) = (column, cell);
        (Background, Cursor, Margin) = (Brushes.Transparent, Cursors.SizeAll, new Thickness(-8, 0, -8, 0));
        var icon = new TextBlock { Text = Controls.Glyphs.Grip, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        icon.SetResourceReference(StyleProperty, "Ui.Icon");
        icon.SetResourceReference(TextBlock.ForegroundProperty, "Ui.Brush.TextMuted");
        Child = icon;
        ToolTip = UiTexts.Get("Drag the row");
        AutomationProperties.SetName(this, UiTexts.Get("Drag the row"));
    }

    private UiTable? Table
    {
        get
        {
            DependencyObject? node = this;
            while (node is not null and not UiTable) node = VisualTreeHelper.GetParent(node);
            return node as UiTable;
        }
    }

    // Before the grid sees it: a press would select the row alone, and moving the mouse would select the rows it passes.
    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseLeftButtonDown(e);
        _pressed = e.GetPosition(this);
        _cell.Focus();
        CaptureMouse();
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_pressed is not { } start || e.LeftButton != MouseButtonState.Pressed) return;
        var moved = e.GetPosition(this) - start;
        if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        _pressed = null;
        ReleaseMouseCapture();
        Table?.DragRows(_column, DataContext, this);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_pressed is null) return;
        _pressed = null;
        ReleaseMouseCapture();
        Table?.SelectByGrip(DataContext, Keyboard.Modifiers.HasFlag(ModifierKeys.Control));
        e.Handled = true;
    }
}

/// <summary>The line where dragged rows would go.</summary>
internal sealed class DropLine : Adorner
{
    private readonly Brush _brush;
    private readonly double _width;

    public DropLine(DataGridRow row, bool below, double width) : base(row)
    {
        (Row, IsBelow, _width, IsHitTestVisible) = (row, below, width, false);
        _brush = row.TryFindResource("Ui.Brush.AccentText") as Brush ?? SystemColors.HighlightBrush;
    }

    public DataGridRow Row { get; }
    public bool IsBelow { get; }

    protected override void OnRender(DrawingContext context) => context.DrawRectangle(_brush, null, new Rect(0, IsBelow ? Row.ActualHeight - 2 : 0, Math.Min(_width, Row.ActualWidth), 2));
}
