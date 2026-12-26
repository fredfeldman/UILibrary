using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;

namespace UILibrary.Wpf.Table;

/// <summary>Indent and chevron in the cells of a tree list. Takes no room outside the tree column.</summary>
internal sealed class TreeExpander : ToggleButton
{
    private const double Indent = 18;

    // Set by the template of the cell. A binding made here in code would look for the cell before there is one.
    public static readonly DependencyProperty ColumnProperty = DependencyProperty.Register(
        "Column", typeof(DataGridColumn), typeof(TreeExpander), new PropertyMetadata(null, (d, e) =>
        {
            if (e.NewValue is null) BindingOperations.ClearBinding(d, IsTreeProperty);
            else BindingOperations.SetBinding(d, IsTreeProperty, new Binding { Source = e.NewValue, Path = new(UiTreeList.IsTreeColumnProperty), Mode = BindingMode.OneWay });
        }));
    private static readonly DependencyProperty IsTreeProperty = DependencyProperty.Register(
        "IsTree", typeof(bool), typeof(TreeExpander), new PropertyMetadata(false, (d, e) =>
        {
            var expander = (TreeExpander)d;
            // Only the cells of the tree column follow their row.
            if (e.NewValue is true) expander.SetBinding(NodeProperty, new Binding { RelativeSource = new(RelativeSourceMode.FindAncestor, typeof(DataGridRow), 1), Path = new(UiTreeList.NodeProperty), Mode = BindingMode.OneWay });
            else BindingOperations.ClearBinding(expander, NodeProperty);
            expander.Update();
        }));
    private static readonly DependencyProperty NodeProperty = DependencyProperty.Register(
        "Node", typeof(TreeNode), typeof(TreeExpander), new PropertyMetadata(null, (d, e) =>
        {
            var expander = (TreeExpander)d;
            if (e.OldValue is TreeNode old) old.PropertyChanged -= expander.OnNodeChanged;
            if (e.NewValue is TreeNode now) now.PropertyChanged += expander.OnNodeChanged;
            expander.Update();
        }));

    public TreeExpander()
    {
        Visibility = Visibility.Collapsed;
    }

    public DataGridColumn? Column { get => (DataGridColumn?)GetValue(ColumnProperty); set => SetValue(ColumnProperty, value); }
    private TreeNode? Node => (TreeNode?)GetValue(NodeProperty);

    protected override void OnToggle()
    {
        if (Node is { } node) node.Tree.SetExpanded(node, !node.IsExpanded);
    }

    private void OnNodeChanged(object? sender, PropertyChangedEventArgs e) => Update();

    private void Update()
    {
        if (GetValue(IsTreeProperty) is false || Node is not { } node) { Visibility = Visibility.Collapsed; return; }
        // On paper there is nothing to click, so only the indent stays.
        var paper = false;
        for (DependencyObject? parent = this; parent is not null; parent = VisualTreeHelper.GetParent(parent))
            if (parent is UiTreeList tree) { paper = tree.Original is not null; break; }
        Visibility = node.HasChildren && !paper ? Visibility.Visible : Visibility.Hidden;
        Width = paper ? 0 : 20;
        Margin = new Thickness(Math.Max(0, node.Level) * Indent - (paper ? 0 : 4), 0, paper ? 0 : 4, 0);
        SetCurrentValue(IsCheckedProperty, node.IsExpanded);
        AutomationProperties.SetName(this, node.IsExpanded ? UiTexts.Get("Collapse") : UiTexts.Get("Expand"));
    }
}
