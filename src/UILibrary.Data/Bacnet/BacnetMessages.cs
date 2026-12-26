using System.Buffers.Binary;
using System.Text;

namespace UILibrary.Data.Bacnet;

/// <summary>Writes the tagged data of BACnet messages.</summary>
internal sealed class BacnetWriter
{
    private readonly List<byte> _bytes = [];

    public byte[] ToArray() => [.. _bytes];
    public BacnetWriter Raw(params ReadOnlySpan<byte> bytes) { _bytes.AddRange(bytes); return this; }
    public BacnetWriter Open(int tag) => Raw((byte)(tag << 4 | 0x0E));
    public BacnetWriter End(int tag) => Raw((byte)(tag << 4 | 0x0F));
    public BacnetWriter Context(int tag, uint value) => Number(tag, 0x08, value);
    public BacnetWriter ObjectId(int tag, uint id) => Raw((byte)(tag << 4 | 0x0C)).Raw32(id);

    private BacnetWriter Number(int tag, int kind, uint value)
    {
        Span<byte> four = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(four, value);
        var skip = value > 0xFFFFFF ? 0 : value > 0xFFFF ? 1 : value > 0xFF ? 2 : 3;
        return Raw((byte)(tag << 4 | kind | 4 - skip)).Raw(four[skip..]);
    }

    private BacnetWriter Raw32(uint value)
    {
        Span<byte> four = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(four, value);
        return Raw(four);
    }

    /// <summary>The value in the type that the object has.</summary>
    public BacnetWriter Value(BacnetAddress target, double? value)
    {
        if (value is not { } number) return Raw(0x00);
        var whole = Math.Round(number, MidpointRounding.AwayFromZero);
        ArgumentOutOfRangeException Outside(string what) => new(nameof(value), value, $"The object takes {what}.");
        switch (target.ObjectType)
        {
            case 0 or 1 or 2: return float.IsFinite((float)number) ? Raw(0x44).Raw32(BitConverter.SingleToUInt32Bits((float)number)) : throw Outside("a smaller number");
            case 3 or 4 or 5: return number is 0 or 1 ? Number(9, 0, (uint)number) : throw Outside("0 or 1");
            case 13 or 14 or 19: return whole is >= 1 and <= uint.MaxValue ? Number(2, 0, (uint)whole) : throw Outside("a state from 1");
            case 48: return whole is >= 0 and <= uint.MaxValue ? Number(2, 0, (uint)whole) : throw Outside("a whole number from 0");
            case 45: return whole is >= int.MinValue and <= int.MaxValue ? Raw(0x34).Raw32((uint)(int)whole) : throw Outside("a whole number");
            case 46:
                var eight = new byte[8];
                BinaryPrimitives.WriteDoubleBigEndian(eight, number);
                return Raw(0x55, 0x08).Raw(eight);
            default: throw new InvalidOperationException("Objects of this type cannot be written.");
        }
    }
}

internal readonly record struct BacnetObjectId(uint Id);

internal readonly record struct BacnetTag(int Number, bool IsContext, bool IsOpening, bool IsClosing, int Length);

/// <summary>Reads the tagged data of BACnet messages. Anything that does not fit is an <see cref="InvalidDataException"/>.</summary>
internal sealed class BacnetReader(ReadOnlyMemory<byte> data)
{
    private int _at;

    public bool AtEnd => _at >= data.Length;

    public ReadOnlySpan<byte> Take(int count)
    {
        if (count < 0 || count > data.Length - _at) throw new InvalidDataException("The BACnet message is cut off.");
        _at += count;
        return data.Span.Slice(_at - count, count);
    }

    public byte Byte() => Take(1)[0];
    public int UInt16() => BinaryPrimitives.ReadUInt16BigEndian(Take(2));

    public BacnetTag Tag()
    {
        var first = Byte();
        var number = first >> 4 == 15 ? Byte() : first >> 4;
        var context = (first & 8) != 0;
        var length = first & 7;
        if (context && length == 6) return new(number, true, true, false, 0);
        if (context && length == 7) return new(number, true, false, true, 0);
        if (length == 5)
        {
            length = Byte();
            if (length == 254) length = UInt16();
            else if (length == 255) length = (int)Math.Min(BinaryPrimitives.ReadUInt32BigEndian(Take(4)), int.MaxValue);
        }
        return new(number, context, false, false, length);
    }

