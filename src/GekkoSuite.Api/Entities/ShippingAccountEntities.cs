namespace GekkoSuite.Api.Entities;

/// <summary>An org's EasyPost connection (organization_shipping_account, 1_0_27). Holds the encrypted key: never return it to a client.</summary>
public class ShippingAccountEntity
{
    /// <summary>The org.</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>EASYPOST.</summary>
    public string Provider { get; set; } = "EASYPOST";

    /// <summary>The API key, encrypted by SecretProtector.</summary>
    public byte[] ApiKeyEncrypted { get; set; } = [];

    /// <summary>The key's last four characters.</summary>
    public string ApiKeyLast4 { get; set; } = string.Empty;

    /// <summary>A test key: labels are free and not real.</summary>
    public bool TestMode { get; set; }

    /// <summary>The EasyPost account, user_...</summary>
    public string? ProviderAccountId { get; set; }

    /// <summary>The account's name in EasyPost.</summary>
    public string? AccountName { get; set; }

    /// <summary>The account's email in EasyPost.</summary>
    public string? AccountEmail { get; set; }

    /// <summary>When it was connected.</summary>
    public DateTimeOffset ConnectedAt { get; set; }

    /// <summary>Who connected it.</summary>
    public string? ConnectedByName { get; set; }
}

/// <summary>Where a dealer order ships from: its store's address (store, 1_0_0) and the org's name.</summary>
public class ShipFromEntity
{
    /// <summary>The store.</summary>
    public string StoreName { get; set; } = string.Empty;

    /// <summary>The org (the company on the label).</summary>
    public string OrganizationName { get; set; } = string.Empty;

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

    /// <summary>Store phone.</summary>
    public string? Phone { get; set; }
}

/// <summary>A store and its address, for the return-address settings (store, 1_0_0).</summary>
public class StoreAddressEntity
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
}
