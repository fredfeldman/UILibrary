using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace UILibrary.Wpf.Ribbon;

/// <summary>Letters over the tabs and controls of a ribbon after Alt or F10, which choose them.</summary>
internal sealed class RibbonKeyTips(UiRibbon ribbon)
{
    private enum Step { Off, Tabs, Controls }

    // No keyboard has this key, so nobody else registers it.
    private const string InvokeKey = "\uE0F0";

    private readonly List<(string Keys, FrameworkElement Target, TipAdorner? Tip)> _tips = [];
    private Window? _window;
    private Step _step;
    private string _typed = "";
    private bool _altAlone;

    public bool IsOn => _step != Step.Off;
    /// <summary>The keys on show, and what they choose.</summary>
    public IEnumerable<(string Keys, FrameworkElement Target)> Shown => _tips.Where(t => t.Keys.StartsWith(_typed, StringComparison.Ordinal)).Select(t => (t.Keys, t.Target));

    public void Attach(Window? window)
    {
        End();
        if (_window is not null)
        {
            _window.PreviewKeyDown -= OnKeyDown;
            _window.PreviewKeyUp -= OnKeyUp;
        }
        _window = window;
        if (window is null) return;
        window.PreviewKeyDown += OnKeyDown;
        window.PreviewKeyUp += OnKeyUp;
    }

    public void End()
    {
        _altAlone = false;
        _step = Step.Off;
        Clear();
    }

