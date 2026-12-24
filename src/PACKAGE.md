# UILibrary

Themeable WPF controls for .NET 10: form fields, data tables, docking, a ribbon, reports, wiring and piping diagrams, instruments and live values.

| Package | Has |
|---|---|
| `UILibrary.Wpf` | The controls and themes. Brings `UILibrary.Data` along |
| `UILibrary.Data` | Live values over Modbus and BACnet/IP, without WPF |
| `UILibrary.Pdf` | A PDF viewer, with PDFium |

In `App.xaml`, with `xmlns:ui="urn:uilibrary:wpf"`:

```xml
<ResourceDictionary.MergedDictionaries>
  <ui:ThemeResources Theme="ModernDark" />
</ResourceDictionary.MergedDictionaries>
```

The app targets `net10.0-windows` with `<UseWPF>true</UseWPF>`. The guides are in the folder `docs` of the source code of the same version, which is next to the packages in the release.

License: GPL-3.0-or-later. An app that you give to others with the library in it falls under that license too. Notices of others are in THIRD-PARTY-NOTICES.txt.

Checks in the diagram editor implement no standard and prove no design safe. Controls on a screen are never an emergency stop.
