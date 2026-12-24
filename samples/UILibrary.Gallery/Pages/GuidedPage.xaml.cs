using System.Collections.ObjectModel;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Windows;
using System.Windows.Controls;
using UILibrary.Wpf.Controls;

namespace UILibrary.Gallery.Pages;

public partial class GuidedPage : UserControl
{
    private static readonly string[] Places = ["Pump station", "Panel A1", "Sheet 3", "Motor starter"];

    public GuidedPage()
    {
        InitializeComponent();
        NewProject.DataContext = new Project();
        Supply.Item = new Feed();
        Parts.ItemsSource = new[]
        {
            new Part { Tag = "-Q1", Description = "Main switch", Kind = PartKind.Breaker, Price = 84.50m, Note = "Door handle in red and yellow." },
            new Part { Tag = "-K1", Description = "Contactor, 9 A", Kind = PartKind.Contactor, Price = 21.90m },
            new Part { Tag = "-F2", Description = "Fuse holder", Kind = PartKind.Fuse, Price = 6.20m },
        };
        Parts.Next();
        OnResetWay(null, null);
    }

    // The breadcrumb only says what was chosen. Going there is up to the app.
    private void OnPlace(object? sender, UiBreadcrumbEventArgs e) => ((UiBreadcrumb)sender!).ItemsSource = Places.Take(e.Index + 1).ToList();

    private void OnResetWay(object? sender, RoutedEventArgs? e) => (Way.ItemsSource, ShortWay.ItemsSource) = (Places, Places);

    private void OnNextStep(object sender, RoutedEventArgs e) => Release.CurrentIndex = Release.CurrentIndex >= 3 ? 0 : Release.CurrentIndex + 1;

    private void OnFinished(object? sender, EventArgs e)
    {
        UiMessage.Show(this, $"{((Project)NewProject.DataContext).Name} is created.", "New project", Tone.Success);
        NewProject.CurrentIndex = 0;
    }

    private void OnCanceled(object? sender, EventArgs e) => NewProject.CurrentIndex = 0;

    private void OnSaved(object? sender, UiDataFormEventArgs e) => Log.Text = $"{((Part)e.Item).Tag} is saved";

    private void OnEditCanceled(object? sender, UiDataFormEventArgs e) => Log.Text = $"{((Part)e.Item).Tag} is as it was";

    private sealed class Project : INotifyPropertyChanged
    {
        private string _name = "Cooling plant";
        private bool _hasMotors = true;

        public string Name { get => _name; set { _name = value; PropertyChanged?.Invoke(this, new(null)); } }
        public bool HasName => !string.IsNullOrWhiteSpace(Name);
        public bool HasMotors { get => _hasMotors; set { _hasMotors = value; PropertyChanged?.Invoke(this, new(nameof(HasMotors))); } }
        public event PropertyChangedEventHandler? PropertyChanged;
    }

    private enum Net { Star, Delta, SinglePhase }

    private sealed class Feed
    {
        [DisplayName("Voltage (V)"), Range(12, 1000)] public int Voltage { get; set; } = 400;
        [DisplayName("Frequency (Hz)"), Range(0, 400)] public int Frequency { get; set; } = 50;
        public Net Net { get; set; }
        [DisplayName("Fuse in front (A)"), Range(1, 4000), Description("From the building's drawings")] public int Fuse { get; set; } = 63;
    }

    private enum PartKind { Contactor, Relay, Breaker, Fuse }

    private sealed class Part
    {
        [Category("Part"), Required(ErrorMessage = "Enter a tag."), RegularExpression("-[A-Z]+[0-9]+", ErrorMessage = "Such as -K1.")] public string Tag { get; set; } = "";
        [Category("Part")] public PartKind Kind { get; set; }
        [Category("Part"), Required(ErrorMessage = "Say what it is.")] public string Description { get; set; } = "";
        [Category("Part"), DisplayName("Mounted on the door")] public bool OnDoor { get; set; }
        [Category("Order"), Range(0, 100_000)] public decimal Price { get; set; }
        [Category("Order"), DisplayName("Needed on")] public DateTime Needed { get; set; } = new(2027, 2, 1);
        [Category("Order"), DataType(DataType.MultilineText)] public string Note { get; set; } = "";
    }
}
