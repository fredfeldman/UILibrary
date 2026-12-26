using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Reports;

/// <summary>Saves its <see cref="Target"/> to a file the user chooses: a table as Excel, Word or CSV, a wiring diagram as a picture or for a CAD program, and a chart, gauge or barcode as a picture.</summary>
public class UiExportButton : Button
{
    static UiExportButton() => DefaultStyleKeyProperty.OverrideMetadata(typeof(UiExportButton), new FrameworkPropertyMetadata(typeof(UiExportButton)));

    public static readonly DependencyProperty TargetProperty = DependencyProperty.Register(nameof(Target), typeof(FrameworkElement), typeof(UiExportButton), new PropertyMetadata(null));
    public static readonly DependencyProperty FileNameProperty = DependencyProperty.Register(nameof(FileName), typeof(string), typeof(UiExportButton), new PropertyMetadata(null));

    /// <summary>A <see cref="UiTable"/>, a <see cref="UiWiringDiagram"/>, or a chart, gauge or <see cref="Barcodes.UiBarcode"/>.</summary>
    public FrameworkElement? Target { get => (FrameworkElement?)GetValue(TargetProperty); set => SetValue(TargetProperty, value); }
    /// <summary>The name offered, without extension. Null uses the target's title.</summary>
    public string? FileName { get => (string?)GetValue(FileNameProperty); set => SetValue(FileNameProperty, value); }

    protected override void OnClick()
    {
        base.OnClick();
        if (Target is null) return;
        Printer.FinishEdit(Target);
        var name = string.Join("_", (FileName ?? Printer.NameOf(Target) ?? UiTexts.Get("Export")).Split(Path.GetInvalidFileNameChars())).Trim();
        if (AskForFile(name == "" ? UiTexts.Get("Export") : name, Target is UiTable ? UiTexts.Get("Excel workbook (*.xlsx)|*.xlsx|Word document (*.docx)|*.docx|CSV text (*.csv)|*.csv")
            : Target is UiWiringDiagram ? UiTexts.Get("Picture (*.png)|*.png|Scalable picture (*.svg)|*.svg|CAD drawing (*.dxf)|*.dxf") : UiTexts.Get("Picture (*.png)|*.png")) is not { } path) return;
        var cursor = Mouse.OverrideCursor;
        Mouse.OverrideCursor = Cursors.Wait;
        string? problem = null;
        try { UiExport.Save(Target, path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException) { problem = e.Message; }
        finally { Mouse.OverrideCursor = cursor; }
        if (problem is not null) ShowProblem(problem);
    }

    // Tests replace these two, which need a user.
    protected virtual string? AskForFile(string name, string filter)
    {
        var dialog = new SaveFileDialog { Title = UiTexts.Get("Export"), FileName = name, Filter = filter, AddExtension = true };
        return dialog.ShowDialog(Window.GetWindow(this)) == true ? dialog.FileName : null;
    }
    protected virtual void ShowProblem(string message) => UiMessage.Show(this, message, UiTexts.Get("Export"), Tone.Warning);
}
