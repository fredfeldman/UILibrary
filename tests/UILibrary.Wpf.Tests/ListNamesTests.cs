using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Data;
using UILibrary.Pdf;
using UILibrary.Wpf.CodeEditing;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Instruments;
using UILibrary.Wpf.Table;
using UILibrary.Wpf.Theming;

namespace UILibrary.Wpf.Tests;

/// <summary>Screen readers get the text that a list shows, read here as they do: through the automation peers of the entries.</summary>
public class ListNamesTests
{
    private static List<string> Names<T>(ItemsControl list) where T : ItemAutomationPeer
    {
        var peers = new List<T>();
        void Collect(AutomationPeer parent)
        {
            foreach (var child in parent.GetChildren() ?? [])
                if (child is T item) peers.Add(item);
                else if (child is GroupItemAutomationPeer) Collect(child);
        }
        var owner = UIElementAutomationPeer.CreatePeerForElement(list);
        owner.ResetChildrenCache();
        Collect(owner);
        return [.. peers.Select(p => p.GetName())];
    }

    /// <summary>Entries of a drop-down that was never open, and so has no containers for them.</summary>
    private static List<string> NamesWhenClosed(ComboBox field)
    {
        Assert.Null(field.ItemContainerGenerator.ContainerFromIndex(0));
        var owner = (SelectorAutomationPeer)UIElementAutomationPeer.CreatePeerForElement(field);
        return [.. field.Items.Cast<object>().Select(item => new ListBoxItemAutomationPeer(item, owner).GetName())];
    }

    private static List<string> NamesWhenOpen(ComboBox field)
    {
        field.IsDropDownOpen = true;
        Wpf.Settle();
        Assert.NotNull(field.ItemContainerGenerator.ContainerFromIndex(0));
        var names = Names<ListBoxItemAutomationPeer>(field);
        field.IsDropDownOpen = false;
        return names;
    }

    private static T Show<T>(Window window, T element) where T : FrameworkElement
    {
        window.Content = element;
        Wpf.Settle();
        return element;
    }

    // ---- Lists of the library ----

    [Fact]
    public void Drop_downs_of_the_inspector() => Wpf.Run(window =>
    {
        var diagram = Show(window, new UiWiringDiagram());
        diagram.Document.Sheet = new DiagramSheet(PaperSizes.All[0]);
        diagram.SheetEditor.HasLegend = true;
        Wpf.Settle();
        var fields = Wpf.Descendants(diagram).OfType<UiComboField>().Where(f => f.Label is not null).ToLookup(f => f.Label!);
        List<string> Of(string label) => NamesWhenClosed(fields[label].First());

        Assert.Equal(CircuitTypes.All.Select(c => c.Name), Of("Circuit"));
        Assert.Equal(PipeServices.All.Select(s => s.Name), Of("Service"));
        foreach (var label in new[] { "Color", "Pipe color" })
        {
            Assert.Equal(["From profile", "BK Black", "BN Brown"], Of(label).Take(3));
            Assert.Equal(WireColors.All.Count + 1, Of(label).Count);
        }
        Assert.Equal(["No sheet", .. diagram.PaperSizes.Select(s => s.ToString()), "Custom"], Of("Paper"));
        Assert.Equal(["Landscape", "Portrait"], Of("Orientation"));
        Assert.Equal(["Millimeters", "Inches"], Of("Unit"));
        Assert.Equal(["Text over logo", "Text below logo"], Of("Text and logo"));
        Assert.Equal(["Bottom right", "Bottom left", "Top right", "Top left"], Of("Corner"));

        // Open, it has only the entries in view.
        var (closed, open) = (Of("Paper"), NamesWhenOpen(fields["Paper"].First()));
        Assert.InRange(open.Count, 5, closed.Count);
        Assert.Equal(closed.Take(open.Count), open);
    });

