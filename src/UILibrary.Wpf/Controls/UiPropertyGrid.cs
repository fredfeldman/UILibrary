using System.Collections;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;

namespace UILibrary.Wpf.Controls;

/// <summary>
/// Shows and edits the properties of an object, with an editor for each type. The attributes Category, DisplayName,
/// Description, ReadOnly, Browsable and Range of the properties count.
/// </summary>
public class UiPropertyGrid : Control, IPropertyHost
{
    private readonly HashSet<string> _closed = [];
    private IReadOnlyList<UiPropertyItem> _items = [];
    private IReadOnlyList<object> _targets = [];
    private bool _followPending;

    static UiPropertyGrid()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiPropertyGrid), new FrameworkPropertyMetadata(typeof(UiPropertyGrid)));
        FocusableProperty.OverrideMetadata(typeof(UiPropertyGrid), new FrameworkPropertyMetadata(false));
    }

    public UiPropertyGrid() => Editors.CollectionChanged += (_, _) => Rebuild();

    public static readonly DependencyProperty SelectedObjectProperty = DependencyProperty.Register(
        nameof(SelectedObject), typeof(object), typeof(UiPropertyGrid), new PropertyMetadata(null, (d, e) =>
        {
            var grid = (UiPropertyGrid)d;
            grid.CommitEdit(); // into the object it was typed for
            grid.Follow();
        }));
    public static readonly DependencyProperty SelectedObjectsProperty = DependencyProperty.Register(
        nameof(SelectedObjects), typeof(IEnumerable), typeof(UiPropertyGrid), new PropertyMetadata(null, (d, e) =>
        {
            var grid = (UiPropertyGrid)d;
            grid.CommitEdit();
            if (e.OldValue is INotifyCollectionChanged old) CollectionChangedEventManager.RemoveHandler(old, grid.OnObjectsChanged);
            if (e.NewValue is INotifyCollectionChanged now) CollectionChangedEventManager.AddHandler(now, grid.OnObjectsChanged);
            grid.Follow();
        }));
    public static readonly DependencyProperty IsReadOnlyProperty = DependencyProperty.Register(
        nameof(IsReadOnly), typeof(bool), typeof(UiPropertyGrid), new PropertyMetadata(false, (d, _) => ((UiPropertyGrid)d).Rebuild()));
    public static readonly DependencyProperty ShowCategoriesProperty = DependencyProperty.Register(
        nameof(ShowCategories), typeof(bool), typeof(UiPropertyGrid), new PropertyMetadata(true, (d, _) => ((UiPropertyGrid)d).UpdateGroups()));
    public static readonly DependencyProperty ShowSearchProperty = DependencyProperty.Register(
        nameof(ShowSearch), typeof(bool), typeof(UiPropertyGrid), new PropertyMetadata(true));
    public static readonly DependencyProperty SearchTextProperty = DependencyProperty.Register(
        nameof(SearchText), typeof(string), typeof(UiPropertyGrid),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiPropertyGrid)d).UpdateGroups()));
    public static readonly DependencyProperty NameWidthProperty = DependencyProperty.Register(
        nameof(NameWidth), typeof(GridLength), typeof(UiPropertyGrid), new PropertyMetadata(new GridLength(2, GridUnitType.Star)));
    private static readonly DependencyPropertyKey GroupsKey = DependencyProperty.RegisterReadOnly(
        nameof(Groups), typeof(IReadOnlyList<UiPropertyGroup>), typeof(UiPropertyGrid), new PropertyMetadata(Array.Empty<UiPropertyGroup>()));
    public static readonly DependencyProperty GroupsProperty = GroupsKey.DependencyProperty;

    public object? SelectedObject { get => GetValue(SelectedObjectProperty); set => SetValue(SelectedObjectProperty, value); }
    /// <summary>
    /// Several objects to edit at once, such as the SelectedItems of a table, whose changes the grid follows. It shows the properties that all of them have with the same name and type,
    /// and an edit goes into all of them. Goes before <see cref="SelectedObject"/>, unless it is empty.
    /// </summary>
    public IEnumerable? SelectedObjects { get => (IEnumerable?)GetValue(SelectedObjectsProperty); set => SetValue(SelectedObjectsProperty, value); }
    public bool IsReadOnly { get => (bool)GetValue(IsReadOnlyProperty); set => SetValue(IsReadOnlyProperty, value); }
    /// <summary>Puts the rows under their category.</summary>
    public bool ShowCategories { get => (bool)GetValue(ShowCategoriesProperty); set => SetValue(ShowCategoriesProperty, value); }
    public bool ShowSearch { get => (bool)GetValue(ShowSearchProperty); set => SetValue(ShowSearchProperty, value); }
    /// <summary>Shows only the rows with this in their name or category.</summary>
    public string SearchText { get => (string)GetValue(SearchTextProperty); set => SetValue(SearchTextProperty, value); }
    /// <summary>Width of the names. The editors have three stars.</summary>
    public GridLength NameWidth { get => (GridLength)GetValue(NameWidthProperty); set => SetValue(NameWidthProperty, value); }
    /// <summary>The rows on show.</summary>
    public IReadOnlyList<UiPropertyGroup> Groups => (IReadOnlyList<UiPropertyGroup>)GetValue(GroupsProperty);
    /// <summary>Editors of your own. The first that suits a property goes before the standard one.</summary>
    public ObservableCollection<UiPropertyEditor> Editors { get; } = [];

    /// <summary>Raised after an edit in the grid, for undo and for marking a document as changed.</summary>
    public event EventHandler<UiPropertyChangedEventArgs>? PropertyValueChanged;

    /// <summary>Takes what is being typed. This happens by itself on Enter, when the focus leaves and before another object is shown.</summary>
    public void CommitEdit() => FieldEdit.Commit(this);

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.Enter && Keyboard.FocusedElement is TextBox { AcceptsReturn: false }) CommitEdit();
    }

    void IPropertyHost.OnChanged(UiPropertyItem item, object? old, object? now, IReadOnlyList<UiPropertyChange> changes)
    {
        // Other properties may be made from this one, also in an object that does not tell.
        foreach (var other in _items) if (other != item) other.Refresh();
        PropertyValueChanged?.Invoke(this, new(item, old, now, changes));
    }

    private void OnObjectChanged(object? sender, PropertyChangedEventArgs e)
    {
        // An object may change on another thread.
        if (!CheckAccess()) { Dispatcher.BeginInvoke(() => OnObjectChanged(sender, e)); return; }
        foreach (var item in _items)
            if ((string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == item.Name) && item.IsFor(sender!)) item.Refresh();
    }

    private void OnObjectsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (!CheckAccess()) { Dispatcher.BeginInvoke(() => OnObjectsChanged(sender, e)); return; }
        CommitEdit();
        // Selecting many rows tells of each one.
        if (_followPending) return;
        _followPending = true;
        Dispatcher.BeginInvoke(DispatcherPriority.DataBind, () =>
        {
            if (_followPending) Follow();
        });
    }

    /// <summary>Takes the objects to show, and listens to them.</summary>
    private void Follow()
    {
        _followPending = false;
        foreach (var old in _targets.OfType<INotifyPropertyChanged>()) PropertyChangedEventManager.RemoveHandler(old, OnObjectChanged, "");
        // The row of a table for a new one is no object.
        object[] several = [.. SelectedObjects?.Cast<object?>().OfType<object>().Where(o => o != CollectionView.NewItemPlaceholder).Distinct(ReferenceEqualityComparer.Instance) ?? []];
        _targets = several.Length > 0 ? several : SelectedObject is { } one ? [one] : [];
        foreach (var now in _targets.OfType<INotifyPropertyChanged>()) PropertyChangedEventManager.AddHandler(now, OnObjectChanged, "");
        Rebuild();
    }

    private void Rebuild()
    {
        _items = _targets.Count == 0 ? [] : [.. TypeDescriptor.GetProperties(_targets[0]).Cast<PropertyDescriptor>().Where(p => p.IsBrowsable).Select(ItemOf).OfType<UiPropertyItem>()];
        UpdateGroups();
    }

    /// <summary>The row of a property. Null when not all objects have it.</summary>
    private UiPropertyItem? ItemOf(PropertyDescriptor property)
    {
        if (_targets.Count == 1) return new UiPropertyItem(this, _targets[0], property);
        // Such as a name that must be different in each object.
        if (property.Attributes.OfType<MergablePropertyAttribute>().Any(a => !a.AllowMerge)) return null;
        var type = _targets[0].GetType();
        var all = new List<(object, PropertyDescriptor)>(_targets.Count);
        foreach (var target in _targets)
        {
            var own = target.GetType() == type && target is not ICustomTypeDescriptor ? property : TypeDescriptor.GetProperties(target).Find(property.Name, false);
            if (own is not { IsBrowsable: true } || own.PropertyType != property.PropertyType) return null;
            all.Add((target, own));
        }
        return new UiPropertyItem(this, all);
    }

    private void UpdateGroups()
    {
        var search = SearchText ?? "";
        bool Has(string text) => text.Contains(search, StringComparison.CurrentCultureIgnoreCase);
        var shown = _items.Where(i => Has(i.DisplayName) || ShowCategories && Has(i.Category)).ToList();
        SetValue(GroupsKey, shown.GroupBy(i => ShowCategories ? i.Category : null)
            .Select(g => new UiPropertyGroup(g.Key, [.. g], search == "" ? _closed : [])).ToArray()); // a search opens everything it finds
    }
}

