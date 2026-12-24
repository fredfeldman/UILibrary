using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Controls;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Table;

namespace UILibrary.Gallery.Pages;

public enum WireUse { Power, Control, Signal }

/// <summary>A wire of the sample. The table makes new ones, so it has a constructor without parameters.</summary>
public class SampleWire : IDataErrorInfo
{
    public string Number { get; set; } = "";
    public string Size { get; set; } = "1.5 mm²";
    public string Color { get; set; } = "BK";
    public WireUse Use { get; set; }
    public double Length { get; set; } = 1;
    public string Part { get; set; } = "";
    public DateTime? Tested { get; set; }
    public bool Shielded { get; set; }

    string IDataErrorInfo.Error => "";
    string IDataErrorInfo.this[string column] => column == nameof(Length) && Length <= 0 ? "A wire has a length" : "";
}

/// <summary>Invented, for the suggestions.</summary>
public sealed record SampleFerrule(string Number, string Name);

public partial class WireListPage : UserControl
{
    public WireListPage()
    {
        InitializeComponent();
        Sizes.ItemsSource = new[] { "0.75 mm²", "1 mm²", "1.5 mm²", "2.5 mm²", "4 mm²", "6 mm²" };
        Parts.ItemsSource = new SampleFerrule[] { new("F-075-GY", "0.75 mm², grey"), new("F-100-RD", "1 mm², red"), new("F-150-BK", "1.5 mm², black"), new("F-250-BU", "2.5 mm², blue") };
        string[] colors = ["BK", "BN", "GY", "BU", "GNYE", "RD"];
        Wires.ItemsSource = new ObservableCollection<SampleWire>(Enumerable.Range(0, 40).Select(i => new SampleWire
        {
            Number = i < 25 ? $"W{101 + i}" : "", Size = i % 6 == 4 ? "2.5 mm²" : "1.5 mm²", Color = colors[i % 6], Use = (WireUse)(i / 6 % 3), Length = 0.5 + i * 7 % 40 / 10.0,
            Part = i % 6 == 4 ? "F-250-BU" : i % 5 == 0 ? "" : "F-150-BK", Tested = i % 3 == 0 ? new DateTime(2026, 12, 1).AddDays(i) : null, Shielded = i / 6 % 3 == 2,
        }));
        // A view to start with. An app would load the layout that it saved. The first line remembers how the table starts.
        Wires.ResetLayout();
        Wires.SetColumnFilter(Wires.Columns[0], FilterOperator.Blank);
        Wires.SaveView("Without a number");
        Wires.ResetLayout();
    }

    private void OnShow(object? sender, UiRowEventArgs e)
    {
        var wire = (SampleWire)e.Row;
        UiMessage.Show(this, $"{wire.Size}, {wire.Length:N1} m, {wire.Use}", wire.Number == "" ? "Wire without a number" : wire.Number);
    }
}
