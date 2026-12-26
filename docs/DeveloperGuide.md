# Developer guide

[All documentation](README.md)

How to build an app with UILibrary, from an empty project to one you can give to others. It goes through the parts in the order you need them, and links to the guide of each part for
the details. The pictures are from the gallery, the demo app that comes with the source code:

```powershell
dotnet run --project samples/UILibrary.Gallery
```

To change the library itself, read [Work on the library](contributing.md).

| Part | About |
|---|---|
| [What is in the library](#what-is-in-the-library) | The packages, and how they fit together |
| [Set up a project](#set-up-a-project) | Packages or source code, and the theme |
| [A first app](#a-first-app) | A small, complete app: a drawing, a form, a wire list, saving |
| [Forms](#forms), [tables](#tables) | Enter and show data |
| [Windows](#windows) | Ribbon, docking, tabs, messages |
| [Drawings](#drawings) | Wiring and piping diagrams, and projects of several sheets |
| [Live values](#live-values) | Gauges, charts and alarms, over Modbus and BACnet |
| [Print and export](#print-and-export) | Paper, PDF, Excel, Word |
| [Themes and your own controls](#themes-and-your-own-controls) | Colors that follow the theme |
| [Test your app](#test-your-app) | Find what the compiler does not |
| [Give the app to others](#give-the-app-to-others) | License, notices, limits |

## What is in the library

| Package | Has | Needs |
|---|---|---|
| `UILibrary.Wpf` | All controls and themes | `UILibrary.Data`, which comes along |
| `UILibrary.Data` | Live values over Modbus and BACnet/IP. No WPF, so a service can use it too | `System.IO.Ports` |
| `UILibrary.Pdf` | The PDF viewer | `UILibrary.Wpf`, and PDFium, about 7 MB for each kind of processor |

```
your windows (XAML) ── controls ── styles ── Ui.* keys ── theme palette
                          │
                          ├── your view models, by binding
                          ├── WiringDocument, WiringProject: drawings, also without a window
                          └── PointSource: live values, also without a window
```

- **The controls are ordinary WPF controls.** `UiTextField` is a `TextBox`, `UiTable` a `DataGrid`, `UiDocumentTabs` a `TabControl`. Binding, commands and MVVM work as you know them, with
  any framework.
- **Plain WPF controls get the look of the theme too.** You can add the library to an existing app and replace controls one at a time.
- **Documents and values do not need a window.** You can make a drawing, check it or read a controller in a service or a test.

## Set up a project

You need Windows, the .NET 10 SDK, and a project with `net10.0-windows` and `<UseWPF>true</UseWPF>`:

```powershell
dotnet new wpf -n PanelBook -f net10.0
```

Add the library as a package, or reference its source code. [Getting started](getting-started.md#add-it-to-an-app) shows both. With the packages of a release in a folder that NuGet knows:

```powershell
dotnet add PanelBook package UILibrary.Wpf
```

Then choose a theme in `App.xaml`. Without it the controls have no look.

```xml
<Application x:Class="PanelBook.App"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:ui="urn:uilibrary:wpf"
             StartupUri="MainWindow.xaml">
  <Application.Resources>
    <ResourceDictionary>
      <ResourceDictionary.MergedDictionaries>
        <ui:ThemeResources Theme="ModernDark" />
        <!-- Your own dictionaries come after it, so that your styles win. -->
      </ResourceDictionary.MergedDictionaries>
    </ResourceDictionary>
  </Application.Resources>
</Application>
```

Everything in XAML is in the one namespace `urn:uilibrary:wpf`, except the PDF viewer, which is in `urn:uilibrary:pdf`. In code, each area has a namespace of its own:
[the list](getting-started.md#namespaces).

## A first app

PanelBook draws a panel, keeps its details in a form, lists its wires, and saves the drawing. These three files are all of it, next to the `App.xaml` above.

`PanelDetails.cs` is an ordinary view model. The library asks for no base class.

```csharp
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace PanelBook;

public sealed class PanelDetails : INotifyPropertyChanged, IDataErrorInfo
{
    private string _name = "Pump panel";
    private decimal? _voltage = 400;

    public string Name { get => _name; set => Set(ref _name, value); }
    public decimal? Voltage { get => _voltage; set => Set(ref _voltage, value); }

    public string Error => "";
    public string this[string property] => property switch
    {
        nameof(Name) when string.IsNullOrWhiteSpace(Name) => "Enter a name",
        nameof(Voltage) when Voltage is null => "Enter the supply voltage",
        _ => "",
    };

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Set<T>(ref T field, T value, [CallerMemberName] string property = "")
    {
        field = value;
        PropertyChanged?.Invoke(this, new(property));
    }
}
```

`MainWindow.xaml` has a ribbon at the top, the drawing in the center with two panes around it, and a place for messages over everything:

```xml
<ui:UiWindow x:Class="PanelBook.MainWindow"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:ui="urn:uilibrary:wpf"
             Title="Panel book" Width="1300" Height="800" MinWidth="700">
  <Grid>
    <DockPanel>
      <ui:UiRibbon DockPanel.Dock="Top">
        <ui:UiRibbonTab Header="Home">
          <ui:UiRibbonGroup Header="Drawing" ui:UiIcon.Glyph="{x:Static ui:Glyphs.Save}">
            <Button x:Name="SaveButton" Content="Save" ui:UiRibbon.Size="Large" ui:UiIcon.Glyph="{x:Static ui:Glyphs.Save}" />
          </ui:UiRibbonGroup>
          <ui:UiRibbonGroup Header="View" ui:UiIcon.Glyph="{x:Static ui:Glyphs.Columns}">
            <CheckBox Content="Details" IsChecked="{Binding IsOpen, ElementName=DetailsPane}" />
            <CheckBox Content="Wires" IsChecked="{Binding IsOpen, ElementName=WiresPane}" />
          </ui:UiRibbonGroup>
        </ui:UiRibbonTab>
      </ui:UiRibbon>
      <ui:UiDockHost x:Name="Panes">
        <ui:UiDockHost.Panes>
          <ui:UiDockPane x:Name="DetailsPane" PaneId="details" Title="Details" DefaultSide="Right" DefaultSize="260">
            <StackPanel>
              <ui:UiTextField Label="Name" IsRequired="True" Margin="0,0,0,16"
                              Text="{Binding Name, UpdateSourceTrigger=PropertyChanged, ValidatesOnDataErrors=True}" />
              <ui:UiNumericField Label="Supply voltage" Suffix="V" Minimum="0" Maximum="1000" Value="{Binding Voltage, ValidatesOnDataErrors=True}" />
            </StackPanel>
          </ui:UiDockPane>
          <ui:UiDockPane x:Name="WiresPane" PaneId="wires" Title="Wires" DefaultSide="Bottom" DefaultSize="220" Padding="0">
            <ui:UiTable Title="Wires" IsReadOnly="True" AutoGenerateColumns="False" ShowExportButton="True" ItemsSource="{Binding Document.WireList, ElementName=Drawing}">
              <ui:UiTable.Columns>
                <DataGridTextColumn Header="Wire" Binding="{Binding Number}" />
                <DataGridTextColumn Header="From" Binding="{Binding From}" />
                <DataGridTextColumn Header="To" Binding="{Binding To}" />
                <DataGridTextColumn Header="Size" Binding="{Binding Size}" />
                <DataGridTextColumn Header="Color" Binding="{Binding Color}" />
              </ui:UiTable.Columns>
            </ui:UiTable>
          </ui:UiDockPane>
        </ui:UiDockHost.Panes>
        <ui:UiWiringDiagram x:Name="Drawing" Title="Drawing" ShowPrintButton="True" ShowPartsListButton="True" />
      </ui:UiDockHost>
    </DockPanel>
    <ui:UiNotifications x:Name="Messages" />
  </Grid>
</ui:UiWindow>
```

`MainWindow.xaml.cs` opens and saves the drawing and the places of the panes, and asks before changes are lost:

```csharp
using System.ComponentModel;
using System.IO;
using System.Windows;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Diagrams;

namespace PanelBook;

public partial class MainWindow : UiWindow
{
    private static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PanelBook");
    private static readonly string DrawingFile = Path.Combine(Folder, "panel.json"), LayoutFile = Path.Combine(Folder, "layout.json");
    private bool _changed;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = new PanelDetails();
        SaveButton.Click += (_, _) => Save();
        var library = DeviceLibrary.CreateDefault();   // add devices of your own here
        Drawing.Library = library;
        try
        {
            if (File.Exists(DrawingFile)) Drawing.Document = DiagramJson.Load(File.ReadAllText(DrawingFile), library);
            if (File.Exists(LayoutFile)) Panes.LoadLayout(File.ReadAllText(LayoutFile));
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Messages.Show(e.Message, Tone.Danger, "A file cannot be read");
        }
        Drawing.Document.Changed += (_, _) => _changed = true;
    }

    private bool Save()
    {
        try
        {
            Drawing.EndTextEdit();
            Directory.CreateDirectory(Folder);
            File.WriteAllText(DrawingFile, DiagramJson.Save(Drawing.Document));
            _changed = false;
            Messages.Show("The drawing is saved.", Tone.Success);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Messages.Show(e.Message, Tone.Danger, "The drawing is not saved");
            return false;
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (_changed)
            switch (UiMessage.Ask(this, "Save the changes?", "Panel book", ["Save", "Do not save", "Cancel"]))
            {
                case 0: e.Cancel = !Save(); break;
                case 2: e.Cancel = true; break;
            }
        if (e.Cancel) return;
        Directory.CreateDirectory(Folder);
        File.WriteAllText(LayoutFile, Panes.SaveLayout());
    }
}
```

Run it, drag two devices from the list onto the drawing, and drag from a terminal of one to a terminal of the other. The wire appears in the table below.

![PanelBook with a power supply and a lamp, and the wire between them in the table](images/first-app.png)

The details of the form are not saved yet: that is up to your app, as with any view model.

To see how it goes on from here, look at the [Panel Wiring app](https://github.com/fredfeldman/PanelWiring), which is built on the same parts.

## Forms

![The fields page: labels, required fields, errors under the field, units and buttons](images/fields.png)

Each field has its label above, and its help or error below. [Fields](fields.md) lists them all.

```xml
<StackPanel>
  <ui:UiTextField Label="Email" IsRequired="True" Text="{Binding Email, ValidatesOnDataErrors=True}" />
  <ui:UiNumericField Label="Weight" Suffix="kg" Minimum="0" Maximum="500" Value="{Binding Weight}" />
  <ui:UiComboField Label="Region" ItemsSource="{Binding Regions}" SelectedItem="{Binding Region}" />
  <ui:UiDateField Label="Delivery" SelectedDate="{Binding Delivery}" />
</StackPanel>
```

- `IsRequired` only marks the label. The check itself belongs in the view model.
- An empty `UiNumericField` is null, so bind it to a `decimal?`.
- `ui:Field.Label` puts a label on any plain control.
- For the properties of any object, a [property grid](property-grid.md) makes the form by itself. A [data form](guided-work.md#data-form) does so with Save and Cancel.
- For the pages of an app, take a [navigation pane](overview.md#navigation-pane), and [tiles](overview.md#tiles) for the first page.

## Tables

![The table page: search, filters, status badges, bars and a row of totals](images/table.png)

`UiTable` is a `DataGrid` with search, filters, groups and totals. Columns of a `DataGrid` keep working next to those of the library:

```xml
<ui:UiTable Title="Orders" ItemsSource="{Binding Orders}" AutoGenerateColumns="False" ShowPrintButton="True" ShowExportButton="True">
  <ui:UiTable.Columns>
    <DataGridTextColumn Header="Customer" Binding="{Binding Customer}" />
    <ui:UiNumberColumn Header="Amount" Binding="{Binding Amount, StringFormat=C2}" ui:UiColumn.Summary="Sum" />
    <ui:UiStatusColumn Header="Status" Binding="{Binding Status}">
      <ui:StatusRule Value="Shipped" Tone="Success" />
      <ui:StatusRule Value="On hold" Tone="Warning" />
    </ui:UiStatusColumn>
  </ui:UiTable.Columns>
</ui:UiTable>
```

The user can also filter with rules that combine conditions:

![The filter builder, with a group of rules inside another](images/filter-builder.png)

| For | Read |
|---|---|
| Columns, filters, totals, saved views | [Table](table.md) |
| Paste from Excel, fill, undo | [Edit tables like a spreadsheet](table-editing.md) |
| Colors, details and dragging of rows | [Rows](table-rows.md) |
| Rows below rows | [Tree list](tree-list.md) |
| Sums by panel, by month and so on | [Pivot table](numbers.md#pivot-table) |
| Tasks with their dates | [Gantt chart](planning.md#gantt-chart) |
| What changed between two revisions | [Compare](compare-table.md) |
| Tables with very many rows | [Speed](speed.md) |

Give two tables on the same collection a `ListCollectionView` each. Otherwise they share their filters.

## Windows

`UiWindow` replaces `Window`, in the XAML and as the base class in the code. With `ui:WindowMemory.Name="Main"` it [opens where the user left it](languages-and-windows.md#remember-where-a-window-was). Around the content of the app go:

![Docking: a drawing in the center, with devices, properties, notes and findings around it](images/docking.png)

[**Docking.**](docking.md) The user moves, floats and closes the panes, and `SaveLayout` keeps their places. Never change a `PaneId` that saved layouts use.

![The ribbon, with its commands in groups](images/ribbon.png)

[**Ribbon.**](ribbon.md) The groups shrink by themselves when the window gets narrower. For open files, put [document tabs](document-tabs.md) in the center.

![A busy cover over a card, and notifications in the corner](images/feedback.png)

[**Busy cover, notifications and messages.**](feedback.md) Do slow work outside the thread of the window, and always take the cover away again:

```csharp
Cover.IsBusy = true;
try { await Task.Run(() => project.Read(path)); }
finally { Cover.IsBusy = false; }
```

A notification can be missed. What someone has to act on belongs in an alarm panel or a message window.

## Drawings

![The wiring diagram editor: devices at the left, the drawing, and its checks and sheet at the right](images/wiring-diagram.png)

`<ui:UiWiringDiagram Title="Pump panel" />` is a complete editor. What it edits is a `WiringDocument`, and you can do the same from code. Each call is one undo step:

```csharp
var library = DeviceLibrary.CreateDefault();
var document = new WiringDocument();
var supply = document.AddDevice(library.Find("supply-24v")!, new Point(0, 0));
var lamp = document.AddDevice(library.Find("lamp")!, new Point(0, 200));
document.Connect(new(supply.Id, "+"), new(lamp.Id, "X1"));

string json = DiagramJson.Save(document);
WiringDocument again = DiagramJson.Load(json, library);
```

- `Find` gives null for an id that does not exist, and `Connect` throws when two terminals cannot be joined. `WhyNotConnect` tells the reason first.
- Files name each device by its id. Add your own devices before you load a file, and never change their ids.
- `document.WireList`, `DeviceList` and `TerminalList` can be bound to a table. They are read-only.

The same control draws piping, with another library:

![A refrigeration circuit in the piping diagram editor](images/piping-diagram.png)

```csharp
Drawing.Library = DeviceLibrary.CreatePiping();
```

| For | Read |
|---|---|
| The editor, sheets, checks and files | [Wiring diagram](wiring-diagram.md) |
| Devices there are, and how to add yours | [Devices](devices.md) |
| Pipes, valves and compressors | [Piping diagram](piping-diagram.md) |
| Several sheets as one panel, with lists | [Projects](projects.md) |

The checks find slips. They implement no standard, and a drawing without findings is not proven safe or compliant: see [what is compared](standards.md).

## Live values

![Gauges, alarms and a drawing that show the values of a controller](images/live-data.png)

A `PointSource` reads named points in the background. Controls take a point by its name, and do not know where it comes from. Begin with a `simulated` connection, which needs no equipment:

```json
{
  "connections": [ { "kind": "simulated", "name": "test" } ],
  "points": [
    { "name": "Suction pressure", "connection": "test", "address": "sine 2 6 30", "unit": "bar", "format": "0.0" },
    { "name": "Compressor running", "connection": "test", "address": "square 10" }
  ]
}
```

```xml
<StackPanel x:Name="Page">
  <ui:UiRadialGauge ui:Live.Point="Suction pressure" Maximum="10" />
  <ui:UiLed ui:Live.Point="Compressor running" OnText="Running" OffText="Stopped" />
</StackPanel>
```

```csharp
PointSource source = PointFile.Load("points.json").CreateSource();   // on the thread of the window
Live.SetSource(Page, source);
source.Start();
```

Later, change the connection and the addresses to those of your device. The windows stay as they are. [Live data](live-data.md) has the addresses of Modbus and BACnet.

![Instruments: gauges, lamps, a tank and alarm tiles](images/instruments.png)

![Operator controls: a faceplate, a selector switch, push buttons and a timeline](images/operator-controls.png)

![A refrigeration cycle on the pressure-enthalpy diagram of its refrigerant](images/refrigeration-cycle.png)

[Instruments](instruments.md) shows them all.

- **No signal is `double.NaN`, never 0.** The controls show it as missing. Do the same in your own code.
- **Writing a point acts on real equipment.** Only points with `writable` can be written. Ask the operator first.
- **Limits, interlocks and alarms belong in the controller.** A button on a screen is never an emergency stop.

## Print and export

![The print preview of a parts list](images/print-preview.png)

Tables, diagrams and charts print and export with a button: set `ShowPrintButton` and `ShowExportButton`, or put a `UiPrintButton` anywhere and give it a `Target`. For a document of several
parts, make a report:

```csharp
var report = new UiReport { Title = "Open orders" }.AddText("Prices without tax.").Add(ordersTable);
new UiPrintPreview(report.CreateDocument()).Show();

UiExport.Save(ordersTable, "orders.xlsx");   // the ending chooses the format
```

Paper is always black on white, whatever theme the app has. [Reports, printing and export](reports.md) has the rest, [Barcodes](barcodes.md) makes labels, and the [PDF viewer](pdf-viewer.md) shows
data sheets.

## Themes and your own controls

![The same page in six themes](images/themes.png)

Switch the theme while the app runs:

```csharp
ThemeManager.Apply(Application.Current, ThemeManager.Bridge);
```

For what you make yourself, take the colors from the theme, always with `DynamicResource`. They then follow every switch, and are readable in every theme:

```xml
<Border Background="{DynamicResource Ui.Brush.Surface}" BorderBrush="{DynamicResource Ui.Brush.Border}" BorderThickness="1"
        CornerRadius="{DynamicResource Ui.CornerRadius}" Padding="12">
  <StackPanel>
    <TextBlock Text="Pump 1" Foreground="{DynamicResource Ui.Brush.Text}" />
    <TextBlock Text="Stopped by the operator" Foreground="{DynamicResource Ui.Brush.TextMuted}" />
    <Button Content="Start" Style="{DynamicResource Ui.Button.Primary}" Margin="0,8,0,0" />
  </StackPanel>
</Border>
```

- A misspelled key gives no error, neither in the build nor when the app runs. Compare the keys with [the list](themes.md) or a `Palette.xaml`.
- A theme can have other sizes and fonts. Look at your windows after a switch, and avoid fixed heights.
- Never tell something by color alone. Add a word or an icon.

[Themes](themes.md) describes each theme, and how to make your own.

## Test your app

The compiler finds wrong control and property names in XAML. It does not find wrong bindings: those only write a line while the app runs. Collect them in a file while you develop, from
the start of the app:

```csharp
PresentationTraceSources.Refresh();
PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Error;
PresentationTraceSources.DataBindingSource.Listeners.Add(new BindingErrors());

sealed class BindingErrors : TraceListener
{
    public override void Write(string? message) => File.AppendAllText("binding-errors.txt", message);
    public override void WriteLine(string? message) => Write(message + Environment.NewLine);
}
```

Take it out of what you give to others. Messages about parts inside WPF's own `DataGrid`, such as `AreRowDetailsFrozen`, are not of your app.

| What you see | Usually is |
|---|---|
| Controls without colors, or that do not show at all | `ui:ThemeResources` is missing in `App.xaml` |
| A color stays when the theme changes | A fixed color, or `StaticResource` instead of `DynamicResource` |
| "Partial declarations of … must not specify different base classes" | `ui:UiWindow` in the XAML, but `Window` in the code, or the other way around |
| Two tables filter each other | They share one collection view |
| The window stops during long work | The work runs on the thread of the window |
| An exception about another thread | A control or a document was changed from outside the thread of the window. Go through `Dispatcher` |
| A gauge shows no value | The point has no signal. Its `Error` says why |

[Claude agents](claude-agents.md) can write and review code that uses the library.

## Give the app to others

```powershell
dotnet publish PanelBook -c Release -r win-x64 --self-contained
```

- **License.** The library is under the [GPL, version 3 or later](../LICENSE). An app that you give to others with the library in it falls under that license too, so they can ask for its source code.
- **Notices.** Give [THIRD-PARTY-NOTICES.txt](../THIRD-PARTY-NOTICES.txt) along, and with the PDF viewer also those of PDFium.
- **PDFium.** It reads files from strangers, so [keep it up to date](pdf-viewer.md#keep-pdfium-up-to-date).
- **Newer versions.** Members can still change before version 1.0. Read the [release notes](../CHANGELOG.md) before you update.
- **Safety.** Neither the checks of a drawing nor the controls on a screen replace the work of a qualified person, or a safety function in the controller.
