using System.ComponentModel;
using System.Globalization;
using System.Windows.Controls;
using System.Windows.Data;

namespace UILibrary.Wpf.Table;

/// <summary>A column whose text comes from the row as a whole, not from a property.</summary>
internal interface IRowTextColumn
{
    string TextOf(object row);
}

/// <summary>Reads a column's value and display text straight from a row object, without creating cells.</summary>
internal sealed class CellReader
{
    private readonly string[] _steps;
    private readonly Dictionary<(Type Type, int Step), PropertyDescriptor?> _properties = [];
    private readonly string? _format;
    private readonly CultureInfo _culture;

    private readonly ITextColumn? _column;
    private readonly IRowTextColumn? _rowText;

    private CellReader(string path, string? format, CultureInfo culture, ITextColumn? column = null)
    {
        _column = column;
        _steps = path.Split('.');
        _format = format;
        _culture = culture;
    }

    private CellReader(IRowTextColumn column, CultureInfo culture) : this("", null, culture) => _rowText = column;

    /// <summary>Null when the column has no plain property path (indexers, converters-only, template columns).</summary>
    public static CellReader? For(DataGridColumn column, CultureInfo culture)
    {
        // A list is nothing to search, filter or add up.
        if (column is UiSparklineColumn) return null;
        if (column is IRowTextColumn text) return new CellReader(text, culture);
        var binding = (column as DataGridBoundColumn)?.Binding as Binding
            ?? (column as DataGridComboBoxColumn)?.SelectedValueBinding as Binding
            ?? (column as DataGridComboBoxColumn)?.SelectedItemBinding as Binding;
        var path = binding?.Path?.Path;
        if (string.IsNullOrEmpty(path)) path = column.SortMemberPath;
        if (string.IsNullOrEmpty(path) || path.IndexOfAny(['[', '(', '/']) >= 0) return null;
        return new CellReader(path, binding?.StringFormat, binding?.ConverterCulture ?? culture, column is ITextColumn { HasOwnText: true } own ? own : null);
    }

    public static CellReader At(string path, CultureInfo culture) => new(path, null, culture);

    /// <summary>Whether the text says more than the value, such as the name of a choice instead of its key.</summary>
    public bool HasOwnText => _column is not null || _rowText is not null;

    public object? Value(object? item)
    {
        if (_rowText is not null) return item is null ? null : _rowText.TextOf(item);
        for (var i = 0; i < _steps.Length; i++)
        {
            if (item is null or DBNull) return null;
            // Rows such as DataRowView describe their own properties, per instance.
            if (item is ICustomTypeDescriptor)
            {
                item = TypeDescriptor.GetProperties(item).Find(_steps[i], false)?.GetValue(item);
                continue;
            }
            var key = (item.GetType(), i);
            if (!_properties.TryGetValue(key, out var property))
                _properties[key] = property = TypeDescriptor.GetProperties(item).Find(_steps[i], false);
            item = property?.GetValue(item);
        }
        return item is DBNull ? null : item;
    }

    public string Text(object? item) => _column is null ? Format(Value(item)) : _column.TextOf(Value(item), _culture);

    public string Format(object? value, string? format = null)
    {
        if (value is null) return "";
        format ??= _format;
        if (string.IsNullOrEmpty(format)) return Convert.ToString(value, _culture) ?? "";
        return format.Contains('{')
            ? string.Format(_culture, format, value)
            : value is IFormattable formattable ? formattable.ToString(format, _culture) : value.ToString() ?? "";
    }
}
