using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>One step of a machine that works in steps: a compressor, a fan or a heater. The app sets it from its data, on the UI thread.</summary>
public sealed class CapacityStage : INotifyPropertyChanged
{
    private bool? _isRunning;
    private bool _isLocked;
    private double _output = 100;
    private string? _fault;

    /// <param name="size">What it gives at full output, such as 30 kW.</param>
    public CapacityStage(string name, double size)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!double.IsFinite(size) || size <= 0) throw new ArgumentOutOfRangeException(nameof(size), size, "A stage has a size above zero.");
        (Name, Size) = (name, size);
    }

    public string Name { get; }
    public double Size { get; }
    /// <summary>Null, the default, when nobody knows.</summary>
    public bool? IsRunning { get => _isRunning; set { if (_isRunning != value) { _isRunning = value; Tell(); } } }
    /// <summary>While it runs, in percent of its size. 100 by default; a stage with a variable speed has other values. NaN has no signal.</summary>
    public double Output { get => _output; set { if (!_output.Equals(value)) { _output = value; Tell(); } } }
    /// <summary>It is well, but may not start now, such as in the pause after a stop, or because somebody switched it off.</summary>
    public bool IsLocked { get => _isLocked; set { if (_isLocked != value) { _isLocked = value; Tell(); } } }
    /// <summary>What is wrong with it, such as "Overload". Null or empty when all is well.</summary>
    public string? Fault { get => _fault; set { if (_fault != value) { _fault = value; Tell(); } } }

    public bool HasFault => !string.IsNullOrEmpty(Fault);
    /// <summary>What it gives now, in the unit of its size. NaN when that is not known.</summary>
    public double Running => IsRunning switch { true => double.IsFinite(Output) ? Size * Math.Clamp(Output, 0, 100) / 100 : double.NaN, false => 0, null => double.NaN };
    /// <summary>What it can give: nothing with a fault, or when it is locked and stands still.</summary>
    public double Available => HasFault || IsLocked && IsRunning != true ? 0 : Size;
    public Tone Tone => HasFault ? Tone.Danger : IsRunning is null ? Tone.Neutral : IsRunning == true ? Tone.Success : IsLocked ? Tone.Warning : Tone.Neutral;
    public string StateText => HasFault ? Fault!
        : IsRunning is not { } runs ? UiTexts.Get("No signal")
        : runs ? !double.IsFinite(Output) ? UiTexts.Get("On, output not known") : Output >= 99.95 ? UiTexts.Get("On") : $"{Output.ToString("0", CultureInfo.CurrentCulture)} %"
        : IsLocked ? UiTexts.Get("Locked") : UiTexts.Get("Off");

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Tell() => PropertyChanged?.Invoke(this, new(null));

    public override string ToString() => $"{Name}, {StateText}";
}

/// <summary>
/// The stages of a compressor pack, a fan wall or a heater: which ones run, how much they give together, and how much is asked for. It switches nothing.
/// </summary>
public class UiCapacityStages : UiInstrument
{
    public static readonly DependencyProperty RequestedProperty = Add(nameof(Requested), double.NaN);
    public static readonly DependencyProperty UnitProperty = Add<string?>(nameof(Unit), "kW");
    public static readonly DependencyProperty FormatProperty = Add(nameof(Format), "0.#");

