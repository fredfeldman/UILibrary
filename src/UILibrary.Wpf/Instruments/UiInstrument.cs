using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>Base of the gauges, indicators and charts. They draw themselves, with brushes the theme's style supplies.</summary>
public abstract class UiInstrument : Control
{
    static UiInstrument()
    {
        // One default style serves every instrument.
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiInstrument), new FrameworkPropertyMetadata(typeof(UiInstrument)));
        FocusableProperty.OverrideMetadata(typeof(UiInstrument), new FrameworkPropertyMetadata(false));
        foreach (var property in new[] { ForegroundProperty, FontSizeProperty, FontFamilyProperty })
            property.OverrideMetadata(typeof(UiInstrument), new FrameworkPropertyMetadata { AffectsRender = true });
    }

    private static DependencyProperty Drawn<T>(string name, T value) => DependencyProperty.Register(name, typeof(T), typeof(UiInstrument),
        new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LabelProperty = Drawn<string?>(nameof(Label), null);
    public static readonly DependencyProperty SecondaryBrushProperty = Drawn<Brush?>(nameof(SecondaryBrush), Brushes.Gray);
    public static readonly DependencyProperty LineBrushProperty = Drawn<Brush?>(nameof(LineBrush), Brushes.Gray);
    public static readonly DependencyProperty TrackBrushProperty = Drawn<Brush?>(nameof(TrackBrush), Brushes.LightGray);
    public static readonly DependencyProperty AccentBrushProperty = Drawn<Brush?>(nameof(AccentBrush), Brushes.SteelBlue);
    public static readonly DependencyProperty SuccessBrushProperty = Drawn<Brush?>(nameof(SuccessBrush), Brushes.Green);
    public static readonly DependencyProperty WarningBrushProperty = Drawn<Brush?>(nameof(WarningBrush), Brushes.Orange);
    public static readonly DependencyProperty DangerBrushProperty = Drawn<Brush?>(nameof(DangerBrush), Brushes.Red);

    /// <summary>What is measured, such as "Suction pressure". Also the name screen readers use.</summary>
    public string? Label { get => (string?)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public Brush? SecondaryBrush { get => (Brush?)GetValue(SecondaryBrushProperty); set => SetValue(SecondaryBrushProperty, value); }
    public Brush? LineBrush { get => (Brush?)GetValue(LineBrushProperty); set => SetValue(LineBrushProperty, value); }
    public Brush? TrackBrush { get => (Brush?)GetValue(TrackBrushProperty); set => SetValue(TrackBrushProperty, value); }
    public Brush? AccentBrush { get => (Brush?)GetValue(AccentBrushProperty); set => SetValue(AccentBrushProperty, value); }
    public Brush? SuccessBrush { get => (Brush?)GetValue(SuccessBrushProperty); set => SetValue(SuccessBrushProperty, value); }
    public Brush? WarningBrush { get => (Brush?)GetValue(WarningBrushProperty); set => SetValue(WarningBrushProperty, value); }
    public Brush? DangerBrush { get => (Brush?)GetValue(DangerBrushProperty); set => SetValue(DangerBrushProperty, value); }

    /// <summary>The reading and its state in words, for screen readers.</summary>
    public abstract string Description { get; }

    /// <summary>The size taken when the parent leaves it open.</summary>
    protected abstract Size NaturalSize { get; }

    protected abstract void Draw(DrawingContext context, Size size);

    protected override Size MeasureOverride(Size constraint)
    {
        var natural = NaturalSize;
        base.MeasureOverride(constraint);
        return new Size(Math.Min(natural.Width, constraint.Width), Math.Min(natural.Height, constraint.Height));
    }

    protected override void OnRender(DrawingContext context)
    {
        context.DrawRectangle(Background ?? Brushes.Transparent, null, new Rect(RenderSize));
        if (RenderSize.Width < 8 || RenderSize.Height < 8) return;
        context.PushClip(new RectangleGeometry(new Rect(RenderSize)));
        Draw(context, RenderSize);
        context.Pop();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    /// <summary>The description may be another one now.</summary>
    internal event Action? DescriptionChanged;

    private protected void TellDescriptionChanged() => DescriptionChanged?.Invoke();

    protected void RaiseDescriptionChanged(string old)
    {
        TellDescriptionChanged();
        if (UIElementAutomationPeer.FromElement(this) is { } peer && Description is var now && now != old)
            peer.RaisePropertyChangedEvent(ValuePatternIdentifiers.ValueProperty, old, now);
    }

    internal double SmallSize => Math.Max(FontSize - 2, 8);

    internal Brush? BrushFor(Tone tone) => tone switch
    {
        Tone.Accent => AccentBrush, Tone.Success => SuccessBrush, Tone.Warning => WarningBrush, Tone.Danger => DangerBrush, _ => SecondaryBrush,
    };

    internal FormattedText Text(string text, double size, Brush? brush, bool bold = false, double maxWidth = double.PositiveInfinity)
    {
        var formatted = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface(FontFamily, FontStyle, bold ? FontWeights.SemiBold : FontWeight, FontStretch), size, brush,
            VisualTreeHelper.GetDpi(this).PixelsPerDip) { MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
        if (maxWidth < 1e6) formatted.MaxTextWidth = Math.Max(maxWidth, 1);
        return formatted;
    }

    /// <summary>A state mark and its words. The mark's shape differs per tone, so that color is never the only sign.</summary>
    internal double DrawState(DrawingContext context, Tone tone, string text, Point left, double maxWidth)
    {
        var formatted = Text(text.Length > 0 ? text : " ", SmallSize, Foreground, maxWidth: maxWidth - 14); // no words have no height
        DrawToneMark(context, tone, new Point(left.X + 5, left.Y + formatted.Height / 2));
        context.DrawText(formatted, new Point(left.X + 14, left.Y));
        return 14 + formatted.Width;
    }

    internal double StateWidth(string text) => 14 + Text(text, SmallSize, Foreground).Width;

    private void DrawToneMark(DrawingContext context, Tone tone, Point c)
    {
        var brush = BrushFor(tone);
        switch (tone)
        {
            case Tone.Warning: context.DrawGeometry(brush, null, Polygon(new(c.X, c.Y - 4.5), new(c.X + 5, c.Y + 4), new(c.X - 5, c.Y + 4))); break;
            case Tone.Danger: context.DrawGeometry(brush, null, Polygon(new(c.X, c.Y - 5), new(c.X + 5, c.Y), new(c.X, c.Y + 5), new(c.X - 5, c.Y))); break;
            case Tone.Neutral: context.DrawEllipse(null, new Pen(brush, 1.5), c, 3.5, 3.5); break;
            default: context.DrawEllipse(brush, null, c, 4, 4); break;
        }
    }

    /// <summary>Black or white, whichever shows better on the color.</summary>
    internal static Brush InkOn(Color c)
    {
        static double Part(byte b) { var v = b / 255.0; return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
        return 0.2126 * Part(c.R) + 0.7152 * Part(c.G) + 0.0722 * Part(c.B) > 0.179 ? Brushes.Black : Brushes.White;
    }

    internal static Geometry Polygon(params Point[] points)
    {
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            g.BeginFigure(points[0], true, true);
            g.PolyLineTo(points[1..], true, false);
        }
        geometry.Freeze();
        return geometry;
    }

    private sealed class Peer(UiInstrument owner) : FrameworkElementAutomationPeer(owner), IValueProvider
    {
        private UiInstrument Instrument => (UiInstrument)Owner;
        public bool IsReadOnly => true;
        public string Value => Instrument.Description;
        public void SetValue(string value) => throw new InvalidOperationException("Instruments only show values.");
        public override object? GetPattern(PatternInterface pattern) => pattern == PatternInterface.Value ? this : base.GetPattern(pattern);
        protected override string GetClassNameCore() => Instrument.GetType().Name;
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Custom;
        protected override string GetLocalizedControlTypeCore() => "instrument";
        protected override string GetNameCore() => base.GetNameCore() is { Length: > 0 } name ? name : Instrument.Label ?? "";
    }
}
