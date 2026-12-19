using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

using GekkoSuite.Api.Configurations;
using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Exceptions;
using GekkoSuite.Api.Repositories;

namespace GekkoSuite.Api.Services;

/// <summary>
/// Emailed one-time set-password links for staff accounts and dealer-portal logins — the invite-email flow
/// docs/auth.md's Security Review Notes call for, replacing temporary passwords read out by staff.
/// </summary>
public class AccountSetupService : IAccountSetupService
{
    // How long an emailed link works.
    private const int LinkLifetimeHours = 48;

    // A self-service reset link is short-lived: it's asked for by someone who wants it now.
    private const int ResetLinkLifetimeHours = 1;

    // At most this many "Forgot password?" emails per account per hour, so the form can't flood an inbox.
    private const int MaxResetLinksPerHour = 3;

    // Password rules for anyone choosing their own password.
    private const int MinimumPasswordLength = 10;
    private const int MaximumPasswordLength = 128;

    private readonly IAccountSetupRepository _accountSetupRepository;
    private readonly IUserRepository _userRepository;
    private readonly IDealerAuthRepository _dealerAuthRepository;
    private readonly IEmailSender _emailSender;
    private readonly EmailOptions _emailOptions;
    private readonly IEmailBranding _emailBranding;
    private readonly ILogger<AccountSetupService> _logger;

    public AccountSetupService(IAccountSetupRepository accountSetupRepository, IUserRepository userRepository, IDealerAuthRepository dealerAuthRepository, IEmailSender emailSender, EmailOptions emailOptions, IEmailBranding emailBranding, ILogger<AccountSetupService> logger)
    {
        _accountSetupRepository = accountSetupRepository;
        _userRepository = userRepository;
        _dealerAuthRepository = dealerAuthRepository;
        _emailSender = emailSender;
        _emailOptions = emailOptions;
        _emailBranding = emailBranding;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<InviteResultDto?> SendStaffInviteAsync(Guid organizationId, Guid userId, Guid sentByUserId)
    {
        AccountSetupTargetEntity? target = await _accountSetupRepository.GetStaffTargetAsync(organizationId, userId);
        if (target is null)
        {
            return null;
        }

        var (token, expiresAt) = await IssueAsync(organizationId, "STAFF_INVITE", userId, null, sentByUserId);
        var link = BuildLink(_emailOptions.StaffAppUrl, "Email:StaffAppUrl", token);

        AccountEmails.Message email = AccountEmails.StaffInvite(target.Name, target.OrganizationName, link, LinkLifetimeHours, await _emailBranding.GetLogoAsync(organizationId));
        return await DeliverAsync(target, email, link, expiresAt);
    }

    /// <inheritdoc />
    public async Task<InviteResultDto?> SendOwnerInviteAsync(Guid organizationId, Guid userId)
    {
        AccountSetupTargetEntity? target = await _accountSetupRepository.GetStaffTargetAsync(organizationId, userId);
        if (target is null)
        {
            return null;
        }

        var (token, expiresAt) = await IssueAsync(organizationId, "STAFF_INVITE", userId, null, null);
        var link = BuildLink(_emailOptions.StaffAppUrl, "Email:StaffAppUrl", token);

        // Onboarding comes from GekkoSuite itself, so it carries GekkoSuite's branding, never the new organization's.
        AccountEmails.Message email = AccountEmails.OrganizationWelcome(target.Name, target.OrganizationName, link, LinkLifetimeHours);
        return await DeliverAsync(target, email, link, expiresAt, _emailOptions.OnboardingFromAddress);
    }

    /// <inheritdoc />
    public async Task<InviteResultDto?> SendDealerInviteAsync(Guid organizationId, Guid customerId, Guid contactId, Guid sentByUserId)
    {
        AccountSetupTargetEntity? target = await _accountSetupRepository.GetDealerTargetAsync(organizationId, customerId, contactId);
        if (target is null)
        {
            return null;
        }

        var (token, expiresAt) = await IssueAsync(organizationId, "DEALER_INVITE", null, contactId, sentByUserId);
        var link = BuildLink(_emailOptions.DealerPortalUrl, "Email:DealerPortalUrl", token);

        AccountEmails.Message email = AccountEmails.DealerInvite(target.Name, target.OrganizationName, target.BusinessName ?? string.Empty, link, LinkLifetimeHours, await _emailBranding.GetLogoAsync(organizationId));
        return await DeliverAsync(target, email, link, expiresAt);
    }

    /// <inheritdoc />
    public async Task RequestPasswordResetAsync(string email, bool isDealer)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Length > 320)
        {
            return;
        }

