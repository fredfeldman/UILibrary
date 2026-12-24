using System.Windows;
using System.Windows.Controls;
using UILibrary.Pdf;

namespace UILibrary.Gallery.Pages;

public partial class PdfPage : UserControl
{
    private readonly PdfFile _sample;

    public PdfPage()
    {
        InitializeComponent();
        using var stream = Application.GetResourceStream(new Uri("/UILibrary.Gallery;component/Assets/sample.pdf", UriKind.Relative)).Stream;
        Viewer.Document = _sample = PdfFile.Open(stream);
    }

    private void OnFileChanged(object sender, TextChangedEventArgs e)
    {
        var path = File.Text.Trim().Trim('"');
        if (System.IO.File.Exists(path)) Viewer.Source = path;
        else if (path == "")
        {
            Viewer.Source = null;
            Viewer.Document = _sample;
        }
    }
}
