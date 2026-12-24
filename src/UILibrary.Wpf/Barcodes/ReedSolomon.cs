namespace UILibrary.Wpf.Barcodes;

/// <summary>Correction bytes for the square codes, with which a scanner repairs damage. The two codes use different fields.</summary>
internal sealed class ReedSolomon
{
    public static readonly ReedSolomon Qr = new(0x11D, 0), DataMatrix = new(0x12D, 1);

    private readonly byte[] _power = new byte[255];
    private readonly int[] _log = new int[256];
    private readonly int _firstRoot;

    private ReedSolomon(int polynomial, int firstRoot)
    {
        _firstRoot = firstRoot;
        for (int i = 0, value = 1; i < 255; i++)
        {
            _power[i] = (byte)value;
            _log[value] = i;
            value <<= 1;
            if (value > 255) value ^= polynomial;
        }
    }

    private byte Multiply(byte a, byte b) => a == 0 || b == 0 ? (byte)0 : _power[(_log[a] + _log[b]) % 255];

    public byte[] Correction(IReadOnlyList<byte> data, int count)
    {
        // The factors after the leading 1, highest first.
        var generator = new byte[count];
        generator[^1] = 1;
        for (var i = 0; i < count; i++)
        {
            var root = _power[(i + _firstRoot) % 255];
            for (var j = 0; j < count; j++)
                generator[j] = (byte)(Multiply(generator[j], root) ^ (j + 1 < count ? generator[j + 1] : 0));
        }
        var rest = new byte[count];
        foreach (var value in data)
        {
            var factor = (byte)(value ^ rest[0]);
            Array.Copy(rest, 1, rest, 0, count - 1);
            rest[^1] = 0;
            for (var j = 0; j < count; j++) rest[j] ^= Multiply(generator[j], factor);
        }
        return rest;
    }
}
