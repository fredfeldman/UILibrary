using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Projects;

namespace UILibrary.Wpf.Tests;

public class TextBlockTests
{
    private static readonly DeviceLibrary Library = DeviceLibrary.CreateDefault();

    private static (UiWiringDiagram Diagram, WiringDiagramSurface Surface) Show(Window window, bool canFocus = false)
    {
        var diagram = new UiWiringDiagram();
        diagram.Document.AddDevice(Library.Find("lamp")!, new Point(600, 400));
        window.Content = diagram;
        window.Show();
        Wpf.Settle();
        var surface = Wpf.Descendants(diagram).OfType<WiringDiagramSurface>().Single();
        // Capturing the mouse reports where the real one is. A disabled element cannot capture it.
        surface.IsEnabled = canFocus;
        return (diagram, surface);
    }

    private static void Drag(WiringDiagramSurface surface, Point from, Point to)
    {
        surface.Press(MouseButton.Left, surface.ToView(from));
        surface.Drag(surface.ToView(to));
        surface.Release(surface.ToView(to));
    }

    [Fact]
    public void Every_edit_of_a_text_is_one_undo_step()
    {
        var document = new WiringDocument();
        var text = document.AddText("Check\r\nrotation", new Point(103, 98));
        Assert.Equal(("t1", "Check\nrotation", new Point(100, 100)), (text.Id, text.Text, text.Position));
        document.UpdateText(text.Id, t => t with { HasFrame = true, FontSize = 20, Id = "other" });
        document.UpdateText(text.Id, t => t with { HasFrame = true }); // changes nothing
        document.MoveDevices([text.Id], new Vector(50, 0));
        document.Delete([text.Id]);
        Assert.Empty(document.Texts);
        document.Undo();
        Assert.Equal(new Point(150, 100), document.Texts[0].Position);
        document.Undo();
        Assert.Equal(("t1", 20), (document.Texts[0].Id, document.Texts[0].FontSize));
        document.Undo();
        document.Undo();
        Assert.False(document.CanUndo);
        foreach (var wrong in new Action[] { () => document.AddText(" \n", default), () => document.AddText(new string('x', 4001), default), () => document.AddText("a", default, 5), () => document.AddText("a", new Point(double.NaN, 0)) })
            Assert.Throws<ArgumentException>(wrong);
        Assert.Empty(document.Texts);
    }

    [Fact]
    public void A_width_wraps_lines()
    {
        var text = new DiagramText("t", "One comment that is rather long for its place", default);
        var narrow = text with { Width = 100 };
        Assert.Equal(100, narrow.Bounds.Width);
        Assert.True(narrow.Bounds.Height > 2 * text.Bounds.Height);
        Assert.True((text with { FontSize = 24 }).Bounds.Width > 1.8 * text.Bounds.Width);
    }

    [Fact]
    public void Files_keep_texts_and_older_files_still_open()
    {
        var document = new WiringDocument();
        document.AddDevice(Library.Find("lamp")!, default);
        var old = DiagramJson.Save(document);
        Assert.DoesNotContain("texts", old);
        Assert.Empty(DiagramJson.Load(old, Library).Texts);
        var text = document.AddText("Größe \"A\"\n2 Ω", new Point(10, 20), 200);
        document.UpdateText(text.Id, t => t with { IsBold = true, HasFrame = true, FontSize = 9.5 });
        var json = DiagramJson.Save(document);
        Assert.Equal(document.Texts, DiagramJson.Load(json, Library).Texts);
        foreach (var (from, to) in new[] { ("\"fontSize\": 9.5", "\"fontSize\": 0"), ($"\"id\": \"{text.Id}\"", "\"id\": \"d1\""), ("\"width\": 200", "\"width\": 1") })
        {
            Assert.Contains(from, json);
            Assert.Throws<InvalidDataException>(() => DiagramJson.Load(json.Replace(from, to), Library));
        }
    }

