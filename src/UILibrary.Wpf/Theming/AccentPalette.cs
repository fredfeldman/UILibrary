using System.Windows;
using System.Windows.Media;

namespace UILibrary.Wpf.Theming;

/// <summary>Derives the accent family of palette brushes from a single color.</summary>
internal static class AccentPalette
{
    private const double MinimumTextContrast = 4.5;
    internal const double HighTextContrast = 7;
    private const double SelectionContrast = 9.5; // leaves enough for the pointer on a selected row
    // White reads better than black on saturated mid-tones even where black scores slightly higher.
    private const double MinimumWhiteContrast = 4;

    /// <summary>What accent-colored text can stand on, as <c>Ui.Brush.*</c> keys.</summary>
    internal static readonly string[] Surfaces = ["Window", "Surface", "SurfaceRaised", "TableHeader", "Field"];

    public static ResourceDictionary Create(Color accent, ResourceDictionary palette)
    {
        accent.A = 255;
        var isDark = palette["Ui.IsDark"] is true;
        var isHighContrast = palette["Ui.IsHighContrast"] is true;
        var least = isHighContrast ? HighTextContrast : MinimumTextContrast;
        var surfaces = Surfaces.Select(s => ((SolidColorBrush)palette["Ui.Brush." + s]).Color).ToArray();
        var towards = isDark ? Colors.White : Colors.Black;

        var text = accent;
        for (var step = 1; step <= 20 && surfaces.Min(s => Contrast(text, s)) < least; step++)
            text = Mix(accent, towards, step / 20.0);

        var (subtle, selected) = isDark ? ((byte)0x33, (byte)0x40) : ((byte)0x26, (byte)0x33);
        if (isHighContrast)
        {
            // Also as a fill the accent has to stand out from the window, and the selection as far as the text on it allows.
            accent = text;
            var words = ((SolidColorBrush)palette["Ui.Brush.Text"]).Color;
            selected = 0x80;
            while (selected > 0x20 && surfaces.Min(s => Contrast(words, Mix(s, accent, selected / 255.0))) < SelectionContrast) selected--;
            subtle = selected;
        }

        return new ResourceDictionary
        {
            ["Ui.Brush.Accent"] = Brush(accent),
            ["Ui.Brush.AccentText"] = Brush(text),
            ["Ui.Brush.AccentSubtle"] = Brush(WithAlpha(accent, subtle)),
            ["Ui.Brush.Selected"] = Brush(WithAlpha(accent, selected)),
            ["Ui.Brush.SelectedRow"] = Brush(WithAlpha(accent, selected)),
            ["Ui.Brush.OnAccent"] = Brush(
                Contrast(Colors.White, accent) >= (isHighContrast ? HighTextContrast : MinimumWhiteContrast) ? Colors.White : Colors.Black),
        };
    }

    internal static double Contrast(Color a, Color b)
    {
        double la = Luminance(a), lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    private static double Luminance(Color c)
    {
        static double Linear(byte v)
        {
            var s = v / 255.0;
            return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);
    }

    private static Color Mix(Color a, Color b, double t) => Color.FromRgb(
        (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    private static Color WithAlpha(Color c, byte alpha) => Color.FromArgb(alpha, c.R, c.G, c.B);

    private static SolidColorBrush Brush(Color c)
    {
        var brush = new SolidColorBrush(c);
        brush.Freeze();
        return brush;
    }
}
