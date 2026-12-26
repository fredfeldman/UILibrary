using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace UILibrary.Wpf.Table;

/// <summary>
/// A <see cref="UiTable"/> whose rows can have rows below them. The first column shows the tree. Columns, editing, search,
/// filters, totals, printing and export work as in the table.
/// </summary>
/// <remarks>
/// Set <see cref="Roots"/> instead of ItemsSource. The whole tree is read at once, and collections with INotifyCollectionChanged are followed.
/// An object has one place in the tree: where it is found twice, the last one counts.
/// </remarks>
public class UiTreeList : UiTable
{
    public static readonly RoutedCommand ExpandAllCommand = new(nameof(ExpandAllCommand), typeof(UiTreeList));
    public static readonly RoutedCommand CollapseAllCommand = new(nameof(CollapseAllCommand), typeof(UiTreeList));

    private readonly TreeRows _rows = [];
    private readonly Dictionary<object, TreeNode> _nodes = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<object, TreeNode> _bySource = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<TreeNode> _dirty = [];
    private TreeNode _root;
    private CellReader? _children;
    private Predicate<object>? _filter;
    private (Func<object, object?> Read, ListSortDirection Direction)? _sort;
    private string? _sortPath;

    static UiTreeList()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiTreeList), new FrameworkPropertyMetadata(typeof(UiTreeList)));
        AutoGenerateColumnsProperty.OverrideMetadata(typeof(UiTreeList), new FrameworkPropertyMetadata(false));
        // The grid would add and delete in the list of rows on show, where the objects do not come from.
        CanUserAddRowsProperty.OverrideMetadata(typeof(UiTreeList), new FrameworkPropertyMetadata(false, null, (_, _) => false));
        CanUserDeleteRowsProperty.OverrideMetadata(typeof(UiTreeList), new FrameworkPropertyMetadata(false, null, (_, _) => false));
    }

    public UiTreeList()
    {
        _root = new TreeNode(this, null, null) { Expanded = true };
        ItemsSource = _rows;
        // Not in the style of the tree list: from there it would lose to the implicit style of the cells.
        SetResourceReference(CellStyleProperty, "Ui.TreeList.Cell");
        Sorting += (_, e) =>
        {
            if (e.Handled) return;
            e.Handled = true;
            SortBy(e.Column, e.Column.SortDirection == ListSortDirection.Ascending ? ListSortDirection.Descending : ListSortDirection.Ascending);
        };
        Columns.CollectionChanged += (_, _) =>
        {
            if (Original is null)
                for (var i = 0; i < Columns.Count; i++) Columns[i].SetValue(IsTreeColumnProperty, i == 0);
        };
        CommandBindings.Add(new CommandBinding(ExpandAllCommand, (_, _) => ExpandAll()));
        CommandBindings.Add(new CommandBinding(CollapseAllCommand, (_, _) => CollapseAll()));
    }

    public static readonly DependencyProperty RootsProperty = DependencyProperty.Register(
        nameof(Roots), typeof(IEnumerable), typeof(UiTreeList), new PropertyMetadata(null, (d, _) =>
        {
            ((UiTreeList)d).Reload();
            ((UiTreeList)d).ClearUndo();
        }));
    public static readonly DependencyProperty ChildrenPathProperty = DependencyProperty.Register(
        nameof(ChildrenPath), typeof(string), typeof(UiTreeList), new PropertyMetadata(null, (d, _) => ((UiTreeList)d).Reload()));
    public static readonly DependencyProperty ChildrenSelectorProperty = DependencyProperty.Register(
        nameof(ChildrenSelector), typeof(Func<object, IEnumerable?>), typeof(UiTreeList), new PropertyMetadata(null, (d, _) => ((UiTreeList)d).Reload()));
    public static readonly DependencyProperty AutoExpandLevelsProperty = DependencyProperty.Register(
        nameof(AutoExpandLevels), typeof(int), typeof(UiTreeList), new PropertyMetadata(0, (d, _) => ((UiTreeList)d).OpenFirstLevels()));

    // On a row: its place in the tree. On a column: whether it shows the tree.
    internal static readonly DependencyProperty NodeProperty = DependencyProperty.RegisterAttached("Node", typeof(TreeNode), typeof(UiTreeList), new PropertyMetadata(null));
    internal static readonly DependencyProperty IsTreeColumnProperty = DependencyProperty.RegisterAttached("IsTreeColumn", typeof(bool), typeof(UiTreeList), new PropertyMetadata(false));
    internal static bool GetIsTreeColumn(DependencyObject d) => (bool)d.GetValue(IsTreeColumnProperty);

    /// <summary>The objects of the first level.</summary>
    public IEnumerable? Roots { get => (IEnumerable?)GetValue(RootsProperty); set => SetValue(RootsProperty, value); }
    /// <summary>Property of an object with the collection of the objects below it.</summary>
    public string? ChildrenPath { get => (string?)GetValue(ChildrenPathProperty); set => SetValue(ChildrenPathProperty, value); }
    /// <summary>Finds the objects below one in another way than by a property. Goes before <see cref="ChildrenPath"/>.</summary>
    public Func<object, IEnumerable?>? ChildrenSelector { get => (Func<object, IEnumerable?>?)GetValue(ChildrenSelectorProperty); set => SetValue(ChildrenSelectorProperty, value); }
    /// <summary>How many levels start open. Rows that are added later follow it too.</summary>
    public int AutoExpandLevels { get => (int)GetValue(AutoExpandLevelsProperty); set => SetValue(AutoExpandLevelsProperty, value); }

    /// <summary>The tree that this one is a page of, in a report.</summary>
    internal UiTreeList? Original { get; init; }
    internal bool HasFilter => _filter is not null;

    // ---- For the app ----

    public void Expand(object item) => SetExpanded(item, true);
    public void Collapse(object item) => SetExpanded(item, false);

    /// <summary>Whether a row is open. False for an object that is not in the tree.</summary>
    public bool IsExpanded(object item) => Find(item) is { IsExpanded: true };

    public void ExpandAll() => SetAll(true);
    public void CollapseAll() => SetAll(false);

    /// <summary>The object above one, or null at the first level and for an object that is not in the tree.</summary>
    public object? ParentOf(object item) => Find(item)?.Parent?.Item;

    /// <summary>Opens the rows above an object, selects it and scrolls to it. False when it is not in the tree or filtered out.</summary>
    public bool Reveal(object item)
    {
        if (Find(item) is not { Shown: true } node) return false;
        EndEdit();
        for (var above = node.Parent; above is not null; above = above.Parent) Open(above, true);
        UpdateRows();
        if (SelectionUnit != DataGridSelectionUnit.Cell) SelectedItem = item;
        ScrollIntoView(item);
        return true;
    }

    /// <summary>Reads the tree again, for objects whose collections do not tell of changes. Open rows stay open.</summary>
    public virtual void Reload()
    {
        EndEdit();
        var expanded = _nodes.ToDictionary(n => n.Key, n => n.Value.Expanded, ReferenceEqualityComparer.Instance as IEqualityComparer<object>);
        foreach (var node in _nodes.Values.Append(_root)) Unfollow(node);
        _nodes.Clear();
        _dirty.Clear();
        _children = string.IsNullOrEmpty(ChildrenPath) ? null : CellReader.At(ChildrenPath, Culture);
        _root = new TreeNode(this, null, null) { Expanded = true };
        Follow(_root, Roots);
        foreach (var node in _nodes.Values)
            if (expanded.TryGetValue(node.Item!, out var open)) node.Expanded = open;
        UpdateRows(force: true);
    }

    // ---- The tree ----

    internal TreeNode? Find(object item)
    {
        Flush();
        return _nodes.GetValueOrDefault(item);
    }

    internal int LevelOf(object item) => Math.Max(0, Find(item)?.Level ?? 0);

    private void Follow(TreeNode node, IEnumerable? source)
    {
        node.Source = source is string ? null : source;
        if (node.Source is INotifyCollectionChanged collection)
        {
            _bySource[collection] = node;
            // Weak, so that objects that outlive the window do not keep the tree.
            CollectionChangedEventManager.AddHandler(collection, OnSourceChanged);
        }
        ReadChildren(node);
    }

    private void Unfollow(TreeNode node)
    {
        if (node.Source is not INotifyCollectionChanged collection) return;
        CollectionChangedEventManager.RemoveHandler(collection, OnSourceChanged);
        if (_bySource.GetValueOrDefault(collection) == node) _bySource.Remove(collection);
    }

    private void ReadChildren(TreeNode parent)
    {
        var before = parent.Children.ToArray();
        var now = new List<TreeNode>();
        var seen = new HashSet<TreeNode>();
        foreach (var item in (parent.Source ?? Array.Empty<object>()).Cast<object?>().OfType<object>().ToArray())
        {
            if (_nodes.TryGetValue(item, out var node))
            {
                if (node == parent || parent.IsUnder(node)) continue; // a loop has no end
                if (node.Parent != parent)
                {
                    // Added here before it was removed there: it moves, and stays open.
                    node.Parent!.Children.Remove(node);
                    node.Parent = parent;
                }
            }
            else
            {
                _nodes[item] = node = new TreeNode(this, item, parent) { Expanded = parent.Level + 1 < AutoExpandLevels };
                Follow(node, ChildrenSelector is { } select ? select(item) : _children?.Value(item) as IEnumerable);
            }
            if (seen.Add(node)) now.Add(node);
        }
        now.RemoveAll(n => n.Parent != parent); // found again further down
        parent.Children = now;
        seen.IntersectWith(now);
        foreach (var gone in before)
            if (gone.Parent == parent && !seen.Contains(gone)) Forget(gone);
    }

    private void Forget(TreeNode node)
    {
        Unfollow(node);
        _nodes.Remove(node.Item!);
        _dirty.Remove(node);
        foreach (var child in node.Children) Forget(child);
    }

    // Many changes in a row, such as filling a list, make one update.
    private void OnSourceChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (sender is null || !_bySource.TryGetValue(sender, out var node)) return;
        if (_dirty.Count == 0) Dispatcher.BeginInvoke(DispatcherPriority.DataBind, Flush);
        _dirty.Add(node);
    }

    private void Flush()
    {
        if (_dirty.Count == 0) return;
        while (_dirty.Count > 0)
        {
            var node = _dirty.First();
            _dirty.Remove(node);
            ReadChildren(node);
        }
        UpdateRows();
    }

    /// <summary>Follows changed collections at once, and sorts and filters again.</summary>
    private protected void RefreshRows()
    {
        if (_dirty.Count > 0) Flush();
        else UpdateRows();
    }

    internal bool Matches(object item) => _nodes.GetValueOrDefault(item) is { Matches: true };

    /// <summary>Puts the rows on show that are in no closed row and pass the filter.</summary>
    private void UpdateRows(bool force = false)
    {
        bool Mark(TreeNode node)
        {
            var below = false;
            foreach (var child in node.Children) below |= Mark(child);
            node.Matches = node.Item is not null && (_filter is null || _filter(node.Item));
            return node.Shown = node.Matches || below;
        }
        Mark(_root);

        var rows = new List<object>();
        void Add(TreeNode node)
        {
            foreach (var child in Sorted(node.Children))
            {
                if (!child.Shown) continue;
                rows.Add(child.Item!);
                if (child.IsExpanded) Add(child);
            }
        }
        Add(_root);

        if (_rows.NeedsReset(rows, force)) Reset(rows, force);
        else _rows.Set(rows, force);
        foreach (var node in _nodes.Values) node.Notify();
        QueueRefresh(); // totals also count the rows in closed ones
    }

    // New containers have no focus, so without this the keyboard would stop working after a large change.
    private void Reset(List<object> rows, bool force)
    {
        EndEdit();
        var hadFocus = Keyboard.FocusedElement is DataGridCell cell && cell.IsDescendantOf(this);
        var (item, column) = (CurrentCell.IsValid ? CurrentCell.Item : null, CurrentCell.Column);
        _rows.Set(rows, force);
        if (item is null || column is null || !_nodes.ContainsKey(item) || !_rows.Contains(item)) return;
        CurrentCell = new DataGridCellInfo(item, column);
        if (hadFocus) Dispatcher.BeginInvoke(DispatcherPriority.Input, () => FocusCell(item, column));
    }

    private void FocusCell(object item, DataGridColumn column)
    {
        ScrollIntoView(item, column);
        UpdateLayout();
        (column.GetCellContent(item)?.Parent as DataGridCell)?.Focus();
    }

    private IEnumerable<TreeNode> Sorted(List<TreeNode> nodes)
    {
        if (_sort is not var (read, direction)) return nodes;
        var comparer = Comparer<object?>.Create(CompareValues);
        return direction == ListSortDirection.Ascending ? nodes.OrderBy(n => read(n.Item!), comparer) : nodes.OrderByDescending(n => read(n.Item!), comparer);
    }

    // ---- Opening and closing ----

    private void SetExpanded(object item, bool expanded)
    {
        if (Find(item) is { } node) SetExpanded(node, expanded);
    }

    internal void SetExpanded(TreeNode node, bool expanded)
    {
        if (node.IsExpanded == expanded) return;
        EndEdit();
        // What was selected inside a row that closes would be gone, so the row itself takes over.
        var hides = !expanded && SelectedItems.Cast<object>().Any(i => _nodes.GetValueOrDefault(i)?.IsUnder(node) == true);
        if (!expanded && CurrentCell is { IsValid: true, Column: { } column } && _nodes.GetValueOrDefault(CurrentCell.Item)?.IsUnder(node) == true)
            CurrentCell = new DataGridCellInfo(node.Item!, column);
        Open(node, expanded);
        UpdateRows();
        if (hides && SelectedItems.Count == 0 && SelectionUnit != DataGridSelectionUnit.Cell) SelectedItem = node.Item;
    }

    private void SetAll(bool expanded)
    {
        Flush();
        EndEdit();
        foreach (var node in _nodes.Values) Open(node, expanded);
        UpdateRows();
    }

    private void Open(TreeNode node, bool expanded)
    {
        if (HasFilter) node.FilterExpanded = expanded;
        else if (node != _root) node.Expanded = expanded;
    }

    private void OpenFirstLevels()
    {
        foreach (var node in _nodes.Values) node.Expanded |= node.Level < AutoExpandLevels;
        UpdateRows();
    }

    private void EndEdit()
    {
        if (!CommitEdit(DataGridEditingUnit.Row, true)) CancelEdit(DataGridEditingUnit.Row);
    }

    // ---- What the table does differently here ----

    private protected override IEnumerable<object> AllRows => _nodes.Keys;
    internal override List<object> RowsToSummarize => Original is not null ? base.RowsToSummarize : [.. _root.Descendants().Where(n => n.Matches).Select(n => n.Item!)];
    // The totals of a pivot table do not come from its rows, so a page takes them from the table itself.
    private protected override List<SummaryCell> MakeSummaries() => Original is UiPivotTable pivot
        ? [.. pivot.MakeSummaries().Select(s => (Cell: s, Column: Columns.FirstOrDefault(c => c.GetValue(RowFormat.OriginalProperty) == s.Column))).Where(s => s.Column is not null).Select(s => s.Cell with { Column = s.Column! })]
        : base.MakeSummaries();
    private protected override bool CanGroupRows => false;
    private protected override bool HasMovableRows => false;
    private protected override bool CanHide(DataGridColumn column) => !GetIsTreeColumn(column) && base.CanHide(column);
    private protected override (int Shown, int Total) CountRows() => Original is not null ? base.CountRows() : (_nodes.Values.Count(n => n.Matches), _nodes.Count);

    private protected override void AddHeaderMenuItems(Action<string, bool, Action> add)
    {
        add(UiTexts.Get("Expand all"), true, ExpandAll);
        add(UiTexts.Get("Collapse all"), true, CollapseAll);
    }

    private protected override void SetFilter(Predicate<object>? filter)
    {
        _filter = filter;
        foreach (var node in _nodes.Values) node.FilterExpanded = true;
        UpdateRows();
    }

    private protected override void SetSort(string path, ListSortDirection? direction)
    {
        _sortPath = path;
        _sort = direction is { } d && !string.IsNullOrEmpty(path) ? (SortKeyOf(path), d) : null;
        UpdateRows();
    }

    private protected override IReadOnlyList<TableLayout.Sort> CurrentSorts => _sort is var (_, direction) && _sortPath is { } path ? [new(path, direction == ListSortDirection.Descending)] : [];

    private protected override void SetSorts(IReadOnlyList<TableLayout.Sort> sorts) => SetSort(sorts.Count > 0 ? sorts[0].Path : "", sorts.Count > 0 ? DirectionOf(sorts[0]) : null);

    protected override void OnItemsSourceChanged(IEnumerable oldValue, IEnumerable newValue)
    {
        if (Original is null && newValue != _rows) throw new InvalidOperationException("Set Roots of a UiTreeList, not ItemsSource.");
        base.OnItemsSourceChanged(oldValue, newValue);
    }

    protected override void PrepareContainerForItemOverride(DependencyObject element, object item)
    {
        base.PrepareContainerForItemOverride(element, item);
        element.SetValue(NodeProperty, (Original ?? this)._nodes.GetValueOrDefault(item));
    }

    protected override void ClearContainerForItemOverride(DependencyObject element, object item)
    {
        base.ClearContainerForItemOverride(element, item);
        element.ClearValue(NodeProperty);
    }

    /// <summary>In the tree column, Right opens a row, and Left closes it or goes to the row above.</summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.OriginalSource is DataGridCell { IsEditing: false } cell && GetIsTreeColumn(cell.Column) && Keyboard.Modifiers == ModifierKeys.None
            && _nodes.GetValueOrDefault(cell.DataContext) is { } node && Navigate(node, e.Key, cell.Column)) e.Handled = true;
        else base.OnKeyDown(e);
    }

    internal bool Navigate(TreeNode node, Key key, DataGridColumn column)
    {
        if (key == Key.Right && node is { HasChildren: true, IsExpanded: false }) SetExpanded(node, true);
        else if (key == Key.Left && node is { HasChildren: true, IsExpanded: true }) SetExpanded(node, false);
        else if (key == Key.Left && node.Parent?.Item is { } above)
        {
            if (SelectionUnit != DataGridSelectionUnit.Cell) SelectedItem = above;
            CurrentCell = new DataGridCellInfo(above, column);
            FocusCell(above, column);
        }
        else return false;
        return true;
    }
}
