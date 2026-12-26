using System.Windows.Controls;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Gallery.Pages;

public partial class PlantPage : UserControl
{
    private readonly CapacityStage[] _stages = [new("C1, drive", 60), new("C2", 40), new("C3", 40), new("C4", 40)];
    private int _tests;

    public PlantPage()
    {
        InitializeComponent();
        foreach (var stage in _stages) Pack.Stages.Add(stage);
        Load.ValueChanged += (_, _) => Switch();
        foreach (var box in new[] { Overload, Service }) box.Click += (_, _) => Switch();
        Condensing.ValueChanged += (_, _) => ShowHeat();
        Switch();
        ShowHeat();

        Tuning.Current = new PidSettings(9, 90, 0, IsDirect: true);
        Again.Click += (_, _) => Measure();
        Noisy.Click += (_, _) => Measure();
        // A real app asks first, and then writes to the controller.
        Tuning.UseRequested += (_, e) => { Tuning.Current = e.Proposal.Settings; Said.Text = $"The controller has the settings of {e.Proposal.Name} now."; };
        Measure();
    }

    // The fixed ones first, and the drive for the rest.
    private void Switch()
    {
        _stages[1].Fault = Overload.IsChecked == true ? "Overload" : null;
        _stages[3].IsLocked = Service.IsChecked == true;
        var rest = Load.Value;
        foreach (var stage in _stages[1..])
        {
            stage.IsRunning = !stage.HasFault && !stage.IsLocked && rest > stage.Size + 10;
            if (stage.IsRunning == true) rest -= stage.Size;
        }
        _stages[0].IsRunning = rest > 0;
        _stages[0].Output = Math.Clamp(rest / _stages[0].Size * 100, 30, 100);
    }

    private void ShowHeat()
    {
        var r = Refrigerant.Get("R134a");
        var cycle = new RefrigerationCycle(r, r.DewPressure(-8), r.DewPressure(Condensing.Value), -2, Condensing.Value - 4, Condensing.Value + 28);
        const double cooling = 100;
        Condenser.Exchange = new HeatExchange(HeatStream.Condensing("R134a", cycle), new HeatStream("Water", 27, 34));
        Condenser.Heat = cooling * (cycle.Cop + 1) / cycle.Cop;
        Evaporator.Exchange = new HeatExchange(new HeatStream("Brine", 2, -3), HeatStream.Evaporating("R134a", cycle));
        Evaporator.Heat = cooling;
    }

    // One time constant, a dead time, and a step of the valve from 40 to 50 %.
    private void Measure()
    {
        var random = new Random(++_tests);
        double gain = -0.12 - random.NextDouble() * 0.04, time = 130 + random.NextDouble() * 60, dead = 25 + random.NextDouble() * 20, noise = Noisy.IsChecked == true ? 0.25 : 0.03;
        Tuning.Test = new StepTest(Enumerable.Range(0, 451).Select(i => i * 2.0).Select(t =>
        {
            var since = t - 60 - dead;
            return new TuningSample(t, t < 60 ? 40 : 50, -17 + (since > 0 ? gain * 10 * (1 - Math.Exp(-since / time)) : 0) + (random.NextDouble() - 0.5) * noise);
        }));
    }
}
