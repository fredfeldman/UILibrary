using System.Buffers.Binary;

namespace UILibrary.Data.Modbus;

/// <summary>A way to read registers that gives the value somebody expects.</summary>
/// <param name="Address">Where, and in which type and byte order.</param>
/// <param name="Value">What the registers hold when they are read so.</param>
/// <param name="Scale">The value times this is what was expected: 0.1 for a device that sends 215 for 21.5.</param>
public sealed record RegisterMatch(ModbusAddress Address, double Value, double Scale);

/// <summary>Neighboring registers as they came, before anyone decided what they mean.</summary>
public sealed class RegisterBlock
{
    private readonly byte[] _bytes;

    /// <param name="area"><see cref="ModbusArea.InputRegister"/> or <see cref="ModbusArea.HoldingRegister"/>.</param>
    /// <param name="start">The number of the first, counted from 0.</param>
    /// <param name="values">What is in them.</param>
    public RegisterBlock(ModbusArea area, int start, params IEnumerable<ushort> values)
    {
        if (area is not (ModbusArea.InputRegister or ModbusArea.HoldingRegister)) throw new ArgumentException("Only input and holding registers have 16 bits.", nameof(area));
        Values = [.. values];
        if (start < 0 || start + Values.Count > 65536) throw new ArgumentOutOfRangeException(nameof(start), "Registers are from 0 to 65535.");
        (Area, Start) = (area, start);
        _bytes = new byte[Values.Count * 2];
        for (var i = 0; i < Values.Count; i++) BinaryPrimitives.WriteUInt16BigEndian(_bytes.AsSpan(i * 2), Values[i]);
    }

    public ModbusArea Area { get; }
    public int Start { get; }
    public IReadOnlyList<ushort> Values { get; }
    /// <summary>The device they are from. Null when it does not matter.</summary>
    public byte? Unit { get; init; }

    /// <summary>Whether all registers of a value are here.</summary>
    public bool Has(ModbusAddress address) => address.Area == Area && address.Number >= Start && address.Number + address.Length <= Start + Values.Count;

    /// <summary>The value of the registers, read in the type and the byte order of the address.</summary>
    /// <exception cref="ArgumentException">Some of its registers are not here.</exception>
    public double Read(ModbusAddress address) => Has(address) ? address.Decode(_bytes.AsSpan((address.Number - Start) * 2)) : throw new ArgumentException($"\"{address.ToText()}\" is not in this block.", nameof(address));

    /// <summary>
    /// Finds how the registers have to be read to give a value that is known, such as from the display of the device. The likeliest come first: without a scale, and with the byte order of the standard.
    /// By chance other registers can fit too, so compare again when the value has changed.
    /// </summary>
    /// <param name="expected">Not 0, as nearly everything holds a zero.</param>
    /// <param name="tolerance">How far off it may be. Displays round, so 0.05 is good for 21.5.</param>
    public IReadOnlyList<RegisterMatch> Find(double expected, double tolerance)
    {
        if (!double.IsFinite(expected) || expected == 0) throw new ArgumentOutOfRangeException(nameof(expected), "A value that is not 0 is needed.");
        if (!(tolerance >= 0)) throw new ArgumentOutOfRangeException(nameof(tolerance), "The tolerance is not below zero.");
        var found = new List<(int Rank, RegisterMatch Match)>();
        for (var i = 0; i < Values.Count; i++)
            foreach (var way in Ways)
            {
                var address = way with { Area = Area, Number = Start + i, Unit = Unit };
                if (!Has(address)) continue;
                var value = Read(address);
                // The same number as without a sign is no other way to read it.
                if (!double.IsFinite(value) || value >= 0 && address.Type is ModbusType.Int16 or ModbusType.Int32) continue;
                double[] scales = address.Type == ModbusType.Float32 ? [1] : [1, 0.1, 0.01, 0.001];
                for (var s = 0; s < scales.Length; s++)
                {
                    // A step of the device can be larger than the tolerance.
                    if (Math.Abs(value * scales[s] - expected) > Math.Max(tolerance, address.Type == ModbusType.Float32 ? 0 : scales[s] / 2) * (1 + 1e-9)) continue;
                    // Two registers of which one is empty are most likely a single one.
                    found.Add(((s > 0 ? 1 : 0) + (address.Swapped ? 2 : 0) + (address.SwappedBytes ? 4 : 0) + (address.Length == 2 && address.Type != ModbusType.Float32 ? 1 : 0), new(address, value, scales[s])));
                    break;
                }
            }
        return [.. found.OrderBy(f => f.Rank).ThenBy(f => Math.Abs(f.Match.Value * f.Match.Scale - expected)).ThenBy(f => f.Match.Address.Number).Select(f => f.Match)];
    }

    private static readonly ModbusAddress[] Ways = [.. new[] { ModbusType.UInt16, ModbusType.Int16, ModbusType.Float32, ModbusType.UInt32, ModbusType.Int32 }.SelectMany(type =>
        new[] { (false, false), (true, false), (false, true), (true, true) }.Select(order => new ModbusAddress(ModbusArea.HoldingRegister, 0) { Type = type, Swapped = order.Item1, SwappedBytes = order.Item2 }))
        .Where(a => a.Length > 1 || !a.Swapped)];
}
