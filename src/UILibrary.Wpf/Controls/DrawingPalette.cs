using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace UILibrary.Wpf.Controls;

/// <summary>The colors and the font of a drawing that is shown on screen and printed by the same code.</summary>
/// <param name="Plate">Background.</param>
public sealed record DrawingPalette(Brush Plate, Brush Line, Brush Fill, Brush Text, Brush Muted, Brush Accent, Brush Danger, FontFamily Font)
{
    /// <summary>Black on white, for print.</summary>
    public static DrawingPalette Paper { get; } = new(Brushes.White, Brushes.Black, Frozen(0xF1, 0xF2, 0xF5), Brushes.Black,
        Brushes.DimGray, Brushes.Black, Brushes.Firebrick, new FontFamily("Segoe UI"));

    /// <summary>The colors of the theme that an element has now.</summary>
    public static DrawingPalette Of(FrameworkElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        Brush Theme(string name) => element.TryFindResource("Ui.Brush." + name) as Brush ?? Brushes.Gray;
        return new(Theme("Surface"), Theme("TextSecondary"), Theme("Control"), Theme("Text"), Theme("TextMuted"), Theme("AccentText"), Theme("Danger"), TextElement.GetFontFamily(element));
    }

    private static readonly DependencyProperty RepaintProperty = DependencyProperty.RegisterAttached(
        "Repaint", typeof(Brush), typeof(DrawingPalette), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Draws an element again when its theme or accent changes, for one that takes its colors with <see cref="Of"/>.</summary>
    internal static void RepaintWithTheme(FrameworkElement element) => element.SetResourceReference(RepaintProperty, "Ui.Brush.AccentText");

    private static SolidColorBrush Frozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}
