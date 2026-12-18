using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Dtos;

/// <summary>The org's shipping-label setup, for the staff Shipping labels settings page (docs/easypost.md). Never carries the key.</summary>
public class ShippingLabelSettingsDto
{
    /// <summary>The server can store keys (SECRETS_ENCRYPTION_KEY is set); when false nothing can be connected.</summary>
    public bool Available { get; set; }

    /// <summary>An EasyPost account is connected.</summary>
    public bool Connected { get; set; }

    /// <summary>EASYPOST.</summary>
    public string? Provider { get; set; }

    /// <summary>The connected key is a test key: labels are free and not real.</summary>
    public bool TestMode { get; set; }

    /// <summary>The key, masked, e.g. "EZTK…a1b2".</summary>
    public string? ApiKeyHint { get; set; }

    /// <summary>The EasyPost account, user_...</summary>
    public string? AccountId { get; set; }

    /// <summary>Its name in EasyPost.</summary>
    public string? AccountName { get; set; }

    /// <summary>Its email in EasyPost.</summary>
    public string? AccountEmail { get; set; }

    /// <summary>When it was connected.</summary>
    public DateTimeOffset? ConnectedAt { get; set; }

    /// <summary>Who connected it.</summary>
    public string? ConnectedByName { get; set; }

    /// <summary>Map from the stored connection (or none).</summary>
    /// <param name="account">The connection, or null.</param>
    /// <param name="available">Whether the server can store keys.</param>
    /// <returns>The DTO.</returns>
    public static ShippingLabelSettingsDto From(ShippingAccountEntity? account, bool available)
    {
        if (account is null)
        {
            return new ShippingLabelSettingsDto { Available = available };
        }

        return new ShippingLabelSettingsDto
        {
            Available = available,
            Connected = true,
            Provider = account.Provider,
            TestMode = account.TestMode,
            ApiKeyHint = $"{(account.TestMode ? "EZTK" : "EZAK")}…{account.ApiKeyLast4}",
            AccountId = account.ProviderAccountId,
            AccountName = account.AccountName,
            AccountEmail = account.AccountEmail,
            ConnectedAt = account.ConnectedAt,
            ConnectedByName = account.ConnectedByName,
        };
    }
}

/// <summary>Connect an EasyPost account by its API key.</summary>
public class ConnectEasyPostRequest
{
    /// <summary>The key from EasyPost's dashboard (EZAK... live, EZTK... test).</summary>
    public string? ApiKey { get; set; }
}

/// <summary>Ask for label prices: the package's weight and (optionally) size.</summary>
public class LabelRatesRequest
{
    /// <summary>Weight in pounds (added to Ounces).</summary>
    public decimal? Pounds { get; set; }

    /// <summary>Weight in ounces (added to Pounds).</summary>
    public decimal? Ounces { get; set; }

    /// <summary>Length in inches; give all three dimensions or none.</summary>
    public decimal? Length { get; set; }

    /// <summary>Width in inches.</summary>
    public decimal? Width { get; set; }

    /// <summary>Height in inches.</summary>
    public decimal? Height { get; set; }
}

/// <summary>The prices for one package: buy one with its rate id and the EasyPost shipment id.</summary>
public class LabelRatesDto
{
    /// <summary>EasyPost's shipment these rates belong to (shp_...).</summary>
    public string EasyPostShipmentId { get; set; } = string.Empty;

    /// <summary>The connected key is a test key: labels are free and not real.</summary>
    public bool TestMode { get; set; }

    /// <summary>Cheapest first.</summary>
    public List<LabelRateDto> Rates { get; set; } = [];

    /// <summary>Carrier messages, e.g. why a carrier gave no price.</summary>
    public List<string> Messages { get; set; } = [];
}

/// <summary>One carrier service's price.</summary>
public class LabelRateDto
{
    /// <summary>rate_...</summary>
    public string RateId { get; set; } = string.Empty;

    /// <summary>Carrier as shown, e.g. "USPS", "UPS", "FedEx".</summary>
    public string Carrier { get; set; } = string.Empty;

    /// <summary>Service as shown, e.g. "Ground Advantage".</summary>
    public string Service { get; set; } = string.Empty;

    /// <summary>Price.</summary>
    public decimal Amount { get; set; }

    /// <summary>Currency code.</summary>
    public string Currency { get; set; } = "USD";

    /// <summary>Business days in transit, if the carrier says.</summary>
    public int? DeliveryDays { get; set; }

    /// <summary>Estimated delivery date, if the carrier says.</summary>
    public string? DeliveryDate { get; set; }
}

/// <summary>Buy one of the rates just shown.</summary>
public class BuyLabelRequest
{
    /// <summary>From LabelRatesDto.</summary>
    public string? EasyPostShipmentId { get; set; }

    /// <summary>The chosen rate.</summary>
    public string? RateId { get; set; }

    /// <summary>A note for the dealer on the shipment.</summary>
    public string? Note { get; set; }

    /// <summary>Email the dealer (default true).</summary>
    public bool NotifyDealer { get; set; } = true;
}

/// <summary>A store's return address on labels.</summary>
public class StoreAddressDto
{
    /// <summary>The store.</summary>
    public Guid StoreId { get; set; }

    /// <summary>Its name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>ONLINE or PHYSICAL.</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>Street.</summary>
    public string? Address { get; set; }

    /// <summary>City.</summary>
    public string? City { get; set; }

    /// <summary>State.</summary>
    public string? State { get; set; }

    /// <summary>ZIP.</summary>
    public string? PostalCode { get; set; }

    /// <summary>Country code.</summary>
    public string? Country { get; set; }

    /// <summary>Phone.</summary>
    public string? Phone { get; set; }

    /// <summary>Street, city, state and ZIP are all set, so labels can be bought for its orders.</summary>
    public bool IsComplete { get; set; }

    /// <summary>Map from the entity.</summary>
    /// <param name="entity">The row.</param>
    /// <returns>The DTO.</returns>
    public static StoreAddressDto FromEntity(Entities.StoreAddressEntity entity)
    {
        return new StoreAddressDto
        {
            StoreId = entity.StoreId,
            Name = entity.Name,
            Type = entity.Type,
            Address = entity.Address,
            City = entity.City,
            State = entity.State,
            PostalCode = entity.PostalCode,
            Country = entity.Country,
            Phone = entity.Phone,
            IsComplete = !string.IsNullOrWhiteSpace(entity.Address) && !string.IsNullOrWhiteSpace(entity.City) && !string.IsNullOrWhiteSpace(entity.State) && !string.IsNullOrWhiteSpace(entity.PostalCode),
        };
    }
}

/// <summary>Set a store's return address.</summary>
public class SaveStoreAddressRequest
{
    /// <summary>Street (required).</summary>
    public string? Address { get; set; }

    /// <summary>City (required).</summary>
    public string? City { get; set; }

    /// <summary>State (required; two letters in the US).</summary>
    public string? State { get; set; }

    /// <summary>ZIP (required).</summary>
    public string? PostalCode { get; set; }

    /// <summary>Country code; US when blank.</summary>
    public string? Country { get; set; }

    /// <summary>Phone (UPS and FedEx want one on the label).</summary>
    public string? Phone { get; set; }
}
