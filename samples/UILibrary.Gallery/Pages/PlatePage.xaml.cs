using System.Windows;
using System.Windows.Controls;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Projects;

namespace UILibrary.Gallery.Pages;

public partial class PlatePage : UserControl
{
    private readonly WiringProject _project = new(DeviceLibrary.CreateDefault());

    public PlatePage()
    {
        InitializeComponent();
        var sheet = _project.AddSheet("Control");
        string[] devices = ["variable-speed-drive", "breaker-3p", "contactor-3p", "breaker-1p", "fuse", "fuse", "relay-coil", "terminal", "terminal", "terminal", "button-no", "lamp"];
        for (var i = 0; i < devices.Length; i++)
            if (_project.Library.Find(devices[i]) is { } definition) sheet.Document.AddDevice(definition, new(100 + i * 120, 200));

        _project.SetPart(WiringProject.PanelKey, new PartInfo { Accessories = [new(null, "EXAMPLE-1", "Enclosure, 800 × 1000 mm"), new(null, "EXAMPLE-2", "End clamp", 4)] });
        _project.Layout.AddFixture(FixtureKind.Duct, isVertical: true);
        Arrange();
        _project.Layout.Resize(_project.Layout.State.Fixtures[^1].Id, false, _project.Layout.State.PlateHeight);

        Plate.Layout = _project.Layout;
        Plate.LabelOf = key => _project.Index.LabelOf(key);
        Plate.Selected = _project.Layout.State.Fixtures[^1].Id;
        _project.Changed += (_, _) => ShowParts();
        ShowParts();
    }

    private void ShowParts() => Parts.ItemsSource = ProjectLists.Bom(_project.Index);

    private void Arrange()
    {
        var index = _project.Index;
        _project.Layout.Commit(PanelLayout.Arrange(_project.Layout.State, index.Components.Where(index.IsOnPlate).Select(c => PhysicalData.ItemFor(c))));
    }

    private void OnArrange(object sender, RoutedEventArgs e) => Arrange();
    private void OnUndo(object sender, RoutedEventArgs e) => _project.Layout.Undo();
    private void OnRail(object sender, RoutedEventArgs e) => Plate.Selected = _project.Layout.AddFixture(FixtureKind.Rail).Id;
    private void OnDuct(object sender, RoutedEventArgs e) => Plate.Selected = _project.Layout.AddFixture(FixtureKind.Duct).Id;
    private void OnVerticalDuct(object sender, RoutedEventArgs e) => Plate.Selected = _project.Layout.AddFixture(FixtureKind.Duct, isVertical: true).Id;
}
