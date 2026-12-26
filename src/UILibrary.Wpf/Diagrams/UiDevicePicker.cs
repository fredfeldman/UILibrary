using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace UILibrary.Wpf.Diagrams;

/// <summary>What a <see cref="UiDevicePicker"/> remembers, by device id and group name. An app can save it as it is.</summary>
public sealed record DevicePickerMemory(IReadOnlyList<string> Favorites, IReadOnlyList<string> Recent, IReadOnlyList<string> OpenGroups)
{
    public static DevicePickerMemory Empty { get; } = new([], [], []);
}

/// <summary>A heading in a <see cref="UiDevicePicker"/>.</summary>
public sealed class DevicePickerGroup(string name) : INotifyPropertyChanged
{
    public string Name { get; } = name;
    /// <summary>The name that the user sees. The groups of the control itself can have it in another language.</summary>
    public string Title { get; } = name switch { UiDevicePicker.FavoritesGroup => UiTexts.Get("Favorites"), UiDevicePicker.RecentGroup => UiTexts.Get("Recently used"), _ => name };
    public int Count { get; internal set => Set(ref field, value, nameof(Count)); }
    public bool IsOpen { get; internal set => Set(ref field, value, nameof(IsOpen)); }
    public event PropertyChangedEventHandler? PropertyChanged;

    private void Set<T>(ref T field, T value, string property)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new(property));
    }
    public override string ToString() => $"{Title}, {Count}";
}

/// <summary>A device in a <see cref="UiDevicePicker"/>.</summary>
public sealed record DevicePickerItem(string Group, DeviceDefinition Device, string Detail, bool IsFavorite)
{
    /// <summary>How many terminals it has, or ports when all are for pipes.</summary>
    public string TerminalText
    {
        get
        {
            var count = Device.Terminals.Count;
            return count > 0 && Device.Terminals.All(t => t.Signal == SignalType.Pipe) ? count == 1 ? UiTexts.Get("1 port") : UiTexts.Fill($"{count} ports")
                : count == 1 ? UiTexts.Get("1 terminal") : UiTexts.Fill($"{count} terminals");
        }
    }
    public override string ToString() => Device.Name;
}

/// <summary>Writes the two makes that are none in the language of the user.</summary>
internal sealed class MakeName : System.Windows.Data.IValueConverter
{
    public static MakeName Instance { get; } = new();
    public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => value switch
    {
        UiDevicePicker.AllMakes => UiTexts.Get("All makes"),
        UiDevicePicker.GeneralSymbols => UiTexts.Get("General symbols"),
        _ => value,
    };
    public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>
/// The components for a <see cref="UiWiringDiagram"/>, with pictures, groups that open and close, a search, a filter by manufacturer,
/// favorites and those used last. A click picks a component up and the next click on the drawing puts it down.
/// It takes the place of the diagram's own list: set <see cref="UiWiringDiagram.ShowDevices"/> to false.
/// </summary>
[TemplatePart(Name = "PART_List", Type = typeof(ListBox))]
[TemplatePart(Name = "PART_Search", Type = typeof(TextBox))]
public class UiDevicePicker : Control
{
    public const string FavoritesGroup = "Favorites", RecentGroup = "Recently used", AllMakes = "All makes", GeneralSymbols = "General symbols";
    private const int MostRecent = 8;

    /// <summary>The parameter is a <see cref="DevicePickerItem"/>.</summary>
    public static readonly RoutedCommand ToggleFavoriteCommand = new(nameof(ToggleFavoriteCommand), typeof(UiDevicePicker));
    public static readonly RoutedCommand OpenAllCommand = new(nameof(OpenAllCommand), typeof(UiDevicePicker));
    public static readonly RoutedCommand CloseAllCommand = new(nameof(CloseAllCommand), typeof(UiDevicePicker));

    private readonly Dictionary<string, DevicePickerGroup> _groups = [];
    private readonly HashSet<string> _open = [FavoritesGroup, RecentGroup];
    private readonly HashSet<string> _closedInSearch = []; // forgotten with the search
    private readonly List<string> _favorites = [], _recent = [];
    private ListBox? _list;
    private TextBox? _search;
    private Point? _pressedAt;
    private object? _pressed;

