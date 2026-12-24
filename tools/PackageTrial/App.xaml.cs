using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using UILibrary.Pdf;
using UILibrary.Wpf.Theming;

namespace PackageTrial;

/// <summary>Shows some controls in every theme, saves a picture of each to the folder in the first argument, and ends.</summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            var folder = Directory.CreateDirectory(e.Args[0]).FullName;
            // Needs the native file of PDFium.
            using var file = PdfFile.Open(new MemoryStream(Encoding.ASCII.GetBytes(
                "%PDF-1.4\n1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj\n3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 200 200]>>endobj\ntrailer<</Root 1 0 R>>\n%%EOF")));
            var window = new MainWindow();
            window.Pdf.Document = file;
            window.Orders.ItemsSource = new[] { new { Item = "Contactor", Count = 4 }, new { Item = "Relay", Count = 12 } };
            window.Show();
            foreach (var theme in ThemeManager.Themes.Select(t => t.Name).ToList())
            {
                ThemeManager.Apply(this, theme);
                Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                var picture = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                picture.Render(window);
                var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } };
                using var output = File.Create(Path.Combine(folder, theme + ".png"));
                png.Save(output);
            }
            window.Pdf.Document = null;
            window.Close();
            Shutdown(0);
        }
        catch (Exception error)
        {
            File.WriteAllText(Path.Combine(e.Args[0], "error.txt"), error.ToString());
            Shutdown(1);
        }
    }
}