    [Fact]
    public void Devices_of_the_diagram() => Wpf.Run(window =>
    {
        var diagram = Show(window, new UiWiringDiagram());
        var list = Wpf.Descendants(diagram).OfType<ListBox>().Single(l => l.Name == "PART_Devices");
        var names = Names<ListBoxItemAutomationPeer>(list);
        Assert.NotEmpty(names);
        Assert.Subset(diagram.Library!.Definitions.Select(d => d.Name).ToHashSet(), names.ToHashSet());
    });

    [Fact]
    public void Values_of_a_column_filter() => Wpf.Run(window =>
    {
        var panel = Show(window, new UiTableFilterPanel());
        panel.Load([new FilterValue("", 2, true), new FilterValue("Paris", 1, true)], FilterValueKind.Text, null, System.Globalization.CultureInfo.InvariantCulture);
        Wpf.Settle();
        Assert.Equal(["(Blank)", "Paris"], Names<ListBoxItemAutomationPeer>(Wpf.Descendants(panel).OfType<ListBox>().Single()));
    });

    [Fact]
    public void Contents_of_a_pdf() => Wpf.Run(window =>
    {
        var tree = Show(window, new TreeView { ItemsSource = new[] { new PdfBookmark("Chapter 1", new PdfTarget(1, 0), []) } });
        Assert.Equal(["Chapter 1"], Names<TreeViewDataItemAutomationPeer>(tree));
    });

    private sealed class Device
    {
        [Category("Supply"), DisplayName("Rated voltage")] public int Voltage { get; set; } = 230;
    }

    [Fact]
    public void Other_objects_of_the_library_that_a_list_shows() => Wpf.Run(window =>
    {
        var alarm = new AlarmItem("High pressure");
        var grid = new UiPropertyGrid { SelectedObject = new Device() };
        var group = grid.Groups.Single();
        object[] items =
        [
            ThemeManager.Get(ThemeManager.Paper), alarm, new BarItem("Pump 1", 3), group, group.Items.Single(),
            new Notification { Text = "Saved" }, new Notification { Title = "Export", Text = "Done" },
            new DiagramIssue(IssueSeverity.Info, "No earth.", []), new DiagramIssue(IssueSeverity.Info, "No earth.", []) { Reference = new("House rules", null, "7") },
            new CodeMark(1, 1, 0, "No end"), new IoChannelGroup(IoKind.DigitalInput, []),
        ];
        string[] names = ["Paper", "High pressure, alarm, Normal", "Pump 1", "Supply", "Rated voltage", "Saved", "Export: Done", "No earth.", "No earth. House rules, 7", "No end", "Digital inputs"];
        Assert.Equal(names, Names<ListBoxItemAutomationPeer>(Show(window, new ListBox { ItemsSource = items })));
    });

    // ---- Lists of an app ----

    private sealed record Choice(int Id, string? Name);

    [Fact]
    public void A_combo_field_with_DisplayMemberPath_names_its_entries_by_it() => Wpf.Run(window =>
    {
        var field = Show(window, new UiComboField { ItemsSource = new[] { new Choice(1, "One"), new Choice(2, "Two") }, DisplayMemberPath = "Name", HorizontalAlignment = HorizontalAlignment.Left });
        Assert.Equal(["One", "Two"], NamesWhenClosed(field));
        Assert.Equal(["One", "Two"], NamesWhenOpen(field));

        field = Show(window, new UiComboField { ItemsSource = new[] { new Choice(1, "One") }, DisplayMemberPath = "Id", ItemStringFormat = "No. {0}" });
        Assert.Equal(["No. 1"], NamesWhenOpen(field));
    });

    [Fact]
    public void A_name_from_the_app_stays() => Wpf.Run(window =>
    {
        var style = new Style(typeof(ComboBoxItem), (Style)window.FindResource(typeof(ComboBoxItem)));
        style.Setters.Add(new Setter(AutomationProperties.NameProperty, new Binding("Id") { StringFormat = "Choice {0}" }));
        var field = Show(window, new UiComboField { ItemsSource = new[] { new Choice(1, "One") }, DisplayMemberPath = "Name", ItemContainerStyle = style });
        Assert.Equal(["Choice 1"], NamesWhenClosed(field));
        Assert.Equal(["Choice 1"], NamesWhenOpen(field));
    });

