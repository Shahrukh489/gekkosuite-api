using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Dtos;

/// <summary>A dealer price tier, for staff.</summary>
public class PriceTierDto
{
    /// <summary>The tier's id.</summary>
    public Guid PriceTierId { get; set; }

    /// <summary>Display name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Markup over cost, in percent.</summary>
    public decimal MarkupPercent { get; set; }

    /// <summary>Live dealers on this tier.</summary>
    public int DealerCount { get; set; }

    /// <summary>Products with an override price.</summary>
    public int OverrideCount { get; set; }

    /// <summary>When it was created.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>When it was last changed.</summary>
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Map from PriceTierEntity.</summary>
    /// <param name="entity">The tier row.</param>
    /// <returns>The tier.</returns>
    public static PriceTierDto FromEntity(PriceTierEntity entity)
    {
        return new PriceTierDto()
        {
            PriceTierId = entity.PriceTierId,
            Name = entity.Name,
            MarkupPercent = entity.MarkupPercent,
            DealerCount = entity.DealerCount,
            OverrideCount = entity.OverrideCount,
            CreatedAt = entity.CreatedAt,
            UpdatedAt = entity.UpdatedAt,
        };
    }
}

/// <summary>One store product as a tier prices it, for staff (includes cost).</summary>
public class PriceTierProductDto
{
    /// <summary>The store_product's id.</summary>
    public Guid StoreProductId { get; set; }

    /// <summary>Display name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The store's product code.</summary>
    public string? Sku { get; set; }

    /// <summary>Cost per unit; null if unset.</summary>
    public decimal? Cost { get; set; }

    /// <summary>The store's own price.</summary>
    public decimal StorePrice { get; set; }

    /// <summary>The tier's override; null = markup rule.</summary>
    public decimal? OverridePrice { get; set; }

    /// <summary>What a dealer on this tier pays; 0 = not offered to them (no cost, no override, no store price).</summary>
    public decimal TierPrice { get; set; }

    /// <summary>Units on hand.</summary>
    public int Stock { get; set; }

    /// <summary>Whether the product is listed.</summary>
    public bool IsActive { get; set; }

    /// <summary>Map from PriceTierProductEntity.</summary>
    /// <param name="entity">The product row.</param>
    /// <returns>The product.</returns>
    public static PriceTierProductDto FromEntity(PriceTierProductEntity entity)
    {
        return new PriceTierProductDto()
        {
            StoreProductId = entity.StoreProductId,
            Name = entity.Name,
            Sku = entity.Sku,
            Cost = entity.Cost,
            StorePrice = entity.StorePrice,
            OverridePrice = entity.OverridePrice,
            TierPrice = entity.TierPrice,
            Stock = entity.Stock,
            IsActive = entity.IsActive,
        };
    }
}

/// <summary>Create or rename a tier / change its markup.</summary>
public class SavePriceTierRequest
{
    /// <summary>Display name, unique within the org.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Markup over cost, in percent (0–1000).</summary>
    public decimal MarkupPercent { get; set; }
}

/// <summary>Set or clear one product's override price on a tier.</summary>
public class SetPriceTierProductRequest
{
    /// <summary>The tier's price for the product; null removes the override.</summary>
    public decimal? Price { get; set; }
}
