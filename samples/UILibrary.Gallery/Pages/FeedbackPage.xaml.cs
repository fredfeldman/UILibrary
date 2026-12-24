using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using UILibrary.Wpf.Controls;

namespace UILibrary.Gallery.Pages;

public partial class FeedbackPage : UserControl
{
    public FeedbackPage() => InitializeComponent();

    private async void OnImport(object sender, RoutedEventArgs e)
    {
        using var stop = new CancellationTokenSource();
        Cover.CancelCommand = new CancelImport(stop);
        (Cover.Message, Cover.Progress, Cover.IsBusy) = ("Reading sheets", 0, true);
        try
        {
            for (var i = 1; i <= 50; i++)
            {
                await Task.Delay(80, stop.Token);
                Cover.Progress = i * 2;
            }
            Messages.Show("12 sheets were read.", Tone.Success, "Import finished");
        }
        catch (OperationCanceledException) { Messages.Show("Import cancelled"); }
        finally { (Cover.IsBusy, Cover.Progress, Cover.CancelCommand) = (false, null, null); }
    }

    private async void OnCheck(object sender, RoutedEventArgs e)
    {
        (Cover.Message, Cover.IsBusy) = ("Checking the drawings", true);
        await Task.Delay(2000);
        Cover.IsBusy = false;
    }

    private async void OnSave(object sender, RoutedEventArgs e)
    {
        Cover.IsBusy = true;
        await Task.Delay(100);
        Cover.IsBusy = false;
        Messages.Show("Pump panel is saved.", Tone.Success);
    }

    internal void OnMessage(object? sender, RoutedEventArgs? e) =>
        UiMessage.Show(this, "The controller at 192.168.1.40 does not answer.\n\nCheck its cable and its address, then connect again.", "No connection", Tone.Warning);

    internal void OnSaveQuestion(object? sender, RoutedEventArgs? e)
    {
        string[] buttons = ["Save", "Do not save", "Cancel"];
        Answer.Text = buttons[UiMessage.Ask(this, "Save the changes to Pump panel?", "UILibrary Gallery", buttons)] + " was chosen.";
    }

    internal void OnRemove(object? sender, RoutedEventArgs? e) =>
        Answer.Text = UiMessage.Confirm(this, "Remove the sheet \"Motor control\" with its 14 devices?\n\nThis cannot be undone.", "UILibrary Gallery", "Remove sheet", tone: Tone.Danger)
            ? "The sheet would be gone." : "The sheet is kept.";

    internal void OnInformation(object? sender, RoutedEventArgs? e) => Messages.Show("A new version of the device library is there.", Tone.Accent);
    internal void OnWarning(object? sender, RoutedEventArgs? e) => Messages.Show("Two wires have no number.", Tone.Warning, "Sheet 4");
    internal void OnError(object? sender, RoutedEventArgs? e) => Messages.Show("The controller at 10.0.12.7 does not answer. The values are from the last reading.", Tone.Danger, "No connection");
    internal void OnUndo(object? sender, RoutedEventArgs? e) => Messages.Show("Contactor -K1 is deleted.", actionText: "Undo", action: () => Messages.Show("Contactor -K1 is back.", Tone.Success));

    internal sealed class CancelImport(CancellationTokenSource stop) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => stop.Cancel();
    }
}
