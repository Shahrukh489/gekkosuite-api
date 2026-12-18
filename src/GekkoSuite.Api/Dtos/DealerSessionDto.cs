using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Enums;

namespace GekkoSuite.Api.Dtos;

/// <summary>
/// The signed-in dealer, as the dealer portal sees it (GET /dealer/me). Client-safe: no credential, no
/// lockout state, no organization internals beyond what the dealer already knows about itself.
/// </summary>
public class DealerSessionDto
{
    /// <summary>The signed-in contact.</summary>
    public Guid ContactId { get; set; }

    /// <summary>The contact's name.</summary>
    public string ContactName { get; set; } = string.Empty;

    /// <summary>The contact's email (their login).</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>The organization (supplier) the dealer buys from.</summary>
    public string OrganizationName { get; set; } = string.Empty;

    /// <summary>The supplier's logo, relative to the API's base URL; null if it has none.</summary>
    public string? OrganizationLogoPath { get; set; }

    /// <summary>The supplier's logo for dark backgrounds (the portal's dark mode); null if it has none.</summary>
    public string? OrganizationDarkLogoPath { get; set; }

    /// <summary>The business the contact buys for.</summary>
    public Guid CustomerId { get; set; }

    /// <summary>The business's display name.</summary>
    public string BusinessName { get; set; } = string.Empty;

    /// <summary>The store whose catalog the dealer orders from; null until staff set one.</summary>
    public Guid? HomeStoreId { get; set; }

    /// <summary>That store's name.</summary>
    public string? HomeStoreName { get; set; }

    /// <summary>Map from DealerContactAuthEntity, dropping the credential and lockout fields.</summary>
    /// <param name="entity">The live dealer login.</param>
    /// <returns>The client-safe session.</returns>
    public static DealerSessionDto FromEntity(DealerContactAuthEntity entity)
    {
        return new DealerSessionDto()
        {
            ContactId = entity.CustomerContactId,
            ContactName = entity.ContactName,
            Email = entity.Email,
            OrganizationName = entity.OrganizationName,
            OrganizationLogoPath = BrandingPaths.LogoPath(entity.OrganizationId, entity.OrganizationLogoUpdatedAt),
            OrganizationDarkLogoPath = BrandingPaths.LogoPath(entity.OrganizationId, entity.OrganizationDarkLogoUpdatedAt, LogoVariant.DARK),
            CustomerId = entity.CustomerId,
            BusinessName = entity.BusinessName,
            HomeStoreId = entity.HomeStoreId,
            HomeStoreName = entity.HomeStoreName,
        };
    }
}
