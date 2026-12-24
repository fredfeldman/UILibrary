using System.Windows;
using System.Windows.Controls;

namespace UILibrary.Wpf.Controls;

/// <summary>Sections under each other that fold in and out. One is open at a time, unless <see cref="AllowMultiple"/> is set.</summary>
public class UiAccordion : ItemsControl
{
    static UiAccordion()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiAccordion), new FrameworkPropertyMetadata(typeof(UiAccordion)));
        FocusableProperty.OverrideMetadata(typeof(UiAccordion), new FrameworkPropertyMetadata(false));
    }

    public UiAccordion() => AddHandler(Expander.ExpandedEvent, new RoutedEventHandler((_, e) =>
    {
        // Expanders inside a section raise this event too.
        if (e.OriginalSource is UiAccordionItem item && ItemsControlFromItemContainer(item) == this) CloseOthers(item);
    }));

    public static readonly DependencyProperty AllowMultipleProperty = DependencyProperty.Register(
        nameof(AllowMultiple), typeof(bool), typeof(UiAccordion), new PropertyMetadata(false, (d, _) =>
        {
            var accordion = (UiAccordion)d;
            if (accordion.Sections.FirstOrDefault(s => s.IsExpanded) is { } first) accordion.CloseOthers(first);
        }));
    public static readonly DependencyProperty HeaderTemplateProperty = DependencyProperty.Register(
        nameof(HeaderTemplate), typeof(DataTemplate), typeof(UiAccordion), new PropertyMetadata(null));

    /// <summary>Lets several sections be open.</summary>
    public bool AllowMultiple { get => (bool)GetValue(AllowMultipleProperty); set => SetValue(AllowMultipleProperty, value); }
    /// <summary>Header of the sections made from ItemsSource. ItemTemplate is their content.</summary>
    public DataTemplate? HeaderTemplate { get => (DataTemplate?)GetValue(HeaderTemplateProperty); set => SetValue(HeaderTemplateProperty, value); }

    protected override bool IsItemItsOwnContainerOverride(object item) => item is UiAccordionItem;
    protected override DependencyObject GetContainerForItemOverride() => new UiAccordionItem();

    protected override void PrepareContainerForItemOverride(DependencyObject element, object item)
    {
        base.PrepareContainerForItemOverride(element, item);
        var section = (UiAccordionItem)element;
        if (section != item && HeaderTemplate is not null) section.HeaderTemplate = HeaderTemplate;
        if (section.IsExpanded && !AllowMultiple && Sections.Any(s => s != section && s.IsExpanded))
            section.SetCurrentValue(Expander.IsExpandedProperty, false);
    }

    private IEnumerable<UiAccordionItem> Sections => Enumerable.Range(0, Items.Count).Select(ItemContainerGenerator.ContainerFromIndex).OfType<UiAccordionItem>();

    private void CloseOthers(UiAccordionItem open)
    {
        if (AllowMultiple) return;
        foreach (var section in Sections)
            if (section != open) section.SetCurrentValue(Expander.IsExpandedProperty, false);
    }
}

/// <summary>Section of a <see cref="UiAccordion"/>.</summary>
public class UiAccordionItem : Expander
{
    static UiAccordionItem() =>
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiAccordionItem), new FrameworkPropertyMetadata(typeof(UiAccordionItem)));
}
