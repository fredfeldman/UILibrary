using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace UILibrary.Wpf.Controls;

/// <summary>
/// The pages of an app, with a list of them on the left. The list can be narrowed to its icons. It is a TabControl, so the
/// selection, the pages and the keys work as they do there.
/// </summary>
public class UiNavigationPane : TabControl
{
    static UiNavigationPane()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiNavigationPane), new FrameworkPropertyMetadata(typeof(UiNavigationPane)));
        // Tells the arrow keys and screen readers that the items are under each other.
        TabStripPlacementProperty.OverrideMetadata(typeof(UiNavigationPane), new FrameworkPropertyMetadata(Dock.Left));
    }

    public static readonly DependencyProperty IsOpenProperty = DependencyProperty.Register(
        nameof(IsOpen), typeof(bool), typeof(UiNavigationPane), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiNavigationPane)d).TellItems()));
    public static readonly DependencyProperty OpenWidthProperty = DependencyProperty.Register(
        nameof(OpenWidth), typeof(double), typeof(UiNavigationPane), new PropertyMetadata(220.0));
    public static readonly DependencyProperty ShowToggleProperty = DependencyProperty.Register(
        nameof(ShowToggle), typeof(bool), typeof(UiNavigationPane), new PropertyMetadata(true));
    public static readonly DependencyProperty ShowContentProperty = DependencyProperty.Register(
        nameof(ShowContent), typeof(bool), typeof(UiNavigationPane), new PropertyMetadata(true));
    public static readonly DependencyProperty PaneHeaderProperty = DependencyProperty.Register(
        nameof(PaneHeader), typeof(object), typeof(UiNavigationPane), new PropertyMetadata(null, OnPartChanged));
    public static readonly DependencyProperty PaneFooterProperty = DependencyProperty.Register(
        nameof(PaneFooter), typeof(object), typeof(UiNavigationPane), new PropertyMetadata(null, OnPartChanged));

    /// <summary>False shows only the icons, with the names as tooltips.</summary>
    public bool IsOpen { get => (bool)GetValue(IsOpenProperty); set => SetValue(IsOpenProperty, value); }
    /// <summary>Width of the list while it is open.</summary>
    public double OpenWidth { get => (double)GetValue(OpenWidthProperty); set => SetValue(OpenWidthProperty, value); }
    /// <summary>Has the button that narrows the list.</summary>
    public bool ShowToggle { get => (bool)GetValue(ShowToggleProperty); set => SetValue(ShowToggleProperty, value); }
    /// <summary>False leaves out the page. The app then shows its own for the SelectedItem.</summary>
    public bool ShowContent { get => (bool)GetValue(ShowContentProperty); set => SetValue(ShowContentProperty, value); }
    /// <summary>Beside the button at the top, such as the name of the app. Hidden while the list is narrow.</summary>
    public object? PaneHeader { get => GetValue(PaneHeaderProperty); set => SetValue(PaneHeaderProperty, value); }
    /// <summary>At the bottom of the list, such as the user or a button for the settings. It has 52 units of width while the list is narrow.</summary>
    public object? PaneFooter { get => GetValue(PaneFooterProperty); set => SetValue(PaneFooterProperty, value); }

    protected override bool IsItemItsOwnContainerOverride(object item) => item is UiNavigationItem;
    protected override DependencyObject GetContainerForItemOverride() => new UiNavigationItem();

    protected override void PrepareContainerForItemOverride(DependencyObject element, object item)
    {
        base.PrepareContainerForItemOverride(element, item);
        ((UiNavigationItem)element).SetNarrow(!IsOpen);
    }

    private void TellItems()
    {
        for (var i = 0; i < Items.Count; i++) (ItemContainerGenerator.ContainerFromIndex(i) as UiNavigationItem)?.SetNarrow(!IsOpen);
    }

    // For the data context and the resources
    private static void OnPartChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is not null) ((UiNavigationPane)d).RemoveLogicalChild(e.OldValue);
        if (e.NewValue is not null) ((UiNavigationPane)d).AddLogicalChild(e.NewValue);
    }

    protected override System.Collections.IEnumerator LogicalChildren
    {
        get
        {
            var own = base.LogicalChildren;
            while (own?.MoveNext() == true) yield return own.Current;
            if (PaneHeader is not null) yield return PaneHeader;
            if (PaneFooter is not null) yield return PaneFooter;
        }
    }
}

/// <summary>Page of a <see cref="UiNavigationPane"/>. The header is its name, and the content the page.</summary>
public class UiNavigationItem : TabItem
{
    static UiNavigationItem() =>
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiNavigationItem), new FrameworkPropertyMetadata(typeof(UiNavigationItem)));

    public static readonly DependencyProperty IconProperty = UiIcon.GlyphProperty.AddOwner(typeof(UiNavigationItem));
    public static readonly DependencyProperty BadgeProperty = DependencyProperty.Register(
        nameof(Badge), typeof(string), typeof(UiNavigationItem), new PropertyMetadata(null, (d, e) =>
        {
            d.SetValue(HasBadgeKey, !string.IsNullOrEmpty((string?)e.NewValue));
            d.SetCurrentValue(AutomationProperties.ItemStatusProperty, e.NewValue ?? ""); // for screen readers
        }));
    public static readonly DependencyProperty SectionProperty = DependencyProperty.Register(
        nameof(Section), typeof(string), typeof(UiNavigationItem), new PropertyMetadata(null, (d, e) => d.SetValue(HasSectionKey, !string.IsNullOrEmpty((string?)e.NewValue))));
    private static readonly DependencyPropertyKey HasBadgeKey = DependencyProperty.RegisterReadOnly(
        nameof(HasBadge), typeof(bool), typeof(UiNavigationItem), new PropertyMetadata(false));
    public static readonly DependencyProperty HasBadgeProperty = HasBadgeKey.DependencyProperty;
    private static readonly DependencyPropertyKey HasSectionKey = DependencyProperty.RegisterReadOnly(
        nameof(HasSection), typeof(bool), typeof(UiNavigationItem), new PropertyMetadata(false));
    public static readonly DependencyProperty HasSectionProperty = HasSectionKey.DependencyProperty;

    private static readonly DependencyPropertyKey IsNarrowKey = DependencyProperty.RegisterReadOnly(
        nameof(IsNarrow), typeof(bool), typeof(UiNavigationItem), new PropertyMetadata(false));
    public static readonly DependencyProperty IsNarrowProperty = IsNarrowKey.DependencyProperty;

    /// <summary>From <see cref="Glyphs"/>. An item without one is empty while the list is narrow.</summary>
    public string? Icon { get => (string?)GetValue(IconProperty); set => SetValue(IconProperty, value); }
    /// <summary>Short text at the end, such as a number of findings. A dot while the list is narrow.</summary>
    public string? Badge { get => (string?)GetValue(BadgeProperty); set => SetValue(BadgeProperty, value); }
    /// <summary>Heading above this item, for it and those after it.</summary>
    public string? Section { get => (string?)GetValue(SectionProperty); set => SetValue(SectionProperty, value); }
    public bool HasBadge => (bool)GetValue(HasBadgeProperty);
    /// <summary>True while the pane shows only the icons.</summary>
    public bool IsNarrow => (bool)GetValue(IsNarrowProperty);
    public bool HasSection => (bool)GetValue(HasSectionProperty);

    internal void SetNarrow(bool narrow) => SetValue(IsNarrowKey, narrow);
}
