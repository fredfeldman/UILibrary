using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Planning;
using UILibrary.Wpf.Reports;
using UILibrary.Wpf.Theming;

namespace UILibrary.Wpf.Tests;

public class PlanningTests
{
    private static DateTime Day(int day, int month = 3) => new(2027, month, day);

    private static T Show<T>(Window window, T control, double width = 900, double height = 400) where T : FrameworkElement
    {
        (control.Width, control.Height, control.HorizontalAlignment, control.VerticalAlignment) = (width, height, HorizontalAlignment.Left, VerticalAlignment.Top);
        window.Content = control;
        Wpf.Settle();
        return control;
    }

    // Tasks

    [Fact]
    public void A_task_counts_its_first_and_last_day_and_keeps_its_length_when_it_moves()
    {
        var task = new GanttTask("Wiring", new DateTime(2027, 3, 1, 14, 30, 0), 3);
        Assert.Equal((Day(1), Day(3), 3), (task.Start, task.End, task.Days));
        task.Start = Day(10);
        Assert.Equal((Day(12), 3), (task.End, task.Days));
        task.End = Day(10);
        Assert.Equal((Day(10), 1), (task.Start, task.Days));
        Assert.Throws<ArgumentException>(() => task.End = Day(9));
        Assert.Throws<ArgumentException>(() => task.Days = 0);
        Assert.Throws<ArgumentException>(() => task.Progress = 1.1);
        Assert.Throws<ArgumentException>(() => task.Progress = double.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => new GanttTask("None", Day(1), 0));
        Assert.Equal((Day(10), Day(10), 0), (task.Start, task.End, task.Progress));
    }

    [Fact]
    public void A_group_takes_its_dates_and_progress_from_its_tasks_and_moves_them_together()
    {
        GanttTask a = new("A", Day(1), 3) { Progress = 1 }, b = new("B", Day(8), 1), stone = GanttTask.Milestone("Done", Day(9));
        var group = new GanttTask("Group", [a, new GanttTask("Inner", [b, stone])]);
        Assert.Equal((Day(1), Day(9), 9, 0.75), (group.Start, group.End, group.Days, group.Progress));
        group.Start = Day(3);
        Assert.Equal((Day(3), Day(10), Day(11)), (a.Start, b.Start, stone.Start));
        Assert.Throws<InvalidOperationException>(() => group.End = Day(20));
        Assert.Throws<InvalidOperationException>(() => group.Progress = 0.5);
        Assert.Throws<InvalidOperationException>(() => stone.Days = 2);
        a.IsMilestone = true;
        Assert.Equal((Day(3), 1), (a.End, a.Days));
        a.IsMilestone = false;
        Assert.Equal(3, a.Days);
    }

    [Fact]
    public void A_group_tells_of_changes_far_below_and_forgets_tasks_that_left()
    {
        var b = new GanttTask("B", Day(8));
        var inner = new GanttTask("Inner", [b]);
        var group = new GanttTask("Group", [inner]);
        var names = new List<string?>();
        var changes = 0;
        group.PropertyChanged += (_, e) => names.Add(e.PropertyName);
        group.Changed += (_, _) => changes++;
        b.Days = 4;
        Assert.Contains(nameof(GanttTask.End), names);
        b.Note = "Sam";
        Assert.True(changes >= 2);
        inner.Items.Clear();
        changes = 0;
        b.Days = 5;
        Assert.Equal(0, changes);
    }

    [Fact]
    public void A_task_is_in_time_the_day_after_and_with_a_milestone_the_same_day()
    {
        var first = new GanttTask("First", Day(1), 3);
        Assert.True(new GanttTask("Then", Day(3)).StartsBeforeEndOf(first));
        Assert.False(new GanttTask("Then", Day(4)).StartsBeforeEndOf(first));
        var stone = GanttTask.Milestone("Stone", Day(3));
        Assert.False(stone.StartsBeforeEndOf(first));
        Assert.False(new GanttTask("Then", Day(3)).StartsBeforeEndOf(stone));
        Assert.True(GanttTask.Milestone("Early", Day(2)).StartsBeforeEndOf(first));
    }

    // Gantt

    private static (UiGantt Gantt, GanttTask[] Tasks) Plan(Window window, double width = 900)
    {
        GanttTask a = new("Draw", Day(1), 5) { Progress = 0.5, Note = "Office" }, b = new("Order", Day(8), 2) { After = { a } }, c = new("Build", Day(9), 4) { After = { b } };
        var group = new GanttTask("Work", [b, c]);
        var stone = GanttTask.Milestone("Ship", Day(15));
        stone.After.Add(c);
        var gantt = new UiGantt { Title = "Panel", DayWidth = 20, TableWidth = new GridLength(400), Today = Day(3), Tasks = new ObservableCollection<GanttTask> { a, group, stone } };
        return (Show(window, gantt, width), [a, group, b, c, stone]);
    }

    private static Rect BarOf(UiGantt gantt, GanttTask task) => gantt.Chart.Painter!.Bars.Single(b => b.Task == task).Place;
    private static Point Middle(Rect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);

