using SkiaSharp;

namespace GekkoSuite.Api.Services;

/// <summary>
/// Makes an uploaded logo sit seamlessly on any page (docs/branding.md, "Transparent backgrounds"). Most logos
/// arrive on a solid white box (every JPEG, and many PNGs); that box is removed so only the logo shows, and
/// empty margins are trimmed so the logo lines up in the header.
///
/// Only a light (white or off-white) background is removed, and only the part of it connected to the image's
/// edges: white inside the logo (a white figure, the inside of an "o") stays. A dark or coloured surround is
/// left alone, since that is usually a badge-style logo rather than a background.
/// </summary>
public static class LogoBackground
{
    // Colour distance (largest per-channel difference) up to which a pixel is pure background.
    private const int SolidTolerance = 10;

    // Up to this distance a pixel is a blend of logo and background (anti-aliased edges): made partly transparent.
    private const int EdgeTolerance = 48;

    // A light background (main logo): each channel at least this light.
    private const int MinLightBackgroundChannel = 200;

    // A dark background (logo for dark backgrounds): each channel at most this dark.
    private const int MaxDarkBackgroundChannel = 55;

    // Share of edge pixels that must be the background colour for the image to count as "on a background".
    private const double MinBackgroundBorderShare = 0.85;

    /// <summary>
    /// Removes a solid light background connected to the image's edges, softening the edge pixels so curves and
    /// text stay smooth. Does nothing when the image has no such background (already transparent, a coloured or
    /// dark surround, or a busy edge such as a photo).
    /// </summary>
    /// <param name="bitmap">The decoded logo, RGBA8888 unpremultiplied; changed in place.</param>
    /// <param name="darkBackground">Remove a dark (black or near-black) box instead of a light one: for the logo made for dark backgrounds.</param>
    /// <returns>True if a background was removed.</returns>
    public static bool TryRemove(SKBitmap bitmap, bool darkBackground)
    {
        if (bitmap.ColorType != SKColorType.Rgba8888 || bitmap.AlphaType != SKAlphaType.Unpremul)
        {
            throw new ArgumentException("Expected an RGBA8888 unpremultiplied bitmap.", nameof(bitmap));
        }

        int width = bitmap.Width;
        int height = bitmap.Height;
        if (width < 3 || height < 3)
        {
            return false;
        }

        // A copy, written back at the end, so the lambdas and the flood fill below can read it.
        byte[] pixels = bitmap.GetPixelSpan().ToArray();
        List<int> border = BorderPixels(width, height);

        // Already transparent around the edges: nothing to remove.
        int opaqueBorder = border.Count(index => pixels[index * 4 + 3] >= 250);
        if (opaqueBorder < border.Count * MinBackgroundBorderShare)
        {
            return false;
        }

        (byte r, byte g, byte b) background = MedianColor(pixels, border);
        bool toneMatches = darkBackground
            ? Math.Max(background.r, Math.Max(background.g, background.b)) <= MaxDarkBackgroundChannel
            : Math.Min(background.r, Math.Min(background.g, background.b)) >= MinLightBackgroundChannel;
        if (!toneMatches)
        {
            return false;
        }

        int matching = border.Count(index => pixels[index * 4 + 3] >= 250 && Distance(pixels, index, background) <= EdgeTolerance / 2);
        if (matching < border.Count * MinBackgroundBorderShare)
        {
            return false;
        }

        // Flood from the edges through background-coloured pixels only, so white inside the logo is kept.
        bool[] reached = new bool[width * height];
        var queue = new Queue<int>();
        foreach (int index in border)
        {
            if (!reached[index] && Distance(pixels, index, background) <= EdgeTolerance)
            {
                reached[index] = true;
                queue.Enqueue(index);
            }
        }

        while (queue.Count > 0)
        {
            int index = queue.Dequeue();
            int x = index % width;
            int y = index / width;
            TryVisit(x - 1, y);
            TryVisit(x + 1, y);
            TryVisit(x, y - 1);
            TryVisit(x, y + 1);
        }

        void TryVisit(int x, int y)
        {
            if (x < 0 || y < 0 || x >= width || y >= height)
            {
                return;
            }

            int index = y * width + x;
            if (!reached[index] && Distance(pixels, index, background) <= EdgeTolerance)
            {
                reached[index] = true;
                queue.Enqueue(index);
            }
        }

        int keptPixels = 0;
        for (int index = 0; index < width * height; index++)
        {
            int offset = index * 4;
            if (!reached[index])
            {
                if (pixels[offset + 3] > 8)
                {
                    keptPixels++;
                }

                continue;
            }

            int distance = Distance(pixels, index, background);
            if (distance <= SolidTolerance)
            {
                pixels[offset + 3] = 0;
                continue;
            }

            // An edge pixel is logo colour blended into the background: recover the logo colour and keep only its share.
            double coverage = (double)(distance - SolidTolerance) / (EdgeTolerance - SolidTolerance);
            pixels[offset] = Unblend(pixels[offset], background.r, coverage);
            pixels[offset + 1] = Unblend(pixels[offset + 1], background.g, coverage);
            pixels[offset + 2] = Unblend(pixels[offset + 2], background.b, coverage);
            pixels[offset + 3] = (byte)Math.Min(pixels[offset + 3], Math.Round(coverage * 255));
            if (pixels[offset + 3] > 8)
            {
                keptPixels++;
            }
        }

        // An image that is almost entirely background has no logo to keep: leave it as uploaded rather than store nothing.
        if (keptPixels < width * height / 200)
        {
            return false;
        }

        pixels.CopyTo(bitmap.GetPixelSpan());
        return true;
    }

