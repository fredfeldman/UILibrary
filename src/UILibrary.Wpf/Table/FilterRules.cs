using System.Globalization;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Table;

/// <summary>How a <see cref="FilterCondition"/> compares.</summary>
public enum FilterOperator
{
    Contains, DoesNotContain, StartsWith, EndsWith, Equals, NotEquals, Greater, GreaterOrEqual, Less, LessOrEqual,
    /// <summary>From the first value to the second, both included.</summary>
    Between,
    /// <summary>Has nothing, or only spaces.</summary>
    Blank,
    NotBlank,
}

/// <summary>Whether all rules of a <see cref="FilterGroup"/> have to be true, or one of them.</summary>
public enum FilterMatch { All, Any }

/// <summary>A <see cref="FilterCondition"/>, or a <see cref="FilterGroup"/> of them.</summary>
public abstract record FilterRule
{
    private protected FilterRule() { }
}

/// <summary>Compares the cells of one column with a value. Texts compare as the cell shows them and ignore case; numbers and dates compare as such.</summary>
/// <param name="Column">The <c>UiColumn.Id</c> of the column, which is the property it shows unless the app sets another.</param>
/// <param name="Value">A number, a date or a text. A text for a number or a date is read in the culture of the table. A date without a time means the whole day.</param>
/// <param name="Second">The end of <see cref="FilterOperator.Between"/>.</param>
public sealed record FilterCondition(string Column, FilterOperator Operator, object? Value = null, object? Second = null) : FilterRule;

/// <summary>Rules that count together. Groups can be in groups.</summary>
public sealed record FilterGroup(FilterMatch Match, IReadOnlyList<FilterRule> Rules) : FilterRule
{
    /// <summary>All of the rules have to be true.</summary>
    public static FilterGroup All(params FilterRule[] rules) => new(FilterMatch.All, rules);
    /// <summary>One of the rules has to be true.</summary>
    public static FilterGroup Any(params FilterRule[] rules) => new(FilterMatch.Any, rules);

    public bool Equals(FilterGroup? other) => other is not null && Match == other.Match && Rules.SequenceEqual(other.Rules);
    public override int GetHashCode() => HashCode.Combine(Match, Rules.Count);
}

/// <summary>What the cells of a column hold, as far as filters differ by it.</summary>
internal enum FilterValueKind { Text, Number, Date, YesNo }

/// <summary>Turns rules into tests of a row.</summary>
internal static class FilterCompiler
{
    /// <summary>Null when nothing in the rule can be tested, such as for a column that is gone. Such a rule hides no row.</summary>
    public static Predicate<object>? Compile(FilterRule rule, Func<string, CellReader?> find, CultureInfo culture)
    {
        if (rule is FilterCondition condition) return find(condition.Column) is { } reader ? Compile(condition, reader, culture) : null;
        var group = (FilterGroup)rule;
        Predicate<object>[] tests = [.. group.Rules.Select(r => Compile(r, find, culture)).OfType<Predicate<object>>()];
        return tests.Length == 0 ? null
            : group.Match == FilterMatch.All ? row => Array.TrueForAll(tests, t => t(row))
            : row => Array.Exists(tests, t => t(row));
    }

    public static Predicate<object> Compile(FilterCondition condition, CellReader reader, CultureInfo culture)
    {
        var text = Convert.ToString(condition.Value, culture) ?? "";
        const StringComparison Loose = StringComparison.CurrentCultureIgnoreCase;
        switch (condition.Operator)
        {
            case FilterOperator.Blank: return row => string.IsNullOrWhiteSpace(reader.Text(row));
            case FilterOperator.NotBlank: return row => !string.IsNullOrWhiteSpace(reader.Text(row));
            case FilterOperator.Contains: return row => reader.Text(row).Contains(text, Loose);
            case FilterOperator.DoesNotContain: return row => !reader.Text(row).Contains(text, Loose);
            case FilterOperator.StartsWith: return row => reader.Text(row).StartsWith(text, Loose);
            case FilterOperator.EndsWith: return row => reader.Text(row).EndsWith(text, Loose);
        }

        var first = new Operand(condition.Value, culture);
        var second = new Operand(condition.Second, culture);
        int? Compare(object row, Operand with) => reader.HasOwnText ? with.CompareText(reader.Text(row)) : with.Compare(reader.Value(row), () => reader.Text(row));
        return condition.Operator switch
        {
            FilterOperator.Equals => row => Compare(row, first) == 0,
            FilterOperator.NotEquals => row => Compare(row, first) != 0,
            FilterOperator.Greater => row => Compare(row, first) > 0,
            FilterOperator.GreaterOrEqual => row => Compare(row, first) >= 0,
            FilterOperator.Less => row => Compare(row, first) < 0,
            FilterOperator.LessOrEqual => row => Compare(row, first) <= 0,
            FilterOperator.Between => row => Compare(row, first) >= 0 && Compare(row, second) <= 0,
            _ => throw new ArgumentOutOfRangeException(nameof(condition), condition.Operator, null),
        };
    }