    [Fact]
    public void Bars_stand_next_to_their_rows_and_on_their_days() => Wpf.Run(window =>
    {
        var (gantt, tasks) = Plan(window);
        Assert.Equal(tasks, gantt.Chart.Painter!.Bars.Select(b => b.Task));
        foreach (var task in tasks)
        {
            var row = (DataGridRow)gantt.Table.ItemContainerGenerator.ContainerFromItem(task);
            var place = row.TransformToVisual(gantt).TransformBounds(new Rect(row.RenderSize));
            var bar = gantt.Chart.TransformToVisual(gantt).TransformBounds(BarOf(gantt, task));
            Assert.Equal(place.Y + place.Height / 2, bar.Y + bar.Height / 2, 1.5);
        }
        Assert.Equal(5 * 20, BarOf(gantt, tasks[0]).Width, 0.01);
        Assert.Equal(7 * 20, BarOf(gantt, tasks[2]).X - BarOf(gantt, tasks[0]).X, 0.01);
        Assert.Equal(5 * 20, BarOf(gantt, tasks[1]).Width, 0.01);
        // A milestone is in the middle of its day.
        Assert.Equal(14.5 * 20, Middle(BarOf(gantt, tasks[4])).X - BarOf(gantt, tasks[0]).X, 1);
    });

    [Fact]
    public void Bars_follow_the_table_when_a_group_closes_or_the_rows_are_sorted_or_scrolled() => Wpf.Run(window =>
    {
        var (gantt, tasks) = Plan(window);
        gantt.Table.Collapse(tasks[1]);
        Wpf.Settle();
        Assert.Equal([tasks[0], tasks[1], tasks[4]], gantt.Chart.Painter!.Bars.Select(b => b.Task));
        Assert.Empty(gantt.Chart.Painter.Links);
        gantt.Table.SortBy(gantt.Table.Columns[0], System.ComponentModel.ListSortDirection.Descending);
        Wpf.Settle();
        Assert.Equal([tasks[1], tasks[4], tasks[0]], gantt.Chart.Painter!.Bars.Select(b => b.Task));

        gantt.Table.SortBy(gantt.Table.Columns[0], null);
        gantt.Tasks = Enumerable.Range(0, 300).Select(i => new GanttTask($"T{i}", Day(1).AddDays(i / 10))).ToList();
        Wpf.Settle();
        Assert.True(gantt.Chart.Painter!.Bars.Count < 30);
        gantt.TopOffset = 100 * 36;
        Wpf.Settle();
        Assert.Contains(gantt.Chart.Painter!.Bars, b => b.Task.Name == "T101");
        Assert.DoesNotContain(gantt.Chart.Painter.Bars, b => b.Task.Name == "T0");
    });

    [Fact]
    public void Links_run_from_the_end_of_one_bar_to_the_start_of_the_next_and_know_what_is_late() => Wpf.Run(window =>
    {
        var (gantt, tasks) = Plan(window);
        var links = gantt.Chart.Painter!.Links;
        Assert.Equal([(tasks[0], tasks[2], false), (tasks[2], tasks[3], true), (tasks[3], tasks[4], false)], links.Select(l => (l.First, l.Then, l.IsLate)));
        foreach (var link in links)
        {
            Rect from = BarOf(gantt, link.First), to = Rect.Inflate(BarOf(gantt, link.Then), 0.5, 0.5);
            Assert.Equal(new Point(from.Right, from.Y + from.Height / 2), link.Points[0]);
            Assert.True(to.Contains(link.Points[^1]));
            // Only level and upright pieces.
            Assert.All(link.Points.Zip(link.Points.Skip(1)), p => Assert.True(p.First.X == p.Second.X || p.First.Y == p.Second.Y));
        }
        tasks[3].Start = Day(10);
        Wpf.Settle();
        Assert.All(gantt.Chart.Painter!.Links, l => Assert.False(l.IsLate));
    });

    [Fact]
    public void Dragging_a_bar_moves_it_by_whole_days_as_one_step_of_undo() => Wpf.Run(window =>
    {
        var (gantt, tasks) = Plan(window);
        var edited = 0;
        gantt.Table.CellsEdited += (_, _) => edited++;
        var at = Middle(BarOf(gantt, tasks[0]));
        gantt.Chart.Press(MouseButton.Left, at);
        Assert.Same(tasks[0], gantt.SelectedTask);
        gantt.Chart.Move(at + new Vector(47, 0));
        Wpf.Settle();
        Assert.Equal(Day(1), tasks[0].Start); // not before the button goes up
        Assert.Equal(Day(3), gantt.Chart.Painter!.Dragged!.Value.Start);
        gantt.Chart.Release();
        Wpf.Settle();
        Assert.Equal((Day(3), Day(7)), (tasks[0].Start, tasks[0].End));
        Assert.Equal(1, edited);
        gantt.Table.Undo();
        Assert.Equal((Day(1), Day(5)), (tasks[0].Start, tasks[0].End));

        // A group moves what is in it, and comes back as a whole.
        at = Middle(BarOf(gantt, tasks[1]));
        gantt.Chart.Press(MouseButton.Left, at);
        gantt.Chart.Move(at + new Vector(-40, 0));
        gantt.Chart.Release();
        Assert.Equal((Day(6), Day(7)), (tasks[2].Start, tasks[3].Start));
        gantt.Table.Undo();
        Assert.Equal((Day(8), Day(9)), (tasks[2].Start, tasks[3].Start));
    });

