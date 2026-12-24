using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace UILibrary.Wpf.Controls;

/// <summary>
/// Shows the rows of a list as cards, each with a title and some <see cref="Fields"/>. It is a ListBox, so the selection works as it
/// does there. Only the cards in view exist, so a long list is no problem.
/// </summary>
public class UiCardList : ListBox
{
    private DataTemplate? _template;

    static UiCardList() => DefaultStyleKeyProperty.OverrideMetadata(typeof(UiCardList), new FrameworkPropertyMetadata(typeof(UiCardList)));

    public UiCardList() => Fields.CollectionChanged += (_, _) => Renew();

    public static readonly DependencyProperty TitlePathProperty = Path(nameof(TitlePath));
    public static readonly DependencyProperty SubtitlePathProperty = Path(nameof(SubtitlePath));
    public static readonly DependencyProperty CardWidthProperty = DependencyProperty.Register(
        nameof(CardWidth), typeof(double), typeof(UiCardList), new PropertyMetadata(240.0, (d, _) => ((UiCardList)d).Measure()), v => (double)v is > 0 and < double.PositiveInfinity);
    public static readonly DependencyProperty CardHeightProperty = DependencyProperty.Register(
        nameof(CardHeight), typeof(double), typeof(UiCardList), new PropertyMetadata(double.NaN, (d, _) => ((UiCardList)d).Measure()), v => double.IsNaN((double)v) || (double)v is > 0 and < double.PositiveInfinity);
    public static readonly DependencyProperty GapProperty = DependencyProperty.Register(
        nameof(Gap), typeof(double), typeof(UiCardList), new PropertyMetadata(12.0, (d, _) => ((UiCardList)d).Measure()), v => (double)v is >= 0 and < double.PositiveInfinity);

    private static DependencyProperty Path(string name) => DependencyProperty.Register(name, typeof(string), typeof(UiCardList), new PropertyMetadata(null, (d, _) => ((UiCardList)d).Renew()));

    /// <summary>Property of the rows for the title.</summary>
    public string? TitlePath { get => (string?)GetValue(TitlePathProperty); set => SetValue(TitlePathProperty, value); }
    /// <summary>Property for the smaller text under the title.</summary>
    public string? SubtitlePath { get => (string?)GetValue(SubtitlePathProperty); set => SetValue(SubtitlePathProperty, value); }
    /// <summary>Least width of a card. The cards grow to fill the width.</summary>
    public double CardWidth { get => (double)GetValue(CardWidthProperty); set => SetValue(CardWidthProperty, value); }
    /// <summary>Height of a card. By default that of the tallest one seen so far.</summary>
    public double CardHeight { get => (double)GetValue(CardHeightProperty); set => SetValue(CardHeightProperty, value); }
    public double Gap { get => (double)GetValue(GapProperty); set => SetValue(GapProperty, value); }
    /// <summary>The lines of a card. With an ItemTemplate, that is the whole card and these do nothing.</summary>
    public ObservableCollection<UiCardField> Fields { get; } = [];

    protected override bool IsItemItsOwnContainerOverride(object item) => item is UiCardListItem;
    protected override DependencyObject GetContainerForItemOverride() => new UiCardListItem();

