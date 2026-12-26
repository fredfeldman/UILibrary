using System.Collections;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace UILibrary.Wpf.Ribbon;

/// <summary>How a control looks in a ribbon.</summary>
public enum RibbonSize
{
    /// <summary>The icon above the text, as high as the group.</summary>
    Large,
    /// <summary>The icon before the text. Up to three are under each other.</summary>
    Small,
    /// <summary>The icon alone. Without an icon, the text.</summary>
    Icon,
}

/// <summary>Commands of a window in tabs and groups. Groups get smaller when the window does.</summary>
[TemplatePart(Name = "PART_Body", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_QuickAccess", Type = typeof(ContentPresenter))]
[TemplatePart(Name = "PART_Inline", Type = typeof(Decorator))]
[TemplatePart(Name = "PART_DropDown", Type = typeof(Decorator))]
[StyleTypedProperty(Property = "ItemContainerStyle", StyleTargetType = typeof(UiRibbonTab))]
public class UiRibbon : TabControl
{
    private readonly RibbonQuickAccess _quickAccess = new();
    private readonly RibbonKeyTips _keyTips;
    private FrameworkElement? _body;
    private Decorator? _inline, _dropDown;
    private UiRibbonGroup? _openGroup;
    private Window? _window;
    private WeakReference<IInputElement>? _returnTo;

    /// <summary>Shows only the tabs, or everything again. Ctrl+F1 does the same.</summary>
    public static readonly RoutedUICommand ToggleMinimizedCommand = new(UiTexts.Get("Show only the tabs"), nameof(ToggleMinimizedCommand), typeof(UiRibbon));

    static UiRibbon()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiRibbon), new FrameworkPropertyMetadata(typeof(UiRibbon)));
        // Commands of the ribbon go to what has the focus in the rest of the window.
        FocusManager.IsFocusScopeProperty.OverrideMetadata(typeof(UiRibbon), new PropertyMetadata(true));
        CommandManager.RegisterClassCommandBinding(typeof(UiRibbon), new CommandBinding(ToggleMinimizedCommand, (s, _) => ((UiRibbon)s).ToggleMinimized()));
    }

    public UiRibbon()
    {
        _keyTips = new RibbonKeyTips(this);
        AddLogicalChild(_quickAccess);
        AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(OnClick), handledEventsToo: true);
        Loaded += (_, _) => { Attach(Window.GetWindow(this)); SelectVisibleTab(); };
        Unloaded += (_, _) => Attach(null);
        IsVisibleChanged += (_, _) => { if (!IsVisible) CloseAll(); };
    }

    public static readonly DependencyProperty IsMinimizedProperty = DependencyProperty.Register(
        nameof(IsMinimized), typeof(bool), typeof(UiRibbon),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiRibbon)d).OnMinimizedChanged()));
    public static readonly DependencyProperty IsDropDownOpenProperty = DependencyProperty.Register(
        nameof(IsDropDownOpen), typeof(bool), typeof(UiRibbon),
        new PropertyMetadata(false, null, (d, value) => (bool)value && ((UiRibbon)d).IsMinimized));
    public static readonly DependencyProperty TabRowContentProperty = DependencyProperty.Register(
        nameof(TabRowContent), typeof(object), typeof(UiRibbon), new PropertyMetadata(null, (d, e) =>
        {
            var ribbon = (UiRibbon)d;
            ribbon.RemoveLogicalChild(e.OldValue);
            ribbon.AddLogicalChild(e.NewValue);
        }));
    public static readonly DependencyProperty SizeProperty = DependencyProperty.RegisterAttached(
        "Size", typeof(RibbonSize), typeof(UiRibbon), new PropertyMetadata(RibbonSize.Small, (d, _) => UiRibbonGroup.Of(d)?.Refresh()));
    public static readonly DependencyProperty KeyTipProperty = DependencyProperty.RegisterAttached(
        "KeyTip", typeof(string), typeof(UiRibbon), new PropertyMetadata(null));
    private static readonly DependencyPropertyKey ShownSizeKey = DependencyProperty.RegisterAttachedReadOnly(
        "ShownSize", typeof(RibbonSize), typeof(UiRibbon), new FrameworkPropertyMetadata(RibbonSize.Small, FrameworkPropertyMetadataOptions.Inherits));
    public static readonly DependencyProperty ShownSizeProperty = ShownSizeKey.DependencyProperty;

    /// <summary>Shows only the tabs. A click on one then opens it over the window.</summary>
    public bool IsMinimized { get => (bool)GetValue(IsMinimizedProperty); set => SetValue(IsMinimizedProperty, value); }
    /// <summary>Whether a minimized ribbon shows its tab over the window.</summary>
    public bool IsDropDownOpen { get => (bool)GetValue(IsDropDownOpenProperty); set => SetValue(IsDropDownOpenProperty, value); }
    /// <summary>Content at the right end of the row of tabs.</summary>
    public object? TabRowContent { get => GetValue(TabRowContentProperty); set => SetValue(TabRowContentProperty, value); }
    /// <summary>Buttons before the tabs, which show in every tab. Those with an icon show no text.</summary>
    public ItemCollection QuickAccess => _quickAccess.Items;

    /// <summary>The size a control has in its group while there is room.</summary>
    public static RibbonSize GetSize(DependencyObject element) => (RibbonSize)element.GetValue(SizeProperty);
    public static void SetSize(DependencyObject element, RibbonSize value) => element.SetValue(SizeProperty, value);
    /// <summary>The keys that choose a tab, group or control after Alt, such as H. Without them, the ribbon takes a free letter of the text.</summary>
    public static string? GetKeyTip(DependencyObject element) => (string?)element.GetValue(KeyTipProperty);
    public static void SetKeyTip(DependencyObject element, string? value) => element.SetValue(KeyTipProperty, value);
    /// <summary>The size a control has now. Styles use it.</summary>
    public static RibbonSize GetShownSize(DependencyObject element) => (RibbonSize)element.GetValue(ShownSizeProperty);

    internal RibbonKeyTips KeyTips => _keyTips;
    internal IEnumerable<UiRibbonTab> Tabs => Enumerable.Range(0, Items.Count).Select(ItemContainerGenerator.ContainerFromIndex).OfType<UiRibbonTab>();
    internal UiRibbonTab? SelectedTab => SelectedIndex < 0 ? null : ItemContainerGenerator.ContainerFromIndex(SelectedIndex) as UiRibbonTab;

    protected override IEnumerator LogicalChildren
    {
        get
        {
            var children = new List<object> { _quickAccess };
            if (TabRowContent is { } content) children.Add(content);
            for (var inner = base.LogicalChildren; inner?.MoveNext() == true;) children.Add(inner.Current!);
            return children.GetEnumerator();
        }
    }

    protected override bool IsItemItsOwnContainerOverride(object item) => item is UiRibbonTab;
    protected override DependencyObject GetContainerForItemOverride() => new UiRibbonTab();

    public override void OnApplyTemplate()
    {
        if (_body?.Parent is Decorator old) old.Child = null;
        base.OnApplyTemplate();
        _body = GetTemplateChild("PART_Body") as FrameworkElement;
        _inline = GetTemplateChild("PART_Inline") as Decorator;
        _dropDown = GetTemplateChild("PART_DropDown") as Decorator;
        if (GetTemplateChild("PART_QuickAccess") is ContentPresenter place) place.Content = _quickAccess;
        PlaceBody();
    }

    /// <summary>Gives a control the look of the ribbon, unless it has a style of its own.</summary>
    internal static void Prepare(DependencyObject element, RibbonSize size)
    {
        element.SetValue(ShownSizeKey, size);
        // A field without a label fits in one row.
        if (element is ComboBox or TextBoxBase && element is Control { Padding: { Top: > 2 } padding } field)
            field.SetCurrentValue(Control.PaddingProperty, new Thickness(padding.Left, 2, padding.Right, 2));
        if (element is not FrameworkElement control || control.ReadLocalValue(StyleProperty) != DependencyProperty.UnsetValue) return;
        if (control is ButtonBase and not CheckBox and not Controls.UiToggleSwitch) control.SetResourceReference(StyleProperty, "Ui.Ribbon.Button");
        else if (control is Separator) control.SetResourceReference(StyleProperty, "Ui.Ribbon.Separator");
    }

    // The same content is under the tabs or in the popup.
    private void PlaceBody()
    {
        if (_body is null || (IsMinimized ? _dropDown : _inline) is not { } host || host.Child == _body) return;
        foreach (var other in new[] { _inline, _dropDown })
            if (other?.Child == _body) other.Child = null;
        host.Child = _body;
    }

    private void OnMinimizedChanged()
    {
        CloseAll();
        CoerceValue(IsDropDownOpenProperty);
        PlaceBody();
    }

    private void ToggleMinimized() => SetCurrentValue(IsMinimizedProperty, !IsMinimized);

    /// <summary>Selects another tab when the selected one is hidden.</summary>
    internal void SelectVisibleTab()
    {
        if (SelectedTab is { Visibility: Visibility.Visible }) return;
        if (Tabs.FirstOrDefault(t => t.Visibility == Visibility.Visible) is { } first) first.SetCurrentValue(IsSelectedProperty, true);
    }

    internal void OnTabClicked(UiRibbonTab tab, int clicks)
    {
        var same = tab.IsSelected;
        tab.SetCurrentValue(IsSelectedProperty, true);
        if (clicks == 2) ToggleMinimized();
        else if (IsMinimized) SetCurrentValue(IsDropDownOpenProperty, !(same && IsDropDownOpen));
    }

    /// <summary>Moves the focus from the tabs to the first control below them.</summary>
    internal void EnterTab()
    {
        if (IsMinimized) SetCurrentValue(IsDropDownOpenProperty, true);
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => _body?.MoveFocus(new TraversalRequest(FocusNavigationDirection.First)));
    }

    internal void OnGroupOpened(UiRibbonGroup group)
    {
        if (_openGroup != group) _openGroup?.SetCurrentValue(UiRibbonGroup.IsDropDownOpenProperty, false);
        _openGroup = group;
    }

    internal void OnGroupClosed(UiRibbonGroup group)
    {
        if (_openGroup == group) _openGroup = null;
    }

    private void CloseAll()
    {
        _openGroup?.SetCurrentValue(UiRibbonGroup.IsDropDownOpenProperty, false);
        SetCurrentValue(IsDropDownOpenProperty, false);
        _keyTips.End();
    }

    /// <summary>After a command: closes what is open, and gives the focus back, unless the command moved it.</summary>
    internal void Finish()
    {
        var inside = IsWithin(Keyboard.FocusedElement as DependencyObject, this);
        CloseAll();
        if (inside) ReturnFocus();
    }

    private void ReturnFocus()
    {
        if (_returnTo is null || !_returnTo.TryGetTarget(out var target) || target is UIElement { IsVisible: false } or UIElement { IsEnabled: false } || !target.Focusable)
            target = _window is null ? null : FocusManager.GetFocusedElement(_window) ?? _window;
        Keyboard.Focus(target);
    }

    private void OnClick(object sender, RoutedEventArgs e)
    {
        // Not the parts of a combo box, and not what only opens something.
        if (e.OriginalSource is not ButtonBase { TemplatedParent: null } button || button is Controls.UiMenuButton { OpensMenu: true }) return;
        // Later, because the command comes after this event.
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (button is ToggleButton && (IsDropDownOpen || _openGroup is not null)) return; // several can be wanted
            Finish();
        });
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        if (e.OldFocus is DependencyObject old && !IsWithin(old, this)) _returnTo = new(e.OldFocus);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None)
        {
            e.Handled = true;
            if (_openGroup is { } group)
            {
                group.SetCurrentValue(UiRibbonGroup.IsDropDownOpenProperty, false);
                group.FocusButton();
            }
            else if (IsDropDownOpen)
            {
                SetCurrentValue(IsDropDownOpenProperty, false);
                SelectedTab?.Focus();
            }
            else ReturnFocus();
            return;
        }
        // The base takes Home and End for the tabs, also from the controls below them.
        if (e.OriginalSource is UiRibbonTab || e.Key == Key.Tab) base.OnKeyDown(e);
    }

    private void Attach(Window? window)
    {
        if (_window == window) return;
        if (_window is not null)
        {
            _window.PreviewMouseDown -= OnWindowMouseDown;
            _window.KeyDown -= OnWindowKeyDown;
            _window.Deactivated -= OnWindowChanged;
            _window.LocationChanged -= OnWindowChanged;
            _window.SizeChanged -= OnWindowSizeChanged;
            CloseAll();
        }
        _window = window;
        _keyTips.Attach(window);
        if (window is null) return;
        window.PreviewMouseDown += OnWindowMouseDown;
        window.KeyDown += OnWindowKeyDown;
        window.Deactivated += OnWindowChanged;
        window.LocationChanged += OnWindowChanged;
        window.SizeChanged += OnWindowSizeChanged;
    }

    private void OnWindowChanged(object? sender, EventArgs e) => CloseAll();
    private void OnWindowSizeChanged(object sender, SizeChangedEventArgs e) => CloseAll();

    private void OnWindowMouseDown(object sender, MouseButtonEventArgs e)
    {
        var source = e.OriginalSource as DependencyObject;
        _keyTips.End();
        if (_openGroup is { } group && !IsWithin(source, group)) group.SetCurrentValue(UiRibbonGroup.IsDropDownOpenProperty, false);
        if (IsDropDownOpen && !IsWithin(source, this)) SetCurrentValue(IsDropDownOpenProperty, false);
    }

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Handled || e.Key != Key.F1 || Keyboard.Modifiers != ModifierKeys.Control || !IsVisible || !IsEnabled) return;
        ToggleMinimized();
        e.Handled = true;
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    /// <summary>A tab control tells screen readers of its tabs only; what else is in their row has to be added.</summary>
    private sealed class Peer(UiRibbon ribbon) : TabControlAutomationPeer(ribbon)
    {
        protected override string GetClassNameCore() => nameof(UiRibbon);
        protected override List<AutomationPeer> GetChildrenCore() =>
            [.. ribbon.QuickAccess.OfType<UIElement>().Select(CreatePeerForElement).OfType<AutomationPeer>(), .. base.GetChildrenCore() ?? [],
             .. new[] { ribbon.TabRowContent as UIElement, ribbon.GetTemplateChild("PART_Minimize") as UIElement }.OfType<UIElement>()
                .SelectMany(e => CreatePeerForElement(e) is { } peer ? [peer] : new UIElementAutomationPeer(e).GetChildren() ?? [])];
    }

    /// <summary>Whether an element is in another, also through popups and menus.</summary>
    internal static bool IsWithin(DependencyObject? element, DependencyObject ancestor) => Ancestors(element).Contains(ancestor);

    internal static IEnumerable<DependencyObject> Ancestors(DependencyObject? element)
    {
        while (element is not null)
        {
            yield return element;
            element = LogicalTreeHelper.GetParent(element) ?? (element is Visual ? VisualTreeHelper.GetParent(element) : null) ?? (element as Popup)?.PlacementTarget;
        }
    }
}

/// <summary>The buttons before the tabs of a <see cref="UiRibbon"/>.</summary>
internal sealed class RibbonQuickAccess : ItemsControl
{
    public RibbonQuickAccess() => SetResourceReference(StyleProperty, "Ui.Ribbon.QuickAccess");

    protected override bool IsItemItsOwnContainerOverride(object item) => item is UIElement;

    protected override void PrepareContainerForItemOverride(DependencyObject element, object item)
    {
        base.PrepareContainerForItemOverride(element, item);
        UiRibbon.Prepare(element, RibbonSize.Icon);
    }
}
