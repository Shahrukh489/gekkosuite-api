using SkiaSharp;

using GekkoSuite.Api.Exceptions;

namespace GekkoSuite.Api.Services;

/// <summary>
/// Turns an uploaded shipment photo (usually straight from a phone camera) into what's stored: turned upright
/// (phones save photos sideways and record which way is up), shrunk to fit 1600 × 1600, and re-encoded as a JPEG.
/// Re-encoding means only pixels survive: no location or camera metadata, and nothing a crafted file could smuggle
/// through to a browser.
/// </summary>
public static class ShipmentPhotoProcessor
{
    /// <summary>The largest upload accepted, in bytes, before any decoding (phone photos run 3–12 MB).</summary>
    public const long MaxUploadBytes = 15 * 1024 * 1024;

    // The stored photo fits in this square: sharp on any screen, a few hundred KB.
    private const int MaxSide = 1600;

    // Read from the header before decoding, so a small file claiming huge dimensions is refused without allocating.
    private const int MaxSourceSide = 12000;
    private const long MaxSourcePixels = 60_000_000;

    private const int JpegQuality = 82;

    /// <summary>Checks, orients, shrinks and re-encodes a photo.</summary>
    /// <param name="upload">The uploaded bytes.</param>
    /// <returns>The JPEG and its dimensions.</returns>
    /// <exception cref="BadRequestException">Not a readable JPEG, PNG or WebP, or far too large.</exception>
    public static (byte[] Jpeg, int Width, int Height) Process(byte[] upload)
    {
        const string unreadable = "That file isn't a photo we can read. Upload a JPEG, PNG or WebP.";

        using SKData data = SKData.CreateCopy(upload);
        using SKCodec? codec = SKCodec.Create(data);
        if (codec is null)
        {
            throw new BadRequestException(unreadable);
        }

        if (codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp))
        {
            throw new BadRequestException("Upload a JPEG, PNG or WebP photo. On an iPhone, the camera's photos upload as JPEG automatically.");
        }

        int sourceWidth = codec.Info.Width;
        int sourceHeight = codec.Info.Height;
        if (sourceWidth <= 0 || sourceHeight <= 0)
        {
            throw new BadRequestException(unreadable);
        }

        if (sourceWidth > MaxSourceSide || sourceHeight > MaxSourceSide || (long)sourceWidth * sourceHeight > MaxSourcePixels)
        {
            throw new BadRequestException($"That photo is too large ({sourceWidth} × {sourceHeight}). Use one no bigger than {MaxSourceSide} pixels on each side.");
        }

        // Decode already scaled down when the format allows it (JPEG decodes at 1/2, 1/4, 1/8): far less memory for a 48 MP photo.
        float decodeScale = Math.Min(1f, (float)MaxSide / Math.Max(sourceWidth, sourceHeight));
        SKSizeI decodeSize = codec.GetScaledDimensions(decodeScale);
        if (decodeSize.Width < Math.Min(sourceWidth, MaxSide) / 2 || decodeSize.Width <= 0 || decodeSize.Height <= 0)
        {
            decodeSize = new SKSizeI(sourceWidth, sourceHeight);
        }

        var decodeInfo = new SKImageInfo(decodeSize.Width, decodeSize.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var decoded = new SKBitmap(decodeInfo);
        SKCodecResult result = codec.GetPixels(decodeInfo, decoded.GetPixels());
        if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
        {
            throw new BadRequestException(unreadable);
        }

        // Upright size: the camera's "which way is up" can swap width and height.
        SKEncodedOrigin origin = codec.EncodedOrigin;
        bool swapsSides = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        int uprightWidth = swapsSides ? decoded.Height : decoded.Width;
        int uprightHeight = swapsSides ? decoded.Width : decoded.Height;

        double scale = Math.Min(1.0, (double)MaxSide / Math.Max(uprightWidth, uprightHeight));
        int width = Math.Max(1, (int)Math.Round(uprightWidth * scale));
        int height = Math.Max(1, (int)Math.Round(uprightHeight * scale));

        using SKSurface surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        SKCanvas canvas = surface.Canvas;
        // JPEG has no transparency: a transparent PNG goes on white rather than black.
        canvas.Clear(SKColors.White);
        canvas.Scale((float)scale);
        canvas.Concat(OrientationMatrix(origin, decoded.Width, decoded.Height));

        using SKImage source = SKImage.FromBitmap(decoded);
        canvas.DrawImage(source, 0, 0, new SKSamplingOptions(SKCubicResampler.Mitchell));

        using SKImage image = surface.Snapshot();
        using SKData? encoded = image.Encode(SKEncodedImageFormat.Jpeg, JpegQuality);
        if (encoded is null)
        {
            throw new InvalidOperationException("Couldn't encode the photo as JPEG.");
        }

        return (encoded.ToArray(), width, height);
    }

    /// <summary>
    /// Maps a photo as stored to how it should be seen, from the camera's orientation tag. For a stored image of
    /// width w and height h, each case sends a stored pixel (x, y) to its upright position.
    /// </summary>
    /// <param name="origin">The orientation tag.</param>
    /// <param name="w">Stored width.</param>
    /// <param name="h">Stored height.</param>
    /// <returns>The transform.</returns>
    private static SKMatrix OrientationMatrix(SKEncodedOrigin origin, int w, int h)
    {
        return origin switch
        {
            // mirrored left-right: (w - x, y)
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
            // upside down: (w - x, h - y)
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
            // mirrored top-bottom: (x, h - y)
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
            // transposed: (y, x)
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            // turned 90° clockwise (the usual phone portrait shot): (h - y, x)
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
            // transverse: (h - y, w - x)
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
            // turned 90° counter-clockwise: (y, w - x)
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
            _ => SKMatrix.Identity,
        };
    }
}
