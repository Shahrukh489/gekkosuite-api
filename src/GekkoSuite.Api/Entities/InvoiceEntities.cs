namespace GekkoSuite.Api.Entities;

/// <summary>
/// Who an invoice is from and to (docs/invoices.md): the selling organization and the store the order was
/// placed at, and the dealer business it bills. The order's lines and totals come from DealerOrderEntity.
/// </summary>
public class InvoicePartiesEntity
{
    /// <summary>The selling organization.</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>Its name, printed as the seller.</summary>
    public string OrganizationName { get; set; } = string.Empty;

    /// <summary>The store the order came from: its address and phone are the seller's on the invoice.</summary>
    public string? StoreAddress { get; set; }

    /// <summary>Store city.</summary>
    public string? StoreCity { get; set; }

    /// <summary>Store state.</summary>
    public string? StoreState { get; set; }

    /// <summary>Store postal code.</summary>
    public string? StorePostalCode { get; set; }

    /// <summary>Store phone.</summary>
    public string? StorePhone { get; set; }

    /// <summary>Store email.</summary>
    public string? StoreEmail { get; set; }

    /// <summary>The dealer business's display name.</summary>
    public string CustomerName { get; set; } = string.Empty;

    /// <summary>Its legal name, if staff entered one (preferred on the invoice).</summary>
    public string? LegalBusinessName { get; set; }

    /// <summary>Its phone.</summary>
    public string? CustomerPhone { get; set; }

    /// <summary>Address line 1.</summary>
    public string? AddressLine1 { get; set; }

    /// <summary>Address line 2.</summary>
    public string? AddressLine2 { get; set; }

    /// <summary>City.</summary>
    public string? City { get; set; }

    /// <summary>State.</summary>
    public string? State { get; set; }

    /// <summary>Postal code.</summary>
    public string? PostalCode { get; set; }

    /// <summary>Country.</summary>
    public string? Country { get; set; }

    /// <summary>Billing terms code (DUE_ON_RECEIPT, NET_15, NET_30, NET_60); null if not set.</summary>
    public string? BillingTerms { get; set; }

    /// <summary>The contact who placed the order.</summary>
    public string PlacedByName { get; set; } = string.Empty;

    /// <summary>That contact's email, where the invoice is sent.</summary>
    public string PlacedByEmail { get; set; } = string.Empty;
}
