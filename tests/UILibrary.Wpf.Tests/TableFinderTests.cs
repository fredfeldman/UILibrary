using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Tests;

public class TableFinderTests
{
    public enum Use { Power, Control }
    public class Wire
    {
        public string Number { get; set; } = "";
        public string From { get; set; } = "";
        public double Length { get; set; }
        public int Size { get; set; }
        public Use Use { get; set; }
    }
    public sealed record Choice(int Id, string Text);

    private static UiTable Show(Window window, int count = 12)
    {
        var table = new UiTable { AutoGenerateColumns = false, CanUserAddRows = false, AllowBlockEdit = true };
        table.Columns.Add(new DataGridTextColumn { Header = "Number", Binding = new Binding("Number") });
        table.Columns.Add(new DataGridTextColumn { Header = "From", Binding = new Binding("From") });
        table.Columns.Add(new UiNumberColumn { Header = "Length", Binding = new Binding("Length") { StringFormat = "{0:N1} m" } });
        table.Columns.Add(new UiComboColumn { Header = "Size", Binding = new Binding("Size"), ItemsSource = new Choice[] { new(1, "1.5 mm²"), new(2, "2.5 mm²") }, DisplayMemberPath = "Text", SelectedValuePath = "Id" });
        table.ItemsSource = new ObservableCollection<Wire>(Enumerable.Range(1, count).Select(i => new Wire { Number = "W" + i, From = i % 2 == 0 ? "-K1:A1" : "-k1:A2", Length = i, Size = i % 3 == 0 ? 2 : 1 }));
        window.Content = table;
        window.Show();
        Wpf.Settle();
        return table;
    }

    private static IEnumerable<Wire> Wires(UiTable table) => table.Items.Cast<Wire>();

    [Fact]
    public void Finds_what_the_cells_show_and_goes_round() => Wpf.Run(window =>
    {
        var table = Show(window);
        var finder = table.Finder;
        finder.Text = "w1";
        Assert.Equal(4, finder.Matches.Count); // W1, W10, W11, W12
        Assert.Equal(("1 of 4", table.Items[0]), (finder.Message, table.CurrentCell.Item));
        finder.FindPrevious();
        Assert.Equal(("4 of 4", table.Items[11]), (finder.Message, table.CurrentCell.Item));
        finder.FindNext();
        Assert.Equal("1 of 4", finder.Message);
        finder.WholeCell = true;
        Assert.Single(finder.Matches);
        finder.MatchCase = true;
        Assert.Equal("Not found", finder.Message);
        (finder.WholeCell, finder.Text) = (false, "2.5 mm");
        Assert.Equal(4, finder.Matches.Count);
        finder.Text = "12.0 m";
        Assert.Same(table.Columns[2], Assert.Single(finder.Matches).Column);
        table.Columns[2].Visibility = Visibility.Collapsed;
        finder.FindNext();
        Assert.Equal("Not found", finder.Message);
        finder.Text = "";
        Assert.Equal("", finder.Message);
    });

    [Fact]
    public void Replaces_one_after_the_other_and_all_in_one_step() => Wpf.Run(window =>
    {
        var table = Show(window);
        var finder = table.Finder;
        (finder.Text, finder.Replacement) = ("-K1:", "-K10:");
        finder.Replace();
        Assert.Equal("-K10:A2", Wires(table).First().From);
        Assert.Same(table.Items[1], table.CurrentCell.Item);
        Assert.Equal("1 of 11", finder.Message);
        var result = finder.ReplaceAll();
        Assert.Equal((TableEditKind.Replace, 11, "11 replaced"), (result.Kind, result.Changes.Count, finder.Message));
        Assert.All(Wires(table), w => Assert.StartsWith("-K10:", w.From));
        table.Undo();
        Assert.Equal(1, Wires(table).Count(w => w.From.StartsWith("-K10:")));

        // The new text has the old one in it: still every cell once.
        (finder.Text, finder.Replacement) = ("W", "WW");
        for (var i = 0; i < 12; i++) finder.Replace();
        Assert.All(Wires(table), w => Assert.StartsWith("WW", w.Number));
        Assert.DoesNotContain(Wires(table), w => w.Number.StartsWith("WWW"));
    });

    [Fact]
    public void Numbers_and_choices_are_read_back_and_what_does_not_fit_stays() => Wpf.Run(window =>
    {
        var table = Show(window);
        var finder = table.Finder;
        (finder.Text, finder.Replacement) = ("12.0", "7.5");
        finder.ReplaceAll();
        Assert.Equal(7.5, Wires(table).Last().Length);
        (finder.Text, finder.Replacement) = ("1.5 mm²", "2.5 mm²");
        finder.ReplaceAll();
        Assert.All(Wires(table), w => Assert.Equal(2, w.Size));
        (finder.Text, finder.Replacement) = ("2.5 mm²", "9 mm²");
        Assert.Equal(12, finder.ReplaceAll().Rejected.Count);
        Assert.Contains("no choice", finder.Message);
        table.CanEditCell = (row, _) => ((Wire)row).Number != "W1";
        (finder.Text, finder.Replacement) = ("W", "X");
        finder.ReplaceAll();
        Assert.Equal("11 replaced, 1 cannot be changed", finder.Message);
        table.IsReadOnly = true;
        Assert.False(finder.ReplaceAll().HasChanges);
    });

    [Fact]
    public void The_bar_opens_by_keys_and_follows_the_table() => Wpf.Run(window =>
    {
        var table = Show(window);
        var bar = (FrameworkElement)table.Template.FindName("PART_FindBar", table);
        Assert.False(bar.IsVisible);
        ApplicationCommands.Replace.Execute(null, table);
        Wpf.Settle();
        Assert.True(bar.IsVisible);
        table.Finder.Text = "W1";
        table.SearchText = "W12";
        Wpf.Settle();
        Assert.Single(table.Finder.Matches);
        UiTable.CloseFinderCommand.Execute(null, table);
        Wpf.Settle();
        Assert.False(bar.IsVisible);

        table.AllowBlockEdit = false;
        Assert.False(ApplicationCommands.Find.CanExecute(null, table));
        table.OpenFinder();
        Wpf.Settle();
        Assert.True(bar.IsVisible);
        Assert.False(((FrameworkElement)table.Template.FindName("ReplaceTools", table)).IsVisible);
    });

    [Fact]
    public void A_match_far_down_in_a_group_is_shown() => Wpf.Run(window =>
    {
        var table = Show(window, 200);
        table.GroupBy = "From";
        Wpf.Settle();
        table.Finder.Text = "W200";
        Wpf.Settle();
        Assert.True(table.Columns[0].GetCellContent(table.Finder.Current!.Row) is { IsVisible: true });
    });
}
