using System.Collections.ObjectModel;
using System.Windows.Controls;

namespace UILibrary.Gallery.Pages;

public partial class TreePage : UserControl
{
    public TreePage()
    {
        InitializeComponent();
        Parts.Roots = new[]
        {
            new Part("Enclosure", "+A1", "Mounted", 1, 38,
                new Part("Mounting plate", "", "Mounted", 1, 11.5),
                new Part("Door", "", "Mounted", 1, 9,
                    new Part("Main switch", "-Q1", "Mounted", 1, 0.8),
                    new Part("Signal lamp", "-P1", "Ordered", 3, 0.1))),
            new Part("Power", "", null, null, null,
                new Part("Motor protection switch", "-Q2", "Mounted", 2, 0.6),
                new Part("Contactor", "-K1", "Ordered", 2, 0.5,
                    new Part("Auxiliary contact block", "-K1.1", "Missing", 2, 0.05),
                    new Part("Surge suppressor", "-K1.2", "Ordered", 2, 0.02))),
            new Part("Terminals", "-X1", null, null, null,
                new Part("Feed-through terminal", "-X1:1-20", "Mounted", 20, 0.4),
                new Part("Earth terminal", "-X1:PE", "Mounted", 4, 0.1),
                new Part("End bracket", "", "Missing", 2, 0.1)),
        };
    }

    private sealed class Part(string name, string tag, string? status, int? quantity, double? weight, params Part[] parts)
    {
        public string Name { get; set; } = name;
        public string Tag { get; set; } = tag;
        public string? Status { get; } = status;
        public int? Quantity { get; set; } = quantity;
        public double? Weight { get; set; } = weight;
        public ObservableCollection<Part> Parts { get; } = new(parts);
    }
}
