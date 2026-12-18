namespace GekkoSuite.Api.Entities;

/// <summary>A dealer price tier (price_tier, 1_0_15.sql) with usage counts.</summary>
public class PriceTierEntity
{
    /// <summary>The tier's id.</summary>
    public Guid PriceTierId { get; set; }

    /// <summary>Display name, unique within the org (e.g. "Gold").</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Markup over cost, in percent (25 = cost + 25%).</summary>
    public decimal MarkupPercent { get; set; }

    /// <summary>Live dealers on this tier.</summary>
    public int DealerCount { get; set; }

    /// <summary>Products with an override price on this tier.</summary>
    public int OverrideCount { get; set; }

    /// <summary>When it was created.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>When it was last changed.</summary>
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>One store product as a tier prices it, for the staff tier screen.</summary>
public class PriceTierProductEntity
{
    /// <summary>The store_product's id.</summary>
    public Guid StoreProductId { get; set; }

    /// <summary>Display name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The store's product code; null if unset.</summary>
    public string? Sku { get; set; }

    /// <summary>What the store paid per unit; null if unset.</summary>
    public decimal? Cost { get; set; }

    /// <summary>The store's own selling price.</summary>
    public decimal StorePrice { get; set; }

    /// <summary>The tier's override for this product; null = the markup rule applies.</summary>
    public decimal? OverridePrice { get; set; }

    /// <summary>What a dealer on this tier pays: override, else cost + markup, else the store price.</summary>
    public decimal TierPrice { get; set; }

    /// <summary>Units on hand.</summary>
    public int Stock { get; set; }

    /// <summary>Whether the product is listed.</summary>
    public bool IsActive { get; set; }
}