    [Fact]
    public void Dragging_the_end_of_a_bar_changes_its_length_and_never_to_nothing() => Wpf.Run(window =>
    {
        var (gantt, tasks) = Plan(window);
        void DragEnd(double by)
        {
            var bar = BarOf(gantt, tasks[0]);
            var at = new Point(bar.Right - 2, bar.Y + bar.Height / 2);
            gantt.Chart.Press(MouseButton.Left, at);
            gantt.Chart.Move(at + new Vector(by, 0));
            gantt.Chart.Release();
            Wpf.Settle();
        }
        DragEnd(41);
        Assert.Equal((Day(1), 7), (tasks[0].Start, tasks[0].Days));
        DragEnd(-900);
        Assert.Equal((Day(1), 1), (tasks[0].Start, tasks[0].Days));
    });

    [Fact]
    public void A_click_a_broken_off_drag_and_a_plan_that_is_read_only_change_nothing() => Wpf.Run(window =>
    {
        var (gantt, tasks) = Plan(window);
        var at = Middle(BarOf(gantt, tasks[2]));
        gantt.Chart.Press(MouseButton.Left, at);
        gantt.Chart.Move(at + new Vector(2, 0));
        gantt.Chart.Release();
        Assert.Same(tasks[2], gantt.SelectedTask);
        gantt.Chart.Press(MouseButton.Left, at);
        gantt.Chart.Move(at + new Vector(60, 0));
        Assert.True(gantt.Chart.Press(Key.Escape, ModifierKeys.None));
        gantt.Chart.Release();
        Assert.False(gantt.Table.CanUndo);

        gantt.IsReadOnly = true;
        var left = gantt.LeftDay;
        gantt.Chart.Press(MouseButton.Left, at);
        gantt.Chart.Move(at + new Vector(-60, 0));
        gantt.Chart.Release();
        Assert.False(gantt.Chart.Press(Key.Right, ModifierKeys.Alt));
        Assert.Equal(Day(8), tasks[2].Start);
        Assert.Equal(left + 3, gantt.LeftDay, 0.001); // it moves the view instead
    });

    [Fact]
    public void Keys_choose_move_and_resize_tasks_and_open_groups() => Wpf.Run(window =>
    {
        var (gantt, tasks) = Plan(window);
        var chart = gantt.Chart;
        chart.Press(Key.Down, ModifierKeys.None);
        Assert.Same(tasks[0], gantt.SelectedTask);
        Assert.Same(tasks[0], gantt.Table.SelectedItem);
        chart.Press(Key.Right, ModifierKeys.Alt);
        chart.Press(Key.Right, ModifierKeys.Alt | ModifierKeys.Shift);
        Assert.Equal((Day(2), Day(7)), (tasks[0].Start, tasks[0].End));
        chart.Press(Key.Z, ModifierKeys.Control);
        Assert.Equal((Day(2), Day(6)), (tasks[0].Start, tasks[0].End));
        chart.Press(Key.Down, ModifierKeys.None);
        Assert.False(chart.Press(Key.Right, ModifierKeys.Alt | ModifierKeys.Shift)); // a group has no length of its own
        chart.Press(Key.Space, ModifierKeys.None);
        Assert.False(gantt.Table.IsExpanded(tasks[1]));
        chart.Press(Key.Down, ModifierKeys.None);
        Assert.Same(tasks[4], gantt.SelectedTask);
        chart.Press(Key.Home, ModifierKeys.None);
        Assert.Same(tasks[0], gantt.SelectedTask);
        var width = gantt.DayWidth;
        chart.Press(Key.OemPlus, ModifierKeys.Control);
        Assert.True(gantt.DayWidth > width);
        Assert.False(chart.Press(Key.A, ModifierKeys.None));
    });

    [Fact]
    public void Dates_can_be_typed_in_the_table_but_not_the_end_of_a_group() => Wpf.Run(window =>
    {
        var (gantt, tasks) = Plan(window);
        var (start, end, done) = (gantt.Table.Columns[1], gantt.Table.Columns[2], gantt.Table.Columns[3]);
        Assert.Empty(gantt.Table.SetCell(tasks[0], start, Day(4)).Rejected);
        Assert.Equal(Day(8), tasks[0].End);
        Assert.Single(gantt.Table.SetCell(tasks[0], end, Day(1)).Rejected);
        Assert.Equal(Day(8), tasks[0].End);
        gantt.Table.SetCell(tasks[1], end, Day(30));
        gantt.Table.SetCell(tasks[1], done, 1.0);
        gantt.Table.SetCell(tasks[4], end, Day(30));
        Assert.Equal((Day(12), 0, Day(15)), (tasks[1].End, tasks[1].Progress, tasks[4].End));
        // Without the column a drag still works, but then there is no undo.
        gantt.Table.Columns.Remove(start);
        gantt.MoveTask(tasks[0], Day(1));
        Assert.Equal(Day(1), tasks[0].Start);
    });