    /// <summary>The smallest rectangle holding every visible pixel, plus a little room; the whole image if none are visible.</summary>
    /// <param name="bitmap">The logo (unpremultiplied RGBA8888).</param>
    /// <returns>The bounds to keep.</returns>
    public static SKRectI ContentBounds(SKBitmap bitmap)
    {
        const int padding = 2;
        ReadOnlySpan<byte> pixels = bitmap.GetPixelSpan();
        int width = bitmap.Width;
        int height = bitmap.Height;
        int left = width, top = height, right = -1, bottom = -1;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (pixels[(y * width + x) * 4 + 3] > 8)
                {
                    left = Math.Min(left, x);
                    top = Math.Min(top, y);
                    right = Math.Max(right, x);
                    bottom = Math.Max(bottom, y);
                }
            }
        }

        if (right < 0)
        {
            return new SKRectI(0, 0, width, height);
        }

        return new SKRectI(Math.Max(0, left - padding), Math.Max(0, top - padding), Math.Min(width, right + 1 + padding), Math.Min(height, bottom + 1 + padding));
    }

    /// <summary>Every pixel on the image's four edges, each once.</summary>
    /// <param name="width">Image width.</param>
    /// <param name="height">Image height.</param>
    /// <returns>Pixel indexes.</returns>
    private static List<int> BorderPixels(int width, int height)
    {
        var indexes = new List<int>(2 * (width + height));
        for (int x = 0; x < width; x++)
        {
            indexes.Add(x);
            indexes.Add((height - 1) * width + x);
        }

        for (int y = 1; y < height - 1; y++)
        {
            indexes.Add(y * width);
            indexes.Add(y * width + width - 1);
        }

        return indexes;
    }

    /// <summary>The median colour of the opaque pixels among the given ones (robust to a few logo pixels touching the edge).</summary>
    /// <param name="pixels">RGBA bytes.</param>
    /// <param name="indexes">Pixels to look at.</param>
    /// <returns>The colour.</returns>
    private static (byte r, byte g, byte b) MedianColor(ReadOnlySpan<byte> pixels, List<int> indexes)
    {
        var reds = new List<byte>(indexes.Count);
        var greens = new List<byte>(indexes.Count);
        var blues = new List<byte>(indexes.Count);
        foreach (int index in indexes)
        {
            if (pixels[index * 4 + 3] >= 250)
            {
                reds.Add(pixels[index * 4]);
                greens.Add(pixels[index * 4 + 1]);
                blues.Add(pixels[index * 4 + 2]);
            }
        }

        reds.Sort();
        greens.Sort();
        blues.Sort();
        return (reds[reds.Count / 2], greens[greens.Count / 2], blues[blues.Count / 2]);
    }

    /// <summary>How far a pixel's colour is from the background: the largest per-channel difference.</summary>
    /// <param name="pixels">RGBA bytes.</param>
    /// <param name="index">The pixel.</param>
    /// <param name="background">The background colour.</param>
    /// <returns>0 (same) to 255.</returns>
    private static int Distance(ReadOnlySpan<byte> pixels, int index, (byte r, byte g, byte b) background)
    {
        int offset = index * 4;
        return Math.Max(Math.Abs(pixels[offset] - background.r), Math.Max(Math.Abs(pixels[offset + 1] - background.g), Math.Abs(pixels[offset + 2] - background.b)));
    }

    /// <summary>Recovers a logo channel from a pixel blended over the background: observed = logo × coverage + background × (1 − coverage).</summary>
    /// <param name="observed">The pixel's channel.</param>
    /// <param name="background">The background's channel.</param>
    /// <param name="coverage">How much of the pixel is logo (0–1).</param>
    /// <returns>The logo's channel.</returns>
    private static byte Unblend(byte observed, byte background, double coverage)
    {
        if (coverage <= 0)
        {
            return observed;
        }

        double logo = background + (observed - background) / coverage;
        return (byte)Math.Clamp(Math.Round(logo), 0, 255);
    }
}
