using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace UILibrary.Wpf.Barcodes;

public enum BarcodeKind
{
    /// <summary>Any text in a square. Phones read it.</summary>
    Qr,
    /// <summary>Text of Western Europe in a square. The smallest, for labels on devices.</summary>
    DataMatrix,
    /// <summary>English letters, digits and signs in bars.</summary>
    Code128,
    /// <summary>Capitals, digits and - . $ / + % in bars. Longer than Code 128, for old scanners.</summary>
    Code39,
    /// <summary>The 13 digits on goods in shops.</summary>
    Ean13,
    /// <summary>The 8 digits on small goods.</summary>
    Ean8,
    /// <summary>The 12 digits on goods in North America.</summary>
    UpcA,
}

/// <summary>How much of a QR code may be dirty or damaged. More makes the code larger.</summary>
public enum QrCorrection
{
    /// <summary>About 7 %.</summary>
    Low,
    /// <summary>About 15 %.</summary>
    Medium,
    /// <summary>About 25 %.</summary>
    Quartile,
    /// <summary>About 30 %.</summary>
    High,
}

/// <summary>A text as a barcode, to draw on a page of your own. On screen and in reports, use <see cref="UiBarcode"/>.</summary>
public sealed class Barcode
{
    private readonly bool[,] _cells;

    private Barcode(BarcodeKind kind, string text, bool[,] cells) => (Kind, Text, _cells) = (kind, text, cells);

    public BarcodeKind Kind { get; }
    /// <summary>What a scanner reads. EAN and UPC have their check digit, also when it was left out.</summary>
    public string Text { get; }
    /// <summary>Modules from left to right. A module is the narrowest bar, or one small square.</summary>
    public int Columns => _cells.GetLength(0);
    /// <summary>Modules from top to bottom: 1 for a code of bars.</summary>
    public int Rows => _cells.GetLength(1);
    /// <summary>True for QR and Data Matrix, false for bars.</summary>
    public bool IsSquare => Kind is BarcodeKind.Qr or BarcodeKind.DataMatrix;
    /// <summary>The white border that scanners need, in modules. It is not in <see cref="Columns"/>.</summary>
    public int QuietZone => Kind switch { BarcodeKind.Qr => 4, BarcodeKind.DataMatrix => 2, BarcodeKind.Ean13 => 11, BarcodeKind.Ean8 => 7, BarcodeKind.UpcA => 9, _ => 10 };

    /// <summary>True where the code is black.</summary>
    public bool this[int column, int row] => _cells[column, row];

