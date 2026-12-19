using GekkoSuite.Api.Dtos;

namespace GekkoSuite.Api.Services;

/// <summary>
/// The platform console (docs/platform-console.md): every client organization's figures, and onboarding new ones.
/// </summary>
public interface IPlatformService
{
    /// <summary>
    /// Every organization with its figures for the period, and the platform-wide totals.
    /// </summary>
    /// <param name="days">The period, in days back from today.</param>
    /// <returns>The overview.</returns>
    Task<PlatformOverviewDto> GetOverviewAsync(int days);

    /// <summary>
    /// One organization in depth.
    /// </summary>
    /// <param name="organizationId">The organization.</param>
    /// <param name="days">The period, in days back from today.</param>
    /// <returns>The detail, or null if there's no such live organization.</returns>
    Task<TenantDetailDto?> GetTenantAsync(Guid organizationId, int days);

    /// <summary>
    /// The plans and add-ons a new organization can be put on.
    /// </summary>
    /// <returns>The offerings still on sale.</returns>
    Task<List<PlatformOfferingDto>> GetOfferingsAsync();

    /// <summary>
    /// Onboards a client: organization, first store, owner (Org Admin) and subscriptions in one transaction, then
    /// sends the owner their set-password link. Audited.
    /// </summary>
    /// <param name="request">What to create.</param>
    /// <param name="platformAdminId">The admin doing it.</param>
    /// <returns>The new organization and how the invite went.</returns>
    Task<OnboardResultDto> OnboardAsync(OnboardOrganizationRequest request, Guid platformAdminId);

    /// <summary>
    /// Sends the owner a fresh set-password link (older ones stop working). Audited.
    /// </summary>
    /// <param name="organizationId">The organization.</param>
    /// <param name="platformAdminId">The admin doing it.</param>
    /// <returns>How it went, or null if the organization or its owner isn't there.</returns>
    Task<InviteResultDto?> ResendOwnerInviteAsync(Guid organizationId, Guid platformAdminId);
}