    private static DependencyProperty Add<T>(string name, T value) => DependencyProperty.Register(name, typeof(T), typeof(UiCapacityStages),
        new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiCapacityStages)d).Tell()));

    private readonly List<CapacityStage> _watched = [];
    private string _description;

    public UiCapacityStages()
    {
        Stages.CollectionChanged += OnStagesChanged;
        _description = Description;
    }

    public ObservableCollection<CapacityStage> Stages { get; } = [];
    /// <summary>What the controller asks for, in the unit of the sizes. NaN, the default, when it is not known.</summary>
    public double Requested { get => (double)GetValue(RequestedProperty); set => SetValue(RequestedProperty, value); }
    /// <summary>Of the sizes. Give the sizes in percent when the real ones are not known.</summary>
    public string? Unit { get => (string?)GetValue(UnitProperty); set => SetValue(UnitProperty, value); }
    /// <summary>.NET number format of the capacity.</summary>
    public string Format { get => (string)GetValue(FormatProperty); set => SetValue(FormatProperty, value); }

    /// <summary>All sizes together.</summary>
    public double Total => Stages.Sum(s => s.Size);
    /// <summary>What the stages give now. NaN while one of them is not known.</summary>
    public double Running => Stages.Count == 0 ? double.NaN : Stages.Sum(s => s.Running);
    /// <summary>What the stages without a fault or a lock can give.</summary>
    public double Available => Stages.Sum(s => s.Available);
    /// <summary>More is asked for than the stages can give now.</summary>
    public bool IsShort => Requested > Available + Total * 1e-9;

    private string Amount(double value) => $"{value.ToString(Format, CultureInfo.CurrentCulture)} {Unit}".Trim();
    private string RunningText => double.IsFinite(Running) ? UiTexts.Fill($"{Amount(Running)} of {Amount(Total)}") : UiTexts.Get("Output not known");
    private string StateText => IsShort ? UiTexts.Fill($"{Amount(Requested)} asked for, only {Amount(Available)} available") : double.IsFinite(Requested) ? UiTexts.Fill($"{Amount(Requested)} asked for") : "";

    public override string Description => Stages.Count == 0 ? UiTexts.Get("No stages")
        : string.Join(". ", new[] { RunningText, StateText, string.Join(", ", Stages.Select(s => $"{s.Name} {s.StateText}")) }.Where(t => t.Length > 0));

    // Weak, because an app keeps its stages longer than its pages.
    private void OnStagesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var gone in _watched.Except(Stages).ToArray())
        {
            _watched.Remove(gone);
            PropertyChangedEventManager.RemoveHandler(gone, OnStageChanged, "");
        }
        foreach (var stage in Stages.Except(_watched).ToArray())
        {
            _watched.Add(stage);
            PropertyChangedEventManager.AddHandler(stage, OnStageChanged, "");
        }
        Tell();
    }

    private void OnStageChanged(object? sender, PropertyChangedEventArgs e) => Tell();

    private void Tell()
    {
        var old = _description;
        _description = Description;
        RaiseDescriptionChanged(old);
        InvalidateVisual();
    }

    protected override Size NaturalSize => new(Math.Clamp(Stages.Count * 74, 260, 640), 230);

    /// <summary>Where the stages were last drawn, for tests.</summary>
    internal IReadOnlyList<(Rect Box, Rect Fill)> Bars { get; private set; } = [];
    internal double RequestMark { get; private set; } = double.NaN;

    protected override void Draw(DrawingContext context, Size size)
    {
        (Bars, RequestMark) = ([], double.NaN);
        double y = 0;
        if (!string.IsNullOrEmpty(Label))
        {
            var label = Text(Label, FontSize, Foreground, bold: true, maxWidth: size.Width);
            context.DrawText(label, default);
            y = label.Height + 4;
        }
        if (Stages.Count == 0)
        {
            context.DrawText(Text(UiTexts.Get("No stages"), FontSize, SecondaryBrush, maxWidth: size.Width), new Point(0, y));
            return;
        }
        var amount = Text(RunningText, FontSize * 1.25, Foreground, bold: true, maxWidth: size.Width);
        context.DrawText(amount, new Point(0, y));
        y += amount.Height + 2;
        if (StateText is { Length: > 0 } state)
        {
            DrawState(context, IsShort ? Tone.Warning : Tone.Accent, state, new Point(0, y), size.Width);
            y += Text("0", SmallSize, Foreground).Height + 4;
        }

        // All together, with a mark at what is asked for.
        const double height = 12;
        y += 8;
        double Along(double value) => Math.Clamp(value / Total, 0, 1) * size.Width;
        context.DrawRoundedRectangle(TrackBrush, null, new Rect(0, y, size.Width, height), 3, 3);
        if (Running > 0) context.DrawRoundedRectangle(AccentBrush, null, new Rect(0, y, Math.Max(Along(Running), 3), height), 3, 3);
        if (Available < Total)
        {
            // What is not there now, thinner.
            var from = Math.Max(Along(Available), Running > 0 ? Along(Running) : 0);
            if (from < size.Width) context.DrawRectangle(WarningBrush, null, new Rect(from, y + height + 2, size.Width - from, 3));
        }
        if (double.IsFinite(Requested))
        {
            var x = RequestMark = Math.Clamp(Along(Requested), 5, Math.Max(size.Width - 5, 5));
            context.DrawGeometry(Foreground, null, Polygon(new(x - 5, y - 8), new(x + 5, y - 8), new(x, y - 1)));
        }
        y += height + 14;

        // One column each, as high as it is big.
        var line = Text("0", SmallSize, Foreground).Height;
        var bottom = size.Height - 2 * line - 6;
        if (bottom - y < 16) return;
        var most = Stages.Max(s => s.Size);
        var wide = size.Width / Stages.Count;
        var bars = new List<(Rect, Rect)>();
        for (var i = 0; i < Stages.Count; i++)
        {
            var stage = Stages[i];
            var width = Math.Max(Math.Min(wide - 8, 64), 2);
            var full = Math.Max((bottom - y) * stage.Size / most, 4);
            var box = new Rect(i * wide + (wide - width) / 2, bottom - full, width, full);
            var isOff = stage.HasFault || stage.IsLocked && stage.IsRunning != true;
            context.DrawRoundedRectangle(isOff ? null : TrackBrush, isOff ? new Pen(BrushFor(stage.Tone), 1.5) { DashStyle = new DashStyle([3, 2], 0) } : null, box, 3, 3);
            var fill = Rect.Empty;
            if (stage.Running > 0)
            {
                var part = Math.Max(full * stage.Running / stage.Size, 3);
                fill = new Rect(box.X, bottom - part, width, part);
                context.DrawRoundedRectangle(stage.HasFault ? DangerBrush : AccentBrush, null, fill, 3, 3);
            }
            bars.Add((box, fill));
            Centered(stage.Name, SecondaryBrush, i, bottom + 4);
            var words = stage.StateText;
            // The mark of the state only where there is room for its words too.
            if (stage.Tone is Tone.Neutral || StateWidth(words) > wide) Centered(words, stage.Tone == Tone.Neutral ? SecondaryBrush : Foreground, i, bottom + 4 + line, stage.Tone != Tone.Neutral);
            else DrawState(context, stage.Tone, words, new Point(i * wide + (wide - StateWidth(words)) / 2, bottom + 4 + line), wide + 1);
        }
        Bars = bars;

        void Centered(string words, Brush? brush, int i, double top, bool bold = false)
        {
            var text = Text(words, SmallSize, brush, bold, wide - 2);
            context.DrawText(text, new Point(i * wide + (wide - text.Width) / 2, top));
        }
    }
}
