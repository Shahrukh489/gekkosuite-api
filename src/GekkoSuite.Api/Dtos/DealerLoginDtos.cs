namespace GekkoSuite.Api.Dtos;

/// <summary>POST /dealer/auth/login.</summary>
public class DealerLoginRequest
{
    /// <summary>The contact's login email.</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>The plaintext password.</summary>
    public string Password { get; set; } = string.Empty;

    /// <summary>
    /// Which organization to sign in to. Only needed when the same email and password match portal logins at
    /// more than one organization; the first response then lists them to choose from.
    /// </summary>
    public Guid? OrganizationId { get; set; }
}

/// <summary>
/// The result of a dealer sign-in that succeeded: either a token, or — when the password matched logins at
/// several organizations and none was named — the organizations to choose from (send one back as
/// OrganizationId).
/// </summary>
public class DealerLoginResponse
{
    /// <summary>The dealer token; null when a choice is needed.</summary>
    public string? AccessToken { get; set; }

    /// <summary>Seconds until the token expires; 0 when a choice is needed.</summary>
    public int ExpiresIn { get; set; }

    /// <summary>Set only when a choice is needed: the organizations whose login the password matched.</summary>
    public List<DealerOrganizationChoiceDto>? Organizations { get; set; }
}

/// <summary>One organization a dealer can sign in to.</summary>
public class DealerOrganizationChoiceDto
{
    /// <summary>The organization to send back as DealerLoginRequest.OrganizationId.</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>The supplier's name.</summary>
    public string OrganizationName { get; set; } = string.Empty;

    /// <summary>The supplier's logo, relative to the API's base URL; null if it has none.</summary>
    public string? OrganizationLogoPath { get; set; }

    /// <summary>The supplier's logo for dark backgrounds (the portal's dark mode); null if it has none.</summary>
    public string? OrganizationDarkLogoPath { get; set; }

    /// <summary>The dealer business the login belongs to there.</summary>
    public string BusinessName { get; set; } = string.Empty;
}
