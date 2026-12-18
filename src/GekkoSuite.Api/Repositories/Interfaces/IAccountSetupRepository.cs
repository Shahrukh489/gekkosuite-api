using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

public interface IAccountSetupRepository
{
    /// <summary>
    /// Reads where a staff invite goes: an active, live user in the org.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="userId">The staff user.</param>
    /// <returns>The target, or null if no such live user.</returns>
    Task<AccountSetupTargetEntity?> GetStaffTargetAsync(Guid organizationId, Guid userId);

    /// <summary>
    /// Reads where a dealer invite goes: an active contact with an email and portal access, on an active
    /// BUSINESS customer in the org.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="customerId">The business customer.</param>
    /// <param name="contactId">The contact.</param>
    /// <returns>The target, or null if the contact isn't eligible.</returns>
    Task<AccountSetupTargetEntity?> GetDealerTargetAsync(Guid organizationId, Guid customerId, Guid contactId);

    /// <summary>
    /// Stores a new link (its hash only) and voids every older unused link for the same account, in one
    /// transaction — so only the newest email's link works.
    /// </summary>
    /// <param name="organizationId">The account's org.</param>
    /// <param name="purpose">STAFF_INVITE, DEALER_INVITE, STAFF_RESET or DEALER_RESET.</param>
    /// <param name="userId">The staff user, for the STAFF_ purposes.</param>
    /// <param name="contactId">The dealer contact, for the DEALER_ purposes.</param>
    /// <param name="tokenHash">SHA-256 of the link secret, hex.</param>
    /// <param name="createdByUserId">The staff member sending it; null for a self-service reset.</param>
    /// <param name="now">Issue time (UTC).</param>
    /// <param name="expiresAt">When the link stops working.</param>
    Task CreateTokenAsync(Guid organizationId, string purpose, Guid? userId, Guid? contactId, string tokenHash, Guid? createdByUserId, DateTimeOffset now, DateTimeOffset expiresAt);

    /// <summary>
    /// Stores a self-service reset link like CreateTokenAsync, unless the account already had
    /// <paramref name="maxInLastHour"/> reset links in the past hour. The account row is locked for the
    /// check, so simultaneous requests can't all slip under the cap.
    /// </summary>
    /// <param name="organizationId">The account's org.</param>
    /// <param name="purpose">STAFF_RESET or DEALER_RESET.</param>
    /// <param name="userId">The staff user, or null.</param>
    /// <param name="contactId">The dealer contact, or null.</param>
    /// <param name="tokenHash">SHA-256 of the link secret, hex.</param>
    /// <param name="now">Issue time (UTC).</param>
    /// <param name="expiresAt">When the link stops working.</param>
    /// <param name="maxInLastHour">The cap.</param>
    /// <returns>True if the link was stored; false if the cap was reached.</returns>
    Task<bool> TryCreateResetTokenAsync(Guid organizationId, string purpose, Guid? userId, Guid? contactId, string tokenHash, DateTimeOffset now, DateTimeOffset expiresAt, int maxInLastHour);

    /// <summary>
    /// Finds a live link by hash — unused, unexpired, and its account still eligible. Pre-tenant (the person
    /// isn't signed in), so unscoped; safe because the hash is unique and unguessable.
    /// </summary>
    /// <param name="tokenHash">SHA-256 of the link secret, hex.</param>
    /// <param name="now">The current time (UTC).</param>
    /// <returns>The link, or null.</returns>
    Task<AccountSetupTokenEntity?> GetLiveTokenAsync(string tokenHash, DateTimeOffset now);

    /// <summary>
    /// Uses a link: marks it used (only if still unused and unexpired) and sets the account's password, in
    /// one transaction. A dealer's lockout is cleared too.
    /// </summary>
    /// <param name="organizationId">The account's org.</param>
    /// <param name="tokenId">The link row.</param>
    /// <param name="passwordHash">The new password's hash.</param>
    /// <param name="now">The current time (UTC).</param>
    /// <returns>True if the password was set; false if the link was used, expired or no longer eligible meanwhile.</returns>
    Task<bool> CompleteAsync(Guid organizationId, Guid tokenId, string passwordHash, DateTimeOffset now);
}
