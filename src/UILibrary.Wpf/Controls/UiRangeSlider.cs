using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace UILibrary.Wpf.Controls;

/// <summary>
/// Slider with two thumbs, for a range. The arrow keys move the focused thumb by a step, Page Up and Page Down by ten,
/// Home and End as far as it goes. A click on the track moves the nearest thumb.
/// </summary>
[TemplatePart(Name = "PART_Lower", Type = typeof(Thumb))]
[TemplatePart(Name = "PART_Upper", Type = typeof(Thumb))]
[TemplatePart(Name = "PART_Range", Type = typeof(FrameworkElement))]
public class UiRangeSlider : Control
{
    private Thumb? _lower, _upper;
    private FrameworkElement? _range;

    static UiRangeSlider()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiRangeSlider), new FrameworkPropertyMetadata(typeof(UiRangeSlider)));
        FocusableProperty.OverrideMetadata(typeof(UiRangeSlider), new FrameworkPropertyMetadata(false)); // the thumbs are
    }

    public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(
        nameof(Minimum), typeof(double), typeof(UiRangeSlider), new PropertyMetadata(0d, OnLimitChanged), IsNumber);
    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(
        nameof(Maximum), typeof(double), typeof(UiRangeSlider), new PropertyMetadata(100d, OnLimitChanged), IsNumber);
    public static readonly DependencyProperty StepProperty = DependencyProperty.Register(
        nameof(Step), typeof(double), typeof(UiRangeSlider), new PropertyMetadata(1d), v => IsNumber(v) && (double)v >= 0);
    // Upper follows the limits, and lower follows upper. The other way round too would make them depend on the order they are set in.
    public static readonly DependencyProperty UpperValueProperty = DependencyProperty.Register(
        nameof(UpperValue), typeof(double), typeof(UiRangeSlider), new FrameworkPropertyMetadata(100d, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            (d, _) => { d.CoerceValue(LowerValueProperty); ((UiRangeSlider)d).OnRangeChanged(); },
            (d, v) => Limit((double)v, ((UiRangeSlider)d).Minimum, ((UiRangeSlider)d).Maximum)), IsNumber);
    public static readonly DependencyProperty LowerValueProperty = DependencyProperty.Register(
        nameof(LowerValue), typeof(double), typeof(UiRangeSlider), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            (d, _) => ((UiRangeSlider)d).OnRangeChanged(),
            (d, v) => Limit((double)v, ((UiRangeSlider)d).Minimum, ((UiRangeSlider)d).UpperValue)), IsNumber);
    public static readonly RoutedEvent RangeChangedEvent = EventManager.RegisterRoutedEvent(
        nameof(RangeChanged), RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(UiRangeSlider));

    public double Minimum { get => (double)GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    /// <summary>The values are whole steps from the minimum on. Zero allows any value.</summary>
    public double Step { get => (double)GetValue(StepProperty); set => SetValue(StepProperty, value); }
    /// <summary>Start of the range. Never above <see cref="UpperValue"/>, which goes first when both are set.</summary>
    public double LowerValue { get => (double)GetValue(LowerValueProperty); set => SetValue(LowerValueProperty, value); }
    /// <summary>End of the range.</summary>
    public double UpperValue { get => (double)GetValue(UpperValueProperty); set => SetValue(UpperValueProperty, value); }

    /// <summary>Raised for each change of either end, also during a drag.</summary>
    public event RoutedEventHandler RangeChanged { add => AddHandler(RangeChangedEvent, value); remove => RemoveHandler(RangeChangedEvent, value); }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _range = GetTemplateChild("PART_Range") as FrameworkElement;
        _lower = Attach("PART_Lower");
        _upper = Attach("PART_Upper");
        Place();
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo info)
    {
        base.OnRenderSizeChanged(info);
        Place();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (e.Handled || _lower is null || Travel <= 0) return;
        var value = Minimum + (e.GetPosition(this).X - _lower.ActualWidth / 2) / Travel * (Maximum - Minimum);
        var upper = value > (LowerValue + UpperValue) / 2;
        Move(upper, value);
        (upper ? _upper : _lower)?.Focus();
        e.Handled = true;
    }

    /// <summary>Moves one end to a value, by whole steps, and not past the other end.</summary>
    internal void Move(bool upper, double value)
    {
        if (Step > 0) value = Math.Round(Minimum + Math.Round((value - Minimum) / Step) * Step, 10);
        if (upper) SetCurrentValue(UpperValueProperty, Limit(value, LowerValue, Maximum));
        else SetCurrentValue(LowerValueProperty, Limit(value, Minimum, UpperValue));
    }

    private double Travel => ActualWidth - (_lower?.ActualWidth ?? 0);

    private Thumb? Attach(string part)
    {
        if (GetTemplateChild(part) is not Thumb thumb) return null;
        var upper = part == "PART_Upper";
        double Value() => upper ? UpperValue : LowerValue;
        // The thumb moves with the value, so each change is what the pointer is ahead of the thumb.
        thumb.DragDelta += (_, e) => { if (Travel > 0) Move(upper, Value() + e.HorizontalChange / Travel * (Maximum - Minimum)); };
        thumb.SizeChanged += (_, _) => Place();
        thumb.PreviewMouseLeftButtonDown += (_, _) => thumb.Focus();
        thumb.KeyDown += (_, e) =>
        {
            var step = Step > 0 ? Step : (Maximum - Minimum) / 100;
            double? value = e.Key switch
            {
                Key.Left or Key.Down => Value() - step,
                Key.Right or Key.Up => Value() + step,
                Key.PageDown => Value() - step * 10,
                Key.PageUp => Value() + step * 10,
                Key.Home => Minimum,
                Key.End => Maximum,
                _ => null,
            };
            if (value is null) return;
            Move(upper, value.Value);
            e.Handled = true;
        };
        return thumb;
    }

    private void OnRangeChanged()
    {
        Place();
        RaiseEvent(new RoutedEventArgs(RangeChangedEvent));
    }

    private void Place()
    {
        if (_lower is null || _upper is null || ActualWidth <= 0) return;
        double At(double value) => Maximum > Minimum ? Math.Max(0, Travel) * (value - Minimum) / (Maximum - Minimum) : 0;
        var (left, right) = (At(LowerValue), At(UpperValue));
        _lower.Margin = new Thickness(left, 0, 0, 0);
        _upper.Margin = new Thickness(right, 0, 0, 0);
        if (_range is not null) (_range.Margin, _range.Width) = (new Thickness(left + _lower.ActualWidth / 2, 0, 0, 0), right - left);
        // With both at the far end only the lower one can still move, so it has to be on top.
        Panel.SetZIndex(_lower, left > Travel / 2 ? 1 : 0);
        AutomationProperties.SetName(_lower, UiTexts.Get("From ") + LowerValue.ToString(CultureInfo.CurrentCulture));
        AutomationProperties.SetName(_upper, UiTexts.Get("To ") + UpperValue.ToString(CultureInfo.CurrentCulture));
    }

    private static bool IsNumber(object value) => double.IsFinite((double)value);
    private static double Limit(double value, double low, double high) => Math.Max(low, Math.Min(value, high));

    private static void OnLimitChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        d.CoerceValue(UpperValueProperty);
        d.CoerceValue(LowerValueProperty);
        ((UiRangeSlider)d).Place();
    }
}
