using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;

namespace UILibrary.Wpf.Diagrams;

/// <summary>A block of text on a drawing, such as a comment. It is not a device: no wire ends at it, and it is in no list.</summary>
/// <param name="Text">One or more lines.</param>
/// <param name="Position">Top-left corner, in diagram units.</param>
public sealed record DiagramText(string Id, string Text, Point Position)
{
    public const double MinFontSize = 4, MaxFontSize = 200, MinWidth = 20, MaxWidth = 5000;
    public const int MaxLength = 4000;
    internal const double PaddingX = 6, PaddingY = 4;

    // The checks measure texts as well as the drawing, so the font is fixed instead of taken from the theme.
    internal static readonly FontFamily Font = new("Segoe UI");
    private static readonly ConditionalWeakTable<DiagramText, StrongBox<Size>> Sizes = new();

    public double FontSize { get; init; } = 12;
    /// <summary>Lines longer than this wrap. Null makes the block as wide as its longest line.</summary>
    public double? Width { get; init; }
    public bool IsBold { get; init; }
    /// <summary>Draws a box around the text, and covers what is behind it.</summary>
    public bool HasFrame { get; init; }

    public Rect Bounds => new(Position, Sizes.GetValue(this, t =>
    {
        var text = t.Format(null);
        return new(new Size(t.Width ?? Math.Ceiling(text.Width) + 2 * PaddingX, Math.Ceiling(text.Height) + 2 * PaddingY));
    }).Value);

    internal FormattedText Format(Brush? brush)
    {
        var text = new FormattedText(Text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(Font, FontStyles.Normal, IsBold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), FontSize, brush, 1);
        if (Width is { } width) text.MaxTextWidth = width - 2 * PaddingX;
        return text;
    }

    /// <summary>The start of the text, to name it in a message.</summary>
    internal string Summary => Text.Trim().Split('\n')[0].Trim() is var line && line.Length > 24 ? $"\"{line[..24].TrimEnd()}…\"" : $"\"{line}\"";

    internal string? WhyInvalid() =>
        string.IsNullOrWhiteSpace(Text) ? UiTexts.Get("The text is empty.")
        : Text.Length > MaxLength ? UiTexts.Fill($"A text has at most {MaxLength} characters.")
        : !double.IsFinite(Position.X) || !double.IsFinite(Position.Y) ? UiTexts.Get("The position of the text is not valid.")
        : !(FontSize is >= MinFontSize and <= MaxFontSize) ? UiTexts.Fill($"The size of a text is {MinFontSize} to {MaxFontSize}.")
        : Width is { } width && !(width is >= MinWidth and <= MaxWidth) ? UiTexts.Fill($"The width of a text is {MinWidth} to {MaxWidth}.")
        : null;
}
