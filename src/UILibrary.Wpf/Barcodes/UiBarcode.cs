using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Documents;
using System.Windows.Media;

namespace UILibrary.Wpf.Barcodes;

/// <summary>
/// Shows a text as a QR code, Data Matrix code or bars. It is black on white in every theme, because many scanners need that, and has the white border around it.
/// </summary>
public class UiBarcode : FrameworkElement
{
    private const FrameworkPropertyMetadataOptions Sized = FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender;

    private static DependencyProperty Encoded<T>(string name, T value) => DependencyProperty.Register(name, typeof(T), typeof(UiBarcode),
        new FrameworkPropertyMetadata(value, Sized, (d, _) => ((UiBarcode)d).Encode()));

    public static readonly DependencyProperty ValueProperty = Encoded<string?>(nameof(Value), null);
    public static readonly DependencyProperty KindProperty = Encoded(nameof(Kind), BarcodeKind.Qr);
    public static readonly DependencyProperty CorrectionProperty = Encoded(nameof(Correction), QrCorrection.Medium);
    public static readonly DependencyProperty ModuleSizeProperty = DependencyProperty.Register(nameof(ModuleSize), typeof(double), typeof(UiBarcode),
        new FrameworkPropertyMetadata(double.NaN, Sized), v => v is double.NaN or > 0.0 and < 1000.0);
    public static readonly DependencyProperty BarHeightProperty = DependencyProperty.Register(nameof(BarHeight), typeof(double), typeof(UiBarcode),
        new FrameworkPropertyMetadata(40.0, Sized), v => v is > 0.0 and < 10_000.0);
    public static readonly DependencyProperty ShowTextProperty = DependencyProperty.Register(nameof(ShowText), typeof(bool), typeof(UiBarcode), new FrameworkPropertyMetadata(true, Sized));
    private static readonly DependencyPropertyKey ProblemKey = DependencyProperty.RegisterReadOnly(nameof(Problem), typeof(string), typeof(UiBarcode), new FrameworkPropertyMetadata(null));
    public static readonly DependencyProperty ProblemProperty = ProblemKey.DependencyProperty;

    private const double UsualModule = 2;
    private Barcode? _code;

