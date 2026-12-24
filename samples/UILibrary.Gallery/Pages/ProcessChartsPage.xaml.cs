using System.Windows;
using System.Windows.Controls;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Gallery.Pages;

public partial class ProcessChartsPage : UserControl
{
    public ProcessChartsPage()
    {
        InitializeComponent();
        Colors.ItemsSource = Enum.GetValues<ColorScale>();
        // Warmer at the door on the right and at the top. One sensor has no signal.
        var values = new double[5, 12];
        for (var shelf = 0; shelf < 5; shelf++)
            for (var bay = 0; bay < 12; bay++) values[shelf, bay] = -20.5 + (4 - shelf) * 0.7 + Math.Exp((bay - 11) / 2.0) * 5 + Math.Sin(shelf * 5 + bay * 3) * 0.4;
        values[2, 4] = double.NaN;
        Map.Values = values;
        Map.RowNames = ["Shelf 5", "Shelf 4", "Shelf 3", "Shelf 2", "Shelf 1"];
        Map.ColumnNames = Enumerable.Range(1, 12).Select(n => $"Bay {n}").ToArray();

        IEnumerable<Point> Curve(double to, Func<double, double> of) => Enumerable.Range(0, 41).Select(i => new Point(to * i / 40, of(to * i / 40)));
        foreach (var speed in new[] { 50, 40, 30 })
        {
            var part = speed / 50.0;
            Pump.Series.Add(new XYSeries($"{speed} Hz", Curve(60 * part, q => 32 * part * part - 0.0058 * q * q)));
        }
        Pump.Series.Add(new XYSeries("Pipes", Curve(60, q => 6 + 0.0062 * q * q)));
        Pump.Mark = new Point(33.4, 6 + 0.0062 * 33.4 * 33.4);

        Valve.Series.Add(new XYSeries("Linear", Curve(100, x => x)));
        Valve.Series.Add(new XYSeries("Equal percentage", Curve(100, x => 100 * Math.Pow(50, x / 100 - 1))));
        Valve.Series.Add(new XYSeries("Measured", [new(10, 4), new(25, 6.5), new(40, 11), new(55, 18), new(70, 33), new(85, 57), new(95, 84)]) { Style = XYStyle.Points });
    }
}
