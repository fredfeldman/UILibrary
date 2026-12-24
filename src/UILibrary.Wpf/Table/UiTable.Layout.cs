using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Table;

// Saved layouts and named views.
public partial class UiTable
{
    /// <summary>Opens the menu with the views of the table.</summary>
    public static readonly RoutedCommand OpenViewsCommand = new(nameof(OpenViewsCommand), typeof(UiTable));

    public static readonly DependencyProperty ShowViewsButtonProperty = DependencyProperty.Register(
        nameof(ShowViewsButton), typeof(bool), typeof(UiTable), new PropertyMetadata(false));
    private static readonly DependencyPropertyKey CurrentViewKey = DependencyProperty.RegisterReadOnly(
        nameof(CurrentView), typeof(string), typeof(UiTable), new PropertyMetadata(null));
    public static readonly DependencyProperty CurrentViewProperty = CurrentViewKey.DependencyProperty;

    private readonly List<(string Name, TableLayout Layout)> _views = [];
    private TableLayout? _startLayout;
    private TableLayoutFile? _waitingLayout;                    // loaded before there were columns
    private IReadOnlyList<TableLayout.Sort>? _waitingSorts;     // loaded before there were rows, whose arrival clears the sorting
    private Popup? _viewPopup;
    private TextBox? _viewName;

    /// <summary>Shows a button in the toolbar with the views, where the user can save, show and delete them. Keep them with <see cref="SaveLayout"/>.</summary>
    public bool ShowViewsButton { get => (bool)GetValue(ShowViewsButtonProperty); set => SetValue(ShowViewsButtonProperty, value); }
    /// <summary>The view that was last shown or saved. The user may have changed the table since. Null for none.</summary>
    public string? CurrentView => (string?)GetValue(CurrentViewProperty);
    /// <summary>The names of the views, in the order of the menu.</summary>
    public IReadOnlyList<string> ViewNames => [.. _views.Select(v => v.Name)];

    /// <summary>After a view was saved or deleted, for an app that keeps the layout at once and not only when it closes.</summary>
    public event EventHandler? ViewsChanged;

    // ---- For the app ----

    /// <summary>The columns, sorting, groups, filters and search as JSON, with all named views.</summary>
    public string SaveLayout()
    {
        KeepStart();
        return (_waitingLayout ?? new TableLayoutFile(Capture(), [.. _views], CurrentView)).Save();
    }

    /// <summary>
    /// Brings back what <see cref="SaveLayout"/> gave. A column that the text does not have stays at its place, and one that the table does not have is left out.
    /// Can come before the rows, and before generated columns.
    /// </summary>
    /// <exception cref="System.IO.InvalidDataException">The text is not a layout. The table stays as it is.</exception>
    public void LoadLayout(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        var file = TableLayoutFile.Load(json);
        _views.Clear();
        _views.AddRange(file.Views);
        SetValue(CurrentViewKey, file.View);
        if (Columns.Count == 0) _waitingLayout = file;
        else
        {
            KeepStart();
            Show(file.Current);
        }
    }

    /// <summary>Goes back to how the table was before the user or a layout changed it. The views stay.</summary>
    public void ResetLayout()
    {
        KeepStart();
        SetValue(CurrentViewKey, null);
        if (_startLayout is not null) Show(_startLayout);
    }

