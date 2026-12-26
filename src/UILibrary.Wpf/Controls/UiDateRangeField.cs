using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Calendar = System.Windows.Controls.Calendar;

namespace UILibrary.Wpf.Controls;

/// <summary>
/// Field for a first and a last day. The drop-down has usual ranges, two boxes to type in, and a calendar in which two clicks
/// choose a range. Without a first day it goes back without end, and without a last day it goes on without end.
/// </summary>
[TemplatePart(Name = "PART_Presets", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_From", Type = typeof(TextBox))]
[TemplatePart(Name = "PART_To", Type = typeof(TextBox))]
[TemplatePart(Name = "PART_Calendar", Type = typeof(Calendar))]
[TemplatePart(Name = "PART_Clear", Type = typeof(ButtonBase))]
public class UiDateRangeField : UiDropDownField
{
    private const int LongestShown = 3700; // days that the calendar marks, about ten years

    private TextBox? _from, _to;
    private Calendar? _calendar;
    private DateTime? _anchor;
    private bool _setting, _showing;

    static UiDateRangeField() =>
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiDateRangeField), new FrameworkPropertyMetadata(typeof(UiDateRangeField)));

    public UiDateRangeField()
    {
        foreach (var preset in UiDatePreset.Usual) Presets.Add(preset);
    }

    public static readonly DependencyProperty StartProperty = Day(nameof(Start));
    public static readonly DependencyProperty EndProperty = Day(nameof(End));
    public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(
        nameof(Minimum), typeof(DateTime?), typeof(UiDateRangeField), new PropertyMetadata(null));
    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(
        nameof(Maximum), typeof(DateTime?), typeof(UiDateRangeField), new PropertyMetadata(null));
    public static readonly DependencyProperty ShowPresetsProperty = DependencyProperty.Register(
        nameof(ShowPresets), typeof(bool), typeof(UiDateRangeField), new PropertyMetadata(true));
    private static readonly DependencyPropertyKey TextKey = DependencyProperty.RegisterReadOnly(
        nameof(Text), typeof(string), typeof(UiDateRangeField), new PropertyMetadata(""));
    public static readonly DependencyProperty TextProperty = TextKey.DependencyProperty;

    private static DependencyProperty Day(string name) => DependencyProperty.Register(name, typeof(DateTime?), typeof(UiDateRangeField),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiDateRangeField)d).OnDayChanged(), (_, value) => ((DateTime?)value)?.Date));

    /// <summary>The first day, without a time.</summary>
    public DateTime? Start { get => (DateTime?)GetValue(StartProperty); set => SetValue(StartProperty, value); }
    /// <summary>The last day, which belongs to the range. It has no time either, so compare with <see cref="Contains"/>.</summary>
    public DateTime? End { get => (DateTime?)GetValue(EndProperty); set => SetValue(EndProperty, value); }
    /// <summary>The earliest day that the user can choose.</summary>
    public DateTime? Minimum { get => (DateTime?)GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    /// <summary>The latest day that the user can choose.</summary>
    public DateTime? Maximum { get => (DateTime?)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public bool ShowPresets { get => (bool)GetValue(ShowPresetsProperty); set => SetValue(ShowPresetsProperty, value); }
    /// <summary>The ranges with a name. Add your own, or clear the usual ones.</summary>
    public ObservableCollection<UiDatePreset> Presets { get; } = [];
    /// <summary>The range as the field shows it.</summary>
    public string Text => (string)GetValue(TextProperty);

    /// <summary>Raised once for each change of the range, also when both days change.</summary>
    public event EventHandler? RangeChanged;

    internal Func<DateTime> Today { get; set; } = () => DateTime.Today;

    /// <summary>True for a time on a day of the range, also late on the last one.</summary>
    public bool Contains(DateTime time) => !(time.Date < Start) && !(time.Date > End);

    /// <summary>Sets both days. They may come in any order.</summary>
    public void SetRange(DateTime? start, DateTime? end)
    {
        if (start > end) (start, end) = (end, start);
        if (start?.Date == Start && end?.Date == End) return;
        _setting = true;
        try
        {
            SetCurrentValue(StartProperty, start);
            SetCurrentValue(EndProperty, end);
        }
        finally { _setting = false; }
        OnDayChanged();
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        (_from, _to, _calendar) = (GetTemplateChild("PART_From") as TextBox, GetTemplateChild("PART_To") as TextBox, GetTemplateChild("PART_Calendar") as Calendar);
        foreach (var box in new[] { _from, _to })
        {
            if (box is null) continue;
            box.LostKeyboardFocus += (_, _) => TakeText();
            box.KeyDown += (_, e) =>
            {
                if (e.Key != Key.Enter) return;
                TakeText();
                e.Handled = true;
            };
        }
        if (_calendar is not null)
        {
            _calendar.SelectionMode = CalendarSelectionMode.SingleRange;
            _calendar.SelectedDatesChanged += (_, _) => OnMarked();
            _calendar.AddHandler(Mouse.MouseUpEvent, new MouseButtonEventHandler(OnCalendarUp), handledEventsToo: true);
            _calendar.PreviewKeyDown += (_, e) =>
            {
                if (e.Key != Key.Enter || _calendar.DisplayMode != CalendarMode.Month) return;
                Open(false);
                e.Handled = true;
            };
        }
        (GetTemplateChild("PART_Presets") as FrameworkElement)?.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((_, e) =>
        {
            if ((e.OriginalSource as FrameworkElement)?.DataContext is UiDatePreset preset) Choose(preset);
        }));
        if (GetTemplateChild("PART_Clear") is ButtonBase clear) clear.Click += (_, _) =>
        {
            _anchor = null;
            SetRange(null, null);
        };
        ShowRange();
    }

    /// <summary>Takes a range with a name, and closes the drop-down.</summary>
    internal void Choose(UiDatePreset preset)
    {
        var (start, end) = preset.Range(Today());
        SetRange(Limit(start), Limit(end));
        Open(false);
    }

    /// <summary>A click on a day. The first one starts a range and the second ends it, also when it is the earlier day.</summary>
    internal void ClickDay(DateTime day)
    {
        if (_anchor is { } first)
        {
            _anchor = null;
            SetRange(first, day);
            Open(false);
        }
        else
        {
            _anchor = day;
            SetRange(day, day);
            ShowRange(); // also when it was this day before
        }
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property != IsDropDownOpenProperty) return;
        _anchor = null;
        if (IsDropDownOpen) ShowRange();
        else TakeText();
        (UIElementAutomationPeer.FromElement(this) as Peer)?.RaiseOpen(IsDropDownOpen);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.OriginalSource != this) return;
        if (e.Key is Key.Space or Key.Enter or Key.Down) Open(true);
        else if (e.Key is Key.Back or Key.Delete) SetRange(null, null);
        else return;
        e.Handled = true;
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private void OnDayChanged()
    {
        if (_setting) return;
        var culture = CultureInfo.CurrentCulture;
        string Show(DateTime? day) => day?.ToString("d", culture) ?? "";
        var old = Text;
        SetValue(TextKey, (Start, End) switch
        {
            (null, null) => "",
            (null, _) => UiTexts.Fill($"Until {Show(End)}"),
            (_, null) => UiTexts.Fill($"From {Show(Start)}"),
            var (start, end) when start == end => Show(start),
            _ => $"{Show(Start)} – {Show(End)}",
        });
        ShowRange();
        (UIElementAutomationPeer.FromElement(this) as Peer)?.RaiseValue(old, Text);
        RangeChanged?.Invoke(this, EventArgs.Empty);
    }

    // Into the parts of the drop-down
    private void ShowRange()
    {
        if (_from is not null) _from.Text = Start?.ToString("d", CultureInfo.CurrentCulture) ?? "";
        if (_to is not null) _to.Text = End?.ToString("d", CultureInfo.CurrentCulture) ?? "";
        if (_calendar is null) return;
        _showing = true;
        try
        {
            var (start, end) = (Start ?? End, End ?? Start);
            _calendar.SelectedDates.Clear();
            if (start is { } first && end is { } last && last >= first && (last - first).TotalDays <= LongestShown) _calendar.SelectedDates.AddRange(first, last);
            if (end is { } day) _calendar.DisplayDate = day;
        }
        finally { _showing = false; }
    }

    private void TakeText()
    {
        if (_from is null || _to is null) return;
        // The text as it is shown may lack the century, so only what was typed is read.
        DateTime? Read(TextBox box, DateTime? now) => box.Text == (now?.ToString("d", CultureInfo.CurrentCulture) ?? "") ? now
            : string.IsNullOrWhiteSpace(box.Text) ? null
            : DateTime.TryParse(box.Text, CultureInfo.CurrentCulture, DateTimeStyles.None, out var day) ? Limit(day.Date) : now;
        SetRange(Read(_from, Start), Read(_to, End));
        ShowRange(); // text that is no day goes back
    }

    private DateTime Limit(DateTime day) => day < Minimum ? Minimum.Value : day > Maximum ? Maximum.Value : day;

    // The arrow keys mark days, and with Shift a range. The mouse is done when its button goes up.
    private void OnMarked()
    {
        if (_showing || _calendar is not { SelectedDates.Count: > 0 } calendar || Mouse.LeftButton == MouseButtonState.Pressed) return;
        var (first, last) = (calendar.SelectedDates.Min(), calendar.SelectedDates.Max());
        _showing = true; // the calendar has it already, and changing it would end the range of the keyboard
        try
        {
            _setting = true;
            SetCurrentValue(StartProperty, first);
            SetCurrentValue(EndProperty, last);
        }
        finally { _setting = _showing = false; }
        var (from, to, own) = (_from, _to, _calendar);
        _calendar = null;
        try { OnDayChanged(); }
        finally { (_from, _to, _calendar) = (from, to, own); }
    }

    private void OnCalendarUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        // A calendar keeps the mouse, and the next click elsewhere would do nothing. Back to the popup, which closes when nobody has it.
        if (Mouse.Captured is CalendarItem item) Mouse.Capture(PresentationSource.FromVisual(item)?.RootVisual as IInputElement, CaptureMode.SubTree);
        if (_calendar is not { DisplayMode: CalendarMode.Month, SelectedDates.Count: > 0 } calendar
            || !IsOnDay(e.OriginalSource as DependencyObject) && !IsOnDay(calendar.InputHitTest(e.GetPosition(calendar)) as DependencyObject)) return; // the source can be the one that has the mouse
        if (calendar.SelectedDates.Count == 1) ClickDay(calendar.SelectedDates[0]);
        else // dragged over some days, or chosen with Shift
        {
            _anchor = null;
            SetRange(calendar.SelectedDates.Min(), calendar.SelectedDates.Max());
            Open(false);
        }
    }

    private static bool IsOnDay(DependencyObject? element)
    {
        while (element is not (null or CalendarDayButton)) element = element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);
        return element is not null;
    }

    private sealed class Peer(UiDateRangeField owner) : FrameworkElementAutomationPeer(owner), IValueProvider, IExpandCollapseProvider
    {
        private UiDateRangeField Range => (UiDateRangeField)Owner;

        protected override string GetClassNameCore() => nameof(UiDateRangeField);
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ComboBox;
        public override object? GetPattern(PatternInterface pattern) => pattern is PatternInterface.Value or PatternInterface.ExpandCollapse ? this : base.GetPattern(pattern);

        public string Value => Range.Text;
        public bool IsReadOnly => true;
        public void SetValue(string value) => throw new InvalidOperationException("Open the field to choose a range.");
        public ExpandCollapseState ExpandCollapseState => State(Range.IsDropDownOpen);
        public void Expand() => Range.Open(true);
        public void Collapse() => Range.Open(false);

        public void RaiseValue(string old, string now) => RaisePropertyChangedEvent(ValuePatternIdentifiers.ValueProperty, old, now);
        public void RaiseOpen(bool open) => RaisePropertyChangedEvent(ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty, State(!open), State(open));
        private static ExpandCollapseState State(bool open) => open ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed;
    }
}

