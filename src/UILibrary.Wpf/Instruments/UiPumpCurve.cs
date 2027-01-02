using System.Globalization;
using System.Windows;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>What the small chart below the head of a <see cref="UiPumpCurve"/> shows.</summary>
public enum PumpDetail { None, Efficiency, Power, Npsh }

/// <summary>
/// The curve of a pump and of its pipes, and where the pump works now: from a measured flow, or else where the curves meet.
/// It says when the pump works far from its best flow, has too little NPSH, or gives less head than its curve.
/// </summary>
public class UiPumpCurve : UiChart
{
    private static DependencyProperty Add<T>(string name, T value, ValidateValueCallback? isValid = null) => DependencyProperty.Register(name, typeof(T), typeof(UiPumpCurve),
        new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiPumpCurve)d).Work()), isValid);
    public static readonly DependencyProperty PumpProperty = Add<PumpCurve?>(nameof(Pump), null);
    public static readonly DependencyProperty PipesProperty = Add<SystemCurve?>(nameof(Pipes), null);
    public static readonly DependencyProperty SpeedProperty = Add(nameof(Speed), 1.0);
    public static readonly DependencyProperty OtherSpeedsProperty = Add<IEnumerable<double>?>(nameof(OtherSpeeds), null);
    public static readonly DependencyProperty FlowProperty = Add(nameof(Flow), double.NaN);
    public static readonly DependencyProperty HeadProperty = Add(nameof(Head), double.NaN);
    public static readonly DependencyProperty NpshAvailableProperty = Add(nameof(NpshAvailable), double.NaN);
    public static readonly DependencyProperty PreferredFromProperty = Add(nameof(PreferredFrom), 0.7, v => (double)v is >= 0 and <= 1);
    public static readonly DependencyProperty PreferredToProperty = Add(nameof(PreferredTo), 1.2, v => (double)v is >= 1 and <= 10);
    public static readonly DependencyProperty HeadToleranceProperty = Add(nameof(HeadTolerance), 0.1, v => (double)v >= 0);
    public static readonly DependencyProperty FlowUnitProperty = Add<string?>(nameof(FlowUnit), "m³/h");
    public static readonly DependencyProperty PowerUnitProperty = Add<string?>(nameof(PowerUnit), "kW");
    public static readonly DependencyProperty DetailProperty = Add(nameof(Detail), PumpDetail.Efficiency);

    static UiPumpCurve()
    {
        UnitProperty.OverrideMetadata(typeof(UiPumpCurve), new FrameworkPropertyMetadata("m"));
        FormatProperty.OverrideMetadata(typeof(UiPumpCurve), new FrameworkPropertyMetadata("0.#"));
    }

    private (double Min, double Max) _x = (0, 1);
    private double _left;
    private double? _pointer;
    private string _description;

    public UiPumpCurve() => _description = Description;

    /// <summary>At its full speed.</summary>
    public PumpCurve? Pump { get => (PumpCurve?)GetValue(PumpProperty); set => SetValue(PumpProperty, value); }
    /// <summary>The pipes. Null when they are not known.</summary>
    public SystemCurve? Pipes { get => (SystemCurve?)GetValue(PipesProperty); set => SetValue(PipesProperty, value); }
    /// <summary>The speed now. 1 is the speed of <see cref="Pump"/>, 0 a pump that stands still, and NaN no signal.</summary>
    public double Speed { get => (double)GetValue(SpeedProperty); set => SetValue(SpeedProperty, value); }
    /// <summary>Speeds with a thin curve of their own, such as 0.6 and 0.8.</summary>
    public IEnumerable<double>? OtherSpeeds { get => (IEnumerable<double>?)GetValue(OtherSpeedsProperty); set => SetValue(OtherSpeedsProperty, value); }
    /// <summary>As measured. NaN without a flow meter: then the pump is where its curve meets <see cref="Pipes"/>.</summary>
    public double Flow { get => (double)GetValue(FlowProperty); set => SetValue(FlowProperty, value); }
    /// <summary>As measured. NaN takes it from the curve.</summary>
    public double Head { get => (double)GetValue(HeadProperty); set => SetValue(HeadProperty, value); }
    /// <summary>The NPSH that the plant offers, in the unit of the head. NaN when it is not known.</summary>
    public double NpshAvailable { get => (double)GetValue(NpshAvailableProperty); set => SetValue(NpshAvailableProperty, value); }
    /// <summary>The preferred flows begin here, as a part of the best flow. The maker of the pump knows the right one.</summary>
    public double PreferredFrom { get => (double)GetValue(PreferredFromProperty); set => SetValue(PreferredFromProperty, value); }
    public double PreferredTo { get => (double)GetValue(PreferredToProperty); set => SetValue(PreferredToProperty, value); }
    /// <summary>How far the measured head may be from the curve, as a part of it. 0.1 to begin with.</summary>
    public double HeadTolerance { get => (double)GetValue(HeadToleranceProperty); set => SetValue(HeadToleranceProperty, value); }
    public string? FlowUnit { get => (string?)GetValue(FlowUnitProperty); set => SetValue(FlowUnitProperty, value); }
    public string? PowerUnit { get => (string?)GetValue(PowerUnitProperty); set => SetValue(PowerUnitProperty, value); }
    /// <summary>What the small chart below shows. It needs room, and points that have it.</summary>
    public PumpDetail Detail { get => (PumpDetail)GetValue(DetailProperty); set => SetValue(DetailProperty, value); }

    /// <summary>The curve at the speed now, or null when the pump stands still or has no signal.</summary>
    public PumpCurve? CurrentCurve { get; private set; }
    /// <summary>Where the pump works now, or null when that is not known.</summary>
    public PumpPoint? WorkingPoint { get; private set; }
    /// <summary>What is worth a look. Empty when all is well, or not enough is known.</summary>
    public IReadOnlyList<InstrumentFinding> Findings { get; private set; } = [];

    /// <summary>After <see cref="WorkingPoint"/> or <see cref="Findings"/> were worked out again.</summary>
    public event EventHandler? Updated;

    protected override Size NaturalSize => new(520, 380);
    private protected override bool IsPointing => _pointer is not null;
    /// <summary>The flow that the tooltip is about.</summary>
    internal double? Pointed => _pointer;
    /// <summary>The small chart, as last drawn.</summary>
    internal Rect DetailPlot { get; private set; } = Rect.Empty;
    private protected override double AlignLeft(double needed) => Math.Max(needed, _left);
    internal double X(double flow) => Plot.Left + (flow - _x.Min) / (_x.Max - _x.Min) * Plot.Width;

    private static bool IsSpeed(double speed) => double.IsFinite(speed) && speed > 0;
    private string StillText => double.IsFinite(Speed) ? UiTexts.Get("Stands still") : UiTexts.Get("No signal");
    private string FlowText(double flow) => $"{flow.ToString("0.#", CultureInfo.CurrentCulture)} {FlowUnit}".Trim();
    private static string Percent(double part) => UiTexts.Format("{0} %", (part * 100).ToString("0", CultureInfo.CurrentCulture));

    private string DetailName => Detail switch { PumpDetail.Power => UiTexts.Get("Pump power"), PumpDetail.Npsh => UiTexts.Get("NPSH needed"), _ => UiTexts.Get("Efficiency") };
    private string? DetailUnit => Detail switch { PumpDetail.Power => PowerUnit, PumpDetail.Npsh => Unit, _ => "%" };
    private double DetailOf(PumpPoint point) => Detail switch { PumpDetail.Power => point.Power, PumpDetail.Npsh => point.NpshRequired, PumpDetail.Efficiency => point.Efficiency * 100, _ => double.NaN };

    private void Work()
    {
        CurrentCurve = Pump is { } pump && IsSpeed(Speed) ? pump.AtSpeed(Speed) : null;
        WorkingPoint = FindPoint();
        Findings = [.. Look()];
        var old = _description;
        _description = Description;
        RaiseDescriptionChanged(old);
        Updated?.Invoke(this, EventArgs.Empty);
    }

    private PumpPoint? FindPoint()
    {
        if (!double.IsFinite(Flow)) return Pipes is { } system ? CurrentCurve?.WorkingPoint(system) : null;
        var onCurve = CurrentCurve?.At(Flow);
        return double.IsFinite(Head) ? onCurve is null ? new(Flow, Head) : onCurve with { Head = Head } : onCurve;
    }

    private IEnumerable<InstrumentFinding> Look()
    {
        if (CurrentCurve is not { } curve) yield break;
        if (WorkingPoint is not { } point)
        {
            if (double.IsFinite(Flow) || Pipes is not null) yield return new(Tone.Warning, UiTexts.Get("The working point is not on the curve"));
            yield break;
        }
        if (NpshAvailable <= point.NpshRequired) yield return new(Tone.Danger, UiTexts.Fill($"NPSH too low: {ValueText(NpshAvailable)}, and the pump needs {ValueText(point.NpshRequired)}"));
        if (double.IsFinite(Flow) && double.IsFinite(Head) && curve.At(Flow) is { Head: > 0 } wanted && Math.Abs(Head / wanted.Head - 1) is var off && off > HeadTolerance)
            yield return new(Tone.Warning, Head < wanted.Head ? UiTexts.Fill($"Head {Percent(off)} below the curve") : UiTexts.Fill($"Head {Percent(off)} above the curve"));
        if (double.IsFinite(Flow) && curve.At(Flow) is null) yield return new(Tone.Warning, UiTexts.Get("The working point is not on the curve"));
        else if (curve.BestFlow is > 0 and var best)
        {
            if (point.Flow < best * PreferredFrom) yield return new(Tone.Warning, UiTexts.Fill($"Flow below the preferred range: {Percent(point.Flow / best)} of the best"));
            else if (point.Flow > best * PreferredTo) yield return new(Tone.Warning, UiTexts.Fill($"Flow above the preferred range: {Percent(point.Flow / best)} of the best"));
        }
    }

    public override string Description
    {
        get
        {
            if (Pump is not { } pump) return UiTexts.Get("No data");
            if (CurrentCurve is not { } curve) return $"{pump.Name}: {StillText}";
            var words = new List<string> { Speed == 1 ? pump.Name : $"{pump.Name} {Percent(Speed)}" };
            if (WorkingPoint is { } point)
            {
                words.Add($"{FlowText(point.Flow)}, {ValueText(point.Head)}");
                if (double.IsFinite(point.Efficiency)) words.Add($"{UiTexts.Get("Efficiency")} {Percent(point.Efficiency)}");
                if (double.IsFinite(point.Power)) words.Add($"{UiTexts.Get("Pump power")} {PowerText(point.Power)}");
            }
            return string.Join(", ", words) + string.Concat(Findings.Select(f => ". " + f.Text));
        }
    }

    private string PowerText(double power) => $"{power.ToString("0.##", CultureInfo.CurrentCulture)} {PowerUnit}".Trim();

    protected override void Draw(DrawingContext context, Size size)
    {
        (Plot, DetailPlot, _left) = (Rect.Empty, Rect.Empty, 0);
        var top = DrawTitle(context, size);
        if (Pump is not { } pump)
        {
            DrawNothing(context, size, top);
            return;
        }
        var line = Text("0", SmallSize, SecondaryBrush).Height;
        var now = CurrentCurve;
        var others = (OtherSpeeds ?? []).Append(1).Distinct().Where(s => IsSpeed(s) && (now is null || s != Speed)).Order().Select(s => (Speed: s, Curve: pump.AtSpeed(s))).ToArray();
        Brush head = SeriesBrush(0), pipes = SeriesBrush(1), detail = SeriesBrush(2);
        var hasRange = now?.BestFlow is > 0;
        var names = new List<(string, Brush)> { (Speed == 1 || now is null ? pump.Name : $"{pump.Name} {Percent(Speed)}", head) };
        if (Pipes is not null) names.Add((UiTexts.Get("Pipes"), pipes));
        if (hasRange && SuccessBrush is { } good) names.Add((UiTexts.Get("Preferred range"), good));
        top = DrawLegend(context, size, top, names);

        // The findings are below everything.
        IReadOnlyList<InstrumentFinding> findings = now is null ? [new(Tone.Neutral, StillText)] : Findings;
        var shown = findings.Take(size.Height - top > 240 ? 3 : size.Height - top > 150 ? 1 : 0).ToArray();
        var bottom = size.Height - shown.Length * (line + 4);
        for (var i = 0; i < shown.Length; i++) DrawState(context, shown[i].Tone, shown[i].Text, new Point(0, bottom + 4 + i * (line + 4)), size.Width);
        var under = Text(string.Join(", ", new[] { UiTexts.Get("Flow"), FlowUnit }.Where(t => !string.IsNullOrEmpty(t))), SmallSize, SecondaryBrush, maxWidth: size.Width);
        var plotBottom = bottom - under.Height - 4 - line - 8;

        // The small chart takes a third where there is room.
        var curve = now ?? pump;
        var details = Along(curve).Select(DetailOf).Where(double.IsFinite).Append(Detail == PumpDetail.Npsh && double.IsFinite(NpshAvailable) ? NpshAvailable : double.NaN).Where(double.IsFinite).ToArray();
        (double Min, double Max) small = (0, 1);
        (double, FormattedText)[] marks = [];
        var room = plotBottom - top;
        var smallHeight = details.Length > 1 && room > 170 ? Math.Round(room * 0.3) - line : 0;
        if (smallHeight > 0)
        {
            var count = Math.Clamp((int)(smallHeight / 30), 1, 5);
            small = Scale.Round(0, Math.Max(details.Max(), 1e-9), count);
            var step = Scale.Step(small.Max - small.Min, count);
            marks = [.. Scale.Ticks(small.Min, small.Max, count).Select(t => (t, Text(Scale.Text(t, step), SmallSize, SecondaryBrush)))];
            _left = Math.Ceiling(marks.Select(m => m.Item2.Width).DefaultIfEmpty().Max()) + 8;
        }

        var curves = others.Select(o => o.Curve).Append(curve).ToArray();
        var heads = curves.SelectMany(c => c.Points).Select(p => p.Head).Append(WorkingPoint?.Head ?? 0).Append(Pipes?.StaticHead ?? 0).ToArray();
        var headBottom = smallHeight > 0 ? plotBottom - smallHeight - line - 14 : plotBottom;
        if (!DrawAxes(context, new Size(size.Width, Math.Max(headBottom + line + 8, 1)), top, Math.Min(heads.Min(), 0), heads.Max())) { Plot = Rect.Empty; return; }
        var main = Plot;
        // The flows are below the lower one of the two.
        if (smallHeight > 0) Plot = DetailPlot = new Rect(main.Left, plotBottom - smallHeight, main.Width, smallHeight);
        _x = DrawXAxis(context, size, 0, curves.Max(c => c.LargestFlow) is var most && WorkingPoint is { } w ? Math.Max(most, w.Flow) : most, 0, double.NaN, false);
        Plot = main;
        context.DrawText(under, new Point(Plot.Left + Math.Max((Plot.Width - under.Width) / 2, 0), bottom - under.Height));
        if (smallHeight > 0)
        {
            var grid = new Pen(TrackBrush, 1);
            foreach (var tick in Scale.Ticks(_x.Min, _x.Max, Math.Clamp((int)(Plot.Width / 70), 2, 10))) context.DrawLine(grid, new Point(Math.Round(X(tick)) + 0.5, main.Top), new Point(Math.Round(X(tick)) + 0.5, main.Bottom));
            context.DrawLine(new Pen(LineBrush, 1), new Point(main.Left, Math.Round(main.Bottom) + 0.5), new Point(main.Right, Math.Round(main.Bottom) + 0.5));
            foreach (var (value, text) in marks)
            {
                var y = Math.Round(SmallY(value)) + 0.5;
                context.DrawLine(grid, new Point(DetailPlot.Left, y), new Point(DetailPlot.Right, y));
                context.DrawText(text, new Point(DetailPlot.Left - 8 - text.Width, y - text.Height / 2));
            }
            var name = string.Join(", ", new[] { DetailName, DetailUnit }.Where(t => !string.IsNullOrEmpty(t)));
            context.DrawText(Text(name, SmallSize, SecondaryBrush, maxWidth: DetailPlot.Width), new Point(DetailPlot.Left, DetailPlot.Top - line - 3));
        }

        context.PushClip(new RectangleGeometry(new Rect(new Point(main.Left, main.Top - 1), new Point(main.Right + 1, main.Bottom + 1))));
        if (hasRange)
        {
            context.PushOpacity(0.14);
            context.DrawRectangle(SuccessBrush, null, new Rect(new Point(X(now!.BestFlow * PreferredFrom), main.Top), new Point(X(now.BestFlow * PreferredTo), main.Bottom)));
            context.Pop();
        }
        var boxes = new List<Rect>();
        foreach (var other in others)
        {
            context.PushOpacity(0.5);
            var path = Path(other.Curve, p => Y(p.Head));
            DrawPath(context, new Pen(head, 1.5), path, boxes);
            context.Pop();
            var text = Text(Percent(other.Speed), SmallSize, SecondaryBrush);
            var at = new Rect(path[0].X + 4, path[0].Y + 1, text.Width, text.Height);
            if (at.Bottom > main.Bottom || boxes.Any(b => b.Width == at.Width && b.IntersectsWith(at))) continue;
            context.DrawText(text, at.TopLeft);
            boxes.Add(at);
        }
        if (now is not null) DrawPath(context, new Pen(head, 2.5) { LineJoin = PenLineJoin.Round }, Path(now, p => Y(p.Head)), boxes);
        if (Pipes is { } system)
            DrawPath(context, new Pen(pipes, 2) { DashStyle = new DashStyle([4, 2], 0), DashCap = PenLineCap.Flat },
                [.. Enumerable.Range(0, 101).Select(i => _x.Min + (_x.Max - _x.Min) * i / 100).Select(q => new Point(X(q), Math.Clamp(Y(system.HeadAt(q)), -1e5, 1e5)))], boxes);
        context.Pop();
        DrawLimitLines(context);

        if (smallHeight > 0)
        {
            context.PushClip(new RectangleGeometry(Rect.Inflate(DetailPlot, 1, 1)));
            DrawPath(context, new Pen(detail, 2) { LineJoin = PenLineJoin.Round }, [.. Along(curve).Where(p => double.IsFinite(DetailOf(p))).Select(p => new Point(X(p.Flow), SmallY(DetailOf(p))))], []);
            if (Detail == PumpDetail.Npsh && double.IsFinite(NpshAvailable))
                context.DrawLine(new Pen(SecondaryBrush, 1.5) { DashStyle = new DashStyle([4, 2.7], 0), DashCap = PenLineCap.Flat }, new Point(DetailPlot.Left, SmallY(NpshAvailable)), new Point(DetailPlot.Right, SmallY(NpshAvailable)));
            if (WorkingPoint is { } p && double.IsFinite(DetailOf(p))) context.DrawEllipse(detail, new Pen(Background, 1.5), new Point(X(p.Flow), SmallY(DetailOf(p))), 4.5, 4.5);
            context.Pop();
        }
        if (WorkingPoint is { } point)
        {
            var at = new Point(X(point.Flow), Math.Clamp(Y(point.Head), -1e5, 1e5));
            var pen = new Pen(Foreground, 1) { DashStyle = new DashStyle([3, 3], 0) };
            context.DrawLine(pen, at, new Point(at.X, main.Bottom));
            context.DrawLine(pen, at, new Point(main.Left, at.Y));
            context.DrawEllipse(Background, new Pen(BrushFor(Findings.Count == 0 ? Tone.Success : Findings.Max(f => f.Tone)), 3), at, 6, 6);
            boxes.Add(new Rect(at.X - 7, at.Y - 7, 14, 14));
        }
        DrawLimitNames(context, boxes);
        DrawPointer(context, now ?? pump);

        double SmallY(double value) => DetailPlot.Bottom - (value - small.Min) / (small.Max - small.Min) * DetailPlot.Height;
    }

    private void DrawPointer(DrawingContext context, PumpCurve curve)
    {
        if (_pointer is not { } flow || flow > _x.Max) return;
        var x = X(flow);
        context.DrawLine(new Pen(LineBrush, 1), new Point(x, Plot.Top), new Point(x, DetailPlot.IsEmpty ? Plot.Bottom : DetailPlot.Bottom));
        var rows = new List<(Brush?, string, string)>();
        var point = curve.At(flow);
        if (point is not null) rows.Add((SeriesBrush(0), UiTexts.Get("Head"), ValueText(point.Head)));
        if (Pipes is { } system) rows.Add((SeriesBrush(1), UiTexts.Get("Pipes"), ValueText(system.HeadAt(flow))));
        if (point is not null)
        {
            if (double.IsFinite(point.Efficiency)) rows.Add((Detail == PumpDetail.Efficiency ? SeriesBrush(2) : null, UiTexts.Get("Efficiency"), Percent(point.Efficiency)));
            if (double.IsFinite(point.Power)) rows.Add((Detail == PumpDetail.Power ? SeriesBrush(2) : null, UiTexts.Get("Pump power"), PowerText(point.Power)));
            if (double.IsFinite(point.NpshRequired)) rows.Add((Detail == PumpDetail.Npsh ? SeriesBrush(2) : null, UiTexts.Get("NPSH needed"), ValueText(point.NpshRequired)));
        }
        DrawTip(context, new Point(x, Plot.Top), FlowText(flow), rows);
    }

    private static IEnumerable<PumpPoint> Along(PumpCurve curve)
    {
        const int steps = 100;
        double from = curve.Points[0].Flow, to = curve.LargestFlow;
        for (var i = 0; i <= steps; i++) if (curve.At(i == steps ? to : from + (to - from) * i / steps) is { } point) yield return point;
    }

    private Point[] Path(PumpCurve curve, Func<PumpPoint, double> y) => [.. Along(curve).Select(p => new Point(X(p.Flow), Math.Clamp(y(p), -1e5, 1e5)))];

    private static void DrawPath(DrawingContext context, Pen pen, Point[] points, List<Rect> boxes)
    {
        if (points.Length < 2) return;
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            g.BeginFigure(points[0], false, false);
            g.PolyLineTo(points[1..], true, true);
        }
        context.DrawGeometry(null, pen, geometry);
        for (var i = 1; i < points.Length; i++) boxes.Add(new Rect(points[i - 1], points[i]));
    }

    private protected override void PointAt(Point at)
    {
        if (!Plot.IsEmpty) SetPointer(_x.Min + Math.Clamp((at.X - Plot.Left) / Plot.Width, 0, 1) * (_x.Max - _x.Min));
    }

    private protected override void MovePointer(int steps)
    {
        if (Plot.IsEmpty) return;
        var step = (_x.Max - _x.Min) / 50;
        SetPointer(_pointer is { } p ? Math.Clamp(p + steps * step, _x.Min, _x.Max) : WorkingPoint?.Flow ?? _x.Min);
    }

    private protected override void ClearPointer() => SetPointer(null);

    private void SetPointer(double? flow)
    {
        if (_pointer == flow) return;
        _pointer = flow;
        InvalidateVisual();
    }
}
