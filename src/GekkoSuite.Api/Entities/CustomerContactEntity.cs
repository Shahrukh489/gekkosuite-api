namespace GekkoSuite.Api.Entities;

/// <summary>
/// A customer_contact row as read for staff. Carries whether the contact has portal access, never the
/// password hash itself — repository queries select (password_hash IS NOT NULL) instead.
/// </summary>
public class CustomerContactEntity
{
    /// <summary>The contact's id.</summary>
    public Guid CustomerContactId { get; set; }

    /// <summary>The business customer this contact buys for.</summary>
    public Guid CustomerId { get; set; }

    /// <summary>The contact's name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Job title, e.g. 'Purchasing Manager'.</summary>
    public string? Title { get; set; }

    /// <summary>The contact's email, which is also their portal login.</summary>
    public string? Email { get; set; }

    /// <summary>The contact's phone.</summary>
    public string? Phone { get; set; }

    /// <summary>Whether this is the account's primary contact.</summary>
    public bool IsPrimary { get; set; }

    /// <summary>Whether the contact is active.</summary>
    public bool IsActive { get; set; }

    /// <summary>Whether the contact can log in to the dealer portal.</summary>
    public bool HasPortalAccess { get; set; }

    /// <summary>When the contact was added (stored UTC).</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>When the contact was last changed (stored UTC).</summary>
    public DateTimeOffset UpdatedAt { get; set; }
}
