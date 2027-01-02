using System.Windows;

namespace UILibrary.Gallery;

public partial class App : Application
{
    // Before the first control. The pictures for the documentation are in English.
    public App() => UILibrary.Wpf.UiTexts.Load("Texts", Environment.GetCommandLineArgs() switch { [_, "--snapshot", _, _, var language, ..] => language, [_, "--snapshot", ..] => "en", _ => null });

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var window = new MainWindow();
        // "--snapshot <folder> [theme] [language]" renders every page to PNG files and exits.
        if (e.Args is ["--snapshot", var folder, .. var options])
        {
            if (options is [var theme, ..]) window.Themes.SelectedItem = UILibrary.Wpf.Theming.ThemeManager.Get(theme);
            var code = 0;
            try { await Snapshots.RenderAsync(window, folder); }
            catch (Exception error)
            {
                System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "error.txt"), error.ToString());
                code = 1;
            }
            Shutdown(code);
            return;
        }
        UILibrary.Wpf.Controls.WindowMemory.SetName(window, "Main");
        window.Show();
    }
}
