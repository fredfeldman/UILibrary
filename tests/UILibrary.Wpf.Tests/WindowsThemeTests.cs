using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Theming;

namespace UILibrary.Wpf.Tests;

/// <summary>What the library takes from Windows and remembers between two starts.</summary>
public sealed class WindowsThemeTests : IDisposable
{
    private readonly Func<(bool, bool)> _read = WindowsTheme.Read;
    private readonly string _before = WindowMemory.Folder, _folder = Directory.CreateTempSubdirectory("uilibrary-window-").FullName;

    public void Dispose()
    {
        (WindowsTheme.Read, WindowMemory.Folder) = (_read, _before);
        Directory.Delete(_folder, true);
    }

    private static void Change(bool isDark, bool isHighContrast = false)
    {
        WindowsTheme.Read = () => (isDark, isHighContrast);
        WindowsTheme.Tell();
        Wpf.Settle();
    }

    [Fact]
    public void A_theme_changes_with_windows() => Wpf.Run(window =>
    {
        Change(true);
        Assert.True(ThemeManager.IsWindowsDark);
        ThemeManager.FollowWindows(window, ThemeManager.Paper, ThemeManager.Spectrum, ThemeManager.HighContrastDark, Colors.Teal);
        var theme = window.Resources.MergedDictionaries.OfType<ThemeResources>().Single();
        Assert.Equal((ThemeManager.Spectrum, true), (theme.Theme, theme.FollowsWindows));
        Change(false);
        Assert.Equal((ThemeManager.Paper, Colors.Teal), (theme.Theme, theme.Accent));
        Change(false, true);
        Assert.Equal(ThemeManager.HighContrastDark, theme.Theme);
        // A window beside it goes along.
        var copy = theme.Copy();
        Change(true);
        Assert.Equal((ThemeManager.Spectrum, ThemeManager.Spectrum), (theme.Theme, copy.Theme));
        ThemeManager.Apply(window, ThemeManager.Spectrum); // the same one, but for good
        Change(false);
        Assert.Equal((ThemeManager.Spectrum, false, ThemeManager.Paper), (theme.Theme, theme.FollowsWindows, copy.Theme));
        Assert.Throws<ArgumentException>(() => ThemeManager.FollowWindows(window, "None"));
    });

    [Fact]
    public void A_theme_from_xaml_follows_in_any_order() => Wpf.Run(_ =>
    {
        Change(false);
        const string names = "xmlns:ui='urn:uilibrary:wpf' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'";
        foreach (var order in new[] { "LightTheme='Bridge' DarkTheme='Hologram'", "DarkTheme='Hologram' LightTheme='Bridge'" })
        {
            var theme = (ThemeResources)System.Windows.Markup.XamlReader.Parse($"<ui:ThemeResources {names} {order} />");
            Assert.Equal(ThemeManager.Bridge, theme.Theme);
            Change(true);
            Assert.Equal(ThemeManager.Hologram, theme.Theme);
            Change(false);
        }
    });

    [Fact]
    public void Following_does_not_keep_a_window() => Wpf.Run(_ =>
    {
        var weak = Make();
        for (var i = 0; i < 5 && weak.IsAlive; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); }
        Assert.False(weak.IsAlive);
        Change(true);

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static WeakReference Make()
        {
            var border = new Border();
            ThemeManager.FollowWindows(border);
            return new WeakReference(border.Resources.MergedDictionaries[0]);
        }
    });

    private Window Open(string? name = "Main", Action<Window>? set = null)
    {
        WindowMemory.Folder = Path.Combine(_folder, "new");
        var window = new Window { Width = 400, Height = 300, ShowInTaskbar = false, ShowActivated = false, WindowStartupLocation = WindowStartupLocation.CenterScreen };
        WindowMemory.SetName(window, name);
        set?.Invoke(window);
        window.Show();
        Wpf.Settle();
        return window;
    }

    [Fact]
    public void A_window_opens_where_it_was_left() => Wpf.Run(_ =>
    {
        var window = Open("Main: 1/2");
        (window.Left, window.Top, window.Width, window.Height) = (60, 70, 500, 350);
        Wpf.Settle();
        window.Close();
        Assert.Single(Directory.GetFiles(WindowMemory.Folder));

        window = Open("Main: 1/2");
        Assert.Equal((60d, 70d, 500d, 350d), (window.Left, window.Top, window.ActualWidth, window.ActualHeight));
        window.WindowState = WindowState.Maximized;
        Wpf.Settle();
        window.WindowState = WindowState.Minimized;
        Wpf.Settle();
        window.Close();

        window = Open("Main: 1/2");
        Assert.Equal(WindowState.Maximized, window.WindowState);
        window.WindowState = WindowState.Normal;
        Wpf.Settle();
        Assert.Equal((60d, 70d, 500d, 350d), (window.Left, window.Top, window.ActualWidth, window.ActualHeight));
        window.Close();

        // One of a fixed size takes the place only.
        window = Open("Main: 1/2", w => w.ResizeMode = ResizeMode.NoResize);
        Assert.Equal((60d, 70d, 400d, 300d), (window.Left, window.Top, window.ActualWidth, window.ActualHeight));
        window.Close();
        window = Open("Other");
        Assert.Equal(400, window.ActualWidth);
        window.Close();
    });

    [Fact]
    public void A_place_that_is_no_good_is_not_taken() => Wpf.Run(_ =>
    {
        var window = Open(null);
        var before = WindowMemory.GetPlace(window);
        foreach (var bad in new[] { null, "", "1 2 3", "a b c d", "1 2 -3 4", "1 2 3 99999999" }) Assert.False(WindowMemory.SetPlace(window, bad));
        Assert.Equal(before, WindowMemory.GetPlace(window));
        Assert.True(WindowMemory.SetPlace(window, "-50000 -50000 500 350")); // a screen that is gone
        Wpf.Settle();
        Assert.True(window.Top >= SystemParameters.VirtualScreenTop && window.Left + 500 > SystemParameters.VirtualScreenLeft);
        window.Close();
        Assert.Null(WindowMemory.GetPlace(new Window()));
        Assert.False(Directory.Exists(WindowMemory.Folder));
    });

    [Theory]
    [InlineData(100, 100, 400, 300, 100, 100, 400, 300)]
    [InlineData(990, 700, 400, 300, 880, 700, 400, 300)]
    [InlineData(-900, -20, 400, 300, -280, 0, 400, 300)]
    [InlineData(5, 790, 4000, 3000, 5, 760, 1000, 800)]
    public void A_window_stays_within_reach(int x, int y, int width, int height, int left, int top, int wide, int high)
    {
        var box = WindowMemory.Fit(new() { Left = x, Top = y, Right = x + width, Bottom = y + height }, new() { Right = 1000, Bottom = 800 });
        Assert.Equal((left, top, wide, high), (box.Left, box.Top, box.Right - box.Left, box.Bottom - box.Top));
    }
}
