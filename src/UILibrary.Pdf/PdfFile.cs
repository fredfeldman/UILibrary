using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using UILibrary.Wpf;

namespace UILibrary.Pdf;

/// <summary>Why a PDF file did not open.</summary>
public enum PdfProblem
{
    /// <summary>The file is damaged, or no PDF file.</summary>
    Damaged,
    /// <summary>The file needs a password, or the given one is wrong.</summary>
    Password,
    /// <summary>The file is protected in a way that is not supported.</summary>
    Protection,
}

/// <summary>A PDF file did not open.</summary>
public sealed class PdfException : IOException
{
    internal PdfException(PdfProblem problem) : base(problem switch
    {
        PdfProblem.Password => UiTexts.Get("This file needs its password."),
        PdfProblem.Protection => UiTexts.Get("This file is protected in a way that cannot be opened here."),
        _ => UiTexts.Get("This is no PDF file, or it is damaged."),
    }) => Problem = problem;

    public PdfProblem Problem { get; }
}

/// <summary>An entry of the table of contents.</summary>
/// <param name="Title">Text of the entry.</param>
/// <param name="Target">Where it leads, or null.</param>
/// <param name="Children">The entries below it.</param>
public sealed record PdfBookmark(string Title, PdfTarget? Target, IReadOnlyList<PdfBookmark> Children)
{
    public override string ToString() => Title;
}

/// <summary>A place in the file.</summary>
/// <param name="Page">Number of the page, from 1.</param>
/// <param name="Top">Distance from the top of the page, in units of 1/96 inch. For a page that the file turns or cuts it is only a guess; the viewer goes to the right place.</param>
public sealed record PdfTarget(int Page, double Top)
{
    /// <summary>The place in points, as the file gives it. Null for the top of the page.</summary>
    internal Point? InFile { get; init; }
}

/// <summary>
/// An open PDF file, read into memory: the file on disk is not kept open. Every member can be used from any thread. Drawing a page can take a second,
/// so do not do it on the thread of the window. Sizes are in units of 1/96 inch.
/// </summary>
public sealed class PdfFile : IDisposable
{
    private const double Unit = 96 / 72d;
    private const int OpenPages = 4;
    private const int MaxBookmarks = 20000;

    private readonly Handle _document;
    private readonly List<(int Index, nint Page)> _open = []; // the last used last: a page takes time to load
    private readonly Size[] _sizes;

    private PdfFile(byte[] pinned, string? password)
    {
        lock (Native.Gate)
        {
            _document = new Handle(pinned, password, _open);
            _sizes = new Size[Native.FPDF_GetPageCount(_document.Value)];
            for (var i = 0; i < _sizes.Length; i++)
                _sizes[i] = Native.FPDF_GetPageSizeByIndexF(_document.Value, i, out var size) != 0 && size.Width > 0 && size.Height > 0
                    ? new Size(size.Width * Unit, size.Height * Unit) : new Size(816, 1056);
            var rights = Native.FPDF_GetDocPermissions(_document.Value);
            (CanPrint, CanCopy) = ((rights & 4) != 0, (rights & 16) != 0);
            Title = ReadTitle();
            var left = MaxBookmarks;
            Bookmarks = ReadBookmarks(0, 0, ref left);
        }
    }

