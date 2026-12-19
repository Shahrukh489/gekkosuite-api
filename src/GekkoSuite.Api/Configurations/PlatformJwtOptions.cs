using System.Security.Cryptography;
using System.Text;

namespace GekkoSuite.Api.Configurations;

/// <summary>
/// Signing settings for platform-console tokens. Distinct from the staff and dealer options on key, issuer and
/// audience, so no other kind of token validates on a console endpoint, and a console token validates nowhere else.
/// </summary>
public class PlatformJwtOptions
{
    /// <summary>The HMAC-SHA256 signing key, never the staff or dealer key.</summary>
    public byte[] SigningKey { get; set; } = [];

    /// <summary>The platform token's "iss" claim.</summary>
    public string Issuer { get; set; } = "gekkosuite-api-platform";

    /// <summary>The platform token's "aud" claim.</summary>
    public string Audience { get; set; } = "gekkosuite-platform-console";

    /// <summary>How long a console session lasts, in minutes. Short: this login sees every client.</summary>
    public int AccessTokenLifetimeMinutes { get; set; } = 60;

    /// <summary>
    /// Builds the platform options from the staff secret, the same way DealerJwtOptions does: the key is an HMAC
    /// of a fixed label keyed by the staff secret, unless PLATFORM_JWT_SECRET is set.
    /// </summary>
    /// <param name="staffSecret">The staff JWT secret (already checked to be 32+ bytes).</param>
    /// <param name="platformSecret">An explicit platform secret, or null to derive one.</param>
    /// <returns>The platform token options.</returns>
    public static PlatformJwtOptions Create(string staffSecret, string? platformSecret)
    {
        byte[] key = string.IsNullOrEmpty(platformSecret)
            ? HMACSHA256.HashData(Encoding.UTF8.GetBytes(staffSecret), Encoding.UTF8.GetBytes("gekkosuite-platform-token-signing-key-v1"))
            : Encoding.UTF8.GetBytes(platformSecret);

        if (key.Length < 32)
        {
            throw new InvalidOperationException("PLATFORM_JWT_SECRET must be at least 32 bytes for HS256.");
        }

        return new PlatformJwtOptions { SigningKey = key };
    }
}
