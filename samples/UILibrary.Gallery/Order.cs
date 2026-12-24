using System.Collections.ObjectModel;
using System.ComponentModel;

namespace UILibrary.Gallery;

public class Order : IDataErrorInfo
{
    public int Id { get; init; }
    public string Customer { get; set; } = "";
    public string Region { get; set; } = "";
    public string Status { get; set; } = "";
    public DateTime Ordered { get; set; }
    public int Quantity { get; set; }
    public decimal Amount { get; set; }
    public double Fulfilled { get; set; }
    public bool Paid { get; set; }

    string IDataErrorInfo.Error => "";
    string IDataErrorInfo.this[string column] => column switch
    {
        nameof(Customer) when string.IsNullOrWhiteSpace(Customer) => "Customer is required",
        nameof(Quantity) when Quantity < 1 => "Quantity must be at least 1",
        _ => "",
    };

    public static ObservableCollection<Order> Sample(int count)
    {
        string[] customers = ["Alder Freight", "Brightwater Foods", "Cobalt Instruments", "Dune Outfitters", "Eastgate Medical",
            "Fern & Field", "Granite Works", "Harbor Lighting", "Isle Ceramics", "Juniper Labs"];
        string[] regions = ["North", "South", "East", "West"];
        string[] statuses = ["Shipped", "Shipped", "Shipped", "Processing", "Processing", "On hold", "Cancelled"];
        var random = new Random(7);
        var start = new DateTime(2026, 12, 18);
        return new ObservableCollection<Order>(Enumerable.Range(0, count).Select(i =>
        {
            var status = statuses[random.Next(statuses.Length)];
            var quantity = random.Next(1, 240);
            return new Order
            {
                Id = 10000 + count - i,
                Customer = customers[random.Next(customers.Length)],
                Region = regions[random.Next(regions.Length)],
                Status = status,
                Ordered = start.AddDays(-i / 14),
                Quantity = quantity,
                Amount = Math.Round(quantity * (decimal)(8 + random.NextDouble() * 90), 2),
                Fulfilled = status switch { "Shipped" => 100, "Cancelled" => 0, _ => random.Next(5, 95) },
                Paid = status == "Shipped" || random.Next(3) == 0,
            };
        }));
    }
}
