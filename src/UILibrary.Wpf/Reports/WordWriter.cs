using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;
using System.Xml.Linq;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Theming;

namespace UILibrary.Wpf.Reports;

/// <summary>Writes a Word document of headings, paragraphs, tables and pictures. Word makes the pages itself, so its user can change everything.</summary>
internal sealed class WordWriter
{
    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main", R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships",
        Drawing = "http://schemas.openxmlformats.org/drawingml/2006/main", Placed = "http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing", Pic = "http://schemas.openxmlformats.org/drawingml/2006/picture",
        Package = "http://schemas.openxmlformats.org/package/2006/relationships", Types = "http://schemas.openxmlformats.org/package/2006/content-types",
        Core = "http://schemas.openxmlformats.org/package/2006/metadata/core-properties", Dublin = "http://purl.org/dc/elements/1.1/", Terms = "http://purl.org/dc/terms/", Schema = "http://www.w3.org/2001/XMLSchema-instance";
    private const string Office = "application/vnd.openxmlformats-officedocument.wordprocessingml.";
    // Twips are 1/20 point. Pictures are measured in 1/914400 inch.
    private const double TwipsPerDip = 15, TwipsPerMillimeter = 1440 / 25.4, EmuPerDip = 9525;
    private const string Line = "C4C4C4", Shade = "F0F0F0", Muted = "555555";

    private readonly List<object> _body = [];
    private readonly List<byte[]> _pictures = [];
    private readonly string? _title;
    private readonly PaperSize _paper;
    private readonly bool _isWide;
    private readonly SheetMargins _margins;
    private readonly StackPanel _host = new();
    private readonly TextBlock _plain = new();
    private readonly Size _room;
    private bool _breaks;

    /// <summary>The page without its margins, in 1/96 inch.</summary>
    public static Size Room(PaperSize paper, SheetOrientation orientation, SheetMargins margins)
    {
        var (width, height) = Sides(paper, orientation == SheetOrientation.Landscape);
        return new Size(Math.Max(1, width - margins.Left - margins.Right) / 25.4 * 96, Math.Max(1, height - margins.Top - margins.Bottom) / 25.4 * 96);
    }

    private static (double Width, double Height) Sides(PaperSize paper, bool isWide)
    {
        var (a, b) = (paper.WidthInMillimeters, paper.HeightInMillimeters);
        return isWide ? (Math.Max(a, b), Math.Min(a, b)) : (Math.Min(a, b), Math.Max(a, b));
    }

    public WordWriter(string? title, PaperSize paper, SheetOrientation orientation, SheetMargins margins)
    {
        (_title, _paper, _isWide, _margins, _room) = (string.IsNullOrEmpty(title) ? null : title, paper, orientation == SheetOrientation.Landscape, margins, Room(paper, orientation, margins));
        // Elements get their styles and their size here, in the colors for paper.
        var root = new Border { Width = _room.Width, Child = _host };
        ThemeManager.Apply(root, new ThemeResources { Theme = ThemeManager.Print });
        _host.Children.Add(_plain);
        if (_title is not null) Add(Paragraph("Title", Run(_title)));
    }

    public void PageBreak() => _breaks = true;

    /// <summary>A paragraph with the words in bold and italics, or a heading when <see cref="AutomationProperties.HeadingLevelProperty"/> says so.</summary>
    public void Text(TextBlock text) => Shown(text, () =>
    {
        var level = AutomationProperties.GetHeadingLevel(text);
        var style = level == AutomationHeadingLevel.None ? null : "Heading" + Math.Min(3, (int)level);
        var runs = new List<XElement>();
        // Text set in one piece may not be in the inlines.
        if (text.Inlines.Count == 0) runs.AddRange(Runs(text.Text, text.FontWeight, text.FontStyle, text.FontSize));
        else Collect(text.Inlines);
        Add(Paragraph(style, runs, text.TextAlignment switch { TextAlignment.Center => "center", TextAlignment.Right => "right", TextAlignment.Justify => "both", _ => null }));

        void Collect(InlineCollection inlines)
        {
            foreach (var inline in inlines)
            {
                if (inline is Run run) runs.AddRange(Runs(run.Text, run.FontWeight, run.FontStyle, run.FontSize));
                else if (inline is Span span) Collect(span.Inlines);
                else if (inline is LineBreak) runs.Add(new XElement(W + "r", new XElement(W + "br")));
            }
        }

        IEnumerable<XElement> Runs(string words, FontWeight weight, FontStyle slant, double size) => Run(words, new XElement(W + "rPr",
            style is null && weight.ToOpenTypeWeight() >= 600 ? new XElement(W + "b") : null,
            slant != FontStyles.Normal ? new XElement(W + "i") : null,
            style is null && Math.Abs(size - _plain.FontSize) > 0.5 ? new XElement(W + "sz", Value(Math.Round(size * 1.5))) : null));
    });

