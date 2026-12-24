using System.Collections.ObjectModel;
using System.Windows.Controls;

namespace UILibrary.Gallery.Pages;

public partial class RowsPage : UserControl
{
    public RowsPage()
    {
        InitializeComponent();
        string[] colors = ["BK", "BN", "BU"];
        var terminals = new ObservableCollection<Terminal>(Enumerable.Range(1, 14).Select(i => new Terminal(i == 6 ? "" : $"{i}", i % 7 == 0 ? "PE" : "Feed-through", $"-K{(i + 3) / 4}", $"{i % 4 * 2 + 1}", $"-M{(i + 2) / 3}", "UVW"[i % 3].ToString(),
            Enumerable.Range(1, i == 3 ? 3 : i == 5 ? 0 : 1 + i % 2).Select(n => new Wire($"W{100 + i}{(n > 1 ? $".{n}" : "")}", "1.5 mm²", i % 7 == 0 ? "GNYE" : colors[(i + n) % 3])))));
        Terminals.ItemsSource = terminals;
        Terminals.OpenDetails(terminals[2]);
    }

    private sealed class Terminal(string number, string kind, string fromDevice, string fromTerminal, string toDevice, string toTerminal, IEnumerable<Wire> wires)
    {
        public string Number { get; set; } = number;
        public string Kind { get; set; } = kind;
        public string FromDevice { get; set; } = fromDevice;
        public string FromTerminal { get; set; } = fromTerminal;
        public string ToDevice { get; set; } = toDevice;
        public string ToTerminal { get; set; } = toTerminal;
        public ObservableCollection<Wire> Wires { get; } = [.. wires];
    }

    private sealed class Wire(string number, string size, string color)
    {
        public string Number { get; set; } = number;
        public string Size { get; set; } = size;
        public string Color { get; set; } = color;
    }
}
