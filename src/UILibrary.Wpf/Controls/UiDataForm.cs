using System.Collections;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace UILibrary.Wpf.Controls;

/// <summary>
/// Edits one object as a form, with a field for each property that suits its type. The object gets each value at once.
/// Save checks and keeps them, and Cancel puts the old ones back. It reads the same attributes as <see cref="UiPropertyGrid"/>, and also those for validation.
/// </summary>
[TemplatePart(Name = "PART_Save", Type = typeof(ButtonBase))]
[TemplatePart(Name = "PART_Cancel", Type = typeof(ButtonBase))]
[TemplatePart(Name = "PART_Previous", Type = typeof(ButtonBase))]
[TemplatePart(Name = "PART_Next", Type = typeof(ButtonBase))]
public class UiDataForm : Control, IPropertyHost
{
    private ButtonBase? _save, _cancel, _previous, _next;
    private IReadOnlyList<UiPropertyItem> _items = [];
    private object? _target;
    private List<(PropertyDescriptor Property, object? Value)>? _before;
    private bool _editing;

    static UiDataForm()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiDataForm), new FrameworkPropertyMetadata(typeof(UiDataForm)));
        FocusableProperty.OverrideMetadata(typeof(UiDataForm), new FrameworkPropertyMetadata(false));
    }

    public UiDataForm()
    {
        Editors.CollectionChanged += (_, _) => Rebuild();
        AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler((_, e) =>
        {
            // Save must be ready before the text is taken, or a click on it would do nothing.
            if (e.OriginalSource is TextBox { IsKeyboardFocused: true, IsReadOnly: false } text && FieldEdit.IsPending(text)) SetValue(HasChangesKey, true);
        }));
    }

    public static readonly DependencyProperty ItemProperty = DependencyProperty.Register(
        nameof(Item), typeof(object), typeof(UiDataForm),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiDataForm)d).OnItemChanged()));
    public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(
        nameof(ItemsSource), typeof(IEnumerable), typeof(UiDataForm), new PropertyMetadata(null, (d, e) =>
        {
            var form = (UiDataForm)d;
            if (e.OldValue is INotifyCollectionChanged old) CollectionChangedEventManager.RemoveHandler(old, form.OnListChanged);
            if (e.NewValue is INotifyCollectionChanged now) CollectionChangedEventManager.AddHandler(now, form.OnListChanged);
            form.UpdatePosition();
        }));
    public static readonly DependencyProperty PropertiesProperty = DependencyProperty.Register(
        nameof(Properties), typeof(string), typeof(UiDataForm), new PropertyMetadata(null, (d, _) => ((UiDataForm)d).Rebuild()));
    public static readonly DependencyProperty IsReadOnlyProperty = DependencyProperty.Register(
        nameof(IsReadOnly), typeof(bool), typeof(UiDataForm), new PropertyMetadata(false, (d, _) => ((UiDataForm)d).Rebuild()));
    public static readonly DependencyProperty ShowCategoriesProperty = DependencyProperty.Register(
        nameof(ShowCategories), typeof(bool), typeof(UiDataForm), new PropertyMetadata(true, (d, _) => ((UiDataForm)d).Rebuild()));
    public static readonly DependencyProperty ShowButtonsProperty = DependencyProperty.Register(
        nameof(ShowButtons), typeof(bool), typeof(UiDataForm), new PropertyMetadata(true));
    public static readonly DependencyProperty ColumnsProperty = DependencyProperty.Register(
        nameof(Columns), typeof(int), typeof(UiDataForm), new PropertyMetadata(0), value => (int)value >= 0);
    public static readonly DependencyProperty ColumnWidthProperty = DependencyProperty.Register(
        nameof(ColumnWidth), typeof(double), typeof(UiDataForm), new PropertyMetadata(260.0), value => (double)value is > 0 and < double.PositiveInfinity);
    public static readonly DependencyProperty SaveTextProperty = DependencyProperty.Register(
        nameof(SaveText), typeof(string), typeof(UiDataForm), new PropertyMetadata(UiTexts.Get("Save")));
    public static readonly DependencyProperty CancelTextProperty = DependencyProperty.Register(
        nameof(CancelText), typeof(string), typeof(UiDataForm), new PropertyMetadata(UiTexts.Get("Cancel")));
    public static readonly DependencyProperty SaveCommandProperty = DependencyProperty.Register(
        nameof(SaveCommand), typeof(ICommand), typeof(UiDataForm), new PropertyMetadata(null));
    private static readonly DependencyPropertyKey HasChangesKey = DependencyProperty.RegisterReadOnly(
        nameof(HasChanges), typeof(bool), typeof(UiDataForm), new PropertyMetadata(false));
    public static readonly DependencyProperty HasChangesProperty = HasChangesKey.DependencyProperty;
    private static readonly DependencyPropertyKey GroupsKey = DependencyProperty.RegisterReadOnly(
        nameof(Groups), typeof(IReadOnlyList<UiPropertyGroup>), typeof(UiDataForm), new PropertyMetadata(Array.Empty<UiPropertyGroup>()));
    public static readonly DependencyProperty GroupsProperty = GroupsKey.DependencyProperty;
    private static readonly DependencyPropertyKey PositionTextKey = DependencyProperty.RegisterReadOnly(
        nameof(PositionText), typeof(string), typeof(UiDataForm), new PropertyMetadata(""));
    public static readonly DependencyProperty PositionTextProperty = PositionTextKey.DependencyProperty;

    /// <summary>The object to edit. When another one comes, edits that pass the checks are saved first, and others are put back.</summary>
    public object? Item { get => GetValue(ItemProperty); set => SetValue(ItemProperty, value); }
    /// <summary>The objects that Previous and Next go through. Without it, there are no such buttons.</summary>
    public IEnumerable? ItemsSource { get => (IEnumerable?)GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }
    /// <summary>Names of the properties to show, in this order and with commas between them. Null shows all.</summary>
    public string? Properties { get => (string?)GetValue(PropertiesProperty); set => SetValue(PropertiesProperty, value); }
    public bool IsReadOnly { get => (bool)GetValue(IsReadOnlyProperty); set => SetValue(IsReadOnlyProperty, value); }
    /// <summary>Puts the fields under their category, when there is more than one.</summary>
    public bool ShowCategories { get => (bool)GetValue(ShowCategoriesProperty); set => SetValue(ShowCategoriesProperty, value); }
    /// <summary>Has the buttons Save and Cancel.</summary>
    public bool ShowButtons { get => (bool)GetValue(ShowButtonsProperty); set => SetValue(ShowButtonsProperty, value); }
    /// <summary>Fields next to each other. 0 takes as many as fit.</summary>
    public int Columns { get => (int)GetValue(ColumnsProperty); set => SetValue(ColumnsProperty, value); }
    /// <summary>Least width of a field while <see cref="Columns"/> is 0.</summary>
    public double ColumnWidth { get => (double)GetValue(ColumnWidthProperty); set => SetValue(ColumnWidthProperty, value); }
    public string SaveText { get => (string)GetValue(SaveTextProperty); set => SetValue(SaveTextProperty, value); }
    public string CancelText { get => (string)GetValue(CancelTextProperty); set => SetValue(CancelTextProperty, value); }
    /// <summary>Runs after <see cref="Saved"/>, with the object as its parameter.</summary>
    public ICommand? SaveCommand { get => (ICommand?)GetValue(SaveCommandProperty); set => SetValue(SaveCommandProperty, value); }
    /// <summary>True after an edit, until it is saved or canceled.</summary>
    public bool HasChanges => (bool)GetValue(HasChangesProperty);
    /// <summary>The fields on show.</summary>
    public IReadOnlyList<UiPropertyGroup> Groups => (IReadOnlyList<UiPropertyGroup>)GetValue(GroupsProperty);
    /// <summary>Such as "3 of 12".</summary>
    public string PositionText => (string)GetValue(PositionTextProperty);
    /// <summary>Editors of your own. The first that suits a property goes before the standard one.</summary>
    public ObservableCollection<UiPropertyEditor> Editors { get; } = [];

    /// <summary>Raised when all fields are right. Set Cancel to go on editing.</summary>
    public event EventHandler<UiDataFormEventArgs>? Saving;
    /// <summary>Raised after the changes are saved in the object. Write them to a file or database here.</summary>
    public event EventHandler<UiDataFormEventArgs>? Saved;
    /// <summary>Raised after the old values are back.</summary>
    public event EventHandler<UiDataFormEventArgs>? Canceled;
    /// <summary>Raised after each edit of a field.</summary>
    public event EventHandler<UiPropertyChangedEventArgs>? PropertyValueChanged;

    /// <summary>Checks all fields and keeps the changes. False when one has an error, which then gets the focus. Without changes it only checks.</summary>
    public bool Save()
    {
        FieldEdit.Commit(this);
        if (TrySave()) return true;
        if (_items.FirstOrDefault(i => i.Error is not null) is { } wrong) Focus(wrong);
        return false;
    }

    /// <summary>Puts the values back that the object had before the edits.</summary>
    public void CancelEdit()
    {
        if (_target is not { } target) return;
        var changed = HasChanges;
        Restore();
        FieldEdit.Revert(this);
        SetValue(HasChangesKey, false);
        if (changed) Canceled?.Invoke(this, new(target));
    }

    /// <summary>Saves, and goes to the next object of <see cref="ItemsSource"/>.</summary>
    public bool Next() => Move(1);

    /// <summary>Saves, and goes to the object before.</summary>
    public bool Previous() => Move(-1);

    public override void OnApplyTemplate()
    {
        if (_save is not null) _save.Click -= OnSave;
        if (_cancel is not null) _cancel.Click -= OnCancel;
        if (_previous is not null) _previous.Click -= OnPrevious;
        if (_next is not null) _next.Click -= OnNext;
        base.OnApplyTemplate();
        _save = GetTemplateChild("PART_Save") as ButtonBase;
        _cancel = GetTemplateChild("PART_Cancel") as ButtonBase;
        _previous = GetTemplateChild("PART_Previous") as ButtonBase;
        _next = GetTemplateChild("PART_Next") as ButtonBase;
        if (_save is not null) _save.Click += OnSave;
        if (_cancel is not null) _cancel.Click += OnCancel;
        if (_previous is not null) _previous.Click += OnPrevious;
        if (_next is not null) _next.Click += OnNext;
        UpdatePosition();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Handled || e.Key != Key.Enter) return;
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            Save();
            e.Handled = true;
        }
        else if (Keyboard.FocusedElement is TextBox { AcceptsReturn: false }) FieldEdit.Commit(this);
    }

    // The fields come first: a list closes, and a number goes back to what it was.
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.Key != Key.Escape || Keyboard.Modifiers != ModifierKeys.None) return;
        if (FieldEdit.Revert(this))
        {
            if (!_editing) SetValue(HasChangesKey, false);
            e.Handled = true;
        }
        else if (HasChanges)
        {
            CancelEdit();
            e.Handled = true;
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    bool IPropertyHost.IsForm => true;

    void IPropertyHost.OnChanging()
    {
        if (_editing || _target is not { } target) return;
        _editing = true;
        if (target is IEditableObject editable) editable.BeginEdit();
        else _before = [.. Writable(target).Select(p => (p, Read(p, target)))];
    }

    void IPropertyHost.OnChanged(UiPropertyItem item, object? old, object? now, IReadOnlyList<UiPropertyChange> changes)
    {
        SetValue(HasChangesKey, true);
        foreach (var other in _items)
        {
            if (other == item) continue;
            // Other properties may be made from this one, and an error may be about two.
            if (other.Error is not null) other.Check();
            other.Refresh();
        }
        PropertyValueChanged?.Invoke(this, new(item, old, now, changes));
    }

    private void OnItemChanged()
    {
        FieldEdit.Commit(this); // into the object it was typed for
        if (_target is { } old)
        {
            if (HasChanges && !TrySave()) CancelEdit();
            if (old is INotifyPropertyChanged was) PropertyChangedEventManager.RemoveHandler(was, OnObjectChanged, "");
        }
        _target = Item;
        if (_target is INotifyPropertyChanged now) PropertyChangedEventManager.AddHandler(now, OnObjectChanged, "");
        (_editing, _before) = (false, null);
        SetValue(HasChangesKey, false);
        Rebuild();
        UpdatePosition();
    }

    private bool TrySave()
    {
        if (_target is not { } target) return true;
        // What was typed last was not taken, so the value is an older one. The user has to see that first.
        var refused = _items.Where(i => i.WasRefused).ToList();
        if (refused.Count > 0)
        {
            foreach (var item in refused) item.WasRefused = false;
            return false;
        }
        foreach (var item in _items) item.Check();
        if (_items.Any(i => i.Error is not null && !i.IsReadOnly)) return false;
        if (!HasChanges) return true;
        var e = new UiDataFormEventArgs(target);
        Saving?.Invoke(this, e);
        if (e.Cancel) return false;
        if (_editing && target is IEditableObject editable) editable.EndEdit();
        (_editing, _before) = (false, null);
        SetValue(HasChangesKey, false);
        Saved?.Invoke(this, new(target));
        if (SaveCommand?.CanExecute(target) == true) SaveCommand.Execute(target);
        return true;
    }

    private void Restore()
    {
        if (_editing && _target is IEditableObject editable) editable.CancelEdit();
        else if (_before is { } before && _target is { } target)
        {
            // Setting one property can change another, so what is still different is set again.
            for (var pass = 0; pass < 3; pass++)
            {
                var same = true;
                foreach (var (property, value) in before)
                {
                    if (Equals(Read(property, target), value)) continue;
                    same = false;
                    // A setter is code of the app. One that throws must not keep the others from being put back.
                    try { property.SetValue(target, value); }
                    catch (Exception) { }
                }
                if (same) break;
            }
        }
        (_editing, _before) = (false, null);
        foreach (var item in _items) item.ClearError();
    }

    private static IEnumerable<PropertyDescriptor> Writable(object target) => TypeDescriptor.GetProperties(target).Cast<PropertyDescriptor>().Where(p => !p.IsReadOnly);

    private static object? Read(PropertyDescriptor property, object target)
    {
        try { return property.GetValue(target); }
        catch (Exception) { return null; }
    }

    private void OnObjectChanged(object? sender, PropertyChangedEventArgs e)
    {
        // An object may change on another thread.
        if (!CheckAccess()) { Dispatcher.BeginInvoke(() => OnObjectChanged(sender, e)); return; }
        foreach (var item in _items)
            if (item.IsFor(sender!) && (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == item.Name)) item.Refresh();
    }

    private void Rebuild()
    {
        if (_target is not { } target) _items = [];
        else
        {
            var all = TypeDescriptor.GetProperties(target).Cast<PropertyDescriptor>().Where(p => p.IsBrowsable).ToList();
            var shown = Properties is { } names
                ? names.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(name => all.Find(p => p.Name == name)).OfType<PropertyDescriptor>()
                : all;
            _items = [.. shown.Select(p => new UiPropertyItem(this, target, p))];
        }
        var groups = _items.GroupBy(i => ShowCategories ? i.Category : null).ToList();
        SetValue(GroupsKey, groups.Select(g => new UiPropertyGroup(groups.Count > 1 ? g.Key : null, [.. g], [])).ToArray());
    }

    private void Focus(UiPropertyItem item)
    {
        if (UiWizard.Shown(this).FirstOrDefault(e => e is ContentControl { Tag: "Editor" } box && box.Content == item) is not { } editor) return;
        editor.BringIntoView();
        editor.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }

    // The objects

    private IList Objects() => ItemsSource switch { null => Array.Empty<object>(), IList list => list, var items => items.Cast<object>().ToList() };

    private bool Move(int by)
    {
        var objects = Objects();
        var to = objects.IndexOf(Item) + by;
        if (to < 0 || to >= objects.Count || !Save()) return false;
        SetCurrentValue(ItemProperty, objects[to]);
        return true;
    }

    private void UpdatePosition()
    {
        var objects = Objects();
        var at = objects.IndexOf(Item);
        SetValue(PositionTextKey, at < 0 ? UiTexts.Fill($"{objects.Count} in all") : UiTexts.Fill($"{at + 1} of {objects.Count}"));
        if (_previous is not null) _previous.IsEnabled = at > 0;
        if (_next is not null) _next.IsEnabled = at < objects.Count - 1;
    }

    private void OnListChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (CheckAccess()) UpdatePosition();
        else Dispatcher.BeginInvoke(UpdatePosition);
    }

    private void OnSave(object sender, RoutedEventArgs e) => Save();
    private void OnCancel(object sender, RoutedEventArgs e) => CancelEdit();
    private void OnPrevious(object sender, RoutedEventArgs e) => Previous();
    private void OnNext(object sender, RoutedEventArgs e) => Next();

    private sealed class Peer(UiDataForm owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override string GetClassNameCore() => nameof(UiDataForm);
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;
    }
}

