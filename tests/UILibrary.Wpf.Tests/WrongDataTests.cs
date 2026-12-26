using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Instruments;
using UILibrary.Wpf.Projects;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Tests;

/// <summary>Cases in which something wrong was stored or shown without a word.</summary>
public class WrongDataTests
{
    private static readonly DeviceLibrary Library = DeviceLibrary.CreateDefault();
    private static DiagramDevice Add(WiringDocument document, string id = "fuse") => document.AddDevice(Library.Find(id)!, new(200 + 100 * document.Devices.Count, 200));

    // ---- Ids of devices ----

    [Fact]
    public void A_new_device_never_gets_the_id_of_a_deleted_one()
    {
        var document = new WiringDocument();
        Assert.Equal(["d1", "d2", "d3"], new[] { Add(document), Add(document), Add(document) }.Select(d => d.Id));
        document.Delete(["d3"]);
        Assert.Equal("d4", Add(document).Id);
        document.Undo();
        Assert.Equal("d5", Add(document).Id);
        // Also after saving and loading.
        document.Delete(["d5"]);
        var json = DiagramJson.Save(document);
        document = DiagramJson.Load(json, Library);
        Assert.Equal("d6", Add(document).Id);
        // A drawing in which nothing was deleted is saved as before, and one from an earlier version still loads.
        Assert.DoesNotContain("lastDevice", DiagramJson.Save(document));
        var old = JsonNode.Parse(json)!.AsObject();
        Assert.True(old.Remove("lastDevice"));
        Assert.Equal("d3", Add(DiagramJson.Load(old.ToJsonString(), Library)).Id);
        foreach (var odd in new[] { -5, int.MaxValue })
        {
            old["lastDevice"] = odd;
            Assert.Equal("d3", Add(DiagramJson.Load(old.ToJsonString(), Library)).Id);
        }
    }

    [Fact]
    public void A_new_device_does_not_take_over_what_was_entered_for_a_deleted_one()
    {
        // As in a file from before, which does not say which ids were used.
        var project = new WiringProject(Library);
        project.Restore(DrawingConvention.Iec, WireNumbering.Sequential, WireColorProfile.Plain, [new("s1/d1", new PartInfo("Maker", "123"))], [new("s1/d2:A1", "Comment")], ["s1/d3"]);
        project.Layout.Restore(project.Layout.State with { Items = [new LayoutItem("s1/d4", 0, 0, 10, 10)] });
        var sheet = project.Attach(new ProjectSheet("s1", "Power", new WiringDocument()));
        var device = Add(sheet.Document);
        Assert.Equal(new PartInfo(), project.Index.PartOf(project.Index.ComponentOf(sheet, device.Id)!));
        Assert.Equal("d5", device.Id);
    }

    [Fact]
    public void A_new_sheet_does_not_take_over_what_belongs_to_a_removed_one()
    {
        var project = new WiringProject(Library);
        project.AddSheet("One");
        var two = project.AddSheet("Two");
        project.SetPart($"{two.Id}/{Add(two.Document).Id}", new PartInfo("Maker", "123"));
        project.RemoveSheet(two);
        var three = project.AddSheet("Three");
        Assert.NotEqual(two.Id, three.Id);
        // Also when only the entries are left, as after loading.
        var loaded = new WiringProject(Library);
        loaded.Restore(project.Convention, project.Numbering, project.Colors, project.Parts, project.IoComments, project.Details);
        Assert.Equal(["s1", "s3"], new[] { loaded.AddSheet("One").Id, loaded.AddSheet("Two").Id });
    }

    // ---- Numbers ----

