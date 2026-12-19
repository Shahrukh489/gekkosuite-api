using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Enums;

namespace GekkoSuite.Api.Repositories;

public interface IBrandingRepository
{
    /// <summary>
    /// Finds a live organization's logo by the organization id alone (no tenant context — the logo is
    /// public, see BrandingController), or null if it has none or the org is deleted.
    /// </summary>
    /// <param name="organizationId">The organization.</param>
    /// <returns>The logo, or null.</returns>
    /// <param name="variant">The main logo (LIGHT) or the one for dark backgrounds (DARK).</param>
    Task<OrganizationLogoEntity?> GetLogoAsync(Guid organizationId, LogoVariant variant);

    /// <summary>
    /// A live organization's logos (both variants, whichever exist) without the image bytes, for emails.
    /// </summary>
    /// <param name="organizationId">The organization.</param>
    /// <returns>Zero, one or two rows.</returns>
    Task<IEnumerable<OrganizationLogoInfoEntity>> GetLogoInfoAsync(Guid organizationId);

    /// <summary>Inserts or replaces the organization's logo.</summary>
    /// <param name="organizationId">The caller's organization.</param>
    /// <param name="userId">Who uploaded it.</param>
    /// <param name="variant">Which logo.</param>
    /// <param name="image">The re-encoded image.</param>
    /// <param name="contentType">Its MIME type.</param>
    /// <param name="width">Width in pixels.</param>
    /// <param name="height">Height in pixels.</param>
    /// <returns>When it was stored (the logo's new version).</returns>
    Task<DateTimeOffset> SaveLogoAsync(Guid organizationId, Guid userId, LogoVariant variant, byte[] image, string contentType, int width, int height);

    /// <summary>Removes the organization's logo, if it has one.</summary>
    /// <param name="organizationId">The caller's organization.</param>
    /// <returns>Rows removed (0 or 1).</returns>
    /// <param name="variant">Which logo.</param>
    Task<int> DeleteLogoAsync(Guid organizationId, LogoVariant variant);
}
