using System.Text.Json.Serialization;

using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Enums;

namespace GekkoSuite.Api.Dtos;

public class OrganizationDto
{
    /// <summary>The organization's id.</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>The business's display name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Optional note about the business.</summary>
    public string? Description { get; set; }

    /// <summary>The org's overall billing status.</summary>
    public BillingStatus BillingStatus { get; set; }

    /// <summary>When the org was created (stored UTC).</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>The org's logo, relative to the API's base URL (GET /branding/{id}/logo?v=…); null if it has none.</summary>
    public string? LogoPath { get; set; }

    /// <summary>The org's logo for dark backgrounds (GET /branding/{id}/logo?variant=dark); null if it has none, then LogoPath is used there too.</summary>
    public string? DarkLogoPath { get; set; }

    /// <summary>The org's live subscriptions (billing detail); omitted when it has none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<SubscriptionDto>? Subscriptions { get; set; }

    /// <summary>The org-scoped feature codes the org's live offerings enable (for gating org screens); omitted when empty.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? Features { get; set; }

    /// <summary>Map from OrganizationEntity to OrganizationDto (subscriptions folded in, features flattened from them).</summary>
    public static OrganizationDto FromEntity(OrganizationEntity organizationEntity)
    {
        List<string> features = organizationEntity.Subscriptions
            .SelectMany(subscription => subscription.Features)
            .Distinct()
            .OrderBy(code => code)
            .ToList();

        return new OrganizationDto()
        {
            OrganizationId = organizationEntity.OrganizationId,
            Name = organizationEntity.Name,
            Description = organizationEntity.Description,
            BillingStatus = organizationEntity.BillingStatus,
            CreatedAt = organizationEntity.CreatedAt,
            LogoPath = BrandingPaths.LogoPath(organizationEntity.OrganizationId, organizationEntity.LogoUpdatedAt),
            DarkLogoPath = BrandingPaths.LogoPath(organizationEntity.OrganizationId, organizationEntity.DarkLogoUpdatedAt, LogoVariant.DARK),
            Subscriptions = organizationEntity.Subscriptions.Count > 0
                ? SubscriptionDto.FromEntityList(organizationEntity.Subscriptions)
                : null,
            Features = features.Count > 0 ? features : null,
        };
    }
}
