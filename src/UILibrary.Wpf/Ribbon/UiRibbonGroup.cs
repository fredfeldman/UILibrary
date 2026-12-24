using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace UILibrary.Wpf.Ribbon;

/// <summary>How much room a group takes, from most to least.</summary>
internal enum RibbonLevel { Full, Compact, Icons, Collapsed }

/// <summary>
/// Controls of a <see cref="UiRibbonTab"/> with a name below them. Set <see cref="UiRibbon.SizeProperty"/> on each.
/// Where there is no room, the group becomes one button, with the icon in <see cref="Controls.UiIcon.GlyphProperty"/>, that opens it.
/// </summary>
[TemplatePart(Name = "PART_Body", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_Inline", Type = typeof(Decorator))]
[TemplatePart(Name = "PART_DropDown", Type = typeof(Decorator))]
[TemplatePart(Name = "PART_Button", Type = typeof(ToggleButton))]
public class UiRibbonGroup : HeaderedItemsControl
{
    /// <summary>Height of one row. A group has three.</summary>
    internal const double RowHeight = 26;

    private readonly double[] _widths = [double.NaN, double.NaN, double.NaN, double.NaN];
    private RibbonLevel _level;
    private FrameworkElement? _body;
    private Decorator? _inline, _dropDown;

    static UiRibbonGroup()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiRibbonGroup), new FrameworkPropertyMetadata(typeof(UiRibbonGroup)));
        FocusableProperty.OverrideMetadata(typeof(UiRibbonGroup), new FrameworkPropertyMetadata(false));
    }

    // Fields are as high as a row here.
    public UiRibbonGroup() => Resources["Ui.ControlHeight"] = RowHeight - 2;

    private static readonly DependencyPropertyKey IsCollapsedKey = DependencyProperty.RegisterReadOnly(
        nameof(IsCollapsed), typeof(bool), typeof(UiRibbonGroup), new PropertyMetadata(false));
    public static readonly DependencyProperty IsCollapsedProperty = IsCollapsedKey.DependencyProperty;
    public static readonly DependencyProperty IsDropDownOpenProperty = DependencyProperty.Register(
        nameof(IsDropDownOpen), typeof(bool), typeof(UiRibbonGroup), new PropertyMetadata(false, (d, e) =>
        {
            var group = (UiRibbonGroup)d;
            var ribbon = UiRibbon.Ancestors(group).OfType<UiRibbon>().FirstOrDefault();
            if ((bool)e.NewValue) ribbon?.OnGroupOpened(group);
            else ribbon?.OnGroupClosed(group);
        }, (d, value) => (bool)value && ((UiRibbonGroup)d).IsCollapsed));

    /// <summary>Whether the group is one button now.</summary>
    public bool IsCollapsed => (bool)GetValue(IsCollapsedProperty);
    /// <summary>Whether the button of a collapsed group shows its controls.</summary>
    public bool IsDropDownOpen { get => (bool)GetValue(IsDropDownOpenProperty); set => SetValue(IsDropDownOpenProperty, value); }

    internal RibbonLevel Level => _level;
    internal ToggleButton? Button => GetTemplateChild("PART_Button") as ToggleButton;
    internal void FocusButton() => Button?.Focus();

    internal static UiRibbonGroup? Of(DependencyObject item) => ItemsControlFromItemContainer(item) as UiRibbonGroup;

    protected override bool IsItemItsOwnContainerOverride(object item) => item is UIElement;

    protected override void PrepareContainerForItemOverride(DependencyObject element, object item)
    {
        base.PrepareContainerForItemOverride(element, item);
        UiRibbon.Prepare(element, SizeOf(element));
    }

    protected override void OnItemsChanged(System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        base.OnItemsChanged(e);
        Forget();
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _body = GetTemplateChild("PART_Body") as FrameworkElement;
        _inline = GetTemplateChild("PART_Inline") as Decorator;
        _dropDown = GetTemplateChild("PART_DropDown") as Decorator;
        if (Button is { } button)
        {
            UiRibbon.Prepare(button, RibbonSize.Large);
            Controls.UiMenuButton.SetArrow(button, Controls.MenuArrow.Menu);
        }
        PlaceBody();
    }

    private RibbonSize SizeOf(DependencyObject item) => (_level, UiRibbon.GetSize(item)) switch
    {
        (RibbonLevel.Compact, RibbonSize.Large) => RibbonSize.Small,
        (RibbonLevel.Icons, _) => RibbonSize.Icon,
        (_, var size) => size,
    };

    /// <summary>Applies a changed size.</summary>
    internal void Refresh()
    {
        ApplyLevel();
        Forget();
    }

    private void Forget()
    {
        Array.Fill(_widths, double.NaN);
        (VisualTreeHelper.GetParent(this) as UIElement)?.InvalidateMeasure();
    }

    internal double WidthAt(RibbonLevel level)
    {
        if (double.IsNaN(_widths[(int)level])) MeasureAt(level);
        return _widths[(int)level];
    }

    /// <summary>Takes a level and measures. False when the width was known and is another now.</summary>
    internal bool MeasureAt(RibbonLevel level)
    {
        if (_level != level)
        {
            _level = level;
            ApplyLevel();
        }
        Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var known = _widths[(int)level];
        if (!double.IsNaN(known) && Math.Abs(known - DesiredSize.Width) > 0.5) Array.Fill(_widths, double.NaN);
        else known = double.NaN;
        _widths[(int)level] = DesiredSize.Width;
        return double.IsNaN(known);
    }

    private void ApplyLevel()
    {
        SetValue(IsCollapsedKey, _level == RibbonLevel.Collapsed);
        CoerceValue(IsDropDownOpenProperty);
        PlaceBody();
        for (var i = 0; i < Items.Count; i++)
            if (ItemContainerGenerator.ContainerFromIndex(i) is { } item) UiRibbon.Prepare(item, SizeOf(item));
        // This runs while the panel measures, where only what is marked itself is measured again.
        Invalidate(this);

        static void Invalidate(DependencyObject element)
        {
            (element as UIElement)?.InvalidateMeasure();
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++) Invalidate(VisualTreeHelper.GetChild(element, i));
        }
    }

    // The same content is in the ribbon or in the popup of the button.
    private void PlaceBody()
    {
        if (_body is null || (IsCollapsed ? _dropDown : _inline) is not { } host || host.Child == _body) return;
        foreach (var other in new[] { _inline, _dropDown })
            if (other?.Child == _body) other.Child = null;
        host.Child = _body;
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(UiRibbonGroup owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;
        protected override string GetClassNameCore() => nameof(UiRibbonGroup);
        protected override string GetNameCore() => base.GetNameCore() is { Length: > 0 } name ? name : ((UiRibbonGroup)Owner).Header?.ToString() ?? "";
    }
}