    protected override void PrepareContainerForItemOverride(DependencyObject element, object item)
    {
        base.PrepareContainerForItemOverride(element, item);
        if (element != item && ItemTemplate is null && ItemTemplateSelector is null && string.IsNullOrEmpty(DisplayMemberPath) && (Fields.Count > 0 || TitlePath is not null))
            ((UiCardListItem)element).ContentTemplate = _template ??= Build();
        if (element != item && TitlePath is not null) // for screen readers, which would read the name of the type
            BindingOperations.SetBinding(element, AutomationProperties.NameProperty, new Binding(TitlePath) { Source = item, Mode = BindingMode.OneWay });
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.None && Panel is { } panel && Items.Count > 0)
        {
            var now = ItemContainerGenerator.IndexFromContainer(Keyboard.FocusedElement as DependencyObject ?? this);
            if (now < 0) now = SelectedIndex;
            var to = Target(e.Key, now, Items.Count, panel.Columns, panel.RowsInView);
            if (to is { } index)
            {
                GoTo(index);
                e.Handled = true;
                return;
            }
        }
        base.OnKeyDown(e);
    }

    /// <summary>Where a key leads, or null when it does not lead anywhere.</summary>
    internal static int? Target(Key key, int now, int count, int columns, int rows)
    {
        if (now < 0 && key is Key.Left or Key.Right or Key.Up or Key.Down or Key.PageUp or Key.PageDown) return 0;
        return key switch
        {
            Key.Left => Math.Max(0, now - 1),
            Key.Right => Math.Min(count - 1, now + 1),
            Key.Up => now - columns >= 0 ? now - columns : now,
            // From above the end of a last row that is not full, to its last card
            Key.Down => now + columns < count ? now + columns : now / columns < (count - 1) / columns ? count - 1 : now,
            Key.PageUp => Math.Max(now % columns, now - columns * rows),
            Key.PageDown => Math.Min(count - 1, now + columns * rows),
            Key.Home => 0,
            Key.End => count - 1,
            _ => null,
        };
    }

    /// <summary>Selects a card, brings it into view and gives it the focus.</summary>
    internal void GoTo(int index)
    {
        if (SelectionMode != SelectionMode.Multiple) SelectedIndex = index;
        Panel?.Show(index);
        UpdateLayout();
        IsGoing = true;
        try { (ItemContainerGenerator.ContainerFromIndex(index) as UIElement)?.Focus(); }
        finally { IsGoing = false; }
    }

    internal bool IsGoing { get; private set; }

    private CardPanel? Panel => _panel ??= Find(this);
    private CardPanel? _panel;

    private static CardPanel? Find(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if ((child as CardPanel ?? Find(child)) is { } found) return found;
        }
        return null;
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _panel = null;
    }

    private void Measure() => Panel?.Forget();

    private void Renew()
    {
        _template = null;
        Panel?.Forget();
        if (Items.Count > 0) Items.Refresh();
    }

    private DataTemplate Build()
    {
        static FrameworkElementFactory Text(string? path, string? format, string brush)
        {
            var text = new FrameworkElementFactory(typeof(TextBlock));
            text.SetBinding(TextBlock.TextProperty, new Binding(path) { Mode = BindingMode.OneWay, StringFormat = format, ConverterCulture = CultureInfo.CurrentCulture });
            text.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            text.SetResourceReference(TextBlock.ForegroundProperty, brush);
            return text;
        }

        var card = new FrameworkElementFactory(typeof(StackPanel));
        if (TitlePath is not null)
        {
            var title = Text(TitlePath, null, "Ui.Brush.Text");
            title.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            card.AppendChild(title);
        }
        if (SubtitlePath is not null)
        {
            var subtitle = Text(SubtitlePath, null, "Ui.Brush.TextSecondary");
            subtitle.SetResourceReference(TextBlock.FontSizeProperty, "Ui.FontSize.Small");
            subtitle.SetValue(MarginProperty, new Thickness(0, 2, 0, 0));
            card.AppendChild(subtitle);
        }
        foreach (var field in Fields)
        {
            var line = new FrameworkElementFactory(typeof(DockPanel));
            line.SetValue(MarginProperty, new Thickness(0, card.FirstChild is null ? 0 : field == Fields[0] ? 12 : 6, 0, 0));
            var name = new FrameworkElementFactory(typeof(TextBlock));
            name.SetValue(TextBlock.TextProperty, field.Header ?? field.Path);
            name.SetValue(MarginProperty, new Thickness(0, 0, 12, 0));
            name.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            name.SetResourceReference(TextBlock.ForegroundProperty, "Ui.Brush.TextMuted");
            line.AppendChild(name);
            FrameworkElementFactory value;
            if (field.Template is { } template)
            {
                value = new(typeof(ContentPresenter));
                value.SetBinding(ContentPresenter.ContentProperty, new Binding(field.Path) { Mode = BindingMode.OneWay });
                value.SetValue(ContentPresenter.ContentTemplateProperty, template);
            }
            else value = Text(field.Path, field.Format, "Ui.Brush.Text");
            value.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Right);
            line.AppendChild(value);
            card.AppendChild(line);
        }
        var built = new DataTemplate { VisualTree = card };
        built.Seal();
        return built;
    }
}

