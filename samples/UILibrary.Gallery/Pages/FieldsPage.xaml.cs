using System.ComponentModel;
using System.Windows.Controls;

namespace UILibrary.Gallery.Pages;

public partial class FieldsPage : UserControl
{
    public FieldsPage()
    {
        InitializeComponent();
        DataContext = new SampleForm();
    }

    private sealed class SampleForm : IDataErrorInfo
    {
        public string Name { get; set; } = "Robin Castellan";
        public string Email { get; set; } = "robin@example";
        public string Password { get; set; } = "";
        public string[] Regions { get; } = ["North", "South", "East", "West"];
        public string? Region { get; set; }
        public DateTime? Delivery { get; set; } = new DateTime(2027, 1, 14);
        public decimal? Price { get; set; } = 1249.5m;
        public double? Weight { get; set; } = 12.5;

        public string Error => "";
        public string this[string column] => column switch
        {
            nameof(Name) when string.IsNullOrWhiteSpace(Name) => "Enter your name",
            nameof(Email) when !(Email.Contains('@') && Email.LastIndexOf('.') > Email.IndexOf('@')) => "Enter an email address such as name@example.com",
            _ => "",
        };
    }
}
