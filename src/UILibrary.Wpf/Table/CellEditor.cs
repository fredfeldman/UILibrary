using System.Collections;
using System.ComponentModel;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Table;

/// <summary>A column whose cells show another text than that of their value.</summary>
internal interface ITextColumn
{
    /// <summary>Whether <see cref="TextOf"/> goes before the format of the binding.</summary>
    bool HasOwnText { get; }
    string TextOf(object? value, CultureInfo culture);
    /// <summary>False when the text names no value of the column.</summary>
    bool TryParse(string text, Type type, CultureInfo culture, out object? value);
}

/// <summary>Writes values and typed text straight into the property behind a column, without creating cells.</summary>
internal sealed class CellEditor
{
    private readonly string[] _steps;
    private readonly Binding _binding;
    private readonly CultureInfo _culture;
    private readonly ChoiceLookup? _choices;
    private readonly Dictionary<(Type Type, int Step), PropertyDescriptor?> _properties = [];

    private CellEditor(DataGridColumn column, Binding binding, CultureInfo culture)
    {
        (Column, _binding, _culture, _steps) = (column, binding, culture, binding.Path.Path.Split('.'));
        if (column is DataGridComboBoxColumn { ItemsSource: { } items } combo)
            _choices = new ChoiceLookup(items, combo.DisplayMemberPath, combo.SelectedValueBinding is null ? null : combo.SelectedValuePath, culture);
    }

    public DataGridColumn Column { get; }

    /// <summary>Null when nothing can be written through the column.</summary>
    /// <param name="always">Also for a column that the user may not edit, to take back an earlier edit.</param>
    public static CellEditor? For(DataGridColumn column, CultureInfo culture, bool always = false)
    {
        if (column is UiSparklineColumn || BindingOf(column) is not { Path.Path: { Length: > 0 } path } binding) return null;
        if (path.IndexOfAny(['[', '(', '/']) >= 0) return null;
        if (!always && (column.IsReadOnly || binding.Mode is BindingMode.OneWay or BindingMode.OneTime)) return null;
        return new CellEditor(column, binding, binding.ConverterCulture ?? culture);
    }

    internal static Binding? BindingOf(DataGridColumn column) => (column as DataGridBoundColumn)?.Binding as Binding
        ?? (column as DataGridComboBoxColumn)?.SelectedValueBinding as Binding
        ?? (column as DataGridComboBoxColumn)?.SelectedItemBinding as Binding;

    public bool CanWrite(object row) => Locate(row) is ({ }, { IsReadOnly: false });

    public Type? TypeOf(object row) => Locate(row).Property?.PropertyType;

    public object? Get(object row)
    {
        var (owner, property) = Locate(row);
        return owner is null || property?.GetValue(owner) is not { } value || value is DBNull ? null : value;
    }

    /// <summary>Whatever the setter throws comes through.</summary>
    public void Set(object row, object? value)
    {
        var (owner, property) = Locate(row);
        if (owner is null || property is null) throw new InvalidOperationException("There is nothing to write to");
        // A row of a DataTable has its own empty value.
        property.SetValue(owner, value is null && owner is System.Data.DataRowView ? DBNull.Value : value);
    }

    /// <summary>The value that a text stands for, as when the user types it. The error is null when it is a value of the property.</summary>
    public (object? Value, string? Error) Parse(object row, string text)
    {
        if (TypeOf(row) is not { } declared) return (null, UiTexts.Get("There is nothing to write to"));
        if (_binding.Converter is { } converter)
        {
            try
            {
                var back = converter.ConvertBack(text, declared, _binding.ConverterParameter, _culture);
                if (back == DependencyProperty.UnsetValue || back == Binding.DoNothing) return (null, UiTexts.Fill($"“{text}” does not fit here"));
                return Check(back, text, declared);
            }
            catch (Exception e) when (e is not OutOfMemoryException) { return (null, e.GetBaseException().Message); }
        }
        var type = Nullable.GetUnderlyingType(declared) ?? declared;
        if (text.Trim().Length == 0 && type != typeof(string)) return Empty(row);
        if (Column is ITextColumn own) return own.TryParse(text, declared, _culture, out var value) ? Check(value, text, declared) : (null, UiTexts.Fill($"“{text}” is no choice of this column"));
        if (_choices is not null) return _choices.TryFind(text, out var chosen) ? Check(chosen, text, declared) : (null, UiTexts.Fill($"“{text}” is no choice of this column"));
        return TryConvert(text, type, _binding.StringFormat, _culture, out var converted) ? Check(converted, text, declared) : (null, UiTexts.Fill($"“{text}” does not fit here"));
    }

