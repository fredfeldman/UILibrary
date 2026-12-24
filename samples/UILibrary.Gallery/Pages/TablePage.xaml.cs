using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using UILibrary.Wpf.Reports;

namespace UILibrary.Gallery.Pages;

public partial class TablePage : UserControl
{
    private readonly ObservableCollection<Order> _orders = Order.Sample(5000);

    public TablePage()
    {
        InitializeComponent();
        Orders.ItemsSource = _orders;
    }

    private void OnAdd(object sender, RoutedEventArgs e)
    {
        var order = new Order
        {
            Id = _orders.Max(o => o.Id) + 1, Customer = "New customer", Region = "North", Status = "Processing",
            Ordered = DateTime.Today, Quantity = 1,
        };
        _orders.Insert(0, order);
        Orders.SelectedItem = order;
        Orders.ScrollIntoView(order);
    }

    private void OnPrinting(object sender, PrintingEventArgs e) => e.Report.Title = "Order report";

    private void OnGroup(object sender, RoutedEventArgs e) =>
        Orders.GroupBy = GroupToggle.IsChecked == true ? nameof(Order.Region) : null;
}
