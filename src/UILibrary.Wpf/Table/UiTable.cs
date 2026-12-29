using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Table;

/// <summary>A computed summary-row cell.</summary>
public sealed record SummaryCell(DataGridColumn Column, string Caption, string Text);

/// <summary>
/// Data table: a DataGrid with a toolbar, search, per-column filters, grouping, a summary row and a status
/// footer. All DataGrid members keep working, so existing column definitions can be reused as they are.
/// </summary>
/// <remarks>
/// Filtering and grouping act on the source's collection view, like DataGrid sorting does. Two tables that
/// share one source collection need separate views: give each its own ListCollectionView.
/// </remarks>
[TemplatePart(Name = "PART_Toolbar", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_FilterPopup", Type = typeof(Popup))]
[TemplatePart(Name = "PART_FilterPanel", Type = typeof(UiTableFilterPanel))]
[TemplatePart(Name = "PART_BuilderPopup", Type = typeof(Popup))]
[TemplatePart(Name = "PART_Builder", Type = typeof(UiFilterBuilder))]
[TemplatePart(Name = "PART_ViewPopup", Type = typeof(Popup))]
[TemplatePart(Name = "PART_ViewName", Type = typeof(TextBox))]
[TemplatePart(Name = "PART_SaveView", Type = typeof(ButtonBase))]
public partial class UiTable : DataGrid
{
    public static readonly RoutedCommand OpenFilterCommand = new(nameof(OpenFilterCommand), typeof(UiTable));
    public static readonly RoutedCommand ClearFiltersCommand = new(nameof(ClearFiltersCommand), typeof(UiTable));
    public static readonly RoutedCommand ChooseColumnsCommand = new(nameof(ChooseColumnsCommand), typeof(UiTable));

    /// <summary>Opens the <see cref="UiFilterBuilder"/> of the table.</summary>
    public static readonly RoutedCommand OpenFilterBuilderCommand = new(nameof(OpenFilterBuilderCommand), typeof(UiTable));

    private readonly Dictionary<DataGridColumn, HashSet<string>> _filters = [];
    private Predicate<object>? _baseFilter;
    private Predicate<object>? _ownFilter;
    private bool _ownsFilter;
    private bool _refreshPending;
    private bool _statusPending;
    private DispatcherTimer? _refreshTimer;
    private TimeSpan _refreshCost;
    private long _refreshedAt;
    private FrameworkElement? _toolbar;
    private Popup? _filterPopup;
    private UiTableFilterPanel? _filterPanel;
    private DataGridColumn? _filterColumn;

    static UiTable() =>
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiTable), new FrameworkPropertyMetadata(typeof(UiTable)));

    public UiTable()
    {
        CommandBindings.Add(new CommandBinding(OpenFilterCommand, (_, e) => OpenFilter(e.Parameter as DataGridColumnHeader)));
        CommandBindings.Add(new CommandBinding(ClearFiltersCommand, (_, _) => ClearFilters(), (_, e) => e.CanExecute = IsFiltered));
        CommandBindings.Add(new CommandBinding(ChooseColumnsCommand, (_, e) => OpenColumnMenu(e.OriginalSource as UIElement)));
        CommandBindings.Add(new CommandBinding(OpenFilterBuilderCommand, (_, _) => OpenFilterBuilder(), (_, e) => e.CanExecute = Items.CanFilter));
        CommandBindings.Add(new CommandBinding(OpenViewsCommand, (_, e) => OpenViews(e.OriginalSource as UIElement)));
        InitializeEditing();
        Finder = new TableFinder(this);
        InitializeFinding();
        CommandBindings.Add(new CommandBinding(ImportCommand, (_, _) => Import(), (_, e) => e.CanExecute = CanImportRows));
        Formats.CollectionChanged += (_, _) => RefreshFormats();
        Columns.CollectionChanged += OnColumnsChanged;
        Loaded += (_, _) => { UpdateFilterableColumns(); KeepStart(); QueueRefresh(); };
    }

    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(UiTable), new PropertyMetadata(null));
    public static readonly DependencyProperty ToolbarContentProperty = DependencyProperty.Register(
        nameof(ToolbarContent), typeof(object), typeof(UiTable), new PropertyMetadata(null, (d, e) =>
        {
            // A child of the table, so that bindings in it find the table and the names of the page, also on a page that is hidden at first.
            ((UiTable)d).RemoveLogicalChild(e.OldValue);
            if (e.NewValue is DependencyObject content && LogicalTreeHelper.GetParent(content) is null) ((UiTable)d).AddLogicalChild(content);
        }));
    public static readonly DependencyProperty ShowToolbarProperty = DependencyProperty.Register(
        nameof(ShowToolbar), typeof(bool), typeof(UiTable), new PropertyMetadata(true));
    public static readonly DependencyProperty ShowFooterProperty = DependencyProperty.Register(
        nameof(ShowFooter), typeof(bool), typeof(UiTable), new PropertyMetadata(true));
    public static readonly DependencyProperty ShowPrintButtonProperty = DependencyProperty.Register(
        nameof(ShowPrintButton), typeof(bool), typeof(UiTable), new PropertyMetadata(false));
    public static readonly DependencyProperty ShowExportButtonProperty = DependencyProperty.Register(
        nameof(ShowExportButton), typeof(bool), typeof(UiTable), new PropertyMetadata(false));
    public static readonly DependencyProperty EmptyTextProperty = DependencyProperty.Register(
        nameof(EmptyText), typeof(string), typeof(UiTable), new PropertyMetadata(UiTexts.Get("No rows to show")));
    public static readonly DependencyProperty SearchTextProperty = DependencyProperty.Register(
        nameof(SearchText), typeof(string), typeof(UiTable),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiTable)d).ApplyFilter()));
    public static readonly DependencyProperty RowFilterProperty = DependencyProperty.Register(
        nameof(RowFilter), typeof(Predicate<object>), typeof(UiTable), new PropertyMetadata(null, (d, _) => ((UiTable)d).ApplyFilter()));
    public static readonly DependencyProperty AllowFilteringProperty = DependencyProperty.Register(
        nameof(AllowFiltering), typeof(bool), typeof(UiTable), new PropertyMetadata(true, (d, _) => ((UiTable)d).UpdateFilterableColumns()));
    public static readonly DependencyProperty AllowGroupingProperty = DependencyProperty.Register(
        nameof(AllowGrouping), typeof(bool), typeof(UiTable), new PropertyMetadata(true));
    public static readonly DependencyProperty GroupByProperty = DependencyProperty.Register(
        nameof(GroupBy), typeof(string), typeof(UiTable), new PropertyMetadata(null, (d, _) => ((UiTable)d).ApplyGrouping()));
    public static readonly DependencyProperty ShowGroupSummariesProperty = DependencyProperty.Register(
        nameof(ShowGroupSummaries), typeof(bool), typeof(UiTable), new PropertyMetadata(false, (d, _) => ((UiTable)d).SummariesChanged?.Invoke()));

    private static readonly DependencyPropertyKey IsFilteredKey = DependencyProperty.RegisterReadOnly(
        nameof(IsFiltered), typeof(bool), typeof(UiTable), new PropertyMetadata(false));
    public static readonly DependencyProperty IsFilteredProperty = IsFilteredKey.DependencyProperty;
    private static readonly DependencyPropertyKey StatusTextKey = DependencyProperty.RegisterReadOnly(
        nameof(StatusText), typeof(string), typeof(UiTable), new PropertyMetadata(""));
    public static readonly DependencyProperty StatusTextProperty = StatusTextKey.DependencyProperty;
    private static readonly DependencyPropertyKey HasSummariesKey = DependencyProperty.RegisterReadOnly(
        nameof(HasSummaries), typeof(bool), typeof(UiTable), new PropertyMetadata(false));
    public static readonly DependencyProperty HasSummariesProperty = HasSummariesKey.DependencyProperty;
    private static readonly DependencyPropertyKey HorizontalOffsetKey = DependencyProperty.RegisterReadOnly(
        nameof(HorizontalOffset), typeof(double), typeof(UiTable), new PropertyMetadata(0.0));
    public static readonly DependencyProperty HorizontalOffsetProperty = HorizontalOffsetKey.DependencyProperty;

    protected override IEnumerator LogicalChildren
    {
        get
        {
            var children = new List<object>();
            for (var inner = base.LogicalChildren; inner?.MoveNext() == true;) children.Add(inner.Current);
            if (ToolbarContent is DependencyObject content && LogicalTreeHelper.GetParent(content) == this) children.Add(content);
            return children.GetEnumerator();
        }
    }

    public string? Title { get => (string?)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    /// <summary>Extra toolbar content, shown left of the search box.</summary>
    public object? ToolbarContent { get => GetValue(ToolbarContentProperty); set => SetValue(ToolbarContentProperty, value); }
    public bool ShowToolbar { get => (bool)GetValue(ShowToolbarProperty); set => SetValue(ShowToolbarProperty, value); }
    public bool ShowFooter { get => (bool)GetValue(ShowFooterProperty); set => SetValue(ShowFooterProperty, value); }
    /// <summary>Shows a <see cref="Reports.UiPrintButton"/> in the toolbar. Its Printing event bubbles to here.</summary>
    public bool ShowPrintButton { get => (bool)GetValue(ShowPrintButtonProperty); set => SetValue(ShowPrintButtonProperty, value); }
    /// <summary>Shows a <see cref="Reports.UiExportButton"/> in the toolbar.</summary>
    public bool ShowExportButton { get => (bool)GetValue(ShowExportButtonProperty); set => SetValue(ShowExportButtonProperty, value); }
    public string EmptyText { get => (string)GetValue(EmptyTextProperty); set => SetValue(EmptyTextProperty, value); }
    /// <summary>Keeps rows where every word appears in some visible column's displayed text.</summary>
    public string SearchText { get => (string)GetValue(SearchTextProperty); set => SetValue(SearchTextProperty, value); }
    /// <summary>The app's own filter, combined with the search and the column filters.</summary>
    public Predicate<object>? RowFilter { get => (Predicate<object>?)GetValue(RowFilterProperty); set => SetValue(RowFilterProperty, value); }
    public bool AllowFiltering { get => (bool)GetValue(AllowFilteringProperty); set => SetValue(AllowFilteringProperty, value); }
    public bool AllowGrouping { get => (bool)GetValue(AllowGroupingProperty); set => SetValue(AllowGroupingProperty, value); }
    /// <summary>Property path to group by, or several separated by commas.</summary>
    public string? GroupBy { get => (string?)GetValue(GroupByProperty); set => SetValue(GroupByProperty, value); }
    /// <summary>Shows the totals of the columns with a <c>UiColumn.Summary</c> in the heading of each group too.</summary>
    public bool ShowGroupSummaries { get => (bool)GetValue(ShowGroupSummariesProperty); set => SetValue(ShowGroupSummariesProperty, value); }
    /// <summary>True while a search or a column filter is active.</summary>
    public bool IsFiltered => (bool)GetValue(IsFilteredProperty);
    public string StatusText => (string)GetValue(StatusTextProperty);
    public bool HasSummaries => (bool)GetValue(HasSummariesProperty);
    public double HorizontalOffset => (double)GetValue(HorizontalOffsetProperty);
    public IReadOnlyList<SummaryCell> Summaries { get; private set; } = [];

    internal event Action? SummariesChanged;

    private protected CultureInfo Culture => Language.GetSpecificCulture();

    // ---- What a table with another arrangement of its rows replaces ----

    /// <summary>Every row, before search and filters.</summary>
    private protected virtual IEnumerable<object> AllRows => Items.SourceCollection.Cast<object>();
    /// <summary>The rows that count for the summaries.</summary>
    internal virtual List<object> RowsToSummarize => SummaryRows ?? [.. Items.Cast<object>().Where(row => row != CollectionView.NewItemPlaceholder)];
    private protected virtual bool CanGroupRows => Items.CanGroup;
    private protected virtual void SetFilter(Predicate<object>? filter) => Items.Filter = filter;
    private protected virtual bool CanHide(DataGridColumn column) => column is not (UiDetailsColumn or UiDragColumn);
    /// <summary>What the footer says after the number of rows.</summary>
    private protected virtual string? StatusNote => null;
    private protected virtual void AddHeaderMenuItems(Action<string, bool, Action> add) { }

    private protected virtual void SetSort(string path, ListSortDirection? direction) =>
        SetSorts(direction is { } d ? [new TableLayout.Sort(path, d == ListSortDirection.Descending)] : []);

    private protected virtual (int Shown, int Total) CountRows()
    {
        var rows = Items.Count;
        // The row for adding a new one can be first or last.
        if (rows > 0 && (Items[rows - 1] == CollectionView.NewItemPlaceholder || Items[0] == CollectionView.NewItemPlaceholder)) rows--;
        return (rows, Items.SourceCollection is ICollection source and not ItemCollection ? source.Count : rows);
    }

    // ---- Filtering ----

    /// <summary>Keeps only rows whose displayed text in this column is one of the values. Null removes the filter, with its condition.</summary>
    public void SetColumnFilter(DataGridColumn column, IEnumerable<string>? values)
    {
        if (values is null)
        {
            _filters.Remove(column);
            _conditions.Remove(column);
        }
        else _filters[column] = values.ToHashSet();
        ApplyFilter();
    }

    public void ClearFilters()
    {
        _filters.Clear();
        _conditions.Clear();
        SetCurrentValue(AdvancedFilterProperty, null);
        SetCurrentValue(SearchTextProperty, "");
        ApplyFilter();
    }

    /// <summary>The column's distinct values among the rows that pass every other filter.</summary>
    internal List<FilterValue> GetFilterValues(DataGridColumn column)
    {
        if (CellReader.For(column, Culture) is not { } reader) return [];
        var others = BuildFilter(except: column);
        var active = _filters.GetValueOrDefault(column);
        return AllRows
            .Where(row => row != CollectionView.NewItemPlaceholder && (others is null || others(row)))
            .Select(row => (Value: reader.Value(row), Text: reader.Text(row)))
            .GroupBy(cell => cell.Text)
            .Select(group => (group.First().Value, Text: group.Key, Count: group.Count()))
            .OrderBy(cell => reader.HasOwnText && cell.Value is not Enum ? cell.Text : cell.Value, Comparer<object?>.Create(CompareValues))
            .Select(cell => new FilterValue(cell.Text, cell.Count, active?.Contains(cell.Text) ?? true))
            .ToList();
    }

    /// <summary>The values that another filter hides, and whether the filter of this column lets them through. The user cannot see them there, so they stay as they are.</summary>
    private Dictionary<string, bool> GetHiddenValues(DataGridColumn column)
    {
        if (_filters.GetValueOrDefault(column) is not { } active || BuildFilter(except: column) is not { } others || CellReader.For(column, Culture) is not { } reader) return [];
        var hidden = AllRows.Where(row => row != CollectionView.NewItemPlaceholder && !others(row)).Select(reader.Text).ToHashSet();
        hidden.ExceptWith(AllRows.Where(row => row != CollectionView.NewItemPlaceholder && others(row)).Select(reader.Text));
        return hidden.ToDictionary(text => text, active.Contains);
    }

    private Predicate<object>? BuildFilter(DataGridColumn? except = null)
    {
        var tests = new List<Predicate<object>>();
        if (_baseFilter is not null) tests.Add(_baseFilter);
        if (RowFilter is not null) tests.Add(RowFilter);
        foreach (var (column, allowed) in _filters)
            if (column != except && CellReader.For(column, Culture) is { } reader)
                tests.Add(row => allowed.Contains(reader.Text(row)));
        AddConditions(tests, except);

        var words = (SearchText ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length > 0)
        {
            var readers = Columns.Where(c => c.Visibility == Visibility.Visible)
                .Select(c => CellReader.For(c, Culture)).OfType<CellReader>().ToArray();
            tests.Add(row =>
            {
                // Formatting is the slow part, so a cell's text is made only when the cells before it did not decide.
                var texts = new string?[readers.Length];
                foreach (var word in words)
                {
                    var found = false;
                    for (var i = 0; i < readers.Length && !found; i++)
                        found = (texts[i] ??= readers[i].Text(row)).Contains(word, StringComparison.CurrentCultureIgnoreCase);
                    if (!found) return false;
                }
                return true;
            });
        }
        return tests.Count == 0 ? null : row => tests.TrueForAll(test => test(row));
    }

    private void ApplyFilter()
    {
        foreach (var column in Columns) UiColumn.SetIsFiltered(column, _filters.ContainsKey(column) || _conditions.ContainsKey(column));
        SetValue(IsFilteredKey, _filters.Count > 0 || _conditions.Count > 0 || AdvancedFilter is not null || !string.IsNullOrWhiteSpace(SearchText));
        if (!Items.CanFilter) return;

        // A view refuses to refilter during an edit.
        if (!CommitEdit(DataGridEditingUnit.Row, true)) CancelEdit(DataGridEditingUnit.Row);
        if (!_ownsFilter)
        {
            // Without rows yet, the items kept the table's own filter for the rows to come.
            _baseFilter = Items.Filter == _ownFilter ? null : Items.Filter;
            _ownsFilter = true;
        }
        SetFilter(_ownFilter = BuildFilter());
        QueueRefresh();
    }

    private void OpenFilter(DataGridColumnHeader? header)
    {
        if (header?.Column is not { } column || _filterPopup is null || _filterPanel is null) return;
        _filterColumn = column;
        _filterPanel.Load(GetFilterValues(column), KindOf(column), _conditions.GetValueOrDefault(column), Culture, GetHiddenValues(column));
        _filterPopup.PlacementTarget = header;
        _filterPopup.IsOpen = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, _filterPanel.FocusSearch);
    }

    private void OnFilterApplied(HashSet<string>? values, FilterCondition? condition)
    {
        if (_filterPopup is not null) _filterPopup.IsOpen = false;
        if (_filterColumn is not { } column) return;
        if (condition is null) _conditions.Remove(column);
        else _conditions[column] = condition with { Column = IdOf(column) };
        if (values is null) _filters.Remove(column);
        else _filters[column] = values;
        ApplyFilter();
    }

    private void UpdateFilterableColumns()
    {
        foreach (var column in Columns)
            UiColumn.SetCanFilter(column, AllowFiltering && Items.CanFilter
                && UiColumn.GetAllowFilter(column) && CellReader.For(column, Culture) is not null);
    }

    // ---- Grouping and column menus ----

    private string[] GroupPaths => (GroupBy ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private void ApplyGrouping()
    {
        if (!CanGroupRows) return;
        if (!CommitEdit(DataGridEditingUnit.Row, true)) CancelEdit(DataGridEditingUnit.Row);
        using (Items.DeferRefresh())
        {
            Items.GroupDescriptions.Clear();
            foreach (var path in GroupPaths) Items.GroupDescriptions.Add(new PropertyGroupDescription(path));
        }
        // The order of the rows has the groups in it.
        if (SortableView?.CustomSort is RowOrder order) SetSorts(order.Sorts);
    }

    protected override void OnContextMenuOpening(ContextMenuEventArgs e)
    {
        base.OnContextMenuOpening(e);
        if (IsOutsideGrid(e.OriginalSource)) return;
        if (FindAncestor<DataGridColumnHeader>(e.OriginalSource as DependencyObject) is not { Column: { } column } header)
        {
            // An editor has a menu of its own, and so may the app's table, rows or cells.
            if (!AllowBlockEdit || e.Handled || ContextMenu is not null || FindAncestor<DataGridCell>(e.OriginalSource as DependencyObject) is not { IsEditing: false, ContextMenu: null } cell
                || FindAncestor<DataGridRow>(cell) is { ContextMenu: not null }) return;
            e.Handled = true;
            OpenCellMenu(cell);
            return;
        }
        e.Handled = true;

        var menu = new ContextMenu { PlacementTarget = header };
        void Add(string text, bool enabled, Action action)
        {
            var item = new MenuItem { Header = text, IsEnabled = enabled };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }
        var path = column.SortMemberPath;
        var canSort = CanUserSortColumns && column.CanUserSort && !string.IsNullOrEmpty(path) && Items.CanSort;
        Add(UiTexts.Get("Sort ascending"), canSort, () => SortBy(column, ListSortDirection.Ascending));
        Add(UiTexts.Get("Sort descending"), canSort, () => SortBy(column, ListSortDirection.Descending));
        Add(UiTexts.Get("Clear sort"), CurrentSorts.Count > 0 || Columns.Any(c => c.SortDirection is not null), () => SortBy(column, null));
        if (AllowGrouping && CanGroupRows)
        {
            menu.Items.Add(new Separator());
            Add(UiTexts.Get("Group by this column"), column is not UiSparklineColumn && !string.IsNullOrEmpty(path) && !GroupPaths.Contains(path),
                () => SetCurrentValue(GroupByProperty, string.Join(",", GroupPaths.Append(path))));
            Add(UiTexts.Get("Clear grouping"), GroupPaths.Length > 0, () => SetCurrentValue(GroupByProperty, null));
        }
        menu.Items.Add(new Separator());
        AddHeaderMenuItems(Add);
        Add(UiTexts.Get("Hide column"), CanHide(column) && Columns.Count(c => c.Visibility == Visibility.Visible) > 1,
            () => SetColumnVisible(column, false));
        menu.IsOpen = true;
    }

    /// <summary>Sorts by one column, or clears all sorting when the direction is null.</summary>
    public void SortBy(DataGridColumn column, ListSortDirection? direction)
    {
        if (!Items.CanSort) return;
        if (!CommitEdit(DataGridEditingUnit.Row, true)) CancelEdit(DataGridEditingUnit.Row);
        SetSort(column.SortMemberPath, direction);
        foreach (var other in Columns) other.SortDirection = null;
        column.SortDirection = direction;
    }

    private void OpenColumnMenu(UIElement? target)
    {
        var menu = new ContextMenu { PlacementTarget = target ?? this, Placement = PlacementMode.Bottom };
        foreach (var column in Columns.Where(c => c is not (UiDetailsColumn or UiDragColumn)).OrderBy(c => c.DisplayIndex))
        {
            var visible = column.Visibility == Visibility.Visible;
            var item = new MenuItem
            {
                Header = Reports.TableData.TitleOf(column) is { Length: > 0 } text ? text : "(No title)",
                IsCheckable = true, IsChecked = visible, StaysOpenOnClick = true, IsEnabled = !visible || CanHide(column),
            };
            item.Click += (_, _) =>
            {
                // The last visible column stays, or there would be no header left.
                if (!item.IsChecked && Columns.Count(c => c.Visibility == Visibility.Visible) == 1) item.IsChecked = true;
                else SetColumnVisible(column, item.IsChecked);
            };
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }

    private void SetColumnVisible(DataGridColumn column, bool visible)
    {
        column.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        // Search looks at visible columns only.
        if (!string.IsNullOrWhiteSpace(SearchText)) ApplyFilter();
    }

    // ---- Summaries and status ----

    // A page that is printed without being shown may be measured and printed before a queued refresh runs.
    protected override Size MeasureOverride(Size availableSize)
    {
        if (_refreshPending && PresentationSource.FromVisual(this) is null) RefreshSummaries();
        return base.MeasureOverride(availableSize);
    }

    /// <summary>What a page of a report totals: the rows of all pages. Null uses the table's own rows.</summary>
    internal List<object>? SummaryRows { get; set; }
    internal bool HideSummaries { get; set; }

    /// <summary>Recomputes summaries and status. Call after changing row values in code; edits and list changes do it themselves.</summary>
    public void RefreshSummaries()
    {
        _refreshPending = false;
        _refreshTimer?.Stop();
        var started = Stopwatch.GetTimestamp();
        var cells = HideSummaries ? [] : MakeSummaries();
        Summaries = cells;
        SetValue(HasSummariesKey, cells.Count > 0);
        SummariesChanged?.Invoke();
        // One row can be right or wrong by the others, so the colors of all in view are looked at again.
        if (HasFormats)
            foreach (var row in _liveRows) ShowFormat(row);
        RefreshNames();
        UpdateStatus();
        Finder.OnTableChanged();
        _refreshCost = Stopwatch.GetElapsedTime(started);
        _refreshedAt = Stopwatch.GetTimestamp();
    }

    private protected virtual List<SummaryCell> MakeSummaries()
    {
        return SummarizeRows(Columns.Any(c => UiColumn.GetSummary(c) != SummaryKind.None) ? RowsToSummarize : []);
    }

    private List<SummaryCell> SummarizeRows(List<object> rows)
    {
        var cells = new List<SummaryCell>();
        foreach (var column in Columns)
        {
            var kind = UiColumn.GetSummary(column);
            if (kind != SummaryKind.None && CellReader.For(column, Culture) is { } reader)
                cells.Add(new SummaryCell(column, Caption(kind), Summarize(kind, rows, reader, UiColumn.GetSummaryFormat(column))));
        }
        return cells;
    }

    /// <summary>
    /// The totals of a group. On paper a group can go on over several pages, so there they come from the table on screen.
    /// </summary>
    internal List<SummaryCell> SummariesOf(CollectionViewGroup group)
    {
        if (!ShowGroupSummaries) return [];
        var rows = RowsIn(group);
        if (FormatSource is { } source)
        {
            if (PathTo(Items.Groups, group) is not { } path) return [];
            CollectionViewGroup? whole = null;
            foreach (var step in path) whole = (whole?.Items ?? source.Items.Groups)?.OfType<CollectionViewGroup>().FirstOrDefault(g => Equals(g.Name, step.Name));
            if (whole is not null) rows = RowsIn(whole);
        }
        return SummarizeRows(rows);

        static List<object> RowsIn(CollectionViewGroup group) =>
            [.. group.Items.SelectMany(i => i is CollectionViewGroup inner ? RowsIn(inner) : i == CollectionView.NewItemPlaceholder ? [] : (IEnumerable<object>)[i])];
    }

    private void UpdateStatus()
    {
        _statusPending = false;
        var (rows, total) = CountRows();
        var status = rows == total ? UiTexts.Fill($"{total:N0} rows") : UiTexts.Fill($"{rows:N0} of {total:N0} rows");
        if (SelectedItems.Count > 1) status += UiTexts.Fill($"  ·  {SelectedItems.Count:N0} selected");
        if (StatusNote is { } note) status += $"  ·  {note}";
        if (_editNote is not null) status += $"  ·  {_editNote}";
        SetValue(StatusTextKey, status);
    }

    private static string Caption(SummaryKind kind) => kind switch
    {
        SummaryKind.Average => UiTexts.Get("Avg"),
        SummaryKind.Sum => UiTexts.Get("Sum"),
        SummaryKind.Count => UiTexts.Get("Count"),
        SummaryKind.Min => UiTexts.Get("Min"),
        SummaryKind.Max => UiTexts.Get("Max"),
        _ => kind.ToString(),
    };

    private static string Summarize(SummaryKind kind, List<object> rows, CellReader reader, string? format)
    {
        if (kind == SummaryKind.Count) return rows.Count.ToString(format ?? "N0", CultureInfo.CurrentCulture);
        var values = rows.Select(reader.Value).Where(v => v is not null).ToList();
        if (values.Count == 0) return "–";
        if (kind is SummaryKind.Min or SummaryKind.Max)
        {
            var comparer = Comparer<object?>.Create(CompareValues);
            return reader.Format(kind == SummaryKind.Min ? values.Min(comparer) : values.Max(comparer), format);
        }
        try
        {
            var sum = values.Sum(v => Convert.ToDecimal(v, CultureInfo.InvariantCulture));
            return reader.Format(kind == SummaryKind.Sum ? sum : sum / values.Count, format);
        }
        catch (Exception e) when (e is FormatException or InvalidCastException or OverflowException)
        {
            return "–"; // not a numeric column
        }
    }

    // Summaries read every row. In a large table that changes all the time they would leave no time for anything else, so
    // there they wait for five times as long as they last took. The status is cheap and always follows at once.
    private const int LargeTable = 10_000, RestFactor = 5;

    private protected void QueueRefresh()
    {
        QueueStatus();
        if (_refreshPending) return;
        _refreshPending = true;
        var rest = Items.Count < LargeTable || _refreshedAt == 0 ? TimeSpan.Zero
            : _refreshCost * RestFactor - Stopwatch.GetElapsedTime(_refreshedAt);
        if (rest <= TimeSpan.Zero)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Background, RefreshIfPending);
            return;
        }
        if (_refreshTimer is null)
        {
            _refreshTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher);
            _refreshTimer.Tick += (_, _) => { _refreshTimer.Stop(); RefreshIfPending(); };
        }
        _refreshTimer.Interval = rest;
        _refreshTimer.Start();
    }

    private void RefreshIfPending()
    {
        if (_refreshPending) RefreshSummaries();
    }

    private void QueueStatus()
    {
        if (_statusPending) return;
        _statusPending = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () => { if (_statusPending) UpdateStatus(); });
    }

    // ---- DataGrid integration ----

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (_filterPanel is not null) _filterPanel.Applied -= OnFilterApplied;
        _toolbar = GetTemplateChild("PART_Toolbar") as FrameworkElement;
        _filterPopup = GetTemplateChild("PART_FilterPopup") as Popup;
        _filterPanel = GetTemplateChild("PART_FilterPanel") as UiTableFilterPanel;
        if (_filterPanel is not null) _filterPanel.Applied += OnFilterApplied;
        AttachViewPopup();
        HookFindBar();
        _builderPopup = GetTemplateChild("PART_BuilderPopup") as Popup;
        if (_builder is not null) _builder.Applied -= OnBuilderApplied;
        _builder = GetTemplateChild("PART_Builder") as UiFilterBuilder;
        if (_builder is not null)
        {
            _builder.Table = this;
            _builder.Applied += OnBuilderApplied;
        }
        if (GroupStyle.Count == 0 && TryFindResource("Ui.Table.Group") is Style group)
            GroupStyle.Add(new GroupStyle { ContainerStyle = group });
        _viewer = GetTemplateChild("DG_ScrollViewer") as ScrollViewer;
        if (_viewer is { } viewer)
            viewer.ScrollChanged += (_, e) =>
            {
                // Those of tables and lists in the rows bubble through here as well.
                if (e.OriginalSource != viewer) return;
                SetValue(HorizontalOffsetKey, e.HorizontalOffset);
                ShowDetailsWidth();
            };
    }

    private void OnBuilderApplied(object? sender, EventArgs e)
    {
        if (_builderPopup is not null) _builderPopup.IsOpen = false;
    }

    protected override void OnItemsSourceChanged(IEnumerable oldValue, IEnumerable newValue)
    {
        // Give the old view back the filter it came with.
        if (_ownsFilter && oldValue is not null && CollectionViewSource.GetDefaultView(oldValue) is { CanFilter: true } old)
            old.Filter = _baseFilter;
        _ownsFilter = false;
        _baseFilter = null;
        base.OnItemsSourceChanged(oldValue, newValue);
        UpdateFilterableColumns();
        ClearUndo();
        _openDetails.Clear();
        ShowWaitingSorts();
        if (IsFiltered || RowFilter is not null) ApplyFilter();
        if (GroupPaths.Length > 0) ApplyGrouping();
        QueueRefresh();
    }

    protected override void OnItemsChanged(NotifyCollectionChangedEventArgs e)
    {
        base.OnItemsChanged(e);
        QueueRefresh();
    }

    protected override void OnSelectionChanged(SelectionChangedEventArgs e)
    {
        base.OnSelectionChanged(e);
        // Selection events from a ComboBox inside a cell bubble through here as well.
        if (!ReferenceEquals(e.OriginalSource, this)) return;
        _editNote = null;
        QueueStatus();
    }

    protected override void OnSelectedCellsChanged(SelectedCellsChangedEventArgs e)
    {
        base.OnSelectedCellsChanged(e);
        if (_editNote is null) return;
        _editNote = null;
        QueueStatus();
    }

    protected override void OnRowEditEnding(DataGridRowEditEndingEventArgs e)
    {
        base.OnRowEditEnding(e);
        QueueRefresh();
    }

    private void OnColumnsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null && e.Action != NotifyCollectionChangedAction.Move)
            foreach (DataGridColumn column in e.OldItems)
            {
                _filters.Remove(column);
                _conditions.Remove(column);
            }
        UpdateFilterableColumns();
        PrepareDetails();
        if (Columns.Any(c => c is UiDragColumn)) SetCurrentValue(AllowDropProperty, true);
        _formatTests = null;
        QueueRefresh();
    }

    // Typing in the toolbar or the filter drop-down must not reach the grid's own key handling, which would
    // move the current cell or begin an edit.
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && new[] { _filterPopup, _builderPopup, _viewPopup }.FirstOrDefault(p => p is { IsOpen: true }) is { } open)
        {
            open.IsOpen = false;
            e.Handled = true;
        }
        else if (IsOutsideGrid(e.OriginalSource) || FindAncestor<UiDropDownField>(e.OriginalSource as DependencyObject) is { IsDropDownOpen: true })
        {
            // Nothing. The arrow keys in an open color drop-down are its own too.
        }
        else if (MoveByKey(e)) e.Handled = true;
        else if (e.OriginalSource is DataGridCell { IsEditing: false } cell && cell.Column is IPressColumn press && e.Key == Key.Space && Keyboard.Modifiers == ModifierKeys.None)
        {
            press.Press(cell);
            e.Handled = true;
        }
        else if (e.OriginalSource is DataGridCell { IsEditing: false, IsReadOnly: false, Column: UiEditorColumn or UiSuggestColumn } && UiEditorColumn.IsOpenKey(e)) e.Handled = BeginEdit(e);
        else base.OnKeyDown(e);
    }

    protected override void OnTextInput(TextCompositionEventArgs e)
    {
        // Text columns of WPF do this for themselves.
        if (e.OriginalSource is DataGridCell { IsEditing: false, IsReadOnly: false, Column: UiEditorColumn } && e.Text is { Length: > 0 } text && !char.IsControl(text[0]))
        {
            e.Handled = BeginEdit(e);
            return;
        }
        if (!IsOutsideGrid(e.OriginalSource)) base.OnTextInput(e);
    }

    private bool IsOutsideGrid(object source)
    {
        for (var node = source as DependencyObject; node is not null && node != this; node = ParentOf(node))
            // What is in the details of a row has keys, commands and menus of its own.
            if (node is DataGridDetailsPresenter || node == _toolbar || node == _findBar || node == _filterPanel || node == _builder || node == _viewPopup) return true;
        return false;
    }

    private static DependencyObject? ParentOf(DependencyObject node) =>
        (node is Visual ? VisualTreeHelper.GetParent(node) : null) ?? LogicalTreeHelper.GetParent(node);

    private static T? FindAncestor<T>(DependencyObject? node) where T : DependencyObject
    {
        while (node is not null and not T) node = ParentOf(node);
        return node as T;
    }
}
