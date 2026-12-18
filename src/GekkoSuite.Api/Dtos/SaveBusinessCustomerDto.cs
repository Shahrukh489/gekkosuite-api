using GekkoSuite.Api.Enums;

namespace GekkoSuite.Api.Dtos;

/// <summary>
/// A business customer's editable fields as the service consumes them: validated and normalized
/// (trimmed, blanks as null, email lower-cased, billing terms parsed).
/// </summary>
public class SaveBusinessCustomerDto
{
    /// <summary>Display / trade name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Registered legal name.</summary>
    public string LegalBusinessName { get; set; } = string.Empty;

    /// <summary>Account email, lower-cased.</summary>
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

    /// <summary>The store whose catalog the dealer orders from, already checked to be in the org.</summary>
    public Guid? HomeStoreId { get; set; }

    /// <summary>The dealer's price tier, already checked to be the org's; null = store prices.</summary>
    public Guid? PriceTierId { get; set; }

    /// <summary>Free-text staff notes.</summary>
    public string? Notes { get; set; }

    /// <summary>Whether the account is active.</summary>
    public bool IsActive { get; set; }
}
