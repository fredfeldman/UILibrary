using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Wpf.Tests;

public class OperatorTests
{
    private sealed class Machine : System.ComponentModel.INotifyPropertyChanged
    {
        private double _setpoint = 50;
        public int Writes;
        public double Setpoint { get => _setpoint; set { _setpoint = value; Writes++; PropertyChanged?.Invoke(this, new(nameof(Setpoint))); } }
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    }

    private static T Show<T>(Window window, T control, double width = 400, double height = 90) where T : FrameworkElement
    {
        (control.Width, control.Height) = (width, height);
        window.Content = control;
        Wpf.Settle();
        return control;
    }

    private static void Press(UIElement element, Key key) => element.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(element)!, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
    private static void LetGo(UIElement element, Key key) => element.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(element)!, 0, key) { RoutedEvent = Keyboard.KeyUpEvent });

    private static void Wait(int milliseconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    // ---- The setpoint scale ----

    [Fact]
    public void A_drag_gives_the_machine_one_new_setpoint_when_it_ends() => Wpf.Run(window =>
    {
        foreach (var orientation in Enum.GetValues<Orientation>())
        {
            var machine = new Machine();
            var scale = new UiSetpointScale { Orientation = orientation, LowLimit = 20, HighLimit = 80, Value = 45, Step = 0.5 };
            scale.SetBinding(UiGauge.SetpointProperty, new Binding(nameof(Machine.Setpoint)) { Source = machine });
            Show(window, scale, 400, orientation == Orientation.Vertical ? 300 : 90);
            Point At(double value) => orientation == Orientation.Vertical ? new(scale.Body.X + 3, scale.Body.Bottom - value / 100 * scale.Body.Height) : new(scale.Body.X + value / 100 * scale.Body.Width, scale.Body.Y + 3);

            Assert.False(scale.StartDrag(At(35))); // a click beside the marks does nothing
            Assert.True(scale.StartDrag(At(50)));
            foreach (var to in new[] { 52, 57, 63 }) { scale.DragTo(At(to)); Wpf.Settle(); }
            Assert.Equal((50, 0), (machine.Setpoint, machine.Writes));
            scale.EndDrag(true);
            Assert.Equal((63, 1), (machine.Setpoint, machine.Writes));

            scale.StartDrag(At(63));
            scale.DragTo(At(30));
            Press(scale, Key.Escape);
            Assert.Equal((63, 1), (machine.Setpoint, machine.Writes));

            scale.StartDrag(At(63));
            scale.DragTo(At(99)); // not above the high limit
            scale.EndDrag(true);
            Assert.Equal(80, machine.Setpoint);
            // On top of each other, the setpoint comes first. Then the limit is free, and cannot go below the setpoint.
            scale.StartDrag(At(80));
            scale.DragTo(At(60));
            scale.EndDrag(true);
            scale.StartDrag(At(80));
            scale.DragTo(At(10));
            scale.EndDrag(true);
            Assert.Equal((60, 60, 20), (machine.Setpoint, scale.HighLimit, scale.LowLimit));

            scale.IsReadOnly = true;
            Assert.False(scale.StartDrag(At(60)));
            Press(scale, Key.Up);
            Assert.Equal(60, machine.Setpoint);
        }
    });

    [Fact]
    public void Keys_and_assistive_tools_change_the_setpoint_and_the_limits() => Wpf.Run(window =>
    {
        var scale = Show(window, new UiSetpointScale { Setpoint = 0.2, Maximum = 1, Step = 0.1, HighLimit = 0.8, Value = 0.5, Unit = "bar" });
        Press(scale, Key.Up);
        Assert.Equal(0.3, scale.Setpoint); // not 0.30000000000000004
        Press(scale, Key.PageUp);
        Assert.Equal(0.8, scale.Setpoint);
        Press(scale, Key.Down);
        Press(scale, Key.H);
        Press(scale, Key.Up);
        Assert.Equal((0.7, 0.9), (scale.Setpoint, scale.HighLimit));
        Press(scale, Key.L);
        Press(scale, Key.Up);
        Assert.True(double.IsNaN(scale.LowLimit)); // there is none
        var range = (IRangeValueProvider)UIElementAutomationPeer.CreatePeerForElement(scale).GetPattern(PatternInterface.RangeValue);
        range.SetValue(0.42);
        Assert.Equal(0.4, range.Value);
        Assert.Equal("0.5 bar, setpoint 0.4 bar, high limit 0.9 bar", scale.Description);
        scale.Value = 0.95;
        Assert.Equal((Tone.Danger, "Above the limit"), (scale.Tone, scale.StateText));
    });

    // ---- The faceplate ----

    [Fact]
    public void In_auto_the_output_belongs_to_the_controller_and_in_manual_to_the_operator() => Wpf.Run(window =>
    {
        var plate = Show(window, new UiFaceplate { Label = "Loop", Measured = 21.5, Setpoint = 20, Output = 40, Unit = "°C", Maximum = 50, HighLimit = 30 }, 330, 480);
        var scales = Wpf.Descendants(plate).OfType<UiSetpointScale>().ToArray();
        var fields = Wpf.Descendants(plate).OfType<UiNumericField>().ToArray();
        var buttons = Wpf.Descendants(plate).OfType<ToggleButton>().ToArray();
        Assert.Equal((2, 2, 2), (scales.Length, fields.Length, buttons.Length));
        Assert.Equal("+1.5 °C", plate.DeviationText);
        Assert.Equal((false, true, true), (scales[0].IsReadOnly, scales[1].IsReadOnly, fields.Single(f => f.Label == "Output").IsReadOnly));

        plate.Output = 55; // the controller
        plate.Measured = 18;
        Assert.Equal((55, 18, "−2.0 °C"), (scales[1].Value, scales[0].Value, plate.DeviationText));
        Click(buttons.Single(b => (string)b.Content == "Manual"));
        Assert.Equal((ControllerMode.Manual, false, 55), (plate.Mode, scales[1].IsReadOnly, scales[1].Setpoint));
        Press(scales[1], Key.Up);
        Assert.Equal((56, 56m), (plate.Output, fields.Single(f => f.Label == "Output").Value));
        var field = fields.Single(f => f.Label == "Setpoint");
        field.Text = "45"; // over the limit
        field.Commit();
        Assert.Equal(30, plate.Setpoint);

        // The same button again changes nothing.
        Click(buttons.Single(b => (string)b.Content == "Manual"));
        Assert.Equal((ControllerMode.Manual, true), (plate.Mode, buttons.Single(b => (string)b.Content == "Manual").IsChecked));
        plate.IsReadOnly = true;
        Assert.True(scales.All(s => s.IsReadOnly) && fields.All(f => f.IsReadOnly) && buttons.All(b => !b.IsEnabled));
        plate.Measured = double.NaN;
        Assert.Equal("No signal", plate.DeviationText);
    });

    private static void Click(ToggleButton button) => ((IToggleProvider)UIElementAutomationPeer.CreatePeerForElement(button).GetPattern(PatternInterface.Toggle)).Toggle();

    [Fact]
    public void Showing_a_faceplate_never_writes_to_the_machine() => Wpf.Run(window =>
    {
        // Out of the scale and between two steps: both are the machine's business.
        var machine = new Machine();
        var plate = new UiFaceplate { Maximum = 40, HighLimit = 30, Step = 1 };
        plate.SetBinding(UiFaceplate.SetpointProperty, new Binding(nameof(Machine.Setpoint)) { Source = machine });
        Show(window, plate, 330, 480);
        machine.Setpoint = 33.37;
        machine.Writes = 0;
        plate.Mode = ControllerMode.Manual;
        plate.Mode = ControllerMode.Auto;
        plate.Maximum = 35;
        Wpf.Settle();
        Assert.Equal((33.37, 0), (machine.Setpoint, machine.Writes));
        Assert.Equal(33.37m, Wpf.Descendants(plate).OfType<UiNumericField>().First(f => f.Label == "Setpoint").Value);
    });

    // ---- Switch and button ----

    [Fact]
    public void A_switch_waits_for_the_machine_and_tells_when_it_does_something_else() => Wpf.Run(window =>
    {
        var control = new UiSelectorSwitch { Label = "Fan", ResponseTime = TimeSpan.FromMilliseconds(200) };
        foreach (var name in new[] { "Hand", "Off", "Auto" }) control.Positions.Add(name);
        Show(window, control, 170, 150);
        Assert.Equal((RequestState.NotChecked, "Hand"), (control.State, control.Description));
        control.ConfirmedPosition = 0;
        Assert.Equal(RequestState.Confirmed, control.State);
        Press(control, Key.Right);
        Press(control, Key.Right);
        Press(control, Key.Right); // the last one
        Assert.Equal((2, RequestState.Waiting), (control.Position, control.State));
        Wait(500);
        Assert.Equal((RequestState.Failed, "Auto, Machine in Hand"), (control.State, control.Description));
        control.ConfirmedPosition = 2;
        Assert.Equal(RequestState.Confirmed, control.State);
        // Someone turns it at the machine.
        control.ConfirmedPosition = 1;
        Assert.Equal(RequestState.Waiting, control.State);
        Wait(500);
        Assert.Equal(("Auto, Machine in Off", 2), (control.Description, control.Position));

        // The names can be clicked, and beside them it goes one further.
        Assert.Equal((0, 1), (control.PositionAt(control.Names[0].TopLeft + new Vector(2, 2)), control.PositionAt(new Point(20, 120))));
        var value = (IValueProvider)UIElementAutomationPeer.CreatePeerForElement(control).GetPattern(PatternInterface.Value);
        value.SetValue("Off");
        Assert.Equal((1, RequestState.Confirmed), (control.Position, control.State));
        Assert.Throws<ArgumentException>(() => value.SetValue("Fast"));
    });

    [Fact]
    public void A_momentary_button_is_on_only_while_it_is_held_and_expects_an_answer() => Wpf.Run(window =>
    {
        var button = Show(window, new UiPushButton { TextOnButton = "Start", IsConfirmed = false, ResponseTime = TimeSpan.FromMilliseconds(200) }, 110, 130);
        Assert.Equal((RequestState.NotChecked, "Off"), (button.State, button.Description));
        Press(button, Key.Space);
        Assert.True(button.IsOn);
        LetGo(button, Key.Space);
        Assert.Equal((false, RequestState.Waiting), (button.IsOn, button.State));
        Wait(500);
        Assert.Equal((RequestState.Failed, "No answer"), (button.State, button.Description));
        Press(button, Key.Space);
        LetGo(button, Key.Space);
        button.IsConfirmed = true;
        Assert.Equal((RequestState.Confirmed, true), (button.State, button.IsLit));
        button.IsConfirmed = false; // stopped later, which is not the fault of this button
        Assert.Equal((RequestState.NotChecked, false), (button.State, button.IsLit));

        // Everything that takes the button away lets it go.
        foreach (var take in new Action[] { () => button.IsEnabled = false, () => button.Visibility = Visibility.Collapsed, () => window.Content = null })
        {
            Press(button, Key.Space);
            Assert.True(button.IsOn);
            take();
            Wpf.Settle();
            Assert.False(button.IsOn);
            (button.IsEnabled, button.Visibility) = (true, Visibility.Visible);
            Wpf.Settle();
        }
    });

    [Fact]
    public void The_lamp_of_a_maintained_button_shows_the_machine_and_not_the_request() => Wpf.Run(window =>
    {
        var button = Show(window, new UiPushButton { Action = PushButtonAction.Maintained, ResponseTime = TimeSpan.FromMilliseconds(100) }, 110, 130);
        Press(button, Key.Space);
        LetGo(button, Key.Space);
        Assert.Equal((true, true, RequestState.NotChecked), (button.IsOn, button.IsLit, button.State)); // the machine says nothing
        button.IsConfirmed = false;
        Assert.Equal((false, RequestState.Waiting), (button.IsLit, button.State));
        Wait(300);
        Assert.Equal("Still off", button.Description);
        button.IsConfirmed = true;
        Assert.Equal((true, "On"), (button.IsLit, button.Description));
        Press(button, Key.Space);
        Assert.Equal((false, true, RequestState.Waiting), (button.IsOn, button.IsLit, button.State));
    });
}
