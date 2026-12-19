using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.Tokens;

using GekkoSuite.Api.Auth;
using GekkoSuite.Api.Configurations;
using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Exceptions;
using GekkoSuite.Api.Repositories;

namespace GekkoSuite.Api.Services;

/// <summary>
/// Platform-console authentication (docs/platform-console.md). Tokens carry only the admin id and a credential
/// stamp; whether the admin may still act is decided live on every request.
/// </summary>
public class PlatformAuthService : IPlatformAuthService
{
    // Stricter than staff and dealer logins: this one sees every client.
    private const int LockoutThreshold = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(30);
    private const int MinimumPasswordLength = 12;
    private const int MaximumPasswordLength = 128;

    // Verified against when the email is unknown, so response time doesn't reveal which emails are admins.
    private static readonly string TimingDummyHash = PasswordHasher.HashPassword(PasswordHasher.GenerateTemporaryPassword());

    private readonly IPlatformRepository _platformRepository;
    private readonly PlatformJwtOptions _platformJwtOptions;
    private readonly ILogger<PlatformAuthService> _logger;

    public PlatformAuthService(IPlatformRepository platformRepository, PlatformJwtOptions platformJwtOptions, ILogger<PlatformAuthService> logger)
    {
        _platformRepository = platformRepository;
        _platformJwtOptions = platformJwtOptions;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<LoginResponse?> LoginAsync(string email, string password)
    {
        PlatformAdminEntity? admin = await _platformRepository.GetAdminByEmailAsync(email.Trim().ToLowerInvariant());

        if (admin is null || !admin.IsActive)
        {
            PasswordHasher.VerifyPassword(password, TimingDummyHash);
            return null;
        }

        var now = DateTimeOffset.UtcNow;
        if (admin.LockedUntil is not null && admin.LockedUntil > now)
        {
            PasswordHasher.VerifyPassword(password, TimingDummyHash);
            _logger.LogWarning("Platform sign-in refused: admin {AdminId} is locked until {LockedUntil}.", admin.PlatformAdminId, admin.LockedUntil);
            return null;
        }

        if (!PasswordHasher.VerifyPassword(password, admin.PasswordHash))
        {
            await _platformRepository.RecordFailedLoginAsync(admin.PlatformAdminId, LockoutThreshold, now.Add(LockoutDuration));
            _logger.LogWarning("Platform sign-in: wrong password for admin {AdminId}.", admin.PlatformAdminId);
            return null;
        }

        await _platformRepository.RecordSuccessfulLoginAsync(admin.PlatformAdminId);
        _logger.LogInformation("Platform sign-in: admin {AdminId} signed in.", admin.PlatformAdminId);

        return IssueAccessToken(admin);
    }

    /// <inheritdoc />
    public async Task<bool> IsLiveAsync(ClaimsPrincipal principal)
    {
        if (!Guid.TryParse(principal.FindFirst(PlatformAuth.AdminIdClaim)?.Value, out Guid adminId))
        {
            return false;
        }

        PlatformAdminEntity? admin = await _platformRepository.GetAdminByIdAsync(adminId);
        if (admin is null || !admin.IsActive)
        {
            return false;
        }

        // A new password changes the hash, so every token issued against the old one stops here.
        var tokenStamp = principal.FindFirst(PlatformAuth.CredentialStampClaim)?.Value ?? string.Empty;
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(tokenStamp), Encoding.ASCII.GetBytes(CredentialStamp(admin.PasswordHash)));
    }

    /// <inheritdoc />
    public async Task<PlatformAdminDto?> GetAdminAsync(Guid platformAdminId)
    {
        PlatformAdminEntity? admin = await _platformRepository.GetAdminByIdAsync(platformAdminId);
        if (admin is null || !admin.IsActive)
        {
            return null;
        }

        return new PlatformAdminDto { PlatformAdminId = admin.PlatformAdminId, Email = admin.Email, Name = admin.Name };
    }

    /// <inheritdoc />
    public async Task<PlatformSetupInfoDto?> CheckSetupAsync(string token)
    {
        PlatformAdminEntity? admin = await FindBySetupTokenAsync(token);
        if (admin is null)
        {
            return null;
        }

        return new PlatformSetupInfoDto { Email = admin.Email, Name = admin.Name };
    }

    /// <inheritdoc />
    public async Task<bool> CompleteSetupAsync(string token, string password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < MinimumPasswordLength)
        {
            throw new BadRequestException($"Use at least {MinimumPasswordLength} characters.");
        }

        if (password.Length > MaximumPasswordLength)
        {
            throw new BadRequestException($"Use at most {MaximumPasswordLength} characters.");
        }

        PlatformAdminEntity? admin = await FindBySetupTokenAsync(token);
        if (admin is null)
        {
            return false;
        }

        if (password.Contains(admin.Email, StringComparison.OrdinalIgnoreCase))
        {
            throw new BadRequestException("The password can't contain your email address.");
        }

        var completed = await _platformRepository.CompleteSetupAsync(admin.PlatformAdminId, HashToken(token.Trim()), PasswordHasher.HashPassword(password), DateTimeOffset.UtcNow);
        if (completed)
        {
            _logger.LogInformation("Platform admin {AdminId} set a password from a setup link.", admin.PlatformAdminId);
        }

        return completed;
    }

    /// <summary>
    /// Looks up the admin a live link belongs to.
    /// </summary>
    /// <param name="token">The secret from the link.</param>
    /// <returns>The admin, or null.</returns>
    private async Task<PlatformAdminEntity?> FindBySetupTokenAsync(string token)
    {
        // Real secrets are 43 characters; anything wildly off isn't worth a database round-trip.
        if (string.IsNullOrWhiteSpace(token) || token.Length > 100)
        {
            return null;
        }

        return await _platformRepository.GetAdminBySetupTokenAsync(HashToken(token.Trim()), DateTimeOffset.UtcNow);
    }

    /// <summary>
    /// Signs a console token: admin id plus credential stamp, nothing a request should trust without re-reading.
    /// </summary>
    /// <param name="admin">The admin who just signed in.</param>
    /// <returns>The token and its lifetime.</returns>
    private LoginResponse IssueAccessToken(PlatformAdminEntity admin)
    {
        var credentials = new SigningCredentials(new SymmetricSecurityKey(_platformJwtOptions.SigningKey), SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(PlatformAuth.AdminIdClaim, admin.PlatformAdminId.ToString()),
            new Claim(PlatformAuth.CredentialStampClaim, CredentialStamp(admin.PasswordHash)),
        };

        var expires = DateTime.UtcNow.AddMinutes(_platformJwtOptions.AccessTokenLifetimeMinutes);
        var token = new JwtSecurityToken(issuer: _platformJwtOptions.Issuer, audience: _platformJwtOptions.Audience, claims: claims, expires: expires, signingCredentials: credentials);

        return new LoginResponse
        {
            AccessToken = new JwtSecurityTokenHandler().WriteToken(token),
            ExpiresIn = _platformJwtOptions.AccessTokenLifetimeMinutes * 60,
        };
    }

    /// <summary>
    /// A short, one-way fingerprint of the stored password hash.
    /// </summary>
    /// <param name="passwordHash">The stored hash.</param>
    /// <returns>16 hex characters.</returns>
    private static string CredentialStamp(string passwordHash)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(passwordHash)))[..16];
    }

    /// <summary>
    /// SHA-256 of a link secret, lowercase hex — what platform_admin.setup_token_hash stores.
    /// </summary>
    /// <param name="token">The link secret.</param>
    /// <returns>The hash.</returns>
    private static string HashToken(string token)
    {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }
}
