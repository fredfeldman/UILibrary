using System.Windows;
using System.Windows.Controls;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Gallery.Pages;

public partial class OverviewPage : UserControl
{
    private static readonly string[] Makers = ["North Switchgear", "Relay Works", "Terminal and Rail", "Cable House"];
    private static readonly string[] States = ["Ordered", "On the way", "Delivered"];

    private readonly Order[] _orders = [.. Enumerable.Range(0, 24).Select(i => new Order(
        $"Order {1048 - i}", Makers[i % 4], new DateTime(2026, 12, 23).AddDays(-i * 5), 3 + i * 7 % 40, 40 + i * 137 % 900, States[Math.Min(i / 3, 2)]))];
    private readonly string _usual;

    public OverviewPage()
    {
        InitializeComponent();
        foreach (var (week, count) in new[] { ("W 47", 4), ("W 48", 7), ("W 49", 3), ("W 50", 9), ("W 51", 6), ("W 52", 2) }) Weeks.Items.Add(new BarItem(week, count));
        Load.Values = new double[] { 52, 55, 61, 58, 66, 71, 69, 78, 74, 70 };
        _usual = Board.SaveLayout(); // an app keeps this in its settings, and saves in LayoutChanged
        OnPeriod(null, EventArgs.Empty);
    }

    private void OnResetTiles(object sender, RoutedEventArgs e) => Board.LoadLayout(_usual);

    private void OnChecks(object sender, RoutedEventArgs e) => Pages.SelectedIndex = 3;

    private void OnPeriod(object? sender, EventArgs e)
    {
        var shown = _orders.Where(o => Period.Contains(o.Ordered)).ToList();
        Orders.ItemsSource = shown;
        Count.Text = $"{shown.Count} of {_orders.Length} orders";
    }

    private sealed record Order(string Number, string Maker, DateTime Ordered, int Parts, decimal Price, string State);
}
