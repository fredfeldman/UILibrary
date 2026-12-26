using System.Globalization;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

/// <summary>A frequency in Hz as large digits. Each can be changed by itself: with the wheel over it, or after a click with the up and down arrows or a number key.</summary>
public class UiFrequencyReadout : RangeBase
{
    private double[] _edges = []; // the left edge of each digit, the highest first, and the right edge of the last
    private double _top, _bottom;
    private int _wheel;

    static UiFrequencyReadout()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiFrequencyReadout), new FrameworkPropertyMetadata(typeof(UiFrequencyReadout)));
        MaximumProperty.OverrideMetadata(typeof(UiFrequencyReadout), new FrameworkPropertyMetadata(9_999_999_999.0, FrameworkPropertyMetadataOptions.AffectsMeasure));
        ValueProperty.OverrideMetadata(typeof(UiFrequencyReadout), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));
        SmallChangeProperty.OverrideMetadata(typeof(UiFrequencyReadout), new FrameworkPropertyMetadata(1.0));
        LargeChangeProperty.OverrideMetadata(typeof(UiFrequencyReadout), new FrameworkPropertyMetadata(1000.0));
        foreach (var property in new[] { ForegroundProperty, FontFamilyProperty }) property.OverrideMetadata(typeof(UiFrequencyReadout), new FrameworkPropertyMetadata { AffectsRender = true });
        FontSizeProperty.OverrideMetadata(typeof(UiFrequencyReadout), new FrameworkPropertyMetadata { AffectsMeasure = true });
    }

    public static readonly DependencyProperty SecondaryBrushProperty = UiInstrument.SecondaryBrushProperty.AddOwner(typeof(UiFrequencyReadout));
    public static readonly DependencyProperty AccentBrushProperty = UiInstrument.AccentBrushProperty.AddOwner(typeof(UiFrequencyReadout));
    private static readonly DependencyPropertyKey SelectedDigitKey = DependencyProperty.RegisterReadOnly(nameof(SelectedDigit), typeof(int), typeof(UiFrequencyReadout),
        new FrameworkPropertyMetadata(3, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty SelectedDigitProperty = SelectedDigitKey.DependencyProperty;

    /// <summary>The unit and the zeros in front.</summary>
    public Brush? SecondaryBrush { get => (Brush?)GetValue(SecondaryBrushProperty); set => SetValue(SecondaryBrushProperty, value); }
    /// <summary>The line below the digit that the keys change.</summary>
    public Brush? AccentBrush { get => (Brush?)GetValue(AccentBrushProperty); set => SetValue(AccentBrushProperty, value); }
    /// <summary>The digit that the keys change: 0 for 1 Hz, 3 for 1 kHz, 6 for 1 MHz.</summary>
    public int SelectedDigit => (int)GetValue(SelectedDigitProperty);

    /// <summary>As many digits as the highest frequency has.</summary>
    internal int Digits => Math.Clamp((long)Math.Min(Math.Max(Maximum, 1), 1e15), 1, 999_999_999_999_999).ToString(CultureInfo.InvariantCulture).Length;

    internal void Select(int digit) => SetValue(SelectedDigitKey, Math.Clamp(digit, 0, Digits - 1));

    /// <summary>Turns one digit, and those before it when it passes 9 or 0, like a counter.</summary>
    internal void Turn(int digit, int by) => SetCurrentValue(ValueProperty, Math.Clamp(Math.Round(Value) + by * Math.Pow(10, digit), Minimum, Maximum));

    /// <summary>Puts a number in place of the selected digit and goes to the next. Nothing happens when that is out of the range.</summary>
    internal void Type(int number)
    {
        var place = Math.Pow(10, SelectedDigit);
        var old = Math.Floor(Math.Round(Value) / place) % 10;
        var next = Math.Round(Value) + (number - old) * place;
        if (next < Minimum || next > Maximum) return;
        SetCurrentValue(ValueProperty, next);
        Select(SelectedDigit - 1);
    }

    internal int? DigitAt(double x)
    {
        for (var i = 0; i + 1 < _edges.Length; i++) if (x >= _edges[i] && x < _edges[i + 1]) return _edges.Length - 2 - i;
        return null;
    }

    private FormattedText Text(string text, double size, Brush? brush) => new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
        new Typeface(FontFamily, FontStyle, FontWeight, FontStretch), size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    // All digits get the width of the widest, so that they stay in place while the frequency changes.
    private (double Digit, double Dot, double Unit, double Height) Sizes()
    {
        var digits = Enumerable.Range(0, 10).Select(n => Text(n.ToString(CultureInfo.InvariantCulture), FontSize, null)).ToList();
        return (Math.Ceiling(digits.Max(d => d.Width)), Text(".", FontSize, null).Width, Text(" Hz", FontSize * 0.45, null).WidthIncludingTrailingWhitespace + FontSize * 0.1, digits[0].Height);
    }

    protected override Size MeasureOverride(Size constraint)
    {
        base.MeasureOverride(constraint);
        var (digit, dot, unit, height) = Sizes();
        var width = Digits * digit + (Digits - 1) / 3 * dot + unit + Padding.Left + Padding.Right;
        return new Size(Math.Min(width, constraint.Width), Math.Min(height + Padding.Top + Padding.Bottom, constraint.Height));
    }

    protected override void OnRender(DrawingContext context)
    {
        context.DrawRectangle(Background ?? Brushes.Transparent, null, new Rect(RenderSize));
        var (digit, dot, unit, height) = Sizes();
        var count = Digits;
        var text = Math.Round(Math.Clamp(Value, 0, 1e15)).ToString("0", CultureInfo.InvariantCulture).PadLeft(count, '0');
        text = text[^count..];
        var first = text.TakeWhile(c => c == '0').Count();
        var x = Padding.Left;
        (_top, _bottom) = (Padding.Top, Padding.Top + height);
        var edges = new double[count + 1];
        context.PushClip(new RectangleGeometry(new Rect(RenderSize)));
        for (var i = 0; i < count; i++)
        {
            var place = count - 1 - i;
            var isEmpty = i < first && place > 0;
            var figure = Text(text[i].ToString(), FontSize, isEmpty ? SecondaryBrush : Foreground);
            edges[i] = x;
            if (isEmpty) context.PushOpacity(0.45);
            context.DrawText(figure, new Point(x + (digit - figure.Width) / 2, _top));
            if (place == SelectedDigit && IsKeyboardFocused) context.DrawRectangle(AccentBrush, null, new Rect(x + 1, _bottom - 3, digit - 2, 3));
            x += digit;
            if (place % 3 == 0 && place > 0)
            {
                context.DrawText(Text(".", FontSize, isEmpty ? SecondaryBrush : Foreground), new Point(x, _top));
                x += dot;
            }
            if (isEmpty) context.Pop();
        }
        edges[count] = x;
        _edges = edges;
        var small = Text(" Hz", FontSize * 0.45, SecondaryBrush);
        context.DrawText(small, new Point(x + FontSize * 0.1, _top + Text("0", FontSize, null).Baseline - small.Baseline));
        context.Pop();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (DigitAt(e.GetPosition(this).X) is { } digit) Select(digit);
        Focus();
        e.Handled = true;
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (e.Handled || DigitAt(e.GetPosition(this).X) is not { } digit) return;
        _wheel += e.Delta;
        var steps = _wheel / 120;
        _wheel -= steps * 120;
        if (steps != 0) Turn(digit, steps);
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled) return;
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Up: Turn(SelectedDigit, 1); break;
            case Key.Down: Turn(SelectedDigit, -1); break;
            case Key.Left: Select(SelectedDigit + 1); break;
            case Key.Right: Select(SelectedDigit - 1); break;
            case Key.Home: Select(Digits - 1); break;
            case Key.End: Select(0); break;
            case >= Key.D0 and <= Key.D9 when Keyboard.Modifiers == ModifierKeys.None: Type(e.Key - Key.D0); break;
            case >= Key.NumPad0 and <= Key.NumPad9: Type(e.Key - Key.NumPad0); break;
            default: e.Handled = false; break;
        }
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnGotKeyboardFocus(e); InvalidateVisual(); }
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnLostKeyboardFocus(e); InvalidateVisual(); }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(UiFrequencyReadout owner) : RangeBaseAutomationPeer(owner)
    {
        protected override string GetClassNameCore() => nameof(UiFrequencyReadout);
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Spinner;
        protected override string GetNameCore() => base.GetNameCore() is { Length: > 0 } name ? name : UiTexts.Get("Frequency in Hz");
    }
}
