using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using UILibrary.Data;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>The devices on a line, with how fast each answers and how often it does not. For finding a bad wire, a wrong address or a line that is too busy.</summary>
/// <remarks>Its height follows the number of devices, so put it in a <see cref="System.Windows.Controls.ScrollViewer"/> when there are many.</remarks>
public class UiBusStatus : UiInstrument
{
    private static DependencyProperty Add<T>(string name, T value) => DependencyProperty.Register(name, typeof(T), typeof(UiBusStatus),
        new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure, (d, e) => ((UiBusStatus)d).OnSource(e)));
    public static readonly DependencyProperty DevicesProperty = Add<IEnumerable<DeviceStatus>?>(nameof(Devices), null);
    public static readonly DependencyProperty SlowAfterProperty = Add(nameof(SlowAfter), double.NaN);
    public static readonly DependencyProperty MaximumFailuresProperty = Add(nameof(MaximumFailures), 5.0);

    private readonly List<DeviceStatus> _watched = [];
    private string _description;

    public UiBusStatus() => _description = Description;

    /// <summary>The devices, such as the <see cref="ConnectionStatus.Devices"/> of a connection. New ones show by themselves when the list tells about them.</summary>
    public IEnumerable<DeviceStatus>? Devices { get => (IEnumerable<DeviceStatus>?)GetValue(DevicesProperty); set => SetValue(DevicesProperty, value); }
    /// <summary>In milliseconds: a mean above this is slow. NaN, the default, judges none.</summary>
    public double SlowAfter { get => (double)GetValue(SlowAfterProperty); set => SetValue(SlowAfterProperty, value); }
    /// <summary>In percent of the last <see cref="DeviceStatus.RecentCount"/> questions: more without an answer are a warning. 5 by default.</summary>
    public double MaximumFailures { get => (double)GetValue(MaximumFailuresProperty); set => SetValue(MaximumFailuresProperty, value); }

    private double LineHeight => Text("0", SmallSize, SecondaryBrush).Height;
    private double RowHeight => LineHeight + 10;
    protected override Size NaturalSize => new(620, (string.IsNullOrEmpty(Label) ? 0 : Text(Label, FontSize, Foreground, true).Height + 4) + LineHeight + 8 + RowHeight * (Math.Max(_watched.Count, 1) + 1) + 2);

    private void OnSource(DependencyPropertyChangedEventArgs e)
    {
        if (e.Property == DevicesProperty)
        {
            // Weak, because the source can outlive this.
            if (e.OldValue is INotifyCollectionChanged old) CollectionChangedEventManager.RemoveHandler(old, OnDevices);
            if (e.NewValue is INotifyCollectionChanged now) CollectionChangedEventManager.AddHandler(now, OnDevices);
            Watch();
        }
        Refresh();
    }

    private void OnDevices(object? sender, NotifyCollectionChangedEventArgs e)
    {
        Watch();
        InvalidateMeasure();
        Refresh();
    }

    private void Watch()
    {
        foreach (var device in _watched) PropertyChangedEventManager.RemoveHandler(device, OnDevice, "");
        _watched.Clear();
        _watched.AddRange(Devices ?? []);
        foreach (var device in _watched) PropertyChangedEventManager.AddHandler(device, OnDevice, "");
    }

    private void OnDevice(object? sender, PropertyChangedEventArgs e) => Refresh();

    private void Refresh()
    {
        var old = _description;
        _description = Description;
        RaiseDescriptionChanged(old);
        InvalidateVisual();
    }

    /// <summary>What the control says about a device.</summary>
    public InstrumentFinding Judge(DeviceStatus device) => device.IsAnswering switch
    {
        null => new(Tone.Neutral, UiTexts.Get("Not asked yet")),
        false => new(Tone.Danger, device.Error ?? UiTexts.Get("Does not answer")),
        _ when device.RecentFailures > MaximumFailures => new(Tone.Warning, UiTexts.Get("Answers not always")),
        _ when device.MeanTime > SlowAfter => new(Tone.Warning, UiTexts.Get("Slow")),
        _ => new(Tone.Success, UiTexts.Get("Answers")),
    };

    /// <summary>One line, such as "3 of 4 answer".</summary>
    public string Summary => _watched.Count == 0 ? UiTexts.Get("No devices") : UiTexts.Fill($"{_watched.Count(d => d.IsAnswering == true)} of {_watched.Count} answer");

    public override string Description => Summary + string.Concat(_watched.Select(d => (Device: d, Finding: Judge(d))).Where(d => d.Finding.Tone is Tone.Warning or Tone.Danger).Select(d => $". {d.Device.Name}: {d.Finding.Text}"));

    private static string Milliseconds(double value) => !double.IsFinite(value) ? "–" : value.ToString(value < 10 ? "0.0" : "#,0", CultureInfo.CurrentCulture) + " ms";

    protected override void Draw(DrawingContext context, Size size)
    {
        var line = LineHeight;
        double top = 0;
        if (!string.IsNullOrEmpty(Label))
        {
            var title = Text(Label, FontSize, Foreground, bold: true, maxWidth: size.Width);
            context.DrawText(title, default);
            top = title.Height + 4;
        }
        var worst = _watched.Count == 0 ? Tone.Neutral : _watched.Max(d => Judge(d).Tone);
        DrawState(context, worst, Summary, new Point(0, top), size.Width);
        top += line + 8;
        if (_watched.Count == 0) return;

        (string Head, double Width, Func<DeviceStatus, string> Of)[] columns =
        [
            (UiTexts.Get("Mean"), 64, d => Milliseconds(d.MeanTime)),
            (UiTexts.Get("Without answer"), 96, d => double.IsFinite(d.RecentFailures) ? UiTexts.Format("{0} %", d.RecentFailures.ToString("0", CultureInfo.CurrentCulture)) : "–"),
            (UiTexts.Get("Longest"), 64, d => Milliseconds(d.LongestTime)),
            (UiTexts.Get("Last answer"), 92, d => d.LastAnswer is { } at ? at.ToString("T", CultureInfo.CurrentCulture) : "–"),
        ];
        // The last columns go first where there is no room.
        var name = Math.Clamp(_watched.Max(d => Text(d.Name, SmallSize, Foreground, true).Width) + 14, 60, Math.Max(size.Width * 0.3, 60));
        var state = Math.Clamp(size.Width * 0.27, 110, 260);
        var shown = columns.Length;
        while (shown > 0 && name + state + columns.Take(shown).Sum(c => c.Width) > size.Width) shown--;
        var chart = size.Width - name - state - columns.Take(shown).Sum(c => c.Width) - 14;
        if (chart < 60) (state, chart) = (state + Math.Max(chart, 0), 0); else chart = Math.Min(chart, 240);
        var numbers = name + state;
        var row = RowHeight;

        context.DrawText(Text(UiTexts.Get("Device"), SmallSize, SecondaryBrush, maxWidth: name - 8), new Point(0, top + 5));
        context.DrawText(Text(UiTexts.Get("State"), SmallSize, SecondaryBrush, maxWidth: state - 8), new Point(name, top + 5));
        var x = numbers;
        for (var c = 0; c < shown; c++)
        {
            x += columns[c].Width;
            var head = Text(columns[c].Head, SmallSize, SecondaryBrush, maxWidth: columns[c].Width - 6);
            context.DrawText(head, new Point(x - head.Width, top + 5));
        }
        if (chart > 0) context.DrawText(Text(UiTexts.Get("Response time"), SmallSize, SecondaryBrush, maxWidth: chart), new Point(x + 14, top + 5));
        // One scale for all, so that they can be compared.
        var most = _watched.Max(d => double.IsFinite(d.LongestTime) ? d.LongestTime : 0);
        foreach (var device in _watched)
        {
            top += row;
            if (top + row > size.Height + 1) return;
            context.DrawLine(new Pen(TrackBrush, 1), new Point(0, Math.Round(top) + 0.5), new Point(size.Width, Math.Round(top) + 0.5));
            context.DrawText(Text(device.Name, SmallSize, Foreground, bold: true, maxWidth: name - 8), new Point(0, top + 5));
            var finding = Judge(device);
            DrawState(context, finding.Tone, finding.Text, new Point(name, top + 5), state - 8);
            x = numbers;
            for (var c = 0; c < shown; c++)
            {
                x += columns[c].Width;
                var text = Text(columns[c].Of(device), SmallSize, Foreground, maxWidth: columns[c].Width - 6);
                context.DrawText(text, new Point(x - text.Width, top + 5));
            }
            if (chart > 0) DrawTimes(context, device.Recent, new Rect(x + 14, top + 3, chart, row - 6), most);
        }
    }

    /// <summary>A column for each question, the newest at the right. One without an answer is a gap between two marks.</summary>
    private void DrawTimes(DrawingContext context, IReadOnlyList<double> times, Rect room, double most)
    {
        var step = room.Width / DeviceStatus.RecentCount;
        for (var i = 0; i < times.Count; i++)
        {
            var x = room.Right - (times.Count - i) * step;
            var width = Math.Max(step - 1, 0.8);
            if (double.IsNaN(times[i]))
            {
                context.DrawRectangle(DangerBrush, null, new Rect(x, room.Y, width, 3));
                context.DrawRectangle(DangerBrush, null, new Rect(x, room.Bottom - 3, width, 3));
                continue;
            }
            var height = most > 0 ? Math.Max(room.Height * times[i] / most, 1) : 1;
            context.DrawRectangle(AccentBrush, null, new Rect(x, room.Bottom - height, width, height));
        }
    }
}
