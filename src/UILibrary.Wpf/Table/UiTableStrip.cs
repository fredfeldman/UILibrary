using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace UILibrary.Wpf.Table;

/// <summary>A row in the template of a <see cref="UiTable"/> whose parts line up with its columns.</summary>
public abstract class UiTableStrip : Panel
{
    private int _layoutStamp;

    private protected UiTableStrip()
    {
        ClipToBounds = true;
        Loaded += (_, _) => Attach();
        Unloaded += (_, _) => Detach();
    }

    private protected UiTable? Table { get; private set; }

    /// <summary>A visible column. Left and FrozenEdge are in this strip: what is left of the edge is covered by the frozen columns.</summary>
    private protected readonly record struct Place(DataGridColumn Column, double Left, double Width, bool IsFrozen);

    private protected void Attach()
    {
        if (Table is not null) return;
        DependencyObject? parent = this;
        while (parent is not null and not UiTable) parent = VisualTreeHelper.GetParent(parent);
        Table = parent as UiTable;
        if (Table is null) return;
        Table.LayoutUpdated += OnTableLayoutUpdated;
        OnAttached(Table);
    }

    private void Detach()
    {
        if (Table is null) return;
        Table.LayoutUpdated -= OnTableLayoutUpdated;
        OnDetached(Table);
        Table = null;
    }

    private protected virtual void OnAttached(UiTable table) { }
    private protected virtual void OnDetached(UiTable table) { }
    private protected virtual void AddTo(ref HashCode stamp, DataGridColumn column) { }

    // Column widths, order and scroll position have no shared change event, so compare them after each layout.
    private void OnTableLayoutUpdated(object? sender, EventArgs e)
    {
        var hash = new HashCode();
        hash.Add(Table!.HorizontalOffset);
        hash.Add(Table.FrozenColumnCount);
        hash.Add(Table.RowHeaderActualWidth);
        foreach (var column in Table.Columns)
        {
            hash.Add(column.ActualWidth);
            hash.Add(column.DisplayIndex);
            hash.Add(column.Visibility);
            AddTo(ref hash, column);
        }
        var stamp = hash.ToHashCode();
        if (stamp == _layoutStamp) return;
        _layoutStamp = stamp;
        InvalidateMeasure();
        InvalidateArrange();
    }

    private protected (List<Place> Places, double FrozenEdge) FindPlaces()
    {
        var places = new List<Place>();
        var x = (Table!.HeadersVisibility & DataGridHeadersVisibility.Row) != 0 ? Table.RowHeaderActualWidth : 0;
        var frozenEdge = x;
        foreach (var column in Table.Columns.Where(c => c.Visibility == Visibility.Visible).OrderBy(c => c.DisplayIndex))
        {
            var isFrozen = column.DisplayIndex < Table.FrozenColumnCount;
            places.Add(new Place(column, isFrozen ? x : x - Table.HorizontalOffset, column.ActualWidth, isFrozen));
            x += column.ActualWidth;
            if (isFrozen) frozenEdge = x;
        }
        return (places, frozenEdge);
    }

    /// <summary>Puts a part in its place, without what would show through the frozen columns.</summary>
    private protected static void Arrange(UIElement part, double left, double width, double height, bool isFrozen, double frozenEdge)
    {
        part.Arrange(new Rect(left, 0, Math.Max(0, width), height));
        part.Clip = !isFrozen && left < frozenEdge ? new RectangleGeometry(new Rect(frozenEdge - left, 0, Math.Max(0, width - (frozenEdge - left)), height)) : null;
    }
}
