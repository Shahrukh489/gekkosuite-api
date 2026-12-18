using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Enums;

namespace GekkoSuite.Api.Dtos;

/// <summary>
/// A business (dealer) customer as staff see it. Contacts are filled in on the single-account read and
/// left empty in the list.
/// </summary>
public class BusinessCustomerDto
{
    /// <summary>The customer's id.</summary>
    public Guid CustomerId { get; set; }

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

    /// <summary>That store's name.</summary>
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

    /// <summary>When the account was created.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>The account's live contacts, primary first; empty in list responses.</summary>
    public List<CustomerContactDto> Contacts { get; set; } = [];

    /// <summary>Map from BusinessCustomerEntity (and optionally its contacts) to BusinessCustomerDto.</summary>
    /// <param name="entity">The customer row.</param>
    /// <param name="contacts">Its contacts, or null to leave the list empty.</param>
    /// <returns>The staff-facing business customer.</returns>
    public static BusinessCustomerDto FromEntity(BusinessCustomerEntity entity, IEnumerable<CustomerContactEntity>? contacts = null)
    {
        return new BusinessCustomerDto()
        {
            CustomerId = entity.CustomerId,
            Name = entity.Name,
            LegalBusinessName = entity.LegalBusinessName,
            Email = entity.Email,
            Phone = entity.Phone,
            AddressLine1 = entity.AddressLine1,
            AddressLine2 = entity.AddressLine2,
            City = entity.City,
            State = entity.State,
            PostalCode = entity.PostalCode,
            Country = entity.Country,
            TaxId = entity.TaxId,
            BillingTerms = entity.BillingTerms,
            CreditLimit = entity.CreditLimit,
            PurchaseOrderRequired = entity.PurchaseOrderRequired,
            HomeStoreId = entity.HomeStoreId,
            HomeStoreName = entity.HomeStoreName,
            PriceTierId = entity.PriceTierId,
            PriceTierName = entity.PriceTierName,
            Notes = entity.Notes,
            IsActive = entity.IsActive,
            ContactCount = entity.ContactCount,
            PortalContactCount = entity.PortalContactCount,
            CreatedAt = entity.CreatedAt,
            Contacts = contacts?.Select(CustomerContactDto.FromEntity).ToList() ?? [],
        };
    }
}
