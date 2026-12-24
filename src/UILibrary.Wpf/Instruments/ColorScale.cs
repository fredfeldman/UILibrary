namespace UILibrary.Wpf.Instruments;

/// <summary>The colors for values from low to high, in a <see cref="UiWaterfall"/> or a <see cref="UiHeatMap"/>. Heat, Ocean and Gray get steadily brighter.</summary>
public enum ColorScale
{
    /// <summary>Black, violet, orange and white.</summary>
    Heat,
    /// <summary>Black, blue, turquoise and white.</summary>
    Ocean,
    Gray,
    /// <summary>Black, blue, green, yellow and red, as on many receivers. It shows steps that are not in the values, and some of them look alike to color-blind people.</summary>
    Rainbow,
    /// <summary>Blue, white and red, for values below and above a middle, such as a wanted temperature.</summary>
    Diverging,
}

/// <summary>256 colors for each choice.</summary>
internal static class ColorTable
{
    private static readonly Dictionary<ColorScale, int[]> Tables = new()
    {
        [ColorScale.Heat] = Mix(0x000000, 0x19145A, 0x6E1982, 0xCD3C50, 0xFA961E, 0xFFF096, 0xFFFFFF),
        [ColorScale.Ocean] = Mix(0x000000, 0x001E5A, 0x005AB4, 0x28B4DC, 0xAAF0F0, 0xFFFFFF),
        [ColorScale.Gray] = Mix(0x000000, 0xFFFFFF),
        [ColorScale.Rainbow] = Mix(0x000000, 0x0000FF, 0x00FFFF, 0x00FF00, 0xFFFF00, 0xFF0000),
        [ColorScale.Diverging] = Mix(0x1E46A0, 0x6EA0DC, 0xF0F0F0, 0xE68C64, 0xA01E1E),
    };

    public static int[] Of(ColorScale colors) => Tables[colors];

    private static int[] Mix(params int[] stops)
    {
        var table = new int[256];
        for (var i = 0; i < 256; i++)
        {
            var at = i / 255.0 * (stops.Length - 1);
            var n = Math.Min((int)at, stops.Length - 2);
            int Part(int shift) => (int)Math.Round((stops[n] >> shift & 255) + ((stops[n + 1] >> shift & 255) - (stops[n] >> shift & 255)) * (at - n));
            table[i] = 255 << 24 | Part(16) << 16 | Part(8) << 8 | Part(0);
        }
        return table;
    }
}