        if (isDealer)
        {
            // Same lookup as the dealer sign-in, so a reset reaches exactly the logins that could sign in.
            IEnumerable<DealerContactAuthEntity> logins = await _dealerAuthRepository.GetPortalLoginsByEmailAsync(email.Trim().ToLowerInvariant());
            foreach (DealerContactAuthEntity login in logins)
            {
                await SendDealerResetAsync(login);
            }

            return;
        }

        // Same lookup as the staff sign-in (AuthService.LoginAsync).
        UserEntity? user = await _userRepository.GetUserByEmailAsync(email.Trim());
        if (user is null || !user.IsActive)
        {
            return;
        }

        AccountSetupTargetEntity? target = await _accountSetupRepository.GetStaffTargetAsync(user.OrganizationId, user.UserId);
        if (target is null)
        {
            return;
        }

        var token = await IssueResetAsync(user.OrganizationId, "STAFF_RESET", user.UserId, null);
        if (token is null)
        {
            return;
        }

        var link = BuildLink(_emailOptions.StaffAppUrl, "Email:StaffAppUrl", token);

        AccountEmails.Message message = AccountEmails.StaffPasswordReset(target.Name, target.OrganizationName, link, ResetLinkLifetimeHours, await _emailBranding.GetLogoAsync(user.OrganizationId));
        await SendResetAsync(target, message);
    }

    /// <inheritdoc />
    public async Task<SetupTokenInfoDto?> CheckAsync(string token)
    {
        AccountSetupTokenEntity? entity = await FindLiveTokenAsync(token);
        return entity is null ? null : ToInfo(entity);
    }

    /// <inheritdoc />
    public async Task<SetupTokenInfoDto?> CompleteAsync(string token, string password)
    {
        if (password.Length < MinimumPasswordLength)
        {
            throw new BadRequestException($"Use at least {MinimumPasswordLength} characters.");
        }

        if (password.Length > MaximumPasswordLength)
        {
            throw new BadRequestException($"Use at most {MaximumPasswordLength} characters.");
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            throw new BadRequestException("The password can't be only spaces.");
        }

        AccountSetupTokenEntity? entity = await FindLiveTokenAsync(token);
        if (entity is null)
        {
            return null;
        }

        if (password.Contains(entity.Email, StringComparison.OrdinalIgnoreCase))
        {
            throw new BadRequestException("The password can't contain your email address.");
        }

        var completed = await _accountSetupRepository.CompleteAsync(entity.OrganizationId, entity.AccountSetupTokenId, PasswordHasher.HashPassword(password), DateTimeOffset.UtcNow);
        return completed ? ToInfo(entity) : null;
    }

    /// <summary>
    /// Sends one dealer login its reset link, unless it has had too many this hour.
    /// </summary>
    /// <param name="login">A live portal login with the requested email.</param>
    private async Task SendDealerResetAsync(DealerContactAuthEntity login)
    {
        AccountSetupTargetEntity? target = await _accountSetupRepository.GetDealerTargetAsync(login.OrganizationId, login.CustomerId, login.CustomerContactId);
        if (target is null)
        {
            return;
        }

        var token = await IssueResetAsync(login.OrganizationId, "DEALER_RESET", null, login.CustomerContactId);
        if (token is null)
        {
            return;
        }

        var link = BuildLink(_emailOptions.DealerPortalUrl, "Email:DealerPortalUrl", token);

        AccountEmails.Message message = AccountEmails.DealerPasswordReset(target.Name, target.OrganizationName, target.BusinessName ?? string.Empty, link, ResetLinkLifetimeHours, await _emailBranding.GetLogoAsync(login.OrganizationId));
        await SendResetAsync(target, message);
    }

    /// <summary>
    /// Creates and stores a reset link, unless the account already had the hourly maximum.
    /// </summary>
    /// <param name="organizationId">The account's org.</param>
    /// <param name="purpose">STAFF_RESET or DEALER_RESET.</param>
    /// <param name="userId">The staff user, or null.</param>
    /// <param name="contactId">The dealer contact, or null.</param>
    /// <returns>The link secret, or null if the cap was reached.</returns>
    private async Task<string?> IssueResetAsync(Guid organizationId, string purpose, Guid? userId, Guid? contactId)
    {
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var now = DateTimeOffset.UtcNow;

        var created = await _accountSetupRepository.TryCreateResetTokenAsync(organizationId, purpose, userId, contactId, HashToken(token), now, now.AddHours(ResetLinkLifetimeHours), MaxResetLinksPerHour);
        if (!created)
        {
            _logger.LogWarning("Password reset skipped for org {OrganizationId}: hourly limit of {Max} reset links reached.", organizationId, MaxResetLinksPerHour);
            return null;
        }

        return token;
    }

    /// <summary>
    /// Emails a reset link. Unlike an invite there's no staff member to hand the link to if it fails, so a
    /// failure is only logged (never the link itself).
    /// </summary>
    /// <param name="target">Who it's for.</param>
    /// <param name="message">The rendered email.</param>
    private async Task SendResetAsync(AccountSetupTargetEntity target, AccountEmails.Message message)
    {
        var sent = await _emailSender.SendAsync(target.Email, target.Name, message.Subject, message.Html, message.Text);
        if (!sent)
        {
            _logger.LogError("A password reset email could not be sent.");
        }
    }

    /// <summary>
    /// Creates a link secret, stores only its hash (voiding older links for the same account), and returns
    /// the secret for the email.
    /// </summary>
    /// <param name="organizationId">The account's org.</param>
    /// <param name="purpose">STAFF_INVITE or DEALER_INVITE.</param>
    /// <param name="userId">The staff user, or null.</param>
    /// <param name="contactId">The dealer contact, or null.</param>
    /// <param name="sentByUserId">The staff member sending it; null when sent from the platform console.</param>
    /// <returns>The secret and its expiry.</returns>
    private async Task<(string Token, DateTimeOffset ExpiresAt)> IssueAsync(Guid organizationId, string purpose, Guid? userId, Guid? contactId, Guid? sentByUserId)
    {
        // 256 bits of randomness, URL-safe — unguessable, and short enough for a link.
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var now = DateTimeOffset.UtcNow;
        var expiresAt = now.AddHours(LinkLifetimeHours);

        await _accountSetupRepository.CreateTokenAsync(organizationId, purpose, userId, contactId, HashToken(token), sentByUserId, now, expiresAt);

        return (token, expiresAt);
    }

    /// <summary>
    /// Sends the email; if it can't go out, hands the link back so staff can pass it on themselves.
    /// </summary>
    /// <param name="target">Who it's for.</param>
    /// <param name="email">The rendered email.</param>
    /// <param name="link">The one-time link.</param>
    /// <param name="expiresAt">When the link stops working.</param>
    /// <param name="fromAddress">A From address other than the usual one, or null.</param>
    /// <returns>The result for staff.</returns>
    private async Task<InviteResultDto> DeliverAsync(AccountSetupTargetEntity target, AccountEmails.Message email, string link, DateTimeOffset expiresAt, string? fromAddress = null)
    {
        var sent = await _emailSender.SendAsync(target.Email, target.Name, email.Subject, email.Html, email.Text, null, fromAddress);

        return new InviteResultDto
        {
            EmailSent = sent,
            SentTo = target.Email,
            ExpiresAt = expiresAt,
            SetupLink = sent ? null : link,
        };
    }

    /// <summary>
    /// Looks up a live link by the hash of its secret.
    /// </summary>
    /// <param name="token">The secret from the link.</param>
    /// <returns>The link, or null.</returns>
    private async Task<AccountSetupTokenEntity?> FindLiveTokenAsync(string token)
    {
        // Real secrets are 43 characters; anything wildly off isn't worth a database round-trip.
        if (string.IsNullOrWhiteSpace(token) || token.Length > 100)
        {
            return null;
        }

        return await _accountSetupRepository.GetLiveTokenAsync(HashToken(token.Trim()), DateTimeOffset.UtcNow);
    }

    /// <summary>
    /// Builds the set-password URL on an app's configured base address.
    /// </summary>
    /// <param name="baseUrl">The app's public base URL.</param>
    /// <param name="settingName">The config key, for the error if it's missing.</param>
    /// <param name="token">The link secret.</param>
    /// <returns>The full link.</returns>
    private string BuildLink(string baseUrl, string settingName, string token)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            _logger.LogError("{Setting} is not configured, so set-password links can't be built.", settingName);
            throw new InvalidOperationException($"{settingName} is not configured.");
        }

        return $"{baseUrl.TrimEnd('/')}/set-password?token={Uri.EscapeDataString(token)}";
    }

    /// <summary>
    /// SHA-256 of a link secret, hex — what the database stores and matches on.
    /// </summary>
    /// <param name="token">The link secret.</param>
    /// <returns>The hash.</returns>
    private static string HashToken(string token)
    {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }

    /// <summary>
    /// Maps a link row to what the set-password page may show.
    /// </summary>
    /// <param name="entity">The live link.</param>
    /// <returns>The page info.</returns>
    private static SetupTokenInfoDto ToInfo(AccountSetupTokenEntity entity)
    {
        return new SetupTokenInfoDto
        {
            AccountType = entity.Purpose.StartsWith("DEALER_", StringComparison.Ordinal) ? "DEALER" : "STAFF",
            IsReset = entity.Purpose.EndsWith("_RESET", StringComparison.Ordinal),
            Email = entity.Email,
            Name = entity.Name,
            OrganizationName = entity.OrganizationName,
        };
    }
}
