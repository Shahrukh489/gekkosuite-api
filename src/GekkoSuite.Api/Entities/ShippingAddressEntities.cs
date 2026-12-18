namespace GekkoSuite.Api.Entities;

/// <summary>A dealer's saved shipping address (customer_shipping_address, 1_0_28).</summary>
public class ShippingAddressEntity
{
    /// <summary>The address.</summary>
    public Guid AddressId { get; set; }

    /// <summary>The dealer business.</summary>
    public Guid CustomerId { get; set; }

    /// <summary>Staff's name for it, e.g. "Warehouse".</summary>
    public string? Label { get; set; }

    /// <summary>Attention line.</summary>
    public string? RecipientName { get; set; }

    /// <summary>Company on the label.</summary>
    public string? Company { get; set; }

    /// <summary>Street.</summary>
    public string Line1 { get; set; } = string.Empty;

    /// <summary>Suite, unit...</summary>
    public string? Line2 { get; set; }

    /// <summary>City.</summary>
    public string City { get; set; } = string.Empty;

    /// <summary>State (two-letter code in the US).</summary>
    public string State { get; set; } = string.Empty;

    /// <summary>ZIP / postal code.</summary>
    public string PostalCode { get; set; } = string.Empty;

    /// <summary>ISO country code.</summary>
    public string Country { get; set; } = "US";

    /// <summary>Phone for the carrier.</summary>
    public string? Phone { get; set; }

    /// <summary>The dealer's default.</summary>
    public bool IsDefault { get; set; }
}

/// <summary>
/// An order's ship-to columns (sales_order.ship_to_*, 1_0_28), shared by the order entities that carry them so
/// ShipToDto.From can map any of them.
/// </summary>
public interface IShipToFields
{
    /// <summary>Attention line.</summary>
    string? ShipToRecipientName { get; set; }

    /// <summary>Company.</summary>
    string? ShipToCompany { get; set; }

    /// <summary>Street; null when the order has no ship-to.</summary>
    string? ShipToLine1 { get; set; }

    /// <summary>Suite, unit...</summary>
    string? ShipToLine2 { get; set; }

    /// <summary>City.</summary>
    string? ShipToCity { get; set; }

    /// <summary>State.</summary>
    string? ShipToState { get; set; }

    /// <summary>ZIP.</summary>
    string? ShipToPostalCode { get; set; }

    /// <summary>Country.</summary>
    string? ShipToCountry { get; set; }

    /// <summary>Phone.</summary>
    string? ShipToPhone { get; set; }
}