    /// <summary>As <see cref="Parse"/>, for a value of a spreadsheet, whose numbers and dates need no text in between.</summary>
    public (object? Value, string? Error) Accept(object row, object value)
    {
        var text = value is DateTime { TimeOfDay.Ticks: 0 } day ? day.ToString("d", _culture) : Convert.ToString(value, _culture) ?? "";
        if (value is string || _binding.Converter is not null || Column is ITextColumn || _choices is not null || TypeOf(row) is not { } declared) return Parse(row, text);
        var type = Nullable.GetUnderlyingType(declared) ?? declared;
        if (type.IsInstanceOfType(value)) return Check(value, text, declared);
        object? fitting = value switch
        {
            double number when type == typeof(float) => (float)number,
            double number when IsNumber(type) && Math.Abs(number) < 1e28 => TryFit((decimal)number, type, out var fit) ? fit : null,
            DateTime time when type == typeof(DateOnly) && time.TimeOfDay == TimeSpan.Zero => DateOnly.FromDateTime(time),
            DateTime time when type == typeof(DateTimeOffset) => new DateTimeOffset(time),
            TimeOnly time when type == typeof(TimeSpan) => time.ToTimeSpan(),
            _ => null,
        };
        return fitting is null ? Parse(row, text) : Check(fitting, text, declared);
    }

    /// <summary>What an emptied cell has.</summary>
    public (object? Value, string? Error) Empty(object row)
    {
        if (TypeOf(row) is not { } type) return (null, UiTexts.Get("There is nothing to write to"));
        if (type == typeof(string)) return Check("", "", type);
        if (type == typeof(bool)) return Check(false, "", type);
        return type.IsValueType && Nullable.GetUnderlyingType(type) is null && row is not System.Data.DataRowView
            ? (null, UiTexts.Get("This cannot be empty")) : Check(null, "", type);
    }

    /// <summary>Runs the rules of the binding that look at a value before it is written.</summary>
    public (object? Value, string? Error) Check(object? value, string text, Type? type = null)
    {
        // Only a converter of the app can have made this.
        if (_binding.Converter is not null && value is null && type is { IsValueType: true } && Nullable.GetUnderlyingType(type) is null) return (null, UiTexts.Get("This cannot be empty"));
        foreach (var rule in _binding.ValidationRules)
        {
            if (rule.ValidationStep is not (ValidationStep.RawProposedValue or ValidationStep.ConvertedProposedValue)) continue;
            var result = rule.Validate(rule.ValidationStep == ValidationStep.RawProposedValue ? text : value, _culture);
            if (!result.IsValid) return (null, result.ErrorContent?.ToString() is { Length: > 0 } error ? error : UiTexts.Fill($"“{text}” does not fit here"));
        }
        return (value, null);
    }

    /// <summary>What the object itself says about the value it has now.</summary>
    public string? ErrorOf(object row)
    {
        var (owner, property) = Locate(row);
        if (owner is null || property is null) return null;
        if ((_binding.ValidatesOnDataErrors || _binding.ValidationRules.OfType<DataErrorValidationRule>().Any())
            && owner is IDataErrorInfo info && info[property.Name] is { Length: > 0 } error) return error;
        if (_binding.ValidatesOnNotifyDataErrors && owner is INotifyDataErrorInfo { HasErrors: true } notify
            && notify.GetErrors(property.Name) is IEnumerable errors) return errors.Cast<object?>().FirstOrDefault(e => e is not null)?.ToString();
        return null;
    }