/// <summary>Card of a <see cref="UiCardList"/>.</summary>
public class UiCardListItem : ListBoxItem
{
    static UiCardListItem() => DefaultStyleKeyProperty.OverrideMetadata(typeof(UiCardListItem), new FrameworkPropertyMetadata(typeof(UiCardListItem)));

    // The scrolling for the focus comes later, and would undo that of the next key.
    public UiCardListItem() => RequestBringIntoView += (_, e) => e.Handled |= ItemsControl.ItemsControlFromItemContainer(this) is UiCardList { IsGoing: true };
}

/// <summary>Line of the cards of a <see cref="UiCardList"/>: a name and a value.</summary>
public class UiCardField
{
    /// <summary>The name. Without it, that of the property.</summary>
    public string? Header { get; set; }
    /// <summary>Property of the row.</summary>
    public string? Path { get; set; }
    /// <summary>A .NET format such as "N2" or "{0:N2} mm".</summary>
    public string? Format { get; set; }
    /// <summary>Shows the value in another way, such as in a badge. Its data context is the value.</summary>
    public DataTemplate? Template { get; set; }
}

/// <summary>Cards of one size in columns that fill the width. Makes only those in view.</summary>
internal sealed class CardPanel : VirtualizingPanel, IScrollInfo
{
    private const double Line = 48;

    private double _tallest;
    private Size _extent, _viewport;
    private double _offset;

    public int Columns { get; private set; } = 1;
    public int RowsInView => Math.Max(1, (int)(_viewport.Height / RowHeight));
    private UiCardList? List => ItemsControl.GetItemsOwner(this) as UiCardList;
    private double Gap => List?.Gap ?? 0;
    private double Each { get; set; }
    private double High => List is { } list && !double.IsNaN(list.CardHeight) ? list.CardHeight : _tallest;
    private double RowHeight => Math.Max(1, High + Gap);

    /// <summary>The cards have another look now, so their height is not known any more.</summary>
    public void Forget()
    {
        _tallest = 0;
        InvalidateMeasure();
        ScrollOwner?.InvalidateMeasure(); // all may fit now, but only without the scroll bar
    }

    public void Show(int index)
    {
        var top = index / Columns * RowHeight;
        if (top < _offset) SetVerticalOffset(top);
        else if (top + High > _offset + _viewport.Height) SetVerticalOffset(top + High - _viewport.Height);
    }

    protected override void BringIndexIntoView(int index)
    {
        Show(index);
        UpdateLayout();
    }

    protected override Size MeasureOverride(Size available)
    {
        var children = InternalChildren; // this also makes the generator
        if (List is not { } list) return new();
        var count = list.Items.Count;
        var width = double.IsInfinity(available.Width) ? 3 * (list.CardWidth + Gap) - Gap : available.Width;
        Columns = Math.Max(1, (int)((width + Gap) / (list.CardWidth + Gap)));
        Each = Math.Max(0, (width - Gap * (Columns - 1)) / Columns);
        var rows = (count + Columns - 1) / Columns;

        var scroll = (_extent, _viewport, _offset);
        // The height comes from the cards themselves. When one is taller than those before, fewer fit.
        for (var pass = 0; pass < 4; pass++)
        {
            if (High == 0 && count > 0) _tallest = Math.Max(1, Realize(children, 0, 0)); // one card to begin with
            var before = High;
            _extent = new(width, Math.Max(0, rows * RowHeight - Gap));
            _viewport = new(width, double.IsInfinity(available.Height) ? _extent.Height : available.Height);
            _offset = Math.Clamp(_offset, 0, Math.Max(0, _extent.Height - _viewport.Height));
            var first = Math.Max(0, (int)(_offset / RowHeight)) * Columns;
            var last = Math.Min(count, ((int)((_offset + _viewport.Height) / RowHeight) + 1) * Columns) - 1;
            _tallest = Math.Max(_tallest, Realize(children, first, last));
            if (High == before) break;
        }
        if (scroll != (_extent, _viewport, _offset)) ScrollOwner?.InvalidateScrollInfo(); // each time would never come to an end
        return new(width, double.IsInfinity(available.Height) ? _extent.Height : Math.Min(available.Height, _extent.Height));
    }

