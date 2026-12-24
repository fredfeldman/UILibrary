using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace UILibrary.Wpf.Controls;

/// <summary>What the arrow of a button does.</summary>
public enum MenuArrow
{
    /// <summary>There is no arrow.</summary>
    None,
    /// <summary>The whole button opens the menu.</summary>
    Menu,
    /// <summary>The arrow alone opens the menu.</summary>
    Split,
}

/// <summary>Button that opens a menu. With <see cref="IsSplit"/>, only its arrow does, and the rest is a button of its own.</summary>
[TemplatePart(Name = "PART_Arrow", Type = typeof(UIElement))]
public class UiMenuButton : Button
{
    private long _closedAt = -1000;
    private bool _pressClosed, _picked;

    static UiMenuButton() => DefaultStyleKeyProperty.OverrideMetadata(typeof(UiMenuButton), new FrameworkPropertyMetadata(typeof(UiMenuButton)));

    public UiMenuButton() => UpdateArrow();

    public static readonly DependencyProperty MenuProperty = DependencyProperty.Register(
        nameof(Menu), typeof(ContextMenu), typeof(UiMenuButton), new PropertyMetadata(null, (d, e) => ((UiMenuButton)d).OnMenuChanged((ContextMenu?)e.OldValue, (ContextMenu?)e.NewValue)));
    public static readonly DependencyProperty IsSplitProperty = DependencyProperty.Register(
        nameof(IsSplit), typeof(bool), typeof(UiMenuButton), new PropertyMetadata(false, (d, _) => ((UiMenuButton)d).UpdateArrow()));
    private static readonly DependencyPropertyKey ArrowKey = DependencyProperty.RegisterAttachedReadOnly(
        "Arrow", typeof(MenuArrow), typeof(UiMenuButton), new PropertyMetadata(MenuArrow.None));
    public static readonly DependencyProperty ArrowProperty = ArrowKey.DependencyProperty;

    /// <summary>The menu. It has the data context of the button, unless it has its own.</summary>
    public ContextMenu? Menu { get => (ContextMenu?)GetValue(MenuProperty); set => SetValue(MenuProperty, value); }
    /// <summary>Lets the button do its own Command or Click, and only the arrow open the menu.</summary>
    public bool IsSplit { get => (bool)GetValue(IsSplitProperty); set => SetValue(IsSplitProperty, value); }

    /// <summary>What the arrow of a button does. Templates of buttons use it.</summary>
    public static MenuArrow GetArrow(DependencyObject element) => (MenuArrow)element.GetValue(ArrowProperty);

    internal static void SetArrow(DependencyObject element, MenuArrow value) => element.SetValue(ArrowKey, value);

    internal bool OpensMenu => !IsSplit;

    private void UpdateArrow() => SetArrow(this, IsSplit ? MenuArrow.Split : MenuArrow.Menu);

    private void OnMenuChanged(ContextMenu? old, ContextMenu? menu)
    {
        if (old is not null)
        {
            old.Closed -= OnMenuClosed;
            CommandManager.RemoveCanExecuteHandler(old, OnMenuCanExecute);
            CommandManager.RemoveExecutedHandler(old, OnMenuExecuted);
            old.RemoveHandler(MenuItem.ClickEvent, new RoutedEventHandler(OnMenuItemClick));
            if (BindingOperations.GetBinding(old, DataContextProperty)?.Source == this) BindingOperations.ClearBinding(old, DataContextProperty);
        }
        if (menu is null) return;
        menu.Closed += OnMenuClosed;
        CommandManager.AddCanExecuteHandler(menu, OnMenuCanExecute);
        CommandManager.AddExecutedHandler(menu, OnMenuExecuted);
        menu.AddHandler(MenuItem.ClickEvent, new RoutedEventHandler(OnMenuItemClick), handledEventsToo: true);
        if (menu.ReadLocalValue(DataContextProperty) == DependencyProperty.UnsetValue)
            menu.SetBinding(DataContextProperty, new Binding(nameof(DataContext)) { Source = this });
    }

    /// <summary>Opens the menu below the button.</summary>
    public void OpenMenu()
    {
        if (Menu is not { } menu || !IsEnabled) return;
        _picked = false;
        menu.PlacementTarget = this;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
        // The items asked before the menu had a button.
        CommandManager.InvalidateRequerySuggested();
        RaisePeer(false, true);
    }

    // A menu is in a window of its own, where its commands end. They go on from the button.
    private void OnMenuCanExecute(object sender, CanExecuteRoutedEventArgs e)
    {
        if (e.Handled || e.Command is not RoutedCommand command) return;
        e.CanExecute = command.CanExecute(e.Parameter, this);
        e.Handled = true;
    }

    private void OnMenuExecuted(object sender, ExecutedRoutedEventArgs e)
    {
        if (e.Handled || e.Command is not RoutedCommand command) return;
        command.Execute(e.Parameter, this);
        e.Handled = true;
    }

    private void OnMenuItemClick(object sender, RoutedEventArgs e) => _picked = true;

    private void OnMenuClosed(object sender, RoutedEventArgs e)
    {
        _closedAt = Environment.TickCount64;
        RaisePeer(true, false);
        if (_picked) Dispatcher.BeginInvoke(DispatcherPriority.Input, () => Ribbon.UiRibbon.Ancestors(this).OfType<Ribbon.UiRibbon>().FirstOrDefault()?.Finish());
    }

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        // The press that closed the menu gets here too, and must not open it again.
        _pressClosed = Environment.TickCount64 - _closedAt < 100;
        base.OnPreviewMouseLeftButtonDown(e);
        if (IsSplit && GetTemplateChild("PART_Arrow") is UIElement arrow && arrow.InputHitTest(e.GetPosition(arrow)) is not null)
        {
            if (!_pressClosed) OpenMenu();
            e.Handled = true;
        }
    }

    protected override void OnClick()
    {
        base.OnClick();
        if (IsSplit) return;
        if (!_pressClosed) OpenMenu();
        _pressClosed = false;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.F4 && Keyboard.Modifiers == ModifierKeys.None || key == Key.Down && Keyboard.Modifiers is ModifierKeys.Alt or ModifierKeys.None)
        {
            OpenMenu();
            e.Handled = true;
        }
        else base.OnKeyDown(e);
    }

    private void RaisePeer(bool from, bool to) =>
        UIElementAutomationPeer.FromElement(this)?.RaisePropertyChangedEvent(ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty, State(from), State(to));

    private static ExpandCollapseState State(bool open) => open ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed;

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(UiMenuButton owner) : ButtonAutomationPeer(owner), IExpandCollapseProvider
    {
        private UiMenuButton Button => (UiMenuButton)Owner;

        protected override string GetClassNameCore() => nameof(UiMenuButton);
        public override object GetPattern(PatternInterface pattern) => pattern == PatternInterface.ExpandCollapse ? this : base.GetPattern(pattern);

        ExpandCollapseState IExpandCollapseProvider.ExpandCollapseState => State(Button.Menu?.IsOpen == true);
        void IExpandCollapseProvider.Expand()
        {
            if (!IsEnabled()) throw new ElementNotEnabledException();
            Button.OpenMenu();
        }
        void IExpandCollapseProvider.Collapse() => Button.Menu?.SetCurrentValue(ContextMenu.IsOpenProperty, false);
    }
}
