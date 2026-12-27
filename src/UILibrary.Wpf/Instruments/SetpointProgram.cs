using System.ComponentModel;
using System.Windows.Threading;

namespace UILibrary.Wpf.Instruments;

/// <summary>One step of a <see cref="SetpointProgram"/>. The setpoint goes in a straight line to the target, or stays as it is without one.</summary>
public sealed record ProgramSegment
{
    /// <param name="target">The setpoint at the end. Null keeps the one before.</param>
    public ProgramSegment(string name, TimeSpan duration, double? target = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.Zero);
        if (target is { } t && !double.IsFinite(t)) throw new ArgumentOutOfRangeException(nameof(target));
        (Name, Duration, Target) = (name, duration, target);
    }

    public string Name { get; }
    public TimeSpan Duration { get; }
    public double? Target { get; }
    /// <summary>Goes to the target at once, and stays there for the duration.</summary>
    public bool IsJump { get; init; }
    /// <summary>The next step begins only when the measured value has come to the target.</summary>
    public bool WaitsForValue { get; init; }
}

/// <summary>What a setpoint does over time, such as to cool down, hold and defrost. It has no clock: a <see cref="ProgramRun"/> or a controller goes through it.</summary>
public sealed class SetpointProgram
{
    private readonly TimeSpan[] _starts;
    private readonly double[] _targets;

    /// <param name="start">The setpoint before the first step.</param>
    public SetpointProgram(string name, double start, params IEnumerable<ProgramSegment> segments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!double.IsFinite(start)) throw new ArgumentOutOfRangeException(nameof(start));
        (Name, Start, Segments) = (name, start, [.. segments]);
        _starts = new TimeSpan[Segments.Count];
        _targets = new double[Segments.Count];
        for (var i = 0; i < Segments.Count; i++)
        {
            _starts[i] = Duration;
            _targets[i] = Segments[i].Target ?? (i == 0 ? start : _targets[i - 1]);
            Duration += Segments[i].Duration;
        }
        if (Duration <= TimeSpan.Zero) throw new ArgumentException("A program needs a step that takes time.", nameof(segments));
    }

    public string Name { get; }
    public double Start { get; }
    public IReadOnlyList<ProgramSegment> Segments { get; }
    /// <summary>Without the times of waiting.</summary>
    public TimeSpan Duration { get; }

    /// <summary>When a step begins, counted from the start of the program.</summary>
    public TimeSpan StartOf(int segment) => _starts[segment];
    public TimeSpan EndOf(int segment) => _starts[segment] + Segments[segment].Duration;
    /// <summary>The setpoint at the end of a step.</summary>
    public double TargetOf(int segment) => _targets[segment];
    /// <summary>The setpoint before a step.</summary>
    public double ValueBefore(int segment) => segment == 0 ? Start : _targets[segment - 1];

    /// <summary>The step at a time. A step begins at its start, and the last one has no end.</summary>
    public int SegmentAt(TimeSpan elapsed)
    {
        for (var i = Segments.Count - 1; i > 0; i--) if (elapsed >= _starts[i]) return i;
        return 0;
    }

    /// <summary>The setpoint at a time. Before the start and after the end it stays as it is there.</summary>
    public double ValueAt(TimeSpan elapsed) => elapsed < TimeSpan.Zero ? Start : ValueIn(SegmentAt(elapsed), elapsed);

    internal double ValueIn(int segment, TimeSpan elapsed)
    {
        var step = Segments[segment];
        if (step.IsJump || step.Duration == TimeSpan.Zero || elapsed >= EndOf(segment)) return _targets[segment];
        var from = ValueBefore(segment);
        return from + (_targets[segment] - from) * Math.Max((elapsed - _starts[segment]) / step.Duration, 0);
    }
}

/// <summary>What a <see cref="ProgramRun"/> does.</summary>
public enum ProgramState
{
    Ready, Running,
    /// <summary>At the end of a step, until the measured value has come to the target.</summary>
    Waiting,
    /// <summary>The user stopped the time for a while.</summary>
    Held,
    Finished, Stopped,
}

/// <summary>
/// Goes through a <see cref="SetpointProgram"/> with the clock of this computer. It gives the <see cref="Setpoint"/> and writes it nowhere: the app does, when <see cref="PropertyChanged"/> comes.
/// It ends with the app. What has to go on without the computer belongs in the controller. Use it on the UI thread.
/// </summary>
public sealed class ProgramRun : INotifyPropertyChanged
{
    /// <summary>A longer time between two updates is not counted, such as when the computer slept. The program goes on from where it was.</summary>
    public static readonly TimeSpan LongestGap = TimeSpan.FromMinutes(1);
    private const int MostSamples = 4000;