    /// <summary>Whether the next tag is this one, which is then passed.</summary>
    public bool Next(int number, bool opening = false, bool closing = false)
    {
        if (AtEnd) return false;
        var before = _at;
        if (Tag() is var tag && tag.IsContext && tag.Number == number && tag.IsOpening == opening && tag.IsClosing == closing)
        {
            if (!opening && !closing) _at = before;
            return true;
        }
        _at = before;
        return false;
    }

    public uint Context(int number)
    {
        if (!Next(number)) throw new InvalidDataException("The BACnet message has another form than expected.");
        return Unsigned(Take(Tag().Length));
    }

    public void Expect(int number, bool opening)
    {
        if (!Next(number, opening, !opening)) throw new InvalidDataException("The BACnet message has another form than expected.");
    }

    public static uint Unsigned(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length > 4) throw new InvalidDataException("A BACnet number is too long.");
        uint value = 0;
        foreach (var b in bytes) value = value << 8 | b;
        return value;
    }

    /// <summary>A value up to its closing tag: a number, status flags as their bits, or a reason why it is neither.</summary>
    public PointReading Value(int closing)
    {
        PointReading? result = null;
        while (!Next(closing, closing: true))
        {
            var tag = Tag();
            if (tag.IsOpening || tag.IsClosing) { Skip(tag); result = PointReading.Failed("The value is not a number"); continue; }
            var content = tag is { IsContext: false, Number: 1 } ? default : Take(tag.Length); // a boolean is in the tag itself
            var next = tag.IsContext ? PointReading.Failed("The value is not a number") : (tag.Number, content.Length) switch
            {
                (0, _) => PointReading.Failed("The value is empty"),
                (1, _) => new(tag.Length),
                (2 or 9, >= 1 and <= 4) => new(Unsigned(content)),
                (3, >= 1 and <= 4) => new((int)(Unsigned(content) << 32 - 8 * content.Length) >> 32 - 8 * content.Length),
                (4, 4) => new(BinaryPrimitives.ReadSingleBigEndian(content)),
                (5, 8) => new(BinaryPrimitives.ReadDoubleBigEndian(content)),
                (8, 2) => new(content[1] >> 4), // status flags: in alarm, fault, overridden, out of service
                _ => PointReading.Failed("The value is not a number"),
            };
            result = result is null ? next : PointReading.Failed("The value is a list");
        }
        return result ?? PointReading.Failed("The value is empty");
    }

    /// <summary>Everything up to a closing tag: texts, numbers and object identifiers. What is something else is left out.</summary>
    public List<object> Contents(int closing)
    {
        var result = new List<object>();
        while (!Next(closing, closing: true))
        {
            var tag = Tag();
            if (tag.IsClosing) throw new InvalidDataException("The BACnet message has another form than expected.");
            if (tag.IsOpening) { Skip(tag); continue; }
            var content = tag is { IsContext: false, Number: 1 } ? default : Take(tag.Length);
            if (tag.IsContext) continue;
            switch (tag.Number, content.Length)
            {
                case (2 or 9, >= 1 and <= 4): result.Add(Unsigned(content)); break;
                case (7, >= 1): result.Add(Text(content)); break;
                case (12, 4): result.Add(new BacnetObjectId(Unsigned(content))); break;
            }
        }
        return result;
    }

    // The first byte says how it is written.
    private static string Text(ReadOnlySpan<byte> content) => (content[0] switch
    {
        0 => Encoding.UTF8, 4 => Encoding.BigEndianUnicode, _ => Encoding.Latin1,
    }).GetString(content[1..]).Trim('\0', ' ');

    private void Skip(BacnetTag tag)
    {
        for (var depth = 1; depth > 0;)
        {
            tag = Tag();
            if (tag.IsOpening) depth++;
            else if (tag.IsClosing) depth--;
            else if (tag is not { IsContext: false, Number: 1 }) Take(tag.Length);
        }
    }

    /// <summary>An error class and code up to the closing tag.</summary>
    public string Error(int? closing = null)
    {
        var first = Tag();
        var kind = Unsigned(Take(first.Length));
        var second = Tag();
        var code = Unsigned(Take(second.Length));
        if (closing is { } tag) Expect(tag, false);
        return code switch
        {
            31 => "The device has no such object",
            32 => "The device has no such property",
            40 => "The device does not allow writing this",
            37 => "The value is out of the device's range",
            27 => "The device does not allow reading this",
            _ => $"The device reports BACnet error {kind}/{code}",
        };
    }
}

