using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;

namespace UILibrary.Wpf.Diagrams;

/// <summary>
/// Writes drawings as DXF of the oldest version in use (R12), which every CAD program reads. One unit is 1 mm. Lines are as thin as the program draws them,
/// colors are the nearest of the numbered ones, and pictures are left out.
/// </summary>
internal sealed class DxfWriter
{
    private const double Millimeter = 25.4 / 96;
    private static readonly (int Index, Color Color)[] Palette = MakePalette();

    private readonly StringBuilder _text = new();
    private readonly double _height;
    private string _layer = "0";

    private DxfWriter(double height) => _height = height;

    /// <param name="size">In units of 1/96 inch.</param>
    public static void Write(IReadOnlyList<DrawnLayer> layers, Size size, Stream target)
    {
        var dxf = new DxfWriter(size.Height);
        // The watermark comes first: it has no transparency here, and would hide what is under it.
        layers = [.. layers.Where(l => l.Drawing.Children.Count > 0).OrderBy(l => l.Name != "Watermark")];
        dxf.Put(0, "SECTION", 2, "HEADER", 9, "$ACADVER", 1, "AC1009", 9, "$EXTMIN", 10, 0.0, 20, 0.0, 30, 0.0,
            9, "$EXTMAX", 10, size.Width * Millimeter, 20, size.Height * Millimeter, 30, 0.0, 0, "ENDSEC");
        dxf.Put(0, "SECTION", 2, "TABLES");
        dxf.Put(0, "TABLE", 2, "LTYPE", 70, 1, 0, "LTYPE", 2, "CONTINUOUS", 70, 0, 3, "Solid line", 72, 65, 73, 0, 40, 0.0, 0, "ENDTAB");
        dxf.Put(0, "TABLE", 2, "LAYER", 70, layers.Count + 1);
        foreach (var name in layers.Select(l => l.Name.ToUpperInvariant()).Prepend("0")) dxf.Put(0, "LAYER", 2, name, 70, 0, 62, 7, 6, "CONTINUOUS");
        dxf.Put(0, "ENDTAB", 0, "TABLE", 2, "STYLE", 70, 1, 0, "STYLE", 2, "TEXT", 70, 0, 40, 0.0, 41, 1.0, 50, 0.0, 71, 0, 42, 2.5, 3, "arial.ttf", 4, "", 0, "ENDTAB", 0, "ENDSEC");
        dxf.Put(0, "SECTION", 2, "ENTITIES");
        foreach (var layer in layers)
        {
            dxf._layer = layer.Name.ToUpperInvariant();
            dxf.Add(layer.Drawing, Matrix.Identity, 1);
        }
        dxf.Put(0, "ENDSEC", 0, "EOF");
        using var writer = new StreamWriter(target, Encoding.ASCII, leaveOpen: true);
        writer.Write(dxf._text);
    }

    private void Add(Drawing drawing, Matrix matrix, double opacity)
    {
        switch (drawing)
        {
            case DrawingGroup group:
                if (group.Transform is { } transform) matrix = transform.Value * matrix;
                foreach (var child in DrawnText.Join(group))
                    if (child is not DrawnText text) Add((Drawing)child, matrix, opacity * group.Opacity);
                    else if (text.Brush is SolidColorBrush brush) Text(text, matrix, ColorOf(brush, opacity * group.Opacity));
                break;
            case GeometryDrawing { Geometry: { } geometry } shape:
                // A dashed line is the second color of a wire, on top of the first.
                var pen = shape.Pen is { Thickness: > 0, Brush: SolidColorBrush } p ? p : null;
                if (pen?.DashStyle?.Dashes is { Count: > 0 }) break;
                if (pen is null && shape.Brush is not SolidColorBrush) break;
                // Flattening leaves out figures without a fill, such as wires.
                var path = PathGeometry.CreateFromGeometry(geometry).Clone();
                foreach (var figure in path.Figures) figure.IsFilled = true;
                foreach (var figure in path.GetFlattenedPathGeometry(0.05, ToleranceType.Absolute).Figures)
                {
                    var points = new List<Point> { figure.StartPoint };
                    foreach (var segment in figure.Segments)
                        if (segment is PolyLineSegment many) points.AddRange(many.Points);
                        else if (segment is LineSegment one) points.Add(one.Point);
                    points = [.. points.Select(matrix.Transform)];
                    if (pen is not null) Lines(points, figure.IsClosed, ColorOf((SolidColorBrush)pen.Brush, opacity));
                    // Of the filled areas, only arrowheads: a fill would hide what is behind it.
                    else if (points.Distinct().Count() == 3 && Blend((SolidColorBrush)shape.Brush, opacity) is var fill && fill.R + fill.G + fill.B < 720) Triangle([.. points.Distinct()], Nearest(fill));
                }
                break;
        }
    }

