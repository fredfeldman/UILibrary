using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;

namespace UILibrary.Wpf.Table;

public enum SummaryKind { None, Sum, Average, Count, Min, Max }

/// <summary>Attached options for any DataGrid column.</summary>
public static class UiColumn
{
    /// <summary>Aggregate shown in the summary row, over the rows that pass the filters.</summary>
    public static readonly DependencyProperty SummaryProperty = DependencyProperty.RegisterAttached(
        "Summary", typeof(SummaryKind), typeof(UiColumn), new PropertyMetadata(SummaryKind.None));
    /// <summary>Format of the summary value. Defaults to the column binding's StringFormat.</summary>
    public static readonly DependencyProperty SummaryFormatProperty = DependencyProperty.RegisterAttached(
        "SummaryFormat", typeof(string), typeof(UiColumn), new PropertyMetadata(null));
    public static readonly DependencyProperty AllowFilterProperty = DependencyProperty.RegisterAttached(
        "AllowFilter", typeof(bool), typeof(UiColumn), new PropertyMetadata(true));
    /// <summary>Alignment of the header and summary. UiNumberColumn sets it to Right.</summary>
    public static readonly DependencyProperty AlignmentProperty = DependencyProperty.RegisterAttached(
        "Alignment", typeof(HorizontalAlignment), typeof(UiColumn), new PropertyMetadata(HorizontalAlignment.Left));

    /// <summary>Name of the column in saved layouts and in filter rules. Without it, the property that the column shows, or else its header.</summary>
    public static readonly DependencyProperty IdProperty = DependencyProperty.RegisterAttached(
        "Id", typeof(string), typeof(UiColumn), new PropertyMetadata(null));

    /// <summary>Heading over this column and its neighbors with the same one, such as "From" over Device and Terminal.</summary>
    public static readonly DependencyProperty BandProperty = DependencyProperty.RegisterAttached(
        "Band", typeof(string), typeof(UiColumn), new PropertyMetadata(null));

    public static void SetBand(DependencyObject d, string? value) => d.SetValue(BandProperty, value);
    public static string? GetBand(DependencyObject d) => (string?)d.GetValue(BandProperty);
    public static void SetId(DependencyObject d, string? value) => d.SetValue(IdProperty, value);
    public static string? GetId(DependencyObject d) => (string?)d.GetValue(IdProperty);
    public static void SetSummary(DependencyObject d, SummaryKind value) => d.SetValue(SummaryProperty, value);
    public static SummaryKind GetSummary(DependencyObject d) => (SummaryKind)d.GetValue(SummaryProperty);
    public static void SetSummaryFormat(DependencyObject d, string? value) => d.SetValue(SummaryFormatProperty, value);
    public static string? GetSummaryFormat(DependencyObject d) => (string?)d.GetValue(SummaryFormatProperty);
    public static void SetAllowFilter(DependencyObject d, bool value) => d.SetValue(AllowFilterProperty, value);
    public static bool GetAllowFilter(DependencyObject d) => (bool)d.GetValue(AllowFilterProperty);
    public static void SetAlignment(DependencyObject d, HorizontalAlignment value) => d.SetValue(AlignmentProperty, value);
    public static HorizontalAlignment GetAlignment(DependencyObject d) => (HorizontalAlignment)d.GetValue(AlignmentProperty);

    // Set on columns by UiTable and mirrored onto their headers, where the header template reads them.
    public static readonly DependencyProperty CanFilterProperty = DependencyProperty.RegisterAttached(
        "CanFilter", typeof(bool), typeof(UiColumn), new PropertyMetadata(false));
    public static readonly DependencyProperty IsFilteredProperty = DependencyProperty.RegisterAttached(
        "IsFiltered", typeof(bool), typeof(UiColumn), new PropertyMetadata(false));

    public static bool GetCanFilter(DependencyObject d) => (bool)d.GetValue(CanFilterProperty);
    internal static void SetCanFilter(DependencyObject d, bool value) => d.SetValue(CanFilterProperty, value);
    public static bool GetIsFiltered(DependencyObject d) => (bool)d.GetValue(IsFilteredProperty);
    internal static void SetIsFiltered(DependencyObject d, bool value) => d.SetValue(IsFilteredProperty, value);

    /// <summary>Set by the header style: copies Alignment, CanFilter and IsFiltered from the header's column.</summary>
    public static readonly DependencyProperty MirrorColumnProperty = DependencyProperty.RegisterAttached(
        "MirrorColumn", typeof(bool), typeof(UiColumn), new PropertyMetadata(false, OnMirrorColumnChanged));
    public static void SetMirrorColumn(DependencyObject d, bool value) => d.SetValue(MirrorColumnProperty, value);
    public static bool GetMirrorColumn(DependencyObject d) => (bool)d.GetValue(MirrorColumnProperty);

    private static void OnMirrorColumnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not DataGridColumnHeader header || e.NewValue is not true) return;
        // DataGridColumnHeader.Column raises no change event; it is set by the time the header has loaded.
        header.Loaded += (_, _) => Mirror(header);
        if (header.IsLoaded) Mirror(header);
        // A page that is printed without being shown never loads.
        header.SizeChanged += (_, _) => { if (!header.IsLoaded) Mirror(header); };
    }

    private static void Mirror(DataGridColumnHeader header)
    {
        if (header.Column is not { } column) return;
        foreach (var property in new[] { AlignmentProperty, CanFilterProperty, IsFilteredProperty })
            header.SetBinding(property, new Binding { Source = column, Path = new PropertyPath(property), Mode = BindingMode.OneWay });
    }

    /// <summary>
    /// Set by the DataGrid style. DataGrid columns ignore implicit styles for their cell content, so the
    /// themed element styles are assigned to every column that has none of its own.
    /// </summary>
    public static readonly DependencyProperty AutoStyleProperty = DependencyProperty.RegisterAttached(
        "AutoStyle", typeof(bool), typeof(UiColumn), new PropertyMetadata(false, OnAutoStyleChanged));
    public static void SetAutoStyle(DependencyObject d, bool value) => d.SetValue(AutoStyleProperty, value);
    public static bool GetAutoStyle(DependencyObject d) => (bool)d.GetValue(AutoStyleProperty);

    private static void OnAutoStyleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not DataGrid grid || e.NewValue is not true) return;
        foreach (var column in grid.Columns) ApplyStyles(grid, column);
        grid.Columns.CollectionChanged += (_, args) =>
        {
            if (args.Action is NotifyCollectionChangedAction.Add or NotifyCollectionChangedAction.Replace)
                foreach (DataGridColumn column in args.NewItems!) ApplyStyles(grid, column);
        };
    }

    private static void ApplyStyles(DataGrid grid, DataGridColumn column)
    {
        void Set(DependencyProperty property, string key)
        {
            if (column.ReadLocalValue(property) == DependencyProperty.UnsetValue && grid.TryFindResource(key) is Style style)
                column.SetValue(property, style);
        }
        switch (column)
        {
            case DataGridTextColumn:
                Set(DataGridBoundColumn.ElementStyleProperty, "Ui.Table.Text");
                Set(DataGridBoundColumn.EditingElementStyleProperty, "Ui.Table.EditText");
                break;
            case DataGridCheckBoxColumn:
                Set(DataGridBoundColumn.ElementStyleProperty, "Ui.Table.CheckBox");
                Set(DataGridBoundColumn.EditingElementStyleProperty, "Ui.Table.EditCheckBox");
                break;
            case DataGridComboBoxColumn:
                Set(DataGridComboBoxColumn.EditingElementStyleProperty, "Ui.Table.EditComboBox");
                break;
        }
    }
}
