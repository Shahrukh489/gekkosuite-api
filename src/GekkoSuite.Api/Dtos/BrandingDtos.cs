using GekkoSuite.Api.Enums;

namespace GekkoSuite.Api.Dtos;

/// <summary>
/// Builds the public address of an organization's logo (GET /branding/{organizationId}/logo). The upload
/// time rides along as ?v=, so a new logo is a new URL and browsers can cache each one for good.
/// </summary>
public static class BrandingPaths
{
    /// <summary>The logo's path relative to the API's base URL, or null when the org has no such logo.</summary>
    /// <param name="organizationId">The organization.</param>
    /// <param name="logoUpdatedAt">When that logo was uploaded; null = none.</param>
    /// <param name="variant">The main logo (LIGHT) or the one for dark backgrounds (DARK).</param>
    /// <returns>e.g. /branding/{id}/logo?v=1765612800000 (&amp;variant=dark), or null.</returns>
    public static string? LogoPath(Guid organizationId, DateTimeOffset? logoUpdatedAt, LogoVariant variant = LogoVariant.LIGHT)
    {
        if (logoUpdatedAt is null)
        {
            return null;
        }

        string variantQuery = variant == LogoVariant.DARK ? "&variant=dark" : string.Empty;
        return $"/branding/{organizationId}/logo?v={logoUpdatedAt.Value.ToUnixTimeMilliseconds()}{variantQuery}";
    }
}

/// <summary>A logo ready to send to a browser (the public GET endpoint).</summary>
public class OrganizationLogoFileDto
{
    /// <summary>The image bytes.</summary>
    public byte[] Image { get; set; } = [];

    /// <summary>The image's MIME type.</summary>
    public string ContentType { get; set; } = string.Empty;

    /// <summary>When it was uploaded (for Last-Modified / ETag).</summary>
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>The result of uploading or removing a logo.</summary>
public class OrganizationLogoResponse
{
    /// <summary>The new logo's path relative to the API's base URL; null after a removal.</summary>
    public string? LogoPath { get; set; }

    /// <summary>A solid white background was found and removed from the upload.</summary>
    public bool BackgroundRemoved { get; set; }
}
