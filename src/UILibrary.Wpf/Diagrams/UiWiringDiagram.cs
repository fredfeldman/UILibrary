using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;

namespace UILibrary.Wpf.Diagrams;

/// <summary>
/// Wiring-diagram editor: a device list, a drawing surface and an inspector. The diagram itself is the
/// <see cref="Document"/>, which can be built, checked and saved without the control.
/// </summary>
/// <remarks>
/// Drag from a terminal to another to wire them. The wheel scrolls, Ctrl+wheel zooms and the middle button pans.
/// Double-click a text to edit it. Delete, Ctrl+Z, Ctrl+Y, Ctrl+A, Ctrl+X, Ctrl+C, Ctrl+V, Ctrl+D, Ctrl+H and the arrow keys work while the drawing has focus.
/// </remarks>
[TemplatePart(Name = "PART_Surface", Type = typeof(WiringDiagramSurface))]
[TemplatePart(Name = "PART_Devices", Type = typeof(ListBox))]
public partial class UiWiringDiagram : Control
{
    public const double MinZoom = 0.02, MaxZoom = 4;

    public static readonly RoutedCommand RotateCommand = new(nameof(RotateCommand), typeof(UiWiringDiagram));
    public static readonly RoutedCommand ResetWirePathCommand = new(nameof(ResetWirePathCommand), typeof(UiWiringDiagram));
    public static readonly RoutedCommand ReversePipeCommand = new(nameof(ReversePipeCommand), typeof(UiWiringDiagram));
    /// <summary>Lets the user place a text on the drawing. See <see cref="StartPlacingText"/>.</summary>
    public static readonly RoutedCommand AddTextCommand = new(nameof(AddTextCommand), typeof(UiWiringDiagram));
    public static readonly RoutedCommand ShowPartsListCommand = new(nameof(ShowPartsListCommand), typeof(UiWiringDiagram));
    public static readonly RoutedCommand ZoomToFitCommand = new(nameof(ZoomToFitCommand), typeof(UiWiringDiagram));
    public static readonly RoutedCommand ZoomInCommand = new(nameof(ZoomInCommand), typeof(UiWiringDiagram));
    public static readonly RoutedCommand ZoomOutCommand = new(nameof(ZoomOutCommand), typeof(UiWiringDiagram));

    /// <summary>These edit the legend and the watermark. The parameter of the last two is a <see cref="LegendDetailEditor"/>.</summary>
    public static readonly RoutedCommand ChooseLogoCommand = new(nameof(ChooseLogoCommand), typeof(UiWiringDiagram));
    public static readonly RoutedCommand AddLegendDetailCommand = new(nameof(AddLegendDetailCommand), typeof(UiWiringDiagram));
    public static readonly RoutedCommand RemoveLegendDetailCommand = new(nameof(RemoveLegendDetailCommand), typeof(UiWiringDiagram));
    public static readonly RoutedCommand MoveLegendDetailUpCommand = new(nameof(MoveLegendDetailUpCommand), typeof(UiWiringDiagram));

    private WiringDiagramSurface? _surface;
    private ListBox? _devices;
    private Point? _dragStart;

