using System.Globalization;
using System.IO.Compression;
using System.Text;

using SkiaSharp;

namespace GekkoSuite.Api.Services;

/// <summary>
/// A deliberately small PDF writer for generated documents such as invoices (docs/invoices.md): text in the
/// two built-in Helvetica faces, lines, rectangles, one PNG image and a translucent fill. The built-in fonts
/// are never embedded (every PDF reader has them), so a one-page invoice is a few KB, its text stays
/// selectable, and no font file is needed on any host. Text is WinAnsi (Latin-1): characters outside it print
/// as "?". Callers use top-left coordinates in points (1/72 inch).
/// </summary>
public sealed class PdfBuilder
{
    private static readonly Encoding WinAnsi;
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    private readonly float _pageWidth;
    private readonly float _pageHeight;
    private readonly List<StringBuilder> _pages = [];
    private byte[]? _imageRgb;
    private byte[]? _imageAlpha;
    private int _imageWidth;
    private int _imageHeight;

    /// <summary>Registers the Windows-1252 code page, which .NET only provides through a provider.</summary>
    static PdfBuilder()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        WinAnsi = Encoding.GetEncoding(1252, new EncoderReplacementFallback("?"), DecoderFallback.ReplacementFallback);
    }

    /// <summary>Starts an empty document.</summary>
    /// <param name="pageWidth">Page width in points (612 = US Letter).</param>
    /// <param name="pageHeight">Page height in points (792 = US Letter).</param>
    public PdfBuilder(float pageWidth, float pageHeight)
    {
        _pageWidth = pageWidth;
        _pageHeight = pageHeight;
    }

    /// <summary>Starts a new page; later drawing goes onto it.</summary>
    public void AddPage()
    {
        _pages.Add(new StringBuilder());
    }

    /// <summary>
    /// Sets the document's one image (a logo) from PNG/JPEG/WebP bytes, keeping its transparency. Draw it with
    /// DrawImage. Returns false if the bytes can't be decoded, so the caller can carry on without it.
    /// </summary>
    /// <param name="encoded">The image file's bytes.</param>
    /// <returns>True if the image is ready to draw.</returns>
    public bool SetImage(byte[] encoded)
    {
        using SKBitmap? decoded = SKBitmap.Decode(encoded);
        if (decoded is null)
        {
            return false;
        }

        // Unpremultiplied RGBA, so colour and alpha can be written as the separate streams PDF wants.
        using var bitmap = new SKBitmap(new SKImageInfo(decoded.Width, decoded.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        if (!decoded.CopyTo(bitmap, SKColorType.Rgba8888))
        {
            return false;
        }

        ReadOnlySpan<byte> pixels = bitmap.GetPixelSpan();
        int count = bitmap.Width * bitmap.Height;
        var rgb = new byte[count * 3];
        var alpha = new byte[count];
        for (int i = 0; i < count; i++)
        {
            rgb[(i * 3) + 0] = pixels[(i * 4) + 0];
            rgb[(i * 3) + 1] = pixels[(i * 4) + 1];
            rgb[(i * 3) + 2] = pixels[(i * 4) + 2];
            alpha[i] = pixels[(i * 4) + 3];
        }

        _imageRgb = rgb;
        _imageAlpha = alpha;
        _imageWidth = bitmap.Width;
        _imageHeight = bitmap.Height;
        return true;
    }

    /// <summary>The loaded image's size in pixels (0 × 0 if none).</summary>
    /// <returns>Width and height.</returns>
    public (int Width, int Height) ImageSize()
    {
        return (_imageWidth, _imageHeight);
    }

    /// <summary>Draws the document's image into a box on the current page.</summary>
    /// <param name="x">Left.</param>
    /// <param name="y">Top.</param>
    /// <param name="width">Width.</param>
    /// <param name="height">Height.</param>
    public void DrawImage(float x, float y, float width, float height)
    {
        if (_imageRgb is null)
        {
            return;
        }

        Page.Append(Invariant, $"q {N(width)} 0 0 {N(height)} {N(x)} {N(_pageHeight - y - height)} cm /Im1 Do Q\n");
    }

    /// <summary>The width of text in Helvetica at a size, in points.</summary>
    /// <param name="text">The text.</param>
    /// <param name="size">Point size.</param>
    /// <param name="bold">Helvetica-Bold instead of Helvetica.</param>
    /// <returns>Its width.</returns>
    public static float MeasureText(string text, float size, bool bold)
    {
        int[] widths = bold ? HelveticaMetrics.Bold : HelveticaMetrics.Regular;
        int total = 0;
        foreach (byte code in WinAnsi.GetBytes(text))
        {
            if (code >= 32)
            {
                total += widths[code - 32];
            }
        }

        return total * size / 1000f;
    }

    /// <summary>Draws one line of text with its baseline at y.</summary>
    /// <param name="text">The text.</param>
    /// <param name="x">Anchor x: the left edge, centre or right edge, per align.</param>
    /// <param name="y">Baseline, from the top of the page.</param>
    /// <param name="size">Point size.</param>
    /// <param name="align">-1 left, 0 centre, 1 right.</param>
    /// <param name="bold">Helvetica-Bold instead of Helvetica.</param>
    public void Text(string text, float x, float y, float size, int align = -1, bool bold = false)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        float width = MeasureText(text, size, bold);
        float left = align switch
        {
            0 => x - (width / 2),
            1 => x - width,
            _ => x,
        };

        Page.Append(Invariant, $"BT /{(bold ? "F2" : "F1")} {N(size)} Tf {N(left)} {N(_pageHeight - y)} Td ({Escape(text)}) Tj ET\n");
    }

    /// <summary>Draws text rotated about its centre, in a translucent colour (e.g. a VOID stamp).</summary>
    /// <param name="text">The text.</param>
    /// <param name="centreX">Centre x.</param>
    /// <param name="centreY">Centre y, from the top.</param>
    /// <param name="size">Point size.</param>
    /// <param name="degrees">Counter-clockwise rotation.</param>
    /// <param name="red">Red, 0–1.</param>
    /// <param name="green">Green, 0–1.</param>
    /// <param name="blue">Blue, 0–1.</param>
    public void StampText(string text, float centreX, float centreY, float size, float degrees, float red, float green, float blue)
    {
        double radians = degrees * Math.PI / 180;
        float cos = (float)Math.Cos(radians);
        float sin = (float)Math.Sin(radians);
        float width = MeasureText(text, size, bold: true);

        // Move to the centre, rotate, then start the text half its width left and a third of its size down.
        Page.Append(Invariant, $"q /GS1 gs {N(red)} {N(green)} {N(blue)} rg {N(cos)} {N(sin)} {N(-sin)} {N(cos)} {N(centreX)} {N(_pageHeight - centreY)} cm ");
        Page.Append(Invariant, $"BT /F2 {N(size)} Tf {N(-width / 2)} {N(-size / 3)} Td ({Escape(text)}) Tj ET Q\n");
    }

    /// <summary>A thin black line.</summary>
    /// <param name="x0">Start x.</param>
    /// <param name="y0">Start y.</param>
    /// <param name="x1">End x.</param>
    /// <param name="y1">End y.</param>
    public void Line(float x0, float y0, float x1, float y1)
    {
        Page.Append(Invariant, $"0.75 w {N(x0)} {N(_pageHeight - y0)} m {N(x1)} {N(_pageHeight - y1)} l S\n");
    }

    /// <summary>A black-outlined rectangle.</summary>
    /// <param name="x">Left.</param>
    /// <param name="y">Top.</param>
    /// <param name="width">Width.</param>
    /// <param name="height">Height.</param>
    public void StrokeRect(float x, float y, float width, float height)
    {
        Page.Append(Invariant, $"0.75 w {N(x)} {N(_pageHeight - y - height)} {N(width)} {N(height)} re S\n");
    }

    /// <summary>A solid black rectangle.</summary>
    /// <param name="x">Left.</param>
    /// <param name="y">Top.</param>
    /// <param name="width">Width.</param>
    /// <param name="height">Height.</param>
    public void FillRect(float x, float y, float width, float height)
    {
        Page.Append(Invariant, $"{N(x)} {N(_pageHeight - y - height)} {N(width)} {N(height)} re f\n");
    }

    /// <summary>Writes the finished PDF.</summary>
    /// <param name="title">Document title (shown by readers).</param>
    /// <param name="author">Document author.</param>
    /// <returns>The PDF bytes.</returns>
    public byte[] Build(string title, string author)
    {
        if (_pages.Count == 0)
        {
            AddPage();
        }

        // Fixed objects first, then two per page (page + content). Ids are 1-based.
        const int catalogId = 1, pagesId = 2, fontId = 3, boldFontId = 4, stateId = 5, imageId = 6, maskId = 7, infoId = 8;
        int firstPageId = 9;

        var objects = new List<byte[]>();
        string kids = string.Join(" ", Enumerable.Range(0, _pages.Count).Select(i => $"{firstPageId + (i * 2)} 0 R"));

        objects.Add(Ascii($"<< /Type /Catalog /Pages {pagesId} 0 R >>"));
        objects.Add(Ascii($"<< /Type /Pages /Kids [{kids}] /Count {_pages.Count} >>"));
        objects.Add(Ascii("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"));
        objects.Add(Ascii("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>"));
        objects.Add(Ascii("<< /Type /ExtGState /ca 0.28 >>"));

        if (_imageRgb is not null && _imageAlpha is not null)
        {
            objects.Add(Stream($"/Type /XObject /Subtype /Image /Width {_imageWidth} /Height {_imageHeight} /ColorSpace /DeviceRGB /BitsPerComponent 8 /SMask {maskId} 0 R", _imageRgb));
            objects.Add(Stream($"/Type /XObject /Subtype /Image /Width {_imageWidth} /Height {_imageHeight} /ColorSpace /DeviceGray /BitsPerComponent 8", _imageAlpha));
        }
        else
        {
            // Keep the numbering fixed; an unused null object costs nothing.
            objects.Add(Ascii("null"));
            objects.Add(Ascii("null"));
        }

        objects.Add(Ascii($"<< /Title ({Escape(title)}) /Author ({Escape(author)}) /Creator (GekkoSuite) /CreationDate (D:{DateTime.UtcNow:yyyyMMddHHmmss}Z) >>"));

        string xObjects = _imageRgb is null ? string.Empty : $"/XObject << /Im1 {imageId} 0 R >>";
        for (int i = 0; i < _pages.Count; i++)
        {
            int contentId = firstPageId + (i * 2) + 1;
            objects.Add(Ascii($"<< /Type /Page /Parent {pagesId} 0 R /MediaBox [0 0 {N(_pageWidth)} {N(_pageHeight)}] /Resources << /Font << /F1 {fontId} 0 R /F2 {boldFontId} 0 R >> /ExtGState << /GS1 {stateId} 0 R >> {xObjects} >> /Contents {contentId} 0 R >>"));
            objects.Add(Stream(string.Empty, WinAnsi.GetBytes(_pages[i].ToString())));
        }

        using var output = new MemoryStream();
        WriteAscii(output, "%PDF-1.4\n%âãÏÓ\n");

        var offsets = new long[objects.Count];
        for (int i = 0; i < objects.Count; i++)
        {
            offsets[i] = output.Position;
            WriteAscii(output, $"{i + 1} 0 obj\n");
            output.Write(objects[i]);
            WriteAscii(output, "\nendobj\n");
        }

        long xref = output.Position;
        var table = new StringBuilder();
        table.Append(Invariant, $"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        foreach (long offset in offsets)
        {
            table.Append(Invariant, $"{offset:D10} 00000 n \n");
        }

        table.Append(Invariant, $"trailer\n<< /Size {objects.Count + 1} /Root {catalogId} 0 R /Info {infoId} 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        WriteAscii(output, table.ToString());

        return output.ToArray();
    }

    /// <summary>The page being drawn on.</summary>
    private StringBuilder Page
    {
        get
        {
            if (_pages.Count == 0)
            {
                AddPage();
            }

            return _pages[^1];
        }
    }

    /// <summary>A Flate-compressed stream object.</summary>
    /// <param name="dictionaryEntries">Entries to add to the stream's dictionary.</param>
    /// <param name="data">The uncompressed data.</param>
    /// <returns>The object's bytes.</returns>
    private static byte[] Stream(string dictionaryEntries, byte[] data)
    {
        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(data);
        }

        byte[] body = compressed.ToArray();
        using var result = new MemoryStream();
        WriteAscii(result, $"<< {dictionaryEntries} /Filter /FlateDecode /Length {body.Length} >>\nstream\n");
        result.Write(body);
        WriteAscii(result, "\nendstream");
        return result.ToArray();
    }

    /// <summary>Text as a PDF literal string's contents (WinAnsi, with ( ) \ escaped).</summary>
    /// <param name="text">The text.</param>
    /// <returns>The escaped text.</returns>
    private static string Escape(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (byte code in WinAnsi.GetBytes(text))
        {
            char c = (char)code;
            if (c is '(' or ')' or '\\')
            {
                sb.Append('\\').Append(c);
            }
            else if (code < 32 || code > 126)
            {
                // Octal escape: safe for every byte, and keeps the content stream plain ASCII.
                sb.Append('\\').Append(Convert.ToString(code, 8).PadLeft(3, '0'));
            }
            else
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }

    /// <summary>A number as PDF writes it (invariant, at most two decimals).</summary>
    /// <param name="value">The number.</param>
    /// <returns>Its text.</returns>
    private static string N(float value)
    {
        return value.ToString("0.##", Invariant);
    }

    /// <summary>ASCII bytes of a string.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The bytes.</returns>
    private static byte[] Ascii(string text)
    {
        return Encoding.ASCII.GetBytes(text);
    }

    /// <summary>Writes Latin-1 text (the PDF header's binary marker needs bytes above 127).</summary>
    /// <param name="stream">Where to write.</param>
    /// <param name="text">The text.</param>
    private static void WriteAscii(Stream stream, string text)
    {
        stream.Write(Encoding.Latin1.GetBytes(text));
    }

    /// <summary>
    /// Advance widths (per 1000 units of size) of WinAnsi codes 32–255 in the built-in Helvetica faces. Taken
    /// from Arial, which shares Helvetica's metrics, so text can be measured without any font file.
    /// </summary>
    private static class HelveticaMetrics
    {
        public static readonly int[] Regular =
        [
            278, 278, 355, 556, 556, 889, 667, 191, 333, 333, 389, 584, 278, 333, 278, 278,
            556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 278, 278, 584, 584, 584, 556,
            1015, 667, 667, 722, 722, 667, 611, 778, 722, 278, 500, 667, 556, 833, 722, 778,
            667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 278, 278, 278, 469, 556,
            333, 556, 556, 500, 556, 556, 278, 556, 556, 222, 222, 500, 222, 833, 556, 556,
            556, 556, 333, 500, 278, 556, 500, 722, 500, 500, 500, 334, 260, 334, 584, 750,
            556, 750, 222, 556, 333, 1000, 556, 556, 333, 1000, 667, 333, 1000, 750, 611, 750,
            750, 222, 222, 333, 333, 350, 556, 1000, 333, 1000, 500, 333, 944, 750, 500, 667,
            278, 333, 556, 556, 556, 556, 260, 556, 333, 737, 370, 556, 584, 333, 737, 552,
            400, 549, 333, 333, 333, 576, 537, 333, 333, 333, 365, 556, 834, 834, 834, 611,
            667, 667, 667, 667, 667, 667, 1000, 722, 667, 667, 667, 667, 278, 278, 278, 278,
            722, 722, 778, 778, 778, 778, 778, 584, 778, 722, 722, 722, 722, 667, 667, 611,
            556, 556, 556, 556, 556, 556, 889, 500, 556, 556, 556, 556, 278, 278, 278, 278,
            556, 556, 556, 556, 556, 556, 556, 549, 611, 556, 556, 556, 556, 500, 556, 500,
        ];

        public static readonly int[] Bold =
        [
            278, 333, 474, 556, 556, 889, 722, 238, 333, 333, 389, 584, 278, 333, 278, 278,
            556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 333, 333, 584, 584, 584, 611,
            975, 722, 722, 722, 722, 667, 611, 778, 722, 278, 556, 722, 611, 833, 722, 778,
            667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 333, 278, 333, 584, 556,
            333, 556, 611, 556, 611, 556, 333, 611, 611, 278, 278, 556, 278, 889, 611, 611,
            611, 611, 389, 556, 333, 611, 556, 778, 556, 556, 500, 389, 280, 389, 584, 750,
            556, 750, 278, 556, 500, 1000, 556, 556, 333, 1000, 667, 333, 1000, 750, 611, 750,
            750, 278, 278, 500, 500, 350, 556, 1000, 333, 1000, 556, 333, 944, 750, 500, 667,
            278, 333, 556, 556, 556, 556, 280, 556, 333, 737, 370, 556, 584, 333, 737, 552,
            400, 549, 333, 333, 333, 576, 556, 333, 333, 333, 365, 556, 834, 834, 834, 611,
            722, 722, 722, 722, 722, 722, 1000, 722, 667, 667, 667, 667, 278, 278, 278, 278,
            722, 722, 778, 778, 778, 778, 778, 584, 778, 722, 722, 722, 722, 667, 667, 611,
            556, 556, 556, 556, 556, 556, 889, 556, 556, 556, 556, 556, 278, 278, 278, 278,
            611, 611, 611, 611, 611, 611, 611, 549, 611, 611, 611, 611, 611, 556, 611, 556,
        ];
    }
}
