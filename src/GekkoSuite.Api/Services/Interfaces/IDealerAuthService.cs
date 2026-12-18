using System.Security.Claims;

using GekkoSuite.Api.Dtos;

namespace GekkoSuite.Api.Services;

public interface IDealerAuthService
{
    /// <summary>
    /// Exchanges a dealer contact's email + password for a dealer access token. One email can be a portal
    /// login at several organizations (1_0_16.sql); the password is checked against each. If it matches
    /// exactly one, that login gets a token; if it matches several and no organizationId narrows them, the
    /// response lists those organizations instead. Returns null for any failure — unknown email, wrong
    /// password, locked login, inactive contact or dealer — so a caller can't tell which. Counts wrong
    /// passwords and locks logins after repeated failures.
    /// </summary>
    /// <param name="email">The login email.</param>
    /// <param name="password">The plaintext password.</param>
    /// <param name="organizationId">The organization to sign in to, when the dealer has chosen one.</param>
    /// <returns>A token or a list of organizations to choose from; null on failure.</returns>
    Task<DealerLoginResponse?> LoginAsync(string email, string password, Guid? organizationId);

    /// <summary>
    /// Validates a dealer token's principal against live data and, if it still holds, returns the claims
    /// the request may use (contact, customer, organization). Null means the session is over: access
    /// revoked, password reset since the token was issued, or contact/dealer deactivated or deleted.
    /// </summary>
    /// <param name="principal">The principal from a signature-valid dealer token.</param>
    /// <returns>The live claims to add, or null to reject the request.</returns>
    Task<IReadOnlyList<Claim>?> ResolveLiveClaimsAsync(ClaimsPrincipal principal);

    /// <summary>
    /// Returns the signed-in dealer's session, or null if the login is no longer live.
    /// </summary>
    /// <param name="contactId">The contact resolved for this request.</param>
    /// <returns>The session, or null.</returns>
    Task<DealerSessionDto?> GetSessionAsync(Guid contactId);
}