/// <summary>A range with a name, for <see cref="UiDateRangeField.Presets"/>.</summary>
/// <param name="name">What the user reads, such as "Last 7 days".</param>
/// <param name="range">Gives the first and the last day for the day that is today.</param>
public sealed class UiDatePreset(string name, Func<DateTime, (DateTime Start, DateTime End)> range)
{
    public string Name { get; } = name;
    public Func<DateTime, (DateTime Start, DateTime End)> Range { get; } = range;

    public override string ToString() => Name;

    internal static UiDatePreset[] Usual { get; } =
    [
        new(UiTexts.Get("Today"), today => (today, today)),
        new(UiTexts.Get("Yesterday"), today => (today.AddDays(-1), today.AddDays(-1))),
        new(UiTexts.Get("Last 7 days"), today => (today.AddDays(-6), today)),
        new(UiTexts.Get("Last 30 days"), today => (today.AddDays(-29), today)),
        new(UiTexts.Get("This month"), today => (Month(today), Month(today).AddMonths(1).AddDays(-1))),
        new(UiTexts.Get("Last month"), today => (Month(today).AddMonths(-1), Month(today).AddDays(-1))),
        new(UiTexts.Get("This year"), today => (new(today.Year, 1, 1), new(today.Year, 12, 31))),
    ];

    private static DateTime Month(DateTime day) => new(day.Year, day.Month, 1);
}
