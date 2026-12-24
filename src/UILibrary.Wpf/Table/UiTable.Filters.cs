using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Threading;
using UILibrary.Wpf.Reports;

namespace UILibrary.Wpf.Table;

// Filters by a condition, and rules over several columns.
public partial class UiTable
{
    private readonly Dictionary<DataGridColumn, FilterCondition> _conditions = [];
    private Popup? _builderPopup;
    private UiFilterBuilder? _builder;

    public static readonly DependencyProperty AdvancedFilterProperty = DependencyProperty.Register(
        nameof(AdvancedFilter), typeof(FilterGroup), typeof(UiTable), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) =>
        {
            ((UiTable)d).ApplyFilter();
            ((UiTable)d).AdvancedFilterChanged?.Invoke();
        }));
    public static readonly DependencyProperty ShowFilterBuilderButtonProperty = DependencyProperty.Register(
        nameof(ShowFilterBuilderButton), typeof(bool), typeof(UiTable), new PropertyMetadata(false));

    /// <summary>Rules over several columns, combined with the search and the column filters. The user makes them in a <see cref="UiFilterBuilder"/>.</summary>
    public FilterGroup? AdvancedFilter { get => (FilterGroup?)GetValue(AdvancedFilterProperty); set => SetValue(AdvancedFilterProperty, value); }
    /// <summary>Shows a button in the toolbar that opens a <see cref="UiFilterBuilder"/>.</summary>
    public bool ShowFilterBuilderButton { get => (bool)GetValue(ShowFilterBuilderButtonProperty); set => SetValue(ShowFilterBuilderButtonProperty, value); }

    internal event Action? AdvancedFilterChanged;
    internal CultureInfo FilterCulture => Culture;

    /// <summary>Keeps only rows whose cell in this column meets a condition. It counts together with a list of values for the column.</summary>
    /// <param name="value">See <see cref="FilterCondition"/>.</param>
    public void SetColumnFilter(DataGridColumn column, FilterOperator filterOperator, object? value = null, object? second = null)
    {
        ArgumentNullException.ThrowIfNull(column);
        _conditions[column] = new FilterCondition(IdOf(column), filterOperator, value, second);
        ApplyFilter();
    }

    /// <summary>The condition of a column, or null.</summary>
    public FilterCondition? GetColumnCondition(DataGridColumn column) => _conditions.GetValueOrDefault(column);

    /// <summary>Name of a column in rules and layouts. Where two columns have the same, the later ones get a number.</summary>
    internal string IdOf(DataGridColumn column)
    {
        static string Plain(DataGridColumn c) => UiColumn.GetId(c) is { Length: > 0 } id ? id
            : CellEditor.BindingOf(c)?.Path?.Path is { Length: > 0 } path ? path : c.SortMemberPath is { Length: > 0 } sort ? sort : TableData.HeaderOf(c) is { Length: > 0 } header ? header : c.GetType().Name;
        var name = Plain(column);
        var earlier = Columns.TakeWhile(c => c != column).Count(c => Plain(c) == name);
        return earlier == 0 ? name : $"{name}#{earlier + 1}";
    }

    internal DataGridColumn? FindColumn(string id) => Columns.FirstOrDefault(c => IdOf(c) == id);
    internal string HeaderOf(DataGridColumn column) => TableData.TitleOf(column) is { Length: > 0 } header ? header : IdOf(column);
    internal IEnumerable<DataGridColumn> FilterableColumns => Columns.Where(UiColumn.GetCanFilter).OrderBy(c => c.DisplayIndex);

    internal FilterValueKind KindOf(DataGridColumn? column)
    {
        if (column is null || CellReader.For(column, Culture) is not { HasOwnText: false } reader) return FilterValueKind.Text;
        var editor = CellEditor.For(column, Culture, always: true);
        foreach (var row in AllRows)
        {
            if (row == CollectionView.NewItemPlaceholder) continue;
            // An empty cell does not tell, but its property does.
            if ((reader.Value(row)?.GetType() ?? editor?.TypeOf(row)) is not { } declared) continue;
            var type = Nullable.GetUnderlyingType(declared) ?? declared;
            if (type == typeof(object)) continue;
            return CellEditor.IsNumber(type) ? FilterValueKind.Number
                : type == typeof(DateTime) || type == typeof(DateOnly) || type == typeof(DateTimeOffset) ? FilterValueKind.Date
                : type == typeof(bool) ? FilterValueKind.YesNo : FilterValueKind.Text;
        }
        return FilterValueKind.Text;
    }

    private void AddConditions(List<Predicate<object>> tests, DataGridColumn? except)
    {
        foreach (var (column, condition) in _conditions)
            if (column != except && CellReader.For(column, Culture) is { } reader) tests.Add(FilterCompiler.Compile(condition, reader, Culture));
        if (AdvancedFilter is { } rules
            && FilterCompiler.Compile(rules, id => FindColumn(id) is { } column ? CellReader.For(column, Culture) : null, Culture) is { } test) tests.Add(test);
    }

    private void OpenFilterBuilder()
    {
        if (_builderPopup is null || _builder is null) return;
        _builder.Reload();
        _builderPopup.IsOpen = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => _builder.MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.First)));
    }
}