    [Fact]
    public void Document_tabs_with_DisplayMemberPath() => Wpf.Run(window =>
    {
        var tabs = Show(window, new UiDocumentTabs { ItemsSource = new[] { new Choice(1, "First_doc"), new Choice(2, "Second") }, DisplayMemberPath = "Name" });
        Assert.Equal(["First_doc", "Second"], Names<TabItemAutomationPeer>(tabs));
    });

    // ---- Rows of a table ----

    private sealed class Part(string name) : INotifyPropertyChanged
    {
        public static int Reads;
        private string _name = name;
        public Part() : this("") { }
        public string Name
        {
            get { Reads++; return _name; }
            set { _name = value; PropertyChanged?.Invoke(this, new(nameof(Name))); }
        }
        public decimal Price { get; set; } = 1.5m;
        public bool IsStocked { get; set; }
        public string? Note { get; set; }
        public double[] Use { get; } = [1, 2, 3];
        public event PropertyChangedEventHandler? PropertyChanged;
    }

    private static UiTable Table(Window window, IEnumerable<Part> parts, Style? rowStyle = null)
    {
        var table = new UiTable
        {
            AutoGenerateColumns = false, CanUserAddRows = false, ItemsSource = new ObservableCollection<Part>(parts),
            Columns =
            {
                new DataGridTextColumn { Header = "Name", Binding = new Binding("Name") },
                new UiNumberColumn { Header = "Price", Binding = new Binding("Price") { StringFormat = "C2" } },
                new UiToggleColumn { Header = "Stocked", Binding = new Binding("IsStocked") },
                new DataGridTextColumn { Header = "Note", Binding = new Binding("Note") },
            },
        };
        if (rowStyle is not null) table.RowStyle = rowStyle;
        return Show(window, table);
    }

    private static List<string> Rows(UiTable table) => Names<DataGridItemAutomationPeer>(table);

    [Fact]
    public void A_row_is_named_by_the_cells_that_it_shows() => Wpf.Run(window =>
    {
        var table = Table(window, [new("Pump") { IsStocked = true }, new("Fan") { Note = "Old" }]);
        Assert.Equal(["Pump, $1.50, Stocked", "Fan, $1.50, Old"], Rows(table));

        table.Columns[1].Visibility = Visibility.Collapsed;
        table.Columns[3].DisplayIndex = 0;
        Wpf.Settle();
        Assert.Equal(["Pump, Stocked", "Old, Fan"], Rows(table));
    });

    [Fact]
    public void The_name_of_a_row_follows_its_values() => Wpf.Run(window =>
    {
        Part pump = new("Pump"), fan = new("Fan");
        var table = Table(window, [pump, fan]);
        Assert.Equal(["Pump, $1.50", "Fan, $1.50"], Rows(table));
        pump.Name = "Valve";
        Wpf.Settle();
        Assert.Equal("Valve, $1.50", Rows(table)[0]);
        // Without a notification: by an edit, and in code.
        table.SetCell(fan, table.Columns[1], 2m);
        Assert.Equal("Fan, $2.00", Rows(table)[1]);
        fan.Note = "New";
        table.RefreshSummaries();
        Assert.Equal("Fan, $2.00, New", Rows(table)[1]);

        table.CanUserAddRows = true;
        Wpf.Settle();
        Assert.Equal("New row", Rows(table)[^1]);
    });

    [Fact]
    public void An_app_can_name_the_rows_itself() => Wpf.Run(window =>
    {
        var style = new Style(typeof(DataGridRow), (Style)window.FindResource(typeof(DataGridRow)));
        style.Setters.Add(new Setter(AutomationProperties.NameProperty, new Binding("Name") { StringFormat = "Part {0}" }));
        var pump = new Part("Pump");
        var table = Table(window, [pump], style);
        Assert.Equal(["Part Pump"], Rows(table));
        pump.Name = "Valve";
        Wpf.Settle();
        Assert.Equal(["Part Valve"], Rows(table));

        table = Table(window, [new("Fan")]);
        Assert.Equal(["Fan, $1.50"], Rows(table));
        AutomationProperties.SetName((DataGridRow)table.ItemContainerGenerator.ContainerFromIndex(0), "Mine");
        table.RefreshSummaries();
        Assert.Equal(["Mine"], Rows(table));
    });