    static UiWiringDiagram()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiWiringDiagram), new FrameworkPropertyMetadata(typeof(UiWiringDiagram)));
        FocusableProperty.OverrideMetadata(typeof(UiWiringDiagram), new FrameworkPropertyMetadata(false));
    }

    public UiWiringDiagram()
    {
        PaperSizes = new(Diagrams.PaperSizes.All);
        WatermarkTexts = new(Diagrams.WatermarkTexts.All);
        SheetEditor = new DiagramSheetEditor(this);
        Finder = new DiagramFinder(this);
        BindEdit(ApplicationCommands.Undo, () => Document.Undo(), () => Document.CanUndo);
        BindEdit(ApplicationCommands.Redo, () => Document.Redo(), () => Document.CanRedo);
        BindEdit(ResetWirePathCommand, () => Document.ResetWirePaths(Selection.Ids), () => Document.Wires.Any(w => w.Path is not null && Selection.Ids.Contains(w.Id)));
        BindEdit(RotateCommand, () => RotateSelection(), () => Document.Devices.Any(d => Selection.Ids.Contains(d.Id)));
        BindEdit(ApplicationCommands.Delete, DeleteSelection, () => Selection.Count > 0);
        Bind(ApplicationCommands.SelectAll, SelectAll, () => Document.Devices.Count + Document.Texts.Count > 0);
        BindEdit(AddTextCommand, StartPlacingText, () => _surface is not null);
        BindEdit(ReversePipeCommand, () => Document.ReversePipes(Selection.Ids), () => Document.Wires.Any(w => w.IsPipe && Selection.Ids.Contains(w.Id)));
        Bind(ShowPartsListCommand, () => ShowPartsList(), () => Document.Devices.Count > 0);
        Bind(ZoomToFitCommand, ZoomToFit, () => Document.Devices.Count + Document.Texts.Count > 0 || Document.Sheet is not null);
        Bind(ZoomInCommand, () => ZoomBy(1.25), () => Zoom < MaxZoom);
        Bind(ZoomOutCommand, () => ZoomBy(0.8), () => Zoom > MinZoom);
        BindEdit(ChooseLogoCommand, ChooseLogo, () => Document.Sheet is not null);
        BindEdit(AddLegendDetailCommand, () => SheetEditor.AddDetail(), () => Document.Legend is not null);
        Bind(RemoveLegendDetailCommand, row => SheetEditor.RemoveDetail(row), _ => true);
        Bind(MoveLegendDetailUpCommand, row => SheetEditor.MoveDetailUp(row), row => row > 0);
        BindEditing();
        Rules.CollectionChanged += (_, _) => RunRules();
        SetCurrentValue(LibraryProperty, DeviceLibrary.CreateDefault());
        SetCurrentValue(DocumentProperty, new WiringDocument());
    }

    // Text boxes in the inspector have their own undo, delete and select all, so only the drawing's and the
    // toolbar's commands count.
    private void Bind(ICommand command, Action execute, Func<bool> canExecute) => CommandBindings.Add(new CommandBinding(command,
        (_, e) => { if (IsOurs(e)) { execute(); e.Handled = true; } },
        (_, e) => { if (IsOurs(e)) { e.CanExecute = canExecute(); e.Handled = true; } }));

    private void Bind(ICommand command, Action<int> execute, Func<int, bool> canExecute) => CommandBindings.Add(new CommandBinding(command,
        (_, e) => { if (e.Parameter is LegendDetailEditor row && !IsReadOnly) { execute(row.Index); e.Handled = true; } },
        (_, e) => { if (e.Parameter is LegendDetailEditor row) { e.CanExecute = !IsReadOnly && canExecute(row.Index); e.Handled = true; } }));

    private bool IsOurs(RoutedEventArgs e) => e.OriginalSource == this || (_surface is not null && e.OriginalSource == _surface);

    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(UiWiringDiagram), new PropertyMetadata(null));
    public static readonly DependencyProperty ToolbarContentProperty = DependencyProperty.Register(
        nameof(ToolbarContent), typeof(object), typeof(UiWiringDiagram), new PropertyMetadata(null));
    public static readonly DependencyProperty DocumentProperty = DependencyProperty.Register(
        nameof(Document), typeof(WiringDocument), typeof(UiWiringDiagram),
        new PropertyMetadata(null, OnDocumentChanged, (_, value) => value ?? new WiringDocument()));
    public static readonly DependencyProperty LibraryProperty = DependencyProperty.Register(
        nameof(Library), typeof(DeviceLibrary), typeof(UiWiringDiagram),
        new PropertyMetadata(null, (d, _) => ((UiWiringDiagram)d).UpdateDeviceList()));
    public static readonly DependencyProperty DeviceSearchProperty = DependencyProperty.Register(
        nameof(DeviceSearch), typeof(string), typeof(UiWiringDiagram),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiWiringDiagram)d).DeviceList?.Refresh()));
    public static readonly DependencyProperty PanModeProperty = DependencyProperty.Register(
        nameof(PanMode), typeof(bool), typeof(UiWiringDiagram), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));
    public static readonly DependencyProperty SnapToGridProperty = DependencyProperty.Register(
        nameof(SnapToGrid), typeof(bool), typeof(UiWiringDiagram),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            (d, e) => ((UiWiringDiagram)d).Document.SnapToGrid = (bool)e.NewValue));
    public static readonly DependencyProperty ShowDevicesProperty = DependencyProperty.Register(
        nameof(ShowDevices), typeof(bool), typeof(UiWiringDiagram), new PropertyMetadata(true));
    public static readonly DependencyProperty ShowInspectorProperty = DependencyProperty.Register(
        nameof(ShowInspector), typeof(bool), typeof(UiWiringDiagram), new PropertyMetadata(true));
    public static readonly DependencyProperty ShowPrintButtonProperty = DependencyProperty.Register(
        nameof(ShowPrintButton), typeof(bool), typeof(UiWiringDiagram), new PropertyMetadata(false));
    public static readonly DependencyProperty ShowExportButtonProperty = DependencyProperty.Register(
        nameof(ShowExportButton), typeof(bool), typeof(UiWiringDiagram), new PropertyMetadata(false));
    public static readonly DependencyProperty ShowPartsListButtonProperty = DependencyProperty.Register(
        nameof(ShowPartsListButton), typeof(bool), typeof(UiWiringDiagram), new PropertyMetadata(false));
    public static readonly DependencyProperty ZoomProperty = DependencyProperty.Register(
        nameof(Zoom), typeof(double), typeof(UiWiringDiagram),
        new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            (d, _) => ((UiWiringDiagram)d)._surface?.OnZoomChanged(),
            (_, value) => (double)value is var zoom && double.IsNaN(zoom) ? 1.0 : Math.Clamp((double)value, MinZoom, MaxZoom)));

    public static readonly DependencyProperty ZonesProperty = DependencyProperty.Register(
        nameof(Zones), typeof(SheetZones), typeof(UiWiringDiagram), new PropertyMetadata(null, (d, _) => ((UiWiringDiagram)d)._surface?.InvalidateVisual()));

    private static readonly DependencyPropertyKey DeviceListKey = DependencyProperty.RegisterReadOnly(
        nameof(DeviceList), typeof(ICollectionView), typeof(UiWiringDiagram), new PropertyMetadata(null));
    public static readonly DependencyProperty DeviceListProperty = DeviceListKey.DependencyProperty;
    private static readonly DependencyPropertyKey IssuesKey = DependencyProperty.RegisterReadOnly(
        nameof(Issues), typeof(IReadOnlyList<DiagramIssue>), typeof(UiWiringDiagram), new PropertyMetadata(Array.Empty<DiagramIssue>()));
    public static readonly DependencyProperty IssuesProperty = IssuesKey.DependencyProperty;
    private static readonly DependencyPropertyKey StatusTextKey = DependencyProperty.RegisterReadOnly(
        nameof(StatusText), typeof(string), typeof(UiWiringDiagram), new PropertyMetadata(""));
    public static readonly DependencyProperty StatusTextProperty = StatusTextKey.DependencyProperty;

    public string? Title { get => (string?)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    /// <summary>Extra toolbar content, shown after the title.</summary>
    public object? ToolbarContent { get => GetValue(ToolbarContentProperty); set => SetValue(ToolbarContentProperty, value); }
    public WiringDocument Document { get => (WiringDocument)GetValue(DocumentProperty); set => SetValue(DocumentProperty, value); }
    /// <summary>The devices offered in the list.</summary>
    public DeviceLibrary? Library { get => (DeviceLibrary?)GetValue(LibraryProperty); set => SetValue(LibraryProperty, value); }
    public string DeviceSearch { get => (string)GetValue(DeviceSearchProperty); set => SetValue(DeviceSearchProperty, value); }
    /// <summary>Makes an app's own entries for the menu of the right mouse button, for the selected devices. It is asked each time the menu opens.</summary>
    public Func<IReadOnlyList<DiagramDevice>, IEnumerable<Control>>? DeviceMenu { get; set; }
    /// <summary>The left button moves the view, instead of selecting and wiring. Escape ends it.</summary>
    public bool PanMode { get => (bool)GetValue(PanModeProperty); set => SetValue(PanModeProperty, value); }
    /// <summary>Applied to the document, also when it is replaced.</summary>
    public bool SnapToGrid { get => (bool)GetValue(SnapToGridProperty); set => SetValue(SnapToGridProperty, value); }
    public bool ShowDevices { get => (bool)GetValue(ShowDevicesProperty); set => SetValue(ShowDevicesProperty, value); }
    public bool ShowInspector { get => (bool)GetValue(ShowInspectorProperty); set => SetValue(ShowInspectorProperty, value); }
    /// <summary>Shows a <see cref="Reports.UiPrintButton"/> in the toolbar. Its Printing event bubbles to here.</summary>
    public bool ShowPrintButton { get => (bool)GetValue(ShowPrintButtonProperty); set => SetValue(ShowPrintButtonProperty, value); }
    /// <summary>Shows a <see cref="Reports.UiExportButton"/> in the toolbar.</summary>
    public bool ShowExportButton { get => (bool)GetValue(ShowExportButtonProperty); set => SetValue(ShowExportButtonProperty, value); }
    /// <summary>Shows a button in the toolbar for <see cref="ShowPartsList"/>.</summary>
    public bool ShowPartsListButton { get => (bool)GetValue(ShowPartsListButtonProperty); set => SetValue(ShowPartsListButtonProperty, value); }
    public double Zoom { get => (double)GetValue(ZoomProperty); set => SetValue(ZoomProperty, value); }
    /// <summary>Columns and rows marked along the edge of the sheet, for cross-references. Not part of the document.</summary>
    public SheetZones? Zones { get => (SheetZones?)GetValue(ZonesProperty); set => SetValue(ZonesProperty, value); }
    /// <summary>A short text shown under a symbol's tag, such as where the device continues. Not part of the document.
    /// Call <see cref="RefreshNotes"/> when its result changes without an edit here.</summary>
    public Func<DiagramDevice, string?>? DeviceNote { get => _deviceNote; set { _deviceNote = value; RefreshNotes(); } }
    private Func<DiagramDevice, string?>? _deviceNote;
    public void RefreshNotes() => _surface?.ForgetContent();
    public ICollectionView? DeviceList => (ICollectionView?)GetValue(DeviceListProperty);
    /// <summary>The checks to run after each edit. Starts with the library's own; add or remove as needed.</summary>
    public ObservableCollection<IDiagramRule> Rules { get; } = [new ExpansionRule(), new SheetRule(), new PipeRule(), new TerminalChoiceRule()];
    /// <summary>What <see cref="Rules"/> found, kept up to date.</summary>
    public IReadOnlyList<DiagramIssue> Issues => (IReadOnlyList<DiagramIssue>)GetValue(IssuesProperty);
    public string StatusText => (string)GetValue(StatusTextProperty);
    public DiagramSelection Selection { get; } = new();
    /// <summary>The sizes offered for the sheet. Starts with <see cref="PaperSizes.All"/>; add or remove as needed.</summary>
    public ObservableCollection<PaperSize> PaperSizes { get; }
    /// <summary>The ready-made texts offered for the watermark. Starts with <see cref="WatermarkTexts.All"/>.</summary>
    public ObservableCollection<string> WatermarkTexts { get; }
    /// <summary>Edits the sheet, watermark and legend. The inspector shows it when nothing is selected.</summary>
    public DiagramSheetEditor SheetEditor { get; }

    // ---- Editing ----

    /// <summary>Selects devices, wires and texts by id. Unknown ids are ignored.</summary>
    public void Select(params IEnumerable<string> ids)
    {
        Selection.Set(Document, ids);
        _surface?.InvalidateVisual();
        SetStatus(null);
        CommandManager.InvalidateRequerySuggested();
    }

    public void SelectAll() => Select(Document.Devices.Select(d => d.Id).Concat(Document.Wires.Select(w => w.Id)).Concat(Document.Texts.Select(t => t.Id)));

    /// <summary>Turns each selected device around its own middle, clockwise for a positive multiple of 90 degrees.</summary>
    public void RotateSelection(int degrees = 90) => Document.Rotate([.. Selection.Ids], degrees);

    public void DeleteSelection() => Document.Delete([.. Selection.Ids]);

    /// <summary>Adds a device in the middle of the view, beside any device already there, and selects it.</summary>
    public DiagramDevice AddDevice(DeviceDefinition definition)
    {
        var center = _surface?.ViewCenter ?? new Point(200, 200);
        var spot = new Rect(center - (Vector)definition.Size / 2, definition.Size);
        while (Document.Devices.FirstOrDefault(d => Rect.Inflate(d.Bounds, 20, 20).IntersectsWith(spot)) is { } other)
            spot.X = other.Bounds.Right + 40;
        return AddDevice(definition, spot.TopLeft);
    }

    internal DiagramDevice AddDevice(DeviceDefinition definition, Point position, int rotation = 0, WiringDiagramSurface.Insertion? into = null)
    {
        DiagramDevice device = null!;
        Document.AsOneStep(() =>
        {
            device = Document.AddDevice(definition, position);
            if (rotation != 0)
            {
                Document.Rotate([device.Id], rotation);
                // Turning keeps the middle; the place is meant for the turned device.
                Document.MoveDevices([device.Id], position - Document.State.FindDevice(device.Id)!.Position);
                device = Document.State.FindDevice(device.Id)!;
            }
            if (into is { } i) Document.InsertInWire(i.WireId, new(device.Id, i.From), new(device.Id, i.To));
        });
        Select(device.Id);
        DeviceAdded?.Invoke(this, device);
        return device;
    }

    /// <summary>A device was added by the user or with <see cref="AddDevice(DeviceDefinition)"/>, but not one added to the document in code.</summary>
    public event EventHandler<DiagramDevice>? DeviceAdded;

    /// <summary>The device that hangs on the pointer until a click on the drawing puts it down. See <see cref="StartPlacing"/>.</summary>
    public DeviceDefinition? Placing { get; private set; }
    public event EventHandler? PlacingChanged;

    /// <summary>Lets the next click on the drawing place this device. With Shift held down, more follow; Escape and the right button stop.</summary>
    public void StartPlacing(DeviceDefinition definition)
    {
        if (IsReadOnly) return;
        (Placing, IsPlacingText) = (definition, false);
        _surface?.EndTextEdit();
        _surface?.ShowGhost(definition);
        _surface?.Focus(); // for R and Escape
        ShowPlacingHelp();
        PlacingChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>True while the next click on the drawing opens a new text.</summary>
    public bool IsPlacingText { get; private set; }

    /// <summary>
    /// Lets the user click where a text goes, or drag to set its width, and then type it on the drawing. Escape and the right button stop.
    /// To add a text in code, use <see cref="WiringDocument.AddText"/>.
    /// </summary>
    public void StartPlacingText()
    {
        if (IsReadOnly) return;
        StopPlacing();
        _surface?.EndTextEdit();
        IsPlacingText = true;
        _surface?.Focus(); // for Escape
        SetStatus(UiTexts.Get("Click where the text goes, or drag to set its width  ·  Esc stops"));
        PlacingChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Opens a text of the drawing for typing.</summary>
    public void EditText(string id)
    {
        if (Document.Texts.FirstOrDefault(t => t.Id == id) is not { } text) throw new ArgumentException($"There is no text '{id}'.", nameof(id));
        if (IsReadOnly) return;
        StopPlacing();
        Select(id);
        _surface?.EditText(text);
    }

    /// <summary>
    /// Takes over a text that the user is still typing. That happens by itself when the user clicks elsewhere; call this before
    /// saving or printing with a shortcut key, which leaves the focus in the text.
    /// </summary>
    public void EndTextEdit() => _surface?.EndTextEdit();

    public void StopPlacing()
    {
        if (Placing is null && !IsPlacingText) return;
        (Placing, IsPlacingText) = (null, false);
        _surface?.ShowGhost(null);
        SetStatus(null);
        PlacingChanged?.Invoke(this, EventArgs.Empty);
    }

    internal void ShowPlacingHelp() => SetStatus(UiTexts.Fill($"Click on the drawing to place {Placing?.Name}  ·  Shift+click for several  ·  R turns it  ·  Esc stops"));

    private void ChooseLogo()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Title = UiTexts.Get("Choose a logo"), Filter = "Images (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg" };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true) SheetEditor.LoadLogo(dialog.FileName);
    }

    /// <summary>
    /// Opens a window with the parts of the drawing (BOM), which follows later edits. Selecting a row selects its devices here.
    /// To show the list elsewhere, use a <see cref="UiPartsList"/>.
    /// </summary>
    public Window ShowPartsList()
    {
        if (_partsWindow is not null)
        {
            _partsWindow.Activate();
            return _partsWindow;
        }
        var project = Document.Legend?.Details.Find(d => d.Name == "Project")?.Value;
        var list = new UiPartsList { BorderThickness = new Thickness(0), Title = UiTexts.Get("Parts list: ") + (string.IsNullOrWhiteSpace(project) ? Title ?? "drawing" : project) };
        list.SetBinding(UiPartsList.DocumentProperty, new Binding(nameof(Document)) { Source = this });
        list.SelectionChanged += (_, _) => { if (list.SelectedItems.Count > 0) Select(list.SelectedItems.OfType<PartsListEntry>().SelectMany(p => p.DeviceIds)); };
        _partsWindow = new Controls.UiWindow
        {
            Title = UiTexts.Get("Parts list"), Width = 1000, Height = 560, MinWidth = 560, MinHeight = 260, Content = list,
            Owner = Window.GetWindow(this), WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        Theming.ThemeManager.Share(this, _partsWindow);
        _partsWindow.Closed += (_, _) => _partsWindow = null;
        _partsWindow.Show();
        return _partsWindow;
    }
    private Window? _partsWindow;

    /// <summary>Scales and centers the view on the sheet and everything on the diagram.</summary>
    public void ZoomToFit() => _surface?.ZoomToFit();

    private void ZoomBy(double factor) => _surface?.ZoomAt(new Point(_surface.ActualWidth / 2, _surface.ActualHeight / 2), factor);

    /// <summary>Shows a message in the footer. Null shows the totals.</summary>
    internal void SetStatus(string? text) => SetValue(StatusTextKey, text ?? Totals()
        + (Selection.Count > 0 ? UiTexts.Fill($"  ·  {Selection.Count} selected") : ""));

    private string Totals()
    {
        var pipes = Document.Wires.Count(w => w.IsPipe);
        var wires = Document.Wires.Count - pipes;
        return UiTexts.Fill($"{Document.Devices.Count} devices") + (wires > 0 || pipes == 0 ? UiTexts.Fill($"  ·  {wires} wires") : "") + (pipes > 0 ? UiTexts.Fill($"  ·  {pipes} pipes") : "")
            + (Document.Texts.Count > 0 ? "  ·  " + (Document.Texts.Count == 1 ? UiTexts.Get("1 text") : UiTexts.Fill($"{Document.Texts.Count} texts")) : "");
    }

    private static void OnDocumentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var diagram = (UiWiringDiagram)d;
        // Weak, so that a document kept by the app does not keep every control that showed it.
        if (e.OldValue is WiringDocument old) WeakEventManager<WiringDocument, EventArgs>.RemoveHandler(old, nameof(WiringDocument.Changed), diagram.OnEdited);
        var document = (WiringDocument)e.NewValue;
        WeakEventManager<WiringDocument, EventArgs>.AddHandler(document, nameof(WiringDocument.Changed), diagram.OnEdited);
        document.SnapToGrid = diagram.SnapToGrid;
        diagram.StopPlacing();
        diagram._surface?.EndTextEdit();
        diagram.Selection.Set(document, []);
        diagram.OnEdited(document, EventArgs.Empty);
        diagram.FitSoon();
    }

    private void OnEdited(object? sender, EventArgs e)
    {
        _surface?.OnDocumentEdited();
        RunRules();
        Select([.. Selection.Ids]);
        SheetEditor.Refresh();
        if (Finder.IsOpen) Finder.Refresh();
    }

    /// <summary>Runs the checks again, for when a rule's own settings changed.</summary>
    public void RunRules() => SetValue(IssuesKey, Rules.SelectMany(r => r.Check(Document.State)).ToArray());

    // ---- Device list ----

    private void UpdateDeviceList()
    {
        var view = new ListCollectionView((System.Collections.IList?)Library?.Definitions ?? Array.Empty<DeviceDefinition>())
        {
            Filter = item => item is DeviceDefinition d && (DeviceSearch ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .All(word => $"{d.Name} {d.Category} {d.PartNumber}".Contains(word, StringComparison.CurrentCultureIgnoreCase)),
        };
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(DeviceDefinition.Category)));
        SetValue(DeviceListKey, view);
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (_devices is not null)
        {
            _devices.MouseDoubleClick -= OnDeviceDoubleClick;
            _devices.KeyDown -= OnDeviceKey;
            _devices.PreviewMouseLeftButtonDown -= OnDeviceMouseDown;
            _devices.PreviewMouseMove -= OnDeviceMouseMove;
        }
        _surface?.EndTextEdit();
        if (_surface is not null) _surface.Owner = null;
        _surface = GetTemplateChild("PART_Surface") as WiringDiagramSurface;
        _devices = GetTemplateChild("PART_Devices") as ListBox;
        if (_surface is not null) _surface.Owner = this;
        HookFindBar();
        if (_devices is null) return;
        _devices.MouseDoubleClick += OnDeviceDoubleClick;
        _devices.KeyDown += OnDeviceKey;
        _devices.PreviewMouseLeftButtonDown += OnDeviceMouseDown;
        _devices.PreviewMouseMove += OnDeviceMouseMove;
    }

    private static DeviceDefinition? DefinitionAt(object source) =>
        (source as FrameworkElement)?.DataContext as DeviceDefinition;

    private void OnDeviceDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (!IsReadOnly && e.ChangedButton == MouseButton.Left && DefinitionAt(e.OriginalSource) is { } definition) AddDevice(definition);
    }

    private void OnDeviceKey(object sender, KeyEventArgs e)
    {
        if (IsReadOnly || e.Key != Key.Enter || _devices?.SelectedItem is not DeviceDefinition definition) return;
        AddDevice(definition);
        e.Handled = true;
    }

    private void OnDeviceMouseDown(object sender, MouseButtonEventArgs e) =>
        _dragStart = DefinitionAt(e.OriginalSource) is null ? null : e.GetPosition(this);

    private void OnDeviceMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _dragStart is not { } start || _devices is null) return;
        var moved = e.GetPosition(this) - start;
        if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        _dragStart = null;
        if (_devices.SelectedItem is DeviceDefinition definition)
            DragDrop.DoDragDrop(_devices, new DataObject(typeof(DeviceDefinition), definition), DragDropEffects.Copy);
    }
}