    private void Clear()
    {
        foreach (var (_, _, tip) in _tips) tip?.Remove();
        _tips.Clear();
        _typed = "";
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftAlt or Key.RightAlt)
        {
            // With Ctrl it is AltGr, which types.
            if (!e.IsRepeat) _altAlone = (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift | ModifierKeys.Windows)) == 0;
            return;
        }
        _altAlone = false;
        if (key == Key.F10 && Keyboard.Modifiers == ModifierKeys.None) e.Handled = Toggle();
        else if (IsOn && (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Windows)) == 0) e.Handled = Press(key);
        else End();
    }

    private void OnKeyUp(object sender, KeyEventArgs e)
    {
        if ((e.Key == Key.System ? e.SystemKey : e.Key) is not (Key.LeftAlt or Key.RightAlt) || !_altAlone) return;
        _altAlone = false;
        // Handled, or Windows opens the menu of the window.
        e.Handled = Toggle();
    }

    /// <summary>Shows the letters of the tabs, or hides all. False when the ribbon cannot be used now.</summary>
    public bool Toggle()
    {
        if (IsOn) End();
        else if (ribbon.IsVisible && ribbon.IsEnabled) ShowTabs();
        else return false;
        return true;
    }

    /// <summary>Takes a key while letters show. False when the key is for others.</summary>
    public bool Press(Key key)
    {
        if (key == Key.Escape)
        {
            if (_step == Step.Controls) ShowTabs();
            else End();
            return true;
        }
        if (key is Key.Left or Key.Right or Key.Up or Key.Down)
        {
            End();
            ribbon.SelectedTab?.Focus();
            return true;
        }
        var letter = key switch
        {
            >= Key.A and <= Key.Z => (char)('A' + (key - Key.A)),
            >= Key.D0 and <= Key.D9 => (char)('0' + (key - Key.D0)),
            >= Key.NumPad0 and <= Key.NumPad9 => (char)('0' + (key - Key.NumPad0)),
            _ => '\0',
        };
        if (letter == '\0')
        {
            End();
            return false;
        }
        var typed = _typed + letter;
        if (!_tips.Any(t => t.Keys.StartsWith(typed, StringComparison.Ordinal))) return true;
        _typed = typed;
        if (_tips.FirstOrDefault(t => t.Keys == typed).Target is { } target) Choose(target);
        else foreach (var (keys, _, tip) in _tips) tip?.Show(keys.StartsWith(typed, StringComparison.Ordinal));
        return true;
    }

    private void Choose(FrameworkElement target)
    {
        if (target is UiRibbonTab tab)
        {
            tab.SetCurrentValue(TabItem.IsSelectedProperty, true);
            if (ribbon.IsMinimized) ribbon.SetCurrentValue(UiRibbon.IsDropDownOpenProperty, true);
            ShowControls(() => ribbon.SelectedTab is { } selected ? ControlsOf(selected) : []);
        }
        else if (target is UiRibbonGroup group)
        {
            group.SetCurrentValue(UiRibbonGroup.IsDropDownOpenProperty, true);
            ShowControls(() => ControlsOf(group));
        }
        else
        {
            End();
            Invoke(target);
        }
    }

    /// <summary>Does what the access key of the control would do: a button clicks, and a field takes the focus.</summary>
    private static void Invoke(FrameworkElement target)
    {
        if (PresentationSource.FromVisual(target) is not { } source) return;
        AccessKeyManager.Register(InvokeKey, target);
        try { AccessKeyManager.ProcessKey(source, InvokeKey, isMultiple: false); }
        finally { AccessKeyManager.Unregister(InvokeKey, target); }
    }

    private void ShowTabs()
    {
        _step = Step.Tabs;
        Show([.. ribbon.QuickAccess.OfType<FrameworkElement>().SelectMany(Reachable), .. ribbon.Tabs]);
    }

    private void ShowControls(Func<IEnumerable<FrameworkElement>> controls)
    {
        _step = Step.Controls;
        Clear();
        // After layout, because a popup or another tab has just opened.
        ribbon.Dispatcher.BeginInvoke(DispatcherPriority.Input, () => { if (_step == Step.Controls) Show([.. controls()]); });
    }

    private static IEnumerable<FrameworkElement> ControlsOf(UiRibbonTab tab) =>
        tab.Groups.Where(g => g.Visibility == Visibility.Visible).SelectMany(g => g.IsCollapsed ? [g] : ControlsOf(g));

    private static IEnumerable<FrameworkElement> ControlsOf(UiRibbonGroup group) =>
        Enumerable.Range(0, group.Items.Count).Select(group.ItemContainerGenerator.ContainerFromIndex).OfType<FrameworkElement>().SelectMany(Reachable);

    /// <summary>The control itself, or the controls in a panel.</summary>
    private static IEnumerable<FrameworkElement> Reachable(FrameworkElement element) => element is Control { Focusable: true } ? [element]
        : LogicalTreeHelper.GetChildren(element).OfType<FrameworkElement>().SelectMany(Reachable);

    private void Show(IReadOnlyList<FrameworkElement> targets)
    {
        Clear();
        var usable = targets.Where(t => t.IsVisible && t.IsEnabled).ToList();
        foreach (var (keys, target) in Assign(usable))
        {
            // A group shows on its button.
            var place = target is UiRibbonGroup { Button: { } button } ? button : target;
            _tips.Add((keys, target, AdornerLayer.GetAdornerLayer(place) is { } layer ? new TipAdorner(place, layer, keys) : null));
        }
        if (_tips.Count == 0) End();
    }

    /// <summary>Own keys first, then for each other a free letter of its text, or any free letter or digit.</summary>
    private static List<(string Keys, FrameworkElement Target)> Assign(List<FrameworkElement> targets)
    {
        var result = new Dictionary<FrameworkElement, string>();
        bool Free(string keys) => !result.Values.Any(k => k.StartsWith(keys, StringComparison.Ordinal) || keys.StartsWith(k, StringComparison.Ordinal));
        foreach (var target in targets)
            if (UiRibbon.GetKeyTip(target)?.Trim().ToUpperInvariant() is { Length: > 0 } own && Free(own)) result[target] = own;
        foreach (var target in targets.Where(t => !result.ContainsKey(t)))
        {
            var text = TextOf(target);
            var marked = text.IndexOf('_') is >= 0 and var at && at + 1 < text.Length ? text[at + 1].ToString() : "";
            var starts = string.Concat(text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => w[0]));
            var choice = (marked + starts + text + "ABCDEFGHIJKLMNOPQRSTUVWXYZ1234567890").ToUpperInvariant()
                .Where(c => c is >= 'A' and <= 'Z' or >= '0' and <= '9').Select(c => c.ToString()).FirstOrDefault(Free);
            if (choice is not null) result[target] = choice;
        }
        return [.. targets.Where(result.ContainsKey).Select(t => (result[t], t))];
    }

    private static string TextOf(FrameworkElement element) =>
        (element as HeaderedContentControl)?.Header as string ?? (element as HeaderedItemsControl)?.Header as string ?? (element as ContentControl)?.Content as string
        ?? System.Windows.Automation.AutomationProperties.GetName(element);

    /// <summary>One letter, at the lower edge of its control.</summary>
    private sealed class TipAdorner : Adorner
    {
        private readonly AdornerLayer _layer;
        private readonly ContentControl _tip;

        public TipAdorner(UIElement element, AdornerLayer layer, string keys) : base(element)
        {
            IsHitTestVisible = false;
            _layer = layer;
            _tip = new ContentControl { Content = keys, Focusable = false };
            _tip.SetResourceReference(StyleProperty, "Ui.Ribbon.KeyTip");
            AddVisualChild(_tip);
            layer.Add(this);
        }

        public void Remove() => _layer.Remove(this);
        public void Show(bool show) => Visibility = show ? Visibility.Visible : Visibility.Hidden;

        protected override int VisualChildrenCount => 1;
        protected override Visual GetVisualChild(int index) => _tip;

        protected override Size MeasureOverride(Size constraint)
        {
            _tip.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return AdornedElement.RenderSize;
        }

        protected override Size ArrangeOverride(Size size)
        {
            var tip = _tip.DesiredSize;
            // Under the icon of a small button, so that its text stays readable.
            var x = AdornedElement is not UiRibbonTab && UiRibbon.GetShownSize(AdornedElement) == RibbonSize.Small ? 2 : (size.Width - tip.Width) / 2;
            _tip.Arrange(new Rect(new Point(x, size.Height - tip.Height), tip));
            return size;
        }
    }
}