    private static List<string> Cells(UiTable table, int row)
    {
        var owner = UIElementAutomationPeer.CreatePeerForElement(table);
        owner.ResetChildrenCache();
        var item = owner.GetChildren().OfType<DataGridItemAutomationPeer>().ElementAt(row);
        item.ResetChildrenCache();
        return [.. item.GetChildren().OfType<DataGridCellItemAutomationPeer>().Select(c => c.GetName())];
    }

    [Fact]
    public void Cells_without_text_have_a_name_too() => Wpf.Run(window =>
    {
        var pump = new Part("Pump") { IsStocked = true };
        var table = Table(window, [pump, new("Fan") { Note = "Old" }]);
        table.Columns.Add(new UiSparklineColumn { Header = "Use", Binding = new Binding("Use") });
        table.Columns.Add(new UiButtonColumn { Header = "", Content = "Open" });
        table.Columns.Add(new DataGridCheckBoxColumn { Header = "In use", Binding = new Binding("IsStocked") { Mode = BindingMode.OneWay } });
        var template = new FrameworkElementFactory(typeof(TextBlock));
        template.SetBinding(TextBlock.TextProperty, new Binding("Name") { StringFormat = "My {0}" });
        table.Columns.Add(new DataGridTemplateColumn { CellTemplate = new DataTemplate { VisualTree = template } });
        table.Columns.Add(new DataGridTemplateColumn { CellTemplate = new DataTemplate { VisualTree = new FrameworkElementFactory(typeof(Border)) } });
        Wpf.Settle();
        _ = Rows(table);
        Wpf.Settle();
        var line = Wpf.Descendants(table).OfType<UiSparkline>().First();
        Assert.Contains("3", line.Description);
        Assert.Equal(["Pump", "$1.50", "Stocked: Yes", "Note: blank", line.Description, "Open", "In use: Yes", "My Pump", "Column 9"], Cells(table, 0));
        Assert.Equal(["Fan", "$1.50", "Stocked: No", "Old"], Cells(table, 1).Take(4));

        table.SetCell(pump, table.Columns[2], false);
        table.SetCell(pump, table.Columns[3], "Used");
        Wpf.Settle();
        Assert.Equal(["Stocked: No", "Used"], Cells(table, 0).Skip(2).Take(2));

        // Also while a cell has an editor, and after it.
        table.CurrentCell = new DataGridCellInfo(pump, table.Columns[0]);
        Assert.True(table.BeginEdit());
        Wpf.Settle();
        Assert.Equal("Pump", Cells(table, 0)[0]);
        table.CancelEdit(DataGridEditingUnit.Row);
        pump.Name = "Valve";
        Wpf.Settle();
        Assert.Equal("Valve", Cells(table, 0)[0]);
    });

    [Fact]
    public void Cells_of_rows_that_scroll_into_view_have_names_and_an_app_can_set_them() => Wpf.Run(window =>
    {
        var table = Table(window, Enumerable.Range(1, 1000).Select(i => new Part("Part " + i) { IsStocked = i > 500 }));
        Assert.Equal("Stocked: No", Cells(table, 0)[2]);
        table.ScrollIntoView(table.Items[900]);
        Wpf.Settle();
        Assert.All(Enumerable.Range(0, Rows(table).Count), i => Assert.Equal(["Stocked: Yes", "Note: blank"], Cells(table, i).Skip(2)));

        var style = new Style(typeof(DataGridCell), (Style)window.FindResource(typeof(DataGridCell)));
        style.Setters.Add(new Setter(AutomationProperties.NameProperty, "Mine"));
        table = Table(window, [new("Fan")]);
        table.Columns[2].CellStyle = style;
        Wpf.Settle();
        Assert.Equal(["Fan", "$1.50", "Mine", "Note: blank"], Cells(table, 0));
    });