    /// <summary>Anything else becomes a picture.</summary>
    public void Picture(FrameworkElement element) => Shown(element, () =>
    {
        var size = element.RenderSize;
        if (size.Width < 1 || size.Height < 1) return;
        var picture = Printer.Paint(size, 3, context => context.DrawRectangle(new VisualBrush(element)
            { Stretch = Stretch.None, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(size) }, null, new Rect(size)));
        using var png = new MemoryStream();
        new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } }.Save(png);
        _pictures.Add(png.ToArray());
        var fit = Math.Min(1, Math.Min(_room.Width / size.Width, (_room.Height - 24) / size.Height));
        var number = _pictures.Count;
        var name = AutomationProperties.GetName(element) is { Length: > 0 } given ? given : Printer.NameOf(element) ?? "";
        XAttribute[] Extent() => [new("cx", (long)(size.Width * fit * EmuPerDip)), new("cy", (long)(size.Height * fit * EmuPerDip))];
        Add(Paragraph(null, [new XElement(W + "r", new XElement(W + "drawing", new XElement(Placed + "inline",
            new XElement(Placed + "extent", Extent()),
            new XElement(Placed + "docPr", new XAttribute("id", number), new XAttribute("name", $"Picture {number}"), new XAttribute("descr", Clean(name))),
            new XElement(Drawing + "graphic", new XElement(Drawing + "graphicData", new XAttribute("uri", Pic.NamespaceName), new XElement(Pic + "pic",
                new XElement(Pic + "nvPicPr", new XElement(Pic + "cNvPr", new XAttribute("id", number), new XAttribute("name", $"picture{number}.png")), new XElement(Pic + "cNvPicPr")),
                new XElement(Pic + "blipFill", new XElement(Drawing + "blip", new XAttribute(R + "embed", "picture" + number)), new XElement(Drawing + "stretch", new XElement(Drawing + "fillRect"))),
                new XElement(Pic + "spPr",
                    new XElement(Drawing + "xfrm", new XElement(Drawing + "off", new XAttribute("x", 0), new XAttribute("y", 0)), new XElement(Drawing + "ext", Extent())),
                    new XElement(Drawing + "prstGeom", new XAttribute("prst", "rect"), new XElement(Drawing + "avLst")))))))))]));
    });

    public void Table(WordTable table)
    {
        if (!string.IsNullOrEmpty(table.Title) && table.Title != _title) Add(Paragraph("Heading1", Run(table.Title)));
        else if (_breaks) Add(Small()); // a table itself cannot start a page
        if (table.Headers.Length == 0) return;
        var (widths, letters) = table.Fit(_room.Width);
        var twips = widths.Select(w => (int)Math.Floor(w * TwipsPerDip)).ToArray();
        _body.Add(new XStreamingElement(W + "tbl",
            new XElement(W + "tblPr", new XElement(W + "tblStyle", Value("UiTable")), Width("tblW", twips.Sum()), new XElement(W + "tblLayout", new XAttribute(W + "type", "fixed")),
                new XElement(W + "tblLook", Value("0420"), new XAttribute(W + "firstRow", 1), new XAttribute(W + "noVBand", 1)),
                string.IsNullOrEmpty(table.Title) ? null : new XElement(W + "tblCaption", Value(Clean(table.Title)))),
            new XElement(W + "tblGrid", twips.Select(w => new XElement(W + "gridCol", new XAttribute(W + "w", w)))),
            table.ShowHeaders ? Row([.. table.Headers.Select((h, c) => Cell(c, 1, Run(h), Shade))], true) : null,
            // Made one by one while the file is written.
            table.Rows.Select((row, r) => Row(Cells(row, r + 1 < table.Rows.Count && table.Rows[r + 1].Kind == WordRowKind.Total)))));
        _body.Add(Small()); // two tables without it would become one
        return;

        XElement[] Cells(WordRow row, bool staysWithNext)
        {
            if (row.Kind == WordRowKind.Group) return [Cell(0, twips.Length, Run(row.Cells[0], Bold()), Shade, row.Level, true)];
            if (row.Cells.Length < twips.Length) return [Cell(0, twips.Length, Run(row.Cells[0]))];
            return [.. row.Cells.Select((text, c) => row.Kind == WordRowKind.Total
                ? Cell(c, 1, text == "" ? [] : [.. Run(row.Captions![c] + " ", new XElement(W + "rPr", new XElement(W + "color", Value(Muted)))), .. Run(text, Bold())], isTotal: true)
                : Cell(c, 1, Run(text), level: c == table.TreeColumn ? row.Level : 0, staysWithNext: staysWithNext))];
        }

        XElement Row(XElement[] cells, bool isHeader = false) => new(W + "tr",
            new XElement(W + "trPr", new XElement(W + "cantSplit"), isHeader ? new XElement(W + "tblHeader") : null), cells);

        XElement Cell(int column, int span, IEnumerable<XElement> runs, string? fill = null, int level = 0, bool staysWithNext = false, bool isTotal = false)
        {
            var all = runs.ToList();
            if (letters < WordTable.LetterSize)
                foreach (var run in all)
                {
                    if (run.Element(W + "rPr") is not { } look) run.AddFirst(look = new XElement(W + "rPr"));
                    look.Add(new XElement(W + "sz", Value(letters * 2)));
                }
            return new XElement(W + "tc",
                new XElement(W + "tcPr", Width("tcW", twips.Skip(column).Take(span).Sum()),
                    span > 1 ? new XElement(W + "gridSpan", Value(span)) : null,
                    isTotal ? new XElement(W + "tcBorders", new XElement(W + "top", Border(8, "5C5C5C"))) : null,
                    fill is null ? null : new XElement(W + "shd", Value("clear"), new XAttribute(W + "color", "auto"), new XAttribute(W + "fill", fill))),
                new XElement(W + "p", new XElement(W + "pPr", new XElement(W + "pStyle", Value("TableText")),
                    staysWithNext ? new XElement(W + "keepNext") : null,
                    level > 0 ? new XElement(W + "ind", new XAttribute(W + "left", (int)(level * WordTable.Indent * TwipsPerDip))) : null,
                    span == 1 && table.IsRight[column] ? new XElement(W + "jc", Value("right")) : null), all));
        }
    }

    public void Save(Stream target)
    {
        using var zip = new ZipArchive(target, ZipArchiveMode.Create, leaveOpen: true);
        Part("[Content_Types].xml", new XElement(Types + "Types",
            Type("Default", "Extension", "rels", "application/vnd.openxmlformats-package.relationships+xml"), Type("Default", "Extension", "xml", "application/xml"), Type("Default", "Extension", "png", "image/png"),
            Type("Override", "PartName", "/word/document.xml", Office + "document.main+xml"), Type("Override", "PartName", "/word/styles.xml", Office + "styles+xml"),
            Type("Override", "PartName", "/word/settings.xml", Office + "settings+xml"), Type("Override", "PartName", "/word/footer1.xml", Office + "footer+xml"),
            Type("Override", "PartName", "/docProps/core.xml", "application/vnd.openxmlformats-package.core-properties+xml")));
        Part("_rels/.rels", new XElement(Package + "Relationships",
            Relation("document", R.NamespaceName + "/officeDocument", "word/document.xml"), Relation("core", "http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties", "docProps/core.xml")));
        Part("word/_rels/document.xml.rels", new XElement(Package + "Relationships",
            Relation("styles", R.NamespaceName + "/styles", "styles.xml"), Relation("settings", R.NamespaceName + "/settings", "settings.xml"), Relation("footer", R.NamespaceName + "/footer", "footer1.xml"),
            _pictures.Select((_, i) => Relation($"picture{i + 1}", R.NamespaceName + "/image", $"media/picture{i + 1}.png"))));
        var (width, height) = Sides(_paper, _isWide);
        Part("word/document.xml", new XStreamingElement(W + "document", Prefixes(), new XStreamingElement(W + "body", _body, new XElement(W + "sectPr",
            new XElement(W + "footerReference", new XAttribute(W + "type", "default"), new XAttribute(R + "id", "footer")),
            new XElement(W + "pgSz", Twips("w", width), Twips("h", height), _isWide ? new XAttribute(W + "orient", "landscape") : null),
            new XElement(W + "pgMar", Twips("top", _margins.Top), Twips("right", _margins.Right), Twips("bottom", _margins.Bottom), Twips("left", _margins.Left),
                Twips("header", _margins.Top / 2), Twips("footer", _margins.Bottom / 2), new XAttribute(W + "gutter", 0))))));
        Part("word/styles.xml", Styles());
        // Without the mode Word opens the file as one of an old version.
        Part("word/settings.xml", new XElement(W + "settings", Prefixes(), new XElement(W + "compat", new XElement(W + "compatSetting",
            new XAttribute(W + "name", "compatibilityMode"), new XAttribute(W + "uri", "http://schemas.microsoft.com/office/word"), new XAttribute(W + "val", 15)))));
        Part("word/footer1.xml", new XElement(W + "ftr", Prefixes(), new XElement(W + "p",
            new XElement(W + "pPr", new XElement(W + "pStyle", Value("Footer")), new XElement(W + "tabs", new XElement(W + "tab", Value("right"), new XAttribute(W + "pos", (int)(_room.Width * TwipsPerDip))))),
            Run(_title ?? ""), new XElement(W + "r", new XElement(W + "tab")), Run("Page "), Field("PAGE"), Run(" of "), Field("NUMPAGES"))));
        Part("docProps/core.xml", new XElement(Core + "coreProperties", new XAttribute(XNamespace.Xmlns + "cp", Core), new XAttribute(XNamespace.Xmlns + "dcterms", Terms), new XAttribute(XNamespace.Xmlns + "xsi", Schema),
            new XElement(Dublin + "title", Clean(_title ?? "")),
            new XElement(Terms + "created", new XAttribute(Schema + "type", "dcterms:W3CDTF"), DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture))));
        for (var i = 0; i < _pictures.Count; i++)
        {
            using var stream = zip.CreateEntry($"word/media/picture{i + 1}.png", CompressionLevel.NoCompression).Open();
            stream.Write(_pictures[i]);
        }

        void Part(string path, object root)
        {
            using var stream = zip.CreateEntry(path).Open();
            using var xml = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new UTF8Encoding(false) });
            xml.WriteStartDocument(true);
            if (root is XStreamingElement streaming) streaming.WriteTo(xml);
            else ((XElement)root).WriteTo(xml);
        }
        static XElement Type(string kind, string key, string name, string type) => new(Types + kind, new XAttribute(key, name), new XAttribute("ContentType", type));
        static XElement Relation(string id, string type, string file) => new(Package + "Relationship", new XAttribute("Id", id), new XAttribute("Type", type), new XAttribute("Target", file));
        static XAttribute Twips(string name, double millimeters) => new(W + name, (int)Math.Round(millimeters * TwipsPerMillimeter));
        static XElement Field(string code) => new(W + "fldSimple", new XAttribute(W + "instr", code), Run("1"));
    }

    // The names of the styles are Word's own, so that a table of contents and the user's templates know them.
    private static XElement Styles()
    {
        return new XElement(W + "styles", Prefixes(),
            new XElement(W + "docDefaults",
                new XElement(W + "rPrDefault", new XElement(W + "rPr",
                    new XElement(W + "rFonts", new[] { "ascii", "hAnsi", "cs", "eastAsia" }.Select(n => new XAttribute(W + n, "Calibri"))), Size(10.5),
                    CultureInfo.CurrentCulture.Name is { Length: > 0 } culture ? new XElement(W + "lang", Value(culture)) : null)),
                new XElement(W + "pPrDefault", new XElement(W + "pPr", Space(0, 6)))),
            Style("paragraph", "Normal", "Normal", null, isDefault: true),
            Style("paragraph", "Title", "Title", "Normal", [new XElement(W + "keepNext"), Space(0, 10)], [new XElement(W + "b"), Size(20)]),
            Heading(1, 14), Heading(2, 12), Heading(3, 10.5),
            Style("paragraph", "Footer", "footer", "Normal", [Space(0, 0)], [new XElement(W + "color", Value(Muted)), Size(8)]),
            Style("paragraph", "TableText", "Table Text", "Normal", [Space(1.5, 1.5)], [Size(WordTable.LetterSize)]),
            new XElement(W + "style", new XAttribute(W + "type", "table"), new XAttribute(W + "default", 1), new XAttribute(W + "styleId", "TableNormal"), new XElement(W + "name", Value("Normal Table"))),
            new XElement(W + "style", new XAttribute(W + "type", "table"), new XAttribute(W + "customStyle", 1), new XAttribute(W + "styleId", "UiTable"), new XElement(W + "name", Value("Report Table")), new XElement(W + "basedOn", Value("TableNormal")),
                new XElement(W + "tblPr",
                    new XElement(W + "tblBorders", new[] { "top", "left", "bottom", "right", "insideH", "insideV" }.Select(n => new XElement(W + n, Border(4, Line)))),
                    new XElement(W + "tblCellMar", Width("left", 85), Width("right", 85))),
                new XElement(W + "tblStylePr", new XAttribute(W + "type", "firstRow"), new XElement(W + "rPr", new XElement(W + "b")))));

        static XElement Heading(int level, double size) =>
            Style("paragraph", $"Heading{level}", $"heading {level}", "Normal", [new XElement(W + "keepNext"), Space(10, 4), new XElement(W + "outlineLvl", Value(level - 1))], [new XElement(W + "b"), Size(size)]);
        static XElement Style(string type, string id, string name, string? parent, object[]? paragraph = null, object[]? letters = null, bool isDefault = false) => new(W + "style",
            new XAttribute(W + "type", type), isDefault ? new XAttribute(W + "default", 1) : null, new XAttribute(W + "styleId", id), new XElement(W + "name", Value(name)),
            parent is null ? null : new XElement(W + "basedOn", Value(parent)), new XElement(W + "qFormat"),
            paragraph is null ? null : new XElement(W + "pPr", paragraph), letters is null ? null : new XElement(W + "rPr", letters));
        static XElement Size(double points) => new(W + "sz", Value(points * 2));
        static XElement Space(double before, double after) => new(W + "spacing", new XAttribute(W + "before", (int)(before * 20)), new XAttribute(W + "after", (int)(after * 20)));
    }

    /// <summary>Lays an element out as on a page, and lets go of it afterwards.</summary>
    private void Shown(FrameworkElement element, Action read)
    {
        _host.Children.Add(element);
        try
        {
            var root = (Border)_host.Parent;
            root.Measure(new Size(_room.Width, double.PositiveInfinity));
            root.Arrange(new Rect(root.DesiredSize));
            root.UpdateLayout();
            read();
        }
        finally { _host.Children.Remove(element); }
    }

    /// <summary>Adds a paragraph, on a new page when that was asked for.</summary>
    private void Add(XElement paragraph)
    {
        if (_breaks)
        {
            if (paragraph.Element(W + "pPr") is not { } look) paragraph.AddFirst(look = new XElement(W + "pPr"));
            var start = new XElement(W + "pageBreakBefore");
            if (look.Element(W + "pStyle") is { } style) style.AddAfterSelf(start);
            else look.AddFirst(start);
            _breaks = false;
        }
        _body.Add(paragraph);
    }

    private static XElement Paragraph(string? style, IEnumerable<XElement> runs, string? align = null) => new(W + "p",
        style is null && align is null ? null : new XElement(W + "pPr", style is null ? null : new XElement(W + "pStyle", Value(style)), align is null ? null : new XElement(W + "jc", Value(align))), runs);

    private static XElement Small() => new(W + "p", new XElement(W + "pPr",
        new XElement(W + "spacing", new XAttribute(W + "before", 0), new XAttribute(W + "after", 0), new XAttribute(W + "line", 160), new XAttribute(W + "lineRule", "exact"))));

    /// <summary>Text with its line breaks and tabs.</summary>
    private static List<XElement> Run(string text, XElement? look = null)
    {
        var run = new XElement(W + "r", look is { HasElements: true } ? new XElement(look) : null);
        var lines = Clean(text).ReplaceLineEndings("\n").Split('\n');
        for (var l = 0; l < lines.Length; l++)
        {
            if (l > 0) run.Add(new XElement(W + "br"));
            var parts = lines[l].Split('\t');
            for (var p = 0; p < parts.Length; p++)
            {
                if (p > 0) run.Add(new XElement(W + "tab"));
                if (parts[p] != "") run.Add(new XElement(W + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), parts[p]));
            }
        }
        return [run];
    }

    private static XElement Bold() => new(W + "rPr", new XElement(W + "b"));
    private static string Clean(string text) => ExcelWriter.Clean(text);
    private static XAttribute Value(object value) => new(W + "val", value);
    private static XElement Width(string name, int twips) => new(W + name, new XAttribute(W + "w", twips), new XAttribute(W + "type", "dxa"));
    private static XAttribute[] Border(int size, string color) => [Value("single"), new(W + "sz", size), new(W + "space", 0), new(W + "color", color)];
    private static XAttribute[] Prefixes() => [new(XNamespace.Xmlns + "w", W), new(XNamespace.Xmlns + "r", R), new(XNamespace.Xmlns + "wp", Placed), new(XNamespace.Xmlns + "a", Drawing), new(XNamespace.Xmlns + "pic", Pic)];
}
