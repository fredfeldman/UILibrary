using System.Text;

namespace UILibrary.Wpf.Barcodes;

/// <summary>Makes QR codes of all 40 sizes. The whole text is written one way: digits, capitals with digits, or UTF-8.</summary>
internal static class QrWriter
{
    private const string Capitals = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:";

    // By correction level, then by size 1 to 40.
    private static readonly byte[][] CorrectionPerBlock =
    [
        [7, 10, 15, 20, 26, 18, 20, 24, 30, 18, 20, 24, 26, 30, 22, 24, 28, 30, 28, 28, 28, 28, 30, 30, 26, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30],
        [10, 16, 26, 18, 24, 16, 18, 22, 22, 26, 30, 22, 22, 24, 24, 28, 28, 26, 26, 26, 26, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28],
        [13, 22, 18, 26, 18, 24, 18, 22, 20, 24, 28, 26, 24, 20, 30, 24, 28, 28, 26, 30, 28, 30, 30, 30, 30, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30],
        [17, 28, 22, 16, 22, 28, 26, 26, 24, 28, 24, 28, 22, 24, 24, 30, 28, 28, 26, 28, 30, 24, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30],
    ];
    private static readonly byte[][] Blocks =
    [
        [1, 1, 1, 1, 1, 2, 2, 2, 2, 4, 4, 4, 4, 4, 6, 6, 6, 6, 7, 8, 8, 9, 9, 10, 12, 12, 12, 13, 14, 15, 16, 17, 18, 19, 19, 20, 21, 22, 24, 25],
        [1, 1, 1, 2, 2, 4, 4, 4, 5, 5, 5, 8, 9, 9, 10, 10, 11, 13, 14, 16, 17, 17, 18, 20, 21, 23, 25, 26, 28, 29, 31, 33, 35, 37, 38, 40, 43, 45, 47, 49],
        [1, 1, 2, 2, 4, 4, 6, 6, 8, 8, 8, 10, 12, 16, 12, 17, 16, 18, 21, 20, 23, 23, 25, 27, 29, 34, 34, 35, 38, 40, 43, 45, 48, 51, 53, 56, 59, 62, 65, 68],
        [1, 1, 2, 4, 4, 4, 5, 6, 8, 8, 11, 11, 16, 16, 18, 16, 19, 21, 25, 25, 25, 34, 30, 32, 35, 37, 40, 42, 45, 48, 51, 54, 57, 60, 63, 66, 70, 74, 77, 81],
    ];
    private static readonly int[] LevelBits = [1, 0, 3, 2];

    /// <param name="text">What the code says.</param>
    /// <param name="correction">How much of the code may be damaged.</param>
    /// <param name="mask">One of the 8 patterns laid over the data, or null for the one that is best to read.</param>
    public static bool[,] Write(string text, QrCorrection correction, int? mask = null)
    {
        var level = (int)correction;
        var isDigits = text.All(char.IsAsciiDigit);
        var isCapitals = !isDigits && text.All(c => Capitals.Contains(c));
        var bytes = isDigits || isCapitals ? [] : Encoding.UTF8.GetBytes(text);
        var length = isDigits || isCapitals ? text.Length : bytes.Length;
        var contentBits = isDigits ? length / 3 * 10 + new[] { 0, 4, 7 }[length % 3] : isCapitals ? length / 2 * 11 + length % 2 * 6 : length * 8;

        int CountBits(int v) => isDigits ? v < 10 ? 10 : v < 27 ? 12 : 14 : isCapitals ? v < 10 ? 9 : v < 27 ? 11 : 13 : v < 10 ? 8 : 16;
        var version = Enumerable.Range(1, 40).FirstOrDefault(v => 4 + CountBits(v) + contentBits <= DataBytes(v, level) * 8);
        if (version == 0) throw new FormatException("The text is too long for a QR code. Shorten it, or use a lower correction.");

        var bits = new List<bool>();
        void Add(int value, int count)
        {
            for (var i = count - 1; i >= 0; i--) bits.Add((value >> i & 1) != 0);
        }
        Add(isDigits ? 1 : isCapitals ? 2 : 4, 4);
        Add(length, CountBits(version));
        if (isDigits)
            for (var i = 0; i < length; i += 3)
            {
                var part = text.Substring(i, Math.Min(3, length - i));
                Add(int.Parse(part, System.Globalization.CultureInfo.InvariantCulture), part.Length * 3 + 1);
            }
        else if (isCapitals)
            for (var i = 0; i < length; i += 2)
            {
                var first = Capitals.IndexOf(text[i]);
                if (i + 1 < length) Add(first * 45 + Capitals.IndexOf(text[i + 1]), 11);
                else Add(first, 6);
            }
        else foreach (var value in bytes) Add(value, 8);

        var room = DataBytes(version, level) * 8;
        Add(0, Math.Min(4, room - bits.Count));
        Add(0, (8 - bits.Count % 8) % 8);
        for (var filler = 0xEC; bits.Count < room; filler ^= 0xEC ^ 0x11) Add(filler, 8);
        var data = new byte[bits.Count / 8];
        for (var i = 0; i < bits.Count; i++)
            if (bits[i]) data[i / 8] |= (byte)(0x80 >> i % 8);

        return Draw(version, level, Interleave(data, version, level), mask);
    }

