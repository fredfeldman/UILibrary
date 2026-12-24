using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace UILibrary.Wpf.Tests;

/// <summary>Writes small PDF files for the tests.</summary>
internal sealed class SamplePdf
{
    /// <param name="Turn">0, 90, 180 or 270.</param>
    public sealed record Page(double Width, double Height, string[] Lines, int Turn = 0, string? Links = null);

    public List<Page> Pages { get; } = [];
    public string? Title { get; init; }
    /// <summary>Protects the pages, not the title, in the oldest way that PDF has.</summary>
    public string? Password { get; init; }
    /// <summary>Name and page of each entry. A name that starts with a space is below the one before.</summary>
    public List<(string Name, int Page)> Bookmarks { get; } = [];

    /// <summary>Lines of text start 72 points from the top and left, 20 points apart, in 12 point letters.</summary>
    public static SamplePdf Of(params string[][] pages)
    {
        var pdf = new SamplePdf();
        foreach (var lines in pages) pdf.Pages.Add(new(612, 792, lines));
        return pdf;
    }

    public static int PageObject(int page) => 10 + page * 2;

    public byte[] Build()
    {
        var objects = new SortedDictionary<int, string>
        {
            [1] = $"<< /Type /Catalog /Pages 2 0 R{(Bookmarks.Count > 0 ? " /Outlines 4 0 R" : "")} >>",
            [2] = $"<< /Type /Pages /Count {Pages.Count} /Kids [{string.Join(' ', Pages.Select((_, i) => $"{PageObject(i + 1)} 0 R"))}] >>",
            [3] = "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
            [5] = $"<< /Title ({Title}) >>",
        };
        for (var i = 0; i < Pages.Count; i++)
        {
            var page = Pages[i];
            var content = new StringBuilder("BT /F1 12 Tf 20 TL ").Append(CultureInfo.InvariantCulture, $"72 {page.Height - 72} Td ");
            foreach (var line in page.Lines) content.Append($"({line.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)")}) Tj T* ");
            content.Append("ET 0.8 0 0 rg 0 0 36 36 re f"); // a red square in the lower left corner
            objects[PageObject(i + 1)] = string.Create(CultureInfo.InvariantCulture, $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {page.Width} {page.Height}] /Rotate {page.Turn} /Resources << /Font << /F1 3 0 R >> >> /Contents {PageObject(i + 1) + 1} 0 R{(page.Links is null ? "" : $" /Annots [{page.Links}]")} >>");
            objects[PageObject(i + 1) + 1] = $"<< /Length {content.Length} >>\nstream\n{content}\nendstream";
        }
        if (Bookmarks.Count > 0) AddBookmarks(objects);

        if (Password is not null) Protect(objects, Password);

        var file = new StringBuilder("%PDF-1.7\n");
        var places = new Dictionary<int, int>();
        foreach (var (number, body) in objects)
        {
            places[number] = file.Length;
            file.Append($"{number} 0 obj\n{body}\nendobj\n");
        }
        var start = file.Length;
        var size = objects.Keys.Max() + 1;
        file.Append($"xref\n0 {size}\n0000000000 65535 f \n");
        for (var n = 1; n < size; n++) file.Append(places.TryGetValue(n, out var at) ? $"{at:D10} 00000 n \n" : "0000000000 00000 f \n");
        file.Append($"trailer\n<< /Size {size} /Root 1 0 R{(Title is null ? "" : " /Info 5 0 R")}{(Password is null ? "" : " /Encrypt 6 0 R /ID [<00> <00>]")} >>\nstartxref\n{start}\n%%EOF\n");
        return Encoding.Latin1.GetBytes(file.ToString());
    }

    public MemoryStream Stream() => new(Build());

    private static void Protect(SortedDictionary<int, string> objects, string password)
    {
        byte[] filler = [0x28, 0xBF, 0x4E, 0x5E, 0x4E, 0x75, 0x8A, 0x41, 0x64, 0x00, 0x4E, 0x56, 0xFF, 0xFA, 0x01, 0x08, 0x2E, 0x2E, 0x00, 0xB6, 0xD0, 0x68, 0x3E, 0x80, 0x2F, 0x0C, 0xA9, 0xFE, 0x64, 0x53, 0x69, 0x7A];
        byte[] padded = [.. Encoding.Latin1.GetBytes(password).Concat(filler).Take(32)];
        var owner = Scramble(MD5.HashData(padded)[..5], padded);
        const int rights = -4;
        var key = MD5.HashData([.. padded, .. owner, .. BitConverter.GetBytes(rights), 0])[..5];
        foreach (var number in objects.Keys.Where(k => objects[k].Contains("stream\n")).ToList())
        {
            var (start, end) = (objects[number].IndexOf("stream\n") + 7, objects[number].LastIndexOf("\nendstream"));
            var own = MD5.HashData([.. key, .. BitConverter.GetBytes(number)[..3], 0, 0])[..10];
            var body = Encoding.Latin1.GetString(Scramble(own, Encoding.Latin1.GetBytes(objects[number][start..end])));
            objects[number] = objects[number][..start] + body + objects[number][end..];
        }
        objects[6] = $"<< /Filter /Standard /V 1 /R 2 /O <{Convert.ToHexString(owner)}> /U <{Convert.ToHexString(Scramble(key, filler))}> /P {rights} >>";
    }

    /// <summary>RC4.</summary>
    private static byte[] Scramble(byte[] key, byte[] data)
    {
        byte[] state = [.. Enumerable.Range(0, 256).Select(i => (byte)i)];
        for (int i = 0, j = 0; i < 256; i++)
        {
            j = (j + state[i] + key[i % key.Length]) & 255;
            (state[i], state[j]) = (state[j], state[i]);
        }
        var result = new byte[data.Length];
        for (int n = 0, i = 0, j = 0; n < data.Length; n++)
        {
            i = (i + 1) & 255;
            j = (j + state[i]) & 255;
            (state[i], state[j]) = (state[j], state[i]);
            result[n] = (byte)(data[n] ^ state[(state[i] + state[j]) & 255]);
        }
        return result;
    }

    private void AddBookmarks(SortedDictionary<int, string> objects)
    {
        const int first = 5000;
        int[] tops = [.. Enumerable.Range(0, Bookmarks.Count).Where(i => !Bookmarks[i].Name.StartsWith(' '))];
        objects[4] = $"<< /Type /Outlines /First {first + tops[0]} 0 R /Last {first + tops[^1]} 0 R /Count {Bookmarks.Count} >>";
        for (var i = 0; i < Bookmarks.Count; i++)
        {
            var below = Bookmarks[i].Name.StartsWith(' ');
            var parent = below ? tops.Last(t => t < i) : -1;
            var next = below ? (i + 1 < Bookmarks.Count && Bookmarks[i + 1].Name.StartsWith(' ') ? i + 1 : -1) : tops.FirstOrDefault(t => t > i, -1);
            var children = below ? 0 : Bookmarks.Skip(i + 1).TakeWhile(b => b.Name.StartsWith(' ')).Count();
            objects[first + i] = $"<< /Title ({Bookmarks[i].Name.Trim()}) /Parent {(parent < 0 ? 4 : first + parent)} 0 R /Dest [{PageObject(Bookmarks[i].Page)} 0 R /XYZ 0 700 null]"
                + (next < 0 ? "" : $" /Next {first + next} 0 R") + (children == 0 ? "" : $" /First {first + i + 1} 0 R /Last {first + i + children} 0 R /Count {children}") + " >>";
        }
    }
}
