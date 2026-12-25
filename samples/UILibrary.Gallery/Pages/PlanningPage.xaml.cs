using System.Windows;
using System.Windows.Controls;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Planning;

namespace UILibrary.Gallery.Pages;

public partial class PlanningPage : UserControl
{
    public PlanningPage()
    {
        InitializeComponent();
        Plan.Tasks = MakePlan();
        Plan.Today = new DateTime(2027, 1, 27);
        Flow.Steps.Add(MakeFlow());
        People.Roots.Add(MakePeople());
    }

    private static GanttTask[] MakePlan()
    {
        static DateTime Day(int month, int day) => new(2027, month, day);
        var circuits = new GanttTask("Circuit diagram", Day(1, 11), 5) { Progress = 1, Tone = Tone.Success, Note = "Office" };
        var layout = new GanttTask("Panel layout", Day(1, 18), 3) { Progress = 1, Tone = Tone.Success, Note = "Office", After = { circuits } };
        var check = GanttTask.Milestone("Drawings approved", Day(1, 21));
        check.After.Add(layout);
        var order = new GanttTask("Order parts", Day(1, 21), 2) { Progress = 1, Tone = Tone.Success, After = { circuits } };
        var delivery = new GanttTask("Wait for delivery", Day(1, 25), 12) { Progress = 0.2, Tone = Tone.Warning, Note = "Drives are late", After = { order } };
        var plate = new GanttTask("Drill and mount plate", Day(1, 25), 4) { Progress = 0.6, Note = "Workshop", After = { check } };
        var wiring = new GanttTask("Wiring", Day(2, 3), 8) { Note = "Two people", After = { plate, delivery } };
        var labels = new GanttTask("Labels", Day(2, 8), 2) { After = { plate } };
        var test = new GanttTask("Test in the shop", Day(2, 11), 3) { Note = "Test bench", After = { wiring, labels } };
        var shipped = GanttTask.Milestone("Shipped", Day(2, 16));
        shipped.After.Add(test);
        shipped.Tone = Tone.Danger;
        return [new("Design", [circuits, layout, check]), new("Parts", [order, delivery]), new("Build", [plate, wiring, labels]), test, shipped];
    }

    private static FlowStep MakeFlow()
    {
        var start = new FlowStep("Order comes in", FlowShape.Terminal);
        var draw = new FlowStep("Draw the circuits", detail: "Office") { Tone = Tone.Success };
        var asked = new FlowStep("Does the customer approve?", FlowShape.Decision) { Tone = Tone.Success };
        var stock = new FlowStep("All parts in stock?", FlowShape.Decision) { Tone = Tone.Accent };
        var order = new FlowStep("Order the parts", detail: "Purchasing");
        var list = new FlowStep("Wire list and labels", FlowShape.Data);
        var build = new FlowStep("Mount and wire the panel", detail: "Workshop");
        var test = new FlowStep("Test passed?", FlowShape.Decision);
        var repair = new FlowStep("Find and repair the fault");
        var end = new FlowStep("Ship it", FlowShape.Terminal);
        start.Then(draw).Then(asked).Then(list, "Yes").Then(stock).Then(build, "Yes").Then(test).Then(end, "Yes");
        asked.Then(draw, "No");
        stock.Then(order, "No").Then(build);
        test.Then(repair, "No").Then(test);
        return start;
    }

    private static OrganizationBox MakePeople() => new("Jo Berg", "Manager",
    [
        new("Sam Holt", "Engineering", [new("Kim Vale", "Circuits"), new("Alex Moor", "Panel layout"), new("Robin Lund", "Programs")]),
        new("Chris Dahl", "Workshop", [new("Toni Falk", "Mounting"), new("Lee Strand", "Wiring", [new("Pat Rowe", "Apprentice"), new("Max Lind", "Apprentice")]), new("Noa Birk", "Test bench")]),
        new("Mika Sund", "Purchasing", [new("Ola Krog", "Stock")]),
    ]);

    private void OnFitFlow(object sender, RoutedEventArgs e) => Flow.Fit();
    private void OnOpened(object? sender, ChartBoxEventArgs e) => Opened.Text = $"Opened: {e.Box.Text}";
    private void OnOpenAll(object sender, RoutedEventArgs e) => People.ExpandAll();
    private void OnCloseAll(object sender, RoutedEventArgs e) => People.CollapseAll();
}