    private static int RawBits(int version)
    {
        var bits = (16 * version + 128) * version + 64;
        if (version < 2) return bits;
        var marks = version / 7 + 2;
        bits -= (25 * marks - 10) * marks - 55;
        return version < 7 ? bits : bits - 36;
    }

    private static int DataBytes(int version, int level) => RawBits(version) / 8 - CorrectionPerBlock[level][version - 1] * Blocks[level][version - 1];

    // Spread over the code, so that one stain hurts each block only a little.
    private static byte[] Interleave(byte[] data, int version, int level)
    {
        int count = Blocks[level][version - 1], correction = CorrectionPerBlock[level][version - 1];
        int small = data.Length / count, large = data.Length % count;
        var blocks = new List<byte[]>();
        for (int i = 0, at = 0; i < count; i++)
        {
            var size = small + (i < count - large ? 0 : 1);
            blocks.Add(data[at..(at + size)]);
            at += size;
        }
        var repairs = blocks.Select(b => ReedSolomon.Qr.Correction(b, correction)).ToList();
        return
        [
            .. Enumerable.Range(0, small + 1).SelectMany(i => blocks.Where(b => i < b.Length).Select(b => b[i])),
            .. Enumerable.Range(0, correction).SelectMany(i => repairs.Select(r => r[i])),
        ];
    }

