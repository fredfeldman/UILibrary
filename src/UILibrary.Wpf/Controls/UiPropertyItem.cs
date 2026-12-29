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

    /// <summary>The property in each object. Objects of different classes have one each.</summary>
    private readonly IReadOnlyList<(object Object, PropertyDescriptor Property)> _targets;
    private readonly PropertyDescriptor _property;
    private readonly bool _canBeNull;
    private string? _readError;
    private bool _isSetting;

    internal UiPropertyItem(IPropertyHost host, object target, PropertyDescriptor property) : this(host, [(target, property)]) { }

    internal UiPropertyItem(IPropertyHost host, IReadOnlyList<(object Object, PropertyDescriptor Property)> targets)
    {
        (Host, _targets, _property) = (host, targets, targets[0].Property);
        var property = _property;
        var type = Nullable.GetUnderlyingType(property.PropertyType);
        _canBeNull = type is not null || !property.PropertyType.IsValueType;
        ValueType = type ?? property.PropertyType;
        if (ValueType.IsEnum && !ValueType.IsDefined(typeof(FlagsAttribute), false)) Choices = Enum.GetValues(ValueType);
        else if (type == typeof(bool)) Choices = new[] { true, false };
        if (Choices is not null)
            ChoiceItems = [.. type is null || IsRequired ? [] : (UiPropertyChoice[])[new(null, "(None)")],
                .. Choices.Cast<object>().Select(c => new UiPropertyChoice(c, c is bool yes ? yes ? UiTexts.Get("Yes") : UiTexts.Get("No") : c.ToString() ?? ""))];
        if (Numbers.TryGetValue(ValueType, out var limits))
        {
            (Minimum, Maximum) = limits;
            foreach (var range in targets.SelectMany(t => t.Property.Attributes.OfType<RangeAttribute>().Take(1)))
            {
                // What suits every object.
                if (ToNumber(range.Minimum) is { } low && !(low < Minimum)) Minimum = low;
                if (ToNumber(range.Maximum) is { } high && !(high > Maximum)) Maximum = high;
            }
        }
        IsReadOnly = targets.Any(t => t.Property.IsReadOnly) || host.IsReadOnly || EditorKey == "Text" && ValueType != typeof(string) && !property.Converter.CanConvertFrom(typeof(string));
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
    /// <summary>The values of an enum, or yes and no for a bool that can be empty. Otherwise null.</summary>
    public IEnumerable? Choices { get; }
    /// <summary>The <see cref="Choices"/> with their texts, and one to choose nothing where the property can be null. Null without choices.</summary>
    public IReadOnlyList<UiPropertyChoice>? ChoiceItems { get; }
    /// <summary>The one of the <see cref="ChoiceItems"/> that is the value.</summary>
    public UiPropertyChoice? ChoiceItem
    {
        get => IsMixed ? null : ChoiceItems?.FirstOrDefault(c => Equals(c.Value, Value));
        set { if (value is not null) Value = value.Value; }
    }
    /// <summary>What the number is in, from the <see cref="UnitAttribute"/> of the property, such as "mm". Null without one.</summary>
    public string? Unit => _property.Attributes.OfType<UnitAttribute>().FirstOrDefault()?.Unit;
    /// <summary>True when the grid shows several objects, and they have different values. The value is null then, and an edit goes into all of them.</summary>
    public bool IsMixed
    {
        get
        {
            if (_targets.Count == 1) return false;
            var first = Read(_targets[0]);
            return _targets.Skip(1).Any(t => !Equals(Read(t), first));
        }
    }
    /// <summary>What an editor says while it is empty.</summary>
    public string? Placeholder => IsMixed ? UiTexts.Get("Several values") : null;
    /// <summary>True for a property with the attribute Required.</summary>
    public bool IsRequired => _property.Attributes.OfType<RequiredAttribute>().Any();
    /// <summary>Lowest number, from a Range attribute or the type.</summary>
    public decimal? Minimum { get; }
    public decimal? Maximum { get; }
    /// <summary>Why the last edit was not taken, or what the object says about its value through IDataErrorInfo.
    /// In a <see cref="UiDataForm"/> also what its validation attributes and INotifyDataErrorInfo say.</summary>
    public string? Error
    {
        get
        {
            if (field is not null) return field;
            Read(_targets[0]);
            return _readError;
        }
        private set;
    }

    /// <summary>The value. A value that the object refuses leaves the old one, and sets <see cref="Error"/>.</summary>
    public object? Value { get => IsMixed ? null : Read(_targets[0]); set => Set(() => value); }

    /// <summary>The day of a DateTime or DateOnly. Setting it keeps the time of day.</summary>
    public DateTime? Date
    {
        get => Value switch { DateTime time => time, DateOnly day => day.ToDateTime(default), _ => null };
        set
        {
            if (value?.Date == Date?.Date) return;
            Set(() => value is not { } day ? null : ValueType == typeof(DateOnly) ? DateOnly.FromDateTime(day)
                : Value is DateTime old ? DateTime.SpecifyKind(day.Date + old.TimeOfDay, old.Kind) : day);
        }
    }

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
    internal bool IsFor(object target) => _targets.Any(t => ReferenceEquals(target, t.Object));

    /// <summary>Last part of the resource key of the standard editor.</summary>
    internal string EditorKey => Choices is not null ? "Choice"
        : ValueType == typeof(bool) ? "Switch"
        : ValueType == typeof(Color) ? "Color"
        : ValueType == typeof(DateTime) || ValueType == typeof(DateOnly) ? "Date"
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
        foreach (var (target, _) in _targets)
            if (target is IDataErrorInfo info && info[Name] is { Length: > 0 } error) return error;
        if (!Host.IsForm) return null;
        var only = _targets[0].Object;
        var context = new ValidationContext(only) { MemberName = Name, DisplayName = DisplayName };
        foreach (var rule in _property.Attributes.OfType<ValidationAttribute>())
            if (rule.GetValidationResult(Value, context) is { } result) return result.ErrorMessage ?? UiTexts.Get("This value is not valid.");
        return only is INotifyDataErrorInfo notify ? notify.GetErrors(Name)?.Cast<object>().FirstOrDefault()?.ToString() : null;
    }

    // A getter is code of the app, and may throw anything.
    private object? Read((object Object, PropertyDescriptor Property) target)
    {
        try
        {
            var value = target.Property.GetValue(target.Object);
            _readError = null;
            return value;
        }
        catch (Exception e)
        {
            _readError = MessageOf(e);
            return null;
        }
    }

    private static string MessageOf(Exception e) => (e is TargetInvocationException { InnerException: { } inner } ? inner : e).Message;

    internal void Refresh()
    {
        // Once at the end is enough, however many objects tell of the change.
        if (!_isSetting) PropertyChanged?.Invoke(this, new(null));
    }

    public override string ToString() => DisplayName;

    private void Set(Func<object?> read)
    {
        if (IsReadOnly) return;
        var old = Value;
        var changes = new List<UiPropertyChange>();
        _isSetting = true;
        try
        {
            var value = Fit(read());
            foreach (var target in _targets)
            {
                var before = Read(target);
                if (Equals(value, before)) continue;
                if (changes.Count == 0) Host.OnChanging();
                target.Property.SetValue(target.Object, value);
                changes.Add(new UiPropertyChange(target.Object, before, Read(target)));
            }
            (WasRefused, Error) = (false, ReadError());
        }
        // Setters and converters are code of the app, and may throw anything.
        catch (Exception e)
        {
            (WasRefused, Error) = (true, MessageOf(e));
            // All objects or none.
            foreach (var done in changes)
                try { _targets.First(t => ReferenceEquals(t.Object, done.Target)).Property.SetValue(done.Target, done.OldValue); }
                catch (Exception) { } // it had this value a moment ago
            changes.Clear();
        }
        _isSetting = false;
        Refresh(); // also puts an editor back to the value that stayed
        if (changes.Count > 0) Host.OnChanged(this, old, Value, changes);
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

/// <summary>A choice of a <see cref="UiPropertyItem"/>. The value is null for the one that chooses nothing.</summary>
public sealed record UiPropertyChoice(object? Value, string Text)
{
    public override string ToString() => Text;
}

/// <summary>What the number of a property is in, such as "mm". The property grid and the data form show it in the field.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class UnitAttribute(string unit) : Attribute
{
    public string Unit { get; } = unit;
}

/// <summary>Rows of one category of a <see cref="UiPropertyGrid"/>.</summary>
public sealed class UiPropertyGroup
{
    private readonly HashSet<string> _closed;

    internal UiPropertyGroup(string? name, IReadOnlyList<UiPropertyItem> items, HashSet<string> closed) => (Name, Items, _closed) = (name, items, closed);

    /// <summary>The category, or null when the grid shows none.</summary>
    public string? Name { get; }
    public IReadOnlyList<UiPropertyItem> Items { get; }
    public override string ToString() => Name ?? "";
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
