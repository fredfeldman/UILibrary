using System.Collections.Specialized;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace UILibrary.Wpf.Controls;

/// <summary>
/// The way to where the user is, such as a project, a sheet and a drawing on it. A click goes back up. What does not
/// fit goes into a menu at the start.
/// </summary>
[TemplatePart(Name = "PART_More", Type = typeof(UiMenuButton))]
public class UiBreadcrumb : ItemsControl
{
    private UiMenuButton? _more;
    private int _hidden;

    static UiBreadcrumb()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiBreadcrumb), new FrameworkPropertyMetadata(typeof(UiBreadcrumb)));
        FocusableProperty.OverrideMetadata(typeof(UiBreadcrumb), new FrameworkPropertyMetadata(false));
    }

    public UiBreadcrumb() => ItemContainerGenerator.StatusChanged += (_, _) =>
    {
        if (ItemContainerGenerator.Status == GeneratorStatus.ContainersGenerated) Update();
    };

    public static readonly DependencyProperty CommandProperty = DependencyProperty.Register(
        nameof(Command), typeof(ICommand), typeof(UiBreadcrumb), new PropertyMetadata(null));
    private static readonly DependencyPropertyKey HasOverflowKey = DependencyProperty.RegisterReadOnly(
        nameof(HasOverflow), typeof(bool), typeof(UiBreadcrumb), new PropertyMetadata(false));
    public static readonly DependencyProperty HasOverflowProperty = HasOverflowKey.DependencyProperty;

    /// <summary>Runs with the chosen item as its parameter.</summary>
    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }
    /// <summary>True while some items are in the menu.</summary>
    public bool HasOverflow => (bool)GetValue(HasOverflowProperty);

    /// <summary>Raised when the user chooses an item. The breadcrumb does not change by itself: the app sets the new way.</summary>
    public event EventHandler<UiBreadcrumbEventArgs>? ItemClick;

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _more = GetTemplateChild("PART_More") as UiMenuButton;
        FillMenu();
    }

    protected override bool IsItemItsOwnContainerOverride(object item) => item is UiBreadcrumbItem;
    protected override DependencyObject GetContainerForItemOverride() => new UiBreadcrumbItem();

    protected override void OnItemsChanged(NotifyCollectionChangedEventArgs e)
    {
        base.OnItemsChanged(e);
        Update();
        FillMenu();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    internal void Choose(int index)
    {
        if (index < 0 || index >= Items.Count - 1) return;
        var item = Items[index];
        ItemClick?.Invoke(this, new(item, index));
        if (Command?.CanExecute(item) == true) Command.Execute(item);
    }

    /// <summary>The panel says how many of the first items it has no room for.</summary>
    internal void SetHidden(int count)
    {
        if (count == _hidden) return;
        _hidden = count;
        SetValue(HasOverflowKey, count > 0);
        Update();
        FillMenu();
    }

    private UiBreadcrumbItem? Container(int index) => ItemContainerGenerator.ContainerFromIndex(index) as UiBreadcrumbItem ?? Items[index] as UiBreadcrumbItem;

    private void Update()
    {
        for (var i = 0; i < Items.Count; i++) Container(i)?.Update(this, i == Items.Count - 1, i < _hidden);
    }

    private void FillMenu()
    {
        if (_more is null) return;
        var menu = new ContextMenu();
        for (var i = 0; i < Math.Min(_hidden, Items.Count - 1); i++)
        {
            var index = i;
            var line = new MenuItem();
            if (Container(i) is { Content: not UIElement } item)
                (line.Header, line.HeaderTemplate, line.HeaderTemplateSelector, line.HeaderStringFormat) = (item.Content, item.ContentTemplate, item.ContentTemplateSelector, item.ContentStringFormat);
            else line.Header = Container(i) is { } other ? AutomationProperties.GetName(other) : null; // an element cannot be in two places
            line.Click += (_, _) => Choose(index);
            menu.Items.Add(line);
        }
        _more.Menu = menu;
    }

    private sealed class Peer(UiBreadcrumb owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override string GetClassNameCore() => nameof(UiBreadcrumb);
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.List;
        protected override string GetNameCore() => base.GetNameCore() is { Length: > 0 } name ? name : UiTexts.Get("Breadcrumb");
    }
}

