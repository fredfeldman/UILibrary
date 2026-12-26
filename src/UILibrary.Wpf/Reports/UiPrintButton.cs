using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using UILibrary.Wpf.CodeEditing;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Planning;
using UILibrary.Wpf.Table;
using UILibrary.Wpf.Theming;

namespace UILibrary.Wpf.Reports;

public delegate void PrintingEventHandler(object sender, PrintingEventArgs e);

/// <summary>Lets the app change what a <see cref="UiPrintButton"/> prints.</summary>
public sealed class PrintingEventArgs : RoutedEventArgs
{
    internal PrintingEventArgs(UiReport report, FixedDocument? document) : base(UiPrintButton.PrintingEvent) => (Report, Document) = (report, document);

    /// <summary>Already holds the button's target. Change its paper, theme or title, or add more to it.</summary>
    public UiReport Report { get; }
    /// <summary>Printed instead of <see cref="Report"/> when it is set, as it is for a diagram.</summary>
    public FixedDocument? Document { get; set; }
    public bool Cancel { get; set; }
}

/// <summary>
/// Prints its <see cref="Target"/>: a table with the rows shown, a diagram at true size, a plan or a program on as many pages as it needs, or a chart or gauge. It opens a
/// preview first, unless <see cref="ShowPreview"/> is off.
/// </summary>
public class UiPrintButton : Button
{
    private const int ManyRows = 1000;

    static UiPrintButton() => DefaultStyleKeyProperty.OverrideMetadata(typeof(UiPrintButton), new FrameworkPropertyMetadata(typeof(UiPrintButton)));

    public static readonly DependencyProperty TargetProperty = DependencyProperty.Register(nameof(Target), typeof(FrameworkElement), typeof(UiPrintButton), new PropertyMetadata(null));
    public static readonly DependencyProperty ReportTitleProperty = DependencyProperty.Register(nameof(ReportTitle), typeof(string), typeof(UiPrintButton), new PropertyMetadata(null));
    public static readonly DependencyProperty OrientationProperty = DependencyProperty.Register(nameof(Orientation), typeof(SheetOrientation), typeof(UiPrintButton), new PropertyMetadata(SheetOrientation.Portrait));
    public static readonly DependencyProperty ShowPreviewProperty = DependencyProperty.Register(nameof(ShowPreview), typeof(bool), typeof(UiPrintButton), new PropertyMetadata(true));

    /// <summary>
    /// Raised each time pages are made: on a click, and again when the user turns the paper in the preview. It bubbles, so a
    /// handler on a table or diagram also hears the button in its toolbar. Add new elements to the report each time.
    /// </summary>
    public static readonly RoutedEvent PrintingEvent = EventManager.RegisterRoutedEvent(nameof(Printing), RoutingStrategy.Bubble, typeof(PrintingEventHandler), typeof(UiPrintButton));
    public event PrintingEventHandler Printing { add => AddHandler(PrintingEvent, value); remove => RemoveHandler(PrintingEvent, value); }
    public static void AddPrintingHandler(DependencyObject element, PrintingEventHandler handler) => ((UIElement)element).AddHandler(PrintingEvent, handler);
    public static void RemovePrintingHandler(DependencyObject element, PrintingEventHandler handler) => ((UIElement)element).RemoveHandler(PrintingEvent, handler);

    /// <summary>A <see cref="UiTable"/>, a <see cref="UiWiringDiagram"/>, a <see cref="UiGantt"/>, a flow chart or organization chart, a chart, a gauge, a <see cref="Barcodes.UiBarcode"/> or a <see cref="UiCodeEditor"/>. Leave it out to fill the report in <see cref="Printing"/>.</summary>
    public FrameworkElement? Target { get => (FrameworkElement?)GetValue(TargetProperty); set => SetValue(TargetProperty, value); }
    /// <summary>Heading of the report. Null uses the target's own title.</summary>
    public string? ReportTitle { get => (string?)GetValue(ReportTitleProperty); set => SetValue(ReportTitleProperty, value); }
    /// <summary>How the paper starts out. The user can turn it in the preview. A diagram follows its sheet.</summary>
    public SheetOrientation Orientation { get => (SheetOrientation)GetValue(OrientationProperty); set => SetValue(OrientationProperty, value); }
    public bool ShowPreview { get => (bool)GetValue(ShowPreviewProperty); set => SetValue(ShowPreviewProperty, value); }

    protected override void OnClick()
    {
        base.OnClick();
        Printer.FinishEdit(Target);
        if (Target is UiTable { Items.Count: > ManyRows } table
            && !Confirm(UiTexts.Fill($"This prints {table.Items.Count:N0} rows and can take a while. Search or filter first to print fewer."))) return;
        try
        {
            if (Create(Orientation) is not { } pages) return;
            if (!ShowPreview)
            {
                Print(pages.Document, pages.Name);
                return;
            }
            var preview = new UiPrintPreview(pages.Document, pages.Name, pages.CanTurn ? o => Create(o)?.Document : null, Orientation);
            ThemeManager.Share(this, preview);
            preview.Owner = Window.GetWindow(this);
            Show(preview);
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or System.Printing.PrintSystemException) { ShowProblem(e.Message); }
    }

    /// <summary>Makes the pages. Null when the app cancels.</summary>
    internal (FixedDocument Document, string Name, bool CanTurn)? Create(SheetOrientation orientation)
    {
        var cursor = Mouse.OverrideCursor;
        Mouse.OverrideCursor = Cursors.Wait;
        try
        {
            var report = new UiReport { Title = ReportTitle ?? (Target is UiTable or UiGantt or UiBoxChart or UiCodeEditor ? Printer.NameOf(Target) : null), Paper = Printer.UsualPaper, Orientation = orientation };
            FixedDocument? drawing = null;
            if (Target is UiTable table) report.Add(table);
            else if (Target is UiWiringDiagram diagram) drawing = Printer.Drawing(diagram);
            else if (Target is UiGantt or UiCodeEditor)
            {
                // The heading of the report takes a line on the first page. Every page has the same room, so that the rows line up.
                var room = report.BodySize;
                var page = new Size(room.Width, room.Height - (string.IsNullOrEmpty(report.Title) ? 0 : 56));
                foreach (var (content, size) in Target is UiGantt gantt ? GanttPages.Make(gantt, page) : CodePages.Make((UiCodeEditor)Target, page))
                    report.Add(new Image { Source = new DrawingImage(content), Width = size.Width, Height = size.Height, HorizontalAlignment = HorizontalAlignment.Left });
            }
            else if (Target is not null)
                report.Add(new Image { Source = new DrawingImage(Printer.Lines(Target)), StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left });
            var args = new PrintingEventArgs(report, drawing);
            RaiseEvent(args);
            if (args.Cancel) return null;
            if (args.Document is null && report.IsEmpty) throw new InvalidOperationException("There is nothing to print.");
            return (args.Document ?? report.CreateDocument(), report.Title ?? Printer.NameOf(Target) ?? UiTexts.Get("Report"), args.Document is null);
        }
        finally { Mouse.OverrideCursor = cursor; }
    }

    // Tests replace these four, which need a user.
    protected virtual bool Confirm(string question) =>
        UiMessage.Confirm(this, question, UiTexts.Get("Print"), UiTexts.Get("Print all"));
    protected virtual void ShowProblem(string message) => UiMessage.Show(this, message, UiTexts.Get("Print"), Tone.Warning);
    protected virtual void Show(UiPrintPreview preview) => preview.Show();
    protected virtual void Print(FixedDocument document, string name) => Printer.Print(document, name);
}
