using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;

namespace UILibrary.Wpf.Table;

/// <summary>One distinct value in a column filter.</summary>
public sealed class FilterValue(string text, int count, bool isSelected) : INotifyPropertyChanged
{
    private bool _isSelected = isSelected;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Text { get; } = text;
    public string Display => Text.Length == 0 ? "(Blank)" : Text;
    public int Count { get; } = count;
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }

    public override string ToString() => Display;
}

/// <summary>Contents of the column filter drop-down: a condition, and a searchable checklist of the column's values.</summary>
[TemplatePart(Name = "PART_Search", Type = typeof(TextBox))]
[TemplatePart(Name = "PART_Condition", Type = typeof(Decorator))]
[TemplatePart(Name = "PART_Apply", Type = typeof(ButtonBase))]
[TemplatePart(Name = "PART_Clear", Type = typeof(ButtonBase))]
public class UiTableFilterPanel : Control
{
    private IReadOnlyDictionary<string, bool> _hidden = new Dictionary<string, bool>();
    private IReadOnlyList<FilterValue> _values = [];
    private bool _updating;
    private TextBox? _search;
    private Decorator? _conditionHost;
    private FilterConditionEditor? _condition;

    static UiTableFilterPanel()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiTableFilterPanel), new FrameworkPropertyMetadata(typeof(UiTableFilterPanel)));
        FocusableProperty.OverrideMetadata(typeof(UiTableFilterPanel), new FrameworkPropertyMetadata(false));
    }

    private static readonly DependencyPropertyKey ValuesViewKey = DependencyProperty.RegisterReadOnly(
        nameof(ValuesView), typeof(ICollectionView), typeof(UiTableFilterPanel), new PropertyMetadata(null));
    public static readonly DependencyProperty ValuesViewProperty = ValuesViewKey.DependencyProperty;
    public static readonly DependencyProperty SearchTextProperty = DependencyProperty.Register(
        nameof(SearchText), typeof(string), typeof(UiTableFilterPanel),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSearchTextChanged));
    public static readonly DependencyProperty AllSelectedProperty = DependencyProperty.Register(
        nameof(AllSelected), typeof(bool?), typeof(UiTableFilterPanel),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnAllSelectedChanged));

    public ICollectionView? ValuesView => (ICollectionView?)GetValue(ValuesViewProperty);
    public string SearchText { get => (string)GetValue(SearchTextProperty); set => SetValue(SearchTextProperty, value); }
    public bool? AllSelected { get => (bool?)GetValue(AllSelectedProperty); set => SetValue(AllSelectedProperty, value); }

    /// <summary>Raised with the values to keep, or null for all, and with the condition.</summary>
    internal event Action<HashSet<string>?, FilterCondition?>? Applied;

    internal void Load(IReadOnlyList<FilterValue> values, FilterValueKind kind, FilterCondition? condition, CultureInfo culture, IReadOnlyDictionary<string, bool>? hidden = null)
    {
        _hidden = hidden ?? new Dictionary<string, bool>();
        _condition = new FilterConditionEditor(isOptional: true, isStacked: true, culture);
        _condition.Load(kind, condition);
        if (_conditionHost is not null) _conditionHost.Child = _condition;
        foreach (var value in _values) value.PropertyChanged -= OnValueChanged;
        _values = values;
        foreach (var value in _values) value.PropertyChanged += OnValueChanged;
        SearchText = "";
        SetValue(ValuesViewKey, new ListCollectionView(values.ToList()) { Filter = IsVisibleValue });
        UpdateAllSelected();
    }

    internal void FocusSearch() => _search?.Focus();

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _search = GetTemplateChild("PART_Search") as TextBox;
        if (_conditionHost is not null) _conditionHost.Child = null;
        _conditionHost = GetTemplateChild("PART_Condition") as Decorator;
        if (_conditionHost is not null) _conditionHost.Child = _condition;
        if (GetTemplateChild("PART_Apply") is ButtonBase apply) apply.Click += (_, _) => Apply();
        if (GetTemplateChild("PART_Clear") is ButtonBase clear) clear.Click += (_, _) => Applied?.Invoke(null, null);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key != Key.Enter || e.Handled || e.OriginalSource is ComboBox) return;
        Apply();
        e.Handled = true;
    }

    /// <summary>Applies the checked values. While searching, only the values that match the search count.</summary>
    internal void Apply()
    {
        var condition = _condition?.Read("");
        if (_condition is { HasError: true }) return; // shows at its field
        var kept = _values.Where(v => v.IsSelected && IsVisibleValue(v)).Select(v => v.Text).ToHashSet();
        var isAll = kept.Count == _values.Count;
        // A search is a new choice. Without one, what another filter hides from this list stays as it was.
        if (string.IsNullOrWhiteSpace(SearchText))
        {
            kept.UnionWith(_hidden.Where(h => h.Value).Select(h => h.Key));
            isAll &= _hidden.Values.All(isKept => isKept);
        }
        Applied?.Invoke(isAll ? null : kept, condition);
    }

    private bool IsVisibleValue(object item) => string.IsNullOrWhiteSpace(SearchText)
        || ((FilterValue)item).Display.Contains(SearchText.Trim(), StringComparison.CurrentCultureIgnoreCase);

    private void OnValueChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!_updating) UpdateAllSelected();
    }

    private void UpdateAllSelected()
    {
        var visible = _values.Where(IsVisibleValue).ToList();
        var selected = visible.Count(v => v.IsSelected);
        _updating = true;
        SetCurrentValue(AllSelectedProperty, selected == 0 ? false : selected == visible.Count ? true : null);
        _updating = false;
    }

    private static void OnSearchTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var panel = (UiTableFilterPanel)d;
        panel.ValuesView?.Refresh();
        panel.UpdateAllSelected();
    }

    private static void OnAllSelectedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var panel = (UiTableFilterPanel)d;
        if (panel._updating || e.NewValue is not bool selected) return;
        panel._updating = true;
        foreach (var value in panel._values.Where(panel.IsVisibleValue)) value.IsSelected = selected;
        panel._updating = false;
    }
}
