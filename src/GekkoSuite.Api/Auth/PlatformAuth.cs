namespace GekkoSuite.Api.Auth;

/// <summary>
/// Names shared by the platform-console authentication pipeline (docs/platform-console.md): GekkoSuite's own
/// operators, who are not user_accounts and belong to no organization. Its own bearer scheme, the one policy
/// every console endpoint uses, and its claims.
/// </summary>
public static class PlatformAuth
{
    /// <summary>The platform bearer scheme — validates platform tokens only, never staff or dealer ones.</summary>
    public const string Scheme = "PlatformBearer";

    /// <summary>The policy behind [PlatformAuthenticated]: a live platform admin, resolved this request.</summary>
    public const string Policy = "PlatformAdmin";

    /// <summary>The rate-limit policy on the console's sign-in and set-password endpoints.</summary>
    public const string LoginRateLimitPolicy = "platform-login";

    /// <summary>Token claim: the signed-in platform_admin. The only identity a platform token carries.</summary>
    public const string AdminIdClaim = "platformAdminId";

    /// <summary>
    /// Token claim: a fingerprint of the password hash the token was issued against, so a new password ends
    /// every older session at once.
    /// </summary>
    public const string CredentialStampClaim = "credentialStamp";

    /// <summary>Added per request after the live lookup — never trusted from the token.</summary>
    public const string LiveClaim = "platformAdminLive";
}
