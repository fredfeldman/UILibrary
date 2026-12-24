using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Markup;

[assembly: ThemeInfo(ResourceDictionaryLocation.None, ResourceDictionaryLocation.SourceAssembly)]
[assembly: XmlnsDefinition("urn:uilibrary:pdf", "UILibrary.Pdf")]
[assembly: XmlnsPrefix("urn:uilibrary:pdf", "pdf")]
[assembly: InternalsVisibleTo("UILibrary.Wpf.Tests")]
// Never a pdfium.dll from the current folder.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
