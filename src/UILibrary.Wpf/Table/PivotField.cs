using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace UILibrary.Wpf.Table;

/// <summary>Where a <see cref="PivotField"/> is in a <see cref="UiPivotTable"/>.</summary>
public enum PivotArea { None, Row, Column, Value }

/// <summary>A property of the source rows, and what a <see cref="UiPivotTable"/> does with it.</summary>
public class PivotField : INotifyPropertyChanged
{
    private string? _path, _header, _format;
    private PivotArea _area;
    private SummaryKind _summary = SummaryKind.Sum;

    /// <summary>Property of a source row. A value that counts can go without, and then counts all rows.</summary>
    public string? Path { get => _path; set => Set(ref _path, value); }
    /// <summary>Name on screen. The path if not set.</summary>
    public string? Header { get => _header; set => Set(ref _header, value); }
    /// <summary>For a value, how the result is shown. For a row or a column, it also groups: with "yyyy", all days of a year are one.</summary>
    public string? Format { get => _format; set => Set(ref _format, value); }
    /// <summary>None keeps the field out of the table, for the user to choose it later.</summary>
    public PivotArea Area { get => _area; set => Set(ref _area, value); }
    /// <summary>What is made of the values. Only for <see cref="PivotArea.Value"/>.</summary>
    public SummaryKind Summary { get => _summary; set => Set(ref _summary, value); }

    internal string Title => Header is { Length: > 0 } header ? header : Path is { Length: > 0 } path ? path : UiTexts.Get("Count");

    internal string ValueTitle => Summary switch
    {
        SummaryKind.Average => Title + ", average",
        SummaryKind.Count => string.IsNullOrEmpty(Path) ? Title : Title + ", count",
        SummaryKind.Min => Title + ", lowest",
        SummaryKind.Max => Title + ", highest",
        _ => Title,
    };

    internal string? ValueFormat => !string.IsNullOrEmpty(Format) ? Format : Summary switch { SummaryKind.Min or SummaryKind.Max => null, SummaryKind.Count => "N0", _ => "#,0.##" };

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Set<T>(ref T field, T value, [CallerMemberName] string name = "")
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new(name));
    }
}

/// <summary>Adds up the values of one cell. Two of them can become one, for totals that hold for an average too.</summary>
internal sealed class PivotSum
{
    private int _count, _numbers;
    private decimal _sum;
    private double _rough;      // for what a decimal cannot hold
    private bool _isRough;
    private object? _min, _max;

    public void Add(object? value)
    {
        if (value is null or "" or double.NaN or float.NaN) return;
        _count++;
        if (_min is null || UiPivotTable.Compare(value, _min) < 0) _min = value;
        if (_max is null || UiPivotTable.Compare(value, _max) > 0) _max = value;
        if (!CellEditor.IsNumber(value.GetType())) return;
        _numbers++;
        var number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
        _rough += number;
        if (_isRough) return;
        try { _sum += Convert.ToDecimal(value, CultureInfo.InvariantCulture); }
        catch (OverflowException) { _isRough = true; }
    }

    public void Add(PivotSum other)
    {
        _count += other._count;
        _numbers += other._numbers;
        _rough += other._rough;
        _isRough |= other._isRough;
        if (other._min is not null && (_min is null || UiPivotTable.Compare(other._min, _min) < 0)) _min = other._min;
        if (other._max is not null && (_max is null || UiPivotTable.Compare(other._max, _max) > 0)) _max = other._max;
        if (_isRough) return;
        try { _sum += other._sum; }
        catch (OverflowException) { _isRough = true; }
    }

    /// <summary>Null when there is nothing to tell, which is not the same as zero.</summary>
    public object? Result(SummaryKind kind) => kind switch
    {
        SummaryKind.Count => _count == 0 ? null : _count,
        SummaryKind.Min => _min,
        SummaryKind.Max => _max,
        _ when _numbers == 0 => null,
        SummaryKind.Average => _isRough ? _rough / _numbers : _sum / _numbers,
        _ => _isRough ? _rough : _sum,
    };
}
