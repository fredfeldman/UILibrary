namespace UILibrary.Wpf.Instruments;

/// <summary>One point from the data sheet of a pump. What the sheet does not give stays NaN. Use the same units everywhere, such as m³/h, m and kW.</summary>
public sealed record PumpPoint(double Flow, double Head)
{
    /// <summary>At the shaft or from the supply, as the data sheet says.</summary>
    public double Power { get; init; } = double.NaN;
    /// <summary>From 0 to 1.</summary>
    public double Efficiency { get; init; } = double.NaN;
    /// <summary>The NPSH that the pump needs, in the unit of the head.</summary>
    public double NpshRequired { get; init; } = double.NaN;
}

/// <summary>What the pipes ask for: a head that is always there, and a part that grows with the square of the flow.</summary>
public sealed record SystemCurve
{
    /// <param name="staticHead">Without flow, such as the height difference. 0 in a closed circuit.</param>
    /// <param name="flow">Of a known point, such as the design point.</param>
    /// <param name="head">Of the same point.</param>
    public SystemCurve(double staticHead, double flow, double head)
    {
        if (!double.IsFinite(staticHead)) throw new ArgumentOutOfRangeException(nameof(staticHead));
        if (!double.IsFinite(flow) || flow <= 0) throw new ArgumentOutOfRangeException(nameof(flow), flow, "The known point needs a flow.");
        if (!double.IsFinite(head) || head < staticHead) throw new ArgumentOutOfRangeException(nameof(head), head, "The head cannot be less than without flow.");
        (StaticHead, Flow, Head) = (staticHead, flow, head);
    }

    public double StaticHead { get; }
    public double Flow { get; }
    public double Head { get; }

    public double HeadAt(double flow) => StaticHead + (Head - StaticHead) * (flow / Flow) * (flow / Flow);
}

/// <summary>The curves of a pump: a smooth line through the points of its data sheet. Outside of them it knows nothing, and gives NaN.</summary>
public sealed class PumpCurve
{
    private readonly SmoothCurve _head, _power, _efficiency, _npsh;

    /// <param name="points">Two or more, each with another flow.</param>
    public PumpCurve(string name, IEnumerable<PumpPoint> points)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(points);
        (Name, Points) = (name, [.. points.OrderBy(p => p.Flow)]);
        if (Points.Count < 2) throw new ArgumentException("A curve needs two points or more.", nameof(points));
        if (Points.Any(p => !double.IsFinite(p.Flow) || p.Flow < 0 || !double.IsFinite(p.Head))) throw new ArgumentException("Each point needs a flow that is not below zero, and a head.", nameof(points));
        if (Points.Zip(Points.Skip(1)).Any(p => p.First.Flow == p.Second.Flow)) throw new ArgumentException("Two points have the same flow.", nameof(points));
        _head = Of(p => p.Head);
        _power = Of(p => p.Power);
        _efficiency = Of(p => p.Efficiency);
        _npsh = Of(p => p.NpshRequired);
        SmoothCurve Of(Func<PumpPoint, double> value) => new(Points.Select(p => (p.Flow, value(p))));
    }

    public string Name { get; }
    /// <summary>From the smallest flow to the largest.</summary>
    public IReadOnlyList<PumpPoint> Points { get; }
    public double LargestFlow => Points[^1].Flow;
    /// <summary>The flow with the best efficiency, or NaN when the points have no efficiency.</summary>
    public double BestFlow => _efficiency.Peak;

    /// <summary>All that is known at a flow, or null outside of the points.</summary>
    public PumpPoint? At(double flow) => _head.At(flow) is var head && double.IsNaN(head) ? null
        : new(flow, head) { Power = _power.At(flow), Efficiency = _efficiency.At(flow), NpshRequired = _npsh.At(flow) };

    /// <summary>
    /// The same pump at another speed, by the affinity laws: the flow goes with the speed, the head with its square and the power with its cube.
    /// The efficiency stays the same, which is too good at low speeds, and the needed NPSH goes with the square, which is only a rough guide.
    /// </summary>
    /// <param name="speed">1 is the speed of the points.</param>
    public PumpCurve AtSpeed(double speed)
    {
        if (!double.IsFinite(speed) || speed <= 0) throw new ArgumentOutOfRangeException(nameof(speed), speed, "The speed has to be above zero.");
        return speed == 1 ? this : new(Name, Points.Select(p => p with { Flow = p.Flow * speed, Head = p.Head * speed * speed, Power = p.Power * speed * speed * speed, NpshRequired = p.NpshRequired * speed * speed }));
    }

    /// <summary>Several of the same pump side by side: the flows add up.</summary>
    public PumpCurve InParallel(int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        return count == 1 ? this : new($"{count} × {Name}", Points.Select(p => p with { Flow = p.Flow * count, Power = p.Power * count }));
    }

    /// <summary>Several of the same pump one after the other: the heads add up. The NPSH is that of the first one.</summary>
    public PumpCurve InSeries(int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        return count == 1 ? this : new($"{count} × {Name}", Points.Select(p => p with { Head = p.Head * count, Power = p.Power * count }));
    }

    /// <summary>Where the pump works against these pipes, or null when the curves do not meet. Where they meet more than once, it is the place with the largest flow at which the pump stays.</summary>
    public PumpPoint? WorkingPoint(SystemCurve system)
    {
        ArgumentNullException.ThrowIfNull(system);
        double Over(double flow) => _head.At(flow) - system.HeadAt(flow);
        const int steps = 400;
        double first = Points[0].Flow, way = LargestFlow - first;
        double Flow(int i) => i == steps ? LargestFlow : first + way * i / steps;
        for (var i = steps; i > 0; i--)
        {
            double low = Flow(i - 1), high = Flow(i);
            if (!(Over(low) >= 0) || !(Over(high) <= 0)) continue;
            for (var n = 0; n < 60; n++) if (Over((low + high) / 2) >= 0) low = (low + high) / 2; else high = (low + high) / 2;
            return At((low + high) / 2);
        }
        return null;
    }

    /// <summary>The power in kW that is in the liquid.</summary>
    /// <param name="flow">In m³/h.</param>
    /// <param name="head">In m.</param>
    /// <param name="density">In kg/m³.</param>
    public static double HydraulicPower(double flow, double head, double density = 1000) => flow / 3600 * head * density * 9.80665 / 1000;
}