    private (object? Owner, PropertyDescriptor? Property) Locate(object row)
    {
        object? owner = row;
        for (var i = 0; ; i++)
        {
            if (owner is null or DBNull) return default;
            var key = (owner.GetType(), i);
            PropertyDescriptor? property;
            // Rows such as DataRowView describe their own properties, per instance.
            if (owner is ICustomTypeDescriptor) property = TypeDescriptor.GetProperties(owner).Find(_steps[i], false);
            else if (!_properties.TryGetValue(key, out property)) _properties[key] = property = TypeDescriptor.GetProperties(owner).Find(_steps[i], false);
            if (property is null) return default;
            if (i == _steps.Length - 1) return (owner, property);
            owner = property.GetValue(owner);
        }
    }

    // ---- Text to value ----

    internal static bool IsNumber(Type? type) => (type is null ? null : Nullable.GetUnderlyingType(type) ?? type) is { IsEnum: false } t && Type.GetTypeCode(t) is >= TypeCode.SByte and <= TypeCode.Decimal;

    /// <summary>Reads what a cell shows or what a spreadsheet copies: currency, separators, percent signs and the format's own unit are no obstacle.</summary>
    internal static bool TryConvert(string text, Type type, string? format, CultureInfo culture, out object? value)
    {
        value = null;
        if (type == typeof(string) || type == typeof(object))
        {
            value = text;
            return true;
        }
        text = text.Trim();
        if (type == typeof(bool))
        {
            if (Is("true", "yes", "1", "x")) value = true;
            else if (Is("false", "no", "0")) value = false;
            return value is not null;
        }
        if (type.IsEnum)
        {
            if (!Enum.TryParse(type, text, ignoreCase: true, out var parsed)) return false;
            value = parsed;
            // A number that names nothing parses too.
            return type.IsDefined(typeof(FlagsAttribute), false) || Enum.IsDefined(type, parsed!);
        }
        if (IsNumber(type)) return TryNumber(WithoutUnit(text, format), type, format, culture, out value);
        try
        {
            var converter = TypeDescriptor.GetConverter(type);
            if (!converter.CanConvertFrom(typeof(string))) return false;
            value = converter.ConvertFromString(null, culture, text);
            return value is not null;
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return false; } // converters throw what they like

        bool Is(params string[] words) => words.Contains(text, StringComparer.OrdinalIgnoreCase);
    }

    private static bool TryNumber(string text, Type type, string? format, CultureInfo culture, out object? value)
    {
        value = null;
        var percent = format is not null && Regex.IsMatch(format, @"^P\d*$|:P\d*\}", RegexOptions.IgnoreCase);
        if (text.EndsWith(culture.NumberFormat.PercentSymbol, StringComparison.Ordinal)) text = text[..^culture.NumberFormat.PercentSymbol.Length];
        else percent = false;
        if (Type.GetTypeCode(type) is TypeCode.Double or TypeCode.Single)
        {
            if (!NumberText.TryParse(text, NumberStyles.Any, culture, out double real) || !double.IsFinite(real)) return false;
            if (percent) real /= 100;
            if (type == typeof(float) && Math.Abs(real) > float.MaxValue) return false;
            value = type == typeof(float) ? (float)real : real;
            return true;
        }
        return NumberText.TryParse(text, NumberStyles.Any, culture, out decimal number) && TryFit(percent ? number / 100 : number, type, out value);
    }

    /// <summary>Puts a number into a type, unless that would change it.</summary>
    internal static bool TryFit(decimal number, Type type, out object? value)
    {
        value = null;
        if (Type.GetTypeCode(type) is not (TypeCode.Decimal or TypeCode.Double or TypeCode.Single) && number != decimal.Truncate(number)) return false;
        try { value = Convert.ChangeType(number, type, CultureInfo.InvariantCulture); }
        catch (OverflowException) { return false; }
        return true;
    }

    private static string WithoutUnit(string text, string? format)
    {
        if (format is null || Regex.Match(format.StartsWith("{}", StringComparison.Ordinal) ? format[2..] : format, @"^([^{}]*)\{0[^{}]*\}([^{}]*)$") is not { Success: true } parts) return text;
        var (before, after) = (parts.Groups[1].Value.Trim(), parts.Groups[2].Value.Trim());
        if (before != "" && text.StartsWith(before, StringComparison.Ordinal)) text = text[before.Length..];
        if (after != "" && text.EndsWith(after, StringComparison.Ordinal)) text = text[..^after.Length];
        return text.Trim();
    }
}
