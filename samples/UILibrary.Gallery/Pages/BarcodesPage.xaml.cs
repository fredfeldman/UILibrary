using System.Windows;
using System.Windows.Controls;
using UILibrary.Wpf.Barcodes;

namespace UILibrary.Gallery.Pages;

public partial class BarcodesPage : UserControl
{
    public BarcodesPage()
    {
        InitializeComponent();
        Kinds.ItemsSource = Enum.GetValues<BarcodeKind>();
        Kinds.SelectedItem = BarcodeKind.Qr;
        Corrections.ItemsSource = Enum.GetValues<QrCorrection>();
        Corrections.SelectedItem = QrCorrection.Medium;
        foreach (var (name, kind, text) in new[]
        {
            ("QR", BarcodeKind.Qr, "https://example.com/panel/-K1"), ("Data Matrix", BarcodeKind.DataMatrix, "-K1:13"), ("Code 128", BarcodeKind.Code128, "RK-2041-07"), ("Code 39", BarcodeKind.Code39, "RK-20"),
            ("EAN-13", BarcodeKind.Ean13, "123456789012"), ("EAN-8", BarcodeKind.Ean8, "1234567"), ("UPC-A", BarcodeKind.UpcA, "12345678901"),
        })
            All.Children.Add(new StackPanel
            {
                Margin = new Thickness(0, 0, 24, 16),
                Children = { new TextBlock { Text = name, Margin = new Thickness(0, 0, 0, 6) }, new UiBarcode { Kind = kind, Value = text, HorizontalAlignment = HorizontalAlignment.Left } },
            });
        // Made-up numbers.
        Parts.ItemsSource = new[]
        {
            new Part("-K1", "Contactor, 9 A", "RK-2041-07", "-K1"), new("-F2", "Circuit breaker, 6 A", "CB-0614-01", "-F2"), new("-T1", "Power supply, 24 V", "PS-2405-10", "-T1"), new("-A1", "Controller", "PC-7781-02", "-A1"),
        };
    }

    public sealed record Part(string Tag, string Name, string Number, string Label);
}
