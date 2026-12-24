using System.Windows;
using System.Windows.Controls;

namespace UILibrary.Wpf.Table;

/// <summary>Headings over neighboring columns with the same <c>UiColumn.Band</c>. Part of the template of a <see cref="UiTable"/>, and without a height when no column has a band.</summary>
public class UiTableBandRow : UiTableStrip
{
    private const double Gap = 6;

    // The columns of each heading, in the order of the children.
    private List<(string Band, List<DataGridColumn> Columns)> _bands = [];

    private protected override void AddTo(ref HashCode stamp, DataGridColumn column) => stamp.Add(UiColumn.GetBand(column));

    /// <summary>Neighbors with the same band. The edge of the frozen columns parts them, because one side scrolls away.</summary>
    private List<(string Band, List<DataGridColumn> Columns)> FindBands()
    {
        var bands = new List<(string Band, List<DataGridColumn> Columns)>();
        string? last = null;
        var wasFrozen = false;
        foreach (var column in Table!.Columns.Where(c => c.Visibility == Visibility.Visible).OrderBy(c => c.DisplayIndex))
        {
            var band = UiColumn.GetBand(column);
            var isFrozen = column.DisplayIndex < Table.FrozenColumnCount;
            if (!string.IsNullOrEmpty(band))
            {
                if (band != last || isFrozen != wasFrozen) bands.Add((band, []));
                bands[^1].Columns.Add(column);
            }
            (last, wasFrozen) = (band, isFrozen);
        }
        return bands;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        // A page that is printed without being shown never loads.
        Attach();
        if (Table is null) return default;
        var bands = FindBands();
        if (!bands.Select(b => b.Band).SequenceEqual(_bands.Select(b => b.Band)))
        {
            Children.Clear();
            foreach (var (band, _) in bands)
            {
                var text = new TextBlock { Text = band, HorizontalAlignment = HorizontalAlignment.Center, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
                text.SetResourceReference(TextBlock.ForegroundProperty, "Ui.Brush.TextSecondary");
                var heading = new Border { Child = text, Padding = new Thickness(4, 7, 4, 5), BorderThickness = new Thickness(0, 0, 0, 1) };
                heading.SetResourceReference(Border.BorderBrushProperty, "Ui.Brush.BorderStrong");
                Children.Add(heading);
            }
        }
        _bands = bands;
        double height = 0;
        for (var i = 0; i < bands.Count; i++)
        {
            Children[i].Measure(new Size(Math.Max(0, bands[i].Columns.Sum(c => c.ActualWidth) - 2 * Gap), double.PositiveInfinity));
            height = Math.Max(height, Children[i].DesiredSize.Height);
        }
        // The table decides the width.
        return new Size(0, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Table is null) return finalSize;
        var (places, frozenEdge) = FindPlaces();
        for (var i = 0; i < _bands.Count && i < Children.Count; i++)
        {
            var own = places.Where(p => _bands[i].Columns.Contains(p.Column)).ToList();
            if (own.Count == 0) Children[i].Arrange(default);
            else Arrange(Children[i], own[0].Left + Gap, own.Sum(p => p.Width) - 2 * Gap, finalSize.Height, own[0].IsFrozen, frozenEdge);
        }
        return finalSize;
    }
}
