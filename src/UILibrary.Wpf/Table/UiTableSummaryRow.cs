using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace UILibrary.Wpf.Table;

/// <summary>Summary cells lined up with the columns of the UiTable whose template contains this element.</summary>
public class UiTableSummaryRow : UiTableStrip
{
    private const double CellPadding = 12;

    private readonly Dictionary<DataGridColumn, TextBlock> _cells = [];

    private protected override void OnAttached(UiTable table)
    {
        table.SummariesChanged += Rebuild;
        Rebuild();
    }

    private protected override void OnDetached(UiTable table) => table.SummariesChanged -= Rebuild;

    private protected virtual IReadOnlyList<SummaryCell> Summaries() => Table!.Summaries;

    /// <summary>How far the strip itself scrolls sideways, which its parts then must not do again.</summary>
    private protected virtual double Offset => 0;

    /// <summary>Where the text to the left of the cells ends, which they must not cover.</summary>
    private protected virtual double CaptionEnd => double.NegativeInfinity;

    private protected void Rebuild()
    {
        Children.Clear();
        _cells.Clear();
        foreach (var summary in Summaries())
        {
            var cell = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            Typography.SetNumeralAlignment(cell, FontNumeralAlignment.Tabular);
            if (summary.Caption.Length > 0)
            {
                var caption = new Run(summary.Caption + "  ");
                caption.SetResourceReference(TextElement.ForegroundProperty, "Ui.Brush.TextMuted");
                cell.Inlines.Add(caption);
            }
            cell.Inlines.Add(new Run(summary.Text) { FontWeight = FontWeights.SemiBold });
            cell.TextAlignment = UiColumn.GetAlignment(summary.Column) == HorizontalAlignment.Right
                ? TextAlignment.Right : TextAlignment.Left;
            _cells[summary.Column] = cell;
            Children.Add(cell);
            // Read out as one text, and there for the user when the column is too narrow.
            cell.ToolTip = $"{summary.Caption} {summary.Text}".Trim();
        }
        InvalidateMeasure();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        // A page that is printed without being shown never loads.
        Attach();
        double height = 0;
        foreach (var (column, cell) in _cells)
        {
            cell.Measure(new Size(Math.Max(0, column.ActualWidth - 2 * CellPadding), double.PositiveInfinity));
            height = Math.Max(height, cell.DesiredSize.Height);
        }
        // The table decides the width; asking for any would make a small table scroll.
        return new Size(0, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Table is null) return finalSize;
        var (places, frozenEdge) = FindPlaces();
        foreach (var place in places)
            if (_cells.TryGetValue(place.Column, out var cell))
            {
                var (left, right) = (place.Left + CellPadding, place.Left + place.Width - CellPadding);
                if (CaptionEnd > left)
                {
                    // Not at all rather than cut off by the name of the group, which could be read as another number.
                    if (right - CaptionEnd < cell.DesiredSize.Width)
                    {
                        cell.Arrange(new Rect(0, 0, 0, 0));
                        continue;
                    }
                    left = CaptionEnd;
                }
                Arrange(cell, Offset + left, right - left, finalSize.Height, place.IsFrozen, Offset + frozenEdge);
            }
        foreach (var (column, cell) in _cells)
            if (column.Visibility != Visibility.Visible) cell.Arrange(new Rect(0, 0, 0, 0));
        return finalSize;
    }
}
