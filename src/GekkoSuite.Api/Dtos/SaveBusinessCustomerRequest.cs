namespace GekkoSuite.Api.Dtos;

/// <summary>
/// Creates a business customer, or replaces all of its editable fields (PUT). Optional text fields left
/// blank are stored as empty (null).
/// </summary>
public class SaveBusinessCustomerRequest
{
    /// <summary>Display / trade name (required).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Registered legal name (required).</summary>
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

    /// <summary>DUE_ON_RECEIPT, NET_15, NET_30 or NET_60; unset means DUE_ON_RECEIPT.</summary>
    public string? BillingTerms { get; set; }

    /// <summary>Trade credit the account may carry; unset = none extended.</summary>
    public decimal? CreditLimit { get; set; }

    /// <summary>Whether a sale must reference the customer's PO number.</summary>
    public bool PurchaseOrderRequired { get; set; }

    /// <summary>The store whose catalog the dealer orders from; must be in the caller's org.</summary>
    public Guid? HomeStoreId { get; set; }

    /// <summary>The dealer's price tier; must be one of the caller's org's tiers. Unset = store prices.</summary>
    public Guid? PriceTierId { get; set; }

    /// <summary>Free-text staff notes.</summary>
    public string? Notes { get; set; }

    /// <summary>Whether the account is active; deactivating it revokes every contact's portal login. Defaults to true.</summary>
    public bool IsActive { get; set; } = true;
}
