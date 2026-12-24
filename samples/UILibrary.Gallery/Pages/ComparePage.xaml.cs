using System.Windows.Controls;

namespace UILibrary.Gallery.Pages;

public partial class ComparePage : UserControl
{
    public ComparePage()
    {
        InitializeComponent();
        string[] colors = ["BK", "BN", "GY", "BU"];
        List<Wire> Revision() => [.. Enumerable.Range(1, 14).Select(i => new Wire { Number = $"W{100 + i}", Size = "1.5 mm²", Color = colors[i % 4], From = $"-K1:{i}", To = $"-X1:{i}", Length = 1 + i % 5 * 0.4 })];
        var (before, after) = (Revision(), Revision());
        (after[2].Size, after[2].Length) = ("2.5 mm²", 2.8);
        after[6].To = "-X2:1";
        after[9].Color = "RD";
        after.RemoveRange(4, 1);
        after.Add(new Wire { Number = "W115", Size = "4 mm²", Color = "BK", From = "-Q1:2", To = "-X2:2", Length = 0.9 });
        after.Add(new Wire { Number = "W116", Size = "4 mm²", Color = "BK", From = "-Q1:4", To = "-X2:3", Length = 0.9 });
        (Wires.Before, Wires.After) = (before, after);
    }

    private sealed class Wire
    {
        public string Number { get; set; } = "";
        public string Size { get; set; } = "";
        public string Color { get; set; } = "";
        public string From { get; set; } = "";
        public string To { get; set; } = "";
        public double Length { get; set; }
    }
}
