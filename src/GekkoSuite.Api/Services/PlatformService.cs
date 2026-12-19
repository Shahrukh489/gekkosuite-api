using System.Text.Json;
using System.Text.RegularExpressions;

using Npgsql;

using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Exceptions;
using GekkoSuite.Api.Repositories;

namespace GekkoSuite.Api.Services;

/// <summary>
/// The platform console (docs/platform-console.md). Cross-tenant figures are assembled here from one
/// organization-stamped read per organization, so RLS stays in force for every row the console sees.
/// </summary>
public class PlatformService : IPlatformService
{
    // At most this many organizations are read at once, so a big client list can't drain the connection pool.
    private const int MaxParallelTenantReads = 6;

    private readonly IPlatformRepository _platformRepository;
    private readonly IAccountSetupService _accountSetupService;
    private readonly ILogger<PlatformService> _logger;

    public PlatformService(IPlatformRepository platformRepository, IAccountSetupService accountSetupService, ILogger<PlatformService> logger)
    {
        _platformRepository = platformRepository;
        _accountSetupService = accountSetupService;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<PlatformOverviewDto> GetOverviewAsync(int days)
    {
        var (since, previousSince, firstDay, lastDay) = Period(days);
        List<PlatformOrganizationRefEntity> organizations = (await _platformRepository.GetOrganizationsAsync()).ToList();

        using var gate = new SemaphoreSlim(MaxParallelTenantReads);
        var reads = organizations.Select(async organization =>
        {
            await gate.WaitAsync();
            try
            {
                TenantSummaryDto? summary = await BuildSummaryAsync(organization.OrganizationId, since, previousSince);
                List<TenantSalesDayEntity> trend = (await _platformRepository.GetSalesTrendAsync(organization.OrganizationId, firstDay, lastDay)).ToList();
                return (Summary: summary, Trend: trend);
            }
            finally
            {
                gate.Release();
            }
        });

        var results = await Task.WhenAll(reads);
        List<TenantSummaryDto> tenants = results.Where(result => result.Summary is not null).Select(result => result.Summary!).ToList();

        // Platform-wide trend: the organizations' days added together.
        List<PlatformSalesDayDto> trend = results
            .SelectMany(result => result.Trend)
            .GroupBy(day => day.Day.Date)
            .OrderBy(group => group.Key)
            .Select(group => new PlatformSalesDayDto { Day = group.Key.ToString("yyyy-MM-dd"), PosSales = group.Sum(day => day.PosSales), DealerSales = group.Sum(day => day.DealerSales), Orders = group.Sum(day => day.Orders) })
            .ToList();

        return new PlatformOverviewDto
        {
            Days = days,
            TenantCount = tenants.Count,
            ActiveTenantCount = tenants.Count(tenant => tenant.Summary.OrderCount > 0),
            StoreCount = tenants.Sum(tenant => tenant.Summary.StoreCount),
            UserCount = tenants.Sum(tenant => tenant.Summary.UserCount),
            DealerCount = tenants.Sum(tenant => tenant.Summary.DealerCount),
            OrderCount = tenants.Sum(tenant => tenant.Summary.OrderCount),
            Sales = tenants.Sum(tenant => tenant.Summary.Sales),
            PreviousSales = tenants.Sum(tenant => tenant.Summary.PreviousSales),
            MonthlyRecurringRevenue = tenants.Sum(tenant => tenant.MonthlyBill),
            SalesTrend = trend,
            Tenants = tenants,
        };
    }

    /// <inheritdoc />
    public async Task<TenantDetailDto?> GetTenantAsync(Guid organizationId, int days)
    {
        var (since, previousSince, firstDay, lastDay) = Period(days);

        TenantSummaryDto? summary = await BuildSummaryAsync(organizationId, since, previousSince);
        if (summary is null)
        {
            return null;
        }

        IEnumerable<TenantSalesDayEntity> trend = await _platformRepository.GetSalesTrendAsync(organizationId, firstDay, lastDay);
        IEnumerable<TenantStoreEntity> stores = await _platformRepository.GetStoresAsync(organizationId, since);
        IEnumerable<TenantUserEntity> users = await _platformRepository.GetUsersAsync(organizationId);
        IEnumerable<PlatformAuditEntity> activity = await _platformRepository.GetActivityAsync(organizationId, 50);

        return new TenantDetailDto
        {
            Days = days,
            Tenant = summary,
            SalesTrend = trend.Select(day => new PlatformSalesDayDto { Day = day.Day.ToString("yyyy-MM-dd"), PosSales = day.PosSales, DealerSales = day.DealerSales, Orders = day.Orders }).ToList(),
            Stores = stores.ToList(),
            Users = users.ToList(),
            Activity = activity.ToList(),
        };
    }

    /// <inheritdoc />
    public async Task<List<PlatformOfferingDto>> GetOfferingsAsync()
    {
        return (await _platformRepository.GetActiveOfferingsAsync()).ToList();
    }

    /// <inheritdoc />
    public async Task<OnboardResultDto> OnboardAsync(OnboardOrganizationRequest request, Guid platformAdminId)
    {
        Normalize(request);
        List<Guid> offeringIds = await ValidateAsync(request);

        if (await _platformRepository.IsStaffEmailTakenAsync(request.OwnerEmail))
        {
            throw new ConflictException("That email already has a GekkoSuite login. Each login belongs to one organization, so use a different email for this owner.");
        }

        var organizationId = Guid.NewGuid();
        var ownerUserId = Guid.NewGuid();

        try
        {
            await _platformRepository.CreateOrganizationAsync(request, organizationId, ownerUserId, offeringIds, DateTimeOffset.UtcNow);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            // Lost a race with someone taking the same email, or an offering name clash; nothing was created.
            throw new ConflictException("That email already has a GekkoSuite login.");
        }

        _logger.LogInformation("Platform admin {AdminId} onboarded organization {OrganizationId}.", platformAdminId, organizationId);

        var details = JsonSerializer.Serialize(new { request.OrganizationName, request.OwnerEmail, request.StoreName, Offerings = offeringIds, request.TrialDays });
        await _platformRepository.AddAuditAsync(platformAdminId, "ORGANIZATION_CREATED", organizationId, details);

        // The organization exists either way; a failed email still hands the link back for the admin to pass on,
        // and if no link could be made at all the admin can send one later from the organization's page.
        InviteResultDto invite;
        try
        {
            invite = await _accountSetupService.SendOwnerInviteAsync(organizationId, ownerUserId) ?? new InviteResultDto { SentTo = request.OwnerEmail };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Organization {OrganizationId} was created but the owner's set-password link couldn't be issued.", organizationId);
            invite = new InviteResultDto { SentTo = request.OwnerEmail };
        }

        await _platformRepository.AddAuditAsync(platformAdminId, "OWNER_INVITE_SENT", organizationId, JsonSerializer.Serialize(new { invite.SentTo, invite.EmailSent }));

        return new OnboardResultDto { OrganizationId = organizationId, OwnerInvite = invite };
    }

    /// <inheritdoc />
    public async Task<InviteResultDto?> ResendOwnerInviteAsync(Guid organizationId, Guid platformAdminId)
    {
        if (await _platformRepository.GetOrganizationAsync(organizationId) is null)
        {
            return null;
        }

        var now = DateTimeOffset.UtcNow;
        TenantSummaryEntity? summary = await _platformRepository.GetTenantSummaryAsync(organizationId, now, now);
        if (summary?.OwnerUserId is null)
        {
            return null;
        }

        InviteResultDto? invite = await _accountSetupService.SendOwnerInviteAsync(organizationId, summary.OwnerUserId.Value);
        if (invite is not null)
        {
            await _platformRepository.AddAuditAsync(platformAdminId, "OWNER_INVITE_SENT", organizationId, JsonSerializer.Serialize(new { invite.SentTo, invite.EmailSent }));
        }

        return invite;
    }

    /// <summary>
    /// Reads one organization's figures and subscriptions and works out its monthly bill.
    /// </summary>
    /// <param name="organizationId">The organization.</param>
    /// <param name="since">Start of the period.</param>
    /// <param name="previousSince">Start of the period before.</param>
    /// <returns>The summary, or null if it isn't there.</returns>
    private async Task<TenantSummaryDto?> BuildSummaryAsync(Guid organizationId, DateTimeOffset since, DateTimeOffset previousSince)
    {
        TenantSummaryEntity? summary = await _platformRepository.GetTenantSummaryAsync(organizationId, since, previousSince);
        if (summary is null)
        {
            return null;
        }

        List<TenantSubscriptionEntity> subscriptions = (await _platformRepository.GetSubscriptionsAsync(organizationId)).ToList();

        // docs/plans.md: bill = Σ live offerings' per-store price × store count. Trials and cancelled ones are free.
        decimal monthlyBill = subscriptions.Where(subscription => subscription.Status == "ACTIVE").Sum(subscription => subscription.PricePerStore) * summary.StoreCount;

        return new TenantSummaryDto { Summary = summary, Subscriptions = subscriptions, MonthlyBill = monthlyBill };
    }

    /// <summary>
    /// The period's boundaries: the last <paramref name="days"/> days up to now, and the same length before it.
    /// </summary>
    /// <param name="days">The period's length.</param>
    /// <returns>Start, previous start, and the first and last calendar day (UTC) for the trend.</returns>
    private static (DateTimeOffset Since, DateTimeOffset PreviousSince, DateOnly FirstDay, DateOnly LastDay) Period(int days)
    {
        var lastDay = DateOnly.FromDateTime(DateTime.UtcNow);
        var firstDay = lastDay.AddDays(1 - days);
        var since = new DateTimeOffset(firstDay.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

        return (since, since.AddDays(-days), firstDay, lastDay);
    }

    /// <summary>
    /// Trims the request's text and puts codes in their stored case.
    /// </summary>
    /// <param name="request">The request, changed in place.</param>
    private static void Normalize(OnboardOrganizationRequest request)
    {
        request.OrganizationName = (request.OrganizationName ?? string.Empty).Trim();
        request.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        request.OwnerFirstName = (request.OwnerFirstName ?? string.Empty).Trim();
        request.OwnerLastName = (request.OwnerLastName ?? string.Empty).Trim();
        request.OwnerEmail = (request.OwnerEmail ?? string.Empty).Trim().ToLowerInvariant();
        request.OwnerPhone = string.IsNullOrWhiteSpace(request.OwnerPhone) ? null : request.OwnerPhone.Trim();
        request.StoreName = (request.StoreName ?? string.Empty).Trim();
        request.StoreType = (request.StoreType ?? string.Empty).Trim().ToUpperInvariant();
        request.Country = (request.Country ?? string.Empty).Trim().ToUpperInvariant();
        request.AddOnOfferingIds ??= [];
        request.Currency = (request.Currency ?? string.Empty).Trim().ToUpperInvariant();
    }

    /// <summary>
    /// Checks the request and resolves the offerings to subscribe to.
    /// </summary>
    /// <param name="request">The normalized request.</param>
    /// <returns>The plan's id followed by the add-ons'.</returns>
    private async Task<List<Guid>> ValidateAsync(OnboardOrganizationRequest request)
    {
        RequireLength(request.OrganizationName, 1, 256, "Organization name");
        RequireLength(request.OwnerFirstName, 1, 128, "Owner first name");
        RequireLength(request.OwnerLastName, 1, 128, "Owner last name");
        RequireLength(request.StoreName, 1, 256, "Store name");

        if (request.Description is not null && request.Description.Length > 1024)
        {
            throw new BadRequestException("Description must be at most 1024 characters.");
        }

        if (request.OwnerEmail.Length > 254 || !Regex.IsMatch(request.OwnerEmail, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
        {
            throw new BadRequestException("Enter a valid owner email.");
        }

        if (request.OwnerPhone is not null && request.OwnerPhone.Length > 32)
        {
            throw new BadRequestException("Phone must be at most 32 characters.");
        }

        if (request.StoreType is not ("PHYSICAL" or "ONLINE"))
        {
            throw new BadRequestException("Store type must be PHYSICAL or ONLINE.");
        }

        if (!Regex.IsMatch(request.Country, "^[A-Z]{2}$"))
        {
            throw new BadRequestException("Country must be a 2-letter code, e.g. US.");
        }

        if (!Regex.IsMatch(request.Currency, "^[A-Z]{3}$"))
        {
            throw new BadRequestException("Currency must be a 3-letter code, e.g. USD.");
        }

        if (request.TrialDays is < 0 or > 90)
        {
            throw new BadRequestException("Trial must be between 0 and 90 days.");
        }

        Dictionary<Guid, PlatformOfferingDto> offerings = (await _platformRepository.GetActiveOfferingsAsync()).ToDictionary(offering => offering.OfferingId);

        if (!offerings.TryGetValue(request.PlanOfferingId, out PlatformOfferingDto? plan) || plan.Type != "PLAN")
        {
            throw new BadRequestException("Choose a plan that is still on sale.");
        }

        List<Guid> addOnIds = request.AddOnOfferingIds.Distinct().ToList();
        if (addOnIds.Any(id => !offerings.TryGetValue(id, out PlatformOfferingDto? addOn) || addOn.Type != "ADDON"))
        {
            throw new BadRequestException("One of the add-ons isn't on sale any more.");
        }

        return [plan.OfferingId, .. addOnIds];
    }

    /// <summary>
    /// Throws a 400 unless a required text field's length is within bounds.
    /// </summary>
    /// <param name="value">The trimmed value.</param>
    /// <param name="min">Minimum length.</param>
    /// <param name="max">Maximum length.</param>
    /// <param name="label">The field's name for the message.</param>
    private static void RequireLength(string value, int min, int max, string label)
    {
        if (value.Length < min)
        {
            throw new BadRequestException($"{label} is required.");
        }

        if (value.Length > max)
        {
            throw new BadRequestException($"{label} must be at most {max} characters.");
        }
    }
}