    private readonly TimeProvider _clock;
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Normal) { Interval = TimeSpan.FromSeconds(1) };
    private readonly List<(TimeSpan At, double Value)> _trace = [];
    private long _last;
    private double _actual = double.NaN, _tolerance = 1;

    public ProgramRun(SetpointProgram program, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(program);
        (Program, _clock) = (program, clock ?? TimeProvider.System);
        _timer.Tick += (_, _) => Update();
    }

    public SetpointProgram Program { get; }
    public ProgramState State { get; private set; }
    /// <summary>The place in the program. It stands still while the run waits or is held.</summary>
    public TimeSpan Elapsed { get; private set; }
    /// <summary>The step, from 0.</summary>
    public int SegmentIndex { get; private set; }
    public ProgramSegment Segment => Program.Segments[SegmentIndex];
    /// <summary>What is wanted now. After the end, or a stop, it stays as it was last.</summary>
    public double Setpoint => State == ProgramState.Ready ? Program.Start : Program.ValueIn(SegmentIndex, Elapsed);
    /// <summary>Without the times of waiting.</summary>
    public TimeSpan Remaining => IsOver ? TimeSpan.Zero : Program.Duration - Elapsed;
    /// <summary>Whether it has begun and is not at its end.</summary>
    public bool IsActive => State is ProgramState.Running or ProgramState.Waiting or ProgramState.Held;
    private bool IsOver => State is ProgramState.Finished or ProgramState.Stopped;

    /// <summary>The measured value. The app sets it. NaN is no signal, and a step that waits for the value goes on waiting.</summary>
    public double Actual { get => _actual; set { if (_actual.Equals(value)) return; _actual = value; Raise(); } }

    /// <summary>How close the measured value has to come for a step that waits. 1 to begin with.</summary>
    public double Tolerance
    {
        get => _tolerance;
        set
        {
            if (!double.IsFinite(value) || value < 0) throw new ArgumentOutOfRangeException(nameof(value));
            _tolerance = value;
            Raise();
        }
    }

    /// <summary>The measured values, with their place in the program.</summary>
    public IReadOnlyList<(TimeSpan At, double Value)> Trace => _trace;

    /// <summary>Raised for all properties at once, about each second while it runs.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    private void Raise() => PropertyChanged?.Invoke(this, new(null));

    /// <summary>Begins, or begins again after the end.</summary>
    public void Start()
    {
        if (IsActive) throw new InvalidOperationException("The program has begun already.");
        (Elapsed, SegmentIndex) = (TimeSpan.Zero, 0);
        _trace.Clear();
        Go();
    }

    /// <summary>Stops the time. The setpoint stays.</summary>
    public void Hold()
    {
        if (State is not (ProgramState.Running or ProgramState.Waiting)) return;
        Advance();
        if (State is ProgramState.Running or ProgramState.Waiting) SetState(ProgramState.Held);
        Raise();
    }

    public void Resume()
    {
        if (State == ProgramState.Held) Go();
    }

    /// <summary>Goes to the next step at once, also when it waits. After the last step the program is finished.</summary>
    public void Skip()
    {
        if (!IsActive) return;
        Elapsed = Program.EndOf(SegmentIndex);
        if (!Next()) SetState(ProgramState.Finished);
        else if (State == ProgramState.Waiting) SetState(ProgramState.Running);
        _last = _clock.GetTimestamp();
        Raise();
    }

    /// <summary>Ends it before its time.</summary>
    public void Stop()
    {
        if (!IsActive) return;
        SetState(ProgramState.Stopped);
        Raise();
    }

    private void Go()
    {
        _last = _clock.GetTimestamp();
        SetState(ProgramState.Running);
        Note();
        Raise();
    }

    private void SetState(ProgramState state)
    {
        State = state;
        _timer.IsEnabled = state is ProgramState.Running or ProgramState.Waiting;
    }

    private bool Next()
    {
        if (SegmentIndex + 1 >= Program.Segments.Count) return false;
        SegmentIndex++;
        return true;
    }

    /// <summary>Looks at the clock. It does so by itself each second.</summary>
    public void Update()
    {
        if (State is not (ProgramState.Running or ProgramState.Waiting)) return;
        Advance();
        Raise();
    }

    private void Advance()
    {
        var now = _clock.GetTimestamp();
        var time = _clock.GetElapsedTime(_last, now);
        _last = now;
        if (time > LongestGap) time = TimeSpan.Zero;
        if (State == ProgramState.Waiting)
        {
            // How long ago the value came is not known, so the next step begins now.
            if (HasArrived) { if (Next()) SetState(ProgramState.Running); else SetState(ProgramState.Finished); }
            Note();
            return;
        }
        while (true)
        {
            var end = Program.EndOf(SegmentIndex);
            if (Elapsed + time < end) { Elapsed += time; break; }
            time -= end - Elapsed;
            Elapsed = end;
            if (Segment.WaitsForValue && !HasArrived) { SetState(ProgramState.Waiting); break; }
            if (!Next()) { SetState(ProgramState.Finished); break; }
        }
        Note();
    }

    private bool HasArrived => Math.Abs(_actual - Program.TargetOf(SegmentIndex)) <= _tolerance;

    private void Note()
    {
        _trace.Add((Elapsed, _actual));
        if (_trace.Count <= MostSamples) return;
        // Every second one is enough for a picture.
        for (var i = 1; i < _trace.Count / 2; i++) _trace[i] = _trace[i * 2];
        _trace.RemoveRange(_trace.Count / 2, _trace.Count - _trace.Count / 2);
    }
}
