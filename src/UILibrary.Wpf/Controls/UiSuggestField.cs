using System.Collections;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Controls;

/// <summary>
/// Text field that suggests values while the user types. The focus stays in the text: Up and Down go through the list, Enter takes the chosen line or else
/// what was typed, Escape closes the list. F4 and Alt+Down open it without typing.
/// </summary>
[TemplatePart(Name = "PART_List", Type = typeof(ListBox))]
[TemplatePart(Name = "PART_Popup", Type = typeof(Popup))]
public class UiSuggestField : UiTextField
{
    private ListBox? _list;
    private Popup? _popup;
    private Window? _window;
    private Point _place;
    private UiSuggestion[]? _entries; // read again each time the list opens
    private string _accepted = "";    // what the text goes back to
    private bool _setting;            // the text changes, but nobody types
    private bool _wanted;             // a list that comes later may still open
    private bool _all;                // opened by key: nothing was typed to filter by

    static UiSuggestField() =>
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiSuggestField), new FrameworkPropertyMetadata(typeof(UiSuggestField)));

    public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(
        nameof(ItemsSource), typeof(IEnumerable), typeof(UiSuggestField), new PropertyMetadata(null, OnItemsSourceChanged));
    public static readonly DependencyProperty DisplayMemberProperty = DependencyProperty.Register(
        nameof(DisplayMember), typeof(string), typeof(UiSuggestField), new PropertyMetadata(null, (d, _) => ((UiSuggestField)d).OnItemsChanged()));
    public static readonly DependencyProperty DetailMemberProperty = DependencyProperty.Register(
        nameof(DetailMember), typeof(string), typeof(UiSuggestField), new PropertyMetadata(null, (d, _) => ((UiSuggestField)d).OnItemsChanged()));
    public static readonly DependencyProperty TextMemberProperty = DependencyProperty.Register(
        nameof(TextMember), typeof(string), typeof(UiSuggestField), new PropertyMetadata(null, (d, _) => ((UiSuggestField)d).OnItemsChanged()));
    public static readonly DependencyProperty IsFilteredProperty = DependencyProperty.Register(
        nameof(IsFiltered), typeof(bool), typeof(UiSuggestField), new PropertyMetadata(true, (d, _) => ((UiSuggestField)d).OnItemsChanged()));
    public static readonly DependencyProperty OnlyFromListProperty = DependencyProperty.Register(
        nameof(OnlyFromList), typeof(bool), typeof(UiSuggestField), new PropertyMetadata(false));
    public static readonly DependencyProperty TabTakesFirstProperty = DependencyProperty.Register(
        nameof(TabTakesFirst), typeof(bool), typeof(UiSuggestField), new PropertyMetadata(false));
    public static readonly DependencyProperty HintProperty = DependencyProperty.Register(
        nameof(Hint), typeof(string), typeof(UiSuggestField), new PropertyMetadata(null));
    public static readonly DependencyProperty IsDropDownOpenProperty = DependencyProperty.Register(
        nameof(IsDropDownOpen), typeof(bool), typeof(UiSuggestField),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiSuggestField)d).OnOpenChanged()));
    private static readonly DependencyPropertyKey SuggestionsKey = DependencyProperty.RegisterReadOnly(
        nameof(Suggestions), typeof(IReadOnlyList<UiSuggestion>), typeof(UiSuggestField), new PropertyMetadata(Array.Empty<UiSuggestion>()));
    public static readonly DependencyProperty SuggestionsProperty = SuggestionsKey.DependencyProperty;
    public static readonly RoutedEvent SuggestionChosenEvent = EventManager.RegisterRoutedEvent(
        nameof(SuggestionChosen), RoutingStrategy.Bubble, typeof(EventHandler<UiSuggestionEventArgs>), typeof(UiSuggestField));

    /// <summary>Texts, or objects that the members below read.</summary>
    public IEnumerable? ItemsSource { get => (IEnumerable?)GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }
    /// <summary>Property of the items to show. Without it, the text of the item itself.</summary>
    public string? DisplayMember { get => (string?)GetValue(DisplayMemberProperty); set => SetValue(DisplayMemberProperty, value); }
    /// <summary>Property to show in a muted color at the right, such as a type.</summary>
    public string? DetailMember { get => (string?)GetValue(DetailMemberProperty); set => SetValue(DetailMemberProperty, value); }
    /// <summary>Property that goes into the field, where that is not what the list shows.</summary>
    public string? TextMember { get => (string?)GetValue(TextMemberProperty); set => SetValue(TextMemberProperty, value); }
    /// <summary>Shows only what has the typed text in it. Turn it off to fill <see cref="ItemsSource"/> yourself on each change of the text.</summary>
    public bool IsFiltered { get => (bool)GetValue(IsFilteredProperty); set => SetValue(IsFilteredProperty, value); }
    /// <summary>Takes no other text than that of an item. An empty field stays allowed.</summary>
    public bool OnlyFromList { get => (bool)GetValue(OnlyFromListProperty); set => SetValue(OnlyFromListProperty, value); }
    /// <summary>Lets Tab take the first line when none is chosen. With <see cref="OnlyFromList"/> it always does.</summary>
    public bool TabTakesFirst { get => (bool)GetValue(TabTakesFirstProperty); set => SetValue(TabTakesFirstProperty, value); }
    /// <summary>Line under the list.</summary>
    public string? Hint { get => (string?)GetValue(HintProperty); set => SetValue(HintProperty, value); }
    /// <summary>Opens only when there is something to suggest.</summary>
    public bool IsDropDownOpen { get => (bool)GetValue(IsDropDownOpenProperty); set => SetValue(IsDropDownOpenProperty, value); }
    /// <summary>The lines in the list.</summary>
    public IReadOnlyList<UiSuggestion> Suggestions => (IReadOnlyList<UiSuggestion>)GetValue(SuggestionsProperty);

    /// <summary>The user took a line of the list. Its text is in the field already.</summary>
    public event EventHandler<UiSuggestionEventArgs> SuggestionChosen
    {
        add => AddHandler(SuggestionChosenEvent, value);
        remove => RemoveHandler(SuggestionChosenEvent, value);
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _popup = GetTemplateChild("PART_Popup") as Popup;
        _list = GetTemplateChild("PART_List") as ListBox;
        if (_list is null) return;
        _list.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(_list, source) is ListBoxItem { Content: UiSuggestion line }) Take(line);
        };
    }

    protected override void OnTextChanged(TextChangedEventArgs e)
    {
        base.OnTextChanged(e); // first, so that an app that fills the list itself has done so
        if (_setting) return;
        if (IsKeyboardFocused && !IsSet(e)) Suggest();
        else
        {
            _accepted = Text;
            Close();
        }
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        Commit();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Handled || IsReadOnly) return;
        var open = IsDropDownOpen;
        var chosen = open ? _list?.SelectedItem as UiSuggestion : null;
        switch (e.Key)
        {
            case Key.F4:
            case Key.System when e.SystemKey is Key.Down or Key.Up:
                if (open) Close();
                else OpenAll();
                break;
            case Key.Down when !open: OpenAll(); break;
            case Key.Down: Choose(1); break;
            case Key.Up when open: Choose(-1); break;
            case Key.PageDown when open: Choose(8); break;
            case Key.PageUp when open: Choose(-8); break;
            case Key.Escape when open: Close(); break;
            case Key.Escape when OnlyFromList && Text != _accepted: Accept(_accepted); break;
            case Key.Enter when chosen is not null: Take(chosen); break;
            // Not handled from here on: Tab goes to the next field, and Enter presses the default button.
            case Key.Enter:
                if (open && OnlyFromList && Match() is null) Take(Suggestions[0]);
                else Commit();
                return;
            case Key.Tab when open && (chosen ?? (TabTakesFirst || OnlyFromList && Match() is null ? Suggestions[0] : null)) is { } line: Take(line); return;
            default: return;
        }
        e.Handled = true;
    }

    /// <summary>Opens the list for the typed text.</summary>
    internal void Suggest()
    {
        if (IsReadOnly || string.IsNullOrWhiteSpace(Text))
        {
            Close();
            return;
        }
        if (!IsDropDownOpen) _entries = null;
        (_wanted, _all) = (true, false);
        Refresh();
    }

    /// <summary>
    /// Tells text that the app sets, such as for the next record, from what the user types. WPF does not say, but set text replaces all and leaves the caret at the start.
    /// </summary>
    private bool IsSet(TextChangedEventArgs e) => Text != "" && CaretIndex == 0 && e.Changes.Count == 1 && e.Changes.First() is { Offset: 0 } change && change.AddedLength == Text.Length;

    private void OpenAll()
    {
        _entries = null;
        var match = Match();
        (_wanted, _all) = (true, match is not null || string.IsNullOrWhiteSpace(Text));
        Refresh();
        if (match is null || _list is null || !IsDropDownOpen) return;
        _list.SelectedItem = match;
        _list.ScrollIntoView(match);
    }

    private void Close()
    {
        _wanted = false;
        SetCurrentValue(IsDropDownOpenProperty, false);
    }

    private void Refresh()
    {
        var text = Text.Trim();
        IReadOnlyList<UiSuggestion> lines = !IsFiltered || _all ? Entries : [.. Entries
            .Where(e => Has(e.Label) || Has(e.Text))
            .OrderBy(e => e.Label.StartsWith(text, StringComparison.CurrentCultureIgnoreCase) || e.Text.StartsWith(text, StringComparison.CurrentCultureIgnoreCase) ? 0 : 1)];
        bool Has(string value) => value.Contains(text, StringComparison.CurrentCultureIgnoreCase);
        // A list with only what is there already is no help.
        if (!_all && lines.Count == 1 && lines[0].Text == Text && lines[0].Label == Text) lines = [];
        SetValue(SuggestionsKey, lines);
        if (_list is not null) _list.SelectedIndex = -1;
        SetCurrentValue(IsDropDownOpenProperty, lines.Count > 0);
    }

    /// <summary>Moves the chosen line. Before the first there is none, which is the typed text.</summary>
    private void Choose(int lines)
    {
        if (_list is null) return;
        _list.SelectedIndex = Math.Clamp(_list.SelectedIndex + lines, -1, Suggestions.Count - 1);
        if (_list.SelectedItem is not UiSuggestion line) return;
        _list.ScrollIntoView(line);
        // The focus is not in the list, so a screen reader does not read the line by itself.
        if (AutomationPeer.ListenerExists(AutomationEvents.Notification))
            UIElementAutomationPeer.CreatePeerForElement(this)?.RaiseNotificationEvent(AutomationNotificationKind.Other, AutomationNotificationProcessing.MostRecent,
                line.Detail is null ? line.Label : $"{line.Label}, {line.Detail}", "UiSuggestField");
    }

    private void Take(UiSuggestion line)
    {
        Accept(line.Text);
        RaiseEvent(new UiSuggestionEventArgs(SuggestionChosenEvent, line.Item));
    }

    /// <summary>Takes the typed text, as when the focus leaves.</summary>
    internal void Commit()
    {
        if (Text == _accepted) Close();
        else if (!OnlyFromList || string.IsNullOrWhiteSpace(Text)) Accept(Text);
        else
        {
            _entries = null;
            Accept(Match()?.Text ?? _accepted);
        }
    }

    private void Accept(string text)
    {
        Close();
        _setting = true;
        try
        {
            if (Text != text)
            {
                SetCurrentValue(TextProperty, text);
                CaretIndex = text.Length;
            }
            UpdateSource();
        }
        finally { _setting = false; }
        _accepted = Text;
    }

    /// <summary>The item that the text names, if any.</summary>
    private UiSuggestion? Match()
    {
        var text = Text.Trim();
        return Entries.FirstOrDefault(e => e.Text == text)
            ?? Entries.FirstOrDefault(e => string.Equals(e.Text, text, StringComparison.CurrentCultureIgnoreCase) || string.Equals(e.Label, text, StringComparison.CurrentCultureIgnoreCase));
    }

    private UiSuggestion[] Entries
    {
        get
        {
            if (_entries is not null) return _entries;
            CellReader? Reader(string? member) => string.IsNullOrEmpty(member) ? null : CellReader.At(member, System.Globalization.CultureInfo.CurrentCulture);
            var (label, detail, text) = (Reader(DisplayMember), Reader(DetailMember), Reader(TextMember));
            return _entries = [.. (ItemsSource ?? Array.Empty<object>()).Cast<object?>().OfType<object>().Select(item =>
            {
                var shown = label is null ? item.ToString() ?? "" : label.Text(item);
                return new UiSuggestion(item, shown, detail?.Text(item) is { Length: > 0 } more ? more : null, text is null ? shown : text.Text(item));
            })];
        }
    }

    private static void OnItemsSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var field = (UiSuggestField)d;
        // Weak, so that a list that outlives the window does not keep the field.
        if (e.OldValue is INotifyCollectionChanged before) CollectionChangedEventManager.RemoveHandler(before, field.OnCollectionChanged);
        if (e.NewValue is INotifyCollectionChanged after) CollectionChangedEventManager.AddHandler(after, field.OnCollectionChanged);
        field.OnItemsChanged();
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => OnItemsChanged();

    private void OnItemsChanged()
    {
        _entries = null;
        if (_wanted) Refresh();
    }

    private void OnOpenChanged()
    {
        if (IsDropDownOpen && !_wanted) OpenAll(); // opened by the app
        if (!IsDropDownOpen)
        {
            _wanted = false;
            _entries = null;
        }
        LayoutUpdated -= FollowField;
        if (_window is not null) _window.LocationChanged -= FollowField;
        _window = null;
        if (!IsDropDownOpen) return;
        _place = Place();
        LayoutUpdated += FollowField;
        _window = Window.GetWindow(this);
        if (_window is not null) _window.LocationChanged += FollowField;
    }

    private Point Place() => PresentationSource.FromVisual(this) is null ? default : PointToScreen(new Point(0, ActualHeight));

    /// <summary>A popup stays where it opened. A new offset makes it look for its place again.</summary>
    private void FollowField(object? sender, EventArgs e)
    {
        var place = Place();
        if (_popup is null || place == _place) return;
        _place = place;
        var offset = _popup.HorizontalOffset;
        _popup.SetCurrentValue(Popup.HorizontalOffsetProperty, offset + 1);
        _popup.SetCurrentValue(Popup.HorizontalOffsetProperty, offset);
    }
}

/// <summary>A line in the list of a <see cref="UiSuggestField"/>.</summary>
public sealed class UiSuggestion
{
    internal UiSuggestion(object item, string label, string? detail, string text) => (Item, Label, Detail, Text) = (item, label, detail, text);

    public object Item { get; }
    public string Label { get; }
    public string? Detail { get; }
    /// <summary>What goes into the field.</summary>
    public string Text { get; }

    public override string ToString() => Label;
}

public sealed class UiSuggestionEventArgs : RoutedEventArgs
{
    internal UiSuggestionEventArgs(RoutedEvent routed, object item) : base(routed) => Item = item;

    /// <summary>The object of ItemsSource.</summary>
    public object Item { get; }
}
