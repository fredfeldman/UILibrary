using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using UILibrary.Wpf.Barcodes;
using UILibrary.Wpf.Reports;
using UILibrary.Wpf.Table;
using UILibrary.Wpf.Theming;
using ZXing;
using ZXing.Common;
using FormatException = System.FormatException;

namespace UILibrary.Wpf.Tests;

/// <summary>The codes are read back with ZXing, which shares nothing with the library.</summary>
public class BarcodeTests
{
    private static readonly Dictionary<BarcodeKind, BarcodeFormat> Formats = new()
    {
        [BarcodeKind.Qr] = BarcodeFormat.QR_CODE, [BarcodeKind.DataMatrix] = BarcodeFormat.DATA_MATRIX, [BarcodeKind.Code128] = BarcodeFormat.CODE_128, [BarcodeKind.Code39] = BarcodeFormat.CODE_39,
        [BarcodeKind.Ean13] = BarcodeFormat.EAN_13, [BarcodeKind.Ean8] = BarcodeFormat.EAN_8, [BarcodeKind.UpcA] = BarcodeFormat.UPC_A,
    };

    private static string? Read(byte[] pixels, int width, int height, BarcodeKind kind, bool isClean = false)
    {
        var reader = new BarcodeReaderGeneric { Options = new DecodingOptions { PossibleFormats = [Formats[kind]], PureBarcode = isClean, TryHarder = !isClean } };
        return reader.Decode(new RGBLuminanceSource(pixels, width, height, RGBLuminanceSource.BitmapFormat.BGRA32))?.Text;
    }

    private static string? Read(BitmapSource picture, BarcodeKind kind)
    {
        var source = new FormatConvertedBitmap(picture, PixelFormats.Bgra32, null, 0);
        var pixels = new byte[source.PixelWidth * source.PixelHeight * 4];
        source.CopyPixels(pixels, source.PixelWidth * 4, 0);
        return Read(pixels, source.PixelWidth, source.PixelHeight, kind);
    }

