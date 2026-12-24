using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Windows.Controls;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Gallery.Pages;

public partial class EditorsPage : UserControl
{
    public EditorsPage()
    {
        InitializeComponent();
        Properties.SelectedObject = new Motor();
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

    private sealed record Signal(string Name, string Type);

    private enum Starting { Direct, StarDelta, SoftStarter, Drive }

    private sealed class Motor
    {
        private string _tag = "-M1";

        [Category("Identity"), Description("Reference designation on the drawings")]
        public string Tag
        {
            get => _tag;
            set => _tag = value.StartsWith('-') ? value : throw new ArgumentException("Start with a hyphen, such as -M1.");
        }
        [Category("Identity"), DisplayName("Ordered on")] public DateTime Ordered { get; set; } = new(2027, 1, 14);
        [Category("Identity"), DisplayName("Test at")] public TimeOnly Test { get; set; } = new(9, 30);
        [Category("Electrical"), DisplayName("Power (kW)"), Range(0.1, 500)] public double Power { get; set; } = 7.5;
        [Category("Electrical"), DisplayName("Poles"), Range(2, 12)] public int Poles { get; set; } = 4;
        [Category("Electrical")] public Starting Starting { get; set; } = Starting.StarDelta;
        [Category("Electrical"), DisplayName("Speed (rpm)"), Description("Without slip, at 50 Hz")] public int Speed => 6000 / Math.Max(1, Poles);
        [Category("Drawing"), DisplayName("Line color")] public Color Line { get; set; } = Color.FromRgb(0x2A, 0x9D, 0x6F);
        [Category("Drawing"), DisplayName("Show terminals")] public bool ShowTerminals { get; set; } = true;
    }
}
