namespace GekkoSuite.Api.Entities;

/// <summary>A platform_admin row, as sign-in and the live token check read it.</summary>
public class PlatformAdminEntity
{
    /// <summary>The admin's id.</summary>
    public Guid PlatformAdminId { get; set; }

    /// <summary>Login email, lowercased.</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>Display name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The Argon2id hash, or '!' before a password was set. Never leaves the service.</summary>
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>False = the console login is switched off.</summary>
    public bool IsActive { get; set; }

    /// <summary>Wrong passwords in a row.</summary>
    public int FailedLoginAttempts { get; set; }

    /// <summary>Sign-in refused until this time, when set.</summary>
    public DateTimeOffset? LockedUntil { get; set; }

    /// <summary>When the admin last signed in.</summary>
    public DateTimeOffset? LastLoginAt { get; set; }
}

/// <summary>An organization as the console lists it before reading its figures.</summary>
public class PlatformOrganizationRefEntity
{
    /// <summary>The organization's id.</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>Its name.</summary>
    public string Name { get; set; } = string.Empty;
}

/// <summary>One organization's headline figures, read with that organization stamped for RLS.</summary>
public class TenantSummaryEntity
{
    /// <summary>The organization's id.</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>Its name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Its note, if any.</summary>
    public string? Description { get; set; }

    /// <summary>ACTIVE | PAST_DUE | UNPAID | CANCELED.</summary>
    public string BillingStatus { get; set; } = string.Empty;

    /// <summary>When it was onboarded.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Live stores.</summary>
    public int StoreCount { get; set; }

    /// <summary>Active staff logins.</summary>
    public int UserCount { get; set; }

    /// <summary>Staff who signed in during the period.</summary>
    public int ActiveUserCount { get; set; }

    /// <summary>Most recent staff sign-in.</summary>
    public DateTimeOffset? LastStaffLoginAt { get; set; }

    /// <summary>Live dealer (business) accounts.</summary>
    public int DealerCount { get; set; }

    /// <summary>Most recent dealer-portal sign-in.</summary>
    public DateTimeOffset? LastDealerLoginAt { get; set; }

    /// <summary>Live products across its stores.</summary>
    public int ProductCount { get; set; }

    /// <summary>Non-voided orders in the period.</summary>
    public int OrderCount { get; set; }

    /// <summary>Of which placed through the dealer portal.</summary>
    public int DealerOrderCount { get; set; }

    /// <summary>Sales (order totals, voids excluded) in the period.</summary>
    public decimal Sales { get; set; }

    /// <summary>Sales in the period of the same length just before it, for the trend.</summary>
    public decimal PreviousSales { get; set; }

    /// <summary>Sales since it was onboarded.</summary>
    public decimal LifetimeSales { get; set; }

    /// <summary>When its latest order was placed.</summary>
    public DateTimeOffset? LastOrderAt { get; set; }

    /// <summary>A Stripe account is connected and can take charges.</summary>
    public bool StripeConnected { get; set; }

    /// <summary>An EasyPost key is connected.</summary>
    public bool EasyPostConnected { get; set; }

    /// <summary>The owner's user id.</summary>
    public Guid? OwnerUserId { get; set; }

    /// <summary>The owner's name.</summary>
    public string? OwnerName { get; set; }

    /// <summary>The owner's email.</summary>
    public string? OwnerEmail { get; set; }

    /// <summary>Whether the owner has chosen a password yet (false = invite not used).</summary>
    public bool OwnerHasPassword { get; set; }
}

/// <summary>A live subscription with its offering.</summary>
public class TenantSubscriptionEntity
{
    /// <summary>The offering.</summary>
    public Guid OfferingId { get; set; }

    /// <summary>Its name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>PLAN | ADDON.</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>TRIALING | ACTIVE | CANCELED.</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>When the trial ends.</summary>
    public DateTimeOffset? TrialEndsAt { get; set; }

    /// <summary>End of the paid period.</summary>
    public DateTimeOffset? CurrentPeriodEnd { get; set; }

    /// <summary>Monthly price per store.</summary>
    public decimal PricePerStore { get; set; }
}

/// <summary>Sales on one day, split by channel.</summary>
public class TenantSalesDayEntity
{
    /// <summary>The day (UTC).</summary>
    public DateTime Day { get; set; }

    /// <summary>In-store (POS) sales.</summary>
    public decimal PosSales { get; set; }

    /// <summary>Dealer-portal sales.</summary>
    public decimal DealerSales { get; set; }

    /// <summary>Orders that day.</summary>
    public int Orders { get; set; }
}

/// <summary>One store with its figures for the period.</summary>
public class TenantStoreEntity
{
    /// <summary>The store's id.</summary>
    public Guid StoreId { get; set; }

    /// <summary>Its name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>PHYSICAL | ONLINE.</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>City, if set.</summary>
    public string? City { get; set; }

    /// <summary>Country code, if set.</summary>
    public string? Country { get; set; }

    /// <summary>Currency code, if set.</summary>
    public string? Currency { get; set; }

    /// <summary>Live products in it.</summary>
    public int ProductCount { get; set; }

    /// <summary>Orders in the period.</summary>
    public int OrderCount { get; set; }

    /// <summary>Sales in the period.</summary>
    public decimal Sales { get; set; }
}

/// <summary>One staff login of the organization.</summary>
public class TenantUserEntity
{
    /// <summary>The user's id.</summary>
    public Guid UserId { get; set; }

    /// <summary>Full name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Login email.</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>The organization's owner.</summary>
    public bool IsOwner { get; set; }

    /// <summary>The login is switched on.</summary>
    public bool IsActive { get; set; }

    /// <summary>Has chosen a password (false = invite not used yet).</summary>
    public bool HasPassword { get; set; }

    /// <summary>Its roles, comma-separated.</summary>
    public string? Roles { get; set; }

    /// <summary>Last sign-in.</summary>
    public DateTimeOffset? LastLoginAt { get; set; }

    /// <summary>When it was created.</summary>
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>A platform_audit_log row with the admin's name.</summary>
public class PlatformAuditEntity
{
    /// <summary>When it happened.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Who did it.</summary>
    public string AdminName { get; set; } = string.Empty;

    /// <summary>What was done.</summary>
    public string Action { get; set; } = string.Empty;

    /// <summary>The organization acted on.</summary>
    public Guid? OrganizationId { get; set; }

    /// <summary>Details, as JSON text.</summary>
    public string? Details { get; set; }
}