    private static bool[,] Draw(int version, int level, byte[] content, int? wanted)
    {
        var size = version * 4 + 17;
        bool[,] cells = new bool[size, size], isFixed = new bool[size, size];
        void Set(int x, int y, bool dark) => (cells[x, y], isFixed[x, y]) = (dark, true);

        for (var i = 0; i < size; i++)
        {
            Set(6, i, i % 2 == 0);
            Set(i, 6, i % 2 == 0);
        }
        foreach (var (cx, cy) in new[] { (3, 3), (size - 4, 3), (3, size - 4) })
            for (var dy = -4; dy <= 4; dy++)
                for (var dx = -4; dx <= 4; dx++)
                    if (cx + dx >= 0 && cx + dx < size && cy + dy >= 0 && cy + dy < size) Set(cx + dx, cy + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) is not (2 or 4));
        var marks = MarkPositions(version);
        for (var i = 0; i < marks.Length; i++)
            for (var j = 0; j < marks.Length; j++)
            {
                if ((i, j) == (0, 0) || (i, j) == (0, marks.Length - 1) || (i, j) == (marks.Length - 1, 0)) continue;
                for (var dy = -2; dy <= 2; dy++)
                    for (var dx = -2; dx <= 2; dx++) Set(marks[i] + dx, marks[j] + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
            }
        if (version >= 7)
        {
            var bits = version << 12 | Remainder(version, 12, 0x1F25);
            for (var i = 0; i < 18; i++)
            {
                var dark = (bits >> i & 1) != 0;
                Set(size - 11 + i % 3, i / 3, dark);
                Set(i / 3, size - 11 + i % 3, dark);
            }
        }
        DrawFormat(0);

        // Two columns at a time from the right, up and down in turn, around the timing column.
        var at = 0;
        for (var right = size - 1; right >= 1; right -= 2)
        {
            if (right == 6) right = 5;
            for (var step = 0; step < size; step++)
                for (var x = right; x > right - 2; x--)
                {
                    var y = (right + 1 & 2) == 0 ? size - 1 - step : step;
                    if (isFixed[x, y] || at >= content.Length * 8) continue;
                    cells[x, y] = (content[at / 8] >> 7 - at % 8 & 1) != 0;
                    at++;
                }
        }

        var best = wanted ?? Enumerable.Range(0, 8).MinBy(mask =>
        {
            Mask(mask);
            DrawFormat(mask);
            var penalty = Penalty(cells);
            Mask(mask); // takes it off again
            return penalty;
        });
        Mask(best);
        DrawFormat(best);
        return cells;

        void Mask(int mask)
        {
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                    if (!isFixed[x, y]) cells[x, y] ^= mask switch
                    {
                        0 => (x + y) % 2 == 0, 1 => y % 2 == 0, 2 => x % 3 == 0, 3 => (x + y) % 3 == 0,
                        4 => (x / 3 + y / 2) % 2 == 0, 5 => x * y % 2 + x * y % 3 == 0, 6 => (x * y % 2 + x * y % 3) % 2 == 0, _ => ((x + y) % 2 + x * y % 3) % 2 == 0,
                    };
        }

        void DrawFormat(int mask)
        {
            var value = LevelBits[level] << 3 | mask;
            var bits = (value << 10 | Remainder(value, 10, 0x537)) ^ 0x5412;
            bool Bit(int i) => (bits >> i & 1) != 0;
            for (var i = 0; i < 6; i++) Set(8, i, Bit(i));
            Set(8, 7, Bit(6));
            Set(8, 8, Bit(7));
            Set(7, 8, Bit(8));
            for (var i = 9; i < 15; i++) Set(14 - i, 8, Bit(i));
            for (var i = 0; i < 8; i++) Set(size - 1 - i, 8, Bit(i));
            for (var i = 8; i < 15; i++) Set(8, size - 15 + i, Bit(i));
            Set(8, size - 8, true);
        }
    }

    private static int Remainder(int value, int count, int polynomial)
    {
        var rest = value;
        for (var i = 0; i < count; i++) rest = rest << 1 ^ (rest >> count - 1) * polynomial;
        return rest;
    }

    private static int[] MarkPositions(int version)
    {
        if (version == 1) return [];
        var count = version / 7 + 2;
        var step = version == 32 ? 26 : (version * 4 + count * 2 + 1) / (count * 2 - 2) * 2;
        var positions = new int[count];
        positions[0] = 6;
        for (var i = 1; i < count; i++) positions[i] = version * 4 + 10 - (count - 1 - i) * step;
        return positions;
    }

    // The four things that make a code hard to read: long runs, blocks, shapes like the corner marks, and too much of one color.
    private static int Penalty(bool[,] cells)
    {
        int size = cells.GetLength(0), penalty = 0, dark = 0;
        for (var turn = 0; turn < 2; turn++)
            for (var line = 0; line < size; line++)
            {
                int run = 0, last = 0;
                for (var i = 0; i < size; i++)
                {
                    var isDark = turn == 0 ? cells[i, line] : cells[line, i];
                    run = i > 0 && isDark == ((last & 1) != 0) ? run + 1 : 1;
                    if (run == 5) penalty += 3;
                    else if (run > 5) penalty++;
                    last = (last << 1 | (isDark ? 1 : 0)) & 0x7FF;
                    if (i >= 10 && last is 0b10111010000 or 0b00001011101) penalty += 40;
                }
            }
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                if (cells[x, y]) dark++;
                if (x + 1 < size && y + 1 < size && cells[x, y] == cells[x + 1, y] && cells[x, y] == cells[x, y + 1] && cells[x, y] == cells[x + 1, y + 1]) penalty += 3;
            }
        return penalty + Math.Abs(dark * 20 - size * size * 10) / (size * size) * 10;
    }
}