    protected override Size ArrangeOverride(Size size)
    {
        var generator = ItemContainerGenerator;
        for (var i = 0; i < InternalChildren.Count; i++)
        {
            var index = generator.IndexFromGeneratorPosition(new(i, 0));
            InternalChildren[i].Arrange(new(index % Columns * (Each + Gap), index / Columns * RowHeight - _offset, Each, High));
        }
        return size;
    }

    protected override void OnItemsChanged(object sender, ItemsChangedEventArgs args)
    {
        base.OnItemsChanged(sender, args);
        if (args.Action is NotifyCollectionChangedAction.Remove or NotifyCollectionChangedAction.Replace or NotifyCollectionChangedAction.Move && args.ItemUICount > 0)
            RemoveInternalChildRange(args.Action == NotifyCollectionChangedAction.Move ? args.OldPosition.Index : args.Position.Index, args.ItemUICount);
        InvalidateMeasure();
        ScrollOwner?.InvalidateMeasure();
    }

    /// <summary>Makes the cards from first to last and removes the others. Gives the height of the tallest.</summary>
    private double Realize(UIElementCollection children, int first, int last)
    {
        var generator = ItemContainerGenerator;
        for (var i = children.Count - 1; i >= 0; i--)
        {
            var position = new GeneratorPosition(i, 0);
            var index = generator.IndexFromGeneratorPosition(position);
            // The card with the focus stays, or the keyboard would be lost while scrolling.
            if (index >= first && index <= last || children[i].IsKeyboardFocusWithin) continue;
            generator.Remove(position, 1);
            RemoveInternalChildRange(i, 1);
        }
        double tallest = 0;
        if (last >= first)
        {
            var start = generator.GeneratorPositionFromIndex(first);
            var at = start.Offset == 0 ? start.Index : start.Index + 1;
            using (generator.StartAt(start, GeneratorDirection.Forward, true))
                for (var i = first; i <= last; i++, at++)
                {
                    if (generator.GenerateNext(out var isNew) is not UIElement card) break;
                    if (!isNew) continue;
                    if (at >= children.Count) AddInternalChild(card);
                    else InsertInternalChild(at, card);
                    generator.PrepareItemContainer(card);
                }
        }
        var room = new Size(Each, List is { } list && !double.IsNaN(list.CardHeight) ? list.CardHeight : double.PositiveInfinity);
        foreach (UIElement card in children)
        {
            card.Measure(room);
            tallest = Math.Max(tallest, card.DesiredSize.Height);
        }
        return tallest;
    }

    // Scrolling, in units and not in rows

    public ScrollViewer? ScrollOwner { get; set; }
    public bool CanHorizontallyScroll { get; set; }
    public bool CanVerticallyScroll { get; set; }
    public double ExtentWidth => _extent.Width;
    public double ExtentHeight => _extent.Height;
    public double ViewportWidth => _viewport.Width;
    public double ViewportHeight => _viewport.Height;
    public double HorizontalOffset => 0;
    public double VerticalOffset => _offset;

    public void LineUp() => SetVerticalOffset(_offset - Line);
    public void LineDown() => SetVerticalOffset(_offset + Line);
    public void MouseWheelUp() => SetVerticalOffset(_offset - 2 * Line);
    public void MouseWheelDown() => SetVerticalOffset(_offset + 2 * Line);
    public void PageUp() => SetVerticalOffset(_offset - _viewport.Height);
    public void PageDown() => SetVerticalOffset(_offset + _viewport.Height);
    public void LineLeft() { }
    public void LineRight() { }
    public void MouseWheelLeft() { }
    public void MouseWheelRight() { }
    public void PageLeft() { }
    public void PageRight() { }
    public void SetHorizontalOffset(double offset) { }

    public void SetVerticalOffset(double offset)
    {
        offset = Math.Clamp(offset, 0, Math.Max(0, _extent.Height - _viewport.Height));
        if (offset == _offset) return;
        _offset = offset;
        InvalidateMeasure();
        ScrollOwner?.InvalidateScrollInfo();
    }

    public Rect MakeVisible(Visual visual, Rect rectangle)
    {
        DependencyObject? element = visual;
        while (element is not null && VisualTreeHelper.GetParent(element) != this) element = VisualTreeHelper.GetParent(element);
        if (element is UIElement card && InternalChildren.IndexOf(card) is >= 0 and var at) Show(ItemContainerGenerator.IndexFromGeneratorPosition(new(at, 0)));
        return rectangle;
    }
}