    [Fact]
    public void Zoom_keeps_the_day_under_the_mouse_and_the_whole_plan_fits() => Wpf.Run(window =>
    {
        var (gantt, tasks) = Plan(window);
        var day = gantt.LeftDay + 200 / gantt.DayWidth;
        gantt.ZoomAt(200, 1.5);
        Assert.Equal(30, gantt.DayWidth, 0.001);
        Assert.Equal(day, gantt.LeftDay + 200 / gantt.DayWidth, 0.001);
        gantt.ZoomAt(200, 1000);
        Assert.Equal(80, gantt.DayWidth);
        tasks[4].Start = Day(15, 11);
        gantt.Fit();
        Wpf.Settle();
        Assert.All(gantt.Chart.Painter!.Bars, b => Assert.InRange(b.Place.X, 0, gantt.Chart.ActualWidth - b.Place.Width));
        gantt.ScrollTo(Day(1));
        Assert.InRange(GanttPainter.Day(Day(1)), gantt.LeftDay, gantt.LeftDay + gantt.Chart.Room / gantt.DayWidth);
        gantt.LeftDay = 0;
        Assert.True(gantt.LeftDay > GanttPainter.Day(Day(1).AddYears(-2))); // it stays near the plan
    });

    [Theory]
    [InlineData(30, "March 2027", "2")]
    [InlineData(8, "March 2027", "7")]
    [InlineData(1.5, "2027", "Mar")]
    [InlineData(0.6, "2027", "Apr")]
    public void The_scale_goes_from_days_to_weeks_and_months(double width, string upper, string lower) => Wpf.Run(window =>
    {
        var (gantt, _) = Plan(window, 1400);
        gantt.DayWidth = width;
        gantt.LeftDay = GanttPainter.Day(Day(1));
        Wpf.Settle();
        var times = gantt.Chart.Painter!.Times;
        Assert.Contains(times, t => t.IsUpper && t.Text == upper);
        Assert.Contains(times, t => !t.IsUpper && t.Text == lower);
        // No two run into each other.
        foreach (var line in times.GroupBy(t => t.IsUpper))
            Assert.All(line.Zip(line.Skip(1)), p => Assert.True(p.Second.X - p.First.X >= PlanInk.Paper().Text(p.First.Text, size: 11).Width));
    });

    [Fact]
    public void The_plan_follows_the_list_and_forgets_a_selected_task_that_left() => Wpf.Run(window =>
    {
        var (gantt, tasks) = Plan(window);
        gantt.SelectedTask = tasks[4];
        var list = (ObservableCollection<GanttTask>)gantt.Tasks!;
        list.Remove(tasks[4]);
        Wpf.Settle();
        Assert.Null(gantt.SelectedTask);
        gantt.SelectedTask = tasks[3];
        tasks[1].Items.Remove(tasks[3]);
        Assert.Null(gantt.SelectedTask);
        var more = new GanttTask("More", Day(20));
        list.Add(more);
        Wpf.Settle();
        Assert.Contains(gantt.Chart.Painter!.Bars, b => b.Task == more);
        gantt.Tasks = null;
        Wpf.Settle();
        Assert.Empty(gantt.Chart.Painter!.Bars);
        Assert.Equal("No tasks", gantt.Description);
    });

    [Fact]
    public void Reveal_opens_the_group_and_scrolls_to_the_dates() => Wpf.Run(window =>
    {
        var (gantt, tasks) = Plan(window);
        gantt.Table.CollapseAll();
        tasks[3].Start = Day(1, 8);
        Assert.True(gantt.Reveal(tasks[3]));
        Wpf.Settle();
        Assert.Same(tasks[3], gantt.SelectedTask);
        Assert.InRange(BarOf(gantt, tasks[3]).X, 0, gantt.Chart.ActualWidth);
        Assert.False(gantt.Reveal(new GanttTask("Elsewhere", Day(1))));
    });

    [Fact]
    public void A_screen_reader_hears_the_plan_and_then_the_selected_task() => Wpf.Run(window =>
    {
        var (gantt, tasks) = Plan(window);
        var peer = UIElementAutomationPeer.CreatePeerForElement(gantt.Chart);
        var value = (IValueProvider)peer.GetPattern(PatternInterface.Value);
        Assert.Equal("Panel, chart", peer.GetName());
        Assert.Equal("4 tasks, 3/1/2027 – 3/15/2027", value.Value);
        gantt.SelectedTask = tasks[3];
        Assert.Equal("Build. 3/9/2027 – 3/12/2027, 4 days. 0% done. After Order. Starts before the end of Order", value.Value);
        gantt.SelectedTask = tasks[4];
        Assert.Equal("Ship. 3/15/2027. After Build", value.Value);
    });

