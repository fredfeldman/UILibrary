using System.Windows;
using System.Windows.Media;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Reports;

namespace UILibrary.Wpf.Projects;

/// <summary>The drawings of a project as pages at true size. <see cref="ReportPages"/> prints them, together with pages of the app's own.</summary>
public static class ProjectPages
{
    /// <summary>Every sheet, with its cross-references.</summary>
    public static IEnumerable<FrameworkElement> Sheets(WiringProject project)
    {
        var index = project.Index;
        return project.Sheets.Select(sheet => DiagramPrinter.CreatePage(sheet.Document, Conventions.ZonesOf(project.Convention, project.NumberOf(sheet)), d => index.NoteOf(sheet, d)));
    }

    /// <summary>The detail drawings of <see cref="ProjectIndex.Details"/>.</summary>
    public static IEnumerable<FrameworkElement> Details(ProjectIndex index)
    {
        foreach (var component in index.Details)
        {
            var detail = new DetailDrawing(index, component);
            for (var n = 0; n < detail.PageCount; n++)
            {
                var number = n;
                yield return ReportPages.Draw(detail.PageSize, context => detail.Draw(context, DrawingPalette.Paper, number));
            }
        }
    }

    /// <summary>The mounting plate on A4, in the largest scale that fits.</summary>
    public static FrameworkElement PanelLayout(ProjectIndex index, string name)
    {
        var state = index.Project.Layout.State;
        var landscape = state.PlateWidth > state.PlateHeight;
        double width = (landscape ? 297 : 210) / 25.4 * 96, height = (landscape ? 210 : 297) / 25.4 * 96;
        const double margin = 40;
        var scale = Math.Min((width - 2 * margin) / state.PlateWidth, (height - 2 * margin - 50) / state.PlateHeight);
        return ReportPages.Draw(new Size(width, height), context =>
        {
            context.DrawText(ReportPages.Text($"{name}: panel layout, 1:{96 / 25.4 / scale:0.#}", 14, width - 2 * margin, bold: true), new Point(margin, margin - 10));
            context.PushTransform(new TranslateTransform(margin, margin + 20));
            PanelLayoutDrawing.Draw(context, state, index.LabelOf, DrawingPalette.Paper, scale);
            context.Pop();
        });
    }
}
