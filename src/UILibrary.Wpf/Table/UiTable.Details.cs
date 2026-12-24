using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace UILibrary.Wpf.Table;

// Rows that open.
public partial class UiTable
{
    // NaN lets the details be as wide as they want.
    internal static readonly DependencyProperty DetailsWidthProperty = DependencyProperty.Register("DetailsWidth", typeof(double), typeof(UiTable), new PropertyMetadata(double.NaN));

    // Weak, so that rows that are gone are forgotten.
    private readonly ConditionalWeakTable<object, object> _openDetails = [];
    private ScrollViewer? _viewer;

    /// <summary>After the user or the app opened or closed the details of a row, for an app that reads them only then.</summary>
    public event EventHandler<UiRowEventArgs>? DetailsToggled;

    private UiDetailsColumn? DetailsColumn => Columns.OfType<UiDetailsColumn>().FirstOrDefault();

    /// <summary>Whether <see cref="OpenDetails"/> or the arrow of a <see cref="UiDetailsColumn"/> opened a row.</summary>
    public bool HasOpenDetails(object row) => _openDetails.TryGetValue(row, out _);

    /// <summary>Shows the RowDetailsTemplate below a row, until it is closed again. Does not need a <see cref="UiDetailsColumn"/>.</summary>
    public void OpenDetails(object row) => SetDetailsOpen(row, true);
    public void CloseDetails(object row) => SetDetailsOpen(row, false);

    /// <summary>Opens every row that has details, before filters.</summary>
    public void OpenAllDetails()
    {
        var column = DetailsColumn;
        foreach (var row in AllRows.ToList())
            if (row != CollectionView.NewItemPlaceholder && column?.HasDetails(row) != false) SetDetailsOpen(row, true);
    }

    public void CloseAllDetails()
    {
        foreach (var (row, _) in _openDetails.ToList()) SetDetailsOpen(row, false);
    }

    internal void SetDetailsOpen(object row, bool open)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (HasOpenDetails(row) == open) return;
        if (open) _openDetails.Add(row, row);
        else
        {
            _openDetails.Remove(row);
            // The focus would be lost with a table that goes.
            if (ItemContainerGenerator.ContainerFromItem(row) is DataGridRow { IsKeyboardFocusWithin: true } closing && FindAncestor<DataGridDetailsPresenter>(Keyboard.FocusedElement as DependencyObject) is not null
                && Columns.FirstOrDefault(c => c.Visibility == Visibility.Visible)?.GetCellContent(closing)?.Parent is DataGridCell cell) cell.Focus();
        }
        if (ItemContainerGenerator.ContainerFromItem(row) is DataGridRow container) ShowDetailsOf(container);
        DetailsToggled?.Invoke(this, new UiRowEventArgs(row));
    }

    // Containers are used again for other rows, and the grid keeps only what it knows by itself.
    private void ShowDetailsOf(DataGridRow row)
    {
        if (row.Item is { } item && HasOpenDetails(item)) row.DetailsVisibility = Visibility.Visible;
        else if (row.ReadLocalValue(DataGridRow.DetailsVisibilityProperty) != DependencyProperty.UnsetValue) row.ClearValue(DataGridRow.DetailsVisibilityProperty);
    }

    private void PrepareDetails()
    {
        if (DetailsColumn is null) return;
        SetCurrentValue(RowDetailsVisibilityModeProperty, DataGridRowDetailsVisibilityMode.Collapsed);
        SetCurrentValue(AreRowDetailsFrozenProperty, true);
        ShowDetailsWidth();
    }

    private void ShowDetailsWidth() => SetValue(DetailsWidthProperty, DetailsColumn is not null && _viewer is { ViewportWidth: > 0 and var width } ? width : double.NaN);

    // Tables in the details take the wheel even when they have nothing to scroll.
    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
    {
        base.OnPreviewMouseWheel(e);
        if (e.Handled || _viewer is null || e.OriginalSource is not DependencyObject source || !IsInDetails(source)) return;
        for (DependencyObject? node = source; node is not null && node != this; node = ParentOf(node))
        {
            // The details of a row in a nested table are the business of that table.
            if (node is UiTable inner && inner != this && inner.IsInDetails(source)) return;
            if (node is ScrollViewer { ScrollableHeight: > 0 } viewer && (e.Delta > 0 ? viewer.VerticalOffset > 0 : viewer.VerticalOffset < viewer.ScrollableHeight)) return;
        }
        e.Handled = true;
        _viewer.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = MouseWheelEvent, Source = _viewer });
    }

    /// <summary>Whether something is in the details of one of the rows, which are no cells of this table.</summary>
    private bool IsInDetails(DependencyObject source)
    {
        var inDetails = false;
        for (DependencyObject? node = source; node is not null && node != this; node = ParentOf(node))
            inDetails |= node is DataGridDetailsPresenter;
        return inDetails;
    }
}