    [Fact]
    public void Only_rows_in_view_are_read_and_only_when_a_program_asks() => Wpf.Run(window =>
    {
        var table = Table(window, Enumerable.Range(1, 5000).Select(i => new Part("Part " + i)));
        Part.Reads = 0;
        table.RefreshSummaries();
        // Another program on this computer may have asked already.
        if (UIElementAutomationPeer.FromElement(table) is null) Assert.Equal(0, Part.Reads);
        Assert.Equal("Part 1, $1.50", Rows(table)[0]);
        Assert.InRange(Part.Reads, 1, 500);

        // Containers are used again for other rows.
        table.ScrollIntoView(table.Items[4000]);
        Wpf.Settle();
        Assert.Contains("Part 4001, $1.50", Rows(table));
        Assert.InRange(Part.Reads, 1, 2000);
        // A row out of view, which a program can still ask for.
        Assert.Null(table.ItemContainerGenerator.ContainerFromIndex(0));
        Assert.Equal("Part 1, $1.50", new DataGridItemAutomationPeer(table.Items[0], (DataGridAutomationPeer)UIElementAutomationPeer.CreatePeerForElement(table)).GetName());
    });

    // ---- Values that are missing, wrong, or change on their own ----

    [Fact]
    public void A_choice_without_a_text_is_blank() => Wpf.Run(window =>
    {
        var field = Show(window, new UiComboField { ItemsSource = new[] { new Choice(1, null), new Choice(2, ""), new Choice(3, "Three") }, DisplayMemberPath = "Name" });
        Assert.Equal(["blank", "blank", "Three"], NamesWhenOpen(field));
        field = Show(window, new UiComboField { ItemsSource = new[] { new Choice(1, null) }, DisplayMemberPath = "Id", ItemStringFormat = "0.00" });
        Assert.Equal(["1.00"], NamesWhenOpen(field));
        var tabs = Show(window, new UiDocumentTabs { ItemsSource = new[] { new Choice(1, null), new Choice(2, "Second") }, DisplayMemberPath = "Name" });
        Assert.Equal(["blank", "Second"], Names<TabItemAutomationPeer>(tabs));
    });

    private sealed class Machine : INotifyPropertyChanged
    {
        private string _name = "Pump";
        public string Name { get => _name; set { _name = value; PropertyChanged?.Invoke(this, new(nameof(Name))); } }
        public int Kind { get; set; } = 2;
        public decimal Price { get; set; } = 1.5m;
        public string? Note { get; set; }
        public bool IsOn { get; set; }
        public ObservableCollection<double> Use { get; } = [1, 2, 3];
        public string[] Parts { get; } = ["a"];
        public bool IsBroken { get; set; }
        public string Fragile => IsBroken ? throw new InvalidOperationException("Broken") : "Fine";
        public event PropertyChangedEventHandler? PropertyChanged;
    }

    private static UiTable Machines(Window window, Machine machine, params DataGridColumn[] columns)
    {
        var table = new UiTable { AutoGenerateColumns = false, CanUserAddRows = false, ItemsSource = new[] { machine } };
        foreach (var column in columns) table.Columns.Add(column);
        Show(window, table);
        _ = Rows(table);
        Wpf.Settle();
        return table;
    }

    private static DataGridTextColumn TextColumn(string path) => new() { Header = path, Binding = new Binding(path) { Mode = BindingMode.OneWay } };

    private static DataGridTemplateColumn TemplateColumn(string sortPath = "")
    {
        var text = new FrameworkElementFactory(typeof(TextBlock));
        text.SetBinding(TextBlock.TextProperty, new Binding("Name") { StringFormat = "My {0}" });
        return new() { Header = "Template", SortMemberPath = sortPath, CellTemplate = new DataTemplate { VisualTree = text } };
    }

    [Fact]
    public void A_property_or_format_that_fails_leaves_its_value_out() => Wpf.Run(window =>
    {
        var machine = new Machine();
        var table = Machines(window, machine, TextColumn("Name"), TextColumn("Fragile"));
        Assert.Equal(["Pump, Fine"], Rows(table));
        machine.IsBroken = true;
        table.RefreshSummaries();
        Assert.Equal(["Pump"], Rows(table));
        machine.Name = "Fan";
        table.Columns[0].DisplayIndex = 1;
        Wpf.Settle();
        Assert.Equal(["Fan"], Rows(table));
    });