/// <summary>The object of a <see cref="UiDataForm"/> that is saved or canceled. Cancel counts in Saving only.</summary>
public sealed class UiDataFormEventArgs(object item) : CancelEventArgs
{
    public object Item { get; } = item;
}

/// <summary>Fields in columns of the same width. Text of several lines takes a row of its own.</summary>
internal sealed class FormPanel : Panel
{
    private const double Gap = 16;

    public static readonly DependencyProperty ColumnsProperty = DependencyProperty.Register(
        nameof(Columns), typeof(int), typeof(FormPanel), new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsMeasure));
    public static readonly DependencyProperty ColumnWidthProperty = DependencyProperty.Register(
        nameof(ColumnWidth), typeof(double), typeof(FormPanel), new FrameworkPropertyMetadata(260.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public int Columns { get => (int)GetValue(ColumnsProperty); set => SetValue(ColumnsProperty, value); }
    public double ColumnWidth { get => (double)GetValue(ColumnWidthProperty); set => SetValue(ColumnWidthProperty, value); }

    protected override Size MeasureOverride(Size available)
    {
        var width = double.IsInfinity(available.Width) ? Math.Max(1, Columns) * (ColumnWidth + Gap) - Gap : available.Width;
        return new(width, Place(width, (child, rect) => child.Measure(new(rect.Width, double.PositiveInfinity))));
    }

    protected override Size ArrangeOverride(Size size)
    {
        Place(size.Width, (child, rect) => child.Arrange(rect));
        return size;
    }

    private double Place(double width, Action<UIElement, Rect> put)
    {
        var columns = Columns > 0 ? Columns : Math.Max(1, (int)((width + Gap) / (ColumnWidth + Gap)));
        var each = Math.Max(0, (width - Gap * (columns - 1)) / columns);
        double y = 0, high = 0;
        var column = 0;
        foreach (UIElement child in InternalChildren)
        {
            var wide = (child as ContentPresenter)?.Content is UiPropertyItem { IsLongText: true };
            if (column == columns || wide && column > 0)
            {
                y += high;
                (column, high) = (0, 0);
            }
            put(child, new(column * (each + Gap), y, wide ? width : each, child.DesiredSize.Height));
            high = Math.Max(high, child.DesiredSize.Height);
            column = wide ? columns : column + 1;
        }
        return y + high;
    }
}