    [Theory]
    [InlineData("en-US", "1,5", null)]
    [InlineData("en-US", "2,50", null)]
    [InlineData("en-US", "1,2345", null)]
    [InlineData("en-US", "12,34,567", null)]
    [InlineData("en-US", "1234,567", null)]
    [InlineData("en-US", "0,75 ", null)]
    [InlineData("en-US", "0,750", null)]
    [InlineData("de-DE", "0.750", null)]
    [InlineData("en-US", "1,234", 1234.0)]
    [InlineData("en-US", "1.5e3", 1500.0, false)]
    [InlineData("en-US", "-1,234,567.25", -1234567.25)]
    [InlineData("en-US", "($1,234.50)", -1234.5)]
    [InlineData("en-US", "1.2345", 1.2345)]
    [InlineData("en-US", "1234", 1234.0)]
    [InlineData("da-DK", "1.5", null)]
    [InlineData("da-DK", "1,5", 1.5)]
    [InlineData("da-DK", "12.345,5", 12345.5)]
    [InlineData("de-DE", "0.75", null)]
    [InlineData("de-AT", "1.5", null)]
    [InlineData("fr-FR", "1 234,5", 1234.5)]
    [InlineData("fr-FR", "1 5", null)]
    [InlineData("hi-IN", "12,34,567", 1234567.0)]
    public void A_separator_in_the_wrong_place_is_no_number(string culture, string text, double? expected, bool inField = true)
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            if (inField)
            {
                Assert.Equal(expected is not null, UiNumericField.TryParse(text, out var number));
                if (expected is { } right) Assert.Equal((decimal)right, number);
            }
            // Cells of a table read the same, of both kinds.
            foreach (var type in new[] { typeof(double), typeof(decimal) })
            {
                Assert.Equal(expected is not null, CellEditor.TryConvert(text, type, null, CultureInfo.CurrentCulture, out var value));
                if (expected is not null) Assert.Equal(expected.Value, Convert.ToDouble(value, CultureInfo.InvariantCulture));
            }
        }
        finally { CultureInfo.CurrentCulture = before; }
    }

    [Fact]
    public void A_number_field_goes_back_instead_of_storing_ten_times_as_much() => Wpf.Run(window =>
    {
        var field = new UiNumericField { Value = 2.5m };
        window.Content = field;
        Wpf.Settle();
        field.Text = "1,5"; // tests run in en-US
        field.Commit();
        Assert.Equal(2.5m, field.Value);
        Assert.Equal("2.5", field.Text);
    });

    // ---- A wire in two halves ----

    private static WiringProject TwoHalves(Func<DiagramWire, DiagramWire> one, Func<DiagramWire, DiagramWire> two)
    {
        var project = new WiringProject(Library);
        var (first, second) = (project.AddSheet("Power").Document, project.AddSheet("Control").Document);
        var (fuse, down) = (Add(first), first.AddDevice(OffPageReferences.Down, new(200, 400), "L1"));
        var (lamp, up) = (Add(second, "lamp"), second.AddDevice(OffPageReferences.Up, new(200, 50), "L1"));
        first.Connect(new(fuse.Id, "2"), new(down.Id, OffPageReferences.Terminal));
        second.Connect(new(up.Id, OffPageReferences.Terminal), new(lamp.Id, "X1"));
        first.UpdateWires(one);
        second.UpdateWires(two);
        return project;
    }

    private static List<ProjectIssue> Halves(WiringProject project) => [.. ProjectChecks.Run(project).Where(i => i.Message.Contains("reference L1"))];

    [Fact]
    public void Halves_of_a_wire_that_differ_are_reported_and_both_listed()
    {
        var project = TwoHalves(w => w with { Size = WireSize.Parse("1.5 mm²"), ColorOverride = "BU", Circuit = CircuitType.DcControl },
            w => w with { Size = WireSize.Parse("2.5 mm²"), ColorOverride = "RD", Circuit = CircuitType.DcControl });
        var row = Assert.Single(ProjectLists.Wires(project.Index));
        Assert.Equal(("1.5 mm² / 2.5 mm²", "BU / RD"), (row.Size, row.Color));
        var issue = Assert.Single(Halves(project));
        Assert.Equal(IssueSeverity.Warning, issue.Severity);
        Assert.Contains("size 1.5 mm² on sheet 1 and 2.5 mm² on sheet 2", issue.Message);
        Assert.Contains("color BU on sheet 1 and RD on sheet 2", issue.Message);
        Assert.Equal(project.Sheets[1].Id, issue.SheetId);
    }

    [Fact]
    public void What_only_one_half_says_goes_for_the_wire()
    {
        var project = TwoHalves(w => w with { Size = WireSize.Parse("1.5 mm²"), ColorOverride = "BU", Circuit = CircuitType.DcControl, Voltage = 24 },
            w => w with { Size = null, ColorOverride = null, Circuit = CircuitType.Unspecified, Voltage = null });
        var row = Assert.Single(ProjectLists.Wires(project.Index));
        Assert.Equal(("1.5 mm²", "BU", 24.0), (row.Size, row.Color, row.Voltage));
        Assert.Equal(CircuitTypes.All.First(c => c.Type == CircuitType.DcControl).Name, row.Circuit);
        Assert.Empty(Halves(project));
        Assert.Empty(Halves(TwoHalves(w => w, w => w)));
    }

    // ---- Column filters ----

    public sealed record Part(string Kind, string Maker);

    [Fact]
    public void Applying_a_filter_keeps_what_another_one_hides() => Wpf.Run(window =>
    {
        var table = new UiTable
        {
            AutoGenerateColumns = false, CanUserAddRows = false, Width = 500, Height = 300,
            ItemsSource = new ObservableCollection<Part> { new("Relay", "A"), new("Fuse", "B"), new("Lamp", "A"), new("Lamp", "B") },
            Columns = { new DataGridTextColumn { Header = "Kind", Binding = new System.Windows.Data.Binding("Kind") }, new DataGridTextColumn { Header = "Maker", Binding = new System.Windows.Data.Binding("Maker") } },
        };
        window.Content = table;
        Wpf.Settle();
        var (kind, maker) = (table.Columns[0], table.Columns[1]);
        var panel = (UiTableFilterPanel)((Popup)table.Template.FindName("PART_FilterPopup", table)).Child;
        void Open()
        {
            UiTable.OpenFilterCommand.Execute(Wpf.Descendants(table).OfType<DataGridColumnHeader>().First(h => h.Column == kind), table);
            Wpf.Settle();
        }
        string Shown() => string.Join(",", table.Items.Cast<Part>().Select(p => p.Kind));

        table.SetColumnFilter(kind, ["Relay", "Fuse"]);
        table.SetColumnFilter(maker, ["A"]); // hides the fuse
        Open();
        panel.Apply(); // nothing changed
        Assert.Equal("Relay", Shown());
        table.SetColumnFilter(maker, null);
        Assert.Equal("Relay,Fuse", Shown());

        // All that is listed, but the lamp stays out while it is not.
        table.SetColumnFilter(maker, ["A"]);
        Open();
        panel.AllSelected = true;
        panel.Apply();
        table.SetColumnFilter(maker, null);
        Assert.Equal("Relay,Fuse,Lamp,Lamp", Shown());
        Assert.False(table.IsFiltered);

        // A search is a new choice.
        table.SetColumnFilter(kind, ["Relay", "Fuse"]);
        table.SetColumnFilter(maker, ["A"]);
        Open();
        panel.SearchText = "rel";
        panel.Apply();
        table.SetColumnFilter(maker, null);
        Assert.Equal("Relay", Shown());

        // A value that is no longer in the table does not keep the filter on.
        table.SetColumnFilter(kind, ["Relay", "Fuse", "Lamp", "Gone"]);
        Open();
        panel.Apply();
        Assert.False(table.IsFiltered);
    });

    // ---- The scope ----

    [Fact]
    public void A_quiet_input_with_noise_does_not_stop_the_scope() => Wpf.Run(window =>
    {
        var random = new Random(1);
        var channel = new ScopeChannel("A", 100_000);
        var scope = new UiScope { Channels = { channel }, TimePerDivision = 0.001, TriggerMode = TriggerMode.Normal, Width = 600, Height = 400 };
        window.Content = scope;
        channel.Add([.. Enumerable.Range(0, 200_000).Select(_ => (float)(0.1 * (random.NextDouble() - 0.5)))]);
        var clock = Stopwatch.StartNew();
        Wpf.Settle();
        Assert.Equal(ScopeState.Waiting, scope.State);
        Assert.True(clock.Elapsed.TotalSeconds < 2, $"It took {clock.Elapsed.TotalSeconds:0.0} s.");
    });

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void The_scope_finds_the_same_trigger_as_a_plain_search(int seed) => Wpf.Run(window =>
    {
        // A slow wave with noise: many crossings, few of which count.
        var random = new Random(seed);
        var samples = Enumerable.Range(0, 6000).Select(i => (float)(0.3 * Math.Sin(i / 150.0 * seed) + 0.12 * (random.NextDouble() - 0.5))).ToArray();
        var channel = new ScopeChannel("A", 10_000);
        var scope = new UiScope { Channels = { channel }, TimePerDivision = 0.001, TriggerMode = TriggerMode.Normal, Width = 600, Height = 400 };
        window.Content = scope;
        channel.Add(samples);
        Wpf.Settle();
        double? expected = null;
        for (var i = 6000 - 1 - (int)(10 * scope.TimePerDivision * (1 - scope.TriggerPlace) * 10_000); i > 0 && expected is null; i--)
        {
            if (!(samples[i] >= 0 && samples[i - 1] < 0)) continue;
            var back = i - 1;
            while (back > 0 && samples[back] is >= -0.1f and <= 0.1f) back--;
            if (samples[back] < -0.1) expected = (i - 1 + samples[i - 1] / (double)(samples[i - 1] - samples[i])) / 10_000;
        }
        Assert.NotNull(expected);
        Assert.Equal(expected.Value, scope.TriggerTime, 4);
    });
}
