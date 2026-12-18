using SkiaSharp;

using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Enums;
using GekkoSuite.Api.Exceptions;
using GekkoSuite.Api.Repositories;

namespace GekkoSuite.Api.Services;

public class BrandingService : IBrandingService
{
    // The stored logo fits in this square; big enough for a sharp header on high-DPI screens.
    private const int MaxLogoSide = 512;

    // Read from the file's header before decoding, so a small file claiming huge dimensions (a
    // "decompression bomb") is refused without allocating its pixels. 16 MP decodes to 64 MB at most.
    private const int MaxSourceSide = 6000;
    private const long MaxSourcePixels = 16_000_000;

    private const string StoredContentType = "image/png";

    private readonly IBrandingRepository _brandingRepository;

    public BrandingService(IBrandingRepository brandingRepository)
    {
        _brandingRepository = brandingRepository;
    }

    /// <inheritdoc />
    public async Task<OrganizationLogoFileDto?> GetLogoAsync(Guid organizationId, LogoVariant variant)
    {
        OrganizationLogoEntity? logo = await _brandingRepository.GetLogoAsync(organizationId, variant);
        if (logo is null)
        {
            return null;
        }

        return new OrganizationLogoFileDto { Image = logo.Image, ContentType = logo.ContentType, UpdatedAt = logo.UpdatedAt };
    }

    /// <inheritdoc />
    public async Task<OrganizationLogoResponse> SaveLogoAsync(Guid organizationId, Guid userId, byte[] upload, bool removeBackground, LogoVariant variant)
    {
        if (upload.Length == 0)
        {
            throw new BadRequestException("Choose an image file to upload.");
        }

        if (upload.Length > IBrandingService.MaxUploadBytes)
        {
            throw new BadRequestException("That file is too big. Upload an image under 2 MB.");
        }

        // The main logo loses a white box; the one for dark backgrounds loses a black box.
        (byte[] png, int width, int height, bool backgroundRemoved) = ReencodeLogo(upload, removeBackground, variant == LogoVariant.DARK);

        DateTimeOffset updatedAt = await _brandingRepository.SaveLogoAsync(organizationId, userId, variant, png, StoredContentType, width, height);

        return new OrganizationLogoResponse { LogoPath = BrandingPaths.LogoPath(organizationId, updatedAt, variant), BackgroundRemoved = backgroundRemoved };
    }

    /// <inheritdoc />
    public async Task<OrganizationLogoResponse> DeleteLogoAsync(Guid organizationId, LogoVariant variant)
    {
        await _brandingRepository.DeleteLogoAsync(organizationId, variant);

        return new OrganizationLogoResponse { LogoPath = null };
    }

    /// <summary>
    /// Decodes an upload (PNG, JPEG or WebP only — the file's contents decide, not its name), removes a solid
    /// white background and trims empty margins (LogoBackground), shrinks it to fit MaxLogoSide and re-encodes it
    /// as PNG. Re-encoding means only pixels survive: no metadata, and nothing a crafted file could smuggle
    /// through to a browser.
    /// </summary>
    /// <param name="upload">The uploaded bytes.</param>
    /// <param name="removeBackground">Remove a solid background box so the logo sits on any page.</param>
    /// <param name="darkBackground">The box to remove is dark (the logo for dark backgrounds) rather than white.</param>
    /// <returns>The PNG, its dimensions, and whether a background was removed.</returns>
    private static (byte[] Png, int Width, int Height, bool BackgroundRemoved) ReencodeLogo(byte[] upload, bool removeBackground, bool darkBackground)
    {
        const string unreadable = "That file isn't an image we can read. Upload a PNG, JPEG or WebP.";

        using SKData data = SKData.CreateCopy(upload);
        using SKCodec? codec = SKCodec.Create(data);
        if (codec is null)
        {
            throw new BadRequestException(unreadable);
        }

        if (codec.EncodedFormat is not (SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Webp))
        {
            throw new BadRequestException("Upload a PNG, JPEG or WebP image. Other formats, including SVG and GIF, aren't accepted.");
        }

        int sourceWidth = codec.Info.Width;
        int sourceHeight = codec.Info.Height;
        if (sourceWidth <= 0 || sourceHeight <= 0)
        {
            throw new BadRequestException(unreadable);
        }

        if (sourceWidth > MaxSourceSide || sourceHeight > MaxSourceSide || (long)sourceWidth * sourceHeight > MaxSourcePixels)
        {
            throw new BadRequestException($"That image is too large ({sourceWidth} × {sourceHeight}). Use one no bigger than {MaxSourceSide} pixels on each side.");
        }

        // Unpremultiplied, so background removal reads and writes true colours.
        var decodeInfo = new SKImageInfo(sourceWidth, sourceHeight, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        using var source = new SKBitmap(decodeInfo);
        SKCodecResult result = codec.GetPixels(decodeInfo, source.GetPixels());
        if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
        {
            throw new BadRequestException(unreadable);
        }

        bool backgroundRemoved = removeBackground && LogoBackground.TryRemove(source, darkBackground);
        SKRectI content = LogoBackground.ContentBounds(source);

        double scale = Math.Min(1.0, (double)MaxLogoSide / Math.Max(content.Width, content.Height));
        int width = Math.Max(1, (int)Math.Round(content.Width * scale));
        int height = Math.Max(1, (int)Math.Round(content.Height * scale));

        // Crop to the content and scale in one draw onto a transparent canvas.
        using SKImage sourceImage = SKImage.FromBitmap(source);
        using SKSurface surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        surface.Canvas.Clear(SKColors.Transparent);
        surface.Canvas.DrawImage(sourceImage, SKRect.Create(content.Left, content.Top, content.Width, content.Height), SKRect.Create(width, height), new SKSamplingOptions(SKCubicResampler.Mitchell), null);

        using SKImage image = surface.Snapshot();
        using SKData? encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        if (encoded is null)
        {
            throw new InvalidOperationException("Couldn't encode the logo as PNG.");
        }

        return (encoded.ToArray(), width, height, backgroundRemoved);
    }
}
