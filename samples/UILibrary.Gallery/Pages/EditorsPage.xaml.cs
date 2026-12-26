using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Gallery.Pages;

public partial class EditorsPage : UserControl
{
    private readonly Motor[] _motors = [new(), new() { Tag = "-M2", Power = 11, Starting = Starting.Drive }];

    public EditorsPage()
    {
        InitializeComponent();
        Properties.SelectedObject = _motors[0];
        Approvals.ItemsSource = new[] { "CE", "UL", "CSA", "UKCA", "RCM", "CCC", "EAC" };
        Approvals.SelectedItems!.Add("CE");
        Approvals.SelectedItems.Add("UL");
        Operand.ItemsSource = new Signal[]
        {
            new("Motor_Run", "BOOL"), new("Motor_Speed", "REAL"), new("Motor_Fault", "BOOL"), new("Start_Motor", "BOOL"), new("Tank_Level", "REAL"),
            new("Pump_Hours", "DINT"), new("Delay.Q", "BOOL"), new("Delay.ET", "TIME"), new("Alarm_Horn", "BOOL"),
        };
    }

    private void OnPropertyValueChanged(object? sender, UiPropertyChangedEventArgs e) =>
        LastEdit.Text = $"{e.Item.DisplayName}: {e.OldValue} → {e.NewValue}";

    private void OnBoth(object sender, RoutedEventArgs e) => Properties.SelectedObjects = Both.IsChecked == true ? _motors : null;

    private sealed record Signal(string Name, string Type);

    private enum Protection { Breaker, Fuses, OverloadRelay }
    private enum Starting { Direct, StarDelta, SoftStarter, Drive }

    private sealed class Motor
    {
        private string _tag = "-M1";

        [Category("Identity"), Description("Reference designation on the drawings"), MergableProperty(false)]
        public string Tag
        {
            get => _tag;
            set => _tag = value.StartsWith('-') ? value : throw new ArgumentException("Start with a hyphen, such as -M1.");
        }
        [Category("Identity"), DisplayName("Ordered on")] public DateTime Ordered { get; set; } = new(2027, 1, 14);
        [Category("Identity"), DisplayName("Test at")] public TimeOnly Test { get; set; } = new(9, 30);
        [Category("Electrical"), Unit("kW"), Range(0.1, 500)] public double Power { get; set; } = 7.5;
        [Category("Electrical"), DisplayName("Poles"), Range(2, 12)] public int Poles { get; set; } = 4;
        [Category("Electrical")] public Starting Starting { get; set; } = Starting.StarDelta;
        [Category("Electrical"), Unit("rpm"), Description("Without slip, at 50 Hz")] public int Speed => 6000 / Math.Max(1, Poles);
        [Category("Electrical")] public Protection? Protection { get; set; }
        [Category("Drawing"), DisplayName("Line color")] public Color Line { get; set; } = Color.FromRgb(0x2A, 0x9D, 0x6F);
        [Category("Drawing"), DisplayName("Show terminals")] public bool ShowTerminals { get; set; } = true;
    }
}