/// <summary>What was edited in a <see cref="UiPropertyGrid"/>.</summary>
public sealed class UiPropertyChangedEventArgs(UiPropertyItem item, object? oldValue, object? newValue, IReadOnlyList<UiPropertyChange>? changes = null) : EventArgs
{
    public UiPropertyItem Item { get; } = item;
    /// <summary>Null when several objects had different values.</summary>
    public object? OldValue { get; } = oldValue;
    public object? NewValue { get; } = newValue;
    /// <summary>The objects that changed, each with its old value, for undo.</summary>
    public IReadOnlyList<UiPropertyChange> Changes { get; } = changes ?? [];
}

/// <summary>An object with another value of a property than before.</summary>
public sealed record UiPropertyChange(object Target, object? OldValue, object? NewValue);

/// <summary>
/// Editor for some properties of a <see cref="UiPropertyGrid"/> or <see cref="UiDataForm"/>. The template binds to a <see cref="UiPropertyItem"/>:
/// its Value, Text or Number.
/// </summary>
[System.Windows.Markup.ContentProperty(nameof(Template))]
public class UiPropertyEditor
{
    /// <summary>Only for the property of this name.</summary>
    public string? PropertyName { get; set; }
    /// <summary>Only for properties of this type or one made from it.</summary>
    public Type? PropertyType { get; set; }
    public DataTemplate? Template { get; set; }

    internal bool Suits(UiPropertyItem item) => Template is not null && (PropertyName is null || PropertyName == item.Name)
        && (PropertyType is null || PropertyType.IsAssignableFrom(item.ValueType));
}

/// <summary>What a <see cref="UiPropertyItem"/> needs of the control that shows it.</summary>
internal interface IPropertyHost
{
    bool IsReadOnly { get; }
    ObservableCollection<UiPropertyEditor> Editors { get; }
    /// <summary>A form checks the validation attributes and shows long text in several lines.</summary>
    bool IsForm => false;
    /// <summary>Called before the object gets a value.</summary>
    void OnChanging() { }
    void OnChanged(UiPropertyItem item, object? old, object? now, IReadOnlyList<UiPropertyChange> changes);
}

internal sealed class PropertyEditorSelector : DataTemplateSelector
{
    public override DataTemplate? SelectTemplate(object? item, DependencyObject container) => item is not UiPropertyItem property ? null
        : property.Host.Editors.FirstOrDefault(e => e.Suits(property))?.Template
            ?? (container as FrameworkElement)?.TryFindResource("Ui.PropertyGrid." + property.EditorKey) as DataTemplate;
}
