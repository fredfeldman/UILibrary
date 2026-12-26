using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

public enum ActuatorKind { Valve, Damper }

/// <summary>How far the position is from the command.</summary>
public enum PositionState
{
    /// <summary>The position or the command is not known.</summary>
    Unknown,
    InPlace,
    /// <summary>On its way, or still within the <see cref="UiPositionIndicator.ResponseTime"/>.</summary>
    Moving,
    /// <summary>It did not move in that time, and it is not where it should be.</summary>
    Stuck,
}

/// <summary>A control valve or damper with the position it is told to take and the one it has, in percent open. It says so when the two stay apart.</summary>
public class UiPositionIndicator : UiInstrument
{
    private static DependencyProperty Add<T>(string name, T value, PropertyChangedCallback? changed = null, ValidateValueCallback? isValid = null) =>
        DependencyProperty.Register(name, typeof(T), typeof(UiPositionIndicator), new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender, changed), isValid);

    public static readonly DependencyProperty KindProperty = Add(nameof(Kind), ActuatorKind.Valve);
    public static readonly DependencyProperty CommandProperty = Add(nameof(Command), double.NaN, (d, _) => ((UiPositionIndicator)d).Check());
    public static readonly DependencyProperty PositionProperty = Add(nameof(Position), double.NaN, (d, _) => ((UiPositionIndicator)d).Check());
    public static readonly DependencyProperty ToleranceProperty = Add(nameof(Tolerance), 3.0, (d, _) => ((UiPositionIndicator)d).Check(), v => (double)v is >= 0 and <= 100);
    public static readonly DependencyProperty ResponseTimeProperty = Add(nameof(ResponseTime), TimeSpan.FromSeconds(30), null, v => (TimeSpan)v >= TimeSpan.Zero && (TimeSpan)v < TimeSpan.FromDays(20));
    private static readonly DependencyPropertyKey StateKey = DependencyProperty.RegisterReadOnly(nameof(State), typeof(PositionState), typeof(UiPositionIndicator),
        new FrameworkPropertyMetadata(PositionState.Unknown, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiPositionIndicator)d).StateChanged?.Invoke(d, EventArgs.Empty)));
    public static readonly DependencyProperty StateProperty = StateKey.DependencyProperty;

    private readonly DispatcherTimer _timer = new();
    private double _from;
    private string _description;

    public UiPositionIndicator()
    {
        _description = Description;
        _timer.Tick += (_, _) =>
        {
            _timer.Stop();
            if (State == PositionState.Moving) Show(PositionState.Stuck);
        };
    }

    public ActuatorKind Kind { get => (ActuatorKind)GetValue(KindProperty); set => SetValue(KindProperty, value); }
    /// <summary>The position asked for, in percent open. NaN when it is not known.</summary>
    public double Command { get => (double)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }
    /// <summary>The position measured, in percent open. NaN has no signal.</summary>
    public double Position { get => (double)GetValue(PositionProperty); set => SetValue(PositionProperty, value); }
    /// <summary>A difference up to this, in percent, is in place.</summary>
    public double Tolerance { get => (double)GetValue(ToleranceProperty); set => SetValue(ToleranceProperty, value); }
    /// <summary>How long it may stand still away from the command, 30 seconds to begin with.</summary>
    public TimeSpan ResponseTime { get => (TimeSpan)GetValue(ResponseTimeProperty); set => SetValue(ResponseTimeProperty, value); }
    public PositionState State => (PositionState)GetValue(StateProperty);
    public event EventHandler? StateChanged;

    private void Check()
    {
        if (!double.IsFinite(Position) || !double.IsFinite(Command)) { _timer.Stop(); Show(PositionState.Unknown); return; }
        if (Math.Abs(Position - Command) <= Tolerance + 1e-9) { _timer.Stop(); Show(PositionState.InPlace); return; }
        // A controller changes its command all the time, so that gives no new time. Moving does, however slow it is.
        if (State is not (PositionState.Moving or PositionState.Stuck) || Math.Abs(Position - _from) > 1)
        {
            _from = Position;
            _timer.Stop();
            _timer.Interval = ResponseTime;
            _timer.Start();
            Show(PositionState.Moving);
        }
        else Show(State);
    }

    private void Show(PositionState state)
    {
        SetValue(StateKey, state);
        var old = _description;
        _description = Description;
        RaiseDescriptionChanged(old);
    }

    private static string Percent(double value) => $"{value.ToString("0", CultureInfo.CurrentCulture)} %";
    private string StateWords => State switch
    {
        PositionState.InPlace => Position <= 0.5 ? UiTexts.Get("Closed") : Position >= 99.5 ? UiTexts.Get("Open") : UiTexts.Get("In place"),
        PositionState.Moving => Command > Position ? UiTexts.Get("Opening") : UiTexts.Get("Closing"),
        PositionState.Stuck => UiTexts.Get("Does not follow"),
        _ => double.IsFinite(Position) ? UiTexts.Get("No command known") : UiTexts.Get("No signal"),
    };
    private Tone Tone => State switch { PositionState.InPlace => Tone.Success, PositionState.Moving => Tone.Accent, PositionState.Stuck => Tone.Danger, _ => Tone.Neutral };

    public override string Description => (double.IsFinite(Position) ? UiTexts.Fill($"{Percent(Position)} open, ") : "") + StateWords + (double.IsFinite(Command) && State != PositionState.InPlace ? UiTexts.Fill($", command {Percent(Command)}") : "");

    protected override Size NaturalSize => new(230, 110);

    protected override void Draw(DrawingContext context, Size size)
    {
        double y = 0;
        if (!string.IsNullOrEmpty(Label))
        {
            var label = Text(Label, FontSize, SecondaryBrush, maxWidth: size.Width);
            context.DrawText(label, default);
            y = label.Height + 4;
        }
        var line = Text("0", SmallSize, SecondaryBrush).Height;
        var picture = Math.Min(Math.Min(size.Height - y - 24, size.Width * 0.3), 72);
        var brush = State == PositionState.Stuck ? DangerBrush : AccentBrush;
        var isOpen = double.IsFinite(Position) ? Math.Clamp(Position / 100, 0, 1) : double.NaN;
        var left = 0.0;
        if (picture >= 20)
        {
            var box = new Rect(0, y, picture, picture);
            if (Kind == ActuatorKind.Damper) DrawDamper(context, box, isOpen, brush); else DrawValve(context, box, isOpen, brush);
            left = picture + 14;
        }
        var number = Text(double.IsFinite(Position) ? Percent(Position) : "—", FontSize * 1.7, Foreground, bold: true, maxWidth: size.Width - left);
        context.DrawText(number, new Point(left, y));
        DrawState(context, Tone, StateWords, new Point(left, y + number.Height), size.Width - left);
        if (double.IsFinite(Command) && y + number.Height + 2 * line <= size.Height - 20)
            context.DrawText(Text(UiTexts.Fill($"Command {Percent(Command)}"), SmallSize, SecondaryBrush, maxWidth: size.Width - left), new Point(left, y + number.Height + line + 1));

        // The scale, with the command as a mark above it.
        var bar = new Rect(0, Math.Max(size.Height - 9, y), size.Width, 8);
        context.DrawRoundedRectangle(TrackBrush, null, bar, 4, 4);
        if (double.IsFinite(isOpen))
        {
            context.PushClip(new RectangleGeometry(bar, 4, 4));
            context.DrawRectangle(brush, null, new Rect(bar.X, bar.Y, bar.Width * isOpen, bar.Height));
            context.Pop();
        }
        if (!double.IsFinite(Command)) return;
        var x = Math.Clamp(bar.X + bar.Width * Math.Clamp(Command / 100, 0, 1), 5, Math.Max(size.Width - 5, 5));
        context.DrawGeometry(Foreground, new Pen(Background, 1), Polygon(new(x, bar.Top + 3), new(x + 5, bar.Top - 6), new(x - 5, bar.Top - 6)));
    }

    /// <summary>A valve body of two cones. They fill from the middle as it opens.</summary>
    private void DrawValve(DrawingContext context, Rect box, double isOpen, Brush? brush)
    {
        double middle = box.X + box.Width / 2, axis = box.Y + box.Height * 0.66, half = box.Height * 0.3;
        Geometry[] cones = [Polygon(new(box.X + 1, axis - half), new(middle, axis), new(box.X + 1, axis + half)), Polygon(new(box.Right - 1, axis - half), new(middle, axis), new(box.Right - 1, axis + half))];
        var pen = new Pen(Foreground, 1.75) { LineJoin = PenLineJoin.Round };
        foreach (var cone in cones)
        {
            context.DrawGeometry(TrackBrush, null, cone);
            if (isOpen > 0)
            {
                context.PushClip(new RectangleGeometry(new Rect(middle - box.Width / 2 * isOpen, box.Y, box.Width * isOpen, box.Height)));
                context.DrawGeometry(brush, null, cone);
                context.Pop();
            }
            context.DrawGeometry(null, pen, cone);
        }
        // The stem, with its actuator
        context.DrawLine(pen, new Point(middle, axis), new Point(middle, box.Y + box.Height * 0.3));
        context.DrawRectangle(TrackBrush, pen, new Rect(middle - box.Width * 0.18, box.Y + 1, box.Width * 0.36, box.Height * 0.27));
    }

    /// <summary>A duct seen from the side, with three blades that turn.</summary>
    private void DrawDamper(DrawingContext context, Rect box, double isOpen, Brush? brush)
    {
        var pen = new Pen(Foreground, 1.75);
        context.DrawRectangle(TrackBrush, null, new Rect(box.X, box.Y + 2, box.Width, box.Height - 4));
        context.DrawLine(pen, new Point(box.X, box.Y + 2), new Point(box.Right, box.Y + 2));
        context.DrawLine(pen, new Point(box.X, box.Bottom - 2), new Point(box.Right, box.Bottom - 2));
        var part = (box.Height - 4) / 3;
        for (var i = 0; i < 3; i++)
        {
            var center = new Point(box.X + box.Width / 2, box.Y + 2 + part * (i + 0.5));
            if (double.IsFinite(isOpen))
            {
                // Upright when closed, level when open.
                var angle = (1 - isOpen) * Math.PI / 2;
                var way = new Vector(Math.Cos(angle), Math.Sin(angle)) * (part / 2);
                context.DrawLine(new Pen(brush, 4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, center - way, center + way);
            }
            context.DrawEllipse(Foreground, null, center, 2, 2);
        }
    }
}
