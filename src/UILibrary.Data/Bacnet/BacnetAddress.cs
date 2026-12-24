using System.Globalization;

namespace UILibrary.Data.Bacnet;

/// <summary>Where a BACnet value is: a property of an object of a device.</summary>
public sealed record BacnetAddress(int ObjectType, int Instance)
{
    internal const int PresentValue = 85, StatusFlags = 111;

    private static readonly Dictionary<string, int> Types = new()
    {
        ["analog-input"] = 0, ["analog-output"] = 1, ["analog-value"] = 2, ["binary-input"] = 3, ["binary-output"] = 4, ["binary-value"] = 5,
        ["multi-state-input"] = 13, ["multi-state-output"] = 14, ["multi-state-value"] = 19, ["accumulator"] = 23,
        ["integer-value"] = 45, ["large-analog-value"] = 46, ["positive-integer-value"] = 48,
        ["ai"] = 0, ["ao"] = 1, ["av"] = 2, ["bi"] = 3, ["bo"] = 4, ["bv"] = 5, ["mi"] = 13, ["mo"] = 14, ["mv"] = 19,
    };

    /// <summary>Instance number of the device. Null takes the connection's host.</summary>
    public int? Device { get; init; }
    /// <summary>Number of the property. 85 is the present value.</summary>
    public int Property { get; init; } = PresentValue;

    internal uint ObjectId => (uint)ObjectType << 22 | (uint)Instance;

    private const string Help = "Use for example \"analog-input 3\", \"bv 12\", \"device 1001 analog-value 7\" or \"analog-value 7 property 104\".";

    /// <summary>Reads "[device N] type instance [property N]". The type is a name such as "analog-input", its short form "ai", or "object N" for any other number.</summary>
    /// <exception cref="FormatException">The text is no address.</exception>
    public static BacnetAddress Parse(string text)
    {
        var words = new Queue<string>(text.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        FormatException Wrong(string why) => new($"\"{text}\" is no BACnet address: {why}. {Help}");
        int Next(string what, int most) => words.TryDequeue(out var word) && int.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n <= most
            ? n : throw Wrong($"{what} has to be a number from 0 to {most}");
        bool Take(string word)
        {
            if (!words.TryPeek(out var next) || next != word) return false;
            words.Dequeue();
            return true;
        }

        int? device = Take("device") ? Next("the device", 4194302) : null;
        int type;
        if (Take("object")) type = Next("the object type", 1023);
        else if (!words.TryDequeue(out var name)) throw Wrong("the object is missing");
        else if (!Types.TryGetValue(name, out type)) throw Wrong($"\"{name}\" is no known object type");
        var result = new BacnetAddress(type, Next("the instance", 4194302)) { Device = device };
        if (Take("property")) result = result with { Property = Next("the property", 4194303) };
        return words.Count == 0 ? result : throw Wrong($"\"{words.Peek()}\" is too much");
    }
}