    /// <summary>The value of a condition, read once as each kind that a cell can have.</summary>
    private sealed class Operand
    {
        private readonly string _text;
        private readonly double? _number;
        private readonly DateTime? _date;

        public Operand(object? value, CultureInfo culture)
        {
            _text = Convert.ToString(value, culture) ?? "";
            _number = ToNumber(value) ?? (value is string typed && NumberText.TryParse(typed, NumberStyles.Any, culture, out double number) ? number : null);
            _date = ToDate(value) ?? (value is string text && DateTime.TryParse(text, culture, out var date) ? date : null);
        }

        /// <summary>Negative when the cell comes first. Null when the two cannot be compared, which makes only "not equal" true.</summary>
        public int? Compare(object? cell, Func<string> text)
        {
            if (ToNumber(cell) is { } number) return _number is { } n ? number.CompareTo(n) : null;
            if (ToDate(cell) is { } date) return _date is { } d ? (d.TimeOfDay == TimeSpan.Zero ? date.Date : date).CompareTo(d) : null;
            return cell is null ? null : CompareText(text());
        }

        public int? CompareText(string cell) => cell.Length == 0 && _text.Length > 0 ? null : string.Compare(cell, _text, StringComparison.CurrentCultureIgnoreCase);

        private static double? ToNumber(object? value) => value is not null && CellEditor.IsNumber(value.GetType()) ? Convert.ToDouble(value, CultureInfo.InvariantCulture) : null;
        private static DateTime? ToDate(object? value) => value switch { DateTime date => date, DateOnly day => day.ToDateTime(TimeOnly.MinValue), DateTimeOffset moment => moment.LocalDateTime, _ => null };
    }

    // ---- For the user ----

    public static IReadOnlyList<FilterOperator> For(FilterValueKind kind) => kind switch
    {
        FilterValueKind.Number or FilterValueKind.Date =>
        [
            FilterOperator.Equals, FilterOperator.NotEquals, FilterOperator.Greater, FilterOperator.GreaterOrEqual, FilterOperator.Less, FilterOperator.LessOrEqual,
            FilterOperator.Between, FilterOperator.Blank, FilterOperator.NotBlank,
        ],
        FilterValueKind.YesNo => [FilterOperator.Equals, FilterOperator.Blank, FilterOperator.NotBlank],
        _ =>
        [
            FilterOperator.Contains, FilterOperator.DoesNotContain, FilterOperator.StartsWith, FilterOperator.EndsWith, FilterOperator.Equals, FilterOperator.NotEquals,
            FilterOperator.Greater, FilterOperator.Less, FilterOperator.Between, FilterOperator.Blank, FilterOperator.NotBlank,
        ],
    };

    public static string NameOf(FilterOperator value, FilterValueKind kind) => (value, kind) switch
    {
        (FilterOperator.Greater, FilterValueKind.Date) => UiTexts.Get("after"),
        (FilterOperator.GreaterOrEqual, FilterValueKind.Date) => UiTexts.Get("on or after"),
        (FilterOperator.Less, FilterValueKind.Date) => UiTexts.Get("before"),
        (FilterOperator.LessOrEqual, FilterValueKind.Date) => UiTexts.Get("on or before"),
        (FilterOperator.Greater, FilterValueKind.Text) => UiTexts.Get("after in the alphabet"),
        (FilterOperator.Less, FilterValueKind.Text) => UiTexts.Get("before in the alphabet"),
        (FilterOperator.Equals, FilterValueKind.Date or FilterValueKind.YesNo) => UiTexts.Get("is"),
        (FilterOperator.NotEquals, FilterValueKind.Date) => UiTexts.Get("is not"),
        (FilterOperator.Contains, _) => UiTexts.Get("contains"),
        (FilterOperator.DoesNotContain, _) => UiTexts.Get("does not contain"),
        (FilterOperator.StartsWith, _) => UiTexts.Get("starts with"),
        (FilterOperator.EndsWith, _) => UiTexts.Get("ends with"),
        (FilterOperator.Equals, _) => UiTexts.Get("equals"),
        (FilterOperator.NotEquals, _) => UiTexts.Get("does not equal"),
        (FilterOperator.Greater, _) => UiTexts.Get("greater than"),
        (FilterOperator.GreaterOrEqual, _) => UiTexts.Get("at least"),
        (FilterOperator.Less, _) => UiTexts.Get("less than"),
        (FilterOperator.LessOrEqual, _) => UiTexts.Get("at most"),
        (FilterOperator.Between, _) => UiTexts.Get("between"),
        (FilterOperator.Blank, _) => UiTexts.Get("is blank"),
        _ => UiTexts.Get("is not blank"),
    };

    public static int ValuesOf(FilterOperator value) => value switch { FilterOperator.Blank or FilterOperator.NotBlank => 0, FilterOperator.Between => 2, _ => 1 };
}
