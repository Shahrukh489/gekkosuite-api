using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

/// <summary>
/// The platform console's data (docs/platform-console.md). Platform tables are read and written with no tenant;
/// tenant data is only ever read or written with ONE organization stamped, never across organizations.
/// </summary>
public interface IPlatformRepository
{
    /// <summary>
    /// Finds a platform admin by login email.
    /// </summary>
    /// <param name="email">The email, lowercased.</param>
    /// <returns>The admin, or null.</returns>
    Task<PlatformAdminEntity?> GetAdminByEmailAsync(string email);

    /// <summary>
    /// Finds a platform admin by id.
    /// </summary>
    /// <param name="platformAdminId">The admin's id.</param>
    /// <returns>The admin, or null.</returns>
    Task<PlatformAdminEntity?> GetAdminByIdAsync(Guid platformAdminId);

    /// <summary>
    /// Counts a wrong password, locking the login once it reaches the threshold.
    /// </summary>
    /// <param name="platformAdminId">The admin.</param>
    /// <param name="threshold">Wrong passwords in a row that lock it.</param>
    /// <param name="lockUntil">Until when it locks.</param>
    Task RecordFailedLoginAsync(Guid platformAdminId, int threshold, DateTimeOffset lockUntil);

    /// <summary>
    /// Clears the wrong-password count and stamps the sign-in time.
    /// </summary>
    /// <param name="platformAdminId">The admin.</param>
    Task RecordSuccessfulLoginAsync(Guid platformAdminId);

    /// <summary>
    /// Finds the active admin a live set-password link belongs to.
    /// </summary>
    /// <param name="tokenHash">SHA-256 hex of the link secret.</param>
    /// <param name="now">The current time.</param>
    /// <returns>The admin, or null if the link is unknown, used or expired.</returns>
    Task<PlatformAdminEntity?> GetAdminBySetupTokenAsync(string tokenHash, DateTimeOffset now);

    /// <summary>
    /// Sets the password and spends the link, only if the link is still live.
    /// </summary>
    /// <param name="platformAdminId">The admin.</param>
    /// <param name="tokenHash">The link's hash.</param>
    /// <param name="passwordHash">The new Argon2id hash.</param>
    /// <param name="now">The current time.</param>
    /// <returns>Whether it was set.</returns>
    Task<bool> CompleteSetupAsync(Guid platformAdminId, string tokenHash, string passwordHash, DateTimeOffset now);

    /// <summary>
    /// Every live organization, newest first (read-only unscoped: ids and names only).
    /// </summary>
    /// <returns>The organizations.</returns>
    Task<IEnumerable<PlatformOrganizationRefEntity>> GetOrganizationsAsync();

    /// <summary>
    /// One live organization by id (read-only unscoped).
    /// </summary>
    /// <param name="organizationId">The organization.</param>
    /// <returns>It, or null.</returns>
    Task<PlatformOrganizationRefEntity?> GetOrganizationAsync(Guid organizationId);

    /// <summary>
    /// One organization's headline figures, read with it stamped for RLS.
    /// </summary>
    /// <param name="organizationId">The organization.</param>
    /// <param name="since">Start of the period.</param>
    /// <param name="previousSince">Start of the period before it.</param>
    /// <returns>The figures, or null if it isn't there.</returns>
    Task<TenantSummaryEntity?> GetTenantSummaryAsync(Guid organizationId, DateTimeOffset since, DateTimeOffset previousSince);

    /// <summary>
    /// One organization's live subscriptions with their offerings.
    /// </summary>
    /// <param name="organizationId">The organization.</param>
    /// <returns>The subscriptions.</returns>
    Task<IEnumerable<TenantSubscriptionEntity>> GetSubscriptionsAsync(Guid organizationId);

    /// <summary>
    /// One organization's sales per day (UTC), every day from firstDay to lastDay, zeros included.
    /// </summary>
    /// <param name="organizationId">The organization.</param>
    /// <param name="firstDay">The first day.</param>
    /// <param name="lastDay">The last day.</param>
    /// <returns>One row per day.</returns>
    Task<IEnumerable<TenantSalesDayEntity>> GetSalesTrendAsync(Guid organizationId, DateOnly firstDay, DateOnly lastDay);

    /// <summary>
    /// One organization's stores with their figures for the period.
    /// </summary>
    /// <param name="organizationId">The organization.</param>
    /// <param name="since">Start of the period.</param>
    /// <returns>The stores.</returns>
    Task<IEnumerable<TenantStoreEntity>> GetStoresAsync(Guid organizationId, DateTimeOffset since);

    /// <summary>
    /// One organization's staff logins.
    /// </summary>
    /// <param name="organizationId">The organization.</param>
    /// <returns>The users, owner first.</returns>
    Task<IEnumerable<TenantUserEntity>> GetUsersAsync(Guid organizationId);

    /// <summary>
    /// The audit log for one organization, newest first.
    /// </summary>
    /// <param name="organizationId">The organization.</param>
    /// <param name="limit">At most this many entries.</param>
    /// <returns>The entries.</returns>
    Task<IEnumerable<PlatformAuditEntity>> GetActivityAsync(Guid organizationId, int limit);

    /// <summary>
    /// The offering catalog still on sale (global, no tenant).
    /// </summary>
    /// <returns>The offerings, plans first.</returns>
    Task<IEnumerable<PlatformOfferingDto>> GetActiveOfferingsAsync();

    /// <summary>
    /// Whether any staff login, in any organization, already has this email (logins are unique system-wide).
    /// </summary>
    /// <param name="email">The email, lowercased.</param>
    /// <returns>True if taken.</returns>
    Task<bool> IsStaffEmailTakenAsync(string email);

    /// <summary>
    /// Creates an organization with its first store, owner (Org Admin) and subscriptions, in one transaction
    /// stamped with the new organization's id.
    /// </summary>
    /// <param name="request">What to create (already validated).</param>
    /// <param name="organizationId">The new organization's id.</param>
    /// <param name="ownerUserId">The owner's new user id.</param>
    /// <param name="offeringIds">The plan and add-ons.</param>
    /// <param name="now">The current time.</param>
    Task CreateOrganizationAsync(OnboardOrganizationRequest request, Guid organizationId, Guid ownerUserId, IReadOnlyList<Guid> offeringIds, DateTimeOffset now);

    /// <summary>
    /// Writes an audit-log entry.
    /// </summary>
    /// <param name="platformAdminId">Who did it.</param>
    /// <param name="action">What, e.g. ORGANIZATION_CREATED.</param>
    /// <param name="organizationId">The organization acted on, if any.</param>
    /// <param name="detailsJson">Details as JSON, if any.</param>
    Task AddAuditAsync(Guid platformAdminId, string action, Guid? organizationId, string? detailsJson);
}
