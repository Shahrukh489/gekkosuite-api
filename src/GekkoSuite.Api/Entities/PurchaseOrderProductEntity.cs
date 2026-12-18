namespace GekkoSuite.Api.Entities;

public class PurchaseOrderProductEntity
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
}
