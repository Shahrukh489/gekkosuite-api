using GekkoSuite.Api.Dtos;

namespace GekkoSuite.Api.Services;

public interface IAccountSetupService
{
    /// <summary>
    /// Emails a staff user a one-time set-password link (new account, or an admin-sent reset). Older
    /// unused links for the user stop working. Returns null if the user isn't an active user in the org.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="userId">The staff user.</param>
    /// <param name="sentByUserId">The staff member sending it.</param>
    /// <returns>The result, or null.</returns>
    Task<InviteResultDto?> SendStaffInviteAsync(Guid organizationId, Guid userId, Guid sentByUserId);

    /// <summary>
    /// Emails a new organization's owner their one-time set-password link, sent from the platform console
    /// (no staff member sends it, so none is recorded). Returns null if the user isn't an active user there.
    /// </summary>
    /// <param name="organizationId">The new organization.</param>
    /// <param name="userId">Its owner.</param>
    /// <returns>The result, or null.</returns>
    Task<InviteResultDto?> SendOwnerInviteAsync(Guid organizationId, Guid userId);

    /// <summary>
    /// Emails a dealer contact a one-time link to set their portal password. The contact must already have
    /// portal access (BusinessCustomerService grants it). Returns null if the contact isn't eligible.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="customerId">The business customer.</param>
    /// <param name="contactId">The contact.</param>
    /// <param name="sentByUserId">The staff member sending it.</param>
    /// <returns>The result, or null.</returns>
    Task<InviteResultDto?> SendDealerInviteAsync(Guid organizationId, Guid customerId, Guid contactId, Guid sentByUserId);

    /// <summary>
    /// "Forgot password?": emails a one-time reset link to every live login with this email (a dealer can
    /// have one per supplier). Does nothing, silently, if there's none or the account had too many reset
    /// links in the last hour — the caller must answer the same either way.
    /// </summary>
    /// <param name="email">The login email as typed.</param>
    /// <param name="isDealer">True for the dealer portal, false for the staff app.</param>
    Task RequestPasswordResetAsync(string email, bool isDealer);

    /// <summary>
    /// Says who a link is for, or null if it's invalid, used or expired.
    /// </summary>
    /// <param name="token">The secret from the link.</param>
    /// <returns>The link's account, or null.</returns>
    Task<SetupTokenInfoDto?> CheckAsync(string token);

    /// <summary>
    /// Uses a link to set the account's password. Throws BadRequestException for a password that doesn't
    /// meet the rules; returns null if the link is invalid, used or expired.
    /// </summary>
    /// <param name="token">The secret from the link.</param>
    /// <param name="password">The new password.</param>
    /// <returns>The account the password was set for, or null.</returns>
    Task<SetupTokenInfoDto?> CompleteAsync(string token, string password);
}