/// <summary>What the user chose in a <see cref="UiBreadcrumb"/>.</summary>
public sealed class UiBreadcrumbEventArgs(object item, int index) : EventArgs
{
    /// <summary>The object of ItemsSource, or the <see cref="UiBreadcrumbItem"/> without one.</summary>
    public object Item { get; } = item;
    public int Index { get; } = index;
}

/// <summary>Item of a <see cref="UiBreadcrumb"/>. The last one is where the user is, and cannot be chosen.</summary>
public class UiBreadcrumbItem : Button
{
    private UiBreadcrumb? _owner;

    static UiBreadcrumbItem() =>
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiBreadcrumbItem), new FrameworkPropertyMetadata(typeof(UiBreadcrumbItem)));

    private static readonly DependencyPropertyKey IsCurrentKey = DependencyProperty.RegisterReadOnly(
        nameof(IsCurrent), typeof(bool), typeof(UiBreadcrumbItem), new PropertyMetadata(false));
    public static readonly DependencyProperty IsCurrentProperty = IsCurrentKey.DependencyProperty;

    /// <summary>True for the last one.</summary>
    public bool IsCurrent => (bool)GetValue(IsCurrentProperty);

    internal void Update(UiBreadcrumb owner, bool current, bool hidden)
    {
        _owner = owner;
        SetValue(IsCurrentKey, current);
        SetCurrentValue(FocusableProperty, !current && !hidden);
    }

    protected override void OnClick()
    {
        if (IsCurrent) return;
        base.OnClick();
        if (_owner is { } owner) owner.Choose(owner.ItemContainerGenerator.IndexFromContainer(this));
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(UiBreadcrumbItem owner) : ButtonAutomationPeer(owner)
    {
        private bool IsCurrent => ((UiBreadcrumbItem)Owner).IsCurrent;

        protected override string GetClassNameCore() => nameof(UiBreadcrumbItem);
        protected override AutomationControlType GetAutomationControlTypeCore() => IsCurrent ? AutomationControlType.Text : AutomationControlType.Hyperlink;
        protected override string GetItemStatusCore() => IsCurrent ? UiTexts.Get("Current place") : base.GetItemStatusCore();
        public override object? GetPattern(PatternInterface pattern) => pattern == PatternInterface.Invoke && IsCurrent ? null : base.GetPattern(pattern);
    }
}

/// <summary>Puts the items next to each other. Without room for all, the last ones stay and the first go.</summary>
internal sealed class BreadcrumbPanel : Panel
{
    /// <summary>Room for the button of the menu, which has the same width in the template.</summary>
    internal const double MoreWidth = 34;

    protected override Size MeasureOverride(Size available)
    {
        double width = 0, height = 0;
        foreach (UIElement child in InternalChildren)
        {
            child.Measure(new(double.PositiveInfinity, available.Height));
            width += child.DesiredSize.Width;
            height = Math.Max(height, child.DesiredSize.Height);
        }
        // Even alone, the last one may be too long. Then it ends in dots.
        if (width > available.Width && InternalChildren.Count > 0)
            InternalChildren[^1].Measure(new(Math.Max(0, Math.Min(InternalChildren[^1].DesiredSize.Width, available.Width - (InternalChildren.Count > 1 ? MoreWidth : 0))), available.Height));
        return new(Math.Min(width, available.Width), height);
    }

    protected override Size ArrangeOverride(Size size)
    {
        var children = InternalChildren;
        var total = children.Cast<UIElement>().Sum(c => c.DesiredSize.Width);
        var first = 0;
        if (total > size.Width + 0.5)
            for (; first < children.Count - 1 && total + MoreWidth > size.Width + 0.5; first++) total -= children[first].DesiredSize.Width;
        var x = first > 0 ? MoreWidth : 0;
        for (var i = 0; i < children.Count; i++)
        {
            var width = i < first ? 0 : i == children.Count - 1 ? Math.Min(children[i].DesiredSize.Width, Math.Max(0, size.Width - x)) : children[i].DesiredSize.Width;
            children[i].Arrange(i < first ? new Rect() : new(x, 0, width, size.Height));
            x += width;
        }
        (ItemsControl.GetItemsOwner(this) as UiBreadcrumb)?.SetHidden(first);
        return size;
    }
}