    static UiDevicePicker()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiDevicePicker), new FrameworkPropertyMetadata(typeof(UiDevicePicker)));
        FocusableProperty.OverrideMetadata(typeof(UiDevicePicker), new FrameworkPropertyMetadata(false));
    }

    public UiDevicePicker()
    {
        CommandBindings.Add(new CommandBinding(ToggleFavoriteCommand, (_, e) => { if (e.Parameter is DevicePickerItem item) ToggleFavorite(item.Device); }));
        CommandBindings.Add(new CommandBinding(OpenAllCommand, (_, _) => SetAll(true)));
        CommandBindings.Add(new CommandBinding(CloseAllCommand, (_, _) => SetAll(false)));
    }

    public static readonly DependencyProperty DiagramProperty = DependencyProperty.Register(
        nameof(Diagram), typeof(UiWiringDiagram), typeof(UiDevicePicker), new PropertyMetadata(null, (d, e) => ((UiDevicePicker)d).OnDiagram((UiWiringDiagram?)e.OldValue, (UiWiringDiagram?)e.NewValue)));
    public static readonly DependencyProperty LibraryProperty = DependencyProperty.Register(
        nameof(Library), typeof(DeviceLibrary), typeof(UiDevicePicker), new PropertyMetadata(null, (d, e) => ((UiDevicePicker)d).OnLibrary((DeviceLibrary?)e.OldValue)));
    public static readonly DependencyProperty SearchTextProperty = DependencyProperty.Register(
        nameof(SearchText), typeof(string), typeof(UiDevicePicker), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiDevicePicker)d).OnSearch()));
    public static readonly DependencyProperty MakeProperty = DependencyProperty.Register(
        nameof(Make), typeof(string), typeof(UiDevicePicker), new FrameworkPropertyMetadata(AllMakes, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiDevicePicker)d).OnSearch()));
    public static readonly DependencyProperty ShowTitleProperty = DependencyProperty.Register(
        nameof(ShowTitle), typeof(bool), typeof(UiDevicePicker), new PropertyMetadata(true));
    private static readonly DependencyPropertyKey MakesKey = DependencyProperty.RegisterReadOnly(
        nameof(Makes), typeof(IReadOnlyList<string>), typeof(UiDevicePicker), new PropertyMetadata(Array.Empty<string>()));
    public static readonly DependencyProperty MakesProperty = MakesKey.DependencyProperty;
    private static readonly DependencyPropertyKey SymbolStyleKey = DependencyProperty.RegisterReadOnly(
        nameof(SymbolStyle), typeof(SymbolStyle), typeof(UiDevicePicker), new PropertyMetadata(SymbolStyle.Iec));
    public static readonly DependencyProperty SymbolStyleProperty = SymbolStyleKey.DependencyProperty;
    private static readonly DependencyPropertyKey PlacingKey = DependencyProperty.RegisterReadOnly(
        nameof(Placing), typeof(DeviceDefinition), typeof(UiDevicePicker), new PropertyMetadata(null));
    public static readonly DependencyProperty PlacingProperty = PlacingKey.DependencyProperty;

    /// <summary>The drawing the components go on.</summary>
    public UiWiringDiagram? Diagram { get => (UiWiringDiagram?)GetValue(DiagramProperty); set => SetValue(DiagramProperty, value); }
    public DeviceLibrary? Library { get => (DeviceLibrary?)GetValue(LibraryProperty); set => SetValue(LibraryProperty, value); }
    public string SearchText { get => (string)GetValue(SearchTextProperty); set => SetValue(SearchTextProperty, value); }
    /// <summary>Whether it says "Components" at the top. Turn it off where that is there already, as in a dock pane.</summary>
    public bool ShowTitle { get => (bool)GetValue(ShowTitleProperty); set => SetValue(ShowTitleProperty, value); }
    /// <summary>One of <see cref="Makes"/>.</summary>
    public string Make { get => (string)GetValue(MakeProperty); set => SetValue(MakeProperty, value); }
    /// <summary>The manufacturers in the library, after <see cref="AllMakes"/> and <see cref="GeneralSymbols"/>.</summary>
    public IReadOnlyList<string> Makes => (IReadOnlyList<string>)GetValue(MakesProperty);
    /// <summary>That of the drawing.</summary>
    public SymbolStyle SymbolStyle => (SymbolStyle)GetValue(SymbolStyleProperty);
    /// <summary>The component that waits for a click on the drawing.</summary>
    public DeviceDefinition? Placing => (DeviceDefinition?)GetValue(PlacingProperty);
    /// <summary>What is on show: a <see cref="DevicePickerGroup"/> for each heading, and a <see cref="DevicePickerItem"/> for each device of an open group.</summary>
    public ObservableCollection<object> Rows { get; } = [];

    /// <summary>Favorites, the devices used last and the open groups. Set it once at the start to go on where the user left off.</summary>
    public DevicePickerMemory Memory
    {
        get => new([.. _favorites], [.. _recent], [.. _open]);
        set
        {
            _favorites.Clear();
            _favorites.AddRange(value.Favorites.Distinct());
            _recent.Clear();
            _recent.AddRange(value.Recent.Distinct().Take(MostRecent));
            _open.Clear();
            _open.UnionWith(value.OpenGroups);
            Update();
        }
    }
    /// <summary>The user changed what <see cref="Memory"/> holds.</summary>
    public event EventHandler? MemoryChanged;

    // ---- What is on show ----

    private void OnDiagram(UiWiringDiagram? old, UiWiringDiagram? diagram)
    {
        if (old is not null)
        {
            old.DeviceAdded -= OnAdded;
            old.PlacingChanged -= OnPlacing;
        }
        if (diagram is null) return;
        diagram.DeviceAdded += OnAdded;
        diagram.PlacingChanged += OnPlacing;
        OnPlacing(diagram, EventArgs.Empty);
        RefreshSymbols();
    }

    private void OnPlacing(object? sender, EventArgs e) => SetValue(PlacingKey, Diagram?.Placing);

    /// <summary>Takes over the drawing's kind of symbols, after a change of the drawing or its standard.</summary>
    public void RefreshSymbols() => SetValue(SymbolStyleKey, Diagram?.Document.SymbolStyle ?? SymbolStyle.Iec);

    private void OnAdded(object? sender, DiagramDevice device)
    {
        var id = device.Definition.Id;
        if (_recent.FirstOrDefault() == id) return;
        _recent.Remove(id);
        _recent.Insert(0, id);
        if (_recent.Count > MostRecent) _recent.RemoveAt(MostRecent);
        Remember();
    }

    private void OnLibrary(DeviceLibrary? old)
    {
        if (old is not null) CollectionChangedEventManager.RemoveHandler(old.Definitions, OnDefinitions);
        if (Library is not null) CollectionChangedEventManager.AddHandler(Library.Definitions, OnDefinitions);
        OnDefinitions(null, EventArgs.Empty);
    }

    private void OnDefinitions(object? sender, EventArgs e)
    {
        var all = Library?.Definitions.ToList() ?? [];
        SetValue(MakesKey, (string[])[AllMakes, .. all.Any(d => d.Manufacturer is null) ? [GeneralSymbols] : Array.Empty<string>(),
            .. all.Select(d => d.Manufacturer).OfType<string>().Distinct().Order(StringComparer.CurrentCultureIgnoreCase)]);
        Update();
    }

    private bool IsSearching => !string.IsNullOrWhiteSpace(SearchText);

    private void OnSearch()
    {
        _closedInSearch.Clear();
        Update();
        // From the top, as the best matches are there.
        if (Rows.Count > 0 && _list is not null) _list.ScrollIntoView(Rows[0]);
    }

    private bool IsOpen(string group) => IsSearching ? !_closedInSearch.Contains(group) : _open.Contains(group);

    private void Update()
    {
        var devices = (Library?.Definitions ?? Enumerable.Empty<DeviceDefinition>())
            .Where(d => Make is null or AllMakes || (d.Manufacturer ?? GeneralSymbols) == Make).ToList();
        var byId = devices.ToDictionary(d => d.Id);
        var rows = new List<object>();

        void Add(string name, IReadOnlyList<DeviceDefinition> members, bool isMixed)
        {
            if (members.Count == 0) return;
            if (!_groups.TryGetValue(name, out var group)) _groups[name] = group = new(name);
            (group.Count, group.IsOpen) = (members.Count, IsOpen(name));
            rows.Add(group);
            if (group.IsOpen) rows.AddRange(members.Select(d => new DevicePickerItem(name, d, DetailOf(d, isMixed), _favorites.Contains(d.Id))));
        }

        if (IsSearching)
        {
            // Groups with the best matches first, and so within each. Sorting keeps the order of the library among equals.
            var found = devices.Select(d => (Device: d, Score: DeviceSearch.Score(d, SearchText))).Where(f => f.Score is not null).ToList();
            foreach (var group in found.GroupBy(f => f.Device.Category).OrderBy(g => g.Min(f => f.Score)))
                Add(group.Key, [.. group.OrderBy(f => f.Score).Select(f => f.Device)], false);
        }
        else
        {
            IReadOnlyList<DeviceDefinition> Known(IEnumerable<string> ids) => [.. ids.Select(byId.GetValueOrDefault).OfType<DeviceDefinition>()];
            Add(FavoritesGroup, Known(_favorites), true);
            Add(RecentGroup, Known(_recent), true);
            foreach (var group in devices.GroupBy(d => d.Category)) Add(group.Key, [.. group], false);
        }
        Show(rows);
    }

    private static string DetailOf(DeviceDefinition device, bool isMixed) =>
        string.Join("  ·  ", new[] { isMixed ? device.Category : device.Category.Contains(device.Manufacturer ?? "") ? null : device.Manufacturer, device.PartNumber }.Where(t => !string.IsNullOrEmpty(t)));

    // Replaces only the part that differs, so that the list keeps its place, its selection and the keyboard.
    private void Show(List<object> rows)
    {
        var top = 0;
        while (top < rows.Count && top < Rows.Count && rows[top].Equals(Rows[top])) top++;
        var end = 0;
        while (end < rows.Count - top && end < Rows.Count - top && rows[^(end + 1)].Equals(Rows[^(end + 1)])) end++;
        for (var i = Rows.Count - end - 1; i >= top; i--) Rows.RemoveAt(i);
        for (var i = top; i < rows.Count - end; i++) Rows.Insert(i, rows[i]);
    }

    private void Remember()
    {
        Update();
        MemoryChanged?.Invoke(this, EventArgs.Empty);
    }

    // ---- What the user does ----

    public void Toggle(DevicePickerGroup group)
    {
        if (IsSearching)
        {
            if (!_closedInSearch.Remove(group.Name)) _closedInSearch.Add(group.Name);
            Update();
            return;
        }
        if (!_open.Remove(group.Name)) _open.Add(group.Name);
        Remember();
    }

    private void SetAll(bool open)
    {
        var names = Rows.OfType<DevicePickerGroup>().Select(g => g.Name).ToList();
        if (IsSearching)
        {
            _closedInSearch.Clear();
            if (!open) _closedInSearch.UnionWith(names);
            Update();
            return;
        }
        if (open) _open.UnionWith(names);
        else _open.ExceptWith(names);
        Remember();
    }

    public void ToggleFavorite(DeviceDefinition device)
    {
        if (!_favorites.Remove(device.Id)) _favorites.Add(device.Id);
        Remember();
    }

    /// <summary>Puts the keyboard in the search box, with the text selected.</summary>
    public void FocusSearch()
    {
        _search?.Focus();
        _search?.SelectAll();
    }

    /// <summary>What a click on a row does: opens or closes a group, picks a device up, or puts it back when it was picked up.</summary>
    internal void Click(object? row)
    {
        if (row is DevicePickerGroup group) Toggle(group);
        else if (row is DevicePickerItem item && Diagram is { } diagram)
        {
            if (diagram.Placing == item.Device) diagram.StopPlacing();
            else diagram.StartPlacing(item.Device);
        }
    }

    // The middle of the view, for the keyboard and a double-click.
    private void AddNow(DevicePickerItem item)
    {
        Diagram?.StopPlacing();
        Diagram?.AddDevice(item.Device);
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (_list is not null)
        {
            _list.PreviewMouseLeftButtonDown -= OnPress;
            _list.PreviewMouseMove -= OnMove;
            _list.PreviewMouseLeftButtonUp -= OnRelease;
            _list.PreviewKeyDown -= OnListKey;
        }
        if (_search is not null) _search.PreviewKeyDown -= OnSearchKey;
        _list = GetTemplateChild("PART_List") as ListBox;
        _search = GetTemplateChild("PART_Search") as TextBox;
        if (_search is not null) _search.PreviewKeyDown += OnSearchKey;
        if (_list is null) return;
        _list.PreviewMouseLeftButtonDown += OnPress;
        _list.PreviewMouseMove += OnMove;
        _list.PreviewMouseLeftButtonUp += OnRelease;
        _list.PreviewKeyDown += OnListKey;
    }

    // The row at the pointer, but not when it is on a button in the row.
    private static object? RowAt(object source)
    {
        for (var at = source as DependencyObject; at is not null; at = at is System.Windows.Media.Visual ? System.Windows.Media.VisualTreeHelper.GetParent(at) : LogicalTreeHelper.GetParent(at))
        {
            if (at is ButtonBase) return null;
            if (at is ListBoxItem item) return item.DataContext;
        }
        return null;
    }

    private void OnPress(object sender, MouseButtonEventArgs e)
    {
        (_pressed, _pressedAt) = (RowAt(e.OriginalSource), e.GetPosition(this));
        if (e.ClickCount != 2 || _pressed is not DevicePickerItem item) return;
        _pressed = null;
        AddNow(item);
        e.Handled = true;
    }

    private void OnMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _pressed is not DevicePickerItem item || _pressedAt is not { } start || _list is null) return;
        var moved = e.GetPosition(this) - start;
        if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        _pressed = null;
        Diagram?.StopPlacing();
        DragDrop.DoDragDrop(_list, new DataObject(typeof(DeviceDefinition), item.Device), DragDropEffects.Copy);
    }

    private void OnRelease(object sender, MouseButtonEventArgs e)
    {
        var row = _pressed;
        _pressed = null;
        if (row is not null && Equals(row, RowAt(e.OriginalSource)))
        {
            // The list box holds the mouse while its button is down, and the drawing needs it next.
            Mouse.Capture(null);
            Click(row);
        }
    }

    private void OnListKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && Placing is not null)
        {
            Diagram?.StopPlacing();
            e.Handled = true;
            return;
        }
        if (e.OriginalSource is ButtonBase) return;
        switch (_list!.SelectedItem)
        {
            case DevicePickerGroup group when e.Key is Key.Enter or Key.Space || e.Key == (group.IsOpen ? Key.Left : Key.Right): Toggle(group); break;
            case DevicePickerItem item when e.Key == Key.Enter: AddNow(item); break;
            case DevicePickerItem item when e.Key == Key.Left: Choose(Rows.OfType<DevicePickerGroup>().First(g => g.Name == item.Group)); break;
            default: return;
        }
        e.Handled = true;
    }

    private void OnSearchKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down && Rows.Count > 0) Choose(Rows.FirstOrDefault(r => r is DevicePickerItem) ?? Rows[0]);
        else if (e.Key == Key.Enter && IsSearching && Rows.OfType<DevicePickerItem>().FirstOrDefault() is { } first) Diagram?.StartPlacing(first.Device);
        else if (e.Key == Key.Escape && Placing is not null) Diagram?.StopPlacing();
        else if (e.Key == Key.Escape && SearchText != "") SetCurrentValue(SearchTextProperty, "");
        else return;
        e.Handled = true;
    }

    private void Choose(object row)
    {
        if (_list is null) return;
        _list.SelectedItem = row;
        _list.ScrollIntoView(row);
        _list.UpdateLayout();
        (_list.ItemContainerGenerator.ContainerFromItem(row) as ListBoxItem)?.Focus();
    }
}
