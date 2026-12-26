using System.Windows.Controls;
using System.Windows.Threading;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Gallery.Pages;

public partial class MotorPage : UserControl
{
    private readonly InterlockItem _pressureOk = new("High pressure switch closed", "-B1"), _overloadOk = new("Overload relay closed", "-F1"),
        _oil = new("Oil pressure present after start", "-B2"), _door = new("Machine room door closed", "-S4"), _fanRuns = new("Condenser fan runs", "-K2");
    private readonly IoChannel _di1 = new(IoKind.DigitalInput, "DI1", "-B1, high pressure"), _di2 = new(IoKind.DigitalInput, "DI2", "-F1, overload"), _di3 = new(IoKind.DigitalInput, "DI3", "-B2, oil pressure"),
        _di4 = new(IoKind.DigitalInput, "DI4", "-S4, door"), _di5 = new(IoKind.DigitalInput, "DI5") { Value = 0 },
        _do1 = new(IoKind.DigitalOutput, "DO1", "-K1, compressor"), _do2 = new(IoKind.DigitalOutput, "DO2", "-K2, condenser fan"), _do3 = new(IoKind.DigitalOutput, "DO3", "-H1, alarm lamp"),
        _ai1 = new(IoKind.AnalogInput, "AI1", "-B5, suction pressure") { Unit = "bar", Format = "0.0" }, _ai2 = new(IoKind.AnalogInput, "AI2", "-B6, discharge gas") { Unit = "°C", Format = "0.0" },
        _ao1 = new(IoKind.AnalogOutput, "AO1", "-U1, speed") { Unit = "%", Format = "0" };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private bool _runs = true, _fanOn = true;
    private double _speed = 50;

    public MotorPage()
    {
        InitializeComponent();
        foreach (var item in new[] { _pressureOk, _overloadOk, _oil, _fanRuns, _door }) { item.IsMet = true; Conditions.Interlocks.Add(item); }
        _door.IsBypassed = true;
        Compressor.Interlocks = Conditions.Interlocks;
        foreach (var channel in new[] { _di1, _di2, _di3, _di4, _di5, _do1, _do2, _do3, _ai1, _ai2, _ao1 }) Module.Channels.Add(channel);

        Overload.Checked += (_, _) => Compressor.Trip = "Overload";
        // The relay has to be back before a reset helps.
        Compressor.ResetRequested += (_, _) => { if (Overload.IsChecked != true) Compressor.Trip = null; };
        Conditions.ItemActivated += (_, e) => Said.Text = $"Your app can show {e.Item.Detail} on its drawing now.";
        Module.ChannelActivated += (_, e) => Said.Text = $"Your app can show the wire at {e.Channel.Terminal} now.";
        // A real app asks first, and then writes to the controller.
        Module.ForceRequested += (_, e) =>
        {
            e.Channel.IsForced = e.Value is not null;
            if (e.Value is { } value) e.Channel.Value = value;
        };
        _timer.Tick += (_, _) => Step();
        IsVisibleChanged += (_, _) => _timer.IsEnabled = IsVisible;
        Step();
    }

    // A simple machine, with its controller.
    private void Step()
    {
        var tripped = !string.IsNullOrEmpty(Compressor.Trip);
        _pressureOk.IsMet = HighPressure.IsChecked != true;
        _overloadOk.IsMet = !tripped;
        _fanRuns.IsMet = _fanOn;
        var allowed = Conditions.Interlocks.IsReady == true && !tripped;
        if (Silent.IsChecked != true)
        {
            _runs = allowed && Compressor.Mode switch { MotorMode.Off => false, MotorMode.Hand => Compressor.IsRequested, _ => true };
            _fanOn = Fan.Mode switch { MotorMode.Off => false, MotorMode.Hand => Fan.IsRequested, _ => true };
        }
        var wave = Math.Sin(DateTime.Now.TimeOfDay.TotalSeconds / 7);
        _speed += ((_runs ? Compressor.SpeedSetpoint : 0) - _speed) * 0.3;
        (Compressor.IsRunning, Fan.IsRunning) = (_runs, _fanOn);
        Compressor.Speed = _speed < 0.05 ? 0 : _speed;
        Compressor.Current = _runs ? 9 + _speed * 0.2 + wave * 0.4 : 0;
        Fan.Current = _fanOn ? 2.2 + wave * 0.05 : 0;

        Set(_di1, _pressureOk.IsMet == true ? 1 : 0);
        Set(_di2, _overloadOk.IsMet == true ? 1 : 0);
        Set(_di3, _runs ? 1 : 0);
        Set(_di4, 0);
        Set(_do1, _runs ? 1 : 0);
        Set(_do2, _fanOn ? 1 : 0);
        Set(_do3, allowed ? 0 : 1);
        Set(_ai1, 3.2 + wave * 0.3);
        (_ai2.Fault, _ai2.Value) = BrokenWire.IsChecked == true ? ("Broken wire", double.NaN) : (null, 68 + wave * 2);
        Set(_ao1, _speed / 70 * 100);
    }

    private static void Set(IoChannel channel, double value)
    {
        if (!channel.IsForced) channel.Value = value;
    }
}
