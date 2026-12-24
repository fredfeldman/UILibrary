using System.Globalization;

namespace UILibrary.Data;

/// <summary>Made-up values, to try a screen without equipment.</summary>
/// <remarks>
/// Addresses: "sine 20 80 60" swings from 20 to 80 every 60 seconds, "square 10" changes between 0 and 1 every 10 seconds,
/// and "value 5" starts at 5 and can be written.
/// </remarks>
public sealed class SimulatedConnection(string name, TimeProvider? clock = null) : PointConnection(name)
{
    private sealed class Wave(string kind, double[] numbers)
    {
        public string Kind { get; } = kind;
        public double[] Numbers { get; } = numbers;
    }

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public override object ParseAddress(string address)
    {
        var words = address.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var numbers = words.Skip(1).Select(w => double.TryParse(w, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : double.NaN).ToArray();
        var kind = words.FirstOrDefault()?.ToLowerInvariant();
        var good = numbers.All(double.IsFinite) && kind switch
        {
            "sine" => numbers.Length == 3 && numbers[2] > 0, "square" => numbers.Length == 1 && numbers[0] > 0, "value" => numbers.Length == 1, _ => false,
        };
        return good ? new Wave(kind!, numbers) : throw new FormatException($"\"{address}\" is no simulated value. Use \"sine 20 80 60\", \"square 10\" or \"value 5\".");
    }

    public override Task<IReadOnlyList<PointReading>> ReadAsync(IReadOnlyList<object> addresses, CancellationToken cancellation)
    {
        var seconds = (_clock.GetUtcNow() - DateTimeOffset.UnixEpoch).TotalSeconds;
        return Task.FromResult<IReadOnlyList<PointReading>>([.. addresses.Cast<Wave>().Select(w => new PointReading(w.Kind switch
        {
            "sine" => (w.Numbers[0] + w.Numbers[1]) / 2 + (w.Numbers[1] - w.Numbers[0]) / 2 * Math.Sin(seconds % w.Numbers[2] / w.Numbers[2] * 2 * Math.PI),
            "square" => Math.Floor(seconds / w.Numbers[0]) % 2,
            _ => w.Numbers[0],
        }))]);
    }

    public override Task WriteAsync(object address, double? value, CancellationToken cancellation)
    {
        if (address is not Wave { Kind: "value" } wave || value is null) throw new InvalidOperationException("Only \"value\" can be written.");
        wave.Numbers[0] = value.Value;
        return Task.CompletedTask;
    }
}
