using System.Collections;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using System.Windows.Media;

namespace UILibrary.Wpf.Controls;

/// <summary>A row of a <see cref="UiPropertyGrid"/> or a field of a <see cref="UiDataForm"/>, and what an editor template binds to.</summary>
public sealed class UiPropertyItem : INotifyPropertyChanged
{
    private static readonly Dictionary<Type, (decimal? Low, decimal? High)> Numbers = new()
    {
        [typeof(byte)] = (byte.MinValue, byte.MaxValue), [typeof(sbyte)] = (sbyte.MinValue, sbyte.MaxValue),
        [typeof(short)] = (short.MinValue, short.MaxValue), [typeof(ushort)] = (ushort.MinValue, ushort.MaxValue),
        [typeof(int)] = (int.MinValue, int.MaxValue), [typeof(uint)] = (uint.MinValue, uint.MaxValue),
        [typeof(long)] = (long.MinValue, long.MaxValue), [typeof(ulong)] = (ulong.MinValue, ulong.MaxValue),
        [typeof(float)] = default, [typeof(double)] = default, [typeof(decimal)] = default,
    };

    private readonly object _target;
    private readonly PropertyDescriptor _property;
    private readonly bool _canBeNull;

    internal UiPropertyItem(IPropertyHost host, object target, PropertyDescriptor property)
    {
        (Host, _target, _property) = (host, target, property);
        var type = Nullable.GetUnderlyingType(property.PropertyType);
        _canBeNull = type is not null || !property.PropertyType.IsValueType;
        ValueType = type ?? property.PropertyType;
        if (ValueType.IsEnum && !ValueType.IsDefined(typeof(FlagsAttribute), false)) Choices = Enum.GetValues(ValueType);
        if (Numbers.TryGetValue(ValueType, out var limits))
        {
            (Minimum, Maximum) = limits;
            if (property.Attributes.OfType<RangeAttribute>().FirstOrDefault() is { } range)
                (Minimum, Maximum) = (ToNumber(range.Minimum) ?? Minimum, ToNumber(range.Maximum) ?? Maximum);
        }
        IsReadOnly = property.IsReadOnly || host.IsReadOnly || EditorKey == "Text" && ValueType != typeof(string) && !property.Converter.CanConvertFrom(typeof(string));
    }

    /// <summary>Name of the property in the code.</summary>
    public string Name => _property.Name;
    public string DisplayName => _property.DisplayName;
    public string Category => _property.Category;
    /// <summary>Null when the property has none.</summary>
    public string? Description => string.IsNullOrEmpty(_property.Description) ? null : _property.Description;
    /// <summary>Type of the value, without Nullable.</summary>
    public Type ValueType { get; }
    public bool IsReadOnly { get; }
    public bool IsEditable => !IsReadOnly;
    /// <summary>The values of an enum, otherwise null.</summary>
    public IEnumerable? Choices { get; }
    /// <summary>True for a property with the attribute Required.</summary>
    public bool IsRequired => _property.Attributes.OfType<RequiredAttribute>().Any();
    /// <summary>Lowest number, from a Range attribute or the type.</summary>
    public decimal? Minimum { get; }
    public decimal? Maximum { get; }
    /// <summary>Why the last edit was not taken, or what the object says about its value through IDataErrorInfo.
    /// In a <see cref="UiDataForm"/> also what its validation attributes and INotifyDataErrorInfo say.</summary>
    public string? Error { get; private set; }

    /// <summary>The value. A value that the object refuses leaves the old one, and sets <see cref="Error"/>.</summary>
    public object? Value { get => _property.GetValue(_target); set => Set(() => value); }

    /// <summary>The value as text of the current culture.</summary>
    public string Text
    {
        get => Value switch
        {
            null => "",
            string text => text,
            var value when _property.Converter.CanConvertTo(typeof(string)) => _property.Converter.ConvertToString(null, CultureInfo.CurrentCulture, value) ?? "",
            var value => value.ToString() ?? "",
        };
        set
        {
            if (value == Text) return;
            Set(() => ValueType == typeof(string) ? value : value == "" && _canBeNull ? null : _property.Converter.ConvertFromString(null, CultureInfo.CurrentCulture, value));
        }
    }

