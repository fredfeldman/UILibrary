using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Diagrams;

namespace UILibrary.Wpf.Reports;

/// <summary>Window that shows pages before they are printed, with a print button, zoom and page buttons.</summary>
public class UiPrintPreview : UiWindow
{
    private readonly string _name;
    private readonly Func<SheetOrientation, FixedDocument?>? _remake;

    /// <param name="name">Name of the print job.</param>
    public UiPrintPreview(FixedDocument document, string name = "Report") : this(document, name, null, SheetOrientation.Portrait) { }

    /// <param name="remake">Makes the pages again for the other orientation. Null hides that button.</param>
    internal UiPrintPreview(FixedDocument document, string name, Func<SheetOrientation, FixedDocument?>? remake, SheetOrientation orientation)
    {
        ArgumentNullException.ThrowIfNull(document);
        (_name, _remake) = (name, remake);
        (Title, Width, Height, MinWidth, MinHeight) = (UiTexts.Fill($"Print preview: {name}"), 920, 900, 620, 360);
        MaxHeight = SystemParameters.MaximizedPrimaryScreenHeight;
        Height = Math.Min(Height, SystemParameters.WorkArea.Height - 40);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Viewer = new UiPageViewer { Document = document, CanTurn = remake is not null, IsLandscape = orientation == SheetOrientation.Landscape };
        Viewer.PrintRequested += () => Printer.Print((FixedDocument)Viewer.Document, _name);
        Viewer.Turned += Turn;
        Content = Viewer;
        Loaded += (_, _) => Viewer.FitToWidth();
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; Close(); } };
    }

    internal UiPageViewer Viewer { get; }

    private void Turn()
    {
        FixedDocument? turned = null;
        try { turned = _remake!(Viewer.IsLandscape ? SheetOrientation.Landscape : SheetOrientation.Portrait); }
        catch (InvalidOperationException e) { UiMessage.Show(this, e.Message, Title, Tone.Warning); }
        if (turned is null)
        {
            Viewer.Turned -= Turn;
            Viewer.SetCurrentValue(UiPageViewer.IsLandscapeProperty, !Viewer.IsLandscape);
            Viewer.Turned += Turn;
            return;
        }
        Viewer.Document = turned;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, Viewer.FitToWidth);
    }
}

/// <summary>A DocumentViewer with the theme's look. It prints on the paper the pages were made for.</summary>
public class UiPageViewer : DocumentViewer
{
    static UiPageViewer() => DefaultStyleKeyProperty.OverrideMetadata(typeof(UiPageViewer), new FrameworkPropertyMetadata(typeof(UiPageViewer)));

    public static readonly DependencyProperty CanTurnProperty = DependencyProperty.Register(nameof(CanTurn), typeof(bool), typeof(UiPageViewer), new PropertyMetadata(false));
    public static readonly DependencyProperty IsLandscapeProperty = DependencyProperty.Register(nameof(IsLandscape), typeof(bool), typeof(UiPageViewer),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiPageViewer)d).Turned?.Invoke()));

    /// <summary>Shows a button to turn the paper.</summary>
    internal bool CanTurn { get => (bool)GetValue(CanTurnProperty); set => SetValue(CanTurnProperty, value); }
    internal bool IsLandscape { get => (bool)GetValue(IsLandscapeProperty); set => SetValue(IsLandscapeProperty, value); }
    internal event Action? Turned;
    internal event Action? PrintRequested;

    protected override void OnPrintCommand()
    {
        if (PrintRequested is { } print) print();
        else if (Document is FixedDocument document) Printer.Print(document, UiTexts.Get("Report"));
        else base.OnPrintCommand();
    }

    // The search bar of DocumentViewer has no place in this look.
    protected override void OnFindCommand() { }
}
