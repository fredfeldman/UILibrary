using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using UILibrary.Wpf.Diagrams;

namespace UILibrary.Wpf.Tests;

public class DevicePickerTests
{
    private static readonly DeviceLibrary Library = Gallery.DemoDevices.CreateLibrary();

    private static void With(Action<UiDevicePicker, UiWiringDiagram, WiringDiagramSurface> test) => Wpf.Run(window =>
    {
        var diagram = new UiWiringDiagram { ShowDevices = false };
        var picker = new UiDevicePicker { Diagram = diagram, Library = Library, Width = 270 };
        var panel = new DockPanel();
        panel.Children.Add(picker);
        panel.Children.Add(diagram);
        window.Content = panel;
        Wpf.Settle();
        var surface = Wpf.Descendants(diagram).OfType<WiringDiagramSurface>().Single();
        surface.IsEnabled = false; // cannot capture the real mouse
        test(picker, diagram, surface);
    });

    private static DevicePickerGroup Group(UiDevicePicker picker, string name) => picker.Rows.OfType<DevicePickerGroup>().Single(g => g.Name == name);
    private static List<DevicePickerItem> Items(UiDevicePicker picker) => [.. picker.Rows.OfType<DevicePickerItem>()];

    [Fact]
    public void Groups_open_and_close() => With((picker, _, _) =>
    {
        Assert.Empty(Items(picker));
        Assert.Equal(Library.Definitions.Select(d => d.Category).Distinct(), picker.Rows.Cast<DevicePickerGroup>().Select(g => g.Name));
        var group = Group(picker, "Loads");
        picker.Click(group);
        Assert.True(group.IsOpen);
        Assert.Equal((group.Count, true), (Items(picker).Count, Items(picker).All(i => i.Group == "Loads")));
        Assert.Same(group, picker.Rows[picker.Rows.IndexOf(Items(picker)[0]) - 1]); // under its heading
        picker.Click(group);
        Assert.Empty(Items(picker));
        UiDevicePicker.OpenAllCommand.Execute(null, picker);
        Assert.Equal(Library.Definitions.Count, Items(picker).Count);
        Wpf.Settle();
        UiDevicePicker.CloseAllCommand.Execute(null, picker);
        Assert.Empty(Items(picker));
    });

    [Fact]
    public void Searching_opens_what_matches_and_then_goes_back() => With((picker, _, _) =>
    {
        picker.Toggle(Group(picker, "Loads"));
        var before = picker.Rows.ToList();
        picker.SearchText = "siemens breaker";
        Assert.All(Items(picker), i => Assert.Equal("Siemens", i.Device.Manufacturer));
        Assert.All(picker.Rows.OfType<DevicePickerGroup>(), g => Assert.True(g.IsOpen));
        var all = Items(picker).Count;
        var first = picker.Rows.OfType<DevicePickerGroup>().First();
        picker.Toggle(first);
        Assert.Equal(all - first.Count, Items(picker).Count);
        picker.SearchText = "nothing like this";
        Assert.Empty(picker.Rows);
        picker.SearchText = "";
        Assert.Equal(before, picker.Rows);
    });

    [Theory]
    [InlineData("100c09")]
    [InlineData("vfd")]
    [InlineData("estop")]
    [InlineData("mpcb abb")]
    [InlineData("psu siemens")]
    [InlineData("SP-20")]
    [InlineData("  SOLENOID  ")]
    public void Finds_common_names_and_part_numbers(string search) => Assert.Contains(Library.Definitions, d => DeviceSearch.Score(d, search) is not null);

    [Fact]
    public void Best_matches_come_first() => With((picker, _, _) =>
    {
        picker.SearchText = "contactor";
        Assert.Contains("contactor", Items(picker)[0].Device.Name, StringComparison.OrdinalIgnoreCase);
        var scores = Items(picker).TakeWhile(i => i.Group == Items(picker)[0].Group).Select(i => DeviceSearch.Score(i.Device, "contactor")).ToList();
        Assert.Equal(scores.Order(), scores);
        Assert.Null(DeviceSearch.Score(Items(picker)[0].Device, "contactor zzz"));
    });

    [Fact]
    public void Filters_by_make() => With((picker, _, _) =>
    {
        UiDevicePicker.OpenAllCommand.Execute(null, picker);
        picker.Make = "ABB";
        Assert.All(Items(picker), i => Assert.Equal("ABB", i.Device.Manufacturer));
        Assert.NotEmpty(Items(picker));
        picker.Make = UiDevicePicker.GeneralSymbols;
        Assert.All(Items(picker), i => Assert.Null(i.Device.Manufacturer));
        Assert.Equal([UiDevicePicker.AllMakes, UiDevicePicker.GeneralSymbols], picker.Makes.Take(2));
    });

    [Fact]
    public void Click_picks_up_and_the_next_click_puts_down() => With((picker, diagram, surface) =>
    {
        picker.Toggle(Group(picker, "Loads"));
        var item = Items(picker)[0];
        picker.Click(item);
        Assert.Same(item.Device, picker.Placing);
        surface.Drag(new Point(200, 150));
        var ghost = surface.Ghost!;
        Wpf.Settle();
        surface.Press(MouseButton.Left, new Point(200, 150));
        var placed = Assert.Single(diagram.Document.Devices);
        Assert.Equal((ghost.Position, item.Device), (placed.Position, placed.Definition));
        Assert.Equal([placed.Id], diagram.Selection.Ids);
        Assert.Null(picker.Placing);
        Assert.Null(surface.Ghost);
        Assert.Equal(item.Device, Items(picker).First(i => i.Group == UiDevicePicker.RecentGroup).Device);
        diagram.Document.Undo();
        Assert.Empty(diagram.Document.Devices);
    });

