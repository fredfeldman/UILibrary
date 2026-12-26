using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Table;

/// <summary>
/// Lets the user make a filter of several rules for a <see cref="UiTable"/>, with "all of these" and "any of these" in each other. A table shows one from its toolbar with
/// <see cref="UiTable.ShowFilterBuilderButton"/>; put one beside a table to have it always in view.
/// </summary>
[TemplatePart(Name = "PART_Rules", Type = typeof(Decorator))]
[TemplatePart(Name = "PART_Apply", Type = typeof(ButtonBase))]
[TemplatePart(Name = "PART_Clear", Type = typeof(ButtonBase))]
public class UiFilterBuilder : Control
{
    private Decorator? _host;
    private GroupEditor? _root;

    static UiFilterBuilder()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiFilterBuilder), new FrameworkPropertyMetadata(typeof(UiFilterBuilder)));
        FocusableProperty.OverrideMetadata(typeof(UiFilterBuilder), new FrameworkPropertyMetadata(false));
    }

    public static readonly DependencyProperty TableProperty = DependencyProperty.Register(
        nameof(Table), typeof(UiTable), typeof(UiFilterBuilder), new PropertyMetadata(null, (d, e) => ((UiFilterBuilder)d).OnTableChanged((UiTable?)e.OldValue, (UiTable?)e.NewValue)));

    /// <summary>The table that gives the columns and takes the filter.</summary>
    public UiTable? Table { get => (UiTable?)GetValue(TableProperty); set => SetValue(TableProperty, value); }

    /// <summary>After the filter went to the table, by the buttons or by <see cref="Apply"/>.</summary>
    public event EventHandler? Applied;

    /// <summary>The rules as they are on screen, without unfinished ones. Null when there are none.</summary>
    public FilterGroup? Filter => _root?.Read() as FilterGroup;

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _host = GetTemplateChild("PART_Rules") as Decorator;
        if (GetTemplateChild("PART_Apply") is ButtonBase apply) apply.Click += (_, _) => Apply();
        if (GetTemplateChild("PART_Clear") is ButtonBase clear) clear.Click += (_, _) => Clear();
        Reload();
    }

    /// <summary>Shows the filter that the table has, and forgets what was not applied.</summary>
    public void Reload()
    {
        if (_host is null) return;
        _root = Table is null ? null : new GroupEditor(Table, Table.AdvancedFilter ?? FilterGroup.All(), null);
        if (_root is { IsEmpty: true }) _root.AddRule();
        _host.Child = _root;
    }

    /// <summary>Filters the table. False when a value is not right, which then shows at its field.</summary>
    public bool Apply()
    {
        if (Table is null || _root is null) return false;
        var filter = Filter;
        if (_root.HasError) return false;
        Table.SetCurrentValue(UiTable.AdvancedFilterProperty, filter);
        Applied?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Takes the filter away.</summary>
    public void Clear()
    {
        if (Table is null) return;
        Table.SetCurrentValue(UiTable.AdvancedFilterProperty, null);
        Reload();
        Applied?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        // In a button or an open list, Enter has a meaning of its own.
        if (e.Handled || e.Key != Key.Enter || e.OriginalSource is not TextBox) return;
        Apply();
        e.Handled = true;
    }

    private void OnTableChanged(UiTable? old, UiTable? table)
    {
        if (old is not null) old.AdvancedFilterChanged -= OnFilterChanged;
        if (table is not null) table.AdvancedFilterChanged += OnFilterChanged;
        Reload();
    }

    private void OnFilterChanged()
    {
        if (!Equals(Filter, Table?.AdvancedFilter)) Reload();
    }

    // ---- The rules on screen ----

    private static Button IconButton(string glyph, string name, Action click)
    {
        var button = new Button { ToolTip = name, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0), Width = 28, Height = 28 };
        button.SetResourceReference(StyleProperty, "Ui.Button.Icon");
        UiIcon.SetGlyph(button, glyph);
        AutomationProperties.SetName(button, name);
        button.Click += (_, _) => click();
        return button;
    }

    private static Button TextButton(string text, Action click)
    {
        var button = new Button { Content = text, Margin = new Thickness(0, 0, 4, 0) };
        button.SetResourceReference(StyleProperty, "Ui.Button.Ghost");
        UiIcon.SetGlyph(button, Glyphs.Add);
        button.Click += (_, _) => click();
        return button;
    }

    private sealed class GroupEditor : Border
    {
        private readonly UiTable _table;
        private readonly GroupEditor? _parent;
        private readonly ComboBox _match = new() { ItemsSource = new[] { UiTexts.Get("All of these are true"), UiTexts.Get("Any of these is true") }, Width = 200 };
        private readonly StackPanel _rules = new();

        public GroupEditor(UiTable table, FilterGroup group, GroupEditor? parent)
        {
            (_table, _parent) = (table, parent);
            AutomationProperties.SetName(_match, UiTexts.Get("How the rules count"));
            _match.SelectedIndex = (int)group.Match;
            var head = new StackPanel { Orientation = Orientation.Horizontal, Children = { _match } };
            if (parent is not null) head.Children.Add(IconButton(Glyphs.Clear, UiTexts.Get("Remove group"), () => parent._rules.Children.Remove(this)));
            var foot = new StackPanel
            {
                Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0),
                Children = { TextButton(UiTexts.Get("Add rule"), AddRule), TextButton(UiTexts.Get("Add group"), () => _rules.Children.Add(new GroupEditor(_table, FilterGroup.Any(), this).WithRule())) },
            };
            Child = new StackPanel { Children = { head, _rules, foot } };
            if (parent is not null)
            {
                (Margin, Padding, BorderThickness) = (new Thickness(0, 8, 0, 0), new Thickness(12, 0, 0, 0), new Thickness(2, 0, 0, 0));
                SetResourceReference(BorderBrushProperty, "Ui.Brush.Border");
            }
            foreach (var rule in group.Rules)
                if (rule is FilterGroup inner) _rules.Children.Add(new GroupEditor(table, inner, this));
                else if (rule is FilterCondition condition && table.FindColumn(condition.Column) is not null) _rules.Children.Add(new RuleEditor(table, condition, _rules));
        }

        public bool IsEmpty => _rules.Children.Count == 0;
        public bool HasError => _rules.Children.Cast<UIElement>().Any(c => c is GroupEditor { HasError: true } or RuleEditor { HasError: true });

        public void AddRule()
        {
            if (_table.FilterableColumns.FirstOrDefault() is { } column) _rules.Children.Add(new RuleEditor(_table, new FilterCondition(_table.IdOf(column), _table.KindOf(column) == FilterValueKind.Text ? FilterOperator.Contains : FilterOperator.Equals), _rules));
        }

        private GroupEditor WithRule()
        {
            AddRule();
            return this;
        }

        public FilterRule? Read()
        {
            FilterRule[] rules = [.. _rules.Children.Cast<UIElement>().Select(c => c is GroupEditor group ? group.Read() : ((RuleEditor)c).Read()).OfType<FilterRule>()];
            return rules.Length == 0 ? null : new FilterGroup((FilterMatch)Math.Max(0, _match.SelectedIndex), rules);
        }
    }

    private sealed class RuleEditor : StackPanel
    {
        private sealed record Choice(string Id, string Name)
        {
            public override string ToString() => Name;
        }

        private readonly ComboBox _column = new() { Width = 150, Margin = new Thickness(0, 0, 6, 0) };
        private readonly FilterConditionEditor _condition;

        public RuleEditor(UiTable table, FilterCondition condition, Panel owner)
        {
            (Orientation, Margin) = (Orientation.Horizontal, new Thickness(0, 8, 0, 0));
            _condition = new FilterConditionEditor(isOptional: false, isStacked: false, table.FilterCulture);
            AutomationProperties.SetName(_column, UiTexts.Get("Column"));
            List<Choice> choices = [.. table.FilterableColumns.Select(c => new Choice(table.IdOf(c), table.HeaderOf(c)))];
            // A rule of code can name a column that the user cannot filter by.
            if (!choices.Exists(c => c.Id == condition.Column) && table.FindColumn(condition.Column) is { } other) choices.Add(new(condition.Column, table.HeaderOf(other)));
            _column.ItemsSource = choices;
            _column.SelectedItem = choices.Find(c => c.Id == condition.Column);
            _condition.Load(table.KindOf(table.FindColumn(condition.Column)), condition);
            _column.SelectionChanged += (_, _) =>
            {
                // What fits another column of the same kind stays.
                var kind = table.KindOf(table.FindColumn(Id));
                if (kind != _condition.Kind) _condition.Load(kind, null);
            };
            Children.Add(_column);
            Children.Add(_condition);
            Children.Add(IconButton(Glyphs.Clear, UiTexts.Get("Remove rule"), () => owner.Children.Remove(this)));
        }

        private string Id => (_column.SelectedItem as Choice)?.Id ?? "";
        public bool HasError => _condition.HasError;
        public FilterRule? Read() => _condition.Read(Id);
    }
}