    /// <exception cref="FormatException">The kind of code cannot hold the text. The message says why, for the user.</exception>
    public static Barcode Create(BarcodeKind kind, string text, QrCorrection correction = QrCorrection.Medium)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length == 0) throw new FormatException("There is no text for the barcode.");
        switch (kind)
        {
            case BarcodeKind.Qr: return new(kind, text, QrWriter.Write(text, correction));
            case BarcodeKind.DataMatrix: return new(kind, text, DataMatrixWriter.Write(text));
            case BarcodeKind.Code128: return new(kind, text, Row(LinearWriter.Code128(text)));
            case BarcodeKind.Code39: return new(kind, text, Row(LinearWriter.Code39(text)));
        }
        var (modules, whole) = kind switch
        {
            BarcodeKind.Ean13 => LinearWriter.Retail(text, 13, "EAN-13"),
            BarcodeKind.Ean8 => LinearWriter.Retail(text, 8, "EAN-8"),
            BarcodeKind.UpcA => LinearWriter.Retail(text, 12, "UPC-A"),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        return new(kind, whole, Row(modules));
    }

    private static bool[,] Row(bool[] modules)
    {
        var cells = new bool[modules.Length, 1];
        for (var i = 0; i < modules.Length; i++) cells[i, 0] = modules[i];
        return cells;
    }

    internal static string CharacterAt(string text, int index) => text[index] < ' ' ? $"U+{(int)text[index]:X4}" : StringInfo.GetNextTextElement(text, index);

    /// <summary>
    /// Draws the code with its white border, as large as fits, in the middle of the area. Bars take the whole height. Sizes are in 1/96 inch.
    /// </summary>
    /// <param name="context">Where to draw, such as in <see cref="Reports.ReportPages.Draw"/>.</param>
    /// <param name="area">The room for the code.</param>
    /// <param name="showText">Writes the text below bars. A square code never has text.</param>
    public void Draw(DrawingContext context, Rect area, bool showText = true)
    {
        ArgumentNullException.ThrowIfNull(context);
        var module = Fit(area.Size);
        if (!(module > 0)) return;
        var size = new Size(Width(module), IsSquare ? Width(module) : area.Height);
        Draw(context, new Rect(area.X + (area.Width - size.Width) / 2, area.Y + (area.Height - size.Height) / 2, size.Width, size.Height), module, showText, false);
    }

    /// <summary>The width with the white border.</summary>
    internal double Width(double module) => (Columns + 2 * QuietZone) * module;

    /// <summary>The largest module for the room. Infinite when both sides are.</summary>
    internal double Fit(Size room) => (IsSquare ? Math.Min(room.Width, room.Height) : room.Width) / (Columns + 2 * QuietZone);

    private bool IsRetail => Kind is BarcodeKind.Ean13 or BarcodeKind.Ean8 or BarcodeKind.UpcA;
    private double LetterSize(double module) => IsRetail ? 11 * module : Math.Clamp(6 * module, 8, 16);

    /// <summary>What bars need above and below them.</summary>
    internal double Extra(double module, bool showText) => 4 * module + (showText ? LetterSize(module) * 1.3 : 0);

    internal void Draw(DrawingContext context, Rect area, double module, bool showText, bool isSharp)
    {
        context.DrawRectangle(Brushes.White, null, area);
        var left = area.X + QuietZone * module;
        // Sharp edges are for the screen. On paper and in pictures they would move the bars.
        var bars = new DrawingGroup();
        if (isSharp) RenderOptions.SetEdgeMode(bars, EdgeMode.Aliased);
        using (var inner = bars.Open())
            inner.DrawGeometry(Brushes.Black, null, IsSquare ? Squares(new Point(left, area.Y + QuietZone * module), module) : Bars(new Point(left, area.Y + 2 * module), module,
                Math.Max(area.Height - Extra(module, showText), 0), showText && IsRetail ? 5 * module : 0));
        context.DrawDrawing(bars);
        if (showText && !IsSquare) DrawText(context, area, left, module);
    }

    private Geometry Squares(Point origin, double module)
    {
        var geometry = new StreamGeometry { FillRule = FillRule.Nonzero };
        using (var target = geometry.Open())
            for (var row = 0; row < Rows; row++)
                foreach (var (start, count) in Runs(row)) Fill(target, new Rect(origin.X + start * module, origin.Y + row * module, count * module, module));
        geometry.Freeze();
        return geometry;
    }

    /// <param name="origin">Top left of the first bar.</param>
    /// <param name="module">Width of the narrowest bar.</param>
    /// <param name="height">Of the bars.</param>
    /// <param name="more">How much longer the bars at both ends and in the middle of EAN and UPC are.</param>
    private Geometry Bars(Point origin, double module, double height, double more)
    {
        var geometry = new StreamGeometry { FillRule = FillRule.Nonzero };
        using (var target = geometry.Open())
            foreach (var (start, count) in Runs(0))
                Fill(target, new Rect(origin.X + start * module, origin.Y, count * module, height + (start < 3 || start >= Columns - 3 || Math.Abs(start - Columns / 2) <= 1 ? more : 0)));
        geometry.Freeze();
        return geometry;
    }

    private IEnumerable<(int Start, int Count)> Runs(int row)
    {
        for (var x = 0; x < Columns; x++)
        {
            if (!_cells[x, row]) continue;
            var start = x;
            while (x < Columns && _cells[x, row]) x++;
            yield return (start, x - start);
        }
    }

    private static void Fill(StreamGeometryContext target, Rect rect)
    {
        target.BeginFigure(rect.TopLeft, true, true);
        target.PolyLineTo([rect.TopRight, rect.BottomRight, rect.BottomLeft], false, false);
    }

    private void DrawText(DrawingContext context, Rect area, double left, double module)
    {
        var size = LetterSize(module);
        var top = area.Bottom - 2 * module - size * 1.3;
        FormattedText Words(string text) => new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), size, Brushes.Black, 1) { MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
        void Put(string text, double center)
        {
            var words = Words(text);
            context.DrawText(words, new Point(center - words.Width / 2, top));
        }
        if (!IsRetail)
        {
            var words = Words(string.Concat(Text.Select(c => c is < ' ' or '\x7F' ? ' ' : c)));
            words.MaxTextWidth = area.Width;
            context.DrawText(words, new Point(area.X + (area.Width - words.Width) / 2 - words.OverhangLeading, top));
            return;
        }
        // Every digit stands below its own bars. EAN-13 and UPC-A have one before the bars.
        var half = Kind == BarcodeKind.Ean8 ? 4 : 6;
        var digits = Kind == BarcodeKind.UpcA ? "0" + Text : Text;
        if (Kind == BarcodeKind.Ean13) Put(digits[..1], left - 5.5 * module);
        if (Kind != BarcodeKind.Ean8) digits = digits[1..];
        for (var i = 0; i < digits.Length; i++) Put(digits[i..(i + 1)], left + (3 + i * 7 + 3.5 + (i < half ? 0 : 5)) * module);
    }
}
