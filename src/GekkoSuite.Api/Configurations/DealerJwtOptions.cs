using System.Security.Cryptography;
using System.Text;

namespace GekkoSuite.Api.Configurations;

/// <summary>
/// Signing settings for dealer-portal tokens. Deliberately distinct from the staff JwtOptions on all three
/// of key, issuer and audience (docs/dealer-portal.md: "a dealer token can never be replayed against a
/// staff endpoint or vice versa") — so a token of either kind fails signature, issuer and audience checks
/// on the other's endpoints.
/// </summary>
public class DealerJwtOptions
{
    /// <summary>The HMAC-SHA256 signing key, never the staff key.</summary>
    public byte[] SigningKey { get; set; } = [];

    /// <summary>The dealer token's "iss" claim.</summary>
    public string Issuer { get; set; } = "gekkosuite-api-dealer";

    /// <summary>The dealer token's "aud" claim.</summary>
    public string Audience { get; set; } = "gekkosuite-dealer-clients";

    /// <summary>How long a dealer access token stays valid, in minutes.</summary>
    public int AccessTokenLifetimeMinutes { get; set; } = 60;

    /// <summary>
    /// Builds the dealer options from the staff secret. The dealer key is derived (HMAC of a fixed label
    /// keyed by the staff secret), so it needs no extra configuration yet can't be used to forge a staff
    /// token, and the staff key can't forge a dealer one. DEALER_JWT_SECRET, when set, is used instead.
    /// </summary>
    /// <param name="staffSecret">The staff JWT secret (already checked to be 32+ bytes).</param>
    /// <param name="dealerSecret">An explicit dealer secret, or null to derive one.</param>
    /// <returns>The dealer token options.</returns>
    public static DealerJwtOptions Create(string staffSecret, string? dealerSecret)
    {
        byte[] key = string.IsNullOrEmpty(dealerSecret)
            ? HMACSHA256.HashData(Encoding.UTF8.GetBytes(staffSecret), Encoding.UTF8.GetBytes("gekkosuite-dealer-token-signing-key-v1"))
            : Encoding.UTF8.GetBytes(dealerSecret);

        if (key.Length < 32)
        {
            throw new InvalidOperationException("DEALER_JWT_SECRET must be at least 32 bytes for HS256.");
        }

        return new DealerJwtOptions { SigningKey = key };
    }
}