/// <summary>A line through points that does not swing between them: where the points only fall, so does the line. (Monotone cubic, after Fritsch and Carlson.)</summary>
internal sealed class SmoothCurve
{
    private readonly (double X, double Y)[] _points;
    private readonly double[] _slopes;

    public SmoothCurve(IEnumerable<(double X, double Y)> points)
    {
        _points = [.. points.Where(p => double.IsFinite(p.Y))];
        var n = _points.Length;
        _slopes = new double[n];
        if (n < 2) return;
        double Step(int i) => _points[i + 1].X - _points[i].X;
        double Rise(int i) => (_points[i + 1].Y - _points[i].Y) / Step(i);
        if (n == 2) { _slopes[0] = _slopes[1] = Rise(0); return; }
        for (var i = 1; i < n - 1; i++)
        {
            double before = Rise(i - 1), after = Rise(i);
            if (before * after <= 0) continue; // a top or a bottom is flat
            double a = 2 * Step(i) + Step(i - 1), b = Step(i) + 2 * Step(i - 1);
            _slopes[i] = (a + b) / (a / before + b / after);
        }
        _slopes[0] = End(Step(0), Step(1), Rise(0), Rise(1));
        _slopes[n - 1] = End(Step(n - 2), Step(n - 3), Rise(n - 2), Rise(n - 3));

        static double End(double near, double next, double rise, double nextRise)
        {
            var slope = ((2 * near + next) * rise - near * nextRise) / (near + next);
            return slope * rise <= 0 ? 0 : rise * nextRise <= 0 && Math.Abs(slope) > 3 * Math.Abs(rise) ? 3 * rise : slope;
        }
    }

    public double At(double x)
    {
        if (_points.Length < 2 || !(x >= _points[0].X) || !(x <= _points[^1].X)) return double.NaN;
        var i = 0;
        while (i < _points.Length - 2 && x > _points[i + 1].X) i++;
        var step = _points[i + 1].X - _points[i].X;
        var t = (x - _points[i].X) / step;
        double t2 = t * t, t3 = t2 * t;
        return (2 * t3 - 3 * t2 + 1) * _points[i].Y + (t3 - 2 * t2 + t) * step * _slopes[i] + (3 * t2 - 2 * t3) * _points[i + 1].Y + (t3 - t2) * step * _slopes[i + 1];
    }

    /// <summary>Where the line is highest. That is always at a point, because the line does not swing.</summary>
    public double Peak => _points.Length < 2 ? double.NaN : _points.MaxBy(p => p.Y).X;
}
