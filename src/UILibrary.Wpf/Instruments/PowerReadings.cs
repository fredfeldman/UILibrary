using System.ComponentModel;
using System.Globalization;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>What a power meter measures on one phase. NaN is no signal.</summary>
public sealed class PowerPhase(string name) : INotifyPropertyChanged
{
    private double _voltage = double.NaN, _current = double.NaN, _activePower = double.NaN, _reactivePower = double.NaN;

    public string Name { get; } = name;
    /// <summary>In V, to the neutral conductor.</summary>
    public double Voltage { get => _voltage; set => Set(ref _voltage, value); }
    /// <summary>In A.</summary>
    public double Current { get => _current; set => Set(ref _current, value); }
    /// <summary>In kW. Below zero when the power flows back to the supply.</summary>
    public double ActivePower { get => _activePower; set => Set(ref _activePower, value); }
    /// <summary>In kvar. Above zero when the current lags, as with motors.</summary>
    public double ReactivePower { get => _reactivePower; set => Set(ref _reactivePower, value); }

    /// <summary>In kVA: the voltage times the current.</summary>
    public double ApparentPower => _voltage * _current / 1000;
    /// <summary>The active power as a part of the apparent power, with harmonics in it. NaN without a load.</summary>
    public double PowerFactor => PowerReadings.Factor(_activePower, ApparentPower);

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Sets all in one step.</summary>
    public void Set(double voltage, double current, double activePower, double reactivePower = double.NaN)
    {
        if (_voltage.Equals(voltage) && _current.Equals(current) && _activePower.Equals(activePower) && _reactivePower.Equals(reactivePower)) return;
        (_voltage, _current, _activePower, _reactivePower) = (voltage, current, activePower, reactivePower);
        PropertyChanged?.Invoke(this, new(null));
    }

    private void Set(ref double field, double value)
    {
        if (field.Equals(value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new(null));
    }
}

/// <summary>What a <see cref="PowerReadings"/> is compared with. NaN for what is not judged.</summary>
public sealed record PowerLimits
{
    /// <summary>In V, to the neutral conductor.</summary>
    public double NominalVoltage { get; init; } = double.NaN;
    /// <summary>How far a voltage may be from the nominal one, in percent. 10 to begin with.</summary>
    public double VoltageTolerance { get; init; } = 10;
    /// <summary>In A, such as the rating of the main switch.</summary>
    public double MaximumCurrent { get; init; } = double.NaN;
    /// <summary>In percent, of <see cref="PowerReadings.VoltageUnbalance"/>. 2 to begin with.</summary>
    public double MaximumVoltageUnbalance { get; init; } = 2;
    /// <summary>Such as 0.9, where the supplier asks for it.</summary>
    public double MinimumPowerFactor { get; init; } = double.NaN;
    /// <summary>In kW, for the mean of a <see cref="PowerDemand"/>.</summary>
    public double MaximumDemand { get; init; } = double.NaN;
}

/// <summary>The readings of a power meter in a supply with a neutral conductor, for one phase or more. Use it on the UI thread.</summary>
public sealed class PowerReadings : INotifyPropertyChanged
{
    private double _frequency = double.NaN, _energy = double.NaN;

    /// <param name="phases">Left out, they are L1, L2 and L3.</param>
    public PowerReadings(params string[] phases)
    {
        Phases = [.. (phases.Length > 0 ? phases : ["L1", "L2", "L3"]).Select(p => new PowerPhase(p))];
        foreach (var phase in Phases) phase.PropertyChanged += (_, _) => Raise();
    }

    public IReadOnlyList<PowerPhase> Phases { get; }
    /// <summary>In Hz.</summary>
    public double Frequency { get => _frequency; set { if (_frequency.Equals(value)) return; _frequency = value; Raise(); } }
    /// <summary>The meter reading, in kWh.</summary>
    public double Energy { get => _energy; set { if (_energy.Equals(value)) return; _energy = value; Raise(); } }

    /// <summary>All phases together, in kW. NaN when one of them has no signal.</summary>
    public double ActivePower => Phases.Sum(p => p.ActivePower);
    /// <summary>In kvar.</summary>
    public double ReactivePower => Phases.Sum(p => p.ReactivePower);
    /// <summary>In kVA: the sum of the phases. With an uneven load some meters work it out in another way and show less.</summary>
    public double ApparentPower => Phases.Sum(p => p.ApparentPower);
    public double PowerFactor => Factor(ActivePower, ApparentPower);
    /// <summary>How far the voltage that is furthest off is from their mean, in percent of the mean. It needs no angles, unlike <see cref="ThreePhase.Unbalance"/>, and gives nearly the same number.</summary>
    public double VoltageUnbalance => Unbalance(p => p.Voltage);
    /// <summary>The same for the currents.</summary>
    public double CurrentUnbalance => Unbalance(p => p.Current);

    /// <summary>Raised for all properties at once.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    private void Raise() => PropertyChanged?.Invoke(this, new(null));

    internal static double Factor(double active, double apparent) => apparent > 0 ? Math.Clamp(active / apparent, -1, 1) : double.NaN;

    private double Unbalance(Func<PowerPhase, double> value)
    {
        if (Phases.Count < 2) return double.NaN;
        var mean = Phases.Average(value);
        return mean > 0 ? Phases.Max(p => Math.Abs(value(p) - mean)) / mean * 100 : double.NaN;
    }

