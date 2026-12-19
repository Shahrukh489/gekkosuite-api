using System.Security.Claims;

using GekkoSuite.Api.Dtos;

namespace GekkoSuite.Api.Services;

/// <summary>
/// Platform-console sign-in (docs/platform-console.md): its own token, separate from staff and dealer auth.
/// </summary>
public interface IPlatformAuthService
{
    /// <summary>
    /// Checks an email + password and signs a console token. Locks the login after repeated wrong passwords.
    /// </summary>
    /// <param name="email">The email as typed.</param>
    /// <param name="password">The password.</param>
    /// <returns>The token, or null for any failure (one answer for every reason).</returns>
    Task<LoginResponse?> LoginAsync(string email, string password);

    /// <summary>
    /// The live check every console request runs: the token's admin still exists, is active, and has the same
    /// password the token was issued against.
    /// </summary>
    /// <param name="principal">The validated token's principal.</param>
    /// <returns>Whether the session is still good.</returns>
    Task<bool> IsLiveAsync(ClaimsPrincipal principal);

    /// <summary>
    /// The signed-in admin.
    /// </summary>
    /// <param name="platformAdminId">From the token.</param>
    /// <returns>The admin, or null.</returns>
    Task<PlatformAdminDto?> GetAdminAsync(Guid platformAdminId);

    /// <summary>
    /// Says who a set-password link is for.
    /// </summary>
    /// <param name="token">The secret from the link.</param>
    /// <returns>Who, or null if the link is invalid, used or expired.</returns>
    Task<PlatformSetupInfoDto?> CheckSetupAsync(string token);

    /// <summary>
    /// Sets the admin's password from a link and spends it.
    /// </summary>
    /// <param name="token">The secret from the link.</param>
    /// <param name="password">The new password.</param>
    /// <returns>Whether it was set (false = invalid, used or expired link).</returns>
    Task<bool> CompleteSetupAsync(string token, string password);
}
