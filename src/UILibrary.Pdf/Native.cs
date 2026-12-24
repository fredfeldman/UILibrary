using System.Runtime.InteropServices;

namespace UILibrary.Pdf;

/// <summary>The functions of PDFium that the library uses. PDFium works for one thread at a time: call them only while holding <see cref="Gate"/>.</summary>
internal static unsafe partial class Native
{
    private const string Library = "pdfium";

    public static readonly Lock Gate = new();

    static Native() => FPDF_InitLibrary();

    /// <summary>A rectangle in points, from the lower left corner of the page.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct RectF { public float Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    public struct SizeF { public float Width, Height; }

    [LibraryImport(Library)] private static partial void FPDF_InitLibrary();
    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)] public static partial nint FPDF_LoadMemDocument64(byte* data, nuint size, string? password);
    [LibraryImport(Library)] public static partial uint FPDF_GetLastError();
    [LibraryImport(Library)] public static partial void FPDF_CloseDocument(nint document);
    [LibraryImport(Library)] public static partial int FPDF_GetPageCount(nint document);
    [LibraryImport(Library)] public static partial uint FPDF_GetDocPermissions(nint document);
    [LibraryImport(Library)] public static partial int FPDF_GetPageSizeByIndexF(nint document, int index, out SizeF size);
    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)] public static partial uint FPDF_GetMetaText(nint document, string tag, char* buffer, uint bytes);

    [LibraryImport(Library)] public static partial nint FPDF_LoadPage(nint document, int index);
    [LibraryImport(Library)] public static partial void FPDF_ClosePage(nint page);
    [LibraryImport(Library)] public static partial int FPDF_PageToDevice(nint page, int startX, int startY, int sizeX, int sizeY, int rotate, double x, double y, out int deviceX, out int deviceY);

    [LibraryImport(Library)] public static partial nint FPDFBitmap_CreateEx(int width, int height, int format, void* pixels, int stride);
    [LibraryImport(Library)] public static partial void FPDFBitmap_FillRect(nint bitmap, int left, int top, int width, int height, uint color);
    [LibraryImport(Library)] public static partial void FPDFBitmap_Destroy(nint bitmap);
    [LibraryImport(Library)] public static partial void FPDF_RenderPageBitmap(nint bitmap, nint page, int startX, int startY, int sizeX, int sizeY, int rotate, int flags);

    [LibraryImport(Library)] public static partial nint FPDFText_LoadPage(nint page);
    [LibraryImport(Library)] public static partial void FPDFText_ClosePage(nint text);
    [LibraryImport(Library)] public static partial int FPDFText_CountChars(nint text);
    [LibraryImport(Library)] public static partial uint FPDFText_GetUnicode(nint text, int index);
    [LibraryImport(Library)] public static partial int FPDFText_GetLooseCharBox(nint text, int index, out RectF box);

    [LibraryImport(Library)] public static partial int FPDFLink_Enumerate(nint page, ref int position, out nint link);
    [LibraryImport(Library)] public static partial int FPDFLink_GetAnnotRect(nint link, out RectF box);
    [LibraryImport(Library)] public static partial nint FPDFLink_GetDest(nint document, nint link);
    [LibraryImport(Library)] public static partial nint FPDFLink_GetAction(nint link);
    [LibraryImport(Library)] public static partial uint FPDFAction_GetType(nint action);
    [LibraryImport(Library)] public static partial nint FPDFAction_GetDest(nint document, nint action);
    [LibraryImport(Library)] public static partial uint FPDFAction_GetURIPath(nint document, nint action, byte* buffer, uint bytes);
    [LibraryImport(Library)] public static partial int FPDFDest_GetDestPageIndex(nint document, nint destination);
    [LibraryImport(Library)] public static partial int FPDFDest_GetLocationInPage(nint destination, out int hasX, out int hasY, out int hasZoom, out float x, out float y, out float zoom);

    [LibraryImport(Library)] public static partial nint FPDFBookmark_GetFirstChild(nint document, nint bookmark);
    [LibraryImport(Library)] public static partial nint FPDFBookmark_GetNextSibling(nint document, nint bookmark);
    [LibraryImport(Library)] public static partial uint FPDFBookmark_GetTitle(nint bookmark, char* buffer, uint bytes);
    [LibraryImport(Library)] public static partial nint FPDFBookmark_GetDest(nint document, nint bookmark);
    [LibraryImport(Library)] public static partial nint FPDFBookmark_GetAction(nint bookmark);
}
