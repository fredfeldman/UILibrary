using System.Text;
using System.Windows;

namespace UILibrary.Pdf;

/// <summary>The text of a page, and where each letter is. A place between letters is a number from 0 to the length of the text.</summary>
internal sealed class PageText(string text, Rect[] boxes, IReadOnlyList<PageLink> links)
{
    public static readonly PageText Empty = new("", [], []);

    private (string Text, int[] Places)? _plain;

    public string Text => text;
    public IReadOnlyList<PageLink> Links => links;

    public PageLink? LinkAt(Point point) => links.LastOrDefault(l => l.Box.Contains(point));

    public bool IsOverText(Point point) => Array.Exists(boxes, b => !b.IsEmpty && b.Contains(point));

    /// <summary>The place between letters nearest to a point.</summary>
    public int PlaceAt(Point point)
    {
        var (best, nearest) = (-1, double.MaxValue);
        for (var i = 0; i < boxes.Length; i++)
        {
            if (boxes[i].IsEmpty) continue;
            var across = Math.Max(0, Math.Max(boxes[i].Left - point.X, point.X - boxes[i].Right));
            // The next line is farther than the next word: a point between two lines of a column stays in that column.
            var down = 3 * Math.Max(0, Math.Max(boxes[i].Top - point.Y, point.Y - boxes[i].Bottom));
            var distance = across * across + down * down;
            if (distance < nearest) (best, nearest) = (i, distance);
        }
        return best < 0 ? 0 : point.X > boxes[best].Left + boxes[best].Width / 2 ? best + 1 : best;
    }

    public (int Start, int End) WordAt(int place)
    {
        static bool Joins(char c) => char.IsLetterOrDigit(c) || c is '_' or '-' or '.' or '/'; // such as 3RV2011-1CA10
        var (start, end) = (Math.Min(place, text.Length), Math.Min(place, text.Length));
        while (start > 0 && Joins(text[start - 1])) start--;
        while (end < text.Length && Joins(text[end])) end++;
        while (end > start && text[end - 1] is '.' or '-') end--; // the end of a sentence
        return (start, end);
    }

    /// <summary>One rectangle for each line of a part of the text.</summary>
    public List<Rect> Boxes(int start, int end)
    {
        var lines = new List<Rect>();
        var line = Rect.Empty;
        for (var i = Math.Max(0, start); i < Math.Min(end, boxes.Length); i++)
        {
            var box = boxes[i];
            if (box.IsEmpty) continue;
            var same = !line.IsEmpty && Math.Min(line.Bottom, box.Bottom) - Math.Max(line.Top, box.Top) > Math.Min(line.Height, box.Height) / 2
                && box.Left > line.Left - 1 && box.Left - line.Right < 3 * Math.Max(line.Height, box.Height);
            if (!same && !line.IsEmpty)
            {
                lines.Add(line);
                line = Rect.Empty;
            }
            line.Union(box);
        }
        if (!line.IsEmpty) lines.Add(line);
        return lines;
    }

    /// <summary>Finds words also where a line ends between them, and without regard to capitals.</summary>
    /// <param name="wholeWords">Not where a letter or digit stands right next to them.</param>
    public IEnumerable<(int Start, int End)> Find(string words, bool wholeWords = false)
    {
        var (plain, places) = _plain ??= Plain(text);
        var wanted = Plain(words.Trim()).Text;
        if (wanted == "") yield break;
        for (var at = plain.IndexOf(wanted, StringComparison.OrdinalIgnoreCase); at >= 0;)
        {
            var end = at + wanted.Length;
            var isWhole = !wholeWords || !(at > 0 && Joins(plain[at - 1], plain[at])) && !(end < plain.Length && Joins(plain[end], plain[end - 1]));
            if (isWhole) yield return (places[at], places[end - 1] + 1);
            at = plain.IndexOf(wanted, isWhole ? end : at + 1, StringComparison.OrdinalIgnoreCase);
        }

        static bool Joins(char outside, char inside) => char.IsLetterOrDigit(outside) && char.IsLetterOrDigit(inside);
    }

    /// <summary>One space for any gap, and single letters for a joined "fi".</summary>
    private static (string Text, int[] Places) Plain(string text)
    {
        var plain = new StringBuilder(text.Length);
        var places = new List<int>(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            if (char.IsWhiteSpace(text[i]))
            {
                if (plain.Length > 0 && plain[^1] == ' ') continue;
                plain.Append(' ');
                places.Add(i);
                continue;
            }
            var letters = text[i] is >= '\uFB00' and <= '\uFB06' ? text[i].ToString().Normalize(NormalizationForm.FormKC) : text[i].ToString();
            plain.Append(letters);
            for (var n = 0; n < letters.Length; n++) places.Add(i);
        }
        return (plain.ToString(), [.. places]);
    }
}
