using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace UILibrary.Wpf.Diagrams;

/// <summary>Ready-made watermark texts. An app adds its own to <see cref="UiWiringDiagram.WatermarkTexts"/>.</summary>
public static class WatermarkTexts
{
    public static IReadOnlyList<string> All { get; } =
    [
        "BUSINESS PURPOSE", "CONFIDENTIAL", "PROPRIETARY", "INTERNAL USE ONLY", "DRAFT", "PRELIMINARY", "FOR REVIEW",
        "FOR APPROVAL", "NOT FOR CONSTRUCTION", "AS BUILT", "VOID", "COPY",
    ];
}

/// <summary>How a text and a logo share the page when both are on.</summary>
public enum WatermarkLayout
{
    /// <summary>Both in the middle, the text over the logo.</summary>
    Overlaid,
    /// <summary>The logo above, the text below it.</summary>
    Stacked,
}

/// <summary>The text of a watermark.</summary>
public sealed partial record WatermarkText(string Text)
{
    /// <summary>False hides it and keeps its settings.</summary>
    public bool IsOn { get; init; } = true;
    /// <summary>From 0, invisible, to 1.</summary>
    public double Opacity { get; init; } = 0.2;
    /// <summary>Degrees counterclockwise. Null is along the diagonal of the page, or upright when stacked under a logo.</summary>
    public double? Angle { get; init; }
    /// <summary>Above 0, up to 1 for as large as fits inside the margins. Null chooses a size that suits the page.</summary>
    public double? Size { get; init; }
    /// <summary>Such as "#C23B3B". Null uses the theme's text color.</summary>
    public string? Color { get; init; }

    internal string? WhyInvalid() => Text is null ? UiTexts.Get("The watermark has no text.")
        : Color is { } color && !ColorPattern().IsMatch(color) ? UiTexts.Get("Enter a color such as #C23B3B.")
        : DiagramWatermark.WhyInvalid(Opacity, Angle, Size);

    internal FormattedText Format(Brush? brush) => new(Text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
        new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 100, brush, 1);

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex ColorPattern();
}

/// <summary>The logo of a watermark. It always keeps its proportions.</summary>
public sealed record WatermarkLogo(WatermarkImage Image)
{
    /// <summary>False hides it and keeps its settings.</summary>
    public bool IsOn { get; init; } = true;
    /// <summary>From 0, invisible, to 1.</summary>
    public double Opacity { get; init; } = 0.2;
    /// <summary>Degrees counterclockwise. Null is upright.</summary>
    public double? Angle { get; init; }
    /// <summary>Above 0, up to 1 for as large as fits inside the margins. Null chooses a size that suits the page.</summary>
    public double? Size { get; init; }

    internal string? WhyInvalid() => Image is null ? UiTexts.Get("The logo has no image.") : DiagramWatermark.WhyInvalid(Opacity, Angle, Size);
}

/// <summary>
/// A text, a logo or both behind the drawing, fitted inside the margins. It shows only on a <see cref="DiagramSheet"/>.
/// </summary>
public sealed record DiagramWatermark
{
    public WatermarkText? Text { get; init; }
    public WatermarkLogo? Logo { get; init; }
    public WatermarkLayout Layout { get; init; }

    /// <summary>Where a part goes: its size before turning, its center, and its angle in degrees counterclockwise.</summary>
    internal readonly record struct Placement(Size Size, Point Center, double Angle);

    /// <summary>Places the parts that are on. A part that is off, or an empty text, has no place.</summary>
    internal (Placement? Text, Placement? Logo) PlaceOn(DiagramSheet sheet)
    {
        const double gap = 0.05;
        var frame = sheet.Frame;
        var middle = frame.TopLeft + new Vector(frame.Width, frame.Height) / 2;
        var text = Text is { IsOn: true } t && !string.IsNullOrWhiteSpace(t.Text) ? t : null;
        var logo = Logo is { IsOn: true } ? Logo : null;
        var stacked = Layout == WatermarkLayout.Stacked && text is not null && logo is not null;

        Placement? textPlace = null, logoPlace = null;
        if (logo is not null)
        {
            var natural = new Size(logo.Image.PixelWidth, logo.Image.PixelHeight);
            var (angle, area) = (logo.Angle ?? 0, new Size(frame.Width, frame.Height * (stacked ? 0.65 : 1)));
            logoPlace = new(Scale(natural, Largest(natural, angle, area) * (logo.Size ?? (stacked ? 0.75 : 0.6))), middle, angle);
        }
        if (text is not null)
        {
            var formatted = text.Format(null);
            var natural = new Size(formatted.Width, formatted.Height);
            var angle = text.Angle ?? (stacked ? 0 : Math.Atan2(frame.Height, frame.Width) * 180 / Math.PI);
            var largest = Largest(natural, angle, new Size(frame.Width, frame.Height * (stacked ? 1 - 0.65 - gap : 1)));
            // A short word would otherwise fill the page.
            var suitable = Math.Min(0.9 * largest, (stacked ? 0.15 : 0.25) * Math.Min(frame.Width, frame.Height) / natural.Height);
            textPlace = new(Scale(natural, text.Size * largest ?? suitable), middle, angle);
        }
        if (stacked && textPlace is { } below && logoPlace is { } above)
        {
            double upper = Turned(above.Size, above.Angle).Height, lower = Turned(below.Size, below.Angle).Height, space = frame.Height * gap;
            var top = middle.Y - (upper + space + lower) / 2;
            logoPlace = above with { Center = new Point(middle.X, top + upper / 2) };
            textPlace = below with { Center = new Point(middle.X, top + upper + space + lower / 2) };
        }
        return (textPlace, logoPlace);
    }

