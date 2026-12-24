using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Docking;

namespace UILibrary.Wpf.Tests;

public class DiagramInspectorTests
{
    private static (UiWiringDiagram Diagram, UiDiagramInspector Inspector) Show(Window window)
    {
        var diagram = new UiWiringDiagram { ShowInspector = false };
        var inspector = new UiDiagramInspector { Diagram = diagram, Width = 260 };
        DockPanel.SetDock(inspector, System.Windows.Controls.Dock.Left);
        window.Content = new DockPanel { Children = { inspector, diagram } };
        Wpf.Settle();
        return (diagram, inspector);
    }

    private static UiTextField Field(DependencyObject inside, string label) => Wpf.Descendants(inside).OfType<UiTextField>().First(f => f.Label == label);

    [Fact]
    public void ItEditsTheDiagramFromElsewhere() => Wpf.Run(window =>
    {
        var (diagram, inspector) = Show(window);
        Assert.False(Wpf.Descendants(diagram).OfType<UiDiagramInspector>().Single().IsVisible);
        var device = diagram.AddDevice(diagram.Library!.Definitions[0]);
        Wpf.Settle();
        var tag = Field(inspector, "Tag");
        Assert.True(tag.IsVisible);
        tag.Text = "Q7";
        tag.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        Assert.Equal("Q7", diagram.Document.State.FindDevice(device.Id)!.Tag);
    });

    [Fact]
    public void ItsButtonsActOnTheDiagram() => Wpf.Run(window =>
    {
        var (diagram, inspector) = Show(window);
        diagram.Document.Sheet = new DiagramSheet(PaperSizes.All[0]);
        diagram.SheetEditor.HasLegend = true;
        diagram.SheetEditor.ShowDetails = true;
        Wpf.Settle();
        var count = diagram.Document.Legend!.Details.Count;
        var add = Wpf.Descendants(inspector).OfType<Button>().Single(b => b.Content as string == "Add detail");
        Assert.Same(diagram, add.CommandTarget);
        ((RoutedCommand)add.Command).Execute(null, add.CommandTarget);
        Wpf.Settle();
        Assert.Equal(count + 1, diagram.SheetEditor.Details.Count);
        var remove = Wpf.Descendants(inspector).OfType<Button>().Last(b => b.Content as string == "×");
        Assert.Same(diagram, remove.CommandTarget);
        ((RoutedCommand)remove.Command).Execute(remove.CommandParameter, remove.CommandTarget);
        Assert.Equal(count, diagram.SheetEditor.Details.Count);
    });

    [Fact]
    public void WithoutADiagramItIsEmpty() => Wpf.Run(window =>
    {
        var inspector = new UiDiagramInspector();
        window.Content = inspector;
        Wpf.Settle();
        inspector.Diagram = new UiWiringDiagram();
        Wpf.Settle();
        inspector.Diagram = null;
        Wpf.Settle();
    });

    [Fact]
    public void ATextInAFloatingPaneIsTakenOverWhenTheAppGetsTheFocus() => Wpf.Run(window =>
    {
        var diagram = new UiWiringDiagram { ShowInspector = false };
        var pane = new UiDockPane { PaneId = "settings", Title = "Settings", Content = new UiDiagramInspector { Diagram = diagram } };
        var host = new UiDockHost { Content = diagram, Panes = { pane } };
        window.Content = host;
        window.Activate();
        Wpf.Settle();
        var device = diagram.AddDevice(diagram.Library!.Definitions[0]);
        host.Float(pane, new Rect(-5000, 100, 300, 500));
        Wpf.Settle();
        Assert.Single(window.OwnedWindows.OfType<Window>(), UiDockHost.IsPaneWindow);
        Assert.False(UiDockHost.IsPaneWindow(window));
        var tag = Field(pane, "Tag");
        tag.Focus();
        tag.Text = "K5";
        Assert.NotEqual("K5", diagram.Document.State.FindDevice(device.Id)!.Tag);
        // The focus of all panes is that of the app's window, so the text box notices.
        Wpf.Descendants(diagram).OfType<WiringDiagramSurface>().Single().Focus();
        Assert.Equal("K5", diagram.Document.State.FindDevice(device.Id)!.Tag);
    });
}
