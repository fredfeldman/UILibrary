# Getting started

[All documentation](README.md)

## What you need

Windows, and the .NET 10 SDK. The library uses WPF, and Microsoft's `System.IO.Ports` package for serial Modbus. The SDK fetches that by itself.

## See it first

```powershell
dotnet run --project samples/UILibrary.Gallery
```

The gallery shows every control, in each theme. Its pages are in `samples/UILibrary.Gallery/Pages`, and are good to copy from.

## Add it to an app

With the packages of a [release](https://github.com/fredfeldman/UILibrary/releases): put the `.nupkg` files in a folder, and tell NuGet about it once. The packages are not on nuget.org.

```powershell
dotnet nuget add source D:\packages --name UILibrary
```

```powershell
dotnet add MyApp.csproj package UILibrary.Wpf
```

Or with the source code, which also lets you step into it:

```powershell
dotnet add MyApp.csproj reference D:\source\repos\UILibrary\src\UILibrary.Wpf\UILibrary.Wpf.csproj
```

The app targets `net10.0-windows` with `<UseWPF>true</UseWPF>`. The library is licensed under the GPL, version 3 or later: an app that you
give to others with the library in it falls under that license too. See [LICENSE](../LICENSE).

## Choose a theme

In `App.xaml`:

```xml
<Application x:Class="MyApp.App"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:ui="urn:uilibrary:wpf"
             StartupUri="MainWindow.xaml">
  <Application.Resources>
    <ResourceDictionary>
      <ResourceDictionary.MergedDictionaries>
        <ui:ThemeResources Theme="ModernDark" />
      </ResourceDictionary.MergedDictionaries>
    </ResourceDictionary>
  </Application.Resources>
</Application>
```

To follow the light and dark setting of Windows, write `<ui:ThemeResources LightTheme="ModernLight" DarkTheme="ModernDark" />` instead.

All controls of the library are in the one XAML namespace `urn:uilibrary:wpf`. Only the [PDF viewer](pdf-viewer.md) is a project and a namespace of its own.

## A first window

`UiWindow` replaces `Window`: it has the themed title bar, background and font.

```xml
<ui:UiWindow x:Class="MyApp.MainWindow"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:ui="urn:uilibrary:wpf"
             Title="My app" Width="900" Height="600">
  <ui:UiCard Header="Customer" Margin="20" VerticalAlignment="Top">
    <StackPanel>
      <ui:UiTextField Label="Name" IsRequired="True" Text="{Binding Name}" Margin="0,0,0,16" />
      <ui:UiNumericField Label="Discount" Suffix="%" Minimum="0" Maximum="50" Value="{Binding Discount}" Margin="0,0,0,16" />
      <Button Content="Save" Style="{DynamicResource Ui.Button.Primary}" HorizontalAlignment="Left" />
    </StackPanel>
  </ui:UiCard>
</ui:UiWindow>
```

In the code behind, let the class derive from `UiWindow` too:

```csharp
using UILibrary.Wpf.Controls;

public partial class MainWindow : UiWindow
{
    public MainWindow() => InitializeComponent();
}
```

## A first wiring diagram

```xml
<ui:UiWiringDiagram x:Name="Diagram" Title="Pump panel" ShowPrintButton="True" ShowExportButton="True" ShowPartsListButton="True" />
```

That is a complete editor. [Wiring diagram](wiring-diagram.md) tells how to fill, check and save it from code.

## Namespaces

| Namespace | Has |
|---|---|
| `UILibrary.Wpf.Theming` | `ThemeManager`, `ThemeResources` |
| `UILibrary.Wpf.Controls` | Fields, card, badge, switch, window |
| `UILibrary.Wpf.Docking` | `UiDockHost` and its panes |
| `UILibrary.Wpf.Table` | `UiTable` and its columns |
| `UILibrary.Wpf.Reports` | Reports, preview, print and export |
| `UILibrary.Wpf.Diagrams` | Wiring and piping diagrams, devices |
| `UILibrary.Wpf.Instruments` | Gauges, charts, alarms, envelopes |
| `UILibrary.Data` | `PointSource`, the common source of live values, with `UILibrary.Data.Modbus` and `UILibrary.Data.Bacnet` |
| `UILibrary.Wpf.Projects` | Drawings of several sheets, their lists and checks, and the mounting plate |
| `UILibrary.Wpf.LiveData` | Ties components to a `PointSource` |
