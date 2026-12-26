using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using UILibrary.Wpf.Reports;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Instruments;

/// <summary>Loop tests on paper, in Word and in Excel.</summary>
public static class LoopRecords
{
    /// <summary>A record to print and sign: a summary, and each loop with its points. <see cref="UiReport.SaveWord"/> makes a Word document of it.</summary>
    public static UiReport CreateReport(IEnumerable<LoopTest> tests, string? title = null)
    {
        var all = tests.ToArray();
        var report = new UiReport { Title = title ?? UiTexts.Get("Loop check") };
        int passed = all.Count(t => t.Result == TestResult.Passed), failed = all.Count(t => t.Result == TestResult.Failed);
        report.AddText(all.Length == 1 ? $"{UiTexts.Get("1 loop")}: {all[0].ResultText}" : UiTexts.Fill($"{all.Length} loops: {passed} passed, {failed} failed, {all.Length - passed - failed} open"));
        foreach (var test in all)
        {
            var heading = new TextBlock { Text = string.IsNullOrEmpty(test.Detail) ? test.Name : $"{test.Name}, {test.Detail}", FontWeight = FontWeights.SemiBold, FontSize = 15, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 4) };
            AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level2);
            report.Add(heading);
            var about = $"{KindText(test.Kind)}, {test.ResultText}";
            if (test.Scale is { } scale) about += ". " + UiTexts.Fill($"{scale.ToString()}, {test.Tolerance} % of the range allowed");
            report.AddText(about);

            var table = new UiTable { AutoGenerateColumns = false, ItemsSource = test.Points };
            Add(UiTexts.Get("Applied"), nameof(LoopPoint.AppliedText));
            Add(UiTexts.Get("Wanted"), nameof(LoopPoint.ExpectedText));
            Add(UiTexts.Get("Measured"), nameof(LoopPoint.MeasuredText));
            if (!test.IsDigital) Add(UiTexts.Get("Error"), nameof(LoopPoint.ErrorText));
            Add(UiTexts.Get("Result"), nameof(LoopPoint.ResultText));
            report.Add(table);

            if (!string.IsNullOrWhiteSpace(test.Note)) report.AddText(UiTexts.Fill($"Note: {test.Note.Trim()}"));
            report.AddText(test.IsFinished ? UiTexts.Fill($"Tested by {test.FinishedText}") : UiTexts.Get("Tested by") + " ______________________________");

            void Add(string header, string property) => table.Columns.Add(new DataGridTextColumn { Header = header, Binding = new Binding(property) { Mode = BindingMode.OneWay }, Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        }
        return report;
    }

    private static string KindText(IoKind kind) => kind switch
    {
        IoKind.DigitalInput => UiTexts.Get("Digital input"), IoKind.DigitalOutput => UiTexts.Get("Digital output"), IoKind.AnalogInput => UiTexts.Get("Analog input"), _ => UiTexts.Get("Analog output"),
    };

    /// <summary>A row for each point, for Excel or <see cref="ReportPages.Of"/>.</summary>
    public static ReportTable ToTable(IEnumerable<LoopTest> tests, string? name = null) => new(name ?? UiTexts.Get("Loop check"),
        [UiTexts.Get("Loop"), UiTexts.Get("Detail"), UiTexts.Get("Applied"), UiTexts.Get("Wanted"), UiTexts.Get("Measured"), UiTexts.Get("Error in %"), UiTexts.Get("Result"), UiTexts.Get("Tested by"), UiTexts.Get("Date"), UiTexts.Get("Note")],
        [.. tests.SelectMany(t => t.Points, (t, p) => new object?[]
        {
            t.Name, t.Detail, p.AppliedText, p.ExpectedText, p.MeasuredText, double.IsNaN(p.Error) ? null : Math.Round(p.Error, 3), p.ResultText, t.TestedBy, t.TestedAt?.ToString("g", CultureInfo.CurrentCulture), t.Note,
        })]);
}
