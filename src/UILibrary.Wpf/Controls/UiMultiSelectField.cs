using System.Collections;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace UILibrary.Wpf.Controls;

/// <summary>
/// Field for choosing several items of a list. The chosen items show as tags, in the order they were chosen.
/// Bind <see cref="SelectedItems"/> to a collection of the view model: the field adds and removes items in it.
/// </summary>
[TemplatePart(Name = "PART_Tags", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_SelectAll", Type = typeof(ButtonBase))]
[TemplatePart(Name = "PART_Clear", Type = typeof(ButtonBase))]
public class UiMultiSelectField : UiDropDownField
{
    private bool _changing;

    static UiMultiSelectField() =>
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiMultiSelectField), new FrameworkPropertyMetadata(typeof(UiMultiSelectField)));

    public UiMultiSelectField() => SetCurrentValue(SelectedItemsProperty, new ObservableCollection<object>());

    public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(
        nameof(ItemsSource), typeof(IEnumerable), typeof(UiMultiSelectField), new PropertyMetadata(null, (d, e) =>
        {
            var field = (UiMultiSelectField)d;
            field.Follow(e.OldValue, e.NewValue, field.OnItemsChanged);
            field.UpdateChoices();
        }));
    public static readonly DependencyProperty SelectedItemsProperty = DependencyProperty.Register(
        nameof(SelectedItems), typeof(IList), typeof(UiMultiSelectField), new PropertyMetadata(null, (d, e) =>
        {
            var field = (UiMultiSelectField)d;
            field.Follow(e.OldValue, e.NewValue, field.OnSelectionChanged);
            field.UpdateSelection();
        }));
    public static readonly DependencyProperty DisplayMemberProperty = DependencyProperty.Register(
        nameof(DisplayMember), typeof(string), typeof(UiMultiSelectField), new PropertyMetadata(null, (d, _) =>
        {
            ((UiMultiSelectField)d).UpdateChoices();
            ((UiMultiSelectField)d).UpdateSelection();
        }));
    public static readonly DependencyProperty ShowSearchProperty = DependencyProperty.Register(
        nameof(ShowSearch), typeof(bool), typeof(UiMultiSelectField), new PropertyMetadata(false));
    public static readonly DependencyProperty SearchTextProperty = DependencyProperty.Register(
        nameof(SearchText), typeof(string), typeof(UiMultiSelectField),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiMultiSelectField)d).UpdateChoices()));
    private static readonly DependencyPropertyKey ChoicesKey = DependencyProperty.RegisterReadOnly(
        nameof(Choices), typeof(IReadOnlyList<UiChoice>), typeof(UiMultiSelectField), new PropertyMetadata(Array.Empty<UiChoice>()));
    public static readonly DependencyProperty ChoicesProperty = ChoicesKey.DependencyProperty;
    private static readonly DependencyPropertyKey SelectedChoicesKey = DependencyProperty.RegisterReadOnly(
        nameof(SelectedChoices), typeof(IReadOnlyList<UiChoice>), typeof(UiMultiSelectField), new PropertyMetadata(Array.Empty<UiChoice>()));
    public static readonly DependencyProperty SelectedChoicesProperty = SelectedChoicesKey.DependencyProperty;

    public IEnumerable? ItemsSource { get => (IEnumerable?)GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }
    /// <summary>The chosen items. The field changes this list itself, so it must not be null, read-only or of fixed size.</summary>
    public IList? SelectedItems { get => (IList?)GetValue(SelectedItemsProperty); set => SetValue(SelectedItemsProperty, value); }
    /// <summary>Property of the items to show. Without it, the text of the item itself.</summary>
    public string? DisplayMember { get => (string?)GetValue(DisplayMemberProperty); set => SetValue(DisplayMemberProperty, value); }
    /// <summary>Shows a search box above the list.</summary>
    public bool ShowSearch { get => (bool)GetValue(ShowSearchProperty); set => SetValue(ShowSearchProperty, value); }
    public string SearchText { get => (string)GetValue(SearchTextProperty); set => SetValue(SearchTextProperty, value); }
    /// <summary>The items in the drop-down, after the search.</summary>
    public IReadOnlyList<UiChoice> Choices => (IReadOnlyList<UiChoice>)GetValue(ChoicesProperty);
    /// <summary>The items shown as tags.</summary>
    public IReadOnlyList<UiChoice> SelectedChoices => (IReadOnlyList<UiChoice>)GetValue(SelectedChoicesProperty);

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        (GetTemplateChild("PART_Tags") as FrameworkElement)?.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((_, e) =>
        {
            if ((e.OriginalSource as FrameworkElement)?.DataContext is UiChoice tag) { tag.IsSelected = false; Focus(); }
        }));
        if (GetTemplateChild("PART_SelectAll") is ButtonBase all) all.Click += (_, _) => SelectAll();
        if (GetTemplateChild("PART_Clear") is ButtonBase clear) clear.Click += (_, _) => Clear();
    }

    /// <summary>Chooses every item that the search shows.</summary>
    public void SelectAll() => Change(list => { foreach (var choice in Choices) if (!list.Contains(choice.Item)) list.Add(choice.Item); });

    public void Clear() => Change(list => list.Clear());

    internal void Set(object item, bool selected) => Change(list =>
    {
        if (!selected) list.Remove(item);
        else if (!list.Contains(item)) list.Add(item);
    });

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == IsDropDownOpenProperty && !IsDropDownOpen) SetCurrentValue(SearchTextProperty, "");
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.OriginalSource != this) return;
        if (e.Key is Key.Space or Key.Enter or Key.Down) Open(true);
        else if (e.Key == Key.Back && SelectedChoices.Count > 0) SelectedChoices[^1].IsSelected = false;
        else return;
        e.Handled = true;
    }

    private void Change(Action<IList> change)
    {
        if (SelectedItems is { IsReadOnly: false, IsFixedSize: false } list)
        {
            _changing = true;
            try { change(list); }
            finally { _changing = false; }
        }
        UpdateSelection(); // also when nothing changed, so that a check box goes back
    }

    // Weak, so that a list that outlives the window does not keep the field.
    private void Follow(object? old, object? now, EventHandler<NotifyCollectionChangedEventArgs> handler)
    {
        if (old is INotifyCollectionChanged before) CollectionChangedEventManager.RemoveHandler(before, handler);
        if (now is INotifyCollectionChanged after) CollectionChangedEventManager.AddHandler(after, handler);
    }

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e) => UpdateChoices();

    private void OnSelectionChanged(object? sender, NotifyCollectionChangedEventArgs e) { if (!_changing) UpdateSelection(); }

    private UiChoice Choice(object item)
    {
        var shown = string.IsNullOrEmpty(DisplayMember) ? item : TypeDescriptor.GetProperties(item)[DisplayMember]?.GetValue(item);
        return new(this, item, shown?.ToString() ?? "", SelectedItems?.Contains(item) == true);
    }

    private void UpdateChoices() => SetValue(ChoicesKey, (ItemsSource ?? Array.Empty<object>()).Cast<object?>().OfType<object>().Select(Choice)
        .Where(c => c.Text.Contains(SearchText ?? "", StringComparison.CurrentCultureIgnoreCase)).ToArray());

    private void UpdateSelection()
    {
        SetValue(SelectedChoicesKey, (SelectedItems ?? Array.Empty<object>()).Cast<object?>().OfType<object>().Select(Choice).ToArray());
        foreach (var choice in Choices) choice.Update(SelectedItems?.Contains(choice.Item) == true);
    }
}

/// <summary>An item of a <see cref="UiMultiSelectField"/>, for its templates.</summary>
public sealed class UiChoice : INotifyPropertyChanged
{
    private readonly UiMultiSelectField _field;
    private bool _selected;

    internal UiChoice(UiMultiSelectField field, object item, string text, bool selected) => (_field, Item, Text, _selected) = (field, item, text, selected);

    public object Item { get; }
    public string Text { get; }
    /// <summary>Setting this chooses the item in the field.</summary>
    public bool IsSelected { get => _selected; set => _field.Set(Item, value); }

    public event PropertyChangedEventHandler? PropertyChanged;

    public override string ToString() => Text;

    internal void Update(bool selected)
    {
        _selected = selected;
        PropertyChanged?.Invoke(this, new(nameof(IsSelected)));
    }
}