/// <summary>Puts large controls next to each other, and up to three rows of small ones in a column.</summary>
internal sealed class RibbonItemsPanel : Panel
{
    private const int Rows = 3;

    protected override Size MeasureOverride(Size available)
    {
        foreach (UIElement child in InternalChildren) child.Measure(new Size(double.PositiveInfinity, Rows * UiRibbonGroup.RowHeight));
        var width = Place(null);
        return new Size(width, Rows * UiRibbonGroup.RowHeight);
    }

    protected override Size ArrangeOverride(Size final)
    {
        Place((child, place) => child.Arrange(place));
        return final;
    }

    private double Place(Action<UIElement, Rect>? arrange)
    {
        double x = 0;
        var row = 0;
        var column = new List<(UIElement Child, int Row, int Rows)>();
        foreach (UIElement child in InternalChildren)
        {
            if (child.Visibility == Visibility.Collapsed) continue;
            // A field with its label above it is higher than a row, and takes as many as it needs.
            var rows = child is Separator || UiRibbon.GetShownSize(child) == RibbonSize.Large ? Rows
                : Math.Clamp((int)Math.Ceiling((child.DesiredSize.Height - 0.5) / UiRibbonGroup.RowHeight), 1, Rows);
            if (row + rows > Rows) End();
            column.Add((child, row, rows));
            row += rows;
        }
        End();
        return x;

        void End()
        {
            var width = column.Select(c => c.Child.DesiredSize.Width).DefaultIfEmpty().Max();
            foreach (var (child, top, rows) in column) arrange?.Invoke(child, Placed(child, new Rect(x, top * UiRibbonGroup.RowHeight, width, rows * UiRibbonGroup.RowHeight)));
            x += width;
            row = 0;
            column.Clear();
        }

        // Buttons and lines fill their rows. Fields keep their height.
        static Rect Placed(UIElement child, Rect place)
        {
            if (child is ButtonBase or Separator || child.DesiredSize.Height >= place.Height) return place;
            return new Rect(place.X, place.Y + (place.Height - child.DesiredSize.Height) / 2, place.Width, child.DesiredSize.Height);
        }
    }
}
