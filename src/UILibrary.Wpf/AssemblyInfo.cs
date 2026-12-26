using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Markup;

[assembly: ThemeInfo(ResourceDictionaryLocation.None, ResourceDictionaryLocation.SourceAssembly)]
[assembly: XmlnsDefinition("urn:uilibrary:wpf", "UILibrary.Wpf")]
[assembly: XmlnsDefinition("urn:uilibrary:wpf", "UILibrary.Wpf.Theming")]
[assembly: XmlnsDefinition("urn:uilibrary:wpf", "UILibrary.Wpf.Controls")]
[assembly: XmlnsDefinition("urn:uilibrary:wpf", "UILibrary.Wpf.Docking")]
[assembly: XmlnsDefinition("urn:uilibrary:wpf", "UILibrary.Wpf.Ribbon")]
[assembly: XmlnsDefinition("urn:uilibrary:wpf", "UILibrary.Wpf.Table")]
[assembly: XmlnsDefinition("urn:uilibrary:wpf", "UILibrary.Wpf.Diagrams")]
[assembly: XmlnsDefinition("urn:uilibrary:wpf", "UILibrary.Wpf.Instruments")]
[assembly: XmlnsDefinition("urn:uilibrary:wpf", "UILibrary.Wpf.Reports")]
[assembly: XmlnsDefinition("urn:uilibrary:wpf", "UILibrary.Wpf.LiveData")]
[assembly: XmlnsDefinition("urn:uilibrary:wpf", "UILibrary.Wpf.Projects")]
[assembly: XmlnsDefinition("urn:uilibrary:wpf", "UILibrary.Wpf.Barcodes")]
[assembly: XmlnsDefinition("urn:uilibrary:wpf", "UILibrary.Wpf.Planning")]
[assembly: XmlnsDefinition("urn:uilibrary:wpf", "UILibrary.Wpf.Formulas")]
[assembly: XmlnsDefinition("urn:uilibrary:wpf", "UILibrary.Wpf.CodeEditing")]
[assembly: XmlnsPrefix("urn:uilibrary:wpf", "ui")]
[assembly: InternalsVisibleTo("UILibrary.Wpf.Tests")]
[assembly: InternalsVisibleTo("UILibrary.Pdf")]
// The tests of the Panel Wiring app, in a repository of its own, drive the surfaces in its pages with the mouse.
[assembly: InternalsVisibleTo("PanelWiring.Tests")]