    /// <summary>The value of a number property. Held between <see cref="Minimum"/> and <see cref="Maximum"/>.</summary>
    public decimal? Number
    {
        get => ToNumber(Value);
        set
        {
            if (value > Maximum) value = Maximum;
            if (value < Minimum) value = Minimum;
            if (value != Number) Set(() => value);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    internal IPropertyHost Host { get; }
    internal bool IsFor(object target) => ReferenceEquals(target, _target);

    /// <summary>Last part of the resource key of the standard editor.</summary>
    internal string EditorKey => Choices is not null ? "Choice"
        : ValueType == typeof(bool) ? "Switch"
        : ValueType == typeof(Color) ? "Color"
        : ValueType == typeof(DateTime) ? "Date"
        : ValueType == typeof(TimeOnly) ? "Time"
        : Numbers.ContainsKey(ValueType) ? "Number"
        : IsLongText ? "Note" : "Text";

    /// <summary>Text of several lines, which only a form shows so.</summary>
    internal bool IsLongText => Host.IsForm && ValueType == typeof(string) && _property.Attributes.OfType<DataTypeAttribute>().Any(a => a.DataType == DataType.MultilineText);

    /// <summary>The last edit was not taken. The value is still the one before.</summary>
    internal bool WasRefused { get; set; }

    /// <summary>Reads the error of the value that the object has now.</summary>
    internal void Check()
    {
        WasRefused = false;
        Error = ReadError();
        PropertyChanged?.Invoke(this, new(nameof(Error)));
    }

    internal void ClearError()
    {
        (WasRefused, Error) = (false, null);
        Refresh();
    }

    private string? ReadError()
    {
        if (_target is IDataErrorInfo info && info[Name] is { Length: > 0 } error) return error;
        if (!Host.IsForm) return null;
        var context = new ValidationContext(_target) { MemberName = Name, DisplayName = DisplayName };
        foreach (var rule in _property.Attributes.OfType<ValidationAttribute>())
            if (rule.GetValidationResult(Value, context) is { } result) return result.ErrorMessage ?? "This value is not valid.";
        return _target is INotifyDataErrorInfo notify ? notify.GetErrors(Name)?.Cast<object>().FirstOrDefault()?.ToString() : null;
    }

    internal void Refresh() => PropertyChanged?.Invoke(this, new(null));

    private void Set(Func<object?> read)
    {
        if (IsReadOnly) return;
        var old = Value;
        var changed = false;
        try
        {
            var value = Fit(read());
            if (!Equals(value, old))
            {
                Host.OnChanging();
                _property.SetValue(_target, value);
                changed = true;
            }
            (WasRefused, Error) = (false, ReadError());
        }
        // Setters and converters are code of the app, and may throw anything.
        catch (Exception e) { (WasRefused, Error) = (true, (e is TargetInvocationException { InnerException: { } inner } ? inner : e).Message); }
        Refresh(); // also puts an editor back to the value that stayed
        if (changed) Host.OnChanged(this, old, Value);
    }

    private object? Fit(object? value)
    {
        if (value is null) return _canBeNull ? null : throw new FormatException("Enter a value.");
        if (ValueType.IsInstanceOfType(value) || !Numbers.ContainsKey(ValueType)) return value;
        if (value is decimal number && number != decimal.Truncate(number) && Numbers[ValueType].Low is not null) throw new FormatException("Enter a whole number.");
        return Convert.ChangeType(value, ValueType, CultureInfo.InvariantCulture);
    }

    private static decimal? ToNumber(object? value)
    {
        try { return value is null ? null : Convert.ToDecimal(value, CultureInfo.InvariantCulture); }
        catch (Exception e) when (e is OverflowException or FormatException or InvalidCastException) { return null; } // such as NaN
    }
}

/// <summary>Rows of one category of a <see cref="UiPropertyGrid"/>.</summary>
public sealed class UiPropertyGroup
{
    private readonly HashSet<string> _closed;

    internal UiPropertyGroup(string? name, IReadOnlyList<UiPropertyItem> items, HashSet<string> closed) => (Name, Items, _closed) = (name, items, closed);

    /// <summary>The category, or null when the grid shows none.</summary>
    public string? Name { get; }
    public IReadOnlyList<UiPropertyItem> Items { get; }
    /// <summary>Remembered by the grid for the next object.</summary>
    public bool IsExpanded
    {
        get => Name is null || !_closed.Contains(Name);
        set
        {
            if (Name is null) return;
            if (value) _closed.Remove(Name);
            else _closed.Add(Name);
        }
    }
}
