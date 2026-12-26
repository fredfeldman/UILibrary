using System.Collections.ObjectModel;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Windows;
using System.Windows.Controls;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Tests;

public class PropertyObjectsTests
{
    public enum Phase { L1, L2, L3 }

    public class Device : INotifyPropertyChanged
    {
        private string _maker = "A";
        [MergableProperty(false)] public string Tag { get; set; } = "";
        public string Maker { get => _maker; set { _maker = value; PropertyChanged?.Invoke(this, new(nameof(Maker))); } }
        [Unit("mm"), Range(10, 200)] public virtual double Width { get; set; } = 45;
        public bool Spare { get; set; }
        public Phase? Phase { get; set; }
        [Required] public Phase? Feed { get; set; }
        public bool? Approved { get; set; }
        public DateTime Ordered { get; set; } = new(2026, 3, 4, 15, 30, 0);
        public DateOnly? Due { get; set; }
        public event PropertyChangedEventHandler? PropertyChanged;
    }

    public sealed class Relay : Device
    {
        public int Contacts { get; set; } = 4;
        [Unit("mm"), Range(20, 500)] public override double Width { get => base.Width; set => base.Width = value > 150 ? throw new ArgumentException("Too wide for a relay") : value; }
    }

    public sealed class Faulty
    {
        public string Good { get; set; } = "x";
        public string Bad { get => throw new InvalidOperationException("Not connected"); set { } }
    }

    private static UiPropertyGrid Show(Window window, Action<UiPropertyGrid> set)
    {
        var grid = new UiPropertyGrid();
        set(grid);
        window.Content = grid;
        window.Height = 700;
        window.Show();
        Wpf.Settle();
        return grid;
    }

    private static UiPropertyItem Item(UiPropertyGrid grid, string name) => grid.Groups.SelectMany(g => g.Items).Single(i => i.Name == name);
    private static T Editor<T>(UiPropertyGrid grid, string name) where T : Control => Wpf.Descendants(grid).OfType<T>().First(c => (c.DataContext as UiPropertyItem)?.Name == name);

    [Fact]
    public void A_unit_is_shown_in_the_field() => Wpf.Run(window =>
    {
        var grid = Show(window, g => g.SelectedObject = new Device());
        Assert.Equal("mm", Editor<UiNumericField>(grid, "Width").Suffix);
        Assert.Null(Item(grid, "Maker").Unit);
        var form = new UiDataForm { Item = new Device() };
        window.Content = form;
        Wpf.Settle();
        Assert.Contains(Wpf.Descendants(form).OfType<UiNumericField>(), f => f.Suffix == "mm");
    });

    [Fact]
    public void A_choice_can_be_empty_unless_it_is_required() => Wpf.Run(window =>
    {
        var device = new Device { Phase = Phase.L2 };
        var grid = Show(window, g => g.SelectedObject = device);
        var field = Editor<UiComboField>(grid, "Phase");
        Assert.Equal(["(None)", "L1", "L2", "L3"], field.Items.Cast<object>().Select(i => i.ToString()));
        Assert.Equal("L2", field.SelectedItem.ToString());
        field.SelectedIndex = 0;
        Assert.Null(device.Phase);
        field.SelectedIndex = 3;
        Assert.Equal(Phase.L3, device.Phase);
        Assert.Equal(3, Editor<UiComboField>(grid, "Feed").Items.Count);

        var approved = Editor<UiComboField>(grid, "Approved");
        Assert.Equal(["(None)", "Yes", "No"], approved.Items.Cast<object>().Select(i => i.ToString()));
        approved.SelectedIndex = 2;
        Assert.False(device.Approved);
        approved.SelectedIndex = 0;
        Assert.Null(device.Approved);
    });

    [Fact]
    public void A_day_keeps_its_time() => Wpf.Run(window =>
    {
        var device = new Device();
        var grid = Show(window, g => g.SelectedObject = device);
        Editor<UiDateField>(grid, "Ordered").SelectedDate = new DateTime(2027, 1, 2);
        Assert.Equal(new DateTime(2027, 1, 2, 15, 30, 0), device.Ordered);
        var due = Editor<UiDateField>(grid, "Due");
        due.SelectedDate = new DateTime(2027, 5, 6);
        Assert.Equal(new DateOnly(2027, 5, 6), device.Due);
        due.SelectedDate = null;
        Assert.Null(device.Due);
    });

