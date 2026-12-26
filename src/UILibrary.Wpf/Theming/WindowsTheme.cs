using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;

namespace UILibrary.Wpf.Theming;

/// <summary>Tells the themes that follow Windows when the user changes its colors.</summary>
internal static class WindowsTheme
{
    private static readonly List<(WeakReference<ThemeResources> Resources, Dispatcher Dispatcher)> Followers = [];
    private static bool _listens;

    /// <summary>Tests put something else here.</summary>
    internal static Func<(bool IsDark, bool IsHighContrast)> Read { get; set; } = ReadWindows;

    private static (bool, bool) ReadWindows()
    {
        // Windows has no such value before version 1809, and there it is light.
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return (key?.GetValue("AppsUseLightTheme") is 0, SystemParameters.HighContrast);
    }

    /// <summary>Weak, so that a window with a theme of its own can go.</summary>
    public static void Follow(ThemeResources resources)
    {
        lock (Followers)
        {
            Followers.RemoveAll(f => !f.Resources.TryGetTarget(out var other) || ReferenceEquals(other, resources));
            Followers.Add((new(resources), Dispatcher.CurrentDispatcher));
            if (_listens) return;
            _listens = true;
            SystemEvents.UserPreferenceChanged += (_, e) => { if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.Accessibility or UserPreferenceCategory.VisualStyle) Tell(); };
        }
    }

    /// <summary>Windows says this on a thread of its own, or on that of the first window.</summary>
    internal static void Tell()
    {
        lock (Followers)
        {
            Followers.RemoveAll(f => !f.Resources.TryGetTarget(out _) || f.Dispatcher.HasShutdownStarted);
            foreach (var (resources, dispatcher) in Followers)
                dispatcher.BeginInvoke(() => { if (resources.TryGetTarget(out var alive)) alive.Match(); });
        }
    }
}
