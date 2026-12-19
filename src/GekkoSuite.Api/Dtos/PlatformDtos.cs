using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Dtos;

/// <summary>POST /platform/auth/login.</summary>
public class PlatformLoginRequest
{
    /// <summary>The admin's email.</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>The plaintext password.</summary>
    public string Password { get; set; } = string.Empty;
}

/// <summary>POST /platform/auth/set-password.</summary>
public class PlatformSetPasswordRequest
{
    /// <summary>The secret from the set-password link.</summary>
    public string Token { get; set; } = string.Empty;

    /// <summary>The new password.</summary>
    public string Password { get; set; } = string.Empty;
}

/// <summary>Who a live set-password link is for.</summary>
public class PlatformSetupInfoDto
{
    /// <summary>The admin's email.</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>The admin's name.</summary>
    public string Name { get; set; } = string.Empty;
}

/// <summary>The signed-in platform admin.</summary>
public class PlatformAdminDto
{
    /// <summary>The admin's id.</summary>
    public Guid PlatformAdminId { get; set; }

    /// <summary>Login email.</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>Display name.</summary>
    public string Name { get; set; } = string.Empty;
}

/// <summary>An offering the console can put a new organization on.</summary>
public class PlatformOfferingDto
{
    /// <summary>The offering's id.</summary>
    public Guid OfferingId { get; set; }

    /// <summary>PLAN | ADDON.</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>Its name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>What it includes.</summary>
    public string? Description { get; set; }

    /// <summary>Monthly price per store.</summary>
    public decimal PricePerStore { get; set; }
}

/// <summary>One organization in the console: its figures, plan and monthly bill.</summary>
public class TenantSummaryDto
{
    /// <summary>The figures read from the organization.</summary>
    public TenantSummaryEntity Summary { get; set; } = new();

    /// <summary>Its live subscriptions.</summary>
    public List<TenantSubscriptionEntity> Subscriptions { get; set; } = [];

    /// <summary>What it pays per month now: Σ ACTIVE offerings' per-store price × stores (trials are free).</summary>
    public decimal MonthlyBill { get; set; }
}

/// <summary>Sales on one day, platform-wide or for one organization.</summary>
public class PlatformSalesDayDto
{
    /// <summary>The day, yyyy-MM-dd (UTC).</summary>
    public string Day { get; set; } = string.Empty;

    /// <summary>In-store (POS) sales.</summary>
    public decimal PosSales { get; set; }

    /// <summary>Dealer-portal sales.</summary>
    public decimal DealerSales { get; set; }

    /// <summary>Orders that day.</summary>
    public int Orders { get; set; }
}

/// <summary>GET /platform/overview: every organization and the platform-wide totals for the period.</summary>
public class PlatformOverviewDto
{
    /// <summary>The period's length in days.</summary>
    public int Days { get; set; }

    /// <summary>Organizations on the platform.</summary>
    public int TenantCount { get; set; }

    /// <summary>Organizations with at least one order in the period.</summary>
    public int ActiveTenantCount { get; set; }

    /// <summary>Stores across all organizations.</summary>
    public int StoreCount { get; set; }

    /// <summary>Staff logins across all organizations.</summary>
    public int UserCount { get; set; }

    /// <summary>Dealer accounts across all organizations.</summary>
    public int DealerCount { get; set; }

    /// <summary>Orders in the period.</summary>
    public int OrderCount { get; set; }

    /// <summary>Sales processed in the period, all organizations.</summary>
    public decimal Sales { get; set; }

    /// <summary>The same for the period before.</summary>
    public decimal PreviousSales { get; set; }

    /// <summary>Σ every organization's MonthlyBill.</summary>
    public decimal MonthlyRecurringRevenue { get; set; }

    /// <summary>Daily sales, all organizations together.</summary>
    public List<PlatformSalesDayDto> SalesTrend { get; set; } = [];

    /// <summary>Every organization, newest first.</summary>
    public List<TenantSummaryDto> Tenants { get; set; } = [];
}

/// <summary>GET /platform/organizations/{id}: one organization in depth.</summary>
public class TenantDetailDto
{
    /// <summary>The period's length in days.</summary>
    public int Days { get; set; }

    /// <summary>Its figures, plan and bill.</summary>
    public TenantSummaryDto Tenant { get; set; } = new();

    /// <summary>Daily sales in the period.</summary>
    public List<PlatformSalesDayDto> SalesTrend { get; set; } = [];

    /// <summary>Its stores with their figures.</summary>
    public List<TenantStoreEntity> Stores { get; set; } = [];

    /// <summary>Its staff logins.</summary>
    public List<TenantUserEntity> Users { get; set; } = [];

    /// <summary>What platform admins have done to it, newest first.</summary>
    public List<PlatformAuditEntity> Activity { get; set; } = [];
}

/// <summary>POST /platform/organizations: onboard a new client.</summary>
public class OnboardOrganizationRequest
{
    /// <summary>The business's name.</summary>
    public string OrganizationName { get; set; } = string.Empty;

    /// <summary>An optional note about it.</summary>
    public string? Description { get; set; }

    /// <summary>The owner's first name.</summary>
    public string OwnerFirstName { get; set; } = string.Empty;

    /// <summary>The owner's last name.</summary>
    public string OwnerLastName { get; set; } = string.Empty;

    /// <summary>The owner's email: their login, and where the set-password link goes.</summary>
    public string OwnerEmail { get; set; } = string.Empty;

    /// <summary>The owner's phone, optional.</summary>
    public string? OwnerPhone { get; set; }

    /// <summary>The first store's name.</summary>
    public string StoreName { get; set; } = string.Empty;

    /// <summary>PHYSICAL or ONLINE.</summary>
    public string StoreType { get; set; } = "PHYSICAL";

    /// <summary>ISO 3166-1 alpha-2, e.g. US.</summary>
    public string Country { get; set; } = "US";

    /// <summary>ISO 4217, e.g. USD.</summary>
    public string Currency { get; set; } = "USD";

    /// <summary>The base plan (an offering of type PLAN).</summary>
    public Guid PlanOfferingId { get; set; }

    /// <summary>Add-ons on top (offerings of type ADDON).</summary>
    public List<Guid> AddOnOfferingIds { get; set; } = [];

    /// <summary>Free-trial days, 0 = billed from today.</summary>
    public int TrialDays { get; set; }
}

/// <summary>The outcome of onboarding.</summary>
public class OnboardResultDto
{
    /// <summary>The new organization.</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>How the owner's set-password link went out (the link itself only if the email failed).</summary>
    public InviteResultDto OwnerInvite { get; set; } = new();
}
