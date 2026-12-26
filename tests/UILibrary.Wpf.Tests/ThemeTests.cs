using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Projects;
using UILibrary.Wpf.Theming;

namespace UILibrary.Wpf.Tests;

public class ThemeTests
{
    [Fact]
    public void Every_registered_theme_defines_every_key_the_controls_use() => Wpf.Run(window =>
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "Themes", "Controls");
        var used = Directory.GetFiles(folder, "*.xaml")
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"\{DynamicResource (Ui\.[\w.]+)\}").Select(m => m.Groups[1].Value))
            .ToHashSet();
        Assert.True(used.Count > 30);
        foreach (var theme in ThemeManager.Themes)
        {
            var resources = new ThemeResources { Theme = theme.Name };
            Assert.DoesNotContain(used, key => !resources.Contains(key));
        }
    });

    // Also covers keys that only code looks up, such as wire and chart colors.
    [Fact]
    public void Every_registered_theme_defines_the_same_keys() => Wpf.Run(window =>
    {
        static HashSet<string> Keys(ThemeDefinition theme) =>
            new ResourceDictionary { Source = theme.Palette }.Keys.OfType<string>().ToHashSet();
        var expected = Keys(ThemeManager.Get(ThemeManager.ModernDark));
        Assert.Contains("Ui.Brush.Wire.BK", expected);
        foreach (var theme in ThemeManager.Themes) Assert.Equal(expected.Order(), Keys(theme).Order());
    });

    public static TheoryData<string, string, string?> TextColors()
    {
        var data = new TheoryData<string, string, string?>();
        foreach (var theme in new[] { ThemeManager.ModernDark, ThemeManager.ModernLight, ThemeManager.Paper, ThemeManager.Workbench, ThemeManager.ControlRoom, ThemeManager.RadioConsole, ThemeManager.Spectrum, ThemeManager.Starship, ThemeManager.Hologram, ThemeManager.Bridge, ThemeManager.HighContrastDark, ThemeManager.Print })
        {
            foreach (var key in new[] { "Text", "TextSecondary", "TextMuted", "AccentText", "Success", "Warning", "Danger" })
                data.Add(theme, key, null);
            foreach (var accent in new[] { "#7C5CFF", "#149E8C", "#E09A2B", "#D6457A", "#FFFF00", "#000000", "#FFFFFF" })
                data.Add(theme, "AccentText", accent);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(TextColors))]
    public void Text_colors_are_readable_on_every_surface(string theme, string key, string? accent) => Wpf.Run(window =>
    {
        ThemeManager.Apply(window, theme, accent is null ? null : (Color)ColorConverter.ConvertFromString(accent));
        Color Get(string k) => ((SolidColorBrush)window.FindResource("Ui.Brush." + k)).Color;
        foreach (var surface in AccentPalette.Surfaces)
            Assert.True(AccentPalette.Contrast(Get(key), Get(surface)) >= Least(theme), $"{key} on {surface}");
    });

    private static double Least(string theme) => theme == ThemeManager.HighContrastDark ? AccentPalette.HighTextContrast : 4.5;

    public static TheoryData<string, string, string, string> Tints()
    {
        var data = new TheoryData<string, string, string, string>();
        foreach (var theme in new[] { ThemeManager.ModernLight, ThemeManager.Paper, ThemeManager.Workbench, ThemeManager.ControlRoom, ThemeManager.RadioConsole, ThemeManager.Spectrum, ThemeManager.Starship, ThemeManager.Hologram, ThemeManager.Bridge, ThemeManager.HighContrastDark, ThemeManager.Print })
        {
            data.Add(theme, "Accent", "Subtle", "AccentText");
            foreach (var status in new[] { "Success", "Warning", "Danger" }) data.Add(theme, status, "Subtle", status);
            data.Add(theme, "Selected", "", "Text");
            data.Add(theme, "SelectedRow", "", "Text");
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Tints))]
    public void Text_is_readable_on_tints(string theme, string tint, string suffix, string text) => Wpf.Run(window =>
    {
        ThemeManager.Apply(window, theme);
        Color Get(string k) => ((SolidColorBrush)window.FindResource("Ui.Brush." + k)).Color;
        var over = Get(tint + suffix);
        foreach (var surface in new[] { "Window", "Surface" })
        {
            var under = Get(surface);
            byte Blend(byte a, byte b) => (byte)Math.Round(b + (a - b) * over.A / 255.0);
            var shown = Color.FromRgb(Blend(over.R, under.R), Blend(over.G, under.G), Blend(over.B, under.B));
            // The accent is a color as well, so on its own tint it cannot reach 7.
            Assert.True(AccentPalette.Contrast(Get(text), shown) >= (tint == "Accent" ? 4.5 : Least(theme)), $"{text} on {tint}{suffix} over {surface}");
        }
    });

    public static TheoryData<string> ThemeNames() => new(ThemeManager.ModernDark, ThemeManager.ModernLight, ThemeManager.Paper, ThemeManager.Workbench, ThemeManager.ControlRoom, ThemeManager.RadioConsole, ThemeManager.Spectrum, ThemeManager.Starship, ThemeManager.Hologram, ThemeManager.Bridge, ThemeManager.HighContrastDark, ThemeManager.Print);
    private static readonly string[] CodeKeys = ["Code.Keyword", "Code.Type", "Code.Number", "Code.String", "Code.Comment", "Code.Address", "Code.Error"];

    [Theory]
    [MemberData(nameof(ThemeNames))]
    public void Code_colors_are_readable_also_when_selected(string theme) => Wpf.Run(window =>
    {
        foreach (var accent in new[] { null, "#7C5CFF", "#149E8C", "#E09A2B", "#D6457A" })
        {
            ThemeManager.Apply(window, theme, accent is null ? null : (Color)ColorConverter.ConvertFromString(accent));
            Color Get(string k) => ((SolidColorBrush)window.FindResource("Ui.Brush." + k)).Color;
            Color OnField(string k)
            {
                var (over, under) = (Get(k), Get("Field"));
                byte Blend(byte a, byte b) => (byte)Math.Round(b + (a - b) * over.A / 255.0);
                return Color.FromRgb(Blend(over.R, under.R), Blend(over.G, under.G), Blend(over.B, under.B));
            }
            foreach (var key in CodeKeys)
            {
                foreach (var surface in AccentPalette.Surfaces) Assert.True(AccentPalette.Contrast(Get(key), Get(surface)) >= Least(theme), $"{key} on {surface}");
                Assert.True(AccentPalette.Contrast(Get(key), OnField("RowAlternate")) >= 4.5, $"{key} on the current line");
                // An accent of the app gives the selection a color that the theme cannot know.
                var contrast = AccentPalette.Contrast(Get(key), OnField("Selected"));
                Assert.True(contrast >= (accent is null ? 4.5 : 3.5), $"{key} selected, accent {accent}: {contrast:0.00}");
            }
        }
    });

    [Theory]
    [MemberData(nameof(ThemeNames))]
    public void Code_colors_differ_also_for_color_blind_readers(string theme) => Wpf.Run(window =>
    {
        ThemeManager.Apply(window, theme);
        var colors = CodeKeys.Append("Text").Select(k => (Key: k, ((SolidColorBrush)window.FindResource("Ui.Brush." + k)).Color)).ToList();
        // Machado, Oliveira and Fernandes 2009, full protanopia and deuteranopia, in linear light.
        double[][] none = [[1, 0, 0], [0, 1, 0], [0, 0, 1]];
        double[][] protan = [[0.152286, 1.052583, -0.204868], [0.114503, 0.786281, 0.099216], [-0.003882, -0.048116, 1.051998]];
        double[][] deutan = [[0.367322, 0.860646, -0.227968], [0.280085, 0.672501, 0.047413], [-0.011820, 0.042940, 0.968881]];
        foreach (var (eye, matrix, least) in new[] { ("all", none, 0.085), ("protan", protan, 0.058), ("deutan", deutan, 0.058) })
            foreach (var (a, i) in colors.Select((c, i) => (c, i)))
                foreach (var b in colors.Skip(i + 1))
                {
                    var distance = Distance(Lab(a.Color, matrix), Lab(b.Color, matrix));
                    Assert.True(distance >= least, $"{a.Key} and {b.Key} for {eye}: {distance:0.000}");
                }

        static double Distance(double[] a, double[] b) => Math.Sqrt(a.Zip(b, (x, y) => (x - y) * (x - y)).Sum());
        static double[] Times(double[][] m, double[] v) => [.. m.Select(row => row.Zip(v, (x, y) => x * y).Sum())];
        // Oklab, where equal distances look about equally large.
        static double[] Lab(Color color, double[][] eye)
        {
            double[] light = [.. new[] { color.R, color.G, color.B }.Select(c => c / 255.0).Select(c => c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4))];
            double[] seen = [.. Times(eye, light).Select(c => Math.Clamp(c, 0, 1))];
            double[] cones = [.. Times([[0.4122214708, 0.5363325363, 0.0514459929], [0.2119034982, 0.6806995451, 0.1073969566], [0.0883024619, 0.2817188376, 0.6299787005]], seen).Select(Math.Cbrt)];
            return Times([[0.2104542553, 0.7936177850, -0.0040720468], [1.9779984951, -2.4285922050, 0.4505937099], [0.0259040371, 0.7827717662, -0.8086757660]], cones);
        }
    });

    [Theory]
    [InlineData(null)]
    [InlineData("#7C5CFF")]
    [InlineData("#000000")]
    [InlineData("#0000FF")]
    [InlineData("#FFFF00")]
    [InlineData("#FFFFFF")]
    public void High_contrast_shows_lines_fills_and_selections(string? accent) => Wpf.Run(window =>
    {
        ThemeManager.Apply(window, ThemeManager.HighContrastDark, accent is null ? null : (Color)ColorConverter.ConvertFromString(accent));
        Color Get(string k) => ((SolidColorBrush)window.FindResource("Ui.Brush." + k)).Color;
        Color Over(string k, Color under)
        {
            var over = Get(k);
            byte Blend(byte a, byte b) => (byte)Math.Round(b + (a - b) * over.A / 255.0);
            return Color.FromRgb(Blend(over.R, under.R), Blend(over.G, under.G), Blend(over.B, under.B));
        }
        void Check(double least, Color a, Color b, string what) => Assert.True(AccentPalette.Contrast(a, b) >= least, $"{what}: {AccentPalette.Contrast(a, b):0.00}");

        foreach (var surface in AccentPalette.Surfaces)
        {
            foreach (var key in new[] { "BorderSubtle", "Border", "BorderStrong", "WindowEdge", "Track", "ScrollThumb", "ScrollThumbHover", "Accent", "DangerFill", "Signal.Success", "Signal.Warning", "Signal.Danger" })
                Check(3, Get(key), Get(surface), $"{key} on {surface}");
            var selected = Over("Selected", Get(surface));
            Check(7, Get("Text"), selected, $"Text selected on {surface}");
            Check(7, Get("Text"), Over("Hover", selected), $"Text selected on {surface}, under the pointer");
        }
        Check(1.5, Over("Selected", Get("Surface")), Get("Surface"), "Selected");
        foreach (var key in new[] { "Text", "TextSecondary", "TextMuted" }) Check(7, Get(key), Get("Control"), $"{key} on Control");
        Check(7, Get("OnAccent"), Get("Accent"), "OnAccent");
        Check(7, Get("OnDanger"), Get("DangerFill"), "OnDanger");
        foreach (var key in new ResourceDictionary { Source = ThemeManager.Get(ThemeManager.HighContrastDark).Palette }.Keys.OfType<string>()
            .Where(k => k.StartsWith("Ui.Brush.Wire.", StringComparison.Ordinal) || k.StartsWith("Ui.Brush.Series.", StringComparison.Ordinal)))
            foreach (var surface in new[] { "Field", "Surface", "Device" }) Check(4.5, Get(key["Ui.Brush.".Length..]), Get(surface), $"{key} on {surface}");
    });

    [Fact]
    public void Workbench_marks_a_table_row_in_yellow_and_a_list_item_in_gray() => Wpf.Run(window =>
    {
        ThemeManager.Apply(window, ThemeManager.Workbench);
        Color Get(string key) => ((SolidColorBrush)window.FindResource("Ui.Brush." + key)).Color;
        Assert.Equal((Colors.Yellow, Color.FromRgb(0xDE, 0xD9, 0xDB)), (Get("SelectedRow"), Get("Selected")));
        ThemeManager.Apply(window, ThemeManager.Workbench, Colors.Teal);
        Assert.Equal(Get("Selected"), Get("SelectedRow"));
        ThemeManager.Apply(window, ThemeManager.ModernLight);
        Assert.Equal(Get("Selected"), Get("SelectedRow"));
    });

    [Fact]
    public void A_palette_without_a_color_for_rows_uses_that_of_lists() => Wpf.Run(window =>
    {
        var old = new ResourceDictionary { ["Ui.Brush.Selected"] = Brushes.Teal };
        Assert.Equal(Brushes.Teal, ThemeResources.OverPalette(null, old)["Ui.Brush.SelectedRow"]);
        old["Ui.Brush.SelectedRow"] = Brushes.Yellow;
        Assert.Empty(ThemeResources.OverPalette(null, old));
    });

    [Fact]
    public void In_the_control_room_only_warnings_and_alarms_have_a_strong_color() => Wpf.Run(window =>
    {
        ThemeManager.Apply(window, ThemeManager.ControlRoom);
        int Strength(string key)
        {
            var color = ((SolidColorBrush)window.FindResource("Ui.Brush." + key)).Color;
            return Math.Max(color.R, Math.Max(color.G, color.B)) - Math.Min(color.R, Math.Min(color.G, color.B));
        }
        foreach (var key in new[] { "Signal.Warning", "Signal.Danger" }) Assert.True(Strength(key) > 180, key);
        foreach (var key in new[] { "Signal.Success", "Success", "Accent", "AccentText", "DangerFill" }) Assert.True(Strength(key) < 70, key);
        foreach (var key in AccentPalette.Surfaces.Concat(["Control", "Track", "Device", "Desk"])) Assert.True(Strength(key) < 12, key);
    });

    [Fact]
    public void Starship_has_solid_buttons_and_quiet_toggles() => Wpf.Run(window =>
    {
        ThemeManager.Apply(window, ThemeManager.Starship);
        var (button, ghost, toggle) = (new Button { Content = "Save" }, new Button { Content = "Fit" }, new ToggleButton { Content = "Snap" });
        ghost.SetResourceReference(FrameworkElement.StyleProperty, "Ui.Button.Ghost");
        window.Content = new StackPanel { Children = { button, ghost, toggle } };
        Wpf.Settle();
        Color Get(string k) => ((SolidColorBrush)window.FindResource("Ui.Brush." + k)).Color;
        Color Of(Brush brush) => ((SolidColorBrush)brush).Color;
        Assert.Equal((Get("Button"), Get("ButtonText")), (Of(button.Background), Of(button.Foreground)));
        Assert.Equal(Get("Text"), Of(ghost.Foreground));
        Assert.Equal((Get("Control"), Get("Text")), (Of(toggle.Background), Of(toggle.Foreground)));
        // The lines of symbols and an orange wire must not look the same.
        var (line, wire) = (Get("TextSecondary"), Get("Wire.OG"));
        Assert.True(Math.Abs(line.B - wire.B) > 90, "Symbols look like orange wires");
        Assert.True(Get("Signal.Warning").G - Get("AccentText").G > 60, "A normal reading looks like a warning");
    });

    // Only high contrast has it: elsewhere a shadow and other surfaces set a window apart.
    [Theory]
    [MemberData(nameof(ThemeNames))]
    public void Only_a_high_contrast_theme_draws_an_edge_around_windows(string theme) => Wpf.Run(window =>
    {
        var resources = new ThemeResources { Theme = theme };
        var isHighContrast = theme == ThemeManager.HighContrastDark;
        Assert.Equal(isHighContrast, resources["Ui.IsHighContrast"]);
        Assert.Equal(isHighContrast ? 255 : 0, ((SolidColorBrush)resources["Ui.Brush.WindowEdge"]).Color.A);
    });

    [Theory]
    [MemberData(nameof(ThemeNames))]
    public void Text_is_readable_on_device_boxes_buttons_and_the_title_bar(string theme) => Wpf.Run(window =>
    {
        ThemeManager.Apply(window, theme);
        Color Get(string k) => ((SolidColorBrush)window.FindResource("Ui.Brush." + k)).Color;
        foreach (var key in new[] { "Text", "TextSecondary", "TextMuted" })
            Assert.True(AccentPalette.Contrast(Get(key), Get("Device")) >= 4.5, $"{key} on Device");
        foreach (var (text, fill) in new[] { ("ButtonText", "Button"), ("OnAccent", "Accent"), ("OnDanger", "DangerFill") })
            Assert.True(AccentPalette.Contrast(Get(text), Get(fill)) >= 4.5, $"{text} on {fill}");
        var bar = Get("TitleBar").A == 0 ? Get("Window") : Get("TitleBar");
        Assert.True(AccentPalette.Contrast(Get("TitleBarText"), bar) >= 4.5);
        if (window.FindResource("Ui.TitleBar.Theme") is not string { Length: > 0 } content) return;
        ThemeManager.Apply(window, content);
        foreach (var key in new[] { "Text", "TextSecondary", "TextMuted" }) Assert.True(AccentPalette.Contrast(Get(key), bar) >= 4.5, $"{key} in the title bar");
    });

    [Fact]
    public void What_an_app_puts_in_a_dark_title_bar_gets_light_text_until_the_theme_changes() => Wpf.Run(owner =>
    {
        var words = new TextBlock { Text = "Not connected" };
        words.SetResourceReference(TextBlock.ForegroundProperty, "Ui.Brush.TextMuted");
        var page = new TextBlock { Text = "Page" };
        page.SetResourceReference(TextBlock.ForegroundProperty, "Ui.Brush.TextMuted");
        var window = new UiWindow { Owner = owner, ShowActivated = false, ShowInTaskbar = false, Width = 400, Height = 200, TitleBarContent = words, Content = page };
        ThemeManager.Apply(window, ThemeManager.Workbench);
        window.Show();
        try
        {
            static Color Muted(string theme) => ((SolidColorBrush)new ThemeResources { Theme = theme }["Ui.Brush.TextMuted"]).Color;
            void Check(string title, string content)
            {
                Wpf.Settle();
                Assert.Equal(Muted(title), ((SolidColorBrush)words.Foreground).Color);
                Assert.Equal(Muted(content), ((SolidColorBrush)page.Foreground).Color);
            }
            Check(ThemeManager.HighContrastDark, ThemeManager.Workbench);
            ThemeManager.Apply(window, ThemeManager.ModernLight);
            Check(ThemeManager.ModernLight, ThemeManager.ModernLight);
            ThemeManager.Apply(window, ThemeManager.Workbench);
            Check(ThemeManager.HighContrastDark, ThemeManager.Workbench);
        }
        finally { window.Close(); }
    });

    [Fact]
    public void Switching_the_theme_updates_live_controls_and_keeps_the_accent_it_is_given() => Wpf.Run(window =>
    {
        var field = new UiTextField { Label = "Name", Text = "x" };
        window.Content = field;
        Wpf.Settle();
        Color Text() => ((SolidColorBrush)field.Foreground).Color;
        var dark = Text();
        ThemeManager.Apply(window, ThemeManager.ModernLight, Colors.Teal);
        Wpf.Settle();
        Assert.Equal(((SolidColorBrush)window.FindResource("Ui.Brush.Text")).Color, Text());
        Assert.NotEqual(dark, Text());
        Assert.Equal(Colors.Teal, ((SolidColorBrush)window.FindResource("Ui.Brush.Accent")).Color);
        ThemeManager.Apply(window, ThemeManager.ModernDark);
        Wpf.Settle();
        Assert.Equal(dark, Text());
    });

    private sealed class Sheet : UiZoomSurface
    {
        protected override Size? FitSize => new Size(100, 100);
        protected override void DrawContent(DrawingContext context, DrawingPalette palette) => context.DrawRectangle(palette.Plate, new Pen(palette.Accent, 1), new Rect(0, 0, 100, 100));
    }

    [Fact]
    public void Drawings_are_painted_again_when_the_theme_or_the_accent_changes() => Wpf.Run(window =>
    {
        var sheet = new Sheet { Width = 200, Height = 200 };
        var plate = new UiPanelLayout { Layout = new PanelLayout(), Width = 200, Height = 200 };
        window.Content = new StackPanel { Children = { sheet, plate } };
        static IEnumerable<Color> Colors(Drawing? drawing) => drawing switch
        {
            DrawingGroup group => group.Children.SelectMany(Colors),
            GeometryDrawing shape => new[] { shape.Brush, shape.Pen?.Brush }.OfType<SolidColorBrush>().Select(b => b.Color),
            _ => [],
        };
        void Check(string when)
        {
            Wpf.Settle();
            Color Get(string k) => ((SolidColorBrush)window.FindResource("Ui.Brush." + k)).Color;
            Assert.Contains(Get("Surface"), Colors(VisualTreeHelper.GetDrawing(sheet)));
            Assert.Contains(Get("AccentText"), Colors(VisualTreeHelper.GetDrawing(sheet)));
            Assert.True(Colors(VisualTreeHelper.GetDrawing(plate)).Contains(Get("Surface")), when);
        }
        Check("at the start");
        ThemeManager.Apply(window, ThemeManager.ControlRoom);
        Check("another theme");
        ThemeManager.Apply(window, ThemeManager.ControlRoom, System.Windows.Media.Colors.Teal);
        Check("an accent");
        ThemeManager.Apply(window, ThemeManager.HighContrastDark);
        Check("back to the accent of a theme");
    });

    [Fact]
    public void Accent_updates_live_controls_and_clearing_it_restores_the_theme() => Wpf.Run(window =>
    {
        var button = new Button();
        button.SetResourceReference(FrameworkElement.StyleProperty, "Ui.Button.Primary");
        window.Content = button;
        Wpf.Settle();
        Color Fill() => ((SolidColorBrush)button.Background).Color;
        var original = Fill();
        var amber = Color.FromRgb(0xE0, 0x9A, 0x2B);
        ThemeManager.Apply(window, ThemeManager.ModernDark, amber);
        Assert.Equal(amber, Fill());
        Assert.Equal(Colors.Black, ((SolidColorBrush)button.Foreground).Color);
        ThemeManager.Apply(window, ThemeManager.ModernDark);
        Assert.Equal(original, Fill());
    });

    [Fact]
    public void A_report_in_the_print_theme_is_black_on_white_inside_a_dark_window() => Wpf.Run(window =>
    {
        window.Foreground = Brushes.White;
        var text = new TextBlock { Text = "Total" };
        var own = new TextBlock { Text = "Note", Foreground = Brushes.Red };
        var button = new Button { Content = "OK" };
        var report = new StackPanel { Children = { text, own, button } };
        var outside = new TextBlock { Text = "App" };
        window.Content = new StackPanel { Children = { outside, report } };
        ThemeManager.SetTheme(report, ThemeManager.Print);
        Wpf.Settle();
        static Color Of(Brush brush) => ((SolidColorBrush)brush).Color;
        Assert.Equal(Colors.Black, Of(text.Foreground));
        Assert.Equal(Colors.Black, Of(button.Foreground));
        Assert.Equal(Colors.Red, Of(own.Foreground));
        Assert.Equal(12, text.FontSize);
        Assert.Equal(Colors.White, Of((Brush)report.FindResource("Ui.Brush.Surface")));
        Assert.Equal(Colors.White, Of(outside.Foreground));

        ThemeManager.SetTheme(report, null);
        Wpf.Settle();
        Assert.Equal(Colors.White, Of(text.Foreground));
    });

    [Fact]
    public void Theming_an_element_keeps_its_own_text_color() => Wpf.Run(window =>
    {
        var panel = new StackPanel();
        System.Windows.Documents.TextElement.SetForeground(panel, Brushes.Red);
        window.Content = panel;
        ThemeManager.SetTheme(panel, ThemeManager.Print);
        ThemeManager.SetTheme(panel, null);
        Assert.Same(Brushes.Red, System.Windows.Documents.TextElement.GetForeground(panel));
    });

    [Fact]
    public void Unknown_theme_names_the_registered_ones()
    {
        var error = Assert.Throws<ArgumentException>(() => ThemeManager.Get("Nope"));
        Assert.Contains(ThemeManager.ModernDark, error.Message);
    }

    [Fact]
    public void Styles_only_ask_for_brushes_that_exist() => Wpf.Run(window =>
    {
        var asked = Directory.GetFiles(Path.Combine(DocsTests.Root, "src"), "*.xaml", SearchOption.AllDirectories).Where(f => !f.Contains(@"\obj\") && !f.Contains(@"\bin\"))
            .SelectMany(f => System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f), @"Resource (Ui\.Brush\.[\w.]+)}").Select(m => (File: Path.GetFileName(f), Key: m.Groups[1].Value))).Distinct().ToList();
        Assert.True(asked.Count > 100);
        Assert.DoesNotContain(asked, a => window.TryFindResource(a.Key) is null);
    });

    [Fact]
    public void Every_custom_control_gets_a_template() => Wpf.Run(window =>
    {
        var panel = new StackPanel();
        foreach (var type in typeof(UiTextField).Assembly.GetExportedTypes().Concat(typeof(UILibrary.Pdf.UiPdfViewer).Assembly.GetExportedTypes())
            .Where(t => t.IsSubclassOf(typeof(Control)) && !t.IsAbstract && !t.IsSubclassOf(typeof(Window))))
            panel.Children.Add((Control)Activator.CreateInstance(type)!);
        window.Content = panel;
        Wpf.Settle();
        Assert.True(panel.Children.Count >= 10);
        foreach (Control control in panel.Children) Assert.NotNull(control.Template);
    });
}
