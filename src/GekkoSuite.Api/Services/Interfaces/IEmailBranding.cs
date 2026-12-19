namespace GekkoSuite.Api.Services;

/// <summary>
/// Finds the logo an organization's emails should show in their header.
/// </summary>
public interface IEmailBranding
{
    /// <summary>
    /// The organization's uploaded logo, ready for EmailLayout; null when it has none, the API's public address isn't
    /// configured (Email:ApiPublicUrl), or the lookup fails. Never throws: a missing logo must never stop an email.
    /// </summary>
    /// <param name="organizationId">The organization the email is from.</param>
    /// <returns>The logo, or null to show the name instead.</returns>
    Task<EmailLayout.Logo?> GetLogoAsync(Guid organizationId);
}
