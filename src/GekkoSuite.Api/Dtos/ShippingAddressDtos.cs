using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Dtos;

/// <summary>A dealer's saved shipping address (docs/easypost.md, 1_0_28).</summary>
public class ShippingAddressDto
{
    /// <summary>The address.</summary>
    public Guid AddressId { get; set; }

    /// <summary>Staff's name for it.</summary>
    public string? Label { get; set; }

    /// <summary>Attention line.</summary>
    public string? RecipientName { get; set; }

    /// <summary>Company.</summary>
    public string? Company { get; set; }

    /// <summary>Street.</summary>
    public string Line1 { get; set; } = string.Empty;

    /// <summary>Suite, unit...</summary>
    public string? Line2 { get; set; }

    /// <summary>City.</summary>
    public string City { get; set; } = string.Empty;

    /// <summary>State.</summary>
    public string State { get; set; } = string.Empty;

    /// <summary>ZIP.</summary>
    public string PostalCode { get; set; } = string.Empty;

    /// <summary>Country code.</summary>
    public string Country { get; set; } = "US";

    /// <summary>Phone.</summary>
    public string? Phone { get; set; }

    /// <summary>The dealer's default.</summary>
    public bool IsDefault { get; set; }

    /// <summary>Map from the entity.</summary>
    /// <param name="entity">The row.</param>
    /// <returns>The DTO.</returns>
    public static ShippingAddressDto FromEntity(ShippingAddressEntity entity)
    {
        return new ShippingAddressDto
        {
            AddressId = entity.AddressId,
            Label = entity.Label,
            RecipientName = entity.RecipientName,
            Company = entity.Company,
            Line1 = entity.Line1,
            Line2 = entity.Line2,
            City = entity.City,
            State = entity.State,
            PostalCode = entity.PostalCode,
            Country = entity.Country,
            Phone = entity.Phone,
            IsDefault = entity.IsDefault,
        };
    }
}

/// <summary>Add or edit a dealer's shipping address. Blank optional fields are stored as none.</summary>
public class SaveShippingAddressRequest
{
    /// <summary>Staff's name for it.</summary>
    public string? Label { get; set; }

    /// <summary>Attention line (this or Company is required).</summary>
    public string? RecipientName { get; set; }

    /// <summary>Company.</summary>
    public string? Company { get; set; }

    /// <summary>Street (required).</summary>
    public string? Line1 { get; set; }

    /// <summary>Suite, unit...</summary>
    public string? Line2 { get; set; }

    /// <summary>City (required).</summary>
    public string? City { get; set; }

    /// <summary>State (required; two letters in the US).</summary>
    public string? State { get; set; }

    /// <summary>ZIP (required).</summary>
    public string? PostalCode { get; set; }

    /// <summary>Country code; US when blank.</summary>
    public string? Country { get; set; }

    /// <summary>Phone.</summary>
    public string? Phone { get; set; }

    /// <summary>Make it the default.</summary>
    public bool IsDefault { get; set; }
}

/// <summary>Staff set or correct an order's ship-to: copy one of the dealer's saved addresses, or give the address itself.</summary>
public class SetShipToRequest
{
    /// <summary>A saved address to copy onto the order (used when Address is null).</summary>
    public Guid? AddressId { get; set; }

    /// <summary>The address itself, e.g. a correction the dealer asked for. Changes only this order, not the dealer's saved addresses.</summary>
    public SaveShippingAddressRequest? Address { get; set; }
}

/// <summary>Where an order goes: a copy of the address chosen for it.</summary>
public class ShipToDto
{
    /// <summary>Attention line.</summary>
    public string? RecipientName { get; set; }

    /// <summary>Company.</summary>
    public string? Company { get; set; }

    /// <summary>Street.</summary>
    public string Line1 { get; set; } = string.Empty;

    /// <summary>Suite, unit...</summary>
    public string? Line2 { get; set; }

    /// <summary>City.</summary>
    public string City { get; set; } = string.Empty;

    /// <summary>State.</summary>
    public string State { get; set; } = string.Empty;

    /// <summary>ZIP.</summary>
    public string PostalCode { get; set; } = string.Empty;

    /// <summary>Country code.</summary>
    public string Country { get; set; } = string.Empty;

    /// <summary>Phone.</summary>
    public string? Phone { get; set; }

    /// <summary>The order's ship-to, or null when it has none.</summary>
    /// <param name="fields">The order's ship_to_* columns.</param>
    /// <returns>The DTO.</returns>
    public static ShipToDto? From(IShipToFields fields)
    {
        if (fields.ShipToLine1 is null)
        {
            return null;
        }

        return new ShipToDto
        {
            RecipientName = fields.ShipToRecipientName,
            Company = fields.ShipToCompany,
            Line1 = fields.ShipToLine1,
            Line2 = fields.ShipToLine2,
            City = fields.ShipToCity ?? string.Empty,
            State = fields.ShipToState ?? string.Empty,
            PostalCode = fields.ShipToPostalCode ?? string.Empty,
            Country = fields.ShipToCountry ?? string.Empty,
            Phone = fields.ShipToPhone,
        };
    }
}

/// <summary>Switch a dealer order between shipping and pickup.</summary>
public class SetFulfillmentRequest
{
    /// <summary>SHIP or PICKUP.</summary>
    public string? Method { get; set; }
}