/// <summary>The requests, without the parts for the network.</summary>
internal static class BacnetRequests
{
    public const int ReadProperty = 12, ReadMultiple = 14, WriteProperty = 15;

    // Takes answers in one piece of up to 1476 bytes.
    private static BacnetWriter Confirmed(byte invoke, int service) => new BacnetWriter().Raw(0x00, 0x05, invoke, (byte)service);

    public static byte[] Read(byte invoke, uint objectId, int property) =>
        Confirmed(invoke, ReadProperty).ObjectId(0, objectId).Context(1, (uint)property).ToArray();

    /// <param name="index">Of a property that is a list: 0 for its length, and from 1 for one of its values.</param>
    public static byte[] ReadPart(byte invoke, uint objectId, int property, int index) =>
        Confirmed(invoke, ReadProperty).ObjectId(0, objectId).Context(1, (uint)property).Context(2, (uint)index).ToArray();

    public static byte[] ReadMany(byte invoke, IEnumerable<(uint ObjectId, int[] Properties)> objects)
    {
        var writer = Confirmed(invoke, ReadMultiple);
        foreach (var (id, properties) in objects)
        {
            writer.ObjectId(0, id).Open(1);
            foreach (var property in properties) writer.Context(0, (uint)property);
            writer.End(1);
        }
        return writer.ToArray();
    }

    public static byte[] Write(byte invoke, BacnetAddress target, double? value, int priority) =>
        Confirmed(invoke, WriteProperty).ObjectId(0, target.ObjectId).Context(1, (uint)target.Property).Open(3).Value(target, value).End(3).Context(4, (uint)priority).ToArray();

    public static byte[] WhoIs(int? device)
    {
        var writer = new BacnetWriter().Raw(0x10, 0x08);
        return (device is { } d ? writer.Context(0, (uint)d).Context(1, (uint)d) : writer).ToArray();
    }

    /// <summary>The values in the answer to <see cref="ReadMany"/>.</summary>
    public static Dictionary<(uint ObjectId, int Property), PointReading> ParseMany(BacnetReader reader) => ParseMany(reader, r => r.Value(4), PointReading.Failed);

    /// <summary>What each property has. The function reads up to closing tag 4.</summary>
    public static Dictionary<(uint ObjectId, int Property), T> ParseMany<T>(BacnetReader reader, Func<BacnetReader, T> value, Func<string, T> failed)
    {
        var values = new Dictionary<(uint, int), T>();
        while (!reader.AtEnd)
        {
            var id = reader.Context(0);
            reader.Expect(1, true);
            while (!reader.Next(1, closing: true))
            {
                var property = (int)reader.Context(2);
                if (reader.Next(3)) reader.Context(3);
                if (reader.Next(4, opening: true)) values[(id, property)] = value(reader);
                else
                {
                    reader.Expect(5, true);
                    values[(id, property)] = failed(reader.Error(5));
                }
            }
        }
        return values;
    }

    public static PointReading ParseOne(BacnetReader reader, uint objectId, int property) => Answer(reader, objectId, property).Value(3);

    /// <summary>The answer to a question for one property, up to its value. Without an object any will do, for a device that was asked without its number.</summary>
    public static BacnetReader Answer(BacnetReader reader, uint? objectId, int property)
    {
        if (reader.Context(0) is var id && objectId is not null && id != objectId || reader.Context(1) != property) throw new InvalidDataException("The device answered another question.");
        if (reader.Next(2)) reader.Context(2);
        reader.Expect(3, true);
        return reader;
    }
}
