using System.Collections;
using System.Collections.Specialized;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;

namespace UILibrary.Wpf.Table;

/// <summary>A column that holds something to work with instead of a value. It is not printed, exported or copied.</summary>
internal interface IToolColumn;

/// <summary>
/// A narrow column with an arrow that opens the details of a row, which are the RowDetailsTemplate of the table: its terminals in a table of their own, for example.
/// Space opens and closes them too.
/// </summary>
public class UiDetailsColumn : DataGridColumn, IPressColumn, IToolColumn
{
    public UiDetailsColumn() => (Width, MinWidth, CanUserSort, CanUserResize, IsReadOnly) = (new DataGridLength(40), 40, false, false, true);

    /// <summary>Property with the collection that the details show. A row where it is empty gets no arrow. Without it, every row has one.</summary>
    public string? ItemsPath { get; set; }

    protected override FrameworkElement GenerateElement(DataGridCell cell, object dataItem)
    {
        var arrow = new DetailsArrow { HasPath = !string.IsNullOrEmpty(ItemsPath), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Focusable = false, Margin = new Thickness(-8, 0, -8, 0) };
        arrow.SetResourceReference(FrameworkElement.StyleProperty, "Ui.Disclosure");
        return arrow;
    }

    /// <summary>Follows the row. Not at once, because the element is not in its cell yet.</summary>
    protected override FrameworkElement GenerateEditingElement(DataGridCell cell, object dataItem) => GenerateElement(cell, dataItem);

    void IPressColumn.Press(DataGridCell cell) => (cell.Content as DetailsArrow)?.Press();

    /// <summary>Stays closed while there is nothing to open.</summary>
    internal bool HasDetails(object item) => string.IsNullOrEmpty(ItemsPath) || DetailsArrow.HasAny(CellReader.At(ItemsPath, CultureInfo.InvariantCulture).Value(item));
}

/// <summary>The arrow of a <see cref="UiDetailsColumn"/>.</summary>
internal sealed class DetailsArrow : ToggleButton
{
    private static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
        "Source", typeof(object), typeof(DetailsArrow), new PropertyMetadata(null, (d, e) =>
        {
            var arrow = (DetailsArrow)d;
            if (e.OldValue is INotifyCollectionChanged old) CollectionChangedEventManager.RemoveHandler(old, arrow.OnSourceChanged);
            if (e.NewValue is INotifyCollectionChanged now) CollectionChangedEventManager.AddHandler(now, arrow.OnSourceChanged);
            arrow.Update();
        }));

    private DataGridCell? _cell;

    public DetailsArrow()
    {
        DataContextChanged += (_, _) => Update();
        Loaded += (_, _) =>
        {
            for (DependencyObject? node = this; node is not null && _cell is null; node = VisualTreeHelper.GetParent(node)) _cell = node as DataGridCell;
            if (Column?.ItemsPath is { Length: > 0 } path && DataContext != CollectionView.NewItemPlaceholder) SetBinding(SourceProperty, new Binding(path) { Mode = BindingMode.OneWay });
            SetBinding(IsCheckedProperty, new Binding
            {
                RelativeSource = new(RelativeSourceMode.FindAncestor, typeof(DataGridRow), 1), Path = new(DataGridRow.DetailsVisibilityProperty), Mode = BindingMode.OneWay, Converter = new OpenConverter(),
            });
            Update();
        };
        Checked += (_, _) => Update();
        Unchecked += (_, _) => Update();
    }

    public bool HasPath { get; init; }
    private UiDetailsColumn? Column => _cell?.Column as UiDetailsColumn;

    public static bool HasAny(object? value) => value switch { null => false, ICollection list => list.Count > 0, IEnumerable items => items.Cast<object>().Any(), _ => true };

    public void Press()
    {
        if (IsVisible) OnToggle();
    }

    protected override void OnToggle()
    {
        for (DependencyObject? node = this; node is not null; node = VisualTreeHelper.GetParent(node))
            if (node is UiTable table)
            {
                table.SetDetailsOpen(DataContext, !table.HasOpenDetails(DataContext));
                return;
            }
    }

    private void OnSourceChanged(object? sender, NotifyCollectionChangedEventArgs e) => Update();

    private void Update()
    {
        Visibility = DataContext != CollectionView.NewItemPlaceholder && (!HasPath || HasAny(GetValue(SourceProperty))) ? Visibility.Visible : Visibility.Hidden;
        AutomationProperties.SetName(this, IsChecked == true ? UiTexts.Get("Close details") : UiTexts.Get("Open details"));
    }

    private sealed class OpenConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is Visibility.Visible;
        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}

/// <summary>The details of a row. In a table with a <see cref="UiDetailsColumn"/> they are as wide as the part of the table in view, so that a table in them can share out its width.</summary>
internal sealed class TableDetailsPresenter : DataGridDetailsPresenter
{
    public TableDetailsPresenter() => Loaded += (_, _) =>
    {
        DependencyObject? node = this;
        while (node is not null and not DataGrid) node = VisualTreeHelper.GetParent(node);
        if (node is UiTable table) SetBinding(WidthProperty, new Binding { Source = table, Path = new(UiTable.DetailsWidthProperty), Mode = BindingMode.OneWay });
    };
}