    [Fact]
    public void The_mouse_works_on_headings_rows_and_stars() => With((picker, _, _) =>
    {
        static void Press(UIElement on)
        {
            foreach (var routed in new[] { Mouse.PreviewMouseDownEvent, Mouse.PreviewMouseUpEvent })
                on.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = routed });
            Wpf.Settle();
        }
        TextBlock Text(string text) => Wpf.Descendants(picker).OfType<TextBlock>().First(t => t.Text == text);
        Press(Text("Loads"));
        Assert.True(Group(picker, "Loads").IsOpen);
        picker.SearchText = "horn"; // near the top, so that its row exists
        Wpf.Settle();
        var star = Wpf.Descendants(picker).OfType<Button>().First(b => b.DataContext is DevicePickerItem);
        Press(star);
        Assert.Null(picker.Placing);
        Assert.True(star.Command.CanExecute(star.CommandParameter) || ((RoutedCommand)star.Command).CanExecute(star.CommandParameter, star));
        ((RoutedCommand)star.Command).Execute(star.CommandParameter, star);
        Assert.Single(picker.Memory.Favorites);
        Wpf.Settle();
        Press(Text("Horn"));
        Assert.Equal("Horn", picker.Placing?.Name);
    });

    [Fact]
    public void Several_can_be_placed_and_right_click_stops() => With((picker, diagram, surface) =>
    {
        picker.Toggle(Group(picker, "Loads"));
        picker.Click(Items(picker)[0]);
        surface.PlaceGhost(new Point(100, 100), again: true);
        surface.PlaceGhost(new Point(300, 100), again: true);
        Assert.NotNull(diagram.Placing);
        Assert.StartsWith("Click on the drawing", diagram.StatusText);
        surface.Press(MouseButton.Right, new Point(300, 200));
        Assert.Null(surface.Release(new Point(300, 200)));
        Assert.Null(diagram.Placing);
        Assert.Equal(2, diagram.Document.Devices.Count);
        picker.Click(Items(picker)[0]);
        picker.Click(Items(picker)[0]); // puts it back
        Assert.Null(diagram.Placing);
    });

    [Fact]
    public void Turned_devices_land_where_they_were_shown_in_one_step() => With((_, diagram, _) =>
    {
        var device = diagram.AddDevice(Library.Definitions.First(d => d.Id == "demo-io-8"), new Point(200, 300), 90);
        Assert.Equal((new Point(200, 300), 90), (device.Position, device.Rotation));
        Assert.Equal(device, Assert.Single(diagram.Document.Devices));
        diagram.Document.Undo();
        Assert.Empty(diagram.Document.Devices);
    });

    [Fact]
    public void Favorites_and_open_groups_are_remembered() => With((picker, _, _) =>
    {
        var changes = 0;
        picker.MemoryChanged += (_, _) => changes++;
        picker.Toggle(Group(picker, "Loads"));
        var lamp = Items(picker)[0].Device;
        picker.ToggleFavorite(lamp);
        Assert.Equal(2, changes);
        Assert.Equal(UiDevicePicker.FavoritesGroup, ((DevicePickerGroup)picker.Rows[0]).Name);
        Assert.True(Items(picker).Count(i => i.Device == lamp && i.IsFavorite) == 2);
        var other = new UiDevicePicker { Library = Library, Memory = picker.Memory };
        Assert.Equal(picker.Rows.Select(r => r.ToString()), other.Rows.Select(r => r.ToString()));
        // Devices that are gone, such as after an update of the library, are left out.
        other.Memory = new(["gone"], ["gone"], []);
        Assert.IsType<DevicePickerGroup>(other.Rows[0]);
        Assert.Equal(Library.Definitions[0].Category, ((DevicePickerGroup)other.Rows[0]).Name);
        picker.ToggleFavorite(lamp);
        Assert.DoesNotContain(picker.Rows, r => r is DevicePickerGroup { Name: UiDevicePicker.FavoritesGroup });
    });

    [Theory]
    [InlineData(SymbolStyle.Iec, 32)]
    [InlineData(SymbolStyle.NorthAmerican, 130)]
    public void Every_device_has_a_picture(SymbolStyle style, double height) => Wpf.Run(window =>
    {
        var panel = new WrapPanel();
        foreach (var device in Library.Definitions) panel.Children.Add(new UiDeviceSymbol { Definition = device, SymbolStyle = style, Width = height * 1.4, Height = height });
        window.Content = panel;
        Wpf.Settle();
        Assert.All(panel.Children.Cast<UiDeviceSymbol>(), s =>
        {
            var drawn = System.Windows.Media.VisualTreeHelper.GetDrawing(s);
            Assert.True(drawn.Children.Count > 1, s.Definition!.Id);
            Assert.True(Rect.Inflate(new Rect(s.RenderSize), 12, 12).Contains(drawn.Bounds), $"{s.Definition!.Id} {drawn.Bounds}");
        });
    });
}
