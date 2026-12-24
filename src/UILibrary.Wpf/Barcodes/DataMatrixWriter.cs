namespace UILibrary.Wpf.Barcodes;

/// <summary>Makes square Data Matrix codes (ECC 200), up to 132 × 132. Two digits share a byte.</summary>
internal static class DataMatrixWriter
{
    // The largest size, 144, is left out: programs do not agree on the order of its correction bytes.
    private static readonly (int Size, int Data, int Correction, int Blocks, int Regions)[] Sizes =
    [
        (10, 3, 5, 1, 1), (12, 5, 7, 1, 1), (14, 8, 10, 1, 1), (16, 12, 12, 1, 1), (18, 18, 14, 1, 1), (20, 22, 18, 1, 1), (22, 30, 20, 1, 1), (24, 36, 24, 1, 1), (26, 44, 28, 1, 1),
        (32, 62, 36, 1, 2), (36, 86, 42, 1, 2), (40, 114, 48, 1, 2), (44, 144, 56, 1, 2), (48, 174, 68, 1, 2), (52, 204, 84, 2, 2),
        (64, 280, 112, 2, 4), (72, 368, 144, 4, 4), (80, 456, 192, 4, 4), (88, 576, 224, 4, 4), (96, 696, 272, 4, 4), (104, 816, 336, 6, 4),
        (120, 1050, 408, 6, 6), (132, 1304, 496, 8, 6),
    ];

    public static bool[,] Write(string text)
    {
        var data = new List<byte>();
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (char.IsAsciiDigit(c) && i + 1 < text.Length && char.IsAsciiDigit(text[i + 1])) data.Add((byte)(130 + (c - '0') * 10 + (text[++i] - '0')));
            else if (c < 128) data.Add((byte)(c + 1));
            else if (c < 256)
            {
                data.Add(235);
                data.Add((byte)(c - 127));
            }
            else throw new FormatException($"A Data Matrix code cannot hold \"{Barcode.CharacterAt(text, i)}\". It takes the letters of Western Europe. Use a QR code.");
        }
        var kind = Sizes.FirstOrDefault(s => s.Data >= data.Count);
        if (kind.Size == 0) throw new FormatException("The text is too long for a Data Matrix code. Shorten it, or use a QR code.");
        if (data.Count < kind.Data) data.Add(129);
        while (data.Count < kind.Data)
        {
            var filler = 129 + 149 * (data.Count + 1) % 253 + 1;
            data.Add((byte)(filler > 254 ? filler - 254 : filler));
        }

        var content = new byte[kind.Data + kind.Correction];
        data.CopyTo(content);
        for (var b = 0; b < kind.Blocks; b++)
        {
            var repair = ReedSolomon.DataMatrix.Correction([.. data.Where((_, i) => i % kind.Blocks == b)], kind.Correction / kind.Blocks);
            for (var i = 0; i < repair.Length; i++) content[kind.Data + i * kind.Blocks + b] = repair[i];
        }

        // Each region has a solid edge at the left and below, and a dotted one above and at the right.
        var cells = new bool[kind.Size, kind.Size];
        int region = kind.Size / kind.Regions, inner = region - 2;
        for (var i = 0; i < kind.Size; i++)
            for (var start = 0; start < kind.Size; start += region)
            {
                cells[i, start] |= i % 2 == 0;
                cells[start + region - 1, i] |= i % 2 == 1;
                cells[start, i] = cells[i, start + region - 1] = true;
            }
        var placed = Place(content, inner * kind.Regions);
        for (var row = 0; row < placed.GetLength(0); row++)
            for (var column = 0; column < placed.GetLength(0); column++)
                cells[column + column / inner * 2 + 1, row + row / inner * 2 + 1] = placed[row, column];
        return cells;
    }

    /// <summary>Puts each byte into the grid in the shape that the standard gives it, along diagonals. The result is by row and column.</summary>
    private static bool[,] Place(byte[] content, int size)
    {
        bool[,] cells = new bool[size, size], isTaken = new bool[size, size];
        int at = 0, row = 4, column = 0;
        do
        {
            if (row == size && column == 0) Corner((-1, 0), (-1, 1), (-1, 2), (0, -2), (0, -1), (1, -1), (2, -1), (3, -1));
            if (row == size - 2 && column == 0 && size % 4 != 0) Corner((-3, 0), (-2, 0), (-1, 0), (0, -4), (0, -3), (0, -2), (0, -1), (1, -1));
            if (row == size - 2 && column == 0 && size % 8 == 4) Corner((-3, 0), (-2, 0), (-1, 0), (0, -2), (0, -1), (1, -1), (2, -1), (3, -1));
            if (row == size + 4 && column == 2 && size % 8 == 0) Corner((-1, 0), (-1, -1), (0, -3), (0, -2), (0, -1), (1, -3), (1, -2), (1, -1));
            do
            {
                if (row < size && column >= 0 && !isTaken[row, column]) Shape(row, column);
                row -= 2;
                column += 2;
            }
            while (row >= 0 && column < size);
            row++;
            column += 3;
            do
            {
                if (row >= 0 && column < size && !isTaken[row, column]) Shape(row, column);
                row += 2;
                column -= 2;
            }
            while (row < size && column >= 0);
            row += 3;
            column++;
        }
        while (row < size || column < size);
        // Some sizes leave the last corner empty.
        if (!isTaken[size - 1, size - 1]) cells[size - 1, size - 1] = cells[size - 2, size - 2] = true;
        return cells;

        void Put(int r, int c, int bit)
        {
            if (r < 0) (r, c) = (r + size, c + 4 - (size + 4) % 8);
            if (c < 0) (r, c) = (r + 4 - (size + 4) % 8, c + size);
            cells[r, c] = (content[at] >> 7 - bit & 1) != 0;
            isTaken[r, c] = true;
        }

        void Shape(int r, int c)
        {
            Put(r - 2, c - 2, 0);
            Put(r - 2, c - 1, 1);
            Put(r - 1, c - 2, 2);
            Put(r - 1, c - 1, 3);
            Put(r - 1, c, 4);
            Put(r, c - 2, 5);
            Put(r, c - 1, 6);
            Put(r, c, 7);
            at++;
        }

        // A negative place counts from the far edge.
        void Corner(params (int Row, int Column)[] places)
        {
            for (var bit = 0; bit < 8; bit++) Put(places[bit].Row < 0 ? places[bit].Row + size : places[bit].Row, places[bit].Column < 0 ? places[bit].Column + size : places[bit].Column, bit);
            at++;
        }
    }
}
