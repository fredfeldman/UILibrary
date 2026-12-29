using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Reports;

/// <summary>The values a table shows: its visible columns in their order, and its rows after search, filters and sorting.</summary>
internal sealed record TableData(string Name, IReadOnlyList<string> Headers, IReadOnlyList<string?> Formats, CultureInfo Culture, IReadOnlyList<object?[]> Rows)
{
    /// <param name="table">What to read.</param>
    /// <param name="indent">Puts spaces before the text of a tree list, for a reader who is a person.</param>
    public static TableData Read(UiTable table, bool indent = false)
    {
        var culture = table.Language.GetSpecificCulture();
        var columns = ColumnsOf(table, culture);
        var rows = table.Items.Cast<object>().Where(r => r != CollectionView.NewItemPlaceholder)
            .Select(row => columns.Select(c => Indent(row, c.Column, c.Read(row))).ToArray()).ToList();
        object? Indent(object row, DataGridColumn column, object? value) =>
            indent && value is string text && table is UiTreeList tree && UiTreeList.GetIsTreeColumn(column) ? new string(' ', 3 * tree.LevelOf(row)) + text : value;
        return new TableData(table.Title ?? "Table", [.. columns.Select(c => TitleOf(c.Column))], [.. columns.Select(c => FormatOf(c.Column))], culture, rows);
    }

    /// <summary>The visible columns that hold a value, in their order.</summary>
    public static List<(DataGridColumn Column, Func<object, object?> Read)> ColumnsOf(UiTable table, CultureInfo culture) =>
        [.. table.Columns.Where(c => c.Visibility == Visibility.Visible).OrderBy(c => c.DisplayIndex)
            .Select(c => (Column: c, Read: ReaderOf(c, culture))).Where(c => c.Read is not null).Select(c => (c.Column, c.Read!))];

    // Null for a column that holds no value, such as one with only a button.
    internal static Func<object, object?>? ReaderOf(DataGridColumn column, CultureInfo culture)
    {
        // The user sees the text of a choice or a color, not what the row holds.
        if (column is ITextColumn { HasOwnText: true } or IRowTextColumn && CellReader.For(column, culture) is { } own) return own.Text;
        var isPlain = column is DataGridBoundColumn { Binding: Binding { Converter: null } };
        if (isPlain && CellReader.For(column, culture) is { } reader) return reader.Value;
        if (column is DataGridComboBoxColumn { ItemsSource: { } choices } combo && CellReader.For(column, culture) is { } chosen)
        {
            // The row holds a key or an item; the user sees the item's text.
            Func<object?, object?> Read(string? path) => string.IsNullOrEmpty(path) ? item => item : CellReader.At(path, culture).Value;
            var display = Read(combo.DisplayMemberPath);
            if (combo.SelectedValueBinding is null) return row => display(chosen.Value(row));
            var key = Read(combo.SelectedValuePath);
            var texts = choices.Cast<object>().Where(c => key(c) is not null).DistinctBy(key).ToDictionary(c => key(c)!, display);
            return row => chosen.Value(row) is { } value ? texts.TryGetValue(value, out var text) ? text : value : null;
        }
        // What a converter shows is not what the row holds.
        if (column.ClipboardContentBinding is not null) return column.OnCopyingCellClipboardContent;
        return CellReader.For(column, culture) is { } fallback ? fallback.Value : null;
    }

    public static string? FormatOf(DataGridColumn column) => ((column as DataGridBoundColumn)?.Binding as Binding) is { Converter: null } binding ? binding.StringFormat : null;

    /// <summary>The text of a value that <see cref="ColumnsOf"/> reads.</summary>
    public static string TextOf(object? value, string? format, CultureInfo culture)
    {
        if (format?.StartsWith("{}", StringComparison.Ordinal) == true) format = format[2..];
        return string.IsNullOrEmpty(format) || value is null ? Convert.ToString(value, culture) ?? ""
            : format.Contains('{') ? string.Format(culture, format, value)
            : value is IFormattable formattable ? formattable.ToString(format, culture) : value.ToString() ?? "";
    }

    /// <summary>The header with the band above it, where there is only one line for both.</summary>
    public static string TitleOf(DataGridColumn column) => (UiColumn.GetBand(column), HeaderOf(column)) switch
    {
        (null or "", var header) => header, (var band, "") => band, var (band, header) => $"{band}: {header}",
    };

    public static string HeaderOf(DataGridColumn column) => column.Header switch
    {
        TextBlock text => text.Text, Visual or null => "", var header => header.ToString() ?? "",
    };
}