    /// <summary>What is not as it should be, the worst first.</summary>
    public IReadOnlyList<InstrumentFinding> Check(PowerLimits limits)
    {
        ArgumentNullException.ThrowIfNull(limits);
        var found = new List<InstrumentFinding>();
        foreach (var phase in Phases)
        {
            // A lost phase is far below any tolerance, and worse.
            if (phase.Voltage < limits.NominalVoltage * 0.5) found.Add(new(Tone.Danger, UiTexts.Fill($"{phase.Name} has no voltage")));
            else if (phase.Voltage < limits.NominalVoltage * (1 - limits.VoltageTolerance / 100)) found.Add(new(Tone.Warning, UiTexts.Fill($"Voltage of {phase.Name} too low: {Number(phase.Voltage, "0.#")} V")));
            else if (phase.Voltage > limits.NominalVoltage * (1 + limits.VoltageTolerance / 100)) found.Add(new(Tone.Warning, UiTexts.Fill($"Voltage of {phase.Name} too high: {Number(phase.Voltage, "0.#")} V")));
            if (phase.Current > limits.MaximumCurrent) found.Add(new(Tone.Danger, UiTexts.Fill($"Current of {phase.Name} too high: {Number(phase.Current, "0.#")} A")));
        }
        if (VoltageUnbalance > limits.MaximumVoltageUnbalance && !found.Any(f => f.Tone == Tone.Danger)) found.Add(new(Tone.Warning, UiTexts.Fill($"Voltages {Number(VoltageUnbalance, "0.0")} % out of balance")));
        if (Math.Abs(PowerFactor) < limits.MinimumPowerFactor) found.Add(new(Tone.Warning, UiTexts.Fill($"Power factor too low: {Number(Math.Abs(PowerFactor), "0.00")}")));
        return [.. found.OrderByDescending(f => f.Tone)];
    }

    private static string Number(double value, string format) => value.ToString(format, CultureInfo.CurrentCulture);
}

/// <summary>
/// The mean power of each quarter of an hour, or of another period, as suppliers bill it. It says early where the period now will end.
/// The periods begin with the clock: at 0:00, 0:15 and so on. The meter of the supplier can have a clock that is a little off.
/// </summary>
public sealed class PowerDemand
{
    private DateTime _start, _last;
    private double _power = double.NaN, _energy, _covered; // kW, kW times hours, hours

    /// <param name="period">15 minutes when it is left out. A whole number of them has to fit into a day.</param>
    public PowerDemand(TimeSpan? period = null)
    {
        Period = period ?? TimeSpan.FromMinutes(15);
        if (Period <= TimeSpan.Zero || TimeSpan.FromDays(1).Ticks % Period.Ticks != 0) throw new ArgumentException("A whole number of periods has to fit into a day.", nameof(period));
    }

    public TimeSpan Period { get; }
    /// <summary>The mean of the last whole period, in kW. NaN before the first one.</summary>
    public double Last { get; private set; } = double.NaN;
    /// <summary>The highest mean of a whole period since the start, or since <see cref="ResetPeak"/>.</summary>
    public double Peak { get; private set; } = double.NaN;
    /// <summary>When the period of <see cref="Peak"/> began.</summary>
    public DateTime? PeakAt { get; private set; }
    /// <summary>The mean of the period now, so far.</summary>
    public double SoFar => _covered > 0 ? _energy / _covered : _power;
    /// <summary>The mean that this period will have when the power stays as it is now.</summary>
    public double Expected => double.IsNaN(_power) ? double.NaN : _covered + Left > 0 ? (_energy + _power * Left) / (_covered + Left) : _power;
    private double Left => (Period - (_last - _start)).TotalHours;

    /// <summary>After a new value.</summary>
    public event EventHandler? Changed;

    /// <summary>A new value of the power. It counts until the next one. A period with a gap, or without a signal for more than a tenth of it, does not count.</summary>
    /// <param name="time">Later than the one before. One that is not is left out.</param>
    /// <param name="power">In kW. NaN for no signal.</param>
    public void Add(DateTime time, double power)
    {
        if (_last != default && time <= _last) return;
        if (_last == default) _start = StartOf(time);
        else
        {
            var at = _last;
            while (at < time)
            {
                var end = _start + Period;
                var to = time < end ? time : end;
                // Without a word for longer than a tenth of the period nobody knows what the power was.
                if (double.IsFinite(_power) && time - _last <= Period / 10) { var hours = (to - at).TotalHours; (_energy, _covered) = (_energy + _power * hours, _covered + hours); }
                at = to;
                if (at < end) continue;
                Close();
                // Long gaps need no steps.
                _start = StartOf(time) > end ? StartOf(time) : end;
                if (at < _start) at = _start;
            }
        }
        (_last, _power) = (time, double.IsFinite(power) ? power : double.NaN);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private DateTime StartOf(DateTime time) => time.Date + Period * Math.Floor(time.TimeOfDay / Period);

    private void Close()
    {
        if (_covered >= Period.TotalHours * 0.9)
        {
            Last = _energy / _covered;
            if (!(Last <= Peak)) (Peak, PeakAt) = (Last, _start);
        }
        (_energy, _covered) = (0, 0);
    }

    /// <summary>Such as at the start of a new month.</summary>
    public void ResetPeak()
    {
        (Peak, PeakAt) = (double.NaN, null);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
