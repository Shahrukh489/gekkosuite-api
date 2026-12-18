using GekkoSuite.Api.Enums;

namespace GekkoSuite.Api.Entities;

/// <summary>
/// A BUSINESS customer row joined with its customer_business_detail, its home store's name, and
/// counts of its live contacts.
/// </summary>
public class BusinessCustomerEntity
{
    /// <summary>The customer's id.</summary>
    public Guid CustomerId { get; set; }

    /// <summary>The owning org.</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>Display / trade name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Registered legal name.</summary>
    public string LegalBusinessName { get; set; } = string.Empty;

    /// <summary>Account email, usually a shared inbox.</summary>
    public string? Email { get; set; }

    /// <summary>Account phone.</summary>
    public string? Phone { get; set; }

    /// <summary>Billing address, line 1.</summary>
    public string? AddressLine1 { get; set; }

    /// <summary>Billing address, line 2.</summary>
    public string? AddressLine2 { get; set; }

    /// <summary>Billing address city.</summary>
    public string? City { get; set; }

    /// <summary>Billing address state.</summary>
    public string? State { get; set; }

    /// <summary>Billing address postal code.</summary>
    public string? PostalCode { get; set; }

    /// <summary>Billing address country.</summary>
    public string? Country { get; set; }

    /// <summary>EIN or equivalent.</summary>
    public string? TaxId { get; set; }

    /// <summary>How the account is invoiced.</summary>
    public BillingTerms BillingTerms { get; set; }

    /// <summary>Trade credit the account may carry; null = none extended.</summary>
    public decimal? CreditLimit { get; set; }

    /// <summary>Whether a sale must reference the customer's PO number.</summary>
    public bool PurchaseOrderRequired { get; set; }

    /// <summary>The store whose catalog the dealer orders from, if any.</summary>
    public Guid? HomeStoreId { get; set; }

    /// <summary>That store's name, joined for display.</summary>
    public string? HomeStoreName { get; set; }

    /// <summary>The dealer's price tier; null = it pays store prices.</summary>
    public Guid? PriceTierId { get; set; }

    /// <summary>That tier's name.</summary>
    public string? PriceTierName { get; set; }

    /// <summary>Free-text staff notes.</summary>
    public string? Notes { get; set; }

    /// <summary>Whether the account is active.</summary>
    public bool IsActive { get; set; }

    /// <summary>Live contacts on the account.</summary>
    public int ContactCount { get; set; }

    /// <summary>Live contacts holding a portal login.</summary>
    public int PortalContactCount { get; set; }

    /// <summary>When the account was created (stored UTC).</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>When the account was last changed (stored UTC).</summary>
    public DateTimeOffset UpdatedAt { get; set; }
}
