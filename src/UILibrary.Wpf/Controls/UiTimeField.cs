using System.ComponentModel;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace UILibrary.Wpf.Controls;

/// <summary>
/// Field for a time of day. Takes short forms such as "930" and "9 pm", and has a list of times.
/// Typed text counts from Enter or when the focus leaves; text that is no time reverts. Up and Down go to the next time of the list, Page Up and Page Down go an hour.
/// </summary>
[TemplatePart(Name = "PART_Text", Type = typeof(TextBox))]
[TemplatePart(Name = "PART_List", Type = typeof(ListBox))]
public class UiTimeField : UiDropDownField
{
    private TextBox? _text;
    private ListBox? _list;

    static UiTimeField()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiTimeField), new FrameworkPropertyMetadata(typeof(UiTimeField)));
        FocusableProperty.OverrideMetadata(typeof(UiTimeField), new FrameworkPropertyMetadata(false)); // the text box is
    }

    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(TimeOnly?), typeof(UiTimeField), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            OnValueChanged, (d, value) => ((UiTimeField)d).Clamp((TimeOnly?)value)));
    public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(
        nameof(Minimum), typeof(TimeOnly?), typeof(UiTimeField), new PropertyMetadata(null, (d, _) => d.CoerceValue(ValueProperty)));
    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(
        nameof(Maximum), typeof(TimeOnly?), typeof(UiTimeField), new PropertyMetadata(null, (d, _) => d.CoerceValue(ValueProperty)));
    public static readonly DependencyProperty StepProperty = DependencyProperty.Register(
        nameof(Step), typeof(TimeSpan), typeof(UiTimeField), new PropertyMetadata(TimeSpan.FromMinutes(30)),
        value => (TimeSpan)value >= TimeSpan.FromSeconds(1));
    public static readonly DependencyProperty FormatProperty = DependencyProperty.Register(
        nameof(Format), typeof(string), typeof(UiTimeField), new PropertyMetadata(null, (d, _) => ((UiTimeField)d).UpdateText()));
    public static readonly RoutedEvent ValueChangedEvent = EventManager.RegisterRoutedEvent(
        nameof(ValueChanged), RoutingStrategy.Bubble, typeof(RoutedPropertyChangedEventHandler<TimeOnly?>), typeof(UiTimeField));

    // XAML knows no converter for this type by itself.
    [TypeConverter(typeof(TimeOnlyConverter))]
    public TimeOnly? Value { get => (TimeOnly?)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    /// <summary>Earliest time. The list starts here.</summary>
    [TypeConverter(typeof(TimeOnlyConverter))]
    public TimeOnly? Minimum { get => (TimeOnly?)GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    [TypeConverter(typeof(TimeOnlyConverter))]
    public TimeOnly? Maximum { get => (TimeOnly?)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    /// <summary>Time between two entries of the list, half an hour unless set. Any other time can be typed.</summary>
    public TimeSpan Step { get => (TimeSpan)GetValue(StepProperty); set => SetValue(StepProperty, value); }
    /// <summary>A .NET time format such as "HH:mm". Without it, the short time of the current culture.</summary>
    public string? Format { get => (string?)GetValue(FormatProperty); set => SetValue(FormatProperty, value); }

    public event RoutedPropertyChangedEventHandler<TimeOnly?> ValueChanged
    {
        add => AddHandler(ValueChangedEvent, value);
        remove => RemoveHandler(ValueChangedEvent, value);
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _text = GetTemplateChild("PART_Text") as TextBox;
        if (_text is not null)
        {
            _text.GotKeyboardFocus += (_, _) => _text.SelectAll();
            _text.LostKeyboardFocus += (_, _) => Commit();
            _text.PreviewKeyDown += OnTextKey;
        }
        _list = GetTemplateChild("PART_List") as ListBox;
        if (_list is not null)
        {
            _list.PreviewKeyDown += (_, e) =>
            {
                if (e.Key != Key.Enter) return;
                Choose(_list.SelectedItem);
                e.Handled = true;
            };
            _list.PreviewMouseLeftButtonUp += (_, e) =>
            {
                if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(_list, source) is ListBoxItem item) Choose(item.Content);
            };
        }
        UpdateText();
    }

    /// <summary>Takes the typed text as the value.</summary>
    public void Commit()
    {
        // Untouched text is not read back: the format may have left out the seconds.
        if (_text is null || _text.Text == TextOf(Value)) return;
        if (string.IsNullOrWhiteSpace(_text.Text)) SetCurrentValue(ValueProperty, null);
        else if (TryParse(_text.Text, Format, CultureInfo.CurrentCulture, out var time)) SetCurrentValue(ValueProperty, Clamp(time));
        UpdateText();
    }

    private protected override void FocusEditor() => _text?.Focus();

    private protected override void OnOpened(Popup popup)
    {
        if (_list is null) return;
        Commit();
        var times = Times();
        _list.ItemsSource = times;
        if (times.Count == 0) return;
        _list.SelectedIndex = IndexOf(Value ?? Now, times.Count);
        _list.ScrollIntoView(_list.SelectedItem);
        _list.UpdateLayout();
        (_list.ItemContainerGenerator.ContainerFromIndex(_list.SelectedIndex) as UIElement)?.Focus();
    }

    /// <summary>Goes to the next (1) or previous (-1) time of the list.</summary>
    internal void Move(int direction)
    {
        Commit();
        var count = Count;
        if (count == 0) return;
        if (Value is not { } value)
        {
            SetCurrentValue(ValueProperty, TimeAt(IndexOf(Now, count)));
            return;
        }
        var index = IndexOf(value, count);
        // Between two entries, the one before is where Down goes.
        if (direction > 0) index++;
        else if (TimeAt(index) == value) index--;
        if (index >= 0 && index < count) SetCurrentValue(ValueProperty, TimeAt(index));
    }

    internal void MoveHours(int hours)
    {
        Commit();
        if (Value is not { } value)
        {
            Move(1);
            return;
        }
        var ticks = value.Ticks + hours * TimeSpan.TicksPerHour;
        if (ticks >= 0 && ticks < TimeSpan.TicksPerDay) SetCurrentValue(ValueProperty, Clamp(new TimeOnly(ticks)));
    }

    /// <summary>Reads a time as people type it: "9", "930", "9:30", "9.30", "9h30", "9 pm" or "9:30:15 p".</summary>
    internal static bool TryParse(string text, string? format, CultureInfo culture, out TimeOnly time)
    {
        text = text.Trim();
        if (TimeOnly.TryParseExact(text, format ?? "t", culture, DateTimeStyles.None, out time)) return true;
        var (digits, half) = CutHalf(text, culture.DateTimeFormat);
        var separator = Regex.Escape(culture.DateTimeFormat.TimeSeparator);
        var match = Regex.Match(digits, $@"^([0-9]{{1,2}})(?:(?:[:.hH\s]|{separator})?([0-9]{{2}})(?:(?:[:.]|{separator})([0-9]{{2}}))?|[hH])?$");
        if (!match.Success) return TimeOnly.TryParse(text, culture, out time);
        int Part(int group) => match.Groups[group].Success ? int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture) : 0;
        var (hour, minute, second) = (Part(1), Part(2), Part(3));
        time = default;
        if (half is { } offset)
        {
            if (hour is < 1 or > 12) return false;
            hour = hour % 12 + offset;
        }
        if (hour > 23 || minute > 59 || second > 59) return false;
        time = new TimeOnly(hour, minute, second);
        return true;
    }

    /// <summary>Takes "am" or "pm" off, which some languages write before the time. Half is the hours to add, or null without either.</summary>
    private static (string Digits, int? Half) CutHalf(string text, DateTimeFormatInfo format)
    {
        foreach (var (word, half) in new[] { (format.AMDesignator, 0), (format.PMDesignator, 12), ("a.m.", 0), ("p.m.", 12), ("am", 0), ("pm", 12), ("a", 0), ("p", 12) }
                     .Where(w => w.Item1 != "").OrderByDescending(w => w.Item1.Length))
        {
            if (text.EndsWith(word, StringComparison.OrdinalIgnoreCase)) return (text[..^word.Length].TrimEnd(), half);
            if (text.StartsWith(word, StringComparison.OrdinalIgnoreCase)) return (text[word.Length..].TrimStart(), half);
        }
        return (text, null);
    }

    private static TimeOnly Now => TimeOnly.FromDateTime(DateTime.Now);

    private long First => (Minimum ?? TimeOnly.MinValue).Ticks;
    private int Count => (int)Math.Max(0, ((Maximum ?? TimeOnly.MaxValue).Ticks - First + Step.Ticks) / Step.Ticks);
    private TimeOnly TimeAt(int index) => new(First + index * Step.Ticks);
    /// <summary>The entry at or before a time.</summary>
    private int IndexOf(TimeOnly time, int count) => (int)Math.Clamp((time.Ticks - First) / Step.Ticks, 0, count - 1);

    private List<TimeChoice> Times() => [.. Enumerable.Range(0, Count).Select(TimeAt).Select(time => new TimeChoice(time, TextOf(time)))];

    private string TextOf(TimeOnly? time) => time?.ToString(Format ?? "t", CultureInfo.CurrentCulture) ?? "";

    private void UpdateText()
    {
        if (_text is not null) _text.Text = TextOf(Value);
    }

    private void Choose(object? item)
    {
        if (item is not TimeChoice choice) return;
        SetCurrentValue(ValueProperty, choice.Time);
        Open(false);
    }

    private void OnTextKey(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Up: Move(1); break;
            case Key.Down: Move(-1); break;
            case Key.PageUp: MoveHours(1); break;
            case Key.PageDown: MoveHours(-1); break;
            case Key.Escape when _text!.Text != TextOf(Value): UpdateText(); break;
            case Key.Enter: Commit(); return; // not handled, so default buttons still work
            default: return;
        }
        _text!.SelectAll();
        e.Handled = true;
    }

    private TimeOnly? Clamp(TimeOnly? value)
    {
        if (value > Maximum) value = Maximum;
        if (value < Minimum) value = Minimum;
        return value;
    }

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var field = (UiTimeField)d;
        field.UpdateText();
        field.RaiseEvent(new RoutedPropertyChangedEventArgs<TimeOnly?>((TimeOnly?)e.OldValue, (TimeOnly?)e.NewValue, ValueChangedEvent));
    }

    /// <summary>Entry of the list. Its text is what a list box and a screen reader show.</summary>
    private sealed record TimeChoice(TimeOnly Time, string Text)
    {
        public override string ToString() => Text;
    }
}