    [Fact]
    public void A_plan_prints_on_as_many_pages_as_it_needs_and_makes_a_picture() => Wpf.Run(window =>
    {
        var (gantt, _) = Plan(window);
        var small = new UiPrintButton { Target = gantt }.Create(Diagrams.SheetOrientation.Landscape)!.Value;
        Assert.Equal((1, "Panel"), (small.Document.Pages.Count, small.Name));
        gantt.Tasks = Enumerable.Range(0, 60).Select(i => new GanttTask($"T{i}", Day(1).AddDays(i))).ToList();
        Wpf.Settle();
        var pages = GanttPages.Make(gantt, new Size(1000, 600));
        Assert.Equal(3, pages.Count);
        var document = new UiPrintButton { Target = gantt }.Create(Diagrams.SheetOrientation.Landscape)!.Value.Document;
        Assert.Equal(3, document.Pages.Count);
        using var file = new MemoryStream();
        UiExport.WritePng(gantt, file);
        file.Position = 0;
        var picture = BitmapFrame.Create(file, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        Assert.True(picture.PixelWidth > 2 * picture.PixelHeight / 3 && picture.PixelHeight > 1400);
        gantt.Tasks = null;
        Assert.Throws<InvalidOperationException>(() => GanttPages.Make(gantt, new Size(1000, 600)));
    });

    [Fact]
    public void The_template_can_be_applied_again_with_another_theme() => Wpf.Run(window =>
    {
        var (gantt, tasks) = Plan(window);
        foreach (var theme in ThemeManager.Themes)
        {
            ThemeManager.Apply(window, theme.Name);
            Wpf.Settle();
            Assert.Equal(tasks, gantt.Chart.Painter!.Bars.Select(b => b.Task));
        }
        gantt.Template = null;
        Wpf.Settle();
        gantt.ClearValue(Control.TemplateProperty);
        Wpf.Settle();
        Assert.True(gantt.Chart.IsVisible);
    });

    // Flow chart

    private static Dictionary<string, FlowStep> Steps(params string[] links)
    {
        var steps = new Dictionary<string, FlowStep>();
        FlowStep Get(string name) => steps.TryGetValue(name, out var step) ? step : steps[name] = new FlowStep(name, name.EndsWith('?') ? FlowShape.Decision : FlowShape.Step);
        foreach (var link in links)
        {
            var parts = link.Split('>');
            var to = parts[1].Split(':');
            Get(parts[0]).Then(Get(to[0]), to.Length > 1 ? to[1] : null);
        }
        return steps;
    }

    private static BoxLayout Lay(Dictionary<string, FlowStep> steps, string start) => FlowLayout.Make([steps[start]], PlanInk.Paper());
    private static Rect PlaceOf(BoxLayout layout, ChartBox box) => layout.Boxes.Single(b => b.Box == box).Place;

    /// <summary>No box on another, no line through a box, and no two lines on each other, unless they go to the same step.</summary>
    private static void CheckClear(BoxLayout layout)
    {
        for (var i = 0; i < layout.Boxes.Count; i++)
            for (var j = i + 1; j < layout.Boxes.Count; j++) Assert.False(layout.Boxes[i].Place.IntersectsWith(layout.Boxes[j].Place), $"{layout.Boxes[i].Box} is on {layout.Boxes[j].Box}");
        var pieces = layout.Lines.SelectMany(l => l.Points.Zip(l.Points.Skip(1), (a, b) => (Line: l, Place: new Rect(a, b)))).ToList();
        foreach (var (line, place) in pieces)
        {
            Assert.True(place.Width < 0.01 || place.Height < 0.01, $"A slanted line from {line.From} to {line.To}");
            foreach (var box in layout.Boxes)
            {
                // A decision has its outline inside its corners.
                var inside = Rect.Inflate(box.Place, -1, -1);
                if (box.Box != line.From) Assert.False(inside.IntersectsWith(place), $"The line from {line.From} to {line.To} goes through {box.Box}");
            }
        }
        for (var i = 0; i < pieces.Count; i++)
            for (var j = i + 1; j < pieces.Count; j++)
            {
                // The lines of an organization all start as one.
                if (pieces[i].Line == pieces[j].Line || pieces[i].Line.To == pieces[j].Line.To || !pieces[i].Line.HasArrow) continue;
                var both = Rect.Intersect(pieces[i].Place, pieces[j].Place);
                Assert.True(both.IsEmpty || both.Width < 1 && both.Height < 1, $"{pieces[i].Line.From} to {pieces[i].Line.To} lies on {pieces[j].Line.From} to {pieces[j].Line.To}");
            }
        Assert.All(layout.Boxes, b => Assert.True(new Rect(layout.Size).Contains(b.Place)));
        Assert.All(layout.Lines, l => Assert.All(l.Points, p => Assert.True(new Rect(layout.Size).Contains(p))));
    }

    [Fact]
    public void Steps_stand_below_all_that_lead_to_them_and_in_line_where_they_can() => Wpf.Run(_ =>
    {
        var steps = Steps("a>b", "b>c?", "c?>d:Yes", "c?>e:No", "d>f", "e>g", "g>f");
        var layout = Lay(steps, "a");
        CheckClear(layout);
        Assert.Equal(7, layout.Boxes.Count);
        foreach (var line in layout.Lines) Assert.True(PlaceOf(layout, line.To).Top > PlaceOf(layout, line.From).Bottom);
        static double X(Rect r) => r.X + r.Width / 2;
        Assert.Equal(X(PlaceOf(layout, steps["a"])), X(PlaceOf(layout, steps["b"])), 0.5);
        Assert.Equal(X(PlaceOf(layout, steps["b"])), X(PlaceOf(layout, steps["c?"])), 0.5);
        Assert.Equal(["Yes", "No"], layout.Lines.Where(l => l.From == steps["c?"]).Select(l => l.Text));
        Assert.All(layout.Lines, l => Assert.True(l.HasArrow));
    });

    [Fact]
    public void Ways_back_run_at_the_right_and_do_not_change_the_order() => Wpf.Run(_ =>
    {
        var steps = Steps("a>b", "b>c?", "c?>d:Yes", "c?>b:No", "d>a", "d>d", "d>e");
        var layout = Lay(steps, "a");
        CheckClear(layout);
        Assert.Equal(["a", "b", "c?", "d", "e"], layout.Boxes.OrderBy(b => b.Place.Y).Select(b => b.Box.Text));
        var right = layout.Boxes.Max(b => b.Place.Right);
        foreach (var line in layout.Lines.Where(l => PlaceOf(layout, l.To).Y <= PlaceOf(layout, l.From).Y)) Assert.True(line.Points.Max(p => p.X) > right);
    });

    [Fact]
    public void Any_chart_comes_out_without_lines_behind_boxes_or_on_each_other() => Wpf.Run(_ =>
    {
        for (var seed = 0; seed < 150; seed++)
        {
            var random = new Random(seed);
            var count = random.Next(2, 16);
            var steps = Enumerable.Range(0, count).Select(i => new FlowStep($"Step {i} " + new string('m', random.Next(20)), (FlowShape)random.Next(4))).ToList();
            for (var i = 1; i < count; i++) steps[random.Next(i)].Then(steps[i], random.Next(3) == 0 ? "Yes" : null);
            for (var i = 0; i < count / 2; i++)
            {
                var (from, to) = (steps[random.Next(count)], steps[random.Next(count)]);
                if (from.Next.Count < 4 && !from.Next.Any(n => n.To == to)) from.Then(to);
            }
            var layout = FlowLayout.Make([steps[0]], PlanInk.Paper());
            Assert.Equal(count, layout.Boxes.Count);
            Assert.Equal(steps.Sum(s => s.Next.Count), layout.Lines.Count);
            try { CheckClear(layout); }
            catch (Xunit.Sdk.XunitException e) { Assert.Fail($"Seed {seed}: {e.Message}"); }
        }
    });

    [Fact]
    public void Things_in_a_row_go_as_near_to_their_places_as_the_distances_allow()
    {
        Assert.Equal([0, 10, 30], BoxLayout.Spread([0, 10, 30], [1, 1, 1], [5, 5]));
        Assert.Equal([5, 15], BoxLayout.Spread([10, 10], [1, 1], [10]));
        Assert.Equal([9, 19], BoxLayout.Spread([10, 10], [9, 1], [10]));
    }

    [Fact]
    public void The_text_of_a_box_stays_inside_its_outline() => Wpf.Run(_ =>
    {
        foreach (var text in new[] { "A", "Test passed?", "Does the customer approve the drawings of the panel and the list of parts?" })
        {
            var layout = FlowLayout.Make([new FlowStep(text, FlowShape.Decision, "Office")], PlanInk.Paper());
            var box = layout.Boxes[0];
            // For a corner of the text the shares of the half width and of the half height come to one at most.
            var (wide, tall) = (box.Text.Width / box.Place.Width, (box.Text.Height + box.Detail!.Height + 2) / box.Place.Height);
            Assert.True(wide + tall <= 1.001, $"{text}: {wide} and {tall}");
        }
    });

    private static UiFlowChart Flow(Window window, Dictionary<string, FlowStep> steps, string start = "a")
    {
        var chart = new UiFlowChart { Label = "Work" };
        chart.Steps.Add(steps[start]);
        return Show(window, chart, 600, 500);
    }

    [Fact]
    public void The_arrow_keys_follow_the_lines_and_enter_opens() => Wpf.Run(window =>
    {
        var steps = Steps("a>b?", "b?>c:Yes", "b?>d:No", "c>e", "d>e");
        var chart = Flow(window, steps);
        ChartBox? opened = null;
        chart.BoxOpened += (_, e) => opened = e.Box;
        string Go(Key key) { Assert.True(chart.Press(key, ModifierKeys.None)); return chart.SelectedBox!.Text; }
        Assert.Equal("a", Go(Key.Down));
        Assert.Equal("b?", Go(Key.Down));
        Assert.Equal("c", Go(Key.Down));
        Assert.Equal("d", Go(Key.Right));
        Assert.Equal("d", Go(Key.Right));
        Assert.Equal("e", Go(Key.Down));
        Assert.Equal("a", Go(Key.Home));
        Go(Key.Enter);
        Assert.Same(steps["a"], opened);
    });

    [Fact]
    public void A_flow_chart_follows_its_steps_also_new_ones() => Wpf.Run(window =>
    {
        var steps = Steps("a>b");
        var chart = Flow(window, steps);
        var added = steps["b"].Then(new FlowStep("c"));
        Wpf.Settle();
        Assert.Equal(3, chart.Layout.Boxes.Count);
        var wide = PlaceOf(chart.Layout, added).Width;
        added.Text = "A much longer text than before";
        Assert.True(PlaceOf(chart.Layout, added).Width > wide);
        chart.SelectedBox = added;
        steps["b"].Next.Clear();
        Assert.Null(chart.SelectedBox);
        Assert.Equal(2, chart.Layout.Boxes.Count);
        chart.Steps.Clear();
        Wpf.Settle();
        Assert.Empty(chart.Layout.Boxes);
        Assert.Throws<InvalidOperationException>(() => chart.ToDrawing());
    });

    [Fact]
    public void A_click_selects_a_step_and_a_small_chart_is_not_blown_up() => Wpf.Run(window =>
    {
        var steps = Steps("a>b");
        var chart = Flow(window, steps);
        Assert.Equal(1.25, chart.Zoom);
        var at = chart.ToView(Middle(PlaceOf(chart.Layout, steps["b"])));
        chart.Press(MouseButton.Left, at);
        chart.Release(MouseButton.Left, at);
        Assert.Same(steps["b"], chart.SelectedBox);
        chart.Press(MouseButton.Left, new Point(3, 3));
        chart.Release(MouseButton.Left, new Point(3, 3));
        Assert.Null(chart.SelectedBox);
    });

    [Fact]
    public void A_screen_reader_finds_each_step_and_where_it_leads() => Wpf.Run(window =>
    {
        var steps = Steps("a>b?", "b?>c:Yes", "b?>a:No");
        steps["c"].Detail = "Office";
        steps["c"].Tone = Tone.Danger;
        var chart = Flow(window, steps);
        var peer = UIElementAutomationPeer.CreatePeerForElement(chart);
        Assert.Equal(("Work", "flow chart"), (peer.GetName(), peer.GetLocalizedControlType()));
        var boxes = peer.GetChildren();
        Assert.Equal(["a", "b?", "c, Office"], boxes.Select(b => b.GetName()));
        Assert.Equal(["Next: b?", "Decision. Next: Yes: c, No: a", "Nothing follows"], boxes.Select(b => b.GetHelpText()));
        Assert.Equal("Danger", boxes[2].GetItemStatus());
        Assert.False(boxes[0].GetBoundingRectangle().IsEmpty);
        ((ISelectionItemProvider)boxes[1].GetPattern(PatternInterface.SelectionItem)).Select();
        Assert.Same(steps["b?"], chart.SelectedBox);
        Assert.Single(((ISelectionProvider)peer.GetPattern(PatternInterface.Selection)).GetSelection());
        Assert.Null(boxes[1].GetPattern(PatternInterface.ExpandCollapse));
    });

    // Organization chart

    private static OrganizationBox Company() => new("Top", null, [new("Left", "Lead", [new("L1"), new("L2")]), new("Middle"), new("Right", null, [new("R1"), new("R2", null, [new("R21")]), new("R3")])]);

    private static OrganizationBox Find(OrganizationBox root, string text) => root.Descendants().Prepend(root).Single(b => b.Text == text);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Each_box_stands_over_the_middle_of_its_own(bool stacks) => Wpf.Run(_ =>
    {
        var root = Company();
        var layout = OrganizationLayout.Make([root, new OrganizationBox("Other")], stacks, PlanInk.Paper());
        CheckClear(layout);
        Assert.Equal((11, 9), (layout.Boxes.Count, layout.Lines.Count));
        double X(string text) => Middle(PlaceOf(layout, Find(root, text))).X;
        double Y(string text) => PlaceOf(layout, Find(root, text)).Y;
        Assert.Equal((X("Left") + X("Right")) / 2, X("Top"), 1.5);
        Assert.Equal(X("R2"), X("R21"), 1.5);
        Assert.Equal(Y("Left"), Y("Right"));
        Assert.Equal(stacks, Y("L2") > Y("L1"));
        Assert.Equal(Y("R1"), Y("R3")); // not all of its boxes are the last ones
        Assert.All(layout.Lines, l => Assert.False(l.HasArrow));
    });

    [Fact]
    public void Any_organization_comes_out_clear() => Wpf.Run(_ =>
    {
        for (var seed = 0; seed < 100; seed++)
        {
            var random = new Random(seed);
            var all = new List<OrganizationBox> { new("0") };
            for (var i = 1; i < random.Next(2, 30); i++)
            {
                var box = new OrganizationBox(new string('w', random.Next(1, 40)), random.Next(2) == 0 ? "Detail" : null);
                all[random.Next(all.Count)].Items.Add(box);
                all.Add(box);
            }
            var layout = OrganizationLayout.Make([all[0]], seed % 2 == 0, PlanInk.Paper());
            for (var i = 0; i < layout.Boxes.Count; i++)
                for (var j = i + 1; j < layout.Boxes.Count; j++) Assert.False(layout.Boxes[i].Place.IntersectsWith(layout.Boxes[j].Place), $"Seed {seed}");
            foreach (var line in layout.Lines)
                foreach (var piece in line.Points.Zip(line.Points.Skip(1), (a, b) => new Rect(a, b)))
                    Assert.DoesNotContain(layout.Boxes, b => Rect.Inflate(b.Place, -1, -1).IntersectsWith(piece));
        }
    });

    [Fact]
    public void Closing_a_branch_hides_it_and_selects_the_box_that_closed() => Wpf.Run(window =>
    {
        var root = Company();
        var chart = new UiOrganizationChart { Label = "Company", Roots = { root } };
        Show(window, chart, 700, 400);
        chart.SelectedBox = Find(root, "R21");
        var right = Find(root, "Right");
        var knob = PlaceOf(chart.Layout, right);
        var at = chart.ToView(new Point(knob.X + knob.Width / 2, knob.Bottom + 4));
        chart.Press(MouseButton.Left, at);
        chart.Release(MouseButton.Left, at);
        Assert.False(right.IsExpanded);
        Assert.Same(right, chart.SelectedBox);
        Assert.Equal(6, chart.Layout.Boxes.Count);
        Assert.True(chart.Press(Key.Space, ModifierKeys.None));
        Assert.Equal(10, chart.Layout.Boxes.Count);
        chart.SelectedBox = Find(root, "R21");
        chart.CollapseAll();
        Assert.Same(root, chart.SelectedBox);
        Assert.Single(chart.Layout.Boxes);
        chart.ExpandAll();
        Assert.Equal(10, chart.Layout.Boxes.Count);
    });

    [Fact]
    public void A_box_that_opens_stays_where_it_is_when_the_user_has_zoomed() => Wpf.Run(window =>
    {
        var root = Company();
        var chart = new UiOrganizationChart { Roots = { root } };
        Show(window, chart, 700, 400);
        chart.ZoomBy(1.1);
        var left = Find(root, "Left");
        chart.SelectedBox = left;
        var before = chart.ToView(PlaceOf(chart.Layout, left).TopLeft);
        chart.Press(Key.Space, ModifierKeys.None);
        var after = chart.ToView(PlaceOf(chart.Layout, left).TopLeft);
        Assert.Equal(before.X, after.X, 0.01);
        Assert.Equal(before.Y, after.Y, 0.01);
    });

    [Fact]
    public void A_screen_reader_can_open_and_close_branches() => Wpf.Run(window =>
    {
        var root = Company();
        var chart = new UiOrganizationChart { Label = "Company", Roots = { root } };
        Show(window, chart, 700, 400);
        var peer = UIElementAutomationPeer.CreatePeerForElement(chart);
        var left = peer.GetChildren().Single(b => b.GetName() == "Left, Lead");
        Assert.Equal("Below Top, 2 below", left.GetHelpText());
        var expand = (IExpandCollapseProvider)left.GetPattern(PatternInterface.ExpandCollapse);
        Assert.Equal(ExpandCollapseState.Expanded, expand.ExpandCollapseState);
        expand.Collapse();
        Assert.Equal(ExpandCollapseState.Collapsed, expand.ExpandCollapseState);
        Assert.Equal(8, chart.Layout.Boxes.Count);
    });

    [Fact]
    public void Box_charts_print_whole_and_dark_on_white_in_every_theme() => Wpf.Run(window =>
    {
        var chart = new UiOrganizationChart { Label = "Company", Roots = { Company() } };
        Show(window, chart, 300, 200);
        chart.ZoomBy(3);
        var pages = new UiPrintButton { Target = chart }.Create(Diagrams.SheetOrientation.Landscape)!.Value;
        Assert.Equal((1, "Company"), (pages.Document.Pages.Count, pages.Name));
        using var file = new MemoryStream();
        UiExport.WritePng(chart, file);
        file.Position = 0;
        var picture = new FormatConvertedBitmap(BitmapFrame.Create(file, BitmapCreateOptions.None, BitmapCacheOption.OnLoad), PixelFormats.Bgra32, null, 0);
        Assert.Equal((int)Math.Ceiling(chart.ToDrawing().Size.Width * 2), picture.PixelWidth);
        var pixel = new byte[4];
        picture.CopyPixels(new Int32Rect(0, 0, 1, 1), pixel, 4, 0);
        Assert.Equal([255, 255, 255, 255], pixel);
        foreach (var theme in ThemeManager.Themes)
        {
            ThemeManager.Apply(window, theme.Name);
            Wpf.Settle();
            Assert.Equal(10, chart.Layout.Boxes.Count);
        }
    });
}
