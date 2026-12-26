using System.Windows;
using System.Windows.Controls;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Gallery.Pages;

public partial class CyclePage : UserControl
{
    private bool _isFilling;

    public CyclePage()
    {
        InitializeComponent();
        Kind.ItemsSource = Refrigerant.All;
        Kind.SelectedItem = Refrigerant.Get("R134a");
    }

    private void OnKind(object sender, SelectionChangedEventArgs e)
    {
        var refrigerant = (Refrigerant)Kind.SelectedItem;
        var isCarbonDioxide = refrigerant.CriticalTemperature < 40;
        _isFilling = true;
        Evaporating.Value = -10;
        High.Value = isCarbonDioxide ? 90 : (decimal)Math.Round(refrigerant.BubblePressure(40), 1);
        Liquid.Value = 35;
        // A good compressor loses about a third.
        var low = refrigerant.DewPressure(-10);
        var ideal = new RefrigerationCycle(refrigerant, low, (double)High.Value, -10 + 8, 35);
        Superheat.Value = 8;
        Discharge.Value = (decimal)Math.Round(refrigerant.Temperature((double)High.Value, ideal.Points[0].Enthalpy + ideal.Compression / 0.7), 1);
        _isFilling = false;
        Update();
    }

    private void OnUnits(object sender, RoutedEventArgs e) => Diagram.Units = UsUnits.IsChecked == true ? ChartUnits.UnitedStates : ChartUnits.Metric;

    private void OnChanged(object sender, RoutedPropertyChangedEventArgs<decimal?> e) => Update();

    private void Update()
    {
        if (_isFilling || Diagram is null || Kind.SelectedItem is not Refrigerant refrigerant) return;
        double Number(UILibrary.Wpf.Controls.UiNumericField field) => field.Value is { } value ? (double)value : double.NaN;
        var cycle = new RefrigerationCycle(refrigerant, refrigerant.DewPressure(Number(Evaporating)), Number(High), Number(Evaporating) + Number(Superheat), Number(Liquid), Number(Discharge));
        (Diagram.Refrigerant, Diagram.Cycle) = (refrigerant, cycle);
        Result.Text = cycle.IsValid
            ? $"COP {cycle.Cop:0.00}\nCooling {cycle.Cooling:0} kJ/kg\nCompression {cycle.Compression:0} kJ/kg\nIsentropic efficiency {cycle.IsentropicEfficiency:P0}" + (double.IsFinite(cycle.Subcooling) ? $"\nSubcooling {cycle.Subcooling:0.0} K" : "\nAbove the critical pressure")
            : "These numbers make no cycle.";
    }
}