    [Fact]
    public void The_check_finds_texts_off_the_sheet()
    {
        var document = new WiringDocument { Sheet = new DiagramSheet(PaperSizes.Find("A4")!) };
        document.AddText("Inside", new Point(200, 200));
        Assert.Empty(new SheetRule().Check(document.State));
        var outside = document.AddText("Far away from everything else", new Point(5000, 200));
        var issue = Assert.Single(new SheetRule().Check(document.State));
        Assert.Equal([outside.Id], issue.ItemIds);
        Assert.Contains("text \"Far away from everything…\"", issue.Message);
    }

    [Fact]
    public void Click_type_and_click_elsewhere_adds_a_text() => Wpf.Run(window =>
    {
        var (diagram, surface) = Show(window, canFocus: true);
        window.Activate();
        diagram.StartPlacingText();
        Assert.True(diagram.IsPlacingText);
        surface.NewText(new Point(203, 100), new Point(203, 100));
        diagram.StopPlacing();
        Wpf.Settle();
        var editor = surface.TextEditor!;
        Assert.True(editor.IsFocused);
        editor.Text = "Supply from -X1";
        Assert.Empty(diagram.Document.Texts);
        diagram.Zoom = 2; // the box follows
        Wpf.Settle();
        Assert.Equal(surface.ToView(new Point(200, 100)), editor.TranslatePoint(default, surface));
        surface.Focus();
        Assert.Null(surface.TextEditor);
        var text = Assert.Single(diagram.Document.Texts);
        Assert.Equal(("Supply from -X1", new Point(200, 100), (double?)null), (text.Text, text.Position, text.Width));
        Assert.Equal([text.Id], diagram.Selection.Ids);

        // Escape leaves the text as it was, and an emptied text goes away.
        diagram.EditText(text.Id);
        surface.TextEditor!.Text = "Other";
        surface.TextEditor.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(surface)!, 0, Key.Escape) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        Assert.Equal("Supply from -X1", diagram.Document.Texts[0].Text);
        diagram.EditText(text.Id);
        surface.TextEditor!.Text = "";
        diagram.EndTextEdit();
        Assert.Empty(diagram.Document.Texts);
    });

    [Fact]
    public void Letters_typed_in_a_text_are_no_shortcuts() => Wpf.Run(window =>
    {
        var (diagram, surface) = Show(window, canFocus: true);
        window.Activate();
        var text = diagram.Document.AddText("Note", new Point(100, 100));
        diagram.SelectAll();
        var state = diagram.Document.State;
        diagram.EditText(text.Id);
        Wpf.Settle();
        diagram.SelectAll();
        foreach (var key in new[] { Key.R, Key.T, Key.Delete, Key.Left })
            surface.TextEditor!.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(surface)!, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
        Assert.Same(state, diagram.Document.State);
        Assert.False(diagram.IsPlacingText);
        Assert.NotNull(surface.TextEditor);
    });

    [Fact]
    public void The_menu_opens_a_text_that_stays_open() => Wpf.Run(window =>
    {
        var (diagram, surface) = Show(window, canFocus: true);
        window.Activate();
        surface.Focus();
        var menu = surface.MenuAt(surface.ToView(new Point(100, 100)));
        menu.IsOpen = true;
        Wpf.Settle();
        var item = menu.Items.OfType<MenuItem>().Single(i => (string)i.Header == "Add text here");
        ((IInvokeProvider)new MenuItemAutomationPeer(item).GetPattern(PatternInterface.Invoke)).Invoke();
        menu.IsOpen = false;
        Wpf.Settle();
        Assert.NotNull(surface.TextEditor);
        surface.TextEditor.Text = "From the menu";
        diagram.EndTextEdit();
        var text = diagram.Document.Texts.Single();
        menu = surface.MenuAt(surface.ToView(text.Position + new Vector(5, 5)));
        Assert.Equal(["Edit text", "Delete"], menu.Items.OfType<MenuItem>().Take(2).Select(i => (string)i.Header));
    });

    [Fact]
    public void A_text_goes_to_the_drawing_it_was_typed_on() => Wpf.Run(window =>
    {
        var (diagram, surface) = Show(window);
        var first = diagram.Document;
        surface.NewText(default, default);
        surface.TextEditor!.Text = "For the first";
        diagram.Document = new WiringDocument();
        Assert.Equal("For the first", Assert.Single(first.Texts).Text);
        Assert.Empty(diagram.Document.Texts);
        Assert.Null(surface.TextEditor);
    });

    [Fact]
    public void The_mouse_places_moves_and_widens_a_text() => Wpf.Run(window =>
    {
        var (diagram, surface) = Show(window);
        diagram.StartPlacingText();
        Drag(surface, new Point(100, 100), new Point(300, 140));
        Assert.False(diagram.IsPlacingText);
        surface.TextEditor!.Text = "A comment with a width";
        diagram.EndTextEdit();
        DiagramText Text() => diagram.Document.Texts.Single();
        Assert.Equal(200, Text().Width);
        Drag(surface, new Point(110, 110), new Point(110, 160));
        Assert.Equal(new Point(100, 150), Text().Position);
        var handle = new Point(Text().Bounds.Right + 4, Text().Bounds.Top + Text().Bounds.Height / 2);
        Drag(surface, handle, handle + new Vector(-100, 0));
        Assert.Equal((100.0, new Point(100, 150)), (Text().Width, Text().Position));
        surface.Press(MouseButton.Left, surface.ToView(new Point(80, 130)));
        surface.Drag(surface.ToView(new Point(260, 300)));
        Assert.Equal([Text().Id], diagram.Selection.Ids);
        surface.Release(surface.ToView(new Point(260, 300)));
        diagram.DeleteSelection();
        Assert.Empty(diagram.Document.Texts);
        Assert.Single(diagram.Document.Devices);
    });

    [Fact]
    public void The_inspector_edits_the_selected_text() => Wpf.Run(window =>
    {
        var (diagram, _) = Show(window);
        var text = diagram.Document.AddText("Note", new Point(100, 100));
        diagram.Select(text.Id);
        Wpf.Settle();
        Assert.Equal((true, false, false, "Text"), (diagram.Selection.HasText, diagram.Selection.HasDevice, diagram.Selection.HasWire, diagram.Selection.Title));
        var field = Wpf.Descendants(diagram).OfType<Controls.UiTextField>().Single(f => f.Label == "Text" && f.IsVisible);
        field.Text = "First\r\nSecond";
        field.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        diagram.Selection.HasTextFrame = true;
        diagram.Selection.TextFontSize = 16;
        diagram.Selection.TextWidth = 150;
        Assert.Equal(text with { Text = "First\nSecond", HasFrame = true, FontSize = 16, Width = 150 }, diagram.Document.Texts[0]);
        Assert.Throws<ArgumentException>(() => diagram.Selection.TextContent = ""); // the field shows why
        Assert.Equal("First\nSecond", diagram.Document.Texts[0].Text);
    });

    [Fact]
    public void A_text_goes_along_to_another_sheet()
    {
        var project = new WiringProject(Library);
        var (one, two) = (project.AddSheet("One"), project.AddSheet("Two"));
        var lamp = one.Document.AddDevice(Library.Find("lamp")!, new Point(300, 300));
        var text = one.Document.AddText("Beside the lamp", new Point(360, 300));
        one.Document.UpdateText(text.Id, t => t with { HasFrame = true });
        var stays = one.Document.AddText("Stays", new Point(360, 500));
        var moved = Assert.Single(project.MoveDevices(one, [lamp.Id, text.Id], two));
        Assert.Equal([stays], one.Document.Texts);
        var there = Assert.Single(two.Document.Texts);
        Assert.Equal((new Vector(60, 0), true), (there.Position - moved.Position, there.HasFrame));
        project.MoveDevices(two, [there.Id], one); // a text alone
        Assert.Equal((2, 0), (one.Document.Texts.Count, two.Document.Texts.Count));
    }
}
