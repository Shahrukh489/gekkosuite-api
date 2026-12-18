using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Dtos;

public class PurchaseOrderProductDto
{
    /// <summary>The store_product being bought.</summary>
    public Guid StoreProductId { get; set; }

    /// <summary>The product's display name, resolved at read time.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The store's own product code; null if unset.</summary>
    public string? Sku { get; set; }

    /// <summary>How many units arrived.</summary>
    public int Quantity { get; set; }

    /// <summary>Cost per unit paid to the supplier.</summary>
    public decimal UnitCost { get; set; }

    /// <summary>Map from PurchaseOrderProductEntity to PurchaseOrderProductDto.</summary>
    public static PurchaseOrderProductDto FromEntity(PurchaseOrderProductEntity entity)
    {
        return new PurchaseOrderProductDto()
        {
            StoreProductId = entity.StoreProductId,
            Name = entity.Name,
            Sku = entity.Sku,
            Quantity = entity.Quantity,
            UnitCost = entity.UnitCost,
        };
    }
}
