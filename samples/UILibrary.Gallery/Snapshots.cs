using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Instruments;
using UILibrary.Wpf.Reports;
using UILibrary.Wpf.Table;

namespace UILibrary.Gallery;

/// <summary>Renders the gallery off screen, for documentation and visual checks.</summary>
internal static class Snapshots
{
    public static async Task RenderAsync(MainWindow window, string folder)
    {
        Directory.CreateDirectory(folder);
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = -10000;
        window.ShowActivated = false;
        window.ShowInTaskbar = false;
        window.Show();

        string[] names = ["table", "fields", "controls", "diagram", "instruments", "piping"];
        for (var i = 0; i < names.Length; i++)
        {
            window.Nav.SelectedIndex = i;
            await Settle(window);
            Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, names[i] + ".png"));
        }

        window.Nav.SelectedIndex = 31;
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "translations.png"));

        window.Nav.SelectedIndex = 18;
        await Settle(window);
        var receiver = Descendants(window).OfType<Pages.ReceiverPage>().First();
        receiver.Live.IsChecked = false;
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "receiver.png"));
        receiver.Spectrum.Band!.ZoomBy(8, 7_200_000);
        receiver.Waterfall.Colors = UILibrary.Wpf.Instruments.ColorScale.Ocean;
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "receiver-zoomed.png"));

        foreach (var (index, name) in new[] { (19, "operator"), (20, "scope"), (21, "process-charts"), (22, "cycle"), (30, "plate") })
        {
            window.Nav.SelectedIndex = index;
            await Settle(window);
            Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, name + ".png"));
        }
        window.Nav.SelectedIndex = 22;
        await Settle(window);
        var cycle = Descendants(window).OfType<Pages.CyclePage>().First();
        cycle.Kind.SelectedItem = Refrigerant.Get("R744");
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "cycle-co2.png"));

        window.Nav.SelectedIndex = 23;
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "guided.png"));
        var guided = Descendants(window).OfType<Pages.GuidedPage>().First();
        guided.NewProject.StepsOrientation = Orientation.Vertical;
        guided.NewProject.CurrentIndex = 1;
        ((UiStep)guided.Release.Items[1]).HasError = true;
        guided.Parts.Groups[0].Items[0].Text = "K1";
        guided.Parts.Groups[0].Items[2].Text = "";
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "guided-errors.png"));

        window.Nav.SelectedIndex = 24;
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "overview.png"));
        var overview = Descendants(window).OfType<Pages.OverviewPage>().First();
        overview.Pages.SelectedIndex = 1;
        overview.Orders.SelectedIndex = 1;
        await Settle(window);
        overview.Period.SetRange(new(2026, 11, 20), new(2026, 12, 23));
        overview.Orders.SelectedIndex = 1;
        overview.Period.IsDropDownOpen = true;
        await Settle(window);
        Save((FrameworkElement)((System.Windows.Controls.Primitives.Popup)overview.Period.Template.FindName("PART_Popup", overview.Period)).Child, Path.Combine(folder, "overview-range.png"));
        overview.Period.IsDropDownOpen = false;
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "overview-cards.png"));
        overview.Pages.IsOpen = false;
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "overview-narrow.png"));

        window.Nav.SelectedIndex = 25;
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "numbers.png"));
        var numbers = Descendants(window).OfType<Pages.NumbersPage>().First();
        numbers.Views.SelectedIndex = 1;
        await Settle(window);
        numbers.Costs.SelectedIndex = 2;
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "numbers-pivot.png"));

        window.Nav.SelectedIndex = 26;
        await Settle(window);
        var planning = Descendants(window).OfType<Pages.PlanningPage>().First();
        planning.Plan.Fit();
        planning.Plan.SelectedTask = planning.Plan.Tasks!.ElementAt(2).Items[1];
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "gantt.png"));
        planning.Views.SelectedIndex = 1;
        await Settle(window);
        planning.Flow.SelectedBox = planning.Flow.Steps[0].Next[0].To.Next[0].To;
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "flow-chart.png"));
        planning.Views.SelectedIndex = 2;
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "organization-chart.png"));

        window.Nav.SelectedIndex = 27;
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "formulas.png"));
        window.Nav.SelectedIndex = 28;
        await Settle(window);
        // A block with its marked words, and what the checks find without waiting for them.
        var code = Descendants(window).OfType<Wpf.CodeEditing.UiCodeEditor>().First();
        code.GoTo(24, 7);
        code.Check();
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "code-editor.png"));

        window.Nav.SelectedIndex = 29;
        var panel = Descendants(window).OfType<Pages.PanelPage>().First();
        foreach (var (index, name) in new[] { (0, "panel-electrical"), (1, "panel-air"), (2, "panel-schedule") })
        {
            panel.Views.SelectedIndex = index;
            await Settle(window);
            Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, name + ".png"));
        }

        window.Nav.SelectedIndex = 32;
        await Settle(window);
        var motors = Descendants(window).OfType<Pages.MotorPage>().First();
        motors.HighPressure.IsChecked = motors.BrokenWire.IsChecked = true;
        motors.Fan.Mode = UILibrary.Wpf.Instruments.MotorMode.Hand;
        motors.Fan.IsRequested = true;
        motors.Module.Channels[7].Value = 0;
        motors.Module.Channels[7].IsForced = true;
        await Task.Delay(5000); // until the compressor stands still
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "motors.png"));

        window.Nav.SelectedIndex = 33;
        var plant = Descendants(window).OfType<Pages.PlantPage>().First();
        plant.Service.IsChecked = plant.Overload.IsChecked = true;
        plant.Load.Value = 112;
        foreach (var (index, name) in new[] { (0, "plant-heat"), (1, "plant-tuning") })
        {
            plant.Views.SelectedIndex = index;
            await Settle(window);
            Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, name + ".png"));
        }

        window.Nav.SelectedIndex = 34;
        var quality = Descendants(window).OfType<Pages.QualityPage>().First();
        foreach (var (index, name) in new[] { (0, "quality"), (1, "energy") })
        {
            quality.Views.SelectedIndex = index;
            await Settle(window);
            Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, name + ".png"));
        }

        window.Nav.SelectedIndex = 35;
        var commissioning = Descendants(window).OfType<Pages.CommissioningPage>().First();
        foreach (var (index, name) in new[] { (0, "loop-check"), (1, "cause-effect"), (2, "logic") })
        {
            commissioning.Views.SelectedIndex = index;
            await Settle(window);
            Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, name + ".png"));
        }

        window.Nav.SelectedIndex = 36;
        var analysis = Descendants(window).OfType<Pages.AlarmAnalysisPage>().First();
        foreach (var (index, name) in new[] { (0, "alarm-statistics"), (1, "event-sequence") })
        {
            analysis.Views.SelectedIndex = index;
            await Settle(window);
            Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, name + ".png"));
        }

        window.Nav.SelectedIndex = 37;
        var pumps = Descendants(window).OfType<Pages.PumpsAndPowerPage>().First();
        foreach (var (index, name) in new[] { (0, "pump-and-program"), (1, "energy-and-power") })
        {
            pumps.Views.SelectedIndex = index;
            await Settle(window);
            Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, name + ".png"));
        }

        window.Nav.SelectedIndex = 38;
        var service = Descendants(window).OfType<Pages.ServicePage>().First();
        foreach (var (index, name) in new[] { (0, "heat-and-manifold"), (1, "registers-and-bus") })
        {
            service.Views.SelectedIndex = index;
            await Settle(window);
            Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, name + ".png"));
        }

        window.Nav.SelectedIndex = 39;
        var records = Descendants(window).OfType<Pages.RecordsPage>().First();
        foreach (var (index, name) in new[] { (0, "temperature-record"), (1, "defrost-and-refrigerant") })
        {
            records.Views.SelectedIndex = index;
            await Settle(window);
            Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, name + ".png"));
        }

        window.Nav.SelectedIndex = 40;
        var health = Descendants(window).OfType<Pages.MotorHealthPage>().First();
        foreach (var (index, name) in new[] { (0, "motor-load-and-starts"), (1, "vibration-trend") })
        {
            health.Views.SelectedIndex = index;
            await Settle(window);
            Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, name + ".png"));
        }

        window.Nav.SelectedIndex = 14;
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "barcodes.png"));
        var codes = Descendants(window).OfType<Pages.BarcodesPage>().First();
        codes.Text.Text = "123";
        codes.Kinds.SelectedItem = UILibrary.Wpf.Barcodes.BarcodeKind.Ean13;
        codes.InTable.BringIntoView();
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "barcodes-table.png"));
        codes.Code.BringIntoView();
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "barcodes-problem.png"));
        await Preview(Descendants(codes.Parts).OfType<UiPrintButton>().First(), "preview-barcodes.png");

        window.Nav.SelectedIndex = 15;
        await Settle(window);
        var wires = Descendants(window).OfType<Pages.WireListPage>().First().Wires;
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "wires.png"));
        foreach (var (column, name) in new[] { (1, "size"), (2, "color"), (5, "part"), (6, "date") })
        {
            wires.CurrentCell = new DataGridCellInfo(wires.Items[column], wires.Columns[column]);
            wires.BeginEdit();
            await Settle(window);
            Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, $"wires-edit-{name}.png"));
            wires.CommitEdit(DataGridEditingUnit.Row, true);
        }
        wires.UnselectAllCells();
        for (var i = 1; i < 6; i++) wires.SelectedCells.Add(new DataGridCellInfo(wires.Items[i], wires.Columns[0]));
        wires.FillSeries();
        wires.AdvancedFilter = FilterGroup.Any(new FilterCondition("Length", FilterOperator.Between, 1m, 3m), FilterGroup.All(new FilterCondition("Part", FilterOperator.Blank), new FilterCondition("Tested", FilterOperator.NotBlank)));
        await Settle(window);
        wires.SelectedCells.Add(new DataGridCellInfo(wires.Items[0], wires.Columns[0]));
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "wires-filtered.png"));
        UiTable.OpenFilterBuilderCommand.Execute(null, wires);
        await SavePopup(window, wires, "PART_BuilderPopup", Path.Combine(folder, "filter-builder.png"));
        UiTable.OpenFilterCommand.Execute(Descendants(wires).OfType<DataGridColumnHeader>().First(h => (h.Column?.Header as string) == "Length"), wires);
        await SavePopup(window, wires, "PART_FilterPopup", Path.Combine(folder, "filter-condition.png"));
        await SavePopup(window, wires, "PART_ViewPopup", Path.Combine(folder, "view-popup.png"));
        wires.ClearFilters();

        window.Nav.SelectedIndex = 16;
        await Settle(window);
        var strip = Descendants(window).OfType<Pages.RowsPage>().First().Terminals;
        strip.SelectedItem = strip.Items[1];
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "rows.png"));
        window.Nav.SelectedIndex = 17;
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "compare.png"));

        window.Nav.SelectedIndex = 13;
        await Settle(window);
        var viewer = Descendants(window).OfType<UILibrary.Pdf.UiPdfViewer>().First();
        viewer.SearchText = "relay";
        await Task.Delay(1500); // pages are drawn and searched on another thread
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "pdf.png"));
        (viewer.Fit, viewer.ShowBookmarks) = (UILibrary.Pdf.PdfFit.WholePage, false);
        viewer.GoTo(4);
        await Task.Delay(800);
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "pdf-drawing.png"));

        window.Nav.SelectedIndex = 7;
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "editors.png"));
        var editors = Descendants(window).OfType<Pages.EditorsPage>().First();
        await SavePopup(window, editors.Approvals, "PART_Popup", Path.Combine(folder, "multi-select-popup.png"));
        await SavePopup(window, editors.WireColor, "PART_Popup", Path.Combine(folder, "color-popup.png"));
        await SavePopup(window, editors.Inspection, "PART_Popup", Path.Combine(folder, "time-popup.png"));
        editors.Operand.Text = "moto";
        await SavePopup(window, editors.Operand, "PART_Popup", Path.Combine(folder, "suggest-popup.png"));

        window.Nav.SelectedIndex = 8;
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "tree.png"));
        var tree = Descendants(window).OfType<Pages.TreePage>().First().Parts;
        var paper = new UiReport { Title = "Parts of the panel" }.Add(tree).CreateDocument().Pages[0].Child;
        paper.UpdateLayout();
        Save(paper, Path.Combine(folder, "tree-report.png"));
        tree.SearchText = "terminal";
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "tree-search.png"));
        tree.SearchText = "";

        window.Nav.SelectedIndex = 9;
        var feedback = Descendants(window).OfType<Pages.FeedbackPage>().First();
        feedback.OnInformation(null, null);
        feedback.OnUndo(null, null);
        feedback.OnWarning(null, null);
        for (var i = 0; i < 3; i++) feedback.OnError(null, null);
        feedback.Messages.Show("Pump panel is saved.", Tone.Success);
        (feedback.Cover.Delay, feedback.Cover.Message, feedback.Cover.Progress) = (TimeSpan.Zero, "Reading sheets", 40);
        feedback.Cover.CancelCommand = new Pages.FeedbackPage.CancelImport(new CancellationTokenSource());
        feedback.Cover.IsBusy = true;
        await Task.Delay(400); // the messages fade in
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "feedback.png"));
        feedback.Cover.IsBusy = false;
        foreach (var (ask, file) in new (Action<object?, RoutedEventArgs?>, string)[] { (feedback.OnMessage, "message.png"), (feedback.OnSaveQuestion, "message-question.png"), (feedback.OnRemove, "message-danger.png") })
        {
            // The call waits for an answer, so the picture is taken from inside it.
            var known = Application.Current.Windows.Cast<Window>().ToList();
            _ = window.Dispatcher.BeginInvoke(DispatcherPriority.SystemIdle, () =>
            {
                var message = Application.Current.Windows.Cast<Window>().Except(known).First();
                Save((FrameworkElement)VisualTreeHelper.GetChild(message, 0), Path.Combine(folder, file));
                message.Close();
            });
            ask(null, null);
        }
        feedback.Messages.Messages!.Clear();

        // The panes as they start, then with one on the edge slid out, one in a window and the others at new places.
        window.Nav.SelectedIndex = 10;
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "docking.png"));
        var docking = Descendants(window).OfType<Pages.DockingPage>().First();
        docking.Host.Activate(docking.WiresPane);
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "docking-edge.png"));
        var others = Application.Current.Windows.Cast<Window>().ToList();
        docking.Host.Float(docking.PropertiesPane, new Rect(-9000, 0, 280, 320));
        docking.Host.Dock(docking.SheetsPane, UILibrary.Wpf.Docking.DockSide.Left);
        docking.Host.DockAsTab(docking.NotesPane, docking.FindingsPane);
        docking.Host.Collapse(docking.DevicesPane);
        docking.Host.Dock(docking.WiresPane, UILibrary.Wpf.Docking.DockSide.Bottom);
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "docking-moved.png"));
        var floating = Application.Current.Windows.Cast<Window>().Except(others).First(w => w.IsVisible);
        Save((FrameworkElement)VisualTreeHelper.GetChild(floating, 0), Path.Combine(folder, "docking-window.png"));
        docking.Host.ResetLayout();

        // The whole ribbon, its letters, and the same with less and less room.
        window.Nav.SelectedIndex = 11;
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "ribbon.png"));
        var ribbon = Descendants(window).OfType<Pages.RibbonPage>().First();
        Press(Key.F10);
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "ribbon-letters.png"));
        Press(Key.H);
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "ribbon-letters-home.png"));
        Press(Key.F10);
        void Press(Key key) => window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        ribbon.Ribbon.HorizontalAlignment = HorizontalAlignment.Left;
        foreach (var width in new[] { 900, 700, 440, 320 })
        {
            ribbon.Ribbon.Width = width;
            await Settle(window);
            Save(ribbon.Ribbon, Path.Combine(folder, $"ribbon-{width}.png"));
        }
        var last = ribbon.Ribbon.Items.OfType<UILibrary.Wpf.Ribbon.UiRibbonTab>().First().Groups.Last(g => g.IsCollapsed);
        last.IsDropDownOpen = true;
        await SavePopup(window, last, "PART_Popup", Path.Combine(folder, "ribbon-group.png"));
        last.IsDropDownOpen = false;
        (ribbon.Ribbon.Width, ribbon.Ribbon.HorizontalAlignment) = (double.NaN, HorizontalAlignment.Stretch);
        ribbon.HasWire.IsChecked = true;
        ribbon.Ribbon.SelectedIndex = 2;
        await Settle(window);
        Save(ribbon.Ribbon, Path.Combine(folder, "ribbon-wire.png"));
        ribbon.Ribbon.SelectedIndex = 0;
        ribbon.Ribbon.IsMinimized = ribbon.Ribbon.IsDropDownOpen = true;
        await SavePopup(window, ribbon.Ribbon, "PART_Popup", Path.Combine(folder, "ribbon-minimized.png"));
        ribbon.Ribbon.IsMinimized = false;

        window.Nav.SelectedIndex = 12;
        await Settle(window);
        var documents = Descendants(window).OfType<Pages.DocumentsPage>().First();
        ((UiDocumentTab)documents.Documents.Items[2]).IsModified = ((UiDocumentTab)documents.Documents.Items[4]).IsModified = true;
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "documents.png"));
        documents.Documents.SelectedItem = documents.CodeTab;
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "code.png"));
        var more = Enumerable.Range(1, 12).Select(i => documents.Open(i == 6 ? "A document with a name that is too long for its tab" : $"Condenser fan {i}")).ToList();
        documents.Documents.SelectedItem = more[6];
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "documents-many.png"));

        // Live data needs a few rounds of reading, so that the trend has a line.
        window.Nav.SelectedIndex = 6;
        var live = Descendants(window).OfType<Pages.LivePage>().First();
        for (var i = 0; i < 100 && (live.Trend.Series[0].Count < 5 || live.Source.Points.Any(p => !p.HasSignal)); i++) await Task.Delay(50);
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "live.png"));
        live.Diagram.BringIntoView();
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "live-drawing.png"));
        live.Points.BringIntoView();
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "live-points.png"));
        window.Nav.SelectedIndex = 5;
        await Settle(window);

        // The piping drawing by itself, with every component below it in a second picture.
        var piping = Descendants(window).OfType<Pages.PipingPage>().First();
        UiExport.Save(piping.Diagram, Path.Combine(folder, "export-piping.png"));
        var sample = piping.Diagram.Document;
        piping.Diagram.Document = Pages.PipingPage.Catalog(piping.Diagram.Library!);
        await Settle(window);
        UiExport.Save(piping.Diagram, Path.Combine(folder, "export-piping-components.png"));
        piping.Diagram.Document = sample;
        await Settle(window);

        // The lower half, with a tooltip on each chart.
        window.Nav.SelectedIndex = 4;
        await Settle(window);
        var page = Descendants(window).OfType<Pages.InstrumentsPage>().First();
        page.Live.IsChecked = false;
        page.History.BringIntoView();
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "instruments-history.png"));
        page.Energy.BringIntoView();
        await Settle(window);
        foreach (var chart in new UIElement[] { page.Trend, page.Energy })
            for (var i = 0; i < 3; i++)
                chart.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(chart)!, 0, chart == page.Trend ? Key.Left : Key.Right) { RoutedEvent = Keyboard.KeyDownEvent });
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "instruments-charts.png"));
        page.Sparklines.BringIntoView();
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "sparklines.png"));
        page.Envelope.BringIntoView();
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "instruments-envelope.png"));
        page.Recorders.BringIntoView();
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "instruments-recorder.png"));

        window.Nav.SelectedIndex = 3;
        await Settle(window);
        // The windows behind the parts list and print buttons.
        var parts = Descendants(window).OfType<UiWiringDiagram>().First().ShowPartsList();
        await SaveWindow(parts, Path.Combine(folder, "parts-list.png"));
        await Preview(Descendants(parts).OfType<UiPrintButton>().First(), "preview-parts.png");
        parts.Close();
        await Preview(Descendants(window).OfType<UiPrintButton>().First(b => b.Target is UiWiringDiagram), "preview-diagram.png");
        await Preview(page.PrintEnergy, "preview-chart.png");
        foreach (var source in new FrameworkElement[] { page.Energy, Descendants(window).OfType<UiWiringDiagram>().First() })
            UiExport.Save(source, Path.Combine(folder, source is UiWiringDiagram ? "export-diagram.png" : "export-chart.png"));

        async Task Preview(UiPrintButton button, string file)
        {
            var before = Application.Current.Windows.Cast<Window>().ToList();
            ((System.Windows.Automation.Provider.IInvokeProvider)new System.Windows.Automation.Peers.ButtonAutomationPeer(button)).Invoke();
            await Settle(window);
            var preview = Application.Current.Windows.Cast<Window>().Except(before).OfType<UiPrintPreview>().First();
            await SaveWindow(preview, Path.Combine(folder, file));
            preview.Close();
        }

        async Task SaveWindow(Window other, string path)
        {
            (other.Left, other.Top) = (-10000, 0);
            await Settle(window);
            await Settle(window);
            Save((FrameworkElement)VisualTreeHelper.GetChild(other, 0), path);
        }

        // Close up, with a wire selected.
        var diagram = Descendants(window).OfType<UiWiringDiagram>().First();
        var full = diagram.Document;
        diagram.ShowDevices = false;
        diagram.Document = new WiringDocument();
        var controller = diagram.Document.AddDevice(diagram.Library!.Find("demo-controller")!, new Point(0, 0), "-A1");
        var module = diagram.Document.AddDevice(diagram.Library.Find("demo-io-14")!, new Point(0, 260), "-A2");
        diagram.Document.AddDevice(diagram.Library.Find("demo-io-8")!, new Point(0, 520), "-A3");
        diagram.Document.AddDevice(diagram.Library.Find("demo-supply")!, new Point(640, 520), "-G1");
        diagram.Document.AddDevice(diagram.Library.Find("demo-drive")!, new Point(0, 780), "-T1");
        var x = 820;
        foreach (var id in new[] { "relay-coil", "contact-no", "contact-nc", "lamp" })
            diagram.Document.AddDevice(diagram.Library.Find(id)!, new Point(x += 60, 580));
        diagram.Document.SymbolStyle = SymbolStyle.NorthAmerican;
        diagram.Document.Connect(new(controller.Id, "BUS-R"), new(module.Id, "BUS-L"));
        diagram.Select(diagram.Document.Connect(new(controller.Id, "41"), new(module.Id, "1")).Id);
        await Settle(window);
        diagram.ZoomToFit();
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "diagram-devices.png"));

        // The refrigeration panel symbols, and every symbol that has a North American drawing.
        async Task Symbols(string file, SymbolStyle style, IEnumerable<DeviceDefinition> definitions)
        {
            diagram.Document = new WiringDocument { SymbolStyle = style };
            double x = 0, y = 0, row = 0;
            foreach (var definition in definitions)
            {
                if (x + definition.Size.Width > 1300) (x, y, row) = (0, y + row + 30, 0);
                diagram.Document.AddDevice(definition, new Point(x, y));
                x += Math.Ceiling(definition.Size.Width / 10) * 10 + 60;
                row = Math.Max(row, definition.Size.Height);
            }
            await Settle(window);
            diagram.ZoomToFit();
            await Settle(window);
            Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, file), scale: 2);
        }
        await Symbols("diagram-refrigeration-1.png", SymbolStyle.Iec, RefrigerationSymbols.All.Where(d => d.Symbol is not null).Take(38));
        await Symbols("diagram-refrigeration-2.png", SymbolStyle.Iec, RefrigerationSymbols.All.Where(d => d.Symbol is not null).Skip(38));
        await Symbols("diagram-refrigeration-boxes.png", SymbolStyle.Iec, RefrigerationSymbols.All.Where(d => d.Symbol is null));
        await Symbols("diagram-north-american.png", SymbolStyle.NorthAmerican, GenericSymbols.All.Concat(RefrigerationSymbols.All).Where(d => d.AlternativeSymbols is not null));
        await Symbols("diagram-contactors.png", SymbolStyle.Iec, Contactors.All);
        await Symbols("diagram-contactors-na.png", SymbolStyle.NorthAmerican, Contactors.All);
        await Symbols("diagram-motor-protection.png", SymbolStyle.Iec, MotorProtection.All);
        await Symbols("diagram-motor-protection-na.png", SymbolStyle.NorthAmerican, MotorProtection.All);
        await Symbols("diagram-relays-supplies.png", SymbolStyle.Iec, ControlRelays.All.Concat(PowerSupplies.All));
        await Symbols("diagram-relays-supplies-na.png", SymbolStyle.NorthAmerican, ControlRelays.All.Concat(PowerSupplies.All));
        await Symbols("diagram-time-relays.png", SymbolStyle.Iec, TimeRelays.All);
        await Symbols("diagram-time-relays-na.png", SymbolStyle.NorthAmerican, TimeRelays.All);
        await Symbols("diagram-fuses-terminals.png", SymbolStyle.Iec, FuseHolders.All.Concat(TerminalBlocks.All));
        await Symbols("diagram-fuses-terminals-na.png", SymbolStyle.NorthAmerican, FuseHolders.All.Concat(TerminalBlocks.All));
        await Symbols("diagram-breakers-surge.png", SymbolStyle.Iec, CircuitBreakers.All.Concat(SurgeProtectors.All));
        await Symbols("diagram-breakers-surge-na.png", SymbolStyle.NorthAmerican, CircuitBreakers.All.Concat(SurgeProtectors.All));
        diagram.ShowDevices = true;

        // A text that is selected, then one being typed.
        diagram.Document = DiagramJson.Load(DiagramJson.Save(full), diagram.Library);
        var note = diagram.Document.AddText("Torque to the maker's data", new Point(700, 230));
        diagram.Document.UpdateText(note.Id, t => t with { FontSize = 20, IsBold = true });
        diagram.Select(note.Id);
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "diagram-text.png"));
        diagram.EditText(diagram.Document.Texts[0].Id);
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "diagram-text-typing.png"));
        diagram.EndTextEdit();

        // The page with a logo and a text, both ways, and a legend that needs more columns on a smaller sheet.
        diagram.Document = DiagramJson.Load(DiagramJson.Save(full), diagram.Library);
        using (var logo = Application.GetResourceStream(new Uri("/Assets/sample-logo.png", UriKind.Relative)).Stream)
        using (var bytes = new MemoryStream())
        {
            logo.CopyTo(bytes);
            diagram.Document.Watermark = new DiagramWatermark { Logo = new(WatermarkImage.FromBytes(bytes.ToArray())), Text = new("CONFIDENTIAL") };
        }
        diagram.Document.SymbolStyle = SymbolStyle.NorthAmerican;
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "diagram-logo.png"));
        diagram.Document.Watermark = diagram.Document.Watermark with { Layout = WatermarkLayout.Stacked };
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "diagram-logo-stacked.png"));

        // Fitted while empty, so that the devices stay out of view.
        diagram.Document = new WiringDocument { Sheet = new DiagramSheet(PaperSizes.Find("ANSI A")!), Legend = new ProjectLegend() };
        await Settle(window);
        foreach (var definition in diagram.Library.Definitions.Except(RefrigerationSymbols.All).Except(Contactors.All).Except(MotorProtection.All).Except(ControlRelays.All).Except(TimeRelays.All).Except(PowerSupplies.All).Except(FuseHolders.All).Except(TerminalBlocks.All).Except(CircuitBreakers.All).Except(SurgeProtectors.All)) diagram.Document.AddDevice(definition, new Point(9000, 0));
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "diagram-legend.png"));
        diagram.Document = full;

        window.Nav.SelectedIndex = 1;
        await Settle(window);
        var combo = Descendants(Descendants(window).OfType<Pages.FieldsPage>().First()).OfType<ComboBox>().First(c => c.IsVisible);
        await SavePopup(window, combo, "PART_Popup", Path.Combine(folder, "combo-popup.png"));
        var date = Descendants(window).OfType<DatePicker>().First(c => c.IsVisible);
        await SavePopup(window, date, "PART_Popup", Path.Combine(folder, "date-popup.png"));

        window.Nav.SelectedIndex = 0;
        await Settle(window);
        var table = Descendants(window).OfType<UiTable>().First();
        table.SelectedIndex = 2;
        var header = Descendants(table).OfType<DataGridColumnHeader>().First(h => (h.Column?.Header as string) == "Customer");
        UiTable.OpenFilterCommand.Execute(header, table);
        await SavePopup(window, table, "PART_FilterPopup", Path.Combine(folder, "filter-popup.png"));

        table.SearchText = "gran 2026";
        var plain = Report(table).Pages;
        table.SetColumnFilter(table.Columns.First(c => (string)c.Header == "Status"), ["On hold", "Processing"]);
        table.GroupBy = "Region";
        table.SearchText = "gran";
        UiExport.Save(table, Path.Combine(folder, "orders.xlsx"));
        UiExport.Save(table, Path.Combine(folder, "orders.csv"));
        var pages = plain.Concat(Report(table).Pages).ToList();
        foreach (var (sheet, number) in pages.Select((p, n) => (p.Child, n + 1)))
            Save(sheet, Path.Combine(folder, $"report-{number}.png"));
        window.ApplyTheme(Color.FromRgb(0x7C, 0x5C, 0xFF));
        window.Width = 900;
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "table-filtered-violet.png"));
        Descendants(table).OfType<ScrollViewer>().First(v => v.Name == "DG_ScrollViewer").ScrollToRightEnd();
        await Settle(window);
        Save((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.Combine(folder, "table-scrolled.png"));
    }

    /// <summary>Text, a table over several pages and a chart, in no window, as when an app prints them.</summary>
    private static FixedDocument Report(UiTable orders)
    {
        var chart = new UiBarChart { Label = "Energy by motor", Unit = "kWh", Format = "0.0", Height = 220 };
        foreach (var (name, value) in new[] { ("Compressor", 58.4), ("Condenser fan", 21.7), ("Evaporator fan", 17.2), ("Pump", 33.9) }) chart.Items.Add(new BarItem(name, value));
        return new UiReport { Title = "Order report" }.AddText("Sample data").Add(orders).Add(chart).CreateDocument();
    }

    private static async Task SavePopup(Window window, Control owner, string part, string path)
    {
        var popup = (Popup)owner.Template.FindName(part, owner);
        popup.IsOpen = true;
        await Settle(window);
        Save((FrameworkElement)popup.Child, path);
        popup.IsOpen = false;
    }

    private static async Task Settle(Window window)
    {
        for (var i = 0; i < 3; i++) await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.SystemIdle);
    }

    private static void Save(FrameworkElement element, string path, double scale = 1)
    {
        var size = new Size(element.ActualWidth, element.ActualHeight);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
            context.DrawRectangle(new VisualBrush(element)
            {
                Stretch = Stretch.None, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(size),
            }, null, new Rect(size));
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(size.Width * scale), (int)Math.Ceiling(size.Height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(bitmap) } };
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var inner in Descendants(child)) yield return inner;
        }
    }
}
