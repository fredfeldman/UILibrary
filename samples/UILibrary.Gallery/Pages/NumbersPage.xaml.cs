using System.Windows.Controls;
using System.Windows.Input;
using UILibrary.Wpf.Instruments;
using UILibrary.Wpf.Table;

namespace UILibrary.Gallery.Pages;

public partial class NumbersPage : UserControl
{
    private static readonly string[] Panels = ["Pump station", "Control desk", "Motor control", "Junction box"];
    private static readonly (string Kind, int Price)[] Kinds = [("Drives", 640), ("Breakers", 85), ("Controllers", 390), ("Terminals", 6), ("Relays", 24), ("Power supplies", 145), ("Cable", 30)];
    private static readonly string[] Makers = ["North Switchgear", "Relay Works", "Terminal and Rail"];

    public NumbersPage()
    {
        InitializeComponent();
        var random = new Random(7);
        var parts = Enumerable.Range(0, 600).Select(_ =>
        {
            var (kind, price) = Kinds[random.Next(Kinds.Length)];
            // A small box has no drives.
            var panel = Panels[random.Next(kind == "Drives" ? 3 : 4)];
            return new Part(panel, kind, Makers[random.Next(3)], new DateTime(2026, 9, 1).AddDays(random.Next(120)), Math.Round(price * (decimal)(0.8 + random.NextDouble() * 0.5), 2), Math.Round(random.NextDouble() * 2, 1));
        }).ToList();

        Costs.Source = parts;
        foreach (var kind in parts.GroupBy(p => p.Kind).OrderByDescending(g => g.Sum(p => p.Cost))) Ring.Items.Add(new BarItem(kind.Key, (double)kind.Sum(p => p.Cost)));
        foreach (var panel in Panels)
            Map.Items.Add(new TreemapItem(panel, parts.Where(p => p.Panel == panel).GroupBy(p => p.Kind).Select(g => new TreemapItem(g.Key, (double)g.Sum(p => p.Cost)))));
    }

    private void OnBehind(object sender, MouseButtonEventArgs e)
    {
        if (Costs.CurrentCell is { IsValid: true, Item: PivotRow row } cell) Behind.Text = $"{row.Name}, {cell.Column.Header}: {Costs.ItemsOf(row, cell.Column).Count} parts";
    }

    private sealed record Part(string Panel, string Kind, string Maker, DateTime Ordered, decimal Cost, double Hours);
}
