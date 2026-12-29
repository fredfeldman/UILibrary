using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using UILibrary.Wpf.Theming;

namespace UILibrary.Wpf.Controls;

/// <summary>Says which tab is about to close. Set Cancel to keep it.</summary>
public sealed class DocumentClosingEventArgs(UiDocumentTab tab, object item) : CancelEventArgs
{
    public UiDocumentTab Tab { get; } = tab;
    /// <summary>The object from ItemsSource, or the tab itself.</summary>
    public object Item { get; } = item;
}

/// <summary>Says which tab has closed.</summary>
public sealed class DocumentClosedEventArgs(UiDocumentTab tab, object item) : EventArgs
{
    public UiDocumentTab Tab { get; } = tab;
    /// <summary>The object from ItemsSource, or the tab itself.</summary>
    public object Item { get; } = item;
}

/// <summary>Tabs for open documents, which the user can close. The app can ask first, and a dot marks unsaved changes.</summary>
[TemplatePart(Name = "PART_AllTabs", Type = typeof(ButtonBase))]
[TemplatePart(Name = "PART_Row", Type = typeof(ScrollViewer))]
[TemplatePart(Name = "PART_SelectedContentHost", Type = typeof(ContentPresenter))]
[StyleTypedProperty(Property = nameof(ItemContainerStyle), StyleTargetType = typeof(UiDocumentTab))]
public class UiDocumentTabs : TabControl
{
    // The items by when they were selected, the latest last.
    private readonly List<object> _recent = [];
    private ButtonBase? _allTabs;
    private ScrollViewer? _row;

    /// <summary>Closes the tab that it comes from, or else the selected one.</summary>
    public static readonly RoutedUICommand CloseCommand = new(UiTexts.Get("Close"), nameof(CloseCommand), typeof(UiDocumentTabs), [new KeyGesture(Key.F4, ModifierKeys.Control)]);
    /// <summary>Closes all tabs but the one that it comes from, or the selected one.</summary>
    public static readonly RoutedUICommand CloseOthersCommand = new(UiTexts.Get("Close others"), nameof(CloseOthersCommand), typeof(UiDocumentTabs));
    /// <summary>Closes all tabs.</summary>
    public static readonly RoutedUICommand CloseAllCommand = new(UiTexts.Get("Close all"), nameof(CloseAllCommand), typeof(UiDocumentTabs));

