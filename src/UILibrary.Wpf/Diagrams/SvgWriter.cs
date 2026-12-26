using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;
using System.Xml.Linq;

namespace UILibrary.Wpf.Diagrams;

/// <summary>Writes drawings as SVG, with lines as lines and texts as texts.</summary>
internal sealed partial class SvgWriter
{
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private int _clips;

    /// <param name="size">In units of 1/96 inch.</param>
    public static void Write(IReadOnlyList<DrawnLayer> layers, Size size, string title, Stream target)
    {
        var writer = new SvgWriter();
        static string Millimeters(double units) => Number(units / 96 * 25.4) + "mm";
        var root = new XElement(Svg + "svg", new XAttribute("width", Millimeters(size.Width)), new XAttribute("height", Millimeters(size.Height)),
            new XAttribute("viewBox", $"0 0 {Number(size.Width)} {Number(size.Height)}"), new XElement(Svg + "title", Clean(title)),
            new XElement(Svg + "rect", new XAttribute("width", "100%"), new XAttribute("height", "100%"), new XAttribute("fill", "#ffffff")));
        foreach (var layer in layers.Where(l => l.Drawing.Children.Count > 0))
        {
            var group = new XElement(Svg + "g", new XAttribute("id", layer.Name));
            writer.Add(group, layer.Drawing);
            root.Add(group);
        }
        using var xml = XmlWriter.Create(target, new XmlWriterSettings { Indent = true, CloseOutput = false });
        new XDocument(root).Save(xml);
    }

    private void Add(XElement parent, Drawing drawing)
    {
        switch (drawing)
        {
            case DrawingGroup group:
                var inner = parent;
                if (group.ClipGeometry is { } clip)
                {
                    var id = "clip" + ++_clips;
                    inner.Add(new XElement(Svg + "clipPath", new XAttribute("id", id), Shape(clip)));
                    inner = Nested(inner, new XAttribute("clip-path", $"url(#{id})"));
                }
                if (group.Opacity < 1) inner = Nested(inner, new XAttribute("opacity", Number(group.Opacity)));
                if (group.Transform is { Value: { IsIdentity: false } m }) inner = Nested(inner, new XAttribute("transform", Matrix(m)));
                foreach (var child in DrawnText.Join(group))
                    if (child is DrawnText text) inner.Add(Text(text));
                    else Add(inner, (Drawing)child);
                break;
            case GeometryDrawing { Geometry: { } geometry } shape:
                var path = Shape(geometry);
                path.Add(Color("fill", shape.Brush));
                if (shape.Pen is { Thickness: > 0, Brush: not null } pen)
                {
                    path.Add(Color("stroke", pen.Brush), new XAttribute("stroke-width", Number(pen.Thickness)));
                    if (pen.LineJoin == PenLineJoin.Round) path.Add(new XAttribute("stroke-linejoin", "round"));
                    if (pen.StartLineCap == PenLineCap.Round) path.Add(new XAttribute("stroke-linecap", "round"));
                    if (pen.DashStyle is { Dashes.Count: > 0 } dash) path.Add(new XAttribute("stroke-dasharray", string.Join(" ", dash.Dashes.Select(d => Number(d * pen.Thickness)))));
                }
                parent.Add(path);
                break;
            case ImageDrawing { ImageSource: BitmapSource picture, Rect: var at }:
                using (var data = new MemoryStream())
                {
                    new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } }.Save(data);
                    parent.Add(new XElement(Svg + "image", new XAttribute("x", Number(at.X)), new XAttribute("y", Number(at.Y)), new XAttribute("width", Number(at.Width)), new XAttribute("height", Number(at.Height)),
                        new XAttribute("preserveAspectRatio", "none"), new XAttribute("href", "data:image/png;base64," + Convert.ToBase64String(data.ToArray()))));
                }
                break;
        }
    }

    private static XElement Nested(XElement parent, XAttribute with)
    {
        var group = new XElement(Svg + "g", with);
        parent.Add(group);
        return group;
    }

    private static XElement Shape(Geometry geometry)
    {
        var path = PathGeometry.CreateFromGeometry(geometry);
        // The path language is the same, but for the fill rule in front.
        var data = path.ToString(CultureInfo.InvariantCulture);
        if (data.StartsWith("F0", StringComparison.Ordinal) || data.StartsWith("F1", StringComparison.Ordinal)) data = data[2..];
        var shape = new XElement(Svg + "path", new XAttribute("d", Long().Replace(data, m => Number(double.Parse(m.Value, CultureInfo.InvariantCulture)))));
        if (path.FillRule == FillRule.EvenOdd) shape.Add(new XAttribute("fill-rule", "evenodd"));
        return shape;
    }

    private static XElement Text(DrawnText run)
    {
        var typeface = run.Typeface;
        if (!typeface.FamilyNames.TryGetValue(CultureInfo.GetCultureInfo("en-US"), out var family)) family = typeface.FamilyNames.Values.First();
        var text = new XElement(Svg + "text", new XAttribute("x", Number(run.Start.X)), new XAttribute("y", Number(run.Start.Y)),
            new XAttribute("font-family", $"'{family.Replace("'", "")}', 'Segoe UI', Arial, sans-serif"), new XAttribute("font-size", Number(run.Size)),
            new XAttribute(XNamespace.Xml + "space", "preserve"), Color("fill", run.Brush));
        if (typeface.Weight != FontWeights.Normal) text.Add(new XAttribute("font-weight", typeface.Weight.ToOpenTypeWeight()));
        if (typeface.Style != FontStyles.Normal) text.Add(new XAttribute("font-style", "italic"));
        var characters = Clean(run.Characters);
        // The same width with another font, so that a text stays in its box.
        if (characters.Length > 1 && run.Width > 0) text.Add(new XAttribute("textLength", Number(run.Width)), new XAttribute("lengthAdjust", "spacingAndGlyphs"));
        text.Add(characters);
        return text;
    }

    private static IEnumerable<XAttribute> Color(string name, Brush? brush)
    {
        if (brush is not SolidColorBrush { Color: var c } solid || c.A == 0)
        {
            yield return new XAttribute(name, "none");
            yield break;
        }
        yield return new XAttribute(name, $"#{c.R:x2}{c.G:x2}{c.B:x2}");
        if (c.A / 255.0 * solid.Opacity is < 1 and var opacity) yield return new XAttribute(name + "-opacity", Number(opacity));
    }

    private static string Matrix(Matrix m) => m is { M11: 1, M12: 0, M21: 0, M22: 1 } ? $"translate({Number(m.OffsetX)} {Number(m.OffsetY)})"
        : $"matrix({string.Join(" ", new[] { m.M11, m.M12, m.M21, m.M22 }.Select(v => v.ToString("0.######", CultureInfo.InvariantCulture)))} {Number(m.OffsetX)} {Number(m.OffsetY)})";

    private static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
    // XML cannot hold control characters.
    private static string Clean(string text) => string.Concat(text.Where(c => c >= ' ' && c is not ('\uFFFE' or '\uFFFF')));

    [GeneratedRegex(@"-?\d*\.\d+(E[-+]?\d+)?|-?\d+E[-+]?\d+")]
    private static partial Regex Long();
}

