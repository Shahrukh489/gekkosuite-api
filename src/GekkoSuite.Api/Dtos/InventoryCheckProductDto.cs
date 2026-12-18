using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Dtos;

public class InventoryCheckProductDto
{
    /// <summary>The store_product being counted.</summary>
    public Guid StoreProductId { get; set; }

    /// <summary>The product's display name, resolved at read time.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The store's own product code; null if unset.</summary>
    public string? Sku { get; set; }

    /// <summary>Snapshot of store_product.stock when this line was first added — display-only.</summary>
    public int ExpectedQty { get; set; }

    /// <summary>What staff physically counted — applied to store_product.stock on completion.</summary>
    public int CountedQty { get; set; }

    /// <summary>Optional free-text note for this line.</summary>
    public string? Note { get; set; }

    /// <summary>When this line was last counted/edited.</summary>
    public DateTimeOffset CountedAt { get; set; }

    /// <summary>Map from InventoryCheckProductEntity to InventoryCheckProductDto.</summary>
    public static InventoryCheckProductDto FromEntity(InventoryCheckProductEntity entity)
    {
        return new InventoryCheckProductDto()
        {
            StoreProductId = entity.StoreProductId,
            Name = entity.Name,
            Sku = entity.Sku,
            ExpectedQty = entity.ExpectedQty,
            CountedQty = entity.CountedQty,
            Note = entity.Note,
            CountedAt = entity.CountedAt,
        };
    }
}
