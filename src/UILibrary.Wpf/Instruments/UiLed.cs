using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

public enum LedShape { Round, Square }

/// <summary>Single status lamp with a label. Off is a hollow lamp, so that on and off differ without color.</summary>
public class UiLed : UiInstrument
{
    private static FrameworkPropertyMetadata Meta(object? value, bool measure = false) => new(value,
        FrameworkPropertyMetadataOptions.AffectsRender | (measure ? FrameworkPropertyMetadataOptions.AffectsMeasure : 0), (d, _) => ((UiLed)d).Update());

    public static readonly DependencyProperty IsOnProperty = DependencyProperty.Register(nameof(IsOn), typeof(bool), typeof(UiLed), Meta(false, true));
    public static readonly DependencyProperty HasSignalProperty = DependencyProperty.Register(nameof(HasSignal), typeof(bool), typeof(UiLed), Meta(true, true));
    public static readonly DependencyProperty ToneProperty = DependencyProperty.Register(nameof(Tone), typeof(Tone), typeof(UiLed), Meta(Tone.Success));
    public static readonly DependencyProperty IsBlinkingProperty = DependencyProperty.Register(nameof(IsBlinking), typeof(bool), typeof(UiLed), Meta(false));
    public static readonly DependencyProperty ShapeProperty = DependencyProperty.Register(nameof(Shape), typeof(LedShape), typeof(UiLed), Meta(LedShape.Round));
    public static readonly DependencyProperty LampSizeProperty = DependencyProperty.Register(nameof(LampSize), typeof(double), typeof(UiLed), Meta(14.0, true), v => (double)v is >= 4 and <= 400);
    public static readonly DependencyProperty OnTextProperty = DependencyProperty.Register(nameof(OnText), typeof(string), typeof(UiLed), Meta(UiTexts.Get("On"), true));
    public static readonly DependencyProperty OffTextProperty = DependencyProperty.Register(nameof(OffText), typeof(string), typeof(UiLed), Meta(UiTexts.Get("Off"), true));
    private static readonly DependencyProperty LightProperty = DependencyProperty.Register("Light", typeof(double), typeof(UiLed),
        new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

    static UiLed() => LabelProperty.OverrideMetadata(typeof(UiLed), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    private string _description = UiTexts.Get("Off");

    public UiLed()
    {
        Loaded += (_, _) => Blink();
        Unloaded += (_, _) => Blink();
        IsVisibleChanged += (_, _) => Blink();
    }

    public bool IsOn { get => (bool)GetValue(IsOnProperty); set => SetValue(IsOnProperty, value); }
    /// <summary>False when nobody knows the state. The lamp is then a dashed ring and says "No signal", whatever <see cref="IsOn"/> is.</summary>
    public bool HasSignal { get => (bool)GetValue(HasSignalProperty); set => SetValue(HasSignalProperty, value); }
    public Tone Tone { get => (Tone)GetValue(ToneProperty); set => SetValue(ToneProperty, value); }
    /// <summary>Flashes once a second while on, and draws a ring. When Windows animations are off, there is only the ring.</summary>
    public bool IsBlinking { get => (bool)GetValue(IsBlinkingProperty); set => SetValue(IsBlinkingProperty, value); }
    public LedShape Shape { get => (LedShape)GetValue(ShapeProperty); set => SetValue(ShapeProperty, value); }
    public double LampSize { get => (double)GetValue(LampSizeProperty); set => SetValue(LampSizeProperty, value); }
    /// <summary>State shown after the label, such as "Running". Empty shows none.</summary>
    public string OnText { get => (string)GetValue(OnTextProperty); set => SetValue(OnTextProperty, value); }
    public string OffText { get => (string)GetValue(OffTextProperty); set => SetValue(OffTextProperty, value); }

    internal bool IsAnimated { get; private set; }
    private bool IsLit => IsOn && HasSignal;
    private string StateText => !HasSignal ? UiTexts.Get("No signal") : (IsOn ? OnText : OffText) ?? "";
    private double LampRoom => LampSize + 10;

    public override string Description => (StateText.Length > 0 ? StateText : IsOn ? UiTexts.Get("On") : UiTexts.Get("Off")) + (IsLit && IsBlinking ? ", flashing" : "");

    protected override Size NaturalSize
    {
        get
        {
            var texts = new[] { Text(Label ?? "", FontSize, Foreground), Text(StateText, SmallSize, Foreground) }.Where(t => t.Width > 0).ToArray();
            return new Size(Math.Ceiling(LampRoom + texts.Sum(t => t.WidthIncludingTrailingWhitespace + 8)), Math.Ceiling(Math.Max(LampRoom, texts.Select(t => t.Height).DefaultIfEmpty().Max())));
        }
    }

    private void Update()
    {
        Blink();
        var old = _description;
        _description = Description;
        RaiseDescriptionChanged(old);
    }

    private void Blink()
    {
        var animate = IsLit && IsBlinking && IsLoaded && IsVisible && SystemParameters.ClientAreaAnimation;
        if (animate == IsAnimated) return;
        IsAnimated = animate;
        BeginAnimation(LightProperty, !animate ? null : new DoubleAnimationUsingKeyFrames
        {
            Duration = TimeSpan.FromSeconds(1), RepeatBehavior = RepeatBehavior.Forever,
            KeyFrames = { new DiscreteDoubleKeyFrame(1, TimeSpan.Zero), new DiscreteDoubleKeyFrame(0.25, TimeSpan.FromSeconds(0.6)) },
        });
    }

    protected override void Draw(DrawingContext context, Size size)
    {
        var center = new Point(LampRoom / 2, size.Height / 2);
        var brush = BrushFor(Tone);
        var half = LampSize / 2;
        if (IsLit)
        {
            var light = (double)GetValue(LightProperty);
            context.PushOpacity(0.2 * light);
            Lamp(half + 3.5, brush, null);
            context.Pop();
            context.PushOpacity(light);
            Lamp(half, brush, null);
            context.Pop();
            if (IsBlinking) Lamp(half + 3.5, null, new Pen(brush, 1.5));
        }
        else Lamp(half - 0.75, HasSignal ? TrackBrush : null, new Pen(LineBrush, 1.5) { DashStyle = HasSignal ? DashStyles.Solid : DashStyles.Dash });

        var left = LampRoom + 4;
        foreach (var text in new[] { Text(Label ?? "", FontSize, Foreground, maxWidth: size.Width - left), Text(StateText, SmallSize, SecondaryBrush) })
        {
            if (text.Width <= 0) continue;
            context.DrawText(text, new Point(left, (size.Height - text.Height) / 2));
            left += text.WidthIncludingTrailingWhitespace + 8;
        }

        void Lamp(double r, Brush? fill, Pen? pen)
        {
            if (Shape == LedShape.Round) context.DrawEllipse(fill, pen, center, r, r);
            else context.DrawRoundedRectangle(fill, pen, new Rect(center.X - r, center.Y - r, r * 2, r * 2), 3, 3);
        }
    }
}
