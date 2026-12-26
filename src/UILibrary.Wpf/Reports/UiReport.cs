using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Table;
using UILibrary.Wpf.Theming;

namespace UILibrary.Wpf.Reports;

/// <summary>
/// Puts text, tables, charts and other elements below one another on pages. A <see cref="UiTable"/> continues on as many
/// pages as it needs, with its headings on each and its totals at the end. Anything else stays in one piece.
/// </summary>
public sealed class UiReport
{
    private const double DipPerMillimeter = 96 / 25.4;
    internal const double FooterHeight = 28, Gap = 8;

    private readonly List<object> _blocks = [];
    private readonly object _pageBreak = new();
    private bool _isCreated;

    /// <summary>Large heading on the first page, repeated in the footer and used as the name of the print job.</summary>
    public string? Title { get; set; }
    public PaperSize Paper { get; set; } = PaperSizes.Find("A4")!;
    public SheetOrientation Orientation { get; set; } = SheetOrientation.Portrait;
    public SheetMargins Margins { get; set; } = new(15);
    /// <summary>A registered theme. The app keeps its own.</summary>
    public string Theme { get; set; } = ThemeManager.Print;

    /// <summary>
    /// Adds an element. A table can stay on screen: the report prints a copy with the rows, order, groups and columns it shows
    /// when <see cref="CreateDocument"/> is called. Any other element moves into the report, so it must not have a parent.
    /// </summary>
    public UiReport Add(FrameworkElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (element is not UiTable && (element.Parent ?? VisualTreeHelper.GetParent(element)) is not null)
            throw new ArgumentException("The element is already shown somewhere else. Create another one for the report.", nameof(element));
        if (_blocks.Contains(element) && element is not UiTable) throw new ArgumentException("The element is already in the report.", nameof(element));
        _blocks.Add(element);
        return this;
    }

    /// <summary>Adds a paragraph.</summary>
    public UiReport AddText(string text) =>
        Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, Gap) });

    /// <summary>What follows starts on a new page.</summary>
    public UiReport AddPageBreak()
    {
        _blocks.Add(_pageBreak);
        return this;
    }

    /// <summary>Makes the pages, to show in a DocumentViewer or to print. Works once, because the elements move into the pages.</summary>
    public FixedDocument CreateDocument()
    {
        if (_isCreated) throw new InvalidOperationException("The document was already created. Keep it, or make another report.");
        CheckPaper();
        var size = PageSize;
        var body = BodySize;
        if (body.Height < 100 || body.Width < 100) throw new InvalidOperationException("The margins leave too little room on the page.");
        _isCreated = true;

        var layout = new ReportLayout(this, size, body);
        if (!string.IsNullOrEmpty(Title))
            layout.Place(new TextBlock { Text = Title, FontSize = 24, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) });
        foreach (var block in _blocks)
        {
            if (block == _pageBreak) layout.NewPage();
            else if (block is UiTable table) layout.PlaceTable(table);
            else layout.Place((FrameworkElement)block);
        }
        return layout.Finish();
    }

    /// <summary>
    /// Writes a Word document. Text and tables can be changed there, and Word makes the pages, so they differ from the printed ones. Anything else
    /// becomes a picture. It is always black on white, whatever <see cref="Theme"/> says. Works before <see cref="CreateDocument"/>, as often as needed.
    /// </summary>
    public void WriteWord(Stream target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (_isCreated) throw new InvalidOperationException("The pages were already made, and hold the elements. Write the Word document first, or make another report.");
        CheckPaper();
        var word = new WordWriter(Title, Paper, Orientation, Margins);
        foreach (var block in _blocks)
        {
            if (block == _pageBreak) word.PageBreak();
            else if (block is UiTable table) word.Table(WordTable.Read(table));
            else if (block is TextBlock text) word.Text(text);
            else word.Picture((FrameworkElement)block);
        }
        word.Save(target);
    }

    /// <summary>Writes a .docx file. A problem leaves a file that is already there as it is.</summary>
    public void SaveWord(string path)
    {
        using var content = new MemoryStream();
        WriteWord(content);
        File.WriteAllBytes(path, content.ToArray());
    }

    private void CheckPaper()
    {
        if (new DiagramSheet(Paper, Orientation) { Margins = Margins }.WhyInvalid() is { } problem) throw new InvalidOperationException(problem);
    }

    /// <summary>Asks for a printer and prints. "Microsoft Print to PDF" makes a PDF. False when the user cancels.</summary>
    public bool Print()
    {
        if (Printer.Ask(PageSize) is not { } dialog) return false;
        dialog.PrintDocument(CreateDocument().DocumentPaginator, Title ?? UiTexts.Get("Report"));
        return true;
    }

    internal bool IsEmpty => _blocks.Count == 0;

    private Size PageSize
    {
        get
        {
            var page = new DiagramSheet(Paper, Orientation).Page;
            const double scale = DiagramSheet.MillimetersPerUnit * DipPerMillimeter;
            return new Size(page.Width * scale, page.Height * scale);
        }
    }

    /// <summary>The room between the margins, without the footer.</summary>
    internal Size BodySize => new(PageSize.Width - (Margins.Left + Margins.Right) * DipPerMillimeter, PageSize.Height - (Margins.Top + Margins.Bottom) * DipPerMillimeter - FooterHeight);

    internal Thickness PageMargin => new(Margins.Left * DipPerMillimeter, Margins.Top * DipPerMillimeter, Margins.Right * DipPerMillimeter, Margins.Bottom * DipPerMillimeter);
}
