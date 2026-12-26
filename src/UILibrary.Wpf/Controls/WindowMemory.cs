using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace UILibrary.Wpf.Controls;

/// <summary>
/// Opens a window where the user left it: <c>&lt;Window ui:WindowMemory.Name="Main"&gt;</c>. It remembers the place, the size and whether the window filled the screen.
/// A place on a screen that is not there any more is moved to one that is.
/// </summary>
public static class WindowMemory
{
    private const int Hidden = 0, ShownMinimized = 2, ShownMaximized = 3, RestoresToMaximized = 2, Nearest = 2;

    public static readonly DependencyProperty NameProperty = DependencyProperty.RegisterAttached("Name", typeof(string), typeof(WindowMemory), new PropertyMetadata(null, OnNameChanged));

    /// <summary>What the place is stored under. Each window that is to have a place of its own needs another name. Set it before the window opens.</summary>
    public static void SetName(Window window, string? value) => window.SetValue(NameProperty, value);
    public static string? GetName(Window window) => (string?)window.GetValue(NameProperty);

    /// <summary>Where the places are stored, one small file for each name. By default in the local data of the user, in a folder with the name of the app.</summary>
    public static string Folder { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Assembly.GetEntryAssembly()?.GetName().Name ?? "UILibrary", "Windows");

    private static void OnNameChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Window window || DesignerProperties.GetIsInDesignMode(d)) return;
        window.SourceInitialized -= OnOpening;
        window.Closing -= OnClosing;
        if (e.NewValue is not string { Length: > 0 }) return;
        window.SourceInitialized += OnOpening;
        window.Closing += OnClosing;
    }

    private static string FileOf(Window window) => Path.Combine(Folder, string.Join('_', GetName(window)!.Split(Path.GetInvalidFileNameChars())) + ".txt");

    private static void OnOpening(object? sender, EventArgs e)
    {
        // Without the file, or when it cannot be read, the window opens where the app wants it.
        try { if (File.Exists(FileOf((Window)sender!))) SetPlace((Window)sender!, File.ReadAllText(FileOf((Window)sender!))); }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException) { }
    }

    private static void OnClosing(object? sender, CancelEventArgs e)
    {
        if (GetPlace((Window)sender!) is not { } place) return;
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FileOf((Window)sender!), place);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>The place of a window as a short text, for an app that stores it with its own settings. Null while the window is not open.</summary>
    public static string? GetPlace(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        var place = new Placement { Length = Marshal.SizeOf<Placement>() };
        if (new WindowInteropHelper(window).Handle is var handle && handle == 0 || !GetWindowPlacement(handle, ref place)) return null;
        var fills = place.Show == ShownMaximized || place.Show == ShownMinimized && (place.Flags & RestoresToMaximized) != 0;
        var box = place.Normal;
        return string.Create(CultureInfo.InvariantCulture, $"{box.Left} {box.Top} {box.Right - box.Left} {box.Bottom - box.Top}{(fills ? " max" : "")}");
    }

    /// <summary>Puts a window where <see cref="GetPlace"/> said. Do it in <c>OnSourceInitialized</c> or later. False when the text says nothing.</summary>
    /// <remarks>A window that the user cannot resize keeps its own size.</remarks>
    public static bool SetPlace(Window window, string? place)
    {
        ArgumentNullException.ThrowIfNull(window);
        var parts = place?.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
        var numbers = new int[4];
        for (var i = 0; i < 4; i++) if (i >= parts.Length || !int.TryParse(parts[i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out numbers[i]) || Math.Abs((long)numbers[i]) > 100_000) return false;
        var handle = new WindowInteropHelper(window).Handle;
        var now = new Placement { Length = Marshal.SizeOf<Placement>() };
        if (numbers[2] <= 0 || numbers[3] <= 0 || handle == 0 || !GetWindowPlacement(handle, ref now)) return false;
        var canResize = window.ResizeMode is ResizeMode.CanResize or ResizeMode.CanResizeWithGrip;
        if (!canResize) (numbers[2], numbers[3]) = (now.Normal.Right - now.Normal.Left, now.Normal.Bottom - now.Normal.Top);
        else window.SetCurrentValue(Window.SizeToContentProperty, SizeToContent.Manual);

        var box = OnScreen(new Box { Left = numbers[0], Top = numbers[1], Right = numbers[0] + numbers[2], Bottom = numbers[1] + numbers[3] });
        var isOpen = window.IsVisible;
        var wanted = new Placement { Length = now.Length, Show = isOpen ? now.Show : Hidden, Normal = box };
        // On a screen of another scale, Windows changes the size on the way there. The second time the window is there already.
        SetWindowPlacement(handle, ref wanted);
        SetWindowPlacement(handle, ref wanted);
        if (canResize) window.SetCurrentValue(Window.WindowStateProperty, parts.Length > 4 && parts[4] == "max" ? WindowState.Maximized : WindowState.Normal);
        return true;
    }

    /// <summary>Not larger than the screen, and with its title where the mouse can take it.</summary>
    private static Box OnScreen(Box box)
    {
        var screen = new Screen { Length = Marshal.SizeOf<Screen>() };
        if (!GetMonitorInfo(MonitorFromRect(ref box, Nearest), ref screen)) return box;
        return Fit(box, screen.Work);
    }

    internal static Box Fit(Box box, Box work)
    {
        var (width, height) = (Math.Min(box.Right - box.Left, work.Right - work.Left), Math.Min(box.Bottom - box.Top, work.Bottom - work.Top));
        const int least = 120, title = 40;
        var left = Math.Clamp(box.Left, Math.Min(work.Left - width + least, work.Left), Math.Max(work.Right - least, work.Left));
        var top = Math.Clamp(box.Top, work.Top, Math.Max(work.Bottom - title, work.Top));
        return new Box { Left = left, Top = top, Right = left + width, Bottom = top + height };
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Box { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Placement { public int Length, Flags, Show, MinX, MinY, MaxX, MaxY; public Box Normal; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Screen { public int Length; public Box All, Work; public int Flags; }

    [DllImport("user32.dll")]
    private static extern bool GetWindowPlacement(IntPtr window, ref Placement placement);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPlacement(IntPtr window, ref Placement placement);
    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromRect(ref Box box, int otherwise);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetMonitorInfoW")]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref Screen info);
}
