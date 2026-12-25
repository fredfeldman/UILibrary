using System.Windows.Controls;
using UILibrary.Wpf.Formulas;

namespace UILibrary.Gallery.Pages;

public partial class FormulasPage : UserControl
{
    private static readonly double[] Sizes = [6, 10, 13, 16, 20, 25, 32, 40, 50, 63];

    public FormulasPage()
    {
        InitializeComponent();
        FormulaName[] names =
        [
            new("Motor current", 8.4m, "In A, from the plate of the motor"),
            new("Count", 3m, "How many motors run at once"),
            new("Depth", 164m, "Of the deepest device, in mm"),
            new("Area", 2.5m, "Of the wire, in mm²"),
            new("Length", null, "Of the cable, in m"),
        ];
        FormulaFunction[] functions =
        [
            new("NEXTSIZE", "current", "The next larger breaker.", a => a[0] is double current && Sizes.FirstOrDefault(s => s >= current) is > 0 and var size ? size : throw new ArgumentException("There is no breaker for this current.")),
        ];
        Values.ItemsSource = names;
        foreach (var field in new[] { Sum, Breaker, Check, Loss }) (field.Names, field.Functions) = (names, functions);
    }
}
