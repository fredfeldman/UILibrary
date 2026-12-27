using System.Buffers.Binary;
using System.Globalization;

namespace UILibrary.Data.Modbus;

public enum ModbusArea { Coil, DiscreteInput, InputRegister, HoldingRegister }

public enum ModbusType { Bit, Int16, UInt16, Int32, UInt32, Int64, UInt64, Float32, Float64 }

/// <summary>Where a Modbus value is, and how its registers make a number.</summary>
/// <param name="Number">Counted from 0, as it is sent. A manual that calls the first holding register 40001 counts from 1.</param>
public sealed record ModbusAddress(ModbusArea Area, int Number)
{
    public ModbusType Type { get; init; } = ModbusType.UInt16;
    /// <summary>For <see cref="ModbusType.Bit"/> in a register: 0 is the lowest.</summary>
    public int Bit { get; init; }
    /// <summary>The register with the low part comes first. The standard leaves this open, so makers differ.</summary>
    public bool Swapped { get; init; }
    /// <summary>The two bytes of each register are the other way round. Rare, and also possible for a value of one register.</summary>
    public bool SwappedBytes { get; init; }
    /// <summary>The device on the line. Null takes the connection's.</summary>
    public byte? Unit { get; init; }

    public bool IsRegister => Area is ModbusArea.InputRegister or ModbusArea.HoldingRegister;
    /// <summary>Registers, or coils, that it takes up.</summary>
    public int Length => !IsRegister ? 1 : Type switch
    {
        ModbusType.Int32 or ModbusType.UInt32 or ModbusType.Float32 => 2, ModbusType.Int64 or ModbusType.UInt64 or ModbusType.Float64 => 4, _ => 1,
    };

    private const string Help = "Use for example \"holding 100 float32\", \"input 7 int16\", \"holding 12 bit 3\", \"coil 5\", \"discrete 2\", \"40101 float32 swapped\", or \"unit 5 holding 100\".";

