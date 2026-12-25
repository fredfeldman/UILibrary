using System.Globalization;
using System.Windows;
using System.Windows.Media;
using UILibrary.Wpf.Theming;

namespace UILibrary.Wpf.CodeEditing;

/// <summary>The text on paper: with line numbers, in the colors for paper, and long lines on as many rows as they need.</summary>
internal static class CodePages
{
    private const double Size = 11, Gap = 10;

    public static IReadOnlyList<(DrawingGroup Drawing, Size Size)> Make(UiCodeEditor editor, Size page)
    {
        var document = editor.Document;
        if (document.Length == 0) throw new InvalidOperationException("There is no text to print.");
        var palette = new ResourceDictionary { Source = ThemeManager.Get(ThemeManager.Print).Palette };
        Brush Ink(string key) => (Brush)palette["Ui.Brush." + key];
        var face = new Typeface(editor.FontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        FormattedText Text(string text, Brush brush) => new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, Size, brush, 1);

        editor.View.Scanner.ReadTo(int.MaxValue);
        var side = editor.ShowLineNumbers ? Math.Ceiling(Text(new string('0', document.Lines.Count.ToString(CultureInfo.InvariantCulture).Length), Brushes.Black).Width) + Gap : 0;
        var height = Math.Ceiling(Text("Ag", Brushes.Black).Height);
        var room = Math.Max(page.Width - side, 50);
        // How many of the widest letters go into a row
        var most = Math.Max((int)(room / Text("W", Brushes.Black).Width), 1);
        var pages = new List<(DrawingGroup, Size)>();
        DrawingGroup? drawing = null;
        DrawingContext? context = null;
        double y = 0;
        var last = 0;
        foreach (var line in document.Lines)
        {
            last++;
            var (shown, places) = ForPaper(line.Text, editor.IndentSize, most);
            var text = Text(shown, Ink("Text"));
            text.MaxTextWidth = room;
            foreach (var part in line.Tokens) text.SetForegroundBrush(Ink("Code." + part.Kind), places[part.Start], places[part.End] - places[part.Start]);
            var needs = Math.Max(text.Height, height);
            // A single line that is longer than a page is cut off there.
            if (context is null || y + needs > page.Height && y > 0)
            {
                End();
                drawing = new DrawingGroup();
                context = drawing.Open();
                context.DrawRectangle(Brushes.White, null, new Rect(page));
            }
            if (side > 0)
            {
                var number = Text(last.ToString(CultureInfo.InvariantCulture), Ink("TextMuted"));
                context.DrawText(number, new Point(side - Gap - number.Width, y));
            }
            context.DrawText(text, new Point(side, y));
            y += needs;
        }
        End();
        return pages;

        void End()
        {
            if (context is null) return;
            context.Close();
            var used = new Size(page.Width, Math.Min(y, page.Height));
            drawing!.ClipGeometry = new RectangleGeometry(new Rect(used));
            drawing.Freeze();
            pages.Add((drawing, used));
            y = 0;
        }
    }

    /// <summary>With blanks for tabs, places to break in long words, and where each character went.</summary>
    private static (string Text, int[] Places) ForPaper(string text, int width, int most)
    {
        var made = new System.Text.StringBuilder();
        var places = new int[text.Length + 1];
        var column = 0;
        for (int i = 0, run = 0; i < text.Length; i++)
        {
            run = char.IsWhiteSpace(text[i]) ? 0 : run + 1;
            // A word that is wider than the paper would go over its edge.
            if (run > most && !char.IsLowSurrogate(text[i]))
            {
                made.Append('\u200B');
                run = 1;
            }
            places[i] = made.Length;
            column++;
            if (text[i] == '\t')
            {
                var blanks = width - (column - 1) % width;
                made.Append(' ', blanks);
                column += blanks - 1;
            }
            else made.Append(text[i]);
        }
        places[^1] = made.Length;
        return (made.ToString(), places);
    }
}