    /// <summary>Reads the modules themselves, 3 pixels each, without WPF.</summary>
    private static string? Read(Barcode code)
    {
        const int scale = 3;
        int quiet = code.QuietZone, width = (code.Columns + 2 * quiet) * scale, height = code.IsSquare ? width : 40;
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                int column = x / scale - quiet, row = code.IsSquare ? y / scale - quiet : 0;
                var isDark = column >= 0 && column < code.Columns && row >= 0 && row < code.Rows && code[column, row];
                var at = (y * width + x) * 4;
                pixels[at] = pixels[at + 1] = pixels[at + 2] = isDark ? (byte)0 : (byte)255;
                pixels[at + 3] = 255;
            }
        return Read(pixels, width, height, code.Kind, code.IsSquare);
    }

    private static BitmapSource Paint(FrameworkElement element)
    {
        var size = element.RenderSize;
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
            context.DrawRectangle(new VisualBrush(element) { Stretch = Stretch.None, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(size) }, null, new Rect(size));
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(size.Width), (int)Math.Ceiling(size.Height), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        return bitmap;
    }

    private static string Letters(int count, int seed) => string.Concat(new Random(seed).GetItems("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 -_.:/".ToCharArray(), count));

    public static TheoryData<int, QrCorrection> EveryQrSize()
    {
        var data = new TheoryData<int, QrCorrection>();
        foreach (var correction in Enum.GetValues<QrCorrection>())
            for (var version = 1; version <= 40; version++) data.Add(version, correction);
        return data;
    }

    [Theory]
    [MemberData(nameof(EveryQrSize))]
    public void Every_size_of_qr_code_reads_back(int version, QrCorrection correction)
    {
        // The longest text of the size: one more letter needs the next size.
        int low = 1, high = 3000;
        var all = "a" + Letters(high, version);
        int SizeOf(int count)
        {
            try { return Barcode.Create(BarcodeKind.Qr, all[..count], correction).Columns; }
            catch (FormatException) { return int.MaxValue; }
        }
        while (low < high)
        {
            var middle = (low + high + 1) / 2;
            if (SizeOf(middle) <= version * 4 + 17) low = middle;
            else high = middle - 1;
        }
        var code = Barcode.Create(BarcodeKind.Qr, all[..low], correction);
        Assert.Equal(version * 4 + 17, code.Columns);
        Assert.Equal(all[..low], Read(code));
    }

    [Theory]
    [InlineData("7")]
    [InlineData("01")]
    [InlineData("0012345678901234567890")]
    [InlineData("HTTPS://EXAMPLE.COM/A-1")]
    [InlineData("https://example.com/-K1?x=1&y=2")]
    [InlineData("Kältemittel R744, −10 °C, Σ 冷媒 🧊")]
    [InlineData("two\r\nlines")]
    public void A_qr_code_holds_any_text(string text) => Assert.Equal(text, Read(Barcode.Create(BarcodeKind.Qr, text)));

    [Fact]
    public void Every_mask_of_a_qr_code_reads_back()
    {
        foreach (var mask in Enumerable.Range(0, 8))
        {
            var cells = QrWriter.Write("Mask test -K1:13", QrCorrection.Low, mask);
            var bits = new BitMatrix(cells.GetLength(0));
            for (var y = 0; y < bits.Height; y++)
                for (var x = 0; x < bits.Width; x++) bits[x, y] = cells[x, y];
            Assert.Equal("Mask test -K1:13", new ZXing.QrCode.Internal.Decoder().decode(bits, null).Text);
        }
    }

    [Fact]
    public void Every_size_of_data_matrix_reads_back()
    {
        var all = "a" + string.Concat(Letters(3000, 5).Select(c => char.IsAsciiDigit(c) ? 'x' : c)); // one byte for each letter
        foreach (var (size, holds) in new[] { (10, 3), (12, 5), (14, 8), (16, 12), (18, 18), (20, 22), (22, 30), (24, 36), (26, 44), (32, 62), (36, 86), (40, 114), (44, 144), (48, 174), (52, 204), (64, 280),
            (72, 368), (80, 456), (88, 576), (96, 696), (104, 816), (120, 1050), (132, 1304) })
            // Full, and with one and many bytes of filling.
            foreach (var count in new[] { holds, holds - 1, holds * 4 / 5 + 1 })
            {
                var code = Barcode.Create(BarcodeKind.DataMatrix, all[..count]);
                if (count == holds) Assert.Equal(size, code.Columns);
                Assert.Equal(all[..count], Read(code));
            }
        foreach (var text in new[] { "1", "12", "123", "-K1:13", "-10 °C Kälte", "a\tb" }) Assert.Equal(text, Read(Barcode.Create(BarcodeKind.DataMatrix, text)));
    }

    [Fact]
    public void Code_128_and_39_read_back_with_every_character()
    {
        for (var c = 0; c < 128; c++)
            foreach (var text in new[] { $"A{(char)c}b", $"{(char)c}", $"12345{(char)c}6789" }) Assert.Equal(text, Read(Barcode.Create(BarcodeKind.Code128, text)));
        var random = new Random(1);
        for (var i = 0; i < 300; i++)
        {
            // Mixed so that all three sets and the way between them are used, and all values of a symbol.
            var text = string.Concat(Enumerable.Range(0, random.Next(1, 8)).Select(_ => random.Next(4) switch
            {
                0 => random.Next(0, 100_000_000).ToString("D" + random.Next(1, 9)), 1 => ((char)random.Next(32)).ToString(), 2 => Letters(random.Next(1, 5), random.Next()), _ => "-K",
            }));
            Assert.Equal(text, Read(Barcode.Create(BarcodeKind.Code128, text)));
        }
        for (var i = 0; i < 100; i += 5)
        {
            var pairs = string.Concat(Enumerable.Range(i, 5).Select(n => n.ToString("00")));
            Assert.Equal(pairs, Read(Barcode.Create(BarcodeKind.Code128, pairs)));
        }
        foreach (var text in new[] { "0123456789", "ABCDEFGHIJKLM", "NOPQRSTUVWXYZ", "-. $/+%", "X" }) Assert.Equal(text, Read(Barcode.Create(BarcodeKind.Code39, text)));
        // Digits in pairs: start, 5 pairs, check and stop.
        Assert.Equal(7 * 11 + 13, Barcode.Create(BarcodeKind.Code128, "0123456789").Columns);
    }

    [Fact]
    public void Codes_of_goods_get_and_check_their_last_digit()
    {
        foreach (var (kind, length) in new[] { (BarcodeKind.Ean13, 12), (BarcodeKind.Ean8, 7), (BarcodeKind.UpcA, 11) })
            for (var i = 0; i < 40; i++)
            {
                var digits = i % 10 + string.Concat(new Random(i).GetItems("0123456789".ToCharArray(), length - 1));
                var code = Barcode.Create(kind, digits);
                Assert.StartsWith(digits, code.Text);
                Assert.Equal(code.Text, Read(code));
                Assert.Equal(code.Text, Barcode.Create(kind, code.Text).Text);
            }
        Assert.Equal("4006381333931", Barcode.Create(BarcodeKind.Ean13, "400638133393").Text);
        Assert.Contains("should be 1", Assert.Throws<FormatException>(() => Barcode.Create(BarcodeKind.Ean13, "4006381333932")).Message);
    }

    [Theory]
    [InlineData(BarcodeKind.Code39, "abc", "\"a\"")]
    [InlineData(BarcodeKind.Code39, "A*", "\"*\"")]
    [InlineData(BarcodeKind.Code128, "10 °C", "\"°\"")]
    [InlineData(BarcodeKind.DataMatrix, "a🧊", "\"🧊\"")]
    [InlineData(BarcodeKind.Ean8, "123", "8 digits")]
    [InlineData(BarcodeKind.UpcA, "12345678901x", "12 digits")]
    [InlineData(BarcodeKind.Qr, "", "no text")]
    public void A_text_that_does_not_fit_says_why(BarcodeKind kind, string text, string words) =>
        Assert.Contains(words, Assert.Throws<FormatException>(() => Barcode.Create(kind, text)).Message);

    [Fact]
    public void A_text_that_is_too_long_says_so()
    {
        Assert.Contains("too long", Assert.Throws<FormatException>(() => Barcode.Create(BarcodeKind.Qr, new string('a', 2954), QrCorrection.Low)).Message);
        Assert.Contains("too long", Assert.Throws<FormatException>(() => Barcode.Create(BarcodeKind.DataMatrix, new string('a', 1305))).Message);
        Assert.Equal(177, Barcode.Create(BarcodeKind.Qr, new string('1', 7089), QrCorrection.Low).Columns);
    }

    private static readonly (BarcodeKind Kind, string Text)[] Samples =
    [
        (BarcodeKind.Qr, "https://example.com/-K1"), (BarcodeKind.DataMatrix, "-K1:13"), (BarcodeKind.Code128, "RK-2041-07"), (BarcodeKind.Code39, "RK-2041"),
        (BarcodeKind.Ean13, "4006381333931"), (BarcodeKind.Ean8, "96385074"), (BarcodeKind.UpcA, "036000291452"),
    ];

    [Fact]
    public void What_is_on_screen_reads_back_in_every_theme() => Wpf.Run(window =>
    {
        foreach (var theme in new[] { ThemeManager.ModernDark, ThemeManager.Print })
        {
            ThemeManager.Apply(window, theme);
            foreach (var (kind, text) in Samples)
                foreach (var showText in new[] { true, false })
                {
                    var code = new UiBarcode { Kind = kind, Value = text, ShowText = showText, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
                    window.Content = code;
                    Wpf.Settle();
                    Assert.Null(code.Problem);
                    Assert.Equal(text, Read(Paint(code), kind));
                }
        }
    });

    [Fact]
    public void The_size_follows_the_module_the_room_and_a_given_width() => Wpf.Run(window =>
    {
        var code = new UiBarcode { Value = "-K1", HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        window.Content = code;
        void Is(double width, double height)
        {
            Wpf.Settle();
            Assert.Equal((width, height), (Math.Round(code.ActualWidth, 3), Math.Round(code.ActualHeight, 3)));
        }
        var pixels = VisualTreeHelper.GetDpi(code).DpiScaleX;
        double Whole(double module) => Math.Max(Math.Round(module * pixels), 1) / pixels;
        Is(Math.Round(29 * Whole(2), 3), Math.Round(29 * Whole(2), 3)); // 21 modules and a white border of 4
        code.ModuleSize = 4;
        Is(Math.Round(29 * Whole(4), 3), Math.Round(29 * Whole(4), 3));
        code.MaxWidth = 100; // less than it wants
        Wpf.Settle();
        Assert.InRange(code.ActualWidth, 58, 100);
        Assert.Equal("-K1", Read(Paint(code), BarcodeKind.Qr));
        code.ClearValue(FrameworkElement.MaxWidthProperty);
        code.ModuleSize = double.NaN;
        code.Width = 200;
        Wpf.Settle();
        Assert.Equal(200, code.ActualWidth);
        Assert.Equal("-K1", Read(Paint(code), BarcodeKind.Qr));
        code.ClearValue(FrameworkElement.WidthProperty);
        code.Value = "";
        Is(0, 0);
    });

    [Fact]
    public void A_wrong_value_shows_the_reason_and_a_good_one_takes_it_away() => Wpf.Run(window =>
    {
        var code = new UiBarcode { Kind = BarcodeKind.Ean13, Value = "12" };
        window.Content = new StackPanel { Children = { code } };
        Wpf.Settle();
        Assert.Contains("13 digits", code.Problem);
        Assert.True(code.ActualHeight > 20);
        Assert.Equal(code.Problem, UIElementAutomationPeer.CreatePeerForElement(code).GetName());
        code.Kind = BarcodeKind.Qr;
        Assert.Null(code.Problem);
        Assert.Equal("Barcode: 12", UIElementAutomationPeer.CreatePeerForElement(code).GetName());
    });

    [Fact]
    public void A_picture_has_the_exact_size_and_needs_no_window() => Wpf.Run(_ =>
    {
        foreach (var (kind, text) in Samples)
        {
            using var file = new MemoryStream();
            UiExport.WritePng(new UiBarcode { Kind = kind, Value = text, ModuleSize = 1.25 }, file);
            var picture = BitmapFrame.Create(file, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            Assert.Equal(text, Read(picture, kind));
            var code = Barcode.Create(kind, text);
            Assert.Equal((code.Columns + 2 * code.QuietZone) * 1.25, picture.Width, 0.2);
        }
        Assert.Throws<InvalidOperationException>(() => UiExport.WritePng(new UiBarcode(), new MemoryStream()));
        Assert.Contains("digits", Assert.Throws<InvalidOperationException>(() => UiExport.WritePng(new UiBarcode { Kind = BarcodeKind.Ean8, Value = "1" }, new MemoryStream())).Message);
    });

    private sealed record Part(string Tag, string Number);

    [Fact]
    public void A_table_shows_prints_searches_and_exports_the_codes() => Wpf.Run(window =>
    {
        var table = new UiTable { AutoGenerateColumns = false, ItemsSource = new[] { new Part("-K1", "RK-2041"), new("-K2", "RK-2042") } };
        table.Columns.Add(new DataGridTextColumn { Header = "Tag", Binding = new Binding("Tag") });
        table.Columns.Add(new UiBarcodeColumn { Header = "Number", Binding = new Binding("Number"), Kind = BarcodeKind.Code128, ModuleSize = 1 });
        window.Content = table;
        Wpf.Settle();
        Assert.Equal(["RK-2041", "RK-2042"], Wpf.Descendants(table).OfType<UiBarcode>().Select(c => Read(Paint(c), c.Kind)));

        using var csv = new MemoryStream();
        UiExport.WriteCsv(table, csv);
        Assert.Contains("RK-2042", Encoding.UTF8.GetString(csv.ToArray()));

        // On paper the size is exact, also where the screen would need whole pixels.
        var label = new UiBarcode { Value = "-K1", Width = 29 * 1.9 };
        var document = new UiReport().Add(table).Add(label).CreateDocument();
        var page = (FixedPage)document.Pages[0].Child;
        Assert.Equal(["RK-2041", "RK-2042", "-K1"], Wpf.Descendants(page).OfType<UiBarcode>().Select(c => c.Value));
        var drawn = VisualTreeHelper.GetDrawing(label).Bounds;
        Assert.Equal(29 * 1.9, drawn.Width, 0.01);

        table.SearchText = "2042";
        Wpf.Settle();
        Assert.Single(table.Items);
    });

    [Fact]
    public void A_page_of_your_own_and_word_get_the_code() => Wpf.Run(_ =>
    {
        var code = Barcode.Create(BarcodeKind.DataMatrix, "-K1:13");
        // The reader looks for this kind in the middle of the picture.
        var page = ReportPages.Draw(new Size(240, 120), context => code.Draw(context, new Rect(20, 10, 200, 100)));
        Assert.Equal("-K1:13", Read(Paint(page), BarcodeKind.DataMatrix));

        using var word = new MemoryStream();
        new UiReport().Add(new UiBarcode { Kind = BarcodeKind.Code128, Value = "RK-2041" }).WriteWord(word);
        using var zip = new System.IO.Compression.ZipArchive(word);
        using var picture = new MemoryStream();
        using (var entry = zip.Entries.Single(e => e.Name.EndsWith(".png")).Open()) entry.CopyTo(picture);
        Assert.Equal("RK-2041", Read(BitmapFrame.Create(picture, BitmapCreateOptions.None, BitmapCacheOption.OnLoad), BarcodeKind.Code128));
    });
}
