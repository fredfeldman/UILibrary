using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.TextFormatting;

namespace UILibrary.Wpf.CodeEditing;

/// <summary>A line made ready for the screen: one row, or several when it is wrapped.</summary>
internal sealed class CodeRows(CodeState state, TextLine[] rows, int[] starts, int length) : IDisposable
{
    public CodeState State => state;
    public int Count => rows.Length;
    public double Width { get; } = rows.Max(r => r.WidthIncludingTrailingWhitespace);
    /// <summary>For the view: whether it is still needed.</summary>
    public int Used;

    public TextLine this[int row] => rows[row];
    public int StartOf(int row) => starts[row];
    public int EndOf(int row) => row + 1 < rows.Length ? starts[row + 1] : length;

    /// <param name="atEnd">Between two rows, take the end of the upper one.</param>
    public int RowOf(int column, bool atEnd)
    {
        var row = rows.Length - 1;
        while (row > 0 && (starts[row] > column || atEnd && starts[row] == column)) row--;
        return row;
    }

    public double XOf(int row, int column) => rows[row].GetDistanceFromCharacterHit(new CharacterHit(Math.Clamp(column, StartOf(row), EndOf(row)), 0));

    public int ColumnAt(int row, double x)
    {
        var hit = rows[row].GetCharacterHitFromDistance(Math.Max(x, 0));
        return Math.Clamp(hit.FirstCharacterIndex + hit.TrailingLength, StartOf(row), EndOf(row));
    }

    public void Dispose()
    {
        foreach (var row in rows) row.Dispose();
    }
}

/// <summary>Makes rows from lines with the text engine of WPF, which knows about tabs, ligatures, emoji and right-to-left scripts.</summary>
internal sealed class CodeFormatter
{
    // Longer rows are of no use, and WPF does not make them.
    private const double Unlimited = 100_000;
    private readonly TextFormatter _formatter;
    private readonly Properties[] _kinds;
    private readonly Paragraph _paragraph;
    private readonly double _width;

    /// <param name="brushes">For each <see cref="CodeKind"/>.</param>
    /// <param name="width">To wrap at, or null.</param>
    public CodeFormatter(Typeface face, double size, Brush[] brushes, TextFormattingMode mode, double pixelsPerDip, int tab, double? width)
    {
        _formatter = TextFormatter.Create(mode);
        _kinds = [.. brushes.Select(b => new Properties(face, size, b, pixelsPerDip))];
        _width = width ?? Unlimited;
        var plain = new Paragraph(_kinds[0], 0, 4 * size, false);
        using var sample = _formatter.FormatLine(new Source("0", [], _kinds), 0, Unlimited, plain, null);
        LetterWidth = Math.Max(sample.WidthIncludingTrailingWhitespace, 1);
        RowHeight = Math.Max(Math.Ceiling(sample.Height), 1);
        Baseline = sample.Baseline;
        _paragraph = new Paragraph(_kinds[0], RowHeight, tab * LetterWidth, width is not null);
    }

    public double RowHeight { get; }
    public double Baseline { get; }
    public double LetterWidth { get; }

    public CodeRows Make(CodeLine line)
    {
        var source = new Source(line.Text, line.Tokens, _kinds);
        var rows = new List<TextLine>(1);
        var starts = new List<int>(1);
        TextLineBreak? left = null;
        for (var at = 0; at <= line.Text.Length;)
        {
            var row = _formatter.FormatLine(source, at, _width, _paragraph, left);
            rows.Add(row);
            starts.Add(at);
            at += Math.Max(row.Length, 1);
            left = row.GetTextLineBreak();
        }
        // The end of the paragraph can come out as a row of its own.
        if (rows.Count > 1 && starts[^1] == line.Text.Length)
        {
            rows[^1].Dispose();
            rows.RemoveAt(rows.Count - 1);
            starts.RemoveAt(starts.Count - 1);
        }
        return new CodeRows(line.Start ?? default, [.. rows], [.. starts], line.Text.Length);
    }

    private sealed class Source(string text, CodeToken[] tokens, Properties[] kinds) : TextSource
    {
        private int _next; // the formatter asks from left to right, most of the time

        public override TextRun GetTextRun(int at)
        {
            if (at >= text.Length) return new TextEndOfParagraph(1);
            if (_next > 0 && tokens[_next - 1].End > at) _next = 0;
            while (_next < tokens.Length && tokens[_next].End <= at) _next++;
            var (end, kind) = _next == tokens.Length ? (text.Length, CodeKind.Text) : tokens[_next].Start > at ? (tokens[_next].Start, CodeKind.Text) : (tokens[_next].End, tokens[_next].Kind);
            return new TextCharacters(text, at, end - at, kinds[(int)kind]);
        }

        public override TextSpan<CultureSpecificCharacterBufferRange> GetPrecedingText(int limit)
        {
            var before = new CharacterBufferRange(text, 0, Math.Min(limit, text.Length));
            return new(before.Length, new CultureSpecificCharacterBufferRange(CultureInfo.InvariantCulture, before));
        }

        public override int GetTextEffectCharacterIndexFromTextSourceCharacterIndex(int index) => index;
    }

    private sealed class Properties : TextRunProperties
    {
        private readonly Brush _brush;

        public Properties(Typeface face, double size, Brush brush, double pixelsPerDip) => (Typeface, FontRenderingEmSize, _brush, PixelsPerDip) = (face, size, brush, pixelsPerDip);

        public override Typeface Typeface { get; }
        public override double FontRenderingEmSize { get; }
        public override double FontHintingEmSize => FontRenderingEmSize;
        public override TextDecorationCollection? TextDecorations => null;
        public override Brush ForegroundBrush => _brush;
        public override Brush? BackgroundBrush => null;
        public override CultureInfo CultureInfo => CultureInfo.InvariantCulture;
        public override TextEffectCollection? TextEffects => null;
    }

    private sealed class Paragraph(TextRunProperties text, double height, double tab, bool wraps) : TextParagraphProperties
    {
        public override FlowDirection FlowDirection => FlowDirection.LeftToRight;
        public override TextAlignment TextAlignment => TextAlignment.Left;
        public override double LineHeight => height;
        public override bool FirstLineInParagraph => false;
        public override TextRunProperties DefaultTextRunProperties => text;
        public override TextWrapping TextWrapping => wraps ? TextWrapping.Wrap : TextWrapping.NoWrap;
        public override TextMarkerProperties? TextMarkerProperties => null;
        public override double Indent => 0;
        public override double DefaultIncrementalTab => tab;
    }
}