    /// <exception cref="PdfException">The file needs a password, or is no PDF file.</exception>
    public static PdfFile Open(string path, string? password = null)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return Open(file, password);
    }

    /// <summary>Reads the stream from where it is to its end.</summary>
    /// <exception cref="PdfException">The file needs a password, or is no PDF file.</exception>
    public static PdfFile Open(Stream stream, string? password = null)
    {
        if (stream.CanSeek)
        {
            var exact = GC.AllocateUninitializedArray<byte>(checked((int)(stream.Length - stream.Position)), pinned: true);
            stream.ReadExactly(exact);
            return new PdfFile(exact, password);
        }
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        copy.Position = 0;
        return Open(copy, password);
    }

    public int PageCount => _sizes.Length;
    /// <summary>The title in the properties of the file, or null.</summary>
    public string? Title { get; }
    /// <summary>The table of contents, empty when the file has none.</summary>
    public IReadOnlyList<PdfBookmark> Bookmarks { get; }
    /// <summary>False when the author does not allow it.</summary>
    public bool CanPrint { get; }
    /// <summary>False when the author does not allow it.</summary>
    public bool CanCopy { get; }

    /// <summary>Size of a page at 100 %.</summary>
    /// <param name="page">Number of the page, from 1.</param>
    public Size GetPageSize(int page) => _sizes[Index(page)];

    /// <summary>Draws a page.</summary>
    /// <param name="page">Number of the page, from 1.</param>
    /// <param name="scale">Pixels for each unit: 1 is 96 dots per inch.</param>
    public BitmapSource Render(int page, double scale = 1) => Render(page, scale, null);

    /// <summary>The text of a page, in the order of the file.</summary>
    /// <param name="page">Number of the page, from 1.</param>
    public string GetText(int page) => Read(page).Text;

    public void Dispose()
    {
        lock (Native.Gate) _document.Dispose();
    }

    /// <summary>Where a target is on its page. This loads the page, because only then it is known how it is turned and cut.</summary>
    internal double TopOf(PdfTarget target)
    {
        if (target.InFile is not { } at || target.Page < 1 || target.Page > PageCount) return target.Top;
        lock (Native.Gate)
        {
            if (_document.IsClosed) return target.Top;
            var (handle, size) = (Page(target.Page), GetPageSize(target.Page));
            return handle == 0 ? target.Top : Math.Clamp(Placer(handle, size)(new Native.RectF { Left = (float)at.X, Right = (float)at.X, Top = (float)at.Y, Bottom = (float)at.Y }).Top, 0, size.Height);
        }
    }

    internal static int Pixels(double length, double scale) => Math.Max(1, (int)Math.Round(length * scale));

    /// <param name="area">The pixels to draw, of the whole page at this scale. Null draws it all.</param>
    /// <param name="turn">Quarters to the right.</param>
    internal unsafe BitmapSource Render(int page, double scale, Int32Rect? area, int turn = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scale);
        var size = GetPageSize(page);
        if (turn % 2 != 0) size = new Size(size.Height, size.Width);
        var part = area ?? new Int32Rect(0, 0, Pixels(size.Width, scale), Pixels(size.Height, scale));
        var stride = checked(part.Width * 4);
        var pixels = GC.AllocateUninitializedArray<byte>(checked(stride * part.Height));
        fixed (byte* first = pixels)
        {
            lock (Native.Gate)
            {
                var handle = Page(page);
                var bitmap = Native.FPDFBitmap_CreateEx(part.Width, part.Height, 3, first, stride); // 3: blue, green, red, unused
                if (bitmap == 0) throw new OutOfMemoryException("There is no memory for a picture of this page.");
                try
                {
                    Native.FPDFBitmap_FillRect(bitmap, 0, 0, part.Width, part.Height, 0xFFFFFFFF);
                    // 1: with notes and form fields.
                    if (handle != 0) Native.FPDF_RenderPageBitmap(bitmap, handle, -part.X, -part.Y, Pixels(size.Width, scale), Pixels(size.Height, scale), turn, 1);
                }
                finally { Native.FPDFBitmap_Destroy(bitmap); }
            }
        }
        var picture = BitmapSource.Create(part.Width, part.Height, 96, 96, PixelFormats.Bgr32, null, pixels, stride);
        picture.Freeze();
        return picture;
    }

    /// <summary>The characters of a page with their places, and its links.</summary>
    internal PageText Read(int page)
    {
        lock (Native.Gate)
        {
            var handle = Page(page);
            if (handle == 0) return PageText.Empty;
            var place = Placer(handle, GetPageSize(page));
            var text = new StringBuilder();
            var boxes = new List<Rect>();
            var reader = Native.FPDFText_LoadPage(handle);
            if (reader != 0)
            {
                try
                {
                    var count = Native.FPDFText_CountChars(reader);
                    for (var i = 0; i < count; i++)
                    {
                        var code = Native.FPDFText_GetUnicode(reader, i);
                        if (code == 2) code = '-'; // a hyphen at the end of a line
                        if (code is 0 or > 0x10FFFF or >= 0xD800 and <= 0xDFFF) continue;
                        var letters = new Rune(code).ToString();
                        var box = code is not ('\r' or '\n') && Native.FPDFText_GetLooseCharBox(reader, i, out var found) != 0 ? place(found) : Rect.Empty;
                        text.Append(letters);
                        for (var n = 0; n < letters.Length; n++) boxes.Add(box);
                    }
                }
                finally { Native.FPDFText_ClosePage(reader); }
            }
            return new PageText(text.ToString(), [.. boxes], ReadLinks(handle, place));
        }
    }

    private int Index(int page) => page >= 1 && page <= PageCount ? page - 1 : throw new ArgumentOutOfRangeException(nameof(page), page, $"The file has {PageCount} pages.");

    /// <summary>Zero for a page that is damaged.</summary>
    private nint Page(int page)
    {
        var index = Index(page);
        ObjectDisposedException.ThrowIf(_document.IsClosed, this);
        var found = _open.FindIndex(p => p.Index == index);
        if (found >= 0)
        {
            var known = _open[found];
            _open.RemoveAt(found);
            _open.Add(known);
            return known.Page;
        }
        var handle = Native.FPDF_LoadPage(_document.Value, index);
        if (handle == 0) return 0;
        if (_open.Count == OpenPages)
        {
            Native.FPDF_ClosePage(_open[0].Page);
            _open.RemoveAt(0);
        }
        _open.Add((index, handle));
        return handle;
    }

    /// <summary>From points in the file to units from the top left. PDFium knows how the page is turned and cut, but gives whole numbers only.</summary>
    private static Func<Native.RectF, Rect> Placer(nint page, Size size)
    {
        const int fine = 100, far = 1000;
        Point At(double x, double y)
        {
            Native.FPDF_PageToDevice(page, 0, 0, (int)(size.Width * fine), (int)(size.Height * fine), 0, x, y, out var left, out var top);
            return new Point(left / (double)fine, top / (double)fine);
        }
        var zero = At(0, 0);
        var (right, up) = ((At(far, 0) - zero) / far, (At(0, far) - zero) / far);
        var turn = new Matrix(right.X, right.Y, up.X, up.Y, zero.X, zero.Y);
        return box => new Rect(turn.Transform(new Point(box.Left, box.Top)), turn.Transform(new Point(box.Right, box.Bottom)));
    }

    private List<PageLink> ReadLinks(nint page, Func<Native.RectF, Rect> place)
    {
        var links = new List<PageLink>();
        for (var position = 0; Native.FPDFLink_Enumerate(page, ref position, out var link) != 0;)
        {
            if (Native.FPDFLink_GetAnnotRect(link, out var box) == 0) continue;
            var action = Native.FPDFLink_GetAction(link);
            var target = Target(Native.FPDFLink_GetDest(_document.Value, link), action);
            var address = target is null && action != 0 && Native.FPDFAction_GetType(action) == 3 ? ReadAddress(action) : null;
            // Links that start a program or open another file are left out on purpose.
            if (target is not null || address is not null) links.Add(new PageLink(place(box), target, address));
        }
        return links;
    }

    private PdfTarget? Target(nint destination, nint action)
    {
        if (destination == 0 && action != 0 && Native.FPDFAction_GetType(action) == 1) destination = Native.FPDFAction_GetDest(_document.Value, action);
        if (destination == 0) return null;
        var index = Native.FPDFDest_GetDestPageIndex(_document.Value, destination);
        if (index < 0 || index >= PageCount) return null;
        if (Native.FPDFDest_GetLocationInPage(destination, out var hasX, out var hasY, out _, out var x, out var y, out _) == 0 || hasY == 0) return new PdfTarget(index + 1, 0);
        return new PdfTarget(index + 1, Math.Clamp(_sizes[index].Height - y * Unit, 0, _sizes[index].Height)) { InFile = new Point(hasX != 0 ? x : 0, y) };
    }

    private unsafe Uri? ReadAddress(nint action)
    {
        var bytes = Native.FPDFAction_GetURIPath(_document.Value, action, null, 0);
        if (bytes is < 2 or > 8192) return null;
        var buffer = new byte[bytes];
        fixed (byte* first = buffer) Native.FPDFAction_GetURIPath(_document.Value, action, first, bytes);
        return Uri.TryCreate(Encoding.UTF8.GetString(buffer).TrimEnd('\0'), UriKind.Absolute, out var address)
            && (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps || address.Scheme == Uri.UriSchemeMailto) ? address : null;
    }

    private unsafe string? ReadTitle()
    {
        var bytes = Native.FPDF_GetMetaText(_document.Value, "Title", null, 0);
        if (bytes is <= 2 or > 1 << 16) return null;
        var buffer = new char[bytes / 2];
        fixed (char* first = buffer) Native.FPDF_GetMetaText(_document.Value, "Title", first, bytes);
        var title = new string(buffer).TrimEnd('\0').Trim();
        return title == "" ? null : title;
    }

    /// <param name="left">How many more to read: a damaged file can lead in a circle.</param>
    private unsafe List<PdfBookmark> ReadBookmarks(nint parent, int depth, ref int left)
    {
        var bookmarks = new List<PdfBookmark>();
        if (depth > 30) return bookmarks;
        for (var mark = Native.FPDFBookmark_GetFirstChild(_document.Value, parent); mark != 0 && left-- > 0; mark = Native.FPDFBookmark_GetNextSibling(_document.Value, mark))
        {
            var bytes = Math.Min(Native.FPDFBookmark_GetTitle(mark, null, 0), 1 << 16);
            var buffer = new char[bytes / 2 + 1];
            fixed (char* first = buffer) Native.FPDFBookmark_GetTitle(mark, first, bytes);
            var target = Target(Native.FPDFBookmark_GetDest(_document.Value, mark), Native.FPDFBookmark_GetAction(mark));
            bookmarks.Add(new PdfBookmark(new string(buffer).TrimEnd('\0').Trim(), target, ReadBookmarks(mark, depth + 1, ref left)));
        }
        return bookmarks;
    }

    /// <summary>Closes the file also when the app forgets to.</summary>
    private sealed class Handle : SafeHandle
    {
        private readonly byte[] _bytes; // pinned, and read as long as the document is open
        private readonly List<(int Index, nint Page)> _open;

        public unsafe Handle(byte[] pinned, string? password, List<(int, nint)> open) : base(0, true)
        {
            (_bytes, _open) = (pinned, open);
            fixed (byte* first = pinned) SetHandle(Native.FPDF_LoadMemDocument64(first, (nuint)pinned.Length, password));
            if (!IsInvalid) return;
            var error = Native.FPDF_GetLastError();
            Dispose();
            throw new PdfException(error switch { 4 => PdfProblem.Password, 5 => PdfProblem.Protection, _ => PdfProblem.Damaged });
        }

        public nint Value => handle;
        public override bool IsInvalid => handle == 0;

        protected override bool ReleaseHandle()
        {
            lock (Native.Gate)
            {
                foreach (var (_, page) in _open) Native.FPDF_ClosePage(page);
                _open.Clear();
                Native.FPDF_CloseDocument(handle);
            }
            GC.KeepAlive(_bytes);
            return true;
        }
    }
}

/// <param name="Box">On the page, from the top left.</param>
/// <param name="Address">A web or mail address.</param>
internal sealed record PageLink(Rect Box, PdfTarget? Target, Uri? Address);
