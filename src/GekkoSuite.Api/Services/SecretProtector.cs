using System.Security.Cryptography;
using System.Text;

namespace GekkoSuite.Api.Services;

/// <summary>
/// Encrypts secrets GekkoSuite has to keep for a client, such as an EasyPost API key (docs/easypost.md), with
/// AES-256-GCM. The key comes from the SECRETS_ENCRYPTION_KEY env var (32 bytes, base64), not the JWT secret, so
/// rotating login tokens never makes stored secrets unreadable. Each secret is bound to its org (GCM associated
/// data): a ciphertext copied onto another org's row fails to decrypt.
/// </summary>
public class SecretProtector
{
    // Format: [version][12-byte nonce][16-byte tag][ciphertext]
    private const byte Version = 1;
    private const int NonceSize = 12;
    private const int TagSize = 16;

    private readonly byte[]? _key;

    /// <summary>Reads the key; leaves the protector unavailable when it is missing or malformed.</summary>
    /// <param name="base64Key">The key, base64 of 32 bytes, or null.</param>
    /// <param name="logger">Logs why the key was rejected.</param>
    public SecretProtector(string? base64Key, ILogger<SecretProtector> logger)
    {
        if (string.IsNullOrWhiteSpace(base64Key))
        {
            return;
        }

        try
        {
            byte[] key = Convert.FromBase64String(base64Key.Trim());
            if (key.Length == 32)
            {
                _key = key;
            }
            else
            {
                logger.LogWarning("SECRETS_ENCRYPTION_KEY must be 32 bytes (base64); it is {Length}. Secret storage is off.", key.Length);
            }
        }
        catch (FormatException)
        {
            logger.LogWarning("SECRETS_ENCRYPTION_KEY is not valid base64. Secret storage is off.");
        }
    }

    /// <summary>Whether a key is configured, so secrets can be stored and read.</summary>
    /// <returns>True when usable.</returns>
    public bool IsAvailable()
    {
        return _key is not null;
    }

    /// <summary>Encrypts a secret for one org.</summary>
    /// <param name="organizationId">The org it belongs to.</param>
    /// <param name="plaintext">The secret.</param>
    /// <returns>The stored form.</returns>
    public byte[] Protect(Guid organizationId, string plaintext)
    {
        byte[] key = _key ?? throw new InvalidOperationException("SECRETS_ENCRYPTION_KEY is not set.");
        byte[] plain = Encoding.UTF8.GetBytes(plaintext);
        byte[] output = new byte[1 + NonceSize + TagSize + plain.Length];
        output[0] = Version;
        Span<byte> nonce = output.AsSpan(1, NonceSize);
        Span<byte> tag = output.AsSpan(1 + NonceSize, TagSize);
        Span<byte> cipher = output.AsSpan(1 + NonceSize + TagSize);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(nonce, plain, cipher, tag, organizationId.ToByteArray());
        return output;
    }

    /// <summary>Decrypts a secret stored for an org.</summary>
    /// <param name="organizationId">The org it was stored for.</param>
    /// <param name="stored">The stored form.</param>
    /// <returns>The secret.</returns>
    /// <exception cref="CryptographicException">Wrong key, wrong org or tampered data.</exception>
    public string Unprotect(Guid organizationId, byte[] stored)
    {
        byte[] key = _key ?? throw new InvalidOperationException("SECRETS_ENCRYPTION_KEY is not set.");
        if (stored.Length < 1 + NonceSize + TagSize || stored[0] != Version)
        {
            throw new CryptographicException("Unknown secret format.");
        }

        ReadOnlySpan<byte> nonce = stored.AsSpan(1, NonceSize);
        ReadOnlySpan<byte> tag = stored.AsSpan(1 + NonceSize, TagSize);
        ReadOnlySpan<byte> cipher = stored.AsSpan(1 + NonceSize + TagSize);
        byte[] plain = new byte[cipher.Length];
        using var aes = new AesGcm(key, TagSize);
        aes.Decrypt(nonce, cipher, tag, plain, organizationId.ToByteArray());
        return Encoding.UTF8.GetString(plain);
    }
}
