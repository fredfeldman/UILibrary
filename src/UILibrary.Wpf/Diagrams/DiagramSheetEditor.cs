using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;

namespace UILibrary.Wpf.Diagrams;

/// <summary>An entry of the paper list. <paramref name="Size"/> is null for "No sheet" and "Custom".</summary>
public sealed record PaperChoice(string Name, PaperSize? Size)
{
    public override string ToString() => Name;
}

public sealed record SheetOptionChoice(object? Value, string Name)
{
    public override string ToString() => Name;
}

/// <summary>
/// What the inspector shows and edits when nothing is selected: the sheet, its watermark and its legend. Each change
/// made through it is one undo step.
/// </summary>
public sealed class DiagramSheetEditor : INotifyPropertyChanged
{
    private static readonly PaperChoice NoSheet = new(UiTexts.Get("No sheet"), null), CustomSize = new("Custom", null);

    private readonly UiWiringDiagram _owner;
    private WiringDocument? _document;
    // Kept so that turning the legend off and on again brings it back. Never carried to another document.
    private ProjectLegend? _lastLegend;
    private bool _awaitsLogo;

    internal DiagramSheetEditor(UiWiringDiagram owner)
    {
        _owner = owner;
        owner.PaperSizes.CollectionChanged += (_, _) => UpdatePapers();
        UpdatePapers();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private WiringDocument Document => _owner.Document;

    // ---- Choices for drop-downs ----

    public IReadOnlyList<PaperChoice> Papers { get; private set; } = [];
    public static IReadOnlyList<SheetOptionChoice> Orientations { get; } =
        [new(SheetOrientation.Landscape, UiTexts.Get("Landscape")), new(SheetOrientation.Portrait, UiTexts.Get("Portrait"))];
    public static IReadOnlyList<SheetOptionChoice> Units { get; } = [new(PaperUnit.Millimeter, UiTexts.Get("Millimeters")), new(PaperUnit.Inch, UiTexts.Get("Inches"))];
    public static IReadOnlyList<SheetOptionChoice> Layouts { get; } =
        [new(WatermarkLayout.Overlaid, "Text over logo"), new(WatermarkLayout.Stacked, "Text below logo")];
    public static IReadOnlyList<SheetOptionChoice> Corners { get; } =
    [
        new(SheetCorner.BottomRight, UiTexts.Get("Bottom right")), new(SheetCorner.BottomLeft, UiTexts.Get("Bottom left")),
        new(SheetCorner.TopRight, UiTexts.Get("Top right")), new(SheetCorner.TopLeft, UiTexts.Get("Top left")),
    ];

    // ---- Sheet ----

    public bool HasSheet => Document.Sheet is not null;
    public bool IsCustom => HasSheet && Paper == CustomSize;

    /// <summary>The listed size, "Custom" for any other, or "No sheet".</summary>
    public PaperChoice? Paper
    {
        get => Document.Sheet is not { } sheet ? NoSheet : Papers.FirstOrDefault(p => p.Size == sheet.Size) ?? CustomSize;
        set
        {
            if (value is null || value == Paper) return;
            var sheet = Document.Sheet;
            var size = value.Size ?? (sheet?.Size ?? PaperSizes.All[0]) with { Name = "Custom" };
            Apply(value == NoSheet ? null : sheet is null ? new DiagramSheet(size) : sheet with { Size = size });
        }
    }

    public object? Orientation
    {
        get => Document.Sheet?.Orientation;
        set { if (value is SheetOrientation orientation && Document.Sheet is { } sheet) Apply(sheet with { Orientation = orientation }); }
    }

    /// <summary>Width of the page as it is shown, in its own unit. Wider than high makes it landscape.</summary>
    public decimal? PageWidth { get => Side(p => p.Width); set => Resize(value, null); }
    public decimal? PageHeight { get => Side(p => p.Height); set => Resize(null, value); }

    /// <summary>Unit of a custom size. Changing it keeps the page as large as it was.</summary>
    public object? Unit
    {
        get => Document.Sheet?.Size.Unit;
        set
        {
            if (value is not PaperUnit unit || Document.Sheet is not { } sheet || sheet.Size.Unit == unit) return;
            double Convert(double millimeters) => Math.Round(unit == PaperUnit.Inch ? millimeters / PaperSize.MillimetersPerInch : millimeters, 4);
            Apply(sheet with { Size = sheet.Size with { Unit = unit, Width = Convert(sheet.Size.WidthInMillimeters), Height = Convert(sheet.Size.HeightInMillimeters) } });
        }
    }

    public string UnitSuffix => Document.Sheet?.Size.Unit == PaperUnit.Inch ? "in" : "mm";

    private double PerUnit => (Document.Sheet?.Size.Unit == PaperUnit.Inch ? PaperSize.MillimetersPerInch : 1) / DiagramSheet.MillimetersPerUnit;

    private decimal? Side(Func<System.Windows.Rect, double> side) =>
        Document.Sheet is { } sheet ? (decimal)Math.Round(side(sheet.Page) / PerUnit, 4) : null;

    private void Resize(decimal? width, decimal? height)
    {
        if (Document.Sheet is { } sheet && (width ?? height) is not null)
        {
            var perInch = sheet.Size.Unit == PaperUnit.Inch ? PaperSize.MillimetersPerInch : 1;
            // Rounded inwards, or the converted limit could fall just outside.
            double least = Math.Ceiling(PaperSize.MinSide / perInch * 100) / 100, most = Math.Floor(PaperSize.MaxSide / perInch * 100) / 100;
            var (w, h) = (Math.Clamp((double)(width ?? PageWidth)!, least, most), Math.Clamp((double)(height ?? PageHeight)!, least, most));
            if (w != (double)PageWidth! || h != (double)PageHeight!)
            {
                Apply(sheet with
                {
                    Size = sheet.Size with { Name = "Custom", Width = Math.Min(w, h), Height = Math.Max(w, h) },
                    Orientation = w >= h ? SheetOrientation.Landscape : SheetOrientation.Portrait,
                });
                return;
            }
        }
        Refresh(); // the field may show a value that was not taken
    }

    private void Apply(DiagramSheet? sheet)
    {
        // Margins that were fine on a large page can be too much for a small one.
        if (sheet?.WhyInvalid() is not null) sheet = sheet with { Margins = new(5) };
        Document.Sheet = sheet;
        _owner.ZoomToFit();
    }

    // ---- Watermark. Its parts are switched on and off apart, and keep their settings while off. ----

    public bool HasText
    {
        get => Document.Watermark?.Text is { IsOn: true };
        set => ChangeMark(m => m with { Text = (m.Text ?? new WatermarkText("DRAFT") { IsOn = false }) with { IsOn = value } });
    }

    /// <summary>Without an image yet, this takes effect once a file is chosen.</summary>
    public bool HasLogo
    {
        get => _awaitsLogo || Document.Watermark?.Logo is { IsOn: true };
        set
        {
            LogoError = null;
            _awaitsLogo = value && Document.Watermark?.Logo is null;
            ChangeLogo(l => l with { IsOn = value });
            Refresh();
        }
    }

    public bool HasLogoImage => HasLogo && Document.Watermark?.Logo is not null;
    public bool HasBoth => HasText && HasLogoImage;

    public object? Layout
    {
        get => Document.Watermark?.Layout;
        set { if (value is WatermarkLayout layout && Document.Watermark is not null) ChangeMark(m => m with { Layout = layout }); }
    }

    public string Text
    {
        get => Document.Watermark?.Text?.Text ?? "";
        set => ChangeText(t => t with { Text = value.Trim() });
    }

    /// <summary>The ready-made text in use, if it is one.</summary>
    public string? Preset
    {
        get => _owner.WatermarkTexts.Contains(Text) ? Text : null;
        set { if (value is not null) Text = value; }
    }

    /// <exception cref="ArgumentException">The text is not a color such as #C23B3B.</exception>
    public string Color
    {
        get => Document.Watermark?.Text?.Color ?? "";
        set => ChangeText(t => t with { Color = string.IsNullOrWhiteSpace(value) ? null : value.Trim() });
    }

    // Opacity and size are in percent. No angle or size means the usual one.
    public decimal? TextOpacity { get => Percent(Document.Watermark?.Text?.Opacity); set => ChangeText(t => t with { Opacity = Fraction(value, 0) ?? new WatermarkText("").Opacity }); }
    public decimal? TextAngle { get => (decimal?)Document.Watermark?.Text?.Angle; set => ChangeText(t => t with { Angle = Degrees(value) }); }
    public decimal? TextSize { get => Percent(Document.Watermark?.Text?.Size); set => ChangeText(t => t with { Size = Fraction(value, 1) }); }
    public decimal? LogoOpacity { get => Percent(Document.Watermark?.Logo?.Opacity); set => ChangeLogo(l => l with { Opacity = Fraction(value, 0) ?? new WatermarkLogo(l.Image).Opacity }); }
    public decimal? LogoAngle { get => (decimal?)Document.Watermark?.Logo?.Angle; set => ChangeLogo(l => l with { Angle = Degrees(value) }); }
    public decimal? LogoSize { get => Percent(Document.Watermark?.Logo?.Size); set => ChangeLogo(l => l with { Size = Fraction(value, 1) }); }

    private static decimal? Percent(double? fraction) => fraction is { } f ? (decimal)Math.Round(f * 100, 2) : null;
    private static double? Fraction(decimal? percent, decimal least) => percent is { } p ? (double)Math.Clamp(p, least, 100) / 100 : null;
    private static double? Degrees(decimal? angle) => angle is { } a ? (double)Math.Clamp(a, -360, 360) : null;

    public string? LogoText => Document.Watermark?.Logo?.Image is { } image
        ? UiTexts.Fill($"{image.PixelWidth} × {image.PixelHeight} pixels, {(image.Data.Length + 1023) / 1024} KB") : null;
    /// <summary>Why the last file could not be used.</summary>
    public string? LogoError { get; private set; }

    /// <summary>Uses an image file as the logo. A problem with the file is reported in <see cref="LogoError"/>.</summary>
    public bool LoadLogo(string path)
    {
        try
        {
            var image = WatermarkImage.FromFile(path);
            LogoError = null;
            ChangeMark(m => m with { Logo = m.Logo is { } logo ? logo with { Image = image, IsOn = true } : new WatermarkLogo(image) });
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException) { LogoError = e.Message; }
        Refresh();
        return LogoError is null;
    }

    private void ChangeMark(Func<DiagramWatermark, DiagramWatermark> change) => Document.Watermark = change(Document.Watermark ?? new DiagramWatermark());
    private void ChangeText(Func<WatermarkText, WatermarkText> change)
    {
        if (Document.Watermark?.Text is { } text) ChangeMark(m => m with { Text = change(text) });
    }
    private void ChangeLogo(Func<WatermarkLogo, WatermarkLogo> change)
    {
        if (Document.Watermark?.Logo is { } logo) ChangeMark(m => m with { Logo = change(logo) });
    }

    // ---- Legend ----

    public bool HasLegend
    {
        get => Document.Legend is not null;
        set { if (value != HasLegend) Document.Legend = value ? _lastLegend ?? new ProjectLegend() : null; }
    }

    public bool IsLegendShown => HasSheet && HasLegend;
    public bool AreDetailsShown => IsLegendShown && ShowDetails;
    public bool ShowDetails { get => Document.Legend?.ShowDetails ?? false; set => Change(l => l with { ShowDetails = value }); }
    public bool ShowSymbols { get => Document.Legend?.ShowSymbols ?? false; set => Change(l => l with { ShowSymbols = value }); }
    public bool ShowWireColors { get => Document.Legend?.ShowWireColors ?? false; set => Change(l => l with { ShowWireColors = value }); }
    public object? Corner
    {
        get => Document.Legend?.Corner;
        set { if (value is SheetCorner corner) Change(l => l with { Corner = corner }); }
    }

    /// <summary>The project details, for editing in place.</summary>
    public ObservableCollection<LegendDetailEditor> Details { get; } = [];

    public void AddDetail() => ChangeDetails(d => d.Add(new LegendDetail("")));
    public void RemoveDetail(int index) => ChangeDetails(d => d.RemoveAt(index));
    public void MoveDetailUp(int index) => ChangeDetails(d => index < 1 ? d : d.RemoveAt(index).Insert(index - 1, d[index]));

    internal LegendDetail? Detail(int index) => Document.Legend is { } legend && index < legend.Details.Count ? legend.Details[index] : null;
    internal void SetDetail(int index, LegendDetail detail) { if (Detail(index) is not null) ChangeDetails(d => d.SetItem(index, detail)); }

    private void ChangeDetails(Func<ImmutableList<LegendDetail>, ImmutableList<LegendDetail>> change) => Change(l => l with { Details = change(l.Details) });

    private void Change(Func<ProjectLegend, ProjectLegend> change)
    {
        if (Document.Legend is { } legend) Document.Legend = change(legend);
    }

    // ---- Following the document ----

    internal void Refresh()
    {
        if (_document != Document)
        {
            _document = Document;
            (_lastLegend, _awaitsLogo, LogoError) = (null, false, null);
        }
        if (Document.Watermark?.Logo is not null) _awaitsLogo = false;
        _lastLegend = Document.Legend ?? _lastLegend;

        // Rows are updated in place: a new row would take the keyboard focus away from the field being tabbed to.
        var count = Document.Legend?.Details.Count ?? 0;
        while (Details.Count > count) Details.RemoveAt(Details.Count - 1);
        while (Details.Count < count) Details.Add(new LegendDetailEditor(this, Details.Count));
        foreach (var row in Details) row.Refresh();
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }

    private void UpdatePapers()
    {
        Papers = [NoSheet, .. _owner.PaperSizes.Select(s => new PaperChoice(s.ToString(), s)), CustomSize];
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }
}

/// <summary>One line of the project details in the inspector.</summary>
public sealed class LegendDetailEditor : INotifyPropertyChanged
{
    private readonly DiagramSheetEditor _owner;
    internal LegendDetailEditor(DiagramSheetEditor owner, int index) => (_owner, Index) = (owner, index);

    public event PropertyChangedEventHandler? PropertyChanged;
    public int Index { get; }
    public string Name
    {
        get => _owner.Detail(Index)?.Name ?? "";
        set => _owner.SetDetail(Index, new LegendDetail(value.Trim(), Value));
    }
    public string Value
    {
        get => _owner.Detail(Index)?.Value ?? "";
        set => _owner.SetDetail(Index, new LegendDetail(Name, value.Trim()));
    }
    internal void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    public override string ToString() => string.Join(", ", new[] { Name, Value }.Where(t => t != ""));
}
