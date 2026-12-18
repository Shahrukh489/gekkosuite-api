namespace GekkoSuite.Api.Entities;

/// <summary>
/// A dealer-portal login as the auth pipeline reads it: the contact, its business customer and home store,
/// and its credential and lockout state. Internal to DealerAuthService — carries the password hash, so it
/// is never mapped onto anything returned to a client.
/// </summary>
public class DealerContactAuthEntity
{
    /// <summary>The signed-in contact.</summary>
    public Guid CustomerContactId { get; set; }

    /// <summary>The contact's name.</summary>
    public string ContactName { get; set; } = string.Empty;

    /// <summary>The contact's email (their login).</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>The tenant the dealer belongs to.</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>The tenant's name — the supplier the dealer buys from.</summary>
    public string OrganizationName { get; set; } = string.Empty;

    /// <summary>When the tenant's logo was uploaded; null if it has none.</summary>
    public DateTimeOffset? OrganizationLogoUpdatedAt { get; set; }

    /// <summary>When the tenant's logo for dark backgrounds was uploaded; null if it has none.</summary>
    public DateTimeOffset? OrganizationDarkLogoUpdatedAt { get; set; }

    /// <summary>The business customer the contact buys for.</summary>
    public Guid CustomerId { get; set; }

    /// <summary>The business customer's display name.</summary>
    public string BusinessName { get; set; } = string.Empty;

    /// <summary>The store whose catalog the dealer orders from, if set.</summary>
    public Guid? HomeStoreId { get; set; }

    /// <summary>That store's name.</summary>
    public string? HomeStoreName { get; set; }

    /// <summary>The dealer's price tier; null = it pays the store's own price.</summary>
    public Guid? PriceTierId { get; set; }

    /// <summary>The Argon2id hash of the portal password.</summary>
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>Wrong passwords since the last successful sign-in.</summary>
    public int FailedLoginAttempts { get; set; }

    /// <summary>While in the future, the login is refused even with the right password.</summary>
    public DateTimeOffset? LockedUntil { get; set; }
}
