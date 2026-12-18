namespace GekkoSuite.Api.Entities;

public class InventoryCheckProductEntity
{
    /// <summary>The store_product being counted.</summary>
    public Guid StoreProductId { get; set; }

    /// <summary>The product's display name, resolved at read time (own name, or its group's).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The store's own product code; null if unset.</summary>
    public string? Sku { get; set; }

    /// <summary>Snapshot of store_product.stock when this line was first added — display-only.</summary>
    public int ExpectedQty { get; set; }

    /// <summary>What staff physically counted — applied to store_product.stock on completion.</summary>
    public int CountedQty { get; set; }

    /// <summary>Optional free-text note for this line.</summary>
    public string? Note { get; set; }

    /// <summary>When this line was last counted/edited (stored UTC).</summary>
    public DateTimeOffset CountedAt { get; set; }
}