/// <summary>A part of a drawing that a program for drawings can show or hide by itself.</summary>
internal sealed record DrawnLayer(string Name, DrawingGroup Drawing);

/// <summary>A piece of text on one line.</summary>
/// <param name="Start">The left end of the baseline.</param>
internal sealed record DrawnText(string Characters, Point Start, double Width, double Size, GlyphTypeface Typeface, Brush Brush)
{
    /// <summary>The children of a group. WPF draws "-K1" as "-" and "K1"; those are joined here, so that a tag can be found in the file.</summary>
    public static IEnumerable<object> Join(DrawingGroup group)
    {
        DrawnText? last = null;
        foreach (var child in group.Children)
        {
            if (child is GlyphRunDrawing { GlyphRun: { Characters: { } characters } run } drawing)
            {
                var width = run.AdvanceWidths.Sum();
                var next = new DrawnText(string.Concat(characters), run.BaselineOrigin - new Vector(run.BidiLevel % 2 == 1 ? width : 0, 0), width, run.FontRenderingEmSize, run.GlyphTypeface, drawing.ForegroundBrush);
                if (last is not null && run.BidiLevel % 2 == 0 && last.Typeface.Equals(next.Typeface) && last.Brush == next.Brush && last.Size == next.Size
                    && Math.Abs(last.Start.Y - next.Start.Y) < 0.01 && Math.Abs(last.Start.X + last.Width - next.Start.X) < 0.05)
                {
                    last = last with { Characters = last.Characters + next.Characters, Width = last.Width + next.Width };
                    continue;
                }
                if (last is not null) yield return last;
                last = next;
                continue;
            }
            if (last is not null) yield return last;
            last = null;
            yield return child;
        }
        if (last is not null) yield return last;
    }
}
