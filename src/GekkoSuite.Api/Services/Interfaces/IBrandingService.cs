using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Enums;

namespace GekkoSuite.Api.Services;

/// <summary>An organization's logo (docs/branding.md): upload, removal, and serving it publicly.</summary>
public interface IBrandingService
{
    /// <summary>The largest upload accepted, in bytes, before any decoding.</summary>
    const long MaxUploadBytes = 2 * 1024 * 1024;

    /// <summary>A live organization's logo, for the public GET endpoint.</summary>
    /// <param name="organizationId">The organization.</param>
    /// <param name="variant">The main logo (LIGHT) or the one for dark backgrounds (DARK).</param>
    /// <returns>The logo, or null if it has none (or the org doesn't exist).</returns>
    Task<OrganizationLogoFileDto?> GetLogoAsync(Guid organizationId, LogoVariant variant);

    /// <summary>
    /// Replaces the organization's logo. The upload must be a PNG, JPEG or WebP; it is decoded, shrunk to fit
    /// 512 × 512 and re-encoded as PNG, and only that copy is stored. Throws BadRequestException when the
    /// file is empty, too big, or not a readable image of an allowed type.
    /// </summary>
    /// <param name="organizationId">The caller's organization.</param>
    /// <param name="userId">Who uploaded it.</param>
    /// <param name="upload">The uploaded file's bytes.</param>
    /// <param name="removeBackground">Remove a solid background box (white for the main logo, dark for the dark one).</param>
    /// <param name="variant">The main logo (LIGHT) or the one for dark backgrounds (DARK).</param>
    /// <returns>The new logo's path.</returns>
    Task<OrganizationLogoResponse> SaveLogoAsync(Guid organizationId, Guid userId, byte[] upload, bool removeBackground, LogoVariant variant);

    /// <summary>Removes the organization's logo; the apps fall back to the GekkoSuite mark.</summary>
    /// <param name="organizationId">The caller's organization.</param>
    /// <param name="variant">Which logo; removing the dark one falls back to the main logo on dark backgrounds.</param>
    /// <returns>A response with no logo path.</returns>
    Task<OrganizationLogoResponse> DeleteLogoAsync(Guid organizationId, LogoVariant variant);
}
