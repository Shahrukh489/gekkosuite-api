namespace GekkoSuite.Api.Auth;

/// <summary>
/// Names shared by the dealer-portal authentication pipeline (docs/dealer-portal.md, "Dealer
/// authentication"): its own bearer scheme, the one policy every dealer endpoint uses, and its claims.
/// </summary>
public static class DealerAuth
{
    /// <summary>The dealer bearer scheme — validates dealer tokens only, never staff ones.</summary>
    public const string Scheme = "DealerBearer";

    /// <summary>The policy behind [DealerAuthenticated]: a live dealer contact, resolved this request.</summary>
    public const string Policy = "DealerContact";

    /// <summary>The rate-limit policy on the dealer login endpoint.</summary>
    public const string LoginRateLimitPolicy = "dealer-login";

    /// <summary>Token claim: the signed-in customer_contact. The only identity a dealer token carries.</summary>
    public const string ContactIdClaim = "customerContactId";

    /// <summary>
    /// Token claim: a fingerprint of the password hash the token was issued against, so resetting or
    /// re-granting the password ends every older session at once.
    /// </summary>
    public const string CredentialStampClaim = "credentialStamp";

    /// <summary>Added per request after a live lookup — never trusted from the token.</summary>
    public const string OrganizationIdClaim = "organizationId";

    /// <summary>Added per request after a live lookup — never trusted from the token.</summary>
    public const string CustomerIdClaim = "customerId";
}
