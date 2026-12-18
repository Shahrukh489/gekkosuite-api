using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

public interface IDealerAuthRepository
{
    /// <summary>
    /// Finds every live dealer login for an email: active, non-deleted contacts holding a password hash, on
    /// active, non-deleted BUSINESS customers. At most one per organization
    /// (customer_contact_one_portal_login_per_org_email, 1_0_16.sql), so several only when the same person
    /// buys from several organizations. Pre-tenant (the org isn't known yet), so unscoped.
    /// </summary>
    /// <param name="email">The lower-cased login email.</param>
    /// <returns>The logins, by organization name; empty if there are none.</returns>
    Task<IEnumerable<DealerContactAuthEntity>> GetPortalLoginsByEmailAsync(string email);

    /// <summary>
    /// Re-reads a live dealer login by contact id — run on every dealer request, so revoking access,
    /// deactivating the contact or the dealer, or deleting either takes effect immediately.
    /// </summary>
    /// <param name="contactId">The contact from the token.</param>
    /// <returns>The login, or null if it is no longer live.</returns>
    Task<DealerContactAuthEntity?> GetPortalLoginByIdAsync(Guid contactId);

    /// <summary>
    /// Counts one wrong password and, on reaching the threshold, locks the login until now + duration.
    /// </summary>
    /// <param name="organizationId">The contact's org.</param>
    /// <param name="contactId">The contact.</param>
    /// <param name="threshold">Consecutive failures that trigger a lock.</param>
    /// <param name="lockedUntil">When a newly triggered lock ends.</param>
    Task RecordFailedLoginAsync(Guid organizationId, Guid contactId, int threshold, DateTimeOffset lockedUntil);

    /// <summary>
    /// Clears the failure count and any expired lock after a successful sign-in.
    /// </summary>
    /// <param name="organizationId">The contact's org.</param>
    /// <param name="contactId">The contact.</param>
    Task RecordSuccessfulLoginAsync(Guid organizationId, Guid contactId);
}
