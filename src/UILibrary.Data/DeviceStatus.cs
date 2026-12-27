using System.ComponentModel;

namespace UILibrary.Data;

/// <summary>How well one device on a line answers: how fast, how often not, and when it last did. For a <c>UiBusStatus</c>.</summary>
/// <remarks>A Modbus or BACnet connection keeps one for each of its devices in <see cref="ConnectionStatus.Devices"/>. For equipment of another kind, make your own and tell it with <see cref="AddAnswer"/> and <see cref="AddFailure"/>.</remarks>
public sealed class DeviceStatus : INotifyPropertyChanged
{
    /// <summary>How many of the last questions <see cref="Recent"/> and the figures from it count.</summary>
    public const int RecentCount = 60;

    private readonly Queue<double> _recent = new();
    private string? _name;

    /// <param name="key">What it is called on the line, such as "Unit 5".</param>
    public DeviceStatus(string key) => Key = key;

    public string Key { get; }
    /// <summary>What people call it, such as "Cold room 1". The <see cref="Key"/> until it is set.</summary>
    public string Name
    {
        get => _name ?? Key;
        set
        {
            if (value == Name) return;
            _name = value;
            PropertyChanged?.Invoke(this, new(nameof(Name)));
        }
    }

    /// <summary>Whether it answered the last question. Null before the first one.</summary>
    public bool? IsAnswering { get; private set; }
    /// <summary>Why the last question had no answer, or null.</summary>
    public string? Error { get; private set; }
    public DateTime? LastAnswer { get; private set; }
    /// <summary>Of the last answer, in milliseconds. NaN before the first one.</summary>
    public double ResponseTime { get; private set; } = double.NaN;
    /// <summary>All answers since the start.</summary>
    public long Answers { get; private set; }
    /// <summary>All questions without a good answer since the start. A repeated question counts again.</summary>
    public long Failures { get; private set; }

    /// <summary>The response times of the last questions in milliseconds, oldest first. NaN stands for one without an answer.</summary>
    public IReadOnlyList<double> Recent => [.. _recent];
    /// <summary>Mean of <see cref="Recent"/>.</summary>
    public double MeanTime => _recent.Where(double.IsFinite).DefaultIfEmpty(double.NaN).Average();
    /// <summary>The longest of <see cref="Recent"/>.</summary>
    public double LongestTime => _recent.Where(double.IsFinite).DefaultIfEmpty(double.NaN).Max();
    /// <summary>The part of <see cref="Recent"/> without an answer, in percent.</summary>
    public double RecentFailures => _recent.Count == 0 ? double.NaN : 100.0 * _recent.Count(double.IsNaN) / _recent.Count;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>It answered.</summary>
    /// <param name="time">From the question to the end of the answer.</param>
    /// <param name="at">Null takes now.</param>
    public void AddAnswer(TimeSpan time, DateTime? at = null)
    {
        Put(Math.Max(time.TotalMilliseconds, 0));
        (IsAnswering, Error, LastAnswer, ResponseTime) = (true, null, at ?? DateTime.Now, Math.Max(time.TotalMilliseconds, 0));
        Answers++;
        PropertyChanged?.Invoke(this, new(null));
    }

    /// <summary>It gave no answer, or a damaged one.</summary>
    public void AddFailure(string error)
    {
        Put(double.NaN);
        (IsAnswering, Error) = (false, error);
        Failures++;
        PropertyChanged?.Invoke(this, new(null));
    }

    private void Put(double time)
    {
        if (_recent.Count == RecentCount) _recent.Dequeue();
        _recent.Enqueue(time);
    }
}

/// <summary>One question to a device, on its way from the background to a <see cref="DeviceStatus"/>.</summary>
internal readonly record struct DeviceReport(string Device, TimeSpan Time, string? Error, DateTime At);