    private void Lines(List<Point> points, bool isClosed, int color)
    {
        if (points.Count < 2) return;
        if (points.Count == 2)
        {
            Entity("LINE", color);
            At(10, points[0]);
            At(11, points[1]);
            return;
        }
        if (isClosed && points[0] == points[^1]) points.RemoveAt(points.Count - 1);
        Entity("POLYLINE", color);
        Put(66, 1, 10, 0.0, 20, 0.0, 30, 0.0, 70, isClosed ? 1 : 0);
        foreach (var point in points)
        {
            Put(0, "VERTEX", 8, _layer);
            At(10, point);
        }
        Put(0, "SEQEND", 8, _layer);
    }

    private void Triangle(Point[] points, int color)
    {
        Entity("SOLID", color);
        for (var i = 0; i < 4; i++) At(10 + i, points[Math.Min(i, 2)]);
    }

    // Fitted between two points, so that it is as wide as on the drawing with any font.
    private void Text(DrawnText text, Matrix matrix, int color)
    {
        if (text.Characters.Trim() == "") return;
        var (from, to) = (matrix.Transform(text.Start), matrix.Transform(text.Start + new Vector(text.Width, 0)));
        // CAD programs measure the height of capitals.
        var height = matrix.Transform(new Vector(0, text.Size * text.Typeface.CapsHeight)).Length;
        var along = to - from;
        Entity("TEXT", color);
        At(10, from);
        Put(40, height * Millimeter, 1, Escape(text.Characters), 50, Math.Atan2(-along.Y, along.X) * 180 / Math.PI, 7, "TEXT", 72, 5);
        At(11, to);
    }

    private static string Escape(string text)
    {
        var result = new StringBuilder();
        foreach (var c in text)
            if (c == '^') result.Append("^ ");
            else if (c < ' ') result.Append(' ');
            else if (c > '~') result.Append(CultureInfo.InvariantCulture, $"\\U+{(int)c:X4}");
            else result.Append(c);
        // Two percent signs begin a code.
        return result.ToString().Replace("%%", "%%%%%%");
    }

    private void Entity(string kind, int color) => Put(0, kind, 8, _layer, 62, color);

    // Up is positive in CAD drawings.
    private void At(int code, Point point) => Put(code, point.X * Millimeter, code + 10, (_height - point.Y) * Millimeter, code + 20, 0.0);

    private void Put(params object[] pairs)
    {
        for (var i = 0; i < pairs.Length; i += 2)
            _text.Append(((int)pairs[i]).ToString(CultureInfo.InvariantCulture).PadLeft(3)).Append("\r\n")
                .Append(pairs[i + 1] is double number ? number.ToString("0.0###", CultureInfo.InvariantCulture) : Convert.ToString(pairs[i + 1], CultureInfo.InvariantCulture)).Append("\r\n");
    }

    // ---- Colors ----

    private static int ColorOf(SolidColorBrush brush, double opacity) => Nearest(Blend(brush, opacity));

    // As it looks on white paper.
    private static Color Blend(SolidColorBrush brush, double opacity)
    {
        var part = opacity * brush.Opacity * brush.Color.A / 255;
        byte On(byte c) => (byte)Math.Round(255 + (c - 255) * part);
        return Color.FromRgb(On(brush.Color.R), On(brush.Color.G), On(brush.Color.B));
    }

    private static int Nearest(Color color)
    {
        // Without its share of gray, a dull red is still nearer to red than to orange.
        var gray = Math.Min(color.R, Math.Min(color.G, color.B));
        var isGray = Math.Max(color.R, Math.Max(color.G, color.B)) - gray <= 60;
        if (!isGray) color = Color.FromRgb((byte)(color.R - gray), (byte)(color.G - gray), (byte)(color.B - gray));
        return Palette.Where(p => p.Index < 10 == isGray).MinBy(p => Distance(p.Color, color)).Index;
    }

    private static double Distance(Color a, Color c)
    {
        double r = a.R - c.R, g = a.G - c.G, b = a.B - c.B;
        return 2 * r * r + 4 * g * g + 3 * b * b;
    }

    // The numbers mean the same in every CAD program. 7 is black on a white screen and white on a black one. The shades from 10 are every 15 degrees of the color circle.
    private static (int, Color)[] MakePalette()
    {
        List<(int, Color)> all = [(7, Colors.Black), (8, Color.FromRgb(128, 128, 128)), (9, Color.FromRgb(192, 192, 192))];
        for (var hue = 0; hue < 24; hue++)
            foreach (var (shade, value) in new[] { (0, 255.0), (2, 165.0), (4, 127.0) })
            {
                double Part(double offset) => Math.Clamp(Math.Abs((hue * 15 / 60.0 + offset) % 6 - 3) - 1, 0, 1) * value;
                all.Add((10 + hue * 10 + shade, Color.FromRgb((byte)Part(0), (byte)Part(4), (byte)Part(2))));
            }
        return [.. all];
    }
}
