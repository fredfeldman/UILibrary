using System.ComponentModel;

namespace UILibrary.Wpf.Table;

/// <summary>A row of a <see cref="UiPivotTable"/>: the source rows with the same value in a field.</summary>
public sealed class PivotRow : ICustomTypeDescriptor, INotifyPropertyChanged
{
    private readonly UiPivotTable _table;

    internal PivotRow(UiPivotTable table, PivotRow? parent, PivotField? field, string name, object? key, bool isLast)
    {
        (_table, Parent, Field, Name, Key) = (table, parent, field, name, key);
        if (!isLast) Below = [];
    }

    /// <summary>The row above, or null at the first level.</summary>
    public PivotRow? Parent { get; }
    /// <summary>The field that this row is about.</summary>
    public PivotField? Field { get; }
    /// <summary>What the source rows have in common, as text.</summary>
    public string Name { get; }
    /// <summary>The value itself. Where a format puts several together, the lowest one.</summary>
    public object? Key { get; private set; }
    /// <summary>The rows below this one, in their own order and without a filter.</summary>
    public IReadOnlyList<PivotRow> Children => [.. (Below ?? []).Cast<PivotRow>()];

    /// <summary>Null on the lowest level.</summary>
    internal TreeRows? Below { get; }
    internal Dictionary<string, PivotRow> ByName { get; } = [];
    /// <summary>The sums under each column key. The empty key is the total.</summary>
    internal Dictionary<string, PivotSum[]> Cells { get; } = [];
    /// <summary>Only on the lowest level.</summary>
    internal List<(string Column, object Item)> Items { get; } = [];
    private int _reading;

    /// <summary>Empties the row when it is met for the first time in a reading.</summary>
    internal void Meet(int reading, object? key)
    {
        if (_reading != reading)
        {
            _reading = reading;
            Cells.Clear();
            Items.Clear();
            Key = key;
        }
        else if (UiPivotTable.Compare(key, Key) < 0) Key = key;
    }

    internal bool WasMet(int reading) => _reading == reading;

    internal PivotSum[] CellAt(string column, int values)
    {
        if (Cells.TryGetValue(column, out var cell)) return cell;
        cell = new PivotSum[values];
        for (var i = 0; i < values; i++) cell[i] = new PivotSum();
        return Cells[column] = cell;
    }

    internal IEnumerable<(string Column, object Item)> AllItems => Below is null ? Items : Below.Cast<PivotRow>().SelectMany(r => r.AllItems);

    internal void Notify() => PropertyChanged?.Invoke(this, new(""));

    public event PropertyChangedEventHandler? PropertyChanged;

    // Screen readers use it as the name of the row.
    public override string ToString() => Name;

    // The columns depend on the data, so they are properties that only a type descriptor can tell of.
    PropertyDescriptorCollection ICustomTypeDescriptor.GetProperties() => _table.RowProperties;
    PropertyDescriptorCollection ICustomTypeDescriptor.GetProperties(Attribute[]? attributes) => _table.RowProperties;
    AttributeCollection ICustomTypeDescriptor.GetAttributes() => AttributeCollection.Empty;
    string ICustomTypeDescriptor.GetClassName() => nameof(PivotRow);
    string ICustomTypeDescriptor.GetComponentName() => Name;
    TypeConverter? ICustomTypeDescriptor.GetConverter() => null;
    EventDescriptor? ICustomTypeDescriptor.GetDefaultEvent() => null;
    PropertyDescriptor? ICustomTypeDescriptor.GetDefaultProperty() => null;
    object? ICustomTypeDescriptor.GetEditor(Type editorBaseType) => null;
    EventDescriptorCollection ICustomTypeDescriptor.GetEvents() => EventDescriptorCollection.Empty;
    EventDescriptorCollection ICustomTypeDescriptor.GetEvents(Attribute[]? attributes) => EventDescriptorCollection.Empty;
    object ICustomTypeDescriptor.GetPropertyOwner(PropertyDescriptor? pd) => this;
}

internal sealed class PivotProperty(string name, Func<PivotRow, object?> read) : PropertyDescriptor(name, null)
{
    public override Type ComponentType => typeof(PivotRow);
    public override Type PropertyType => typeof(object);
    public override bool IsReadOnly => true;
    public override object? GetValue(object? component) => component is PivotRow row ? read(row) : null;
    public override bool CanResetValue(object component) => false;
    public override void ResetValue(object component) { }
    public override void SetValue(object? component, object? value) => throw new NotSupportedException("The rows of a pivot table only show values.");
    public override bool ShouldSerializeValue(object component) => false;
}
