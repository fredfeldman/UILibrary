using System.Collections;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace UILibrary.Wpf.Table;

/// <summary>Place of a row object in a <see cref="UiTreeList"/>. The root has no item and is never shown.</summary>
internal sealed class TreeNode(UiTreeList tree, object? item, TreeNode? parent) : INotifyPropertyChanged
{
    public UiTreeList Tree { get; } = tree;
    public object? Item { get; } = item;
    public TreeNode? Parent { get; set; } = parent;
    public List<TreeNode> Children { get; set; } = [];
    /// <summary>The collection that the children come from.</summary>
    public IEnumerable? Source { get; set; }
    public bool Expanded { get; set; }
    /// <summary>Used while there is a filter, which opens everything it finds. The state from before comes back after it.</summary>
    public bool FilterExpanded { get; set; } = true;
    /// <summary>Passes the filter itself.</summary>
    public bool Matches { get; set; } = true;
    /// <summary>Passes the filter, or has a row below it that does.</summary>
    public bool Shown { get; set; } = true;

    public int Level => Parent is null ? -1 : Parent.Level + 1;
    public bool IsExpanded => Tree.HasFilter ? FilterExpanded : Expanded;
    public bool HasChildren => Children.Exists(c => c.Shown);

    public event PropertyChangedEventHandler? PropertyChanged;
    public void Notify() => PropertyChanged?.Invoke(this, new(null));

    public bool IsUnder(TreeNode other)
    {
        for (var node = Parent; node is not null; node = node.Parent)
            if (node == other) return true;
        return false;
    }

    public IEnumerable<TreeNode> Descendants()
    {
        foreach (var child in Children)
        {
            yield return child;
            foreach (var inner in child.Descendants()) yield return inner;
        }
    }
}

/// <summary>The rows of a tree list that are not inside a closed one.</summary>
internal sealed class TreeRows : ObservableCollection<object>
{
    private const int ManyRows = 200;

    public bool NeedsReset(List<object> rows, bool force) => force || Difference(rows) is var (_, gone, added) && (gone > 0 && added > 0 || gone + added > ManyRows);

    /// <summary>Row by row where rows only came or only went, because that keeps the containers and the focus.</summary>
    public void Set(List<object> rows, bool force)
    {
        if (NeedsReset(rows, force))
        {
            Items.Clear();
            foreach (var row in rows) Items.Add(row);
            OnPropertyChanged(new(nameof(Count)));
            OnPropertyChanged(new("Item[]"));
            OnCollectionChanged(new(NotifyCollectionChangedAction.Reset));
            return;
        }
        var (start, gone, added) = Difference(rows);
        for (var i = gone - 1; i >= 0; i--) RemoveAt(start + i);
        for (var i = 0; i < added; i++) Insert(start + i, rows[start + i]);
    }

    private (int Start, int Gone, int Added) Difference(List<object> rows)
    {
        int start = 0, end = 0, shorter = Math.Min(Count, rows.Count);
        while (start < shorter && ReferenceEquals(this[start], rows[start])) start++;
        while (end < shorter - start && ReferenceEquals(this[Count - 1 - end], rows[rows.Count - 1 - end])) end++;
        return (start, Count - start - end, rows.Count - start - end);
    }
}
