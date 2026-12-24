using System.Text;

namespace UILibrary.Wpf.Barcodes;

/// <summary>Makes the codes of bars. Each gives its modules from left to right, and the text with its check digit.</summary>
internal static class LinearWriter
{
    // Widths of bar, space, bar and so on, by the value of the symbol. 103 to 105 start, 106 stops.
    private static readonly string[] Widths128 = ("212222 222122 222221 121223 121322 131222 122213 122312 132212 221213 221312 231212 112232 122132 122231 113222 123122 123221 223211 221132 221231 213212 " +
        "223112 312131 311222 321122 321221 312212 322112 322211 212123 212321 232121 111323 131123 131321 112313 132113 132311 211313 231113 231311 112133 112331 132131 113123 113321 133121 313121 211331 " +
        "231131 213113 213311 213131 311123 311321 331121 312113 312311 332111 314111 221411 431111 111224 111422 121124 121421 141122 141221 112214 112412 122114 122411 142112 142211 241211 221114 413111 " +
        "241112 134111 111242 121142 121241 114212 124112 124211 411212 421112 421211 212141 214121 412121 111143 111341 131141 114113 114311 411113 411311 113141 114131 311141 411131 211412 211214 211232 2331112").Split(' ');

    private const string Letters39 = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ-. $/+%*";
    // Nine bars and spaces each, from the highest bit. A 1 is wide.
    private static readonly int[] Wide39 =
    [
        0x034, 0x121, 0x061, 0x160, 0x031, 0x130, 0x070, 0x025, 0x124, 0x064, 0x109, 0x049, 0x148, 0x019, 0x118, 0x058, 0x00D, 0x10C, 0x04C, 0x01C, 0x103, 0x043,
        0x142, 0x013, 0x112, 0x052, 0x007, 0x106, 0x046, 0x016, 0x181, 0x0C1, 0x1C0, 0x091, 0x190, 0x0D0, 0x085, 0x184, 0x0C4, 0x0A8, 0x0A2, 0x08A, 0x02A, 0x094,
    ];

    private static readonly string[] Digits = ["0001101", "0011001", "0010011", "0111101", "0100011", "0110001", "0101111", "0111011", "0110111", "0001011"];
    // Which of the left digits are mirrored tells the first digit.
    private static readonly string[] Mirrored = ["000000", "001011", "001101", "001110", "010011", "011001", "011100", "010101", "010110", "011010"];

    public static bool[] Code128(string text)
    {
        for (var i = 0; i < text.Length; i++)
            if (text[i] > 127) throw new FormatException($"Code 128 cannot hold \"{Barcode.CharacterAt(text, i)}\". It takes English letters, digits and signs. Use a Data Matrix or QR code.");

        // Set 0 has control characters and capitals, set 1 all letters, set 2 pairs of digits. What the rest of the text costs in each set, from the end to the start.
        static int ValueOf(char c, int set) => set == 0 ? c < 32 ? c + 64 : c < 96 ? c - 32 : -1 : c >= 32 ? c - 32 : -1;
        bool IsPair(int i) => i + 1 < text.Length && char.IsAsciiDigit(text[i]) && char.IsAsciiDigit(text[i + 1]);
        const int never = 1_000_000;
        var cost = new int[text.Length + 1, 3];
        var stays = new int[text.Length, 3];
        for (var i = text.Length - 1; i >= 0; i--)
        {
            for (var set = 0; set < 2; set++) stays[i, set] = (ValueOf(text[i], set) >= 0 ? 1 : 2) + cost[i + 1, set];
            stays[i, 2] = IsPair(i) ? 1 + cost[i + 2, 2] : never;
            for (var set = 0; set < 3; set++) cost[i, set] = Math.Min(stays[i, set], 1 + Enumerable.Range(0, 3).Min(other => stays[i, other]));
        }

        var now = new[] { 1, 0, 2 }.MinBy(set => stays[0, set]);
        var symbols = new List<int> { 103 + now };
        for (var i = 0; i < text.Length;)
        {
            if (cost[i, now] < stays[i, now])
            {
                now = new[] { 1, 0, 2 }.MinBy(set => stays[i, set]);
                symbols.Add(101 - now);
            }
            if (now == 2)
            {
                symbols.Add((text[i] - '0') * 10 + text[i + 1] - '0');
                i += 2;
                continue;
            }
            if (ValueOf(text[i], now) is >= 0 and var value) symbols.Add(value);
            else symbols.AddRange([98, ValueOf(text[i], 1 - now)]); // only this one from the other set
            i++;
        }
        symbols.Add(symbols.Select((s, i) => s * Math.Max(i, 1)).Sum() % 103);
        symbols.Add(106);
        return [.. symbols.SelectMany(s => Widths128[s].SelectMany((w, i) => Enumerable.Repeat(i % 2 == 0, w - '0')))];
    }

    public static bool[] Code39(string text)
    {
        for (var i = 0; i < text.Length; i++)
            if (text[i] == '*' || !Letters39.Contains(text[i]))
                throw new FormatException($"Code 39 cannot hold \"{Barcode.CharacterAt(text, i)}\". It takes capitals, digits, spaces and - . $ / + %. Use Code 128.");
        var modules = new List<bool>();
        foreach (var letter in $"*{text}*")
        {
            if (modules.Count > 0) modules.Add(false);
            for (var i = 0; i < 9; i++) modules.AddRange(Enumerable.Repeat(i % 2 == 0, (Wide39[Letters39.IndexOf(letter)] >> 8 - i & 1) != 0 ? 3 : 1));
        }
        return [.. modules];
    }

    /// <param name="text">The digits, with or without the check digit.</param>
    /// <param name="length">How many there are with it: 13, 12 or 8.</param>
    /// <param name="name">The kind, for a message.</param>
    public static (bool[] Modules, string Text) Retail(string text, int length, string name)
    {
        if (!text.All(char.IsAsciiDigit) || text.Length != length && text.Length != length - 1)
            throw new FormatException($"{name} takes {length} digits, or {length - 1} without the check digit.");
        // Counted from the right, every other digit weighs 3.
        var check = (10 - text.Take(length - 1).Select((c, i) => (c - '0') * ((length - i) % 2 == 0 ? 3 : 1)).Sum() % 10) % 10;
        if (text.Length == length - 1) text += check;
        else if (text[^1] - '0' != check) throw new FormatException($"The check digit of {text} is wrong: it is {text[^1]}, and should be {check}. A digit may be mistyped.");

        // A UPC-A code is an EAN-13 code that starts with 0.
        var digits = length == 12 ? "0" + text : text;
        var half = length == 8 ? 4 : 6;
        var mirrored = length == 8 ? "0000" : Mirrored[digits[0] - '0'];
        if (length != 8) digits = digits[1..];
        var bits = new StringBuilder("101");
        for (var i = 0; i < half; i++)
        {
            var pattern = Digits[digits[i] - '0'];
            // The mirrored digit is the right-hand one, backwards.
            bits.Append(mirrored[i] == '0' ? pattern : string.Concat(pattern.Reverse().Select(b => b == '0' ? '1' : '0')));
        }
        bits.Append("01010");
        foreach (var digit in digits[half..]) bits.Append(string.Concat(Digits[digit - '0'].Select(b => b == '0' ? '1' : '0')));
        bits.Append("101");
        return ([.. bits.ToString().Select(b => b == '1')], text);
    }
}