    private static double Largest(Size natural, double angle, Size area)
    {
        var turned = Turned(natural, angle);
        return Math.Min(area.Width / turned.Width, area.Height / turned.Height);
    }

    private static Size Scale(Size size, double scale) => new(size.Width * scale, size.Height * scale);

    /// <summary>The upright box around something turned by an angle.</summary>
    internal static Size Turned(Size size, double angle)
    {
        var (sin, cos) = Math.SinCos(angle * Math.PI / 180);
        (sin, cos) = (Math.Abs(sin), Math.Abs(cos));
        return new Size(size.Width * cos + size.Height * sin, size.Width * sin + size.Height * cos);
    }

    internal string? WhyInvalid() => Text?.WhyInvalid() ?? Logo?.WhyInvalid()
        ?? (Enum.IsDefined(Layout) ? null : UiTexts.Get("The watermark has no such layout."));

    internal static string? WhyInvalid(double opacity, double? angle, double? size) =>
        !(opacity is >= 0 and <= 1) ? UiTexts.Get("The opacity must be from 0 to 1.")
        : angle is { } a && !(Math.Abs(a) <= 360) ? UiTexts.Get("The angle must be from -360 to 360 degrees.")
        : size is { } s && !(s is > 0 and <= 1) ? UiTexts.Get("The size must be above 0 and at most 1.")
        : null;
}

/// <summary>
/// A PNG or JPEG for a watermark. It keeps the bytes of the file, so a saved diagram opens anywhere, and never the
/// file's path. Being immutable, one image is shared by every undo step that shows it.
/// </summary>
public sealed class WatermarkImage
{
    public const int MaxBytes = 2 * 1024 * 1024, MaxSide = 4096;

    private readonly byte[] _data;

    private WatermarkImage(byte[] data, BitmapSource bitmap) => (_data, Bitmap) = (data, bitmap);

    public ReadOnlyMemory<byte> Data => _data;
    public int PixelWidth => Bitmap.PixelWidth;
    public int PixelHeight => Bitmap.PixelHeight;
    internal BitmapSource Bitmap { get; }

    /// <exception cref="InvalidDataException">The file is not a PNG or JPEG, or is too large.</exception>
    /// <exception cref="IOException">The file cannot be read.</exception>
    public static WatermarkImage FromFile(string path)
    {
        using var file = File.OpenRead(path);
        if (file.Length > MaxBytes) throw TooManyBytes();
        var data = new byte[file.Length];
        file.ReadExactly(data);
        return FromBytes(data);
    }

    /// <exception cref="InvalidDataException">The data is not a PNG or JPEG, or is too large.</exception>
    public static WatermarkImage FromBytes(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length > MaxBytes) throw TooManyBytes();
        // Read from the header first: a small file can claim a size that would fill the memory when decoded.
        if (ReadSize(bytes, out var isPng) is not { } size) throw new InvalidDataException("The logo is not a PNG or JPEG image.");
        if (size.Width is < 1 or > MaxSide || size.Height is < 1 or > MaxSide)
            throw new InvalidDataException($"The logo is {size.Width} × {size.Height} pixels. The limit is {MaxSide} × {MaxSide}.");

        var data = bytes.ToArray();
        try
        {
            using var stream = new MemoryStream(data, writable: false);
            const BitmapCreateOptions options = BitmapCreateOptions.IgnoreColorProfile;
            BitmapDecoder decoder = isPng ? new PngBitmapDecoder(stream, options, BitmapCacheOption.OnLoad)
                : new JpegBitmapDecoder(stream, options, BitmapCacheOption.OnLoad);
            var bitmap = decoder.Frames[0];
            bitmap.Freeze();
            return new WatermarkImage(data, bitmap);
        }
        // Damaged files surface as many types: FileFormatException, NotSupportedException, COMException and others.
        catch (Exception e) when (e is not OutOfMemoryException) { throw new InvalidDataException("The logo is damaged and cannot be read.", e); }
    }

    private static InvalidDataException TooManyBytes() => new(UiTexts.Fill($"The logo is larger than {MaxBytes / 1024 / 1024} MB."));

    private static (long Width, long Height)? ReadSize(ReadOnlySpan<byte> data, out bool isPng)
    {
        isPng = data.StartsWith((ReadOnlySpan<byte>)[0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);
        if (isPng) return data.Length >= 24 && data.Slice(12, 4).SequenceEqual("IHDR"u8) ? (Read(data[16..], 4), Read(data[20..], 4)) : null;
        if (!data.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8])) return null;
        // JPEG: step over the segments until the frame header, which has the size.
        for (var at = 2; at + 9 <= data.Length && data[at] == 0xFF;)
        {
            var marker = data[at + 1];
            if (marker == 0xFF) { at++; continue; } // padding
            if (marker is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC)) return (Read(data[(at + 7)..], 2), Read(data[(at + 5)..], 2));
            at += 2 + (int)Read(data[(at + 2)..], 2);
        }
        return null;
    }

    private static long Read(ReadOnlySpan<byte> data, int count)
    {
        long value = 0;
        foreach (var b in data[..count]) value = value << 8 | b;
        return value;
    }
}
