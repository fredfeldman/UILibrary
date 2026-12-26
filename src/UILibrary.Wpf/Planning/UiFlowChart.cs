using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;

namespace UILibrary.Wpf.Planning;

/// <summary>
/// The steps of some work with their decisions, from top to bottom. The steps find their places by themselves, so the app only says what leads where.
/// </summary>
public class UiFlowChart : UiBoxChart
{
    public UiFlowChart() => Steps.CollectionChanged += OnBoxesChanged;

    /// <summary>Where the work can start. The steps that <see cref="FlowStep.Next"/> leads to come along by themselves.</summary>
    public ObservableCollection<FlowStep> Steps { get; } = [];

    private protected override IEnumerable<ChartBox> AllBoxes => FlowLayout.AllSteps(Steps);
    private protected override string KindName => UiTexts.Get("flow chart");
    private protected override BoxLayout MakeLayout(PlanInk ink) => FlowLayout.Make(Steps, ink);

    private protected override string Explain(ChartBox box)
    {
        var step = (FlowStep)box;
        var kind = step.Shape switch { FlowShape.Decision => UiTexts.Get("Decision. "), FlowShape.Data => UiTexts.Get("Data. "), _ => "" };
        return kind + (step.Next.Count == 0 ? UiTexts.Get("Nothing follows") : UiTexts.Get("Next: ") + string.Join(", ", step.Next.Select(n => string.IsNullOrEmpty(n.Text) ? n.To.Text : $"{n.Text}: {n.To.Text}")));
    }

    private protected override void DrawOutline(DrawingContext context, Rect place, ChartBox box, Brush? fill, Pen? pen)
    {
        double middle = place.X + place.Width / 2, level = place.Y + place.Height / 2;
        switch (((FlowStep)box).Shape)
        {
            case FlowShape.Decision: context.DrawGeometry(fill, pen, PlanInk.Path(true, new(middle, place.Y), new(place.Right, level), new(middle, place.Bottom), new(place.X, level))); break;
            case FlowShape.Terminal: context.DrawRoundedRectangle(fill, pen, place, place.Height / 2, place.Height / 2); break;
            case FlowShape.Data: context.DrawGeometry(fill, pen, PlanInk.Path(true, new(place.X + FlowLayout.Slant, place.Y), place.TopRight, new(place.Right - FlowLayout.Slant, place.Bottom), place.BottomLeft)); break;
            default: base.DrawOutline(context, place, box, fill, pen); break;
        }
    }
}
