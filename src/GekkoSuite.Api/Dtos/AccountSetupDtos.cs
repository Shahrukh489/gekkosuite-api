namespace GekkoSuite.Api.Dtos;

/// <summary>
/// A set-password link's secret, sent in the body (not the URL path) so it stays out of access logs.
/// </summary>
public class CheckSetupTokenRequest
{
    /// <summary>The secret from the emailed link.</summary>
    public string Token { get; set; } = string.Empty;
}

/// <summary>
/// Uses a set-password link to choose a password.
/// </summary>
public class CompleteAccountSetupRequest
{
    /// <summary>The secret from the emailed link.</summary>
    public string Token { get; set; } = string.Empty;

    /// <summary>The new password.</summary>
    public string Password { get; set; } = string.Empty;
}

/// <summary>
/// A "Forgot password?" request. The answer is the same whether or not the email has an account.
/// </summary>
public class ForgotPasswordRequest
{
    /// <summary>The login email.</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>STAFF (the staff app) or DEALER (the dealer portal).</summary>
    public string AccountType { get; set; } = string.Empty;
}

/// <summary>
/// What a valid set-password link opens, so the page can greet the person before they choose a password.
/// </summary>
public class SetupTokenInfoDto
{
    /// <summary>STAFF or DEALER — which app they'll sign in to.</summary>
    public string AccountType { get; set; } = string.Empty;

    /// <summary>True for a "Forgot password?" link, false for an invite (or a staff-sent link), so the page can word it.</summary>
    public bool IsReset { get; set; }

    /// <summary>The account's email (their login).</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>The account holder's name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The organization that invited them.</summary>
    public string OrganizationName { get; set; } = string.Empty;
}
