using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.Tokens;

using GekkoSuite.Api.Auth;
using GekkoSuite.Api.Configurations;
using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Enums;
using GekkoSuite.Api.Repositories;

namespace GekkoSuite.Api.Services;

/// <summary>
/// Dealer-portal authentication (docs/dealer-portal.md, "Dealer authentication"): a fixed, non-RBAC
/// pipeline separate from staff auth. Tokens carry only the contact id and a credential stamp; everything
/// else is resolved live on every request.
/// </summary>
public class DealerAuthService : IDealerAuthService
{
    // Consecutive wrong passwords before the login locks, and for how long.
    private const int LockoutThreshold = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    // Verified against when the email has no live login, so an unknown email costs the same Argon2id work
    // as a wrong password — response time doesn't reveal which emails have portal access.
    private static readonly string TimingDummyHash = PasswordHasher.HashPassword(PasswordHasher.GenerateTemporaryPassword());

    private readonly IDealerAuthRepository _dealerAuthRepository;
    private readonly DealerJwtOptions _dealerJwtOptions;
    private readonly ILogger<DealerAuthService> _logger;

    public DealerAuthService(IDealerAuthRepository dealerAuthRepository, DealerJwtOptions dealerJwtOptions, ILogger<DealerAuthService> logger)
    {
        _dealerAuthRepository = dealerAuthRepository;
        _dealerJwtOptions = dealerJwtOptions;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<DealerLoginResponse?> LoginAsync(string email, string password, Guid? organizationId)
    {
        IEnumerable<DealerContactAuthEntity> logins = await _dealerAuthRepository.GetPortalLoginsByEmailAsync(email.Trim().ToLowerInvariant());
        List<DealerContactAuthEntity> candidates = logins.Where(login => organizationId is null || login.OrganizationId == organizationId).ToList();

        if (candidates.Count == 0)
        {
            PasswordHasher.VerifyPassword(password, TimingDummyHash);
            return null;
        }

        var now = DateTimeOffset.UtcNow;
        var matched = new List<DealerContactAuthEntity>();
        var wrong = new List<DealerContactAuthEntity>();

        foreach (DealerContactAuthEntity login in candidates)
        {
            // A locked login is refused even with the right password, and doesn't extend its own lock.
            if (login.LockedUntil is not null && login.LockedUntil > now)
            {
                PasswordHasher.VerifyPassword(password, TimingDummyHash);
                _logger.LogInformation("Dealer login refused: contact {ContactId} is locked until {LockedUntil}.", login.CustomerContactId, login.LockedUntil);
                continue;
            }

            if (PasswordHasher.VerifyPassword(password, login.PasswordHash))
            {
                matched.Add(login);
            }
            else
            {
                wrong.Add(login);
            }
        }

        if (matched.Count == 0)
        {
            // Counted only when the password matched none of the email's logins: someone using their real
            // password for one supplier mustn't creep towards a lockout at another.
            foreach (DealerContactAuthEntity login in wrong)
            {
                await _dealerAuthRepository.RecordFailedLoginAsync(login.OrganizationId, login.CustomerContactId, LockoutThreshold, now.Add(LockoutDuration));

                if (login.FailedLoginAttempts + 1 >= LockoutThreshold)
                {
                    _logger.LogWarning("Dealer login locked: contact {ContactId} reached {Threshold} wrong passwords.", login.CustomerContactId, LockoutThreshold);
                }
            }

            return null;
        }

        // Organization names are only revealed to someone who already knows a password for each of them.
        if (matched.Count > 1)
        {
            return new DealerLoginResponse
            {
                Organizations = matched.Select(login => new DealerOrganizationChoiceDto { OrganizationId = login.OrganizationId, OrganizationName = login.OrganizationName, OrganizationLogoPath = BrandingPaths.LogoPath(login.OrganizationId, login.OrganizationLogoUpdatedAt), OrganizationDarkLogoPath = BrandingPaths.LogoPath(login.OrganizationId, login.OrganizationDarkLogoUpdatedAt, LogoVariant.DARK), BusinessName = login.BusinessName }).ToList(),
            };
        }

        DealerContactAuthEntity signedIn = matched[0];
        await _dealerAuthRepository.RecordSuccessfulLoginAsync(signedIn.OrganizationId, signedIn.CustomerContactId);

        LoginResponse token = IssueAccessToken(signedIn);
        return new DealerLoginResponse { AccessToken = token.AccessToken, ExpiresIn = token.ExpiresIn };
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Claim>?> ResolveLiveClaimsAsync(ClaimsPrincipal principal)
    {
        if (!Guid.TryParse(principal.FindFirst(DealerAuth.ContactIdClaim)?.Value, out Guid contactId))
        {
            return null;
        }

        DealerContactAuthEntity? login = await _dealerAuthRepository.GetPortalLoginByIdAsync(contactId);
        if (login is null)
        {
            return null;
        }

        // A reset or re-grant changes the hash, so every token issued against the old password stops
        // here — not an hour later when it expires.
        var tokenStamp = principal.FindFirst(DealerAuth.CredentialStampClaim)?.Value ?? string.Empty;
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(tokenStamp), Encoding.ASCII.GetBytes(CredentialStamp(login.PasswordHash))))
        {
            return null;
        }

        return
        [
            new Claim(DealerAuth.OrganizationIdClaim, login.OrganizationId.ToString()),
            new Claim(DealerAuth.CustomerIdClaim, login.CustomerId.ToString()),
        ];
    }

    /// <inheritdoc />
    public async Task<DealerSessionDto?> GetSessionAsync(Guid contactId)
    {
        DealerContactAuthEntity? login = await _dealerAuthRepository.GetPortalLoginByIdAsync(contactId);
        return login is null ? null : DealerSessionDto.FromEntity(login);
    }

    /// <summary>
    /// Signs a dealer token for a live login: contact id plus credential stamp, nothing the request should
    /// trust without re-reading it.
    /// </summary>
    /// <param name="login">The login that just authenticated.</param>
    /// <returns>The token and its lifetime.</returns>
    private LoginResponse IssueAccessToken(DealerContactAuthEntity login)
    {
        var credentials = new SigningCredentials(new SymmetricSecurityKey(_dealerJwtOptions.SigningKey), SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(DealerAuth.ContactIdClaim, login.CustomerContactId.ToString()),
            new Claim(DealerAuth.CredentialStampClaim, CredentialStamp(login.PasswordHash)),
        };

        var expires = DateTime.UtcNow.AddMinutes(_dealerJwtOptions.AccessTokenLifetimeMinutes);
        var token = new JwtSecurityToken(issuer: _dealerJwtOptions.Issuer, audience: _dealerJwtOptions.Audience, claims: claims, expires: expires, signingCredentials: credentials);

        return new LoginResponse
        {
            AccessToken = new JwtSecurityTokenHandler().WriteToken(token),
            ExpiresIn = _dealerJwtOptions.AccessTokenLifetimeMinutes * 60,
        };
    }

    /// <summary>
    /// A short, one-way fingerprint of the stored password hash. Ties a token to the credential it was
    /// issued against without putting the hash (or anything that helps attack it) in the token.
    /// </summary>
    /// <param name="passwordHash">The stored Argon2id hash.</param>
    /// <returns>16 hex characters.</returns>
    private static string CredentialStamp(string passwordHash)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(passwordHash)))[..16];
    }
}