    /// <summary>Gives the table as it is now a name. A view with that name is replaced.</summary>
    public void SaveView(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        KeepStart();
        name = name.Trim();
        var view = (name, Capture());
        var index = FindView(name);
        if (index < 0) _views.Add(view);
        else _views[index] = view;
        SetValue(CurrentViewKey, name);
        ViewsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Makes the table look as when the view was saved. False when there is no such view.</summary>
    public bool ShowView(string name)
    {
        if (FindView(name) is not (>= 0 and var index)) return false;
        KeepStart();
        Show(_views[index].Layout);
        SetValue(CurrentViewKey, _views[index].Name);
        return true;
    }

    /// <summary>Forgets a view. The table stays as it is. False when there is no such view.</summary>
    public bool DeleteView(string name)
    {
        if (FindView(name) is not (>= 0 and var index)) return false;
        if (_views[index].Name == CurrentView) SetValue(CurrentViewKey, null);
        _views.RemoveAt(index);
        ViewsChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private int FindView(string name) => _views.FindIndex(v => string.Equals(v.Name, name?.Trim(), StringComparison.CurrentCultureIgnoreCase));

    // ---- Reading and setting ----

    private void KeepStart()
    {
        if (_startLayout is null && Columns.Count > 0) _startLayout = Capture();
    }

    // Before the table is shown, its columns have no place yet.
    private List<DataGridColumn> ColumnsInOrder() => [.. Columns.Select((c, i) => (Column: c, Place: c.DisplayIndex < 0 ? i : c.DisplayIndex)).OrderBy(c => c.Place).Select(c => c.Column)];

    private protected virtual IReadOnlyList<TableLayout.Sort> CurrentSorts => [.. Items.SortDescriptions.Select(s => new TableLayout.Sort(s.PropertyName, s.Direction == ListSortDirection.Descending))];

    private protected virtual void SetSorts(IReadOnlyList<TableLayout.Sort> sorts)
    {
        using (Items.DeferRefresh())
        {
            Items.SortDescriptions.Clear();
            foreach (var sort in sorts) Items.SortDescriptions.Add(new SortDescription(sort.Path, DirectionOf(sort)));
        }
    }

    private protected static ListSortDirection DirectionOf(TableLayout.Sort sort) => sort.IsDescending ? ListSortDirection.Descending : ListSortDirection.Ascending;

    private TableLayout Capture() => new(
        [.. ColumnsInOrder().Select(c => new TableLayout.Column(IdOf(c), WidthOf(c), c.Visibility == Visibility.Visible, _filters.GetValueOrDefault(c)?.Order(StringComparer.CurrentCulture).ToList(), _conditions.GetValueOrDefault(c)))],
        _waitingSorts ?? CurrentSorts, GroupPaths, SearchText ?? "", AdvancedFilter);

    private static DataGridLength WidthOf(DataGridColumn column) => new(double.IsFinite(column.Width.Value) ? column.Width.Value : 1, column.Width.UnitType);

    private void Show(TableLayout layout)
    {
        if (!CommitEdit(DataGridEditingUnit.Row, true)) CancelEdit(DataGridEditingUnit.Row);
        var known = Columns.ToDictionary(IdOf);
        var before = ColumnsInOrder();
        var saved = layout.Columns.Where(c => known.ContainsKey(c.Id)).ToList();
        var order = saved.Select(c => known[c.Id]).ToList();
        // A column that is new in this version of the app comes after the one it follows now.
        foreach (var column in before.Where(c => !order.Contains(c)).ToList())
        {
            var place = before.IndexOf(column);
            order.Insert(place == 0 ? 0 : order.IndexOf(before[place - 1]) + 1, column);
        }
        _filters.Clear();
        _conditions.Clear();
        foreach (var column in saved)
        {
            var target = known[column.Id];
            target.Width = column.Width;
            target.Visibility = column.IsVisible || !CanHide(target) ? Visibility.Visible : Visibility.Collapsed;
            if (column.Values is { } values) _filters[target] = [.. values];
            if (column.Condition is { } condition) _conditions[target] = condition with { Column = column.Id };
        }
        // Without any column there would be no header to bring them back with.
        if (order.Count > 0 && order.TrueForAll(c => c.Visibility != Visibility.Visible)) order[0].Visibility = Visibility.Visible;
        for (var i = 0; i < order.Count; i++) order[i].DisplayIndex = i;

        // Sorting or grouping by a property that is gone would fail for each row.
        var paths = Columns.Select(c => c.SortMemberPath).Concat(_startLayout?.Sorts.Select(s => s.Path) ?? []).Concat(_startLayout?.Groups ?? []).Where(p => !string.IsNullOrEmpty(p)).ToHashSet();
        List<TableLayout.Sort> sorts = [.. layout.Sorts.Where(s => paths.Contains(s.Path))];
        _waitingSorts = ItemsSource is null && sorts.Count > 0 ? sorts : null;
        ShowSorts(sorts);
        if (CanGroupRows || ItemsSource is null) SetCurrentValue(GroupByProperty, layout.Groups.Where(paths.Contains).ToArray() is { Length: > 0 } groups ? string.Join(",", groups) : null);

        SetCurrentValue(AdvancedFilterProperty, layout.Filter);
        SetCurrentValue(SearchTextProperty, layout.Search);
        ApplyFilter();
    }

    private void ShowSorts(IReadOnlyList<TableLayout.Sort> sorts)
    {
        if (!Items.CanSort) return;
        SetSorts(sorts);
        foreach (var column in Columns)
            column.SortDirection = sorts.FirstOrDefault(s => s.Path == column.SortMemberPath) is { } sort ? DirectionOf(sort) : null;
    }

    private void ShowWaitingSorts()
    {
        if (_waitingSorts is not { } sorts || ItemsSource is null) return;
        _waitingSorts = null;
        ShowSorts(sorts);
    }

    protected override void OnAutoGeneratedColumns(EventArgs e)
    {
        base.OnAutoGeneratedColumns(e);
        if (_waitingLayout is not { } file) return;
        _waitingLayout = null;
        KeepStart();
        Show(file.Current);
    }

    // ---- For the user ----

    private void OpenViews(UIElement? target)
    {
        var menu = new ContextMenu { PlacementTarget = target ?? this, Placement = PlacementMode.Bottom };
        MenuItem Item(string text, Action action) // no access keys in names
        {
            var item = new MenuItem { Header = new TextBlock { Text = text } };
            item.Click += (_, _) => action();
            return item;
        }
        foreach (var name in ViewNames)
        {
            var item = Item(name, () => ShowView(name));
            item.IsChecked = name == CurrentView;
            menu.Items.Add(item);
        }
        if (_views.Count > 0) menu.Items.Add(new Separator());
        menu.Items.Add(Item("Back to the start layout", ResetLayout));
        menu.Items.Add(new Separator());
        if (CurrentView is { } current) menu.Items.Add(Item($"Save changes to “{current}”", () => SaveView(current)));
        menu.Items.Add(Item("Save as a new view…", () => AskViewName(target)));
        if (_views.Count > 0)
        {
            var delete = new MenuItem { Header = "Delete view" };
            foreach (var name in ViewNames) delete.Items.Add(Item(name, () => DeleteView(name)));
            menu.Items.Add(delete);
        }
        menu.IsOpen = true;
    }

    private void AskViewName(UIElement? target)
    {
        if (_viewPopup is null || _viewName is null) return;
        _viewName.Text = "";
        _viewPopup.PlacementTarget = target ?? this;
        _viewPopup.IsOpen = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => _viewName.Focus());
    }

    private void SaveNamedView()
    {
        if (string.IsNullOrWhiteSpace(_viewName?.Text)) return;
        SaveView(_viewName.Text);
        if (_viewPopup is not null) _viewPopup.IsOpen = false;
    }

    private void AttachViewPopup()
    {
        _viewPopup = GetTemplateChild("PART_ViewPopup") as Popup;
        _viewName = GetTemplateChild("PART_ViewName") as TextBox;
        if (_viewName is not null) _viewName.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            SaveNamedView();
            e.Handled = true;
        };
        if (GetTemplateChild("PART_SaveView") is ButtonBase save) save.Click += (_, _) => SaveNamedView();
    }
}