    [Fact]
    public void A_row_has_the_texts_of_its_templates() => Wpf.Run(window =>
    {
        var machine = new Machine();
        var table = Machines(window, machine, TemplateColumn(), TemplateColumn(sortPath: "Kind"));
        Assert.Equal(["My Pump, My Pump"], Rows(table));
        machine.Name = "Fan";
        Wpf.Settle();
        Assert.Equal(["My Fan, My Fan"], Rows(table));
        Assert.Equal(["My Fan", "My Fan"], Cells(table, 0));
    });

    [Fact]
    public void A_choice_with_its_list_from_a_style_is_named_by_its_text() => Wpf.Run(window =>
    {
        var style = new Style(typeof(ComboBox));
        style.Setters.Add(new Setter(ItemsControl.ItemsSourceProperty, new[] { new Choice(1, "Fan"), new Choice(2, "Motor") }));
        DataGridComboBoxColumn Kind() => new() { Header = "Kind", SelectedValueBinding = new Binding("Kind"), SelectedValuePath = "Id", DisplayMemberPath = "Name", ElementStyle = style };
        var table = Machines(window, new Machine(), TextColumn("Name"), Kind());
        Assert.Equal(["Pump, Motor"], Rows(table));
        Assert.Equal(["Pump", "Motor"], Cells(table, 0));
        table = Machines(window, new Machine { Kind = 9 }, TextColumn("Name"), Kind());
        Assert.Equal(["Pump"], Rows(table));
        Assert.Equal(["Pump", "Kind: blank"], Cells(table, 0));
    });

    [Fact]
    public void A_row_has_the_format_of_its_cells() => Wpf.Run(window =>
    {
        var german = new Binding("Price") { StringFormat = "N2", ConverterCulture = new System.Globalization.CultureInfo("de-DE") };
        var table = Machines(window, new Machine(), new DataGridTextColumn { Header = "Price", Binding = german });
        Assert.Equal(["1,50"], Rows(table));
        Assert.Equal(["1,50"], Cells(table, 0));
    });

    [Fact]
    public void A_row_with_nothing_in_it_says_so() => Wpf.Run(window =>
    {
        var table = Machines(window, new Machine(), TextColumn("Note"), new UiToggleColumn { Header = "On", Binding = new Binding("IsOn") }, new UiDetailsColumn());
        Assert.Equal(["Note: blank, On: No"], Rows(table));
    });

    [Fact]
    public void Names_follow_cells_that_change_while_their_row_does_not() => Wpf.Run(window =>
    {
        var machine = new Machine();
        var kinds = new UiComboColumn { Header = "Kind", Binding = new Binding("Kind"), SelectedValuePath = "Id", DisplayMemberPath = "Name", ItemsSource = new[] { new Choice(2, "Motor") } };
        var table = Machines(window, machine, new UiDetailsColumn { ItemsPath = "Parts" }, new UiSparklineColumn { Header = "Use", Binding = new Binding("Use") }, kinds);
        Assert.Equal(["Open details", "Latest 3, lowest 1, highest 3", "Motor"], Cells(table, 0));
        Assert.Equal(["Motor"], Rows(table));

        machine.Use.Add(99);
        Wpf.Settle();
        Assert.Equal("Latest 99, lowest 1, highest 99", Cells(table, 0)[1]);
        table.SetDetailsOpen(machine, true);
        Wpf.Settle();
        Assert.Equal("Close details", Cells(table, 0)[0]);
        table.SetDetailsOpen(machine, false);
        Wpf.Settle();
        Assert.Equal("Open details", Cells(table, 0)[0]);
        kinds.ItemsSource = new[] { new Choice(2, "Drive") };
        Wpf.Settle();
        Assert.Equal(["Drive"], Rows(table));
        Assert.Equal("Drive", Cells(table, 0)[2]);
    });
}