    /// <summary>Reads "[unit N] area number [type | bit N] [swapped] [byteswapped]". Instead of the last two, a value of two registers can have the letters of its bytes as in many manuals: abcd, cdab, badc or dcba. A number of five or six digits, such as 40101, is taken as in manuals: the first digit is the area, and the rest counts from 1.</summary>
    /// <exception cref="FormatException">The text is no address.</exception>
    public static ModbusAddress Parse(string text)
    {
        var words = new Queue<string>(text.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        FormatException Wrong(string why) => new($"\"{text}\" is no Modbus address: {why}. {Help}");
        int Next(string what, int most) => words.TryDequeue(out var word) && int.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n <= most
            ? n : throw Wrong($"{what} has to be a number from 0 to {most}");

        bool Take(string word)
        {
            if (!words.TryPeek(out var next) || next != word) return false;
            words.Dequeue();
            return true;
        }

        byte? unit = null;
        if (Take("unit")) unit = (byte)Next("the unit", 255);
        if (!words.TryDequeue(out var areaWord)) throw Wrong("the area is missing");
        ModbusArea area;
        int number;
        if (areaWord.Length is 5 or 6 && areaWord.All(char.IsAsciiDigit))
        {
            area = areaWord[0] switch { '0' => ModbusArea.Coil, '1' => ModbusArea.DiscreteInput, '3' => ModbusArea.InputRegister, '4' => ModbusArea.HoldingRegister, _ => throw Wrong("it starts with none of 0, 1, 3 and 4") };
            number = int.Parse(areaWord.AsSpan(1), CultureInfo.InvariantCulture) - 1;
            if (number is < 0 or > 65535) throw Wrong("the number is out of range");
        }
        else
        {
            area = areaWord switch { "coil" => ModbusArea.Coil, "discrete" => ModbusArea.DiscreteInput, "input" => ModbusArea.InputRegister, "holding" => ModbusArea.HoldingRegister, _ => throw Wrong($"\"{areaWord}\" is no area") };
            number = Next("the address", 65535);
        }
        var result = new ModbusAddress(area, number) { Unit = unit };
        if (!result.IsRegister) result = result with { Type = ModbusType.Bit };
        else if (words.TryDequeue(out var type))
        {
            if (type == "bit") result = result with { Type = ModbusType.Bit, Bit = Next("the bit", 15) };
            else if (!char.IsAsciiDigit(type[0]) && Enum.TryParse<ModbusType>(type, true, out var known)) result = result with { Type = known };
            else throw Wrong($"\"{type}\" is no type");
            if (words.TryPeek(out var letters) && letters is "abcd" or "cdab" or "badc" or "dcba")
            {
                words.Dequeue();
                if (result.Length != 2) throw Wrong($"\"{letters}\" is for a value of two registers");
                result = result with { Swapped = letters is "cdab" or "dcba", SwappedBytes = letters is "badc" or "dcba" };
            }
            else
            {
                if (Take("swapped"))
                {
                    if (result.Length == 1) throw Wrong("only a value of several registers can be swapped");
                    result = result with { Swapped = true };
                }
                if (Take("byteswapped")) result = result with { SwappedBytes = true };
            }
        }
        if (words.Count > 0) throw Wrong($"\"{words.Peek()}\" is too much");
        if (number + result.Length > 65536) throw Wrong("the value goes past the last register");
        return result;
    }

    /// <summary>The text that <see cref="Parse"/> reads, for a file of points.</summary>
    public string ToText()
    {
        var text = (Unit is { } unit ? FormattableString.Invariant($"unit {unit} ") : "") + Area switch
        {
            ModbusArea.Coil => "coil ", ModbusArea.DiscreteInput => "discrete ", ModbusArea.InputRegister => "input ", _ => "holding ",
        } + Number.ToString(CultureInfo.InvariantCulture);
        if (!IsRegister) return text;
        text += Type == ModbusType.Bit ? FormattableString.Invariant($" bit {Bit}") : " " + Type.ToString().ToLowerInvariant();
        return text + (Swapped ? " swapped" : "") + (SwappedBytes ? " byteswapped" : "");
    }

    /// <summary>The number in the bytes of its registers.</summary>
    internal double Decode(ReadOnlySpan<byte> registers)
    {
        Span<byte> b = stackalloc byte[Length * 2];
        Order(registers[..b.Length], b);
        return Type switch
        {
            ModbusType.Bit => BinaryPrimitives.ReadUInt16BigEndian(b) >> Bit & 1,
            ModbusType.Int16 => BinaryPrimitives.ReadInt16BigEndian(b),
            ModbusType.UInt16 => BinaryPrimitives.ReadUInt16BigEndian(b),
            ModbusType.Int32 => BinaryPrimitives.ReadInt32BigEndian(b),
            ModbusType.UInt32 => BinaryPrimitives.ReadUInt32BigEndian(b),
            ModbusType.Int64 => BinaryPrimitives.ReadInt64BigEndian(b),
            ModbusType.UInt64 => BinaryPrimitives.ReadUInt64BigEndian(b),
            ModbusType.Float32 => BinaryPrimitives.ReadSingleBigEndian(b),
            _ => BinaryPrimitives.ReadDoubleBigEndian(b),
        };
    }

    internal byte[] Encode(double value)
    {
        var b = new byte[Length * 2];
        try
        {
            var whole = Math.Round(value, MidpointRounding.AwayFromZero);
            checked
            {
                switch (Type)
                {
                    case ModbusType.Int16: BinaryPrimitives.WriteInt16BigEndian(b, (short)whole); break;
                    case ModbusType.UInt16: BinaryPrimitives.WriteUInt16BigEndian(b, (ushort)whole); break;
                    case ModbusType.Int32: BinaryPrimitives.WriteInt32BigEndian(b, (int)whole); break;
                    case ModbusType.UInt32: BinaryPrimitives.WriteUInt32BigEndian(b, (uint)whole); break;
                    case ModbusType.Int64: BinaryPrimitives.WriteInt64BigEndian(b, (long)whole); break;
                    case ModbusType.UInt64: BinaryPrimitives.WriteUInt64BigEndian(b, (ulong)whole); break;
                    case ModbusType.Float32 when !float.IsFinite((float)value): throw new OverflowException();
                    case ModbusType.Float32: BinaryPrimitives.WriteSingleBigEndian(b, (float)value); break;
                    case ModbusType.Float64: BinaryPrimitives.WriteDoubleBigEndian(b, value); break;
                    // The rest of the register would be written too, with what it was some time ago.
                    default: throw new InvalidOperationException("A single bit of a register cannot be written.");
                }
            }
        }
        catch (OverflowException) { throw new ArgumentOutOfRangeException(nameof(value), value, $"The value does not fit {Type}."); }
        var ordered = new byte[b.Length];
        Order(b, ordered);
        return ordered;
    }

    private void Order(ReadOnlySpan<byte> from, Span<byte> to)
    {
        for (var i = 0; i < from.Length; i += 2)
        {
            var at = Swapped ? from.Length - 2 - i : i;
            (to[at], to[at + 1]) = SwappedBytes ? (from[i + 1], from[i]) : (from[i], from[i + 1]);
        }
    }
}
