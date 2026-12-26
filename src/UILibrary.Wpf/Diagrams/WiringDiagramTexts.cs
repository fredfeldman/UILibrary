using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace UILibrary.Wpf.Diagrams;

// Text blocks: drawing them, setting their width with the mouse, and typing in them on the drawing.
public partial class WiringDiagramSurface
{
    private TextBox? _editor;
    private DiagramText? _edited; // with an empty id while the text is new
    private WiringDocument? _editedIn;

    internal TextBox? TextEditor => _editor;

    internal DiagramText? TextAt(Point point) => State.Texts.FindLast(t => t.Bounds.Contains(point));

    private DiagramText? SelectedText => _owner?.Selection.Text is { } text ? State.Texts.Find(t => t.Id == text.Id) : null;

    // The handle at the right edge of the selected text.
    private bool IsOnWidthHandle(Point point) => _editor is null && !IsReadOnly && SelectedText is { } text && (HandleOf(text) - point).Length <= Math.Max(6, 7 / Zoom);

    private static Point HandleOf(DiagramText text) => new(text.Bounds.Right + 4, text.Bounds.Top + text.Bounds.Height / 2);

    private double DraggedWidth(DiagramText text, double by)
    {
        var right = text.Position.X + text.Bounds.Width + by;
        if (_owner!.Document.SnapToGrid) right = _owner.Document.Snap(new Point(right, 0)).X;
        return Math.Clamp(right - text.Position.X, DiagramText.MinWidth, DiagramText.MaxWidth);
    }

    private void PreviewWidth(double by)
    {
        var state = _owner!.Document.State;
        if (_owner.Selection.Text is not { } text) return;
        _preview = state with { Texts = state.Texts.Replace(text, text with { Width = DraggedWidth(text, by) }) };
        InvalidateVisual();
    }

    private void DrawText(DrawingContext context, DiagramText text, bool selected)
    {
        if (_editor is not null && text.Id == _edited!.Id) return;
        var bounds = text.Bounds;
        if (text.HasFrame) context.DrawRectangle(Background, new Pen(DeviceStroke, 1), bounds);
        context.DrawText(text.Format(TextBrush), bounds.TopLeft + new Vector(DiagramText.PaddingX, DiagramText.PaddingY));
        if (!selected) return;
        context.DrawRoundedRectangle(SelectionFill, new Pen(SelectionBrush, 1.5), Rect.Inflate(bounds, 4, 4), 5, 5);
        if (_owner!.Selection.Count == 1 && !IsReadOnly) context.DrawEllipse(Background, new Pen(SelectionBrush, 1.5), HandleOf(text), 4, 4);
    }

    // ---- Typing ----

    /// <summary>Opens a new, empty text where the user clicked, or as wide as the user dragged.</summary>
    internal void NewText(Point from, Point to)
    {
        var width = Math.Abs(to.X - from.X);
        var corner = _owner!.Document.Snap(new Point(Math.Min(from.X, to.X), Math.Min(from.Y, to.Y)));
        EditText(new DiagramText("", "", corner) { Width = width < 2 * DiagramText.MinWidth ? null : Math.Min(width, DiagramText.MaxWidth) });
    }

    internal void EditText(DiagramText text)
    {
        EndTextEdit();
        CancelDrag();
        (_edited, _editedIn) = (text, _owner!.Document);
        _editor = new TextBox
        {
            Text = text.Text, AcceptsReturn = true, MaxLength = DiagramText.MaxLength, FontFamily = DiagramText.Font, FontSize = text.FontSize,
            FontWeight = text.IsBold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = text.Width is null ? TextWrapping.NoWrap : TextWrapping.Wrap,
            MinWidth = text.Width ?? 120, MaxWidth = text.Width ?? double.PositiveInfinity,
        };
        if (TryFindResource("Ui.Diagram.TextEditor") is Style style) _editor.Style = style;
        System.Windows.Automation.AutomationProperties.SetName(_editor, UiTexts.Get("Text on the drawing"));
        // Not the keyboard focus: that also goes to the text box's own menu, and to another window.
        _editor.LostFocus += (_, _) => EndTextEdit();
        _editor.PreviewKeyDown += OnEditorKey;
        AddVisualChild(_editor);
        ForgetContent();
        InvalidateMeasure();
        _owner!.SetStatus(UiTexts.Get("Type the text  ·  Enter for a new line  ·  Click elsewhere or Ctrl+Enter when done  ·  Esc cancels"));
        _editor.Focus();
        _editor.CaretIndex = text.Text.Length;
    }

    private void OnEditorKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape && (e.Key != Key.Enter || Keyboard.Modifiers != ModifierKeys.Control)) return;
        e.Handled = true;
        EndTextEdit(keep: e.Key != Key.Escape);
        Focus();
    }

    /// <summary>Closes the text that is being typed. An empty text goes away.</summary>
    internal void EndTextEdit(bool keep = true)
    {
        if (_editor is not { } editor || _edited is not { } text || _editedIn is not { } document || _owner is null) return;
        (_editor, _edited, _editedIn) = (null, null, null);
        RemoveVisualChild(editor);
        ForgetContent();
        _owner.SetStatus(null);
        if (!keep) return;
        // Another drawing may be shown by now; the text belongs to the one it was typed on.
        var typed = editor.Text.TrimEnd();
        if (text.Id == "")
        {
            if (typed.Trim() == "") return;
            var added = document.AddText(typed, text.Position, text.Width);
            if (document == _owner.Document) _owner.Select(added.Id);
        }
        else if (typed.Trim() == "") document.Delete([text.Id]);
        else document.UpdateText(text.Id, t => t with { Text = typed });
    }

    protected override int VisualChildrenCount => _editor is null ? 0 : 1;
    protected override Visual GetVisualChild(int index) => _editor is { } editor && index == 0 ? editor : throw new ArgumentOutOfRangeException(nameof(index));

    protected override Size MeasureOverride(Size availableSize)
    {
        _editor?.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return default;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        _editor?.Arrange(new Rect(_editor.DesiredSize));
        return finalSize;
    }

    // Follows the view. Never smaller than its natural size, or a whole sheet in view would leave nothing readable to type in.
    private void PlaceEditor()
    {
        if (_editor is null) return;
        var (at, scale) = (ToView(_edited!.Position), Math.Max(1, Zoom));
        var to = new Matrix(scale, 0, 0, scale, at.X, at.Y);
        if ((_editor.RenderTransform as MatrixTransform)?.Matrix != to) _editor.RenderTransform = new MatrixTransform(to);
    }
}
