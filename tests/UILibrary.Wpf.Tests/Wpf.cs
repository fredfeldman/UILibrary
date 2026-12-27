using System.Diagnostics;
using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using UILibrary.Wpf.Theming;

namespace UILibrary.Wpf.Tests;

/// <summary>Runs test code on an STA thread with a themed window, and fails on WPF binding errors.</summary>
internal static class Wpf
{
    public static void Run(Action<Window> test)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
                _ = System.IO.Packaging.PackUriHelper.UriSchemePack; // registers pack:// without an Application
                var errors = new ErrorListener();
                PresentationTraceSources.Refresh();
                PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Error;
                PresentationTraceSources.DataBindingSource.Listeners.Add(errors);
                var window = new Window { Left = -10000, Width = 1000, Height = 600, ShowActivated = false, ShowInTaskbar = false };
                ThemeManager.Apply(window, ThemeManager.ModernDark);
                window.Show();
                Settle();
                try { test(window); Settle(); }
                finally
                {
                    window.Close();
                    PresentationTraceSources.DataBindingSource.Listeners.Remove(errors);
                }
                if (errors.Messages.Count > 0) Assert.Fail(string.Join("\n", errors.Messages.Distinct()));
            }
            catch (Exception e) { failure = e; }
            finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) ExceptionDispatchInfo.Throw(failure);
    }

    public static void Settle()
    {
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.SystemIdle);
        // Somebody may type while the tests run, and a test window can get those keys. A held space bar pans a drawing.
        SetKeyboardState(new byte[256]);
    }

    /// <summary>For this thread only. The keyboard itself does not change.</summary>
    [DllImport("user32.dll")]
    internal static extern bool SetKeyboardState(byte[] keys);

    public static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var inner in Descendants(child)) yield return inner;
        }
    }

    private sealed class ErrorListener : TraceListener
    {
        public List<string> Messages { get; } = [];
        public override void Write(string? message) { }
        public override void WriteLine(string? message) => Messages.Add(message ?? "");
    }
}