    static UiDocumentTabs()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiDocumentTabs), new FrameworkPropertyMetadata(typeof(UiDocumentTabs)));
        Bind(CloseCommand, (_, tab) => tab is null ? [] : [tab]);
        Bind(CloseOthersCommand, (tabs, tab) => tab is null ? [] : tabs.Tabs.Where(t => t != tab));
        Bind(CloseAllCommand, (tabs, _) => tabs.Tabs);

        static void Bind(RoutedCommand command, Func<UiDocumentTabs, UiDocumentTab?, IEnumerable<UiDocumentTab>> closing)
        {
            List<UiDocumentTab> Closing(object sender, object source) =>
                [.. closing((UiDocumentTabs)sender, ((UiDocumentTabs)sender).TabOf(source as DependencyObject)).Where(t => t.CanClose)];
            CommandManager.RegisterClassCommandBinding(typeof(UiDocumentTabs), new CommandBinding(command,
                (sender, e) => ((UiDocumentTabs)sender).Close(Closing(sender, e.OriginalSource)),
                (sender, e) => { e.CanExecute = Closing(sender, e.OriginalSource).Count > 0; e.Handled = true; }));
        }
    }

    public UiDocumentTabs() => ItemContainerGenerator.StatusChanged += (_, _) =>
    {
        if (ItemContainerGenerator.Status != GeneratorStatus.ContainersGenerated) return;
        // Buttons with the commands hear of it at once, and not only at the next key or click.
        CommandManager.InvalidateRequerySuggested();
        // A document that opens in empty tabs shows, unless the app selects one itself.
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => { if (SelectedIndex < 0 && HasItems) SetCurrentValue(SelectedIndexProperty, 0); });
    };

    protected override void OnItemsChanged(NotifyCollectionChangedEventArgs e)
    {
        base.OnItemsChanged(e);
        CommandManager.InvalidateRequerySuggested();
    }

    /// <summary>Comes before a tab closes, also for each tab that closes with others. This is the place to ask about unsaved changes.</summary>
    public event EventHandler<DocumentClosingEventArgs>? TabClosing;
    /// <summary>Comes after a tab has closed.</summary>
    public event EventHandler<DocumentClosedEventArgs>? TabClosed;

    internal IEnumerable<UiDocumentTab> Tabs => Enumerable.Range(0, Items.Count).Select(ItemContainerGenerator.ContainerFromIndex).OfType<UiDocumentTab>();

    protected override bool IsItemItsOwnContainerOverride(object item) => item is UiDocumentTab;
    protected override DependencyObject GetContainerForItemOverride() => new UiDocumentTab();

    protected override void PrepareContainerForItemOverride(DependencyObject element, object item)
    {
        base.PrepareContainerForItemOverride(element, item);
        ItemNames.Follow(this, element, item);
    }

    public override void OnApplyTemplate()
    {
        if (_allTabs is not null) _allTabs.Click -= OnAllTabs;
        if (_row is not null)
        {
            _row.PreviewMouseWheel -= OnRowWheel;
            _row.ScrollChanged -= OnRowChanged;
        }
        base.OnApplyTemplate();
        _allTabs = GetTemplateChild("PART_AllTabs") as ButtonBase;
        _row = GetTemplateChild("PART_Row") as ScrollViewer;
        if (_allTabs is not null) _allTabs.Click += OnAllTabs;
        if (_row is null) return;
        _row.PreviewMouseWheel += OnRowWheel;
        _row.ScrollChanged += OnRowChanged;
    }

    /// <summary>Closes a tab, unless <see cref="TabClosing"/> stops it. To close one without asking, remove it from the items.</summary>
    /// <param name="item">A tab, or its object from ItemsSource.</param>
    /// <returns>Whether it closed.</returns>
    public bool CloseTab(object item) =>
        (item as UiDocumentTab ?? ItemContainerGenerator.ContainerFromItem(item) as UiDocumentTab) is { } tab && ItemContainerGenerator.IndexFromContainer(tab) >= 0 && Close([tab]);

    /// <summary>Closes all tabs, also those that the user may not close. When <see cref="TabClosing"/> stops one of them, all stay. Call it when the window closes.</summary>
    /// <returns>Whether they closed.</returns>
    public bool CloseAllTabs() => Close([.. Tabs]);

    private bool Close(IReadOnlyList<UiDocumentTab> tabs)
    {
        // All are asked about before the first one goes.
        foreach (var tab in tabs)
        {
            // The user sees what the question is about.
            if (tab.IsModified) tab.SetCurrentValue(IsSelectedProperty, true);
            var e = new DocumentClosingEventArgs(tab, ItemContainerGenerator.ItemFromContainer(tab));
            TabClosing?.Invoke(this, e);
            if (e.Cancel) return false;
        }
        var hadFocus = IsKeyboardFocusWithin;
        var items = tabs.Select(ItemContainerGenerator.ItemFromContainer).ToList();
        // The tab used before comes back, and not one that only stood beside it.
        if (items.Contains(SelectedItem) && _recent.LastOrDefault(i => !items.Contains(i) && Items.Contains(i)) is { } before) SetCurrentValue(SelectedItemProperty, before);
        for (var i = 0; i < tabs.Count; i++)
        {
            // The app can have removed it while it was asked.
            if (Items.Contains(items[i])) Remove(items[i]);
            TabClosed?.Invoke(this, new DocumentClosedEventArgs(tabs[i], items[i]));
        }
        if (hadFocus) Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (!IsKeyboardFocusWithin) (GetTemplateChild("PART_SelectedContentHost") as UIElement)?.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        });
        return true;
    }

    // A source that is no list is for the app to change, when it hears of the closed tab.
    private void Remove(object item)
    {
        if (ItemsSource is null) Items.Remove(item);
        else if (((ItemsSource as ICollectionView)?.SourceCollection ?? ItemsSource) is IList { IsReadOnly: false, IsFixedSize: false } list) list.Remove(item);
    }

    /// <summary>The tab around an element, or the selected one.</summary>
    private UiDocumentTab? TabOf(DependencyObject? source) =>
        Ribbon.UiRibbon.Ancestors(source).OfType<UiDocumentTab>().FirstOrDefault(t => ItemsControlFromItemContainer(t) == this)
        ?? (SelectedIndex < 0 ? null : ItemContainerGenerator.ContainerFromIndex(SelectedIndex) as UiDocumentTab);

    protected override void OnSelectionChanged(SelectionChangedEventArgs e)
    {
        base.OnSelectionChanged(e);
        _recent.RemoveAll(i => !Items.Contains(i) || i == SelectedItem);
        if (SelectedItem is not { } item) return;
        _recent.Add(item);
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => (ItemContainerGenerator.ContainerFromItem(item) as FrameworkElement)?.BringIntoView());
    }

    // The list of all tabs is there only while some are out of sight.
    private void OnRowChanged(object sender, ScrollChangedEventArgs e)
    {
        if (_allTabs is not null && e.OriginalSource == _row) _allTabs.Visibility = _row!.ScrollableWidth > 0.5 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnRowWheel(object sender, MouseWheelEventArgs e)
    {
        if (_row!.ScrollableWidth == 0) return;
        _row.ScrollToHorizontalOffset(_row.HorizontalOffset - e.Delta);
        e.Handled = true;
    }

    private void OnAllTabs(object sender, RoutedEventArgs e)
    {
        var menu = MakeList();
        (menu.PlacementTarget, menu.Placement) = (_allTabs, PlacementMode.Bottom);
        menu.IsOpen = true;
    }

    /// <summary>All tabs by name, for when they do not fit.</summary>
    internal ContextMenu MakeList()
    {
        var menu = new ContextMenu();
        ThemeManager.Follow(this, menu);
        foreach (var tab in Tabs.Where(t => t.Visibility == Visibility.Visible))
        {
            // An underscore in a name is no access key.
            var item = new MenuItem { Header = ((tab.IsModified ? "● " : "") + tab.Title).Replace("_", "__"), IsChecked = tab.IsSelected, IsEnabled = tab.IsEnabled };
            item.Click += (_, _) => tab.SetCurrentValue(IsSelectedProperty, true);
            menu.Items.Add(item);
        }
        return menu;
    }
}

