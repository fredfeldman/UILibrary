using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Theming;

namespace UILibrary.Wpf.Planning;

/// <summary>The colors and the font of a plan, so that the same code draws it on screen and on paper.</summary>
internal sealed class PlanInk(Func<string, Brush?> find, FontFamily font, double dpi)
{
    private const double Size = 13;
    private readonly Dictionary<string, Brush> _brushes = [];

    public FontFamily Font { get; } = font;

    public static PlanInk Of(FrameworkElement element) => new(k => element.TryFindResource(k) as Brush, TextElement.GetFontFamily(element), VisualTreeHelper.GetDpi(element).PixelsPerDip);

    /// <summary>Dark on white, whatever the theme on screen is.</summary>
    public static PlanInk Paper()
    {
        var palette = new ResourceDictionary { Source = ThemeManager.Get(ThemeManager.Print).Palette };
        return new(k => palette[k] as Brush, new FontFamily("Segoe UI"), 1);
    }

    /// <param name="name">Without "Ui.Brush.".</param>
    public Brush this[string name] => _brushes.TryGetValue(name, out var brush) ? brush : _brushes[name] = find("Ui.Brush." + name) ?? Brushes.Gray;

    /// <summary>The strong color of a tone, for bars and edges.</summary>
    public Brush Strong(Tone tone) => this[tone switch { Tone.Accent => "Accent", Tone.Neutral => "TextMuted", _ => tone.ToString() }];
    /// <summary>The pale color of a tone, behind text.</summary>
    public Brush Pale(Tone tone) => this[tone == Tone.Neutral ? "Control" : tone + "Subtle"];

    public FormattedText Text(string text, string brush = "Text", bool bold = false, double size = Size, double width = 0, int lines = 1)
    {
        var made = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface(Font, FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), size, this[brush], dpi)
            { MaxLineCount = lines, Trimming = TextTrimming.CharacterEllipsis };
        if (width > 0) made.MaxTextWidth = width;
        return made;
    }

    public static Geometry Path(bool closed, params ReadOnlySpan<Point> points)
    {
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            g.BeginFigure(points[0], closed, closed);
            foreach (var point in points[1..]) g.LineTo(point, true, true);
        }
        geometry.Freeze();
        return geometry;
    }

    /// <summary>The head of an arrow that ends at <paramref name="at"/>.</summary>
    public static Geometry Arrow(Point at, Vector direction)
    {
        direction.Normalize();
        var side = new Vector(-direction.Y, direction.X);
        return Path(true, at, at - direction * 8 + side * 4, at - direction * 8 - side * 4);
    }
}