    static UiBarcode() => SnapsToDevicePixelsProperty.OverrideMetadata(typeof(UiBarcode), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>What a scanner reads. Nothing is shown while it is empty.</summary>
    public string? Value { get => (string?)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public BarcodeKind Kind { get => (BarcodeKind)GetValue(KindProperty); set => SetValue(KindProperty, value); }
    /// <summary>How much of a QR code may be damaged. The other kinds do not use it.</summary>
    public QrCorrection Correction { get => (QrCorrection)GetValue(CorrectionProperty); set => SetValue(CorrectionProperty, value); }
    /// <summary>
    /// Width of the narrowest bar or one small square, in 1/96 inch. NaN, the default, fills the Width or Height that is set, and is 2 (0.53 mm) without either.
    /// The code gets smaller when there is no room.
    /// </summary>
    public double ModuleSize { get => (double)GetValue(ModuleSizeProperty); set => SetValue(ModuleSizeProperty, value); }
    /// <summary>Height of bars, without the text below them. A Height goes before it.</summary>
    public double BarHeight { get => (double)GetValue(BarHeightProperty); set => SetValue(BarHeightProperty, value); }
    /// <summary>Writes the text below bars, for when the scanner fails.</summary>
    public bool ShowText { get => (bool)GetValue(ShowTextProperty); set => SetValue(ShowTextProperty, value); }
    /// <summary>Why the text cannot be this kind of code, or null. It is shown in place of the code.</summary>
    public string? Problem => (string?)GetValue(ProblemProperty);

    private void Encode()
    {
        (_code, var problem) = (null, (string?)null);
        try
        {
            if (!string.IsNullOrEmpty(Value)) _code = Barcode.Create(Kind, Value, Correction);
        }
        catch (FormatException e) { problem = e.Message; }
        SetValue(ProblemKey, problem);
    }

    // Paper has dots far smaller than the screen's, so there the size is exact.
    private bool IsOnPaper
    {
        get
        {
            for (DependencyObject? at = this; at is Visual; at = VisualTreeHelper.GetParent(at))
                if (at is FixedPage) return true;
            return false;
        }
    }

    private double ExactModuleFor(Barcode code, Size room)
    {
        var most = code.Fit(room);
        var isGiven = !double.IsNaN(Width) || !double.IsNaN(Height);
        return Math.Min(double.IsNaN(ModuleSize) ? isGiven && double.IsFinite(most) ? most : UsualModule : ModuleSize, most);
    }

    private double ModuleFor(Barcode code, Size room)
    {
        var module = ExactModuleFor(code, room);
        if (!SnapsToDevicePixels || IsOnPaper) return module;
        var most = code.Fit(room);
        // Bars of equal width need whole pixels.
        var pixels = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var whole = Math.Max(Math.Round(module * pixels), 1) / pixels;
        if (whole > most + 1e-9) whole = Math.Floor(most * pixels + 1e-6) / pixels;
        return whole > 0 ? whole : most;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Problem is { } problem)
        {
            var words = Words(problem, Math.Min(availableSize.Width, 260) - 16);
            return new Size(Math.Min(words.Width + 16, availableSize.Width), Math.Min(words.Height + 12, availableSize.Height));
        }
        if (_code is not { } code) return default;
        var module = ModuleFor(code, availableSize);
        var width = code.Width(module);
        return new Size(Math.Min(width, availableSize.Width), Math.Min(code.IsSquare ? width : BarHeight + code.Extra(module, ShowText), availableSize.Height));
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        var size = RenderSize;
        if (Problem is { } problem)
        {
            if (size.Width < 20 || size.Height < 8) return;
            drawingContext.PushClip(new RectangleGeometry(new Rect(size)));
            var words = Words(problem, Math.Min(size.Width, 260) - 16);
            var box = new Rect(0, 0, Math.Min(words.Width + 16, size.Width), Math.Min(words.Height + 12, size.Height));
            box.Offset((size.Width - box.Width) / 2, (size.Height - box.Height) / 2);
            drawingContext.DrawRectangle(Brushes.White, new Pen(Brushes.Firebrick, 1), Rect.Inflate(box, -0.5, -0.5));
            drawingContext.DrawText(words, new Point(box.X + 8, box.Y + 6));
            drawingContext.Pop();
            return;
        }
        if (_code is not { } code) return;
        var module = ModuleFor(code, size);
        if (!(module > 0)) return;
        var isSharp = SnapsToDevicePixels && !IsOnPaper;
        var width = code.Width(module);
        var height = code.IsSquare ? width : double.IsNaN(Height) ? Math.Min(BarHeight + code.Extra(module, ShowText), size.Height) : size.Height;
        var pixels = isSharp ? VisualTreeHelper.GetDpi(this).DpiScaleX : 0;
        double Whole(double value) => pixels > 0 ? Math.Floor(value * pixels) / pixels : value;
        var area = new Rect(Whole((size.Width - width) / 2), Whole((size.Height - height) / 2), width, height);
        if (isSharp) drawingContext.PushGuidelineSet(new GuidelineSet([area.X], [area.Y]));
        code.Draw(drawingContext, area, module, ShowText, isSharp && module * pixels >= 1);
        if (isSharp) drawingContext.Pop();
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        InvalidateMeasure();
        InvalidateVisual();
    }

    private static FormattedText Words(string text, double width) => new(text, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 12, Brushes.Firebrick, 1)
        { MaxTextWidth = Math.Max(width, 1) };

    /// <summary>The code alone at its exact size, for a picture or a page. It need not be on screen.</summary>
    internal (DrawingGroup Drawing, Size Size) ToDrawing()
    {
        if (_code is not { } code) throw new InvalidOperationException(Problem ?? "The barcode is empty.");
        var module = ExactModuleFor(code, new Size(double.IsNaN(Width) ? double.PositiveInfinity : Width, double.IsNaN(Height) ? double.PositiveInfinity : Height));
        var width = code.Width(module);
        var size = new Size(width, code.IsSquare ? width : double.IsNaN(Height) ? BarHeight + code.Extra(module, ShowText) : Height);
        var drawing = new DrawingGroup();
        using (var context = drawing.Open()) code.Draw(context, new Rect(size), module, ShowText, false);
        drawing.Freeze();
        return (drawing, size);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(UiBarcode owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override string GetClassNameCore() => nameof(UiBarcode);
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;
        protected override string GetNameCore() => base.GetNameCore() is { Length: > 0 } name ? name
            : ((UiBarcode)Owner) is var code && code.Problem is { } problem ? problem : string.IsNullOrEmpty(code.Value) ? "" : UiTexts.Fill($"Barcode: {code._code?.Text}");
    }
}