    [Fact]
    public void Several_objects_show_what_they_share_and_change_together() => Wpf.Run(window =>
    {
        Device[] devices = [new() { Tag = "-K1", Width = 45, Spare = true }, new Relay { Tag = "-K2", Width = 90 }, new() { Tag = "-K3", Width = 45 }];
        UiPropertyChangedEventArgs? told = null;
        var grid = Show(window, g => g.SelectedObjects = devices);
        grid.PropertyValueChanged += (_, e) => told = e;
        Assert.DoesNotContain(grid.Groups.SelectMany(g => g.Items), i => i.Name is "Tag" or "Contacts");

        var width = Item(grid, "Width");
        Assert.True(width.IsMixed);
        Assert.Equal((null, "", null, 20m, 200m), (width.Value, width.Text, width.Number, width.Minimum, width.Maximum));
        Assert.Equal("Several values", Editor<UiNumericField>(grid, "Width").Placeholder);
        Assert.Null(Editor<UiToggleSwitch>(grid, "Spare").IsChecked);
        Assert.Equal("A", Item(grid, "Maker").Text);
        Assert.Null(Item(grid, "Maker").Placeholder);

        Item(grid, "Maker").Text = "B";
        Assert.All(devices, d => Assert.Equal("B", d.Maker));
        Assert.Equal(3, told!.Changes.Count);
        width.Number = 60;
        Assert.All(devices, d => Assert.Equal(60, d.Width));
        Assert.False(width.IsMixed);
        Assert.Equal((null, 60.0), (told.OldValue, told.NewValue));
        Assert.Equal([45.0, 90.0, 45.0], told.Changes.Select(c => c.OldValue));
        Editor<UiToggleSwitch>(grid, "Spare").IsChecked = true;
        Assert.Equal(2, told.Changes.Count); // one had it already
    });

    [Fact]
    public void All_objects_change_or_none() => Wpf.Run(window =>
    {
        Device[] devices = [new() { Width = 45 }, new Relay { Width = 90 }];
        var grid = Show(window, g => g.SelectedObjects = devices);
        var told = 0;
        grid.PropertyValueChanged += (_, _) => told++;
        Item(grid, "Width").Number = 180;
        Assert.Equal([45.0, 90.0], devices.Select(d => d.Width));
        Assert.Equal(("Too wide for a relay", 0), (Item(grid, "Width").Error, told));
    });

    [Fact]
    public void The_grid_follows_the_selection_of_a_table_and_the_objects() => Wpf.Run(window =>
    {
        var devices = new ObservableCollection<Device> { new() { Maker = "A" }, new() { Maker = "B" }, new() { Maker = "C" } };
        var table = new UiTable { ItemsSource = devices, Height = 200 };
        var grid = new UiPropertyGrid { SelectedObjects = table.SelectedItems };
        window.Content = new StackPanel { Children = { table, grid } };
        window.Show();
        Wpf.Settle();
        Assert.Empty(grid.Groups);
        table.SelectedItems.Add(devices[0]);
        Wpf.Settle();
        Assert.Equal("A", Item(grid, "Maker").Text);
        table.SelectedItems.Add(devices[1]);
        Wpf.Settle();
        Assert.True(Item(grid, "Maker").IsMixed);
        var refreshed = false;
        Item(grid, "Maker").PropertyChanged += (_, _) => refreshed = true;
        devices[1].Maker = "A";
        Assert.True(refreshed);
        Assert.Equal("A", Item(grid, "Maker").Text);
        table.UnselectAll();
        Wpf.Settle();
        Assert.Empty(grid.Groups);
        // Nothing selected: the one object, if there is one.
        grid.SelectedObject = devices[2];
        Assert.Equal("C", Item(grid, "Maker").Text);
    });

    [Fact]
    public void A_getter_that_throws_is_told_in_its_row() => Wpf.Run(window =>
    {
        var grid = Show(window, g => g.SelectedObject = new Faulty());
        Assert.Equal((null, "Not connected"), (Item(grid, "Bad").Value, Item(grid, "Bad").Error));
        Assert.Equal(("x", null), (Item(grid, "Good").Text, Item(grid, "Good").Error));
    });
}
