using System.Collections;
using System.ComponentModel;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Reports;

/// <summary>Copies a table and its columns for paper, because a column can belong to one table only.</summary>
internal static class TableCopy
{
    private static readonly DependencyProperty[] TableProperties =
    [
        DataGrid.RowHeightProperty, DataGrid.MinRowHeightProperty, DataGrid.RowStyleProperty, DataGrid.CellStyleProperty, DataGrid.ColumnHeaderStyleProperty,
        DataGrid.ColumnHeaderHeightProperty, DataGrid.GridLinesVisibilityProperty, ItemsControl.AlternationCountProperty, DataGrid.ColumnWidthProperty,
        DataGrid.MinColumnWidthProperty, DataGrid.MaxColumnWidthProperty, UiTable.EmptyTextProperty, UiTable.ShowGroupSummariesProperty, FrameworkElement.LanguageProperty, FrameworkElement.FlowDirectionProperty,
    ];

    // State of the table on screen. The width is set by the report.
    private static readonly DependencyProperty[] Skipped =
        [DataGridColumn.DisplayIndexProperty, DataGridColumn.SortDirectionProperty, DataGridColumn.WidthProperty, UiColumn.CanFilterProperty, UiColumn.IsFilteredProperty];

    /// <summary>A table without columns and rows that shows only what belongs on paper.</summary>
    public static UiTable Create(UiTable source)
    {
        // A page of a tree list takes the indents from the tree.
        var copy = source is UiTreeList tree ? new UiTreeList { Original = tree } : new UiTable();
        (copy.ShowToolbar, copy.ShowFooter, copy.AllowFiltering, copy.AutoGenerateColumns, copy.IsReadOnly, copy.CanUserAddRows) = (false, false, false, false, true, false);
        copy.HeadersVisibility = source.HeadersVisibility & DataGridHeadersVisibility.Column;
        (copy.EnableRowVirtualization, copy.EnableColumnVirtualization) = (false, false);
        (copy.VerticalScrollBarVisibility, copy.HorizontalScrollBarVisibility) = (ScrollBarVisibility.Disabled, ScrollBarVisibility.Disabled);
        copy.FormatSource = source;
        copy.DataContext = source.DataContext;
        VirtualizingPanel.SetIsVirtualizing(copy, false);
        foreach (var property in TableProperties)
            if (source.ReadLocalValue(property) is { } value && value != DependencyProperty.UnsetValue && value is not Expression) copy.SetValue(property, value);
        copy.SetResourceReference(PrintGroupStyleProperty, "Ui.Table.PrintGroup");
        return copy;
    }

    // Group headings without the button to close a group and without a count, which would be that of one page.
    private static readonly DependencyProperty PrintGroupStyleProperty = DependencyProperty.RegisterAttached(
        "PrintGroupStyle", typeof(Style), typeof(TableCopy), new PropertyMetadata(null, (d, e) =>
        {
            var table = (UiTable)d;
            table.GroupStyle.Clear();
            if (e.NewValue is Style style) table.GroupStyle.Add(new GroupStyle { ContainerStyle = style });
        }));

    /// <summary>Works for the app's own column types too: copies what is set on the column, its bindings and its lists.</summary>
    public static DataGridColumn Create(DataGridColumn source)
    {
        var type = source.GetType();
        if (type.GetConstructor(Type.EmptyTypes) is null)
            throw new InvalidOperationException($"A report cannot copy a column of type {type.Name}, because it has no public constructor without parameters.");
        var copy = (DataGridColumn)Activator.CreateInstance(type)!;
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            // The properties of DataGridColumn itself are dependency properties, copied below.
            if (property.GetIndexParameters().Length > 0 || property.DeclaringType!.IsAssignableFrom(typeof(DataGridColumn)) || property.GetMethod is not { IsPublic: true }) continue;
            if (DependencyPropertyDescriptor.FromName(property.Name, type, type) is not null) continue;
            if (property.SetMethod is { IsPublic: true }) property.SetValue(copy, property.GetValue(source));
            else if (property.GetValue(source) is IList { IsReadOnly: false } from && property.GetValue(copy) is IList { IsReadOnly: false } to && !ReferenceEquals(from, to))
            {
                to.Clear();
                foreach (var item in from) to.Add(item);
            }
        }
        var values = source.GetLocalValueEnumerator();
        while (values.MoveNext())
        {
            var (property, value) = (values.Current.Property, values.Current.Value);
            if (property.ReadOnly || Skipped.Contains(property)) continue;
            if (BindingOperations.GetBindingBase(source, property) is { } binding) BindingOperations.SetBinding(copy, property, binding);
            else if (value is not Expression) copy.SetValue(property, value);
        }
        copy.SetValue(RowFormat.OriginalProperty, source);
        if (source is UiChangeColumn change) ((UiChangeColumn)copy).Table = change.Table;
        // An element can be in one place only, so a heading made of elements becomes its text.
        if (copy.Header is Visual) copy.Header = (copy.Header as TextBlock)?.Text;
        copy.Width = new DataGridLength(source.Width.Value, source.Width.UnitType);
        return copy;
    }
}