/// <summary>Tab of <see cref="UiDocumentTabs"/>. An icon comes from <c>ui:UiIcon.Glyph</c>.</summary>
public class UiDocumentTab : TabItem
{
    private bool _middlePressed;

    static UiDocumentTab() => DefaultStyleKeyProperty.OverrideMetadata(typeof(UiDocumentTab), new FrameworkPropertyMetadata(typeof(UiDocumentTab)));

    public static readonly DependencyProperty IsModifiedProperty = DependencyProperty.Register(nameof(IsModified), typeof(bool), typeof(UiDocumentTab), new PropertyMetadata(false));
    public static readonly DependencyProperty CanCloseProperty = DependencyProperty.Register(
        nameof(CanClose), typeof(bool), typeof(UiDocumentTab), new PropertyMetadata(true, (_, _) => CommandManager.InvalidateRequerySuggested()));

    /// <summary>Marks unsaved changes with a dot.</summary>
    public bool IsModified { get => (bool)GetValue(IsModifiedProperty); set => SetValue(IsModifiedProperty, value); }
    /// <summary>Whether the user may close the tab. Code always can.</summary>
    public bool CanClose { get => (bool)GetValue(CanCloseProperty); set => SetValue(CanCloseProperty, value); }

    internal string Title => System.Windows.Automation.AutomationProperties.GetName(this) is { Length: > 0 } name ? name
        : Header as string ?? TextIn(this) ?? "";

    // With a template, the name is what the tab shows.
    private static string? TextIn(DependencyObject element)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
        {
            var child = VisualTreeHelper.GetChild(element, i);
            if (child is ButtonBase or UIElement { IsVisible: false }) continue;
            if (child is TextBlock { Text.Length: > 0, Name: not ("Icon" or "Dot") } text) return text.Text;
            if (TextIn(child) is { } inner) return inner;
        }
        return null;
    }

    // Events of the content come here too, because the tab owns it.
    private bool IsOnTab(MouseEventArgs e) => new Rect(RenderSize).Contains(e.GetPosition(this));

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.ChangedButton == MouseButton.Middle) e.Handled = PressMiddle(IsOnTab(e));
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.ChangedButton == MouseButton.Middle && ReleaseMiddle(IsOnTab(e))) e.Handled = true;
    }

    internal bool PressMiddle(bool isOnTab) => _middlePressed = isOnTab;

    /// <summary>Closes the tab when the button went down on it too.</summary>
    internal bool ReleaseMiddle(bool isOnTab)
    {
        var closes = _middlePressed && isOnTab;
        _middlePressed = false;
        if (closes) UiDocumentTabs.CloseCommand.Execute(null, this);
        return closes;
    }

    protected override void OnContextMenuOpening(ContextMenuEventArgs e)
    {
        base.OnContextMenuOpening(e);
        // Not for the content, and not instead of a menu of the app.
        if (e.Handled || ContextMenu is not null || !IsMouseOverTab(e)) return;
        var menu = MakeMenu();
        (menu.PlacementTarget, menu.Placement) = (this, e.CursorLeft < 0 ? PlacementMode.Bottom : PlacementMode.MousePoint);
        menu.IsOpen = true;
        e.Handled = true;
    }

    private bool IsMouseOverTab(ContextMenuEventArgs e) => e.OriginalSource is Visual source && (source == this || IsAncestorOf(source));

    internal ContextMenu MakeMenu()
    {
        var menu = new ContextMenu();
        ThemeManager.Follow(this, menu);
        foreach (var (command, keys) in new[] { (UiDocumentTabs.CloseCommand, UiTexts.Get("Ctrl+F4")), (UiDocumentTabs.CloseOthersCommand, ""), (UiDocumentTabs.CloseAllCommand, "") })
            menu.Items.Add(new MenuItem { Command = command, CommandTarget = this, Header = command.Text, InputGestureText = keys });
        return menu;
    }
}
