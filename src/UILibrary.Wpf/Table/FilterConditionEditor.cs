using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Table;

/// <summary>An operator and its values, for one column. Part of the filter drop-down and of the filter builder.</summary>
internal sealed class FilterConditionEditor : Grid
{
    private sealed record Choice(FilterOperator? Operator, string Name)
    {
        public override string ToString() => Name;
    }

    private readonly ComboBox _operator = new() { MinWidth = 150 };
    private readonly ContentControl _first = new() { Focusable = false }, _second = new() { Focusable = false };
    private readonly bool _isOptional;
    private readonly CultureInfo _culture;
    private FilterValueKind _kind;

    /// <param name="isOptional">Offers "Any value", for no condition.</param>
    /// <param name="isStacked">Puts the values below the operator instead of beside it.</param>
    public FilterConditionEditor(bool isOptional, bool isStacked, CultureInfo culture)
    {
        (_isOptional, _culture) = (isOptional, culture);
        AutomationProperties.SetName(_operator, UiTexts.Get("Condition"));
        var gap = new Thickness(isStacked ? 0 : 6, isStacked ? 6 : 0, 0, 0);
        foreach (var (element, place) in new (FrameworkElement, int)[] { (_operator, 0), (_first, 1), (_second, 2) })
        {
            if (isStacked) RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            else ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            if (place > 0) element.Margin = gap;
            if (isStacked) SetRow(element, place);
            else SetColumn(element, place);
            if (!isStacked && place > 0) element.Width = 130;
            Children.Add(element);
        }
        _operator.SelectionChanged += (_, _) => ShowValues();
    }

    public FilterValueKind Kind => _kind;

    /// <summary>Offers what fits the kind of column. An operator or value that does not fit is gone.</summary>
    public void Load(FilterValueKind kind, FilterCondition? condition)
    {
        _kind = kind;
        List<Choice> choices = [.. FilterCompiler.For(kind).Select(o => new Choice(o, FilterCompiler.NameOf(o, kind)))];
        // A rule from code can have one that the user is not offered.
        if (condition is not null && !choices.Exists(c => c.Operator == condition.Operator)) choices.Add(new(condition.Operator, FilterCompiler.NameOf(condition.Operator, kind)));
        if (_isOptional) choices.Insert(0, new Choice(null, UiTexts.Get("Any value")));
        (_first.Content, _second.Content) = (CreateValue(condition?.Value, UiTexts.Get("Value")), CreateValue(condition?.Second, UiTexts.Get("Second value")));
        _operator.ItemsSource = choices;
        _operator.SelectedItem = choices.Find(c => c.Operator == condition?.Operator) ?? choices[0];
        ShowValues();
    }

    /// <summary>Null while no operator is chosen or a value is missing.</summary>
    public FilterCondition? Read(string column)
    {
        if ((_operator.SelectedItem as Choice)?.Operator is not { } chosen) return null;
        var count = FilterCompiler.ValuesOf(chosen);
        var (first, second) = (count > 0 ? ValueOf(_first.Content) : null, count > 1 ? ValueOf(_second.Content) : null);
        return count > 0 && first is null || count > 1 && second is null ? null : new FilterCondition(column, chosen, first, second);
    }

    private void ShowValues()
    {
        var count = (_operator.SelectedItem as Choice)?.Operator is { } chosen ? FilterCompiler.ValuesOf(chosen) : 0;
        (_first.Visibility, _second.Visibility) = (count > 0 ? Visibility.Visible : Visibility.Collapsed, count > 1 ? Visibility.Visible : Visibility.Collapsed);
    }

    private Control CreateValue(object? value, string name)
    {
        Control field;
        switch (_kind)
        {
            case FilterValueKind.YesNo:
                field = new ComboBox { ItemsSource = new[] { UiTexts.Get("Yes"), UiTexts.Get("No") }, SelectedIndex = value is null ? 0 : value is true or "True" or "true" ? 0 : 1 };
                break;
            case FilterValueKind.Date:
                var date = new UiDateField { Placeholder = UiTexts.Get("Date"), SelectedDate = value switch
                {
                    DateTime d => d, DateOnly d => d.ToDateTime(TimeOnly.MinValue), string s when DateTime.TryParse(s, _culture, out var parsed) => parsed, _ => null,
                } };
                date.Language = System.Windows.Markup.XmlLanguage.GetLanguage(_culture.IetfLanguageTag);
                field = date;
                break;
            default:
                field = new UiTextField { Placeholder = _kind == FilterValueKind.Number ? UiTexts.Get("Number") : UiTexts.Get("Text"), Text = Convert.ToString(value, _culture) ?? "" };
                break;
        }
        AutomationProperties.SetName(field, name);
        return field;
    }

    private object? ValueOf(object? field) => field switch
    {
        UiDateField date => ReadDate(date),
        ComboBox choice => choice.SelectedIndex == 0,
        UiTextField { Text: var text } when string.IsNullOrWhiteSpace(text) => null,
        UiTextField { Text: var text } when _kind != FilterValueKind.Number => text,
        UiTextField field2 => ReadNumber(field2),
        _ => null,
    };

    private static DateTime? ReadDate(DatePicker field)
    {
        // Enter applies before the field has lost the focus and read its text.
        if (field.Template?.FindName("PART_TextBox", field) is TextBox { Text: { Length: > 0 } text } && DateTime.TryParse(text, field.Language.GetSpecificCulture(), out var typed)) return typed;
        return field.SelectedDate;
    }

    private object? ReadNumber(UiTextField field)
    {
        var isNumber = NumberText.TryParse(field.Text, NumberStyles.Any, _culture, out decimal number);
        field.ErrorText = isNumber ? null : UiTexts.Get("Not a number");
        return isNumber ? number : null;
    }

    /// <summary>True when a value was typed that is none, so that it can be corrected.</summary>
    public bool HasError => new[] { _first, _second }.Any(f => f.Visibility == Visibility.Visible && f.Content is UiTextField { ErrorText: not null });
}
