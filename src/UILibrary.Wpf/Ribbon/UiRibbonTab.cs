using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;

namespace UILibrary.Wpf.Ribbon;

/// <summary>Tab of a <see cref="UiRibbon"/>, with groups of controls.</summary>
[ContentProperty(nameof(Groups))]
public class UiRibbonTab : TabItem
{
    static UiRibbonTab()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiRibbonTab), new FrameworkPropertyMetadata(typeof(UiRibbonTab)));
        VisibilityProperty.OverrideMetadata(typeof(UiRibbonTab), new PropertyMetadata(Visibility.Visible, (d, _) =>
        {
            if (((UiRibbonTab)d).IsSelected) ((UiRibbonTab)d).Ribbon?.SelectVisibleTab();
        }));
    }

    public UiRibbonTab()
    {
        var panel = new RibbonGroupsPanel();
        Content = panel;
        Groups.CollectionChanged += (_, _) =>
        {
            panel.Children.Clear();
            foreach (var group in Groups) panel.Children.Add(group);
        };
    }

    public static readonly DependencyProperty IsContextualProperty = DependencyProperty.Register(
        nameof(IsContextual), typeof(bool), typeof(UiRibbonTab), new PropertyMetadata(false));

    /// <summary>The groups, from left to right.</summary>
    public ObservableCollection<UiRibbonGroup> Groups { get; } = [];
    /// <summary>Marks a tab that is there only for what is selected. Bind Visibility to show and hide it.</summary>
    public bool IsContextual { get => (bool)GetValue(IsContextualProperty); set => SetValue(IsContextualProperty, value); }

    private UiRibbon? Ribbon => ItemsControl.ItemsControlFromItemContainer(this) as UiRibbon;

    // A click leaves the keyboard focus in the work, unlike in other tabs.
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Ribbon?.OnTabClicked(this, e.ClickCount);
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.OriginalSource == this && e.Key is Key.Down or Key.Enter or Key.Space && Keyboard.Modifiers == ModifierKeys.None)
        {
            Ribbon?.EnterTab();
            e.Handled = true;
        }
        else base.OnKeyDown(e);
    }
}

/// <summary>Puts the groups next to each other, and makes them smaller from the right until they fit.</summary>
internal sealed class RibbonGroupsPanel : Panel
{
    private List<UiRibbonGroup> Shown => [.. InternalChildren.OfType<UiRibbonGroup>().Where(g => g.Visibility != Visibility.Collapsed)];

    protected override Size MeasureOverride(Size available)
    {
        var groups = Shown;
        // Once more when a group turned out to have another width than before, because its content changed.
        for (var round = 0; round < 3; round++)
        {
            var levels = Fit(groups, available.Width);
            var known = true;
            for (var i = 0; i < groups.Count; i++) known &= groups[i].MeasureAt(levels[i]);
            if (known) break;
        }
        return new Size(groups.Sum(g => g.DesiredSize.Width), groups.Select(g => g.DesiredSize.Height).DefaultIfEmpty().Max());
    }

    private static RibbonLevel[] Fit(List<UiRibbonGroup> groups, double width)
    {
        var levels = new RibbonLevel[groups.Count];
        var widths = groups.Select(g => g.WidthAt(RibbonLevel.Full)).ToArray();
        foreach (var level in new[] { RibbonLevel.Compact, RibbonLevel.Icons, RibbonLevel.Collapsed })
            for (var i = groups.Count - 1; i >= 0; i--)
            {
                if (widths.Sum() <= width + 0.01) return levels;
                var smaller = groups[i].WidthAt(level);
                if (smaller < widths[i] - 0.5) (levels[i], widths[i]) = (level, smaller);
            }
        return levels;
    }

    protected override Size ArrangeOverride(Size final)
    {
        var x = 0.0;
        foreach (var group in Shown)
        {
            group.Arrange(new Rect(x, 0, group.DesiredSize.Width, final.Height));
            x += group.DesiredSize.Width;
        }
        return final;
    }
}
